from hashlib import sha256
import json
from pathlib import Path

from .grader import read_pilot_cases


SOURCE_FOLDERS = {
    "Cadenza": "console",
    "Cadenza.Worker": "worker",
    "Cadenza.Web": "web",
    "Cadenza.Mcp": "mcp",
    "Cadenza.Agent": "agent",
}


def _snapshot_digest(files: dict[str, str]) -> str:
    canonical = json.dumps(files, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    return sha256(canonical.encode("utf-8")).hexdigest()


def pilot_sources(cases_path: Path, source_root: Path, version: str | None) -> list[dict]:
    """Read trusted integration fixtures as text and construct fixed source pairs without executing them."""
    root = source_root.resolve(strict=True)
    result = []
    for case in read_pilot_cases(cases_path):
        sdk = case["sdk"]
        folder = (root / SOURCE_FOLDERS[sdk]).resolve(strict=True)
        if not folder.is_relative_to(root):
            raise ValueError("Pilot source folder is outside the fixture root.")
        names = ["app.cs"]
        if sdk == "Cadenza.Agent":
            names.append("DeterministicChatClient.cs")
        normal = {}
        for name in names:
            path = (folder / name).resolve(strict=True)
            if not path.is_relative_to(folder) or not path.is_file():
                raise ValueError("Pilot source is outside its fixture folder.")
            normal[name] = path.read_text(encoding="utf-8")
        directive = f"#:sdk {sdk}@CANDIDATE_VERSION@"
        if normal["app.cs"].splitlines()[:1] != [directive]:
            raise ValueError("Pilot app must pin its expected SDK.")
        if version:
            normal["app.cs"] = normal["app.cs"].replace(directive, f"#:sdk {sdk}@{version}", 1)

        edits = case.get("boundaryEdits")
        if not isinstance(edits, list) or not edits:
            raise ValueError("Expected fixed boundary edits.")
        boundary = normal.copy()
        for edit in edits:
            if not isinstance(edit, dict) or set(edit) != {"file", "from", "to"}:
                raise ValueError("Invalid boundary edit.")
            name, old, new = (edit[key] for key in ("file", "from", "to"))
            if (not isinstance(name, str) or name not in boundary or not isinstance(old, str) or not old
                    or not isinstance(new, str) or old == new or boundary[name].count(old) != 1):
                raise ValueError("Boundary edit must replace one known fragment.")
            boundary[name] = boundary[name].replace(old, new, 1)
        if boundary == normal or boundary["app.cs"].splitlines()[:1] != normal["app.cs"].splitlines()[:1]:
            raise ValueError("Boundary edits must preserve the pinned SDK and change the source.")
        result.append({"task_id": case["taskId"], "sdk": sdk, "normal": normal, "boundary": boundary})
    return result


def verify_pilot_sources(cases_path: Path, source_root: Path, version: str | None = None) -> list[dict]:
    return [
        {"task_id": case["task_id"], "sdk": case["sdk"], "files": sorted(case["normal"]),
         "normal_sha256": _snapshot_digest(case["normal"]), "boundary_sha256": _snapshot_digest(case["boundary"])}
        for case in pilot_sources(cases_path, source_root, version)
    ]
