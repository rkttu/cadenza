from dataclasses import dataclass
from pathlib import Path
import re
import xml.etree.ElementTree as ET
import zipfile

from .protocol import SHA256, digest_file, read_json


SDK_IDS = frozenset({"Cadenza", "Cadenza.Worker", "Cadenza.Web", "Cadenza.Mcp", "Cadenza.Agent"})
PACKAGE_IDS = SDK_IDS | {"Cadenza.Templates", "Cadenza.SdkResolver"}
IDENTITY_FIELDS = ("version", "commit", "runId", "runAttempt")


@dataclass(frozen=True)
class CandidateEvidence:
    sdk_verification_id: str
    version: str
    commit: str
    working_tree_dirty: bool
    status: str
    operating_systems: tuple[str, ...]


def verify_candidate(directory: Path, summary_path: Path | None = None) -> CandidateEvidence:
    path = directory / "candidate-manifest.json"
    manifest = read_json(path)
    version, commit, run_id, attempt = (manifest.get(field) for field in IDENTITY_FIELDS)
    if (manifest.get("schemaVersion") != 1 or not isinstance(version, str)
            or not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?", version)
            or not isinstance(commit, str) or not re.fullmatch(r"[0-9a-f]{40}", commit)
            or not isinstance(run_id, str) or not run_id or type(attempt) is not int or attempt < 1
            or not isinstance(manifest.get("dotnetSdk"), str) or not manifest["dotnetSdk"]
            or type(manifest.get("workingTreeDirty")) is not bool):
        raise ValueError("Invalid candidate identity.")

    packages = manifest.get("packages")
    if not isinstance(packages, list) or len(packages) != len(PACKAGE_IDS):
        raise ValueError("Expected seven candidate packages.")
    seen_ids: set[str] = set()
    seen_files: set[str] = set()
    for row in packages:
        if not isinstance(row, dict):
            raise ValueError("Invalid package entry.")
        package_id, name, digest = (row.get(field) for field in ("id", "file", "sha256"))
        if (not isinstance(package_id, str) or package_id not in PACKAGE_IDS or package_id in seen_ids
                or name != f"{package_id}.{version}.nupkg" or name in seen_files
                or not isinstance(digest, str) or not SHA256.fullmatch(digest)
                or row.get("version") != version or row.get("commit") != commit):
            raise ValueError("Invalid or duplicate package entry.")
        seen_ids.add(package_id)
        seen_files.add(name)
        archive = directory / name
        if not archive.is_file() or digest_file(archive) != digest:
            raise ValueError(f"Missing or changed candidate archive: {name}")
        with zipfile.ZipFile(archive) as package:
            nuspecs = [entry for entry in package.namelist() if "/" not in entry and entry.endswith(".nuspec")]
            if len(nuspecs) != 1:
                raise ValueError(f"Expected one root nuspec in {name}.")
            metadata = ET.fromstring(package.read(nuspecs[0])).find("{*}metadata")
            if metadata is None:
                raise ValueError(f"Missing metadata in {name}.")
            repository = metadata.find("{*}repository")
            if (metadata.findtext("{*}id") != package_id or metadata.findtext("{*}version") != version
                    or repository is None or repository.get("commit") != commit):
                raise ValueError(f"Nuspec identity mismatch: {name}")
    if {file.name for file in directory.glob("*.nupkg")} != seen_files:
        raise ValueError("Candidate directory has unexpected archives.")

    manifest_hash = digest_file(path)
    status = "packages-verified"
    systems: tuple[str, ...] = ()
    if summary_path is not None:
        summary = read_json(summary_path)
        if (summary.get("schemaVersion") != 1 or summary.get("manifestSha256") != manifest_hash
                or any(summary.get(field) != manifest[field] for field in IDENTITY_FIELDS)
                or summary.get("workingTreeDirty") is not manifest["workingTreeDirty"]):
            raise ValueError("SDK consumption evidence does not match the manifest.")
        rows = summary.get("results")
        if not isinstance(rows, list) or not rows or any(not isinstance(row, dict) for row in rows):
            raise ValueError("Missing SDK runner evidence.")
        systems = tuple(sorted(str(row.get("os")) for row in rows))
        permitted = {"Linux", "macOS", "Windows"}
        if (len(systems) != len(set(systems)) or not set(systems) <= permitted
                or summary.get("completeMatrix") is not (set(systems) == permitted)
                or summary.get("sdkCombinations") != 5 * len(systems)
                or summary.get("agentApiChecks") != 2 * len(systems)):
            raise ValueError("Incomplete or inconsistent SDK runner evidence.")
        for row in rows:
            counts = row.get("tests")
            if (not isinstance(row.get("dotnetSdk"), str) or not row["dotnetSdk"]
                    or not isinstance(counts, dict)
                    or any(type(counts.get(key)) is not int or counts[key] <= 0 for key in ("unit", "package"))):
                raise ValueError("Missing runner test summary.")
        status = "matrix-consumption-verified" if summary["completeMatrix"] else "local-consumption-verified"

    return CandidateEvidence(manifest_hash, version, commit, manifest["workingTreeDirty"], status, systems)
