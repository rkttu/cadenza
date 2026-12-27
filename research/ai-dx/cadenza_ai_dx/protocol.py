from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import re


SHA256 = re.compile(r"[0-9a-f]{64}\Z")
DIGEST_IMAGE = re.compile(r"[A-Za-z0-9][A-Za-z0-9._:/-]*@sha256:[0-9a-f]{64}\Z")
REGISTRATION_INPUTS = frozenset({"candidate", "corpus", "hidden", "materials", "pricing", "tool", "settings"})


def read_json(path: Path) -> dict:
    with path.open(encoding="utf-8-sig") as file:
        data = json.load(file)
    if not isinstance(data, dict):
        raise ValueError(f"Expected a JSON object: {path}")
    return data


def digest_file(path: Path) -> str:
    with path.open("rb") as file:
        return hashlib.file_digest(file, "sha256").hexdigest()


def bounded_positive_integer(value: object, minimum: int, maximum: int, field: str) -> int:
    if type(value) is not int or not minimum <= value <= maximum:
        raise ValueError(f"Invalid {field}")
    return value


@dataclass(frozen=True)
class Limits:
    cpu: int
    memory_mb: int
    processes: int
    scratch_mb: int
    timeout_seconds: int
    output_bytes: int

    @classmethod
    def parse(cls, data: dict) -> "Limits":
        return cls(
            bounded_positive_integer(data.get("cpu"), 1, 8, "cpu"),
            bounded_positive_integer(data.get("memoryMb"), 128, 8192, "memoryMb"),
            bounded_positive_integer(data.get("processes"), 8, 512, "processes"),
            bounded_positive_integer(data.get("scratchMb"), 8, 4096, "scratchMb"),
            bounded_positive_integer(data.get("timeoutSeconds"), 1, 180, "timeoutSeconds"),
            bounded_positive_integer(data.get("outputBytes"), 1024, 1048576, "outputBytes"),
        )


@dataclass(frozen=True)
class OfflineStudy:
    study_id: str
    seed: int
    limits: Limits
    config_sha256: str

    @classmethod
    def load(cls, path: Path) -> "OfflineStudy":
        data = read_json(path)
        if type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1 or data.get("mode") != "offline":
            raise ValueError("Only the v1 offline research mode is available.")
        if data.get("origin") != "synthetic":
            raise ValueError("Replay only accepts a synthetic study.")
        return cls.from_data(path, data, "synthetic")

    @classmethod
    def from_data(cls, path: Path, data: dict, origin: str) -> "OfflineStudy":
        study_id = data.get("studyId")
        if not isinstance(study_id, str) or not re.fullmatch(rf"{origin}-[A-Za-z0-9][A-Za-z0-9_-]{{0,63}}", study_id):
            raise ValueError("Invalid studyId")
        isolation = data.get("isolation")
        if not isinstance(isolation, dict):
            raise ValueError("Missing isolation limits.")
        return cls(
            study_id,
            bounded_positive_integer(data.get("seed"), 0, 2**32 - 1, "seed"),
            Limits.parse(isolation),
            digest_file(path),
        )


def _required_label(value: object, field: str) -> None:
    if not isinstance(value, str) or not value.strip() or value.strip().casefold() in {"latest", "tbd", "unknown"}:
        raise ValueError(f"Missing or unpinned {field}")


def verify_registration(path: Path) -> dict:
    """Check fixed inputs on disk without creating an execution or calling a model."""
    data = read_json(path)
    if (type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1
            or data.get("mode") != "offline" or data.get("origin") != "registered"):
        raise ValueError("Expected a v1 offline registration.")
    study = OfflineStudy.from_data(path, data, "registered")
    candidate = data.get("candidate")
    if (not isinstance(candidate, dict)
            or not isinstance(candidate.get("version"), str)
            or not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.-]+)?", candidate["version"])
            or not isinstance(candidate.get("commit"), str) or not re.fullmatch(r"[0-9a-f]{40}", candidate["commit"])):
        raise ValueError("Expected a pinned candidate version and commit.")
    environment = data.get("environment")
    if (not isinstance(environment, dict) or not isinstance(environment.get("image"), str)
            or not DIGEST_IMAGE.fullmatch(environment["image"])):
        raise ValueError("Expected a digest-pinned environment image.")
    for field in ("dotnetSdk", "python", "sqlite", "cpu", "architecture", "osImage", "containerRuntime"):
        _required_label(environment.get(field), field)
    models = data.get("models")
    if not isinstance(models, list) or not models or any(not isinstance(model, dict) for model in models):
        raise ValueError("Missing model snapshots.")
    snapshots: set[tuple[str, str]] = set()
    for model in models:
        for field in ("provider", "snapshot", "size"):
            _required_label(model.get(field), field)
        key = (model["provider"], model["snapshot"])
        if key in snapshots:
            raise ValueError("Duplicate model snapshot.")
        snapshots.add(key)
    budget = data.get("budget")
    if not isinstance(budget, dict):
        raise ValueError("Missing budget.")
    maximum = bounded_positive_integer(budget.get("totalMicros"), 1, 10**12, "totalMicros")
    stage = bounded_positive_integer(budget.get("stageMicros"), 1, maximum, "stageMicros")
    bounded_positive_integer(budget.get("requestMicros"), 1, stage, "requestMicros")
    bounded_positive_integer(budget.get("outputTokens"), 1, 10**6, "outputTokens")
    _required_label(budget.get("currency"), "currency")
    bounded_positive_integer(data.get("maxMissingBps"), 0, 10_000, "maxMissingBps")
    inputs = data.get("inputs")
    if not isinstance(inputs, dict) or set(inputs) != REGISTRATION_INPUTS:
        raise ValueError("Missing fixed inputs.")
    root = path.resolve(strict=True).parent
    for name, item in inputs.items():
        if (not isinstance(item, dict) or not isinstance(item.get("path"), str)
                or not isinstance(item.get("sha256"), str) or not SHA256.fullmatch(item["sha256"])):
            raise ValueError(f"Invalid fixed input: {name}")
        relative = Path(item["path"])
        resolved = (root / relative).resolve(strict=True)
        if (relative.is_absolute() or not resolved.is_relative_to(root) or not resolved.is_file()
                or digest_file(resolved) != item["sha256"]):
            raise ValueError(f"Path or hash mismatch for fixed input: {name}")
        if name == "candidate":
            manifest = read_json(resolved)
            if manifest.get("version") != candidate["version"] or manifest.get("commit") != candidate["commit"]:
                raise ValueError("Registered candidate identity differs from its manifest.")
    return {"study_id": study.study_id, "config_sha256": study.config_sha256,
            "origin": "registered", "inputs_verified": len(inputs)}
