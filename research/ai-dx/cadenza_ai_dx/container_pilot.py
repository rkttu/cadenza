"""Run only the checked-in AI-DX pilot fixtures on a disposable rootless Linux runner."""

import argparse
import base64
from dataclasses import asdict, replace
import hashlib
import json
import os
from pathlib import Path
import secrets
import selectors
import shutil
import subprocess
import tempfile
import time
import uuid
import xml.etree.ElementTree as ET

from .candidate import verify_candidate
from .grader import grade_pilot_capture, read_pilot_cases
from .pilot import pilot_sources, verify_pilot_sources
from .protocol import DIGEST_IMAGE, Limits, digest_file, read_json
from .sandbox import container_arguments, require_rootless_podman


PILOT_LIMITS = Limits(cpu=2, memory_mb=2048, processes=192, scratch_mb=512,
                     timeout_seconds=120, output_bytes=65536)
# These are execution pilots, so restore only the dependencies needed to run the apps.
EXECUTION_PROPERTIES = {"PublishSingleFile": "false", "PublishReadyToRun": "false", "SelfContained": "false"}


class PilotLimitError(ValueError):
    pass


def _capture(args: list[str], timeout: int, output_limit: int) -> tuple[bytes, bytes]:
    deadline = time.monotonic() + timeout
    with subprocess.Popen(args, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE) as child, selectors.DefaultSelector() as selector:
        try:
            stdout, stderr = bytearray(), bytearray()
            selector.register(child.stdout, selectors.EVENT_READ, stdout)
            selector.register(child.stderr, selectors.EVENT_READ, stderr)
            while selector.get_map():
                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    raise PilotLimitError("timeout")
                for key, _ in selector.select(remaining):
                    part = os.read(key.fd, 8192)
                    if not part:
                        selector.unregister(key.fd)
                        continue
                    key.data.extend(part)
                    if len(stdout) + len(stderr) > output_limit:
                        raise PilotLimitError("output-limit")
            status = child.wait(timeout=max(0, deadline - time.monotonic()))
            if status:
                raise ValueError(f"Pilot container failed with status {status}: {stderr.decode(errors='replace')}")
            return bytes(stdout), bytes(stderr)
        except subprocess.TimeoutExpired as error:
            raise PilotLimitError("timeout") from error
        finally:
            if child.poll() is None:
                child.kill()


def _run(inputs: Path, feed: Path, image: str, entrypoint: str, command: list[str],
         limits: Limits = PILOT_LIMITS) -> bytes:
    flags = container_arguments(image, inputs, feed, limits)
    name = "cadenza-pilot-" + uuid.uuid4().hex
    properties = [item for key, value in EXECUTION_PROPERTIES.items() for item in ("--env", f"{key}={value}")]
    args = ["podman", "run", "--name", name, "--rm", "--log-driver=none",
            "--read-only-tmpfs=false", "--userns=keep-id:uid=65532,gid=65532",
            "--entrypoint", entrypoint, *properties, *flags, *command]
    try:
        stdout, _ = _capture(args, limits.timeout_seconds, limits.output_bytes)
        return stdout
    finally:
        subprocess.run(["podman", "rm", "--force", "--ignore", "--time", "1", name], check=True, timeout=15)
        present = subprocess.run(["podman", "container", "exists", name], check=False, timeout=10)
        if present.returncode != 1:
            raise ValueError("Could not prove that Podman removed the trial container.")


