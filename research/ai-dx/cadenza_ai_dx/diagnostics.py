"""Replay trusted diagnostic observations. This module does not execute code or call models."""

import argparse
from dataclasses import asdict
import hashlib
import json
from pathlib import Path

from .grader import _grade
from .protocol import SHA256, bounded_positive_integer, digest_file, read_json


SCENARIOS = {"prompt.console": "ci-select-missing", "agent.binding": "agent-wildcard-host",
             "resolver.aliases": "resolver-unmatched-package"}
REPRODUCTION = {
    "ci-select-missing": ("CandidatePromptFinishesWithoutWaitingForStdin", {"CI": "true", "prompt": "Select", "override": "unset"}),
    "agent-wildcard-host": ("CandidateOnlyStartsWithLoopbackConfiguration", {"HostName": "0.0.0.0", "fixtureBackend": True}),
    "resolver-unmatched-package": ("CandidateDistinguishesAliasDownloadCacheAndFailure", {"version": "1.0.17", "fixture": "invalid package metadata or SDK layout"}),
}
ARMS = ("basic", "improved")


def _digest(data: dict) -> str:
    return hashlib.sha256(json.dumps(data, sort_keys=True, separators=(",", ":")).encode()).hexdigest()


def product_handoff(manifest: Path, runner: Path, checks: Path) -> dict:
    identity = read_json(manifest)
    candidate_sha = digest_file(manifest)
    environment = read_json(runner)
    if not environment.get("dotnetSdk") or environment.get("os") not in {"Windows", "Linux", "macOS"}:
        raise ValueError("Missing SDK or OS in product evidence.")
    entries = []
    for check, scenario in SCENARIOS.items():
        row = read_json(checks / f"{check}.json")
        diagnostic = row.get("diagnostic") or {}
        if (row.get("test") != check or row.get("result") != "passed"
                or row.get("manifestSha256") != candidate_sha or row.get("commit") != identity.get("commit")
                or row.get("version") != identity.get("version") or row.get("os") != environment["os"]
                or diagnostic.get("scenario") != scenario):
            raise ValueError(f"Mismatched product diagnostics: {check}.")
        feedback = {arm: diagnostic.get(arm) for arm in ARMS}
        if any(not isinstance(value, str) or not value or len(value) > 512 or "\n" in value or "\r" in value
               for value in feedback.values()) or feedback["basic"] == feedback["improved"]:
            raise ValueError(f"Expected two bounded public diagnostics: {check}.")
        product_test, fixed_input = REPRODUCTION[scenario]
        snapshot = {"scenario": scenario, "productTest": product_test, "fixedInput": fixed_input,
                    "candidateSha256": candidate_sha, "environmentSha256": _digest(environment),
                    "checkSha256": digest_file(checks / f"{check}.json")}
        entries.append({**snapshot, "failureSnapshotSha256": _digest(snapshot), "feedback": feedback})
    return {"schemaVersion": 1, "origin": "product-diagnostic-handoff", "candidateVersion": identity["version"],
            "commit": identity["commit"], "pairs": entries, "hypothesis": "H5", "actualModelEvaluation": "pending-approval"}


def replay_diagnostics(records: Path, rubric_file: Path) -> dict:
    records, rubric_file = records.resolve(strict=True), rubric_file.resolve(strict=True)
    if rubric_file.is_relative_to(records.parent) or records.is_relative_to(rubric_file.parent):
        raise ValueError("Store private grading rules separately from the replay records.")
    data, rubric = read_json(records), read_json(rubric_file)
    if (data.get("origin") != "synthetic-diagnostics" or data.get("schemaVersion") != 1
            or rubric.get("origin") != "private-diagnostic-rubric" or rubric.get("schemaVersion") != 1):
        raise ValueError("Expected synthetic replay observations and a private diagnostic rubric.")
    maximum = bounded_positive_integer(data.get("maxRepairs"), 1, 2, "maxRepairs")
    budget = bounded_positive_integer(data.get("armBudgetMicrounits"), 1, 100_000_000, "armBudgetMicrounits")
    if data.get("modelSnapshot") != "offline-fixture-v1":
        raise ValueError("Only the fixed offline model recording is supported.")
    configured_cases = data.get("cases")
    if not isinstance(configured_cases, list) or not configured_cases:
        raise ValueError("No diagnostic pairs.")

    rows, seen = [], set()
    for pair in configured_cases:
        task_id, snapshot = pair.get("taskId"), pair.get("failureSnapshotSha256")
        if (not isinstance(task_id, str) or task_id in seen or not isinstance(snapshot, str) or not SHA256.fullmatch(snapshot)
                or set(pair.get("arms", {})) != set(ARMS)):
            raise ValueError("Invalid or duplicate diagnostic pair.")
        seen.add(task_id)
        for arm in ARMS:
            attempts = pair["arms"][arm]
            if not isinstance(attempts, list) or not 1 <= len(attempts) <= maximum:
                raise ValueError("Diagnostic repair limit exceeded.")
            elapsed = cost = 0
            for index, attempt in enumerate(attempts, 1):
                elapsed += bounded_positive_integer(attempt.get("elapsedMs"), 0, 300_000, "elapsedMs")
                cost += bounded_positive_integer(attempt.get("costMicrounits"), 0, 100_000_000, "costMicrounits")
                if cost > budget:
                    raise ValueError("Diagnostic arm exceeds its recorded budget.")
                grade = _grade(task_id, arm, rubric["expected"][task_id], attempt.get("observations"), None,
                               snapshot, "synthetic-diagnostics")
                recovered = grade.functionality == "passed" and grade.regression != "failed"
                if recovered and index != len(attempts):
                    raise ValueError("A recovered arm cannot have later repair attempts.")
            rows.append({**asdict(grade), "recovered": recovered, "elapsedMs": elapsed,
                         "repairRounds": len(attempts), "costMicrounits": cost})
    totals = {}
    for arm in ARMS:
        selected = [row for row in rows if row["observation_id"] == arm]
        successes = sum(row["recovered"] for row in selected)
        total_cost = sum(row["costMicrounits"] for row in selected)
        totals[arm] = {"pairedFailures": len(selected), "recoveries": successes, "recoveryRate": successes / len(selected), "costMicrounits": total_cost,
                       "costPerRecovery": total_cost / successes if successes else None}
    return {"origin": "synthetic-diagnostics", "hypothesis": "H5", "actualModelEvaluation": "pending-approval",
            "rows": rows, "summary": totals}


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path)
    parser.add_argument("runner", type=Path)
    parser.add_argument("checks", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.write_text(json.dumps(product_handoff(args.manifest, args.runner, args.checks), indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
