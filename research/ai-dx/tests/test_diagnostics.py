import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from cadenza_ai_dx.diagnostics import SCENARIOS, product_handoff, replay_diagnostics
from cadenza_ai_dx.protocol import digest_file


FIXTURES = Path(__file__).resolve().parent / "fixtures"


class DiagnosticTests(unittest.TestCase):
    def test_replays_paired_repairs_and_charges_failed_arms(self):
        with TemporaryDirectory() as work:
            private = Path(work) / "private"
            private.mkdir()
            rubric = private / "rubric.json"
            rubric.write_text(json.dumps({"schemaVersion": 1, "origin": "private-diagnostic-rubric", "expected": {
                "diagnostic-prompt": {"functionality": {"exitCode": 0}, "regression": {"previousBehavior": True}},
                "diagnostic-agent": {"functionality": {"loopbackReady": True}, "regression": {"previousBehavior": True}},
            }}), encoding="utf-8")
            path = FIXTURES / "diagnostic-pairs.json"
            first = replay_diagnostics(path, rubric)
            self.assertEqual(first, replay_diagnostics(path, rubric))
            self.assertEqual(40, first["summary"]["basic"]["costPerRecovery"])
            self.assertEqual(10.5, first["summary"]["improved"]["costPerRecovery"])
            self.assertEqual([2, 1, 1, 1], [row["repairRounds"] for row in first["rows"]])
            self.assertEqual([240, 85, 135, 75], [row["elapsedMs"] for row in first["rows"]])
            self.assertFalse(first["rows"][2]["recovered"])
            self.assertNotIn("previousBehavior", json.dumps(first))
            self.assertEqual("pending-approval", first["actualModelEvaluation"])
            invalid = json.loads(path.read_text(encoding="utf-8"))
            invalid["maxRepairs"] = 1
            public = Path(work) / "public"
            public.mkdir()
            records = public / "bad-limits.json"
            records.write_text(json.dumps(invalid), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "repair limit"):
                replay_diagnostics(records, rubric)

    def test_product_handoff_rejects_evidence_from_another_candidate(self):
        with TemporaryDirectory() as work:
            root = Path(work)
            manifest, runner = root / "manifest.json", root / "runner.json"
            manifest.write_text(json.dumps({"version": "1.0.17-local.1", "commit": "a" * 40}), encoding="utf-8")
            runner.write_text(json.dumps({"os": "Windows", "dotnetSdk": "10.0.405"}), encoding="utf-8")
            for check, scenario in SCENARIOS.items():
                row = {"test": check, "os": "Windows", "result": "passed", "version": "1.0.17-local.1", "commit": "a" * 40,
                       "manifestSha256": digest_file(manifest), "diagnostic": {"scenario": scenario, "basic": "Failure", "improved": "Set a required value."}}
                (root / f"{check}.json").write_text(json.dumps(row), encoding="utf-8")
            handoff = product_handoff(manifest, runner, root)
            self.assertEqual(3, len(handoff["pairs"]))
            self.assertEqual(3, len({row["failureSnapshotSha256"] for row in handoff["pairs"]}))
            manifest.write_text(manifest.read_text() + "\n", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Mismatched"):
                product_handoff(manifest, runner, root)