def _control(inputs: Path, feed: Path, image: str, private_canary: Path) -> dict:
    limits = PILOT_LIMITS
    result = _run(inputs, feed, image, "/bin/bash",
                  ["/input/pilot.sh", "probe", str(limits.cpu), str(limits.memory_mb * 1024**2),
                   str(limits.processes), str(limits.scratch_mb * 1024**2), str(private_canary)])
    if result != b"confinement-ok\n":
        raise ValueError("Rootless confinement probe did not succeed.")
    controls = [("timeout", "sleep 15", replace(limits, timeout_seconds=3)),
                ("output-limit", "head -c 131072 /dev/zero", limits)]
    for expected, command, control_limits in controls:
        try:
            _run(inputs, feed, image, "/bin/bash", ["-c", command], control_limits)
        except PilotLimitError as actual:
            if str(actual) != expected:
                raise
        else:
            raise ValueError(f"Confinement control did not reject {expected}.")
    return {"rootless": True, "loopback_only": True, "read_only_mounts": True, "no_host_secrets": True,
            "cpu_memory_pid_limits": True, "scratch_limit": True, "timeout": True, "output_limit": True,
            "cleanup": True}


def _prepare_feed(root: Path, candidate: Path, repo: Path, pairs: list[dict]) -> Path:
    feed = root / "feed"
    feed.mkdir()
    verified_cache = feed / "verified-cache"
    verified_cache.mkdir()
    resolve = root / "prepare"
    resolve.mkdir()
    config = ET.Element("configuration")
    sources = ET.SubElement(config, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="candidate", value=str(candidate))
    ET.SubElement(sources, "add", key="nuget.org", value="https://api.nuget.org/v3/index.json")
    mapping = ET.SubElement(config, "packageSourceMapping")
    local = ET.SubElement(mapping, "packageSource", key="candidate")
    for pattern in ("Cadenza", "Cadenza.*"):
        ET.SubElement(local, "package", pattern=pattern)
    upstream = ET.SubElement(mapping, "packageSource", key="nuget.org")
    ET.SubElement(upstream, "package", pattern="*")
    ET.ElementTree(config).write(resolve / "NuGet.Config", encoding="utf-8")
    shutil.copyfile(repo / "global.json", resolve / "global.json")
    cache = root / "restore-cache"
    env = dict(os.environ, **EXECUTION_PROPERTIES, NUGET_PACKAGES=str(cache),
               NUGET_HTTP_CACHE_PATH=str(root / "restore-http"))
    for pair in pairs:
        folder = resolve / pair["task_id"]
        folder.mkdir()
        for filename, source in pair["normal"].items():
            (folder / filename).write_text(source, encoding="utf-8")
        # Only the trusted, checked-in normal fixtures participate in feed preparation.
        subprocess.run(["dotnet", "build", str(folder / "app.cs"), "--disable-build-servers",
                        "-p:NuGetAudit=false", "-p:RestoreDisableParallel=true", "--verbosity", "quiet"],
                       cwd=folder, env=env, check=True, timeout=180)
    for archive in sorted(cache.rglob("*.nupkg")):
        if not archive.name.lower().startswith("cadenza."):
            metadata = read_json(archive.parent / ".nupkg.metadata")
            if metadata.get("source") != "https://api.nuget.org/v3/index.json":
                raise ValueError("The dependency seed must come from the fresh trusted NuGet restore.")
            package_folder = archive.parent.relative_to(cache)
            if len(package_folder.parts) != 2:
                raise ValueError("Unexpected installed dependency cache layout.")
            shutil.copytree(archive.parent, verified_cache / package_folder)
            shutil.copyfile(archive, feed / archive.name)
    for archive in sorted(candidate.glob("*.nupkg")):
        shutil.copyfile(archive, feed / archive.name)
    return feed


