from dataclasses import dataclass
from pathlib import Path
import re

from .candidate import SDK_IDS, CandidateEvidence
from .protocol import SHA256, read_json


CATEGORIES = ("functionality", "regression", "nonfunctional")


@dataclass(frozen=True)
class OfflineGrade:
    task_id: str
    observation_id: str
    sdk_verification_id: str | None
    sdk_status: str
    origin: str
    functionality: str
    regression: str
    nonfunctional: str
    snapshot_sha256: str | None = None


def _matches(expected: dict, observed: dict) -> bool:
    return all(key in observed and type(observed[key]) is type(value) and observed[key] == value
               for key, value in expected.items())


def _grade(
    task_id: str, observation_id: str, required: dict, fields: dict, candidate: CandidateEvidence | None,
    snapshot_sha256: str | None = None, origin: str = "synthetic",
) -> OfflineGrade:
    if (not isinstance(required, dict) or not isinstance(required.get("functionality"), dict)
            or not required["functionality"] or not isinstance(fields, dict) or set(required) - set(CATEGORIES)):
        raise ValueError("Invalid offline grading input.")
    outcomes = []
    for category in CATEGORIES:
        constraints = required.get(category, {})
        if not isinstance(constraints, dict):
            raise ValueError("Invalid offline grading criteria.")
        if not constraints:
            outcomes.append("not-applicable")
        else:
            outcomes.append("passed" if _matches(constraints, fields) else "failed")
    return OfflineGrade(
        task_id, observation_id, candidate.sdk_verification_id if candidate else None,
        candidate.status if candidate else "unverified", origin, *outcomes, snapshot_sha256,
    )


def read_pilot_cases(path: Path) -> list[dict]:
    data = read_json(path)
    cases = data.get("cases")
    if type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1 or data.get("origin") != "synthetic" or not isinstance(cases, list):
        raise ValueError("Only explicitly synthetic pilot observations can be replayed.")
    if any(not isinstance(case, dict) or not isinstance(case.get("sdk"), str) for case in cases):
        raise ValueError("Invalid pilot case.")
    if len(cases) != 5 or {case.get("sdk") for case in cases} != SDK_IDS:
        raise ValueError("Expected one pilot case per SDK.")

    task_ids: set[str] = set()
    for case in cases:
        task_id = case.get("taskId")
        if not _is_pilot_id(task_id) or task_id in task_ids:
            raise ValueError("Missing or duplicate pilot task ID.")
        task_ids.add(task_id)
    return cases


def _is_pilot_id(value: object) -> bool:
    return isinstance(value, str) and re.fullmatch(r"pilot-[a-z][a-z0-9-]{0,47}", value) is not None


def replay(path: Path, candidate: CandidateEvidence | None = None) -> list[OfflineGrade]:
    result = []
    for case in read_pilot_cases(path):
        observations = case.get("observations")
        if not isinstance(observations, dict) or set(observations) != {"normal", "boundary"}:
            raise ValueError("Expected normal and boundary pilot observations.")
        result.extend(_grade(case["taskId"], label, case.get("expected"), observations[label], candidate)
                      for label in sorted(observations))
    return result


def grade_record(observations_path: Path, rubric_path: Path,
                 candidate: CandidateEvidence | None = None) -> list[OfflineGrade]:
    """Grade trusted synthetic observations with a rubric kept outside the observation tree."""
    return _grade_record(observations_path, rubric_path, candidate, "synthetic")


def grade_pilot_capture(observations_path: Path, rubric_path: Path, candidate: CandidateEvidence) -> list[OfflineGrade]:
    """Grade a capture from the CI-owned container collector using the same host-side rules."""
    if candidate.status != "matrix-consumption-verified" or candidate.working_tree_dirty:
        raise ValueError("Isolated pilot capture requires the clean three-OS candidate.")
    return _grade_record(observations_path, rubric_path, candidate, "isolated-pilot")


def _grade_record(observations_path: Path, rubric_path: Path, candidate: CandidateEvidence | None,
                  origin: str) -> list[OfflineGrade]:
    observations_path = observations_path.resolve(strict=True)
    rubric_path = rubric_path.resolve(strict=True)
    if (rubric_path.is_relative_to(observations_path.parent)
            or observations_path.is_relative_to(rubric_path.parent)
            or observations_path.samefile(rubric_path)):
        raise ValueError("Use separate observation and rubric directories.")
    record = read_json(observations_path)
    rubric = read_json(rubric_path)
    for data in (record, rubric):
        if type(data.get("schemaVersion")) is not int or data["schemaVersion"] != 1 or data.get("origin") != origin:
            raise ValueError(f"Only trusted {origin} grading records are accepted in this mode.")
    task_id = record.get("taskId")
    if not _is_pilot_id(task_id) or rubric.get("taskId") != task_id:
        raise ValueError("Mismatched pilot task identity.")
    snapshots = record.get("snapshots")
    if not isinstance(snapshots, dict) or set(snapshots) != {"initial", "final"}:
        raise ValueError("Expected independent initial and final observations.")
    result = []
    for stage in ("initial", "final"):
        snapshot = snapshots[stage]
        digest = snapshot.get("sha256") if isinstance(snapshot, dict) else None
        if not isinstance(digest, str) or not SHA256.fullmatch(digest):
            raise ValueError("Missing or invalid snapshot hash.")
        result.append(_grade(task_id, stage, rubric.get("expected"), snapshot.get("fields"), candidate, digest, origin))
    return result