def _fields(output: bytes, sdk: str, digest: str) -> dict:
    rows = {}
    for line in output.splitlines():
        key, raw = line.split(b":", 1)
        if key in rows:
            raise ValueError("Duplicate container observation.")
        rows[key] = raw if key == b"candidate_sha256" else base64.b64decode(raw, validate=True)
    if rows.pop(b"candidate_sha256", b"").decode("ascii") != digest:
        raise ValueError("Isolated restore did not consume the verified candidate SDK archive.")
    if sdk == "Cadenza":
        stdout = rows[b"stdout"]
        return {"exitCode": int(rows[b"exit"]), "stdout": stdout.decode("utf-8-sig").rstrip("\r\n"),
                "utf8NoBom": not stdout.startswith(b"\xef\xbb\xbf")}
    if sdk == "Cadenza.Worker":
        stdout = rows[b"stdout"].splitlines()
        return {"started": b"worker-started" in stdout, "cancelled": b"worker-cancelled" in stdout}
    if sdk == "Cadenza.Web":
        return {"status": int(rows[b"web.status"]), "body": rows[b"web.body"].decode("utf-8")}
    if sdk == "Cadenza.Agent":
        if rows[b"chat.status"] != b"200" or rows[b"responses.status"] != b"200":
            return {"chat": None, "responses": None}
        chat = json.loads(rows[b"chat.body"])["choices"][0]["message"]["content"]
        response = json.loads(rows[b"responses.body"])
        return {"chat": chat, "responses": response["output"][0]["content"][0]["text"],
                "responsesStatus": response["status"]}

    replies = {}
    protocol_stdout = True
    for line in rows[b"frames"].splitlines():
        try:
            frame = json.loads(line)
            protocol_stdout &= frame.get("jsonrpc") == "2.0"
            if "id" in frame:
                replies[frame["id"]] = frame.get("result", {})
        except (ValueError, AttributeError):
            protocol_stdout = False
    return {"initialized": bool(replies.get(1, {}).get("protocolVersion")),
            "toolListed": any(tool["name"] == "echo_candidate" for tool in replies[2]["tools"]),
            "tool": replies[3]["content"][0]["text"], "protocolStdout": protocol_stdout}


def run_pilot(repo: Path, candidate_directory: Path, summary_path: Path, image: str) -> dict:
    if not DIGEST_IMAGE.fullmatch(image):
        raise ValueError("The pilot image must be pinned by digest.")
    candidate_directory = candidate_directory.resolve(strict=True)
    candidate = verify_candidate(candidate_directory, summary_path)
    if candidate.status != "matrix-consumption-verified" or candidate.working_tree_dirty:
        raise ValueError("The pilot requires a clean candidate with the full three-OS proof.")
    manifest = read_json(candidate_directory / "candidate-manifest.json")
    if os.getenv("GITHUB_ACTIONS") == "true":
        expected = (os.environ["GITHUB_SHA"], os.environ["GITHUB_RUN_ID"], int(os.environ["GITHUB_RUN_ATTEMPT"]))
        if (manifest["commit"], manifest["runId"], manifest["runAttempt"]) != expected:
            raise ValueError("Candidate identity differs from the current CI run.")
    packages = {row["id"]: row["sha256"] for row in manifest["packages"]}

    info = json.loads(subprocess.check_output(["podman", "info", "--format", "json"], timeout=30))
    require_rootless_podman(info)
    subprocess.run(["podman", "pull", image], check=True, timeout=180)
    container_version = subprocess.check_output(["podman", "--version"], text=True, timeout=10).strip()
    research = repo / "research/ai-dx"
    driver = research / "containers/pilot.sh"
    catalog = research / "tests/fixtures/pilot/cases.json"
    source_root = repo / "tests/fixtures"
    pairs = pilot_sources(catalog, source_root, candidate.version)
    snapshots = verify_pilot_sources(catalog, source_root, candidate.version)
    tasks = read_pilot_cases(catalog)
    results = []
    with tempfile.TemporaryDirectory(prefix="cadenza-pilot-") as temporary:
        root = Path(temporary)
        private = root / "rubrics"
        private.mkdir()
        observed = root / "observed"
        observed.mkdir()
        inputs = root / "input"
        inputs.mkdir()
        shutil.copyfile(driver, inputs / "pilot.sh")
        canary = private / "unmounted-canary"
        canary.write_text(secrets.token_hex(24), encoding="ascii")
        feed = _prepare_feed(root, candidate_directory, repo, pairs)
        controls = _control(inputs, feed, image, canary)
        print(f"{container_version}: confinement and negative resource controls passed.", flush=True)
        feed_manifest = [(file.name, digest_file(file)) for file in sorted(feed.glob("*.nupkg"))]

        for pair, snapshot, task in zip(pairs, snapshots, tasks, strict=True):
            task_id = pair["task_id"]
            if task_id != task["taskId"] or task_id != snapshot["task_id"]:
                raise ValueError("Unexpected pilot task identity.")
            sdk = pair["sdk"]
            mode = task_id.removeprefix("pilot-")
            input_value = "ping-" + secrets.token_hex(12) if mode == "mcp" else ""
            expected = task["expected"]
            if mode == "mcp":
                expected["functionality"].update(toolListed=True, tool=f"candidate:{input_value}")
            if mode == "agent":
                expected["functionality"]["responsesStatus"] = "completed"
            header = {"schemaVersion": 1, "origin": "isolated-pilot", "taskId": task_id}
            rubric_path = private / f"{task_id}.json"
            rubric_path.write_text(json.dumps(dict(header, expected=expected)), encoding="utf-8")

            observations = {}
            for stage, label in (("initial", "boundary"), ("final", "normal")):
                with tempfile.TemporaryDirectory(dir=inputs) as trial_directory:
                    trial = Path(trial_directory)
                    shutil.copyfile(driver, trial / "pilot.sh")
                    shutil.copyfile(repo / "global.json", trial / "global.json")
                    for filename, source in pair[label].items():
                        (trial / filename).write_text(source, encoding="utf-8")
                    try:
                        output = _run(trial, feed, image, "/bin/bash",
                                      ["/input/pilot.sh", mode, sdk, candidate.version, input_value])
                    except ValueError as error:
                        raise ValueError(f"{task_id} / {stage}: {error}") from error
                observations[stage] = {"sha256": snapshot[f"{label}_sha256"],
                                       "fields": _fields(output, sdk, packages[sdk])}

            observation_path = observed / f"{task_id}.json"
            observation_path.write_text(json.dumps(dict(header, snapshots=observations)), encoding="utf-8")
            initial, final = grade_pilot_capture(observation_path, rubric_path, candidate)
            if initial.functionality != "failed" or final.functionality != "passed":
                raise ValueError(f"Normal and boundary outcomes disagree with expected grades for {task_id}.")
            if "failed" in (final.nonfunctional, final.regression):
                raise ValueError(f"Normal fixture failed the secondary checks for {task_id}.")
            if mode == "console" and (initial.nonfunctional != "failed" or initial.regression != "passed"):
                raise ValueError("Console boundary must distinguish regression and nonfunctional grades.")
            results.append({"sdk": sdk, "restore_source": "read-only-offline-feed",
                            "package_sha256": packages[sdk],
                            "initial": asdict(initial), "final": asdict(final)})
    return {"schema_version": 1, "candidate": asdict(candidate), "image": image, "runtime": container_version,
            "limits": dict(asdict(PILOT_LIMITS), system_tmp_mb=64, shared_memory_mb=64),
            "run_id": manifest["runId"], "run_attempt": manifest["runAttempt"], "controls": controls,
            "offline_feed_archives": len(feed_manifest), "verified_dependency_seed_archives": len(feed_manifest) - len(packages),
            "offline_feed_sha256": hashlib.sha256(json.dumps(feed_manifest, separators=(",", ":")).encode()).hexdigest(),
            "results": results}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repo", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--summary", type=Path, required=True)
    parser.add_argument("--image", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    try:
        evidence = run_pilot(args.repo.resolve(strict=True), args.candidate, args.summary, args.image)
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(evidence, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        parser.exit(1, f"{error}\n")
    print("Verified five isolated normal and boundary pairs against the same three-OS candidate.")


if __name__ == "__main__":
    main()
