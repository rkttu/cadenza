import json
from pathlib import Path
import tempfile
import unittest

from cadenza_ai_dx.protocol import OfflineStudy, REGISTRATION_INPUTS, digest_file, verify_registration


class RegistrationTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.path = self.root / "study.json"
        example = Path(__file__).resolve().parents[1] / "config/study.example.json"
        self.data = json.loads(example.read_text(encoding="utf-8"))
        candidate = {"version": "1.0.16-fixture.1", "commit": "a" * 40}
        inputs = {}
        for name in REGISTRATION_INPUTS:
            path = self.root / f"{name}.json"
            path.write_text(json.dumps(candidate if name == "candidate" else {"fixture": name}), encoding="utf-8")
            inputs[name] = {"path": path.name, "sha256": digest_file(path)}
        self.data.update(
            origin="registered", studyId="registered-fixture", candidate=candidate, inputs=inputs,
            models=[{"provider": "fixture", "snapshot": "fixture-1", "size": "small"}],
            environment={"image": "fixture@sha256:" + "a" * 64, "dotnetSdk": "10.0.405",
                         "python": "3.12.12", "sqlite": "3.50.0", "cpu": "fixture", "architecture": "x86_64",
                         "osImage": "fixture-1", "containerRuntime": "fixture-1"},
            budget={"currency": "USD", "totalMicros": 100, "stageMicros": 80, "requestMicros": 20, "outputTokens": 10},
            maxMissingBps=100,
        )

    def save(self):
        self.path.write_text(json.dumps(self.data), encoding="utf-8")

    def test_checks_pins_offline_and_separates_study_identities(self):
        self.save()
        result = verify_registration(self.path)
        self.assertEqual("registered-fixture", result["study_id"])
        self.assertEqual(7, result["inputs_verified"])
        self.assertEqual(digest_file(self.path), result["config_sha256"])
        with self.assertRaisesRegex(ValueError, "synthetic"):
            OfflineStudy.load(self.path)
        self.data["studyId"] = "synthetic-fixture"
        self.save()
        with self.assertRaisesRegex(ValueError, "studyId"):
            verify_registration(self.path)

    def test_rejects_changed_pinned_inputs(self):
        self.save()
        (self.root / "hidden.json").write_text("{}", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "hash mismatch.*hidden"):
            verify_registration(self.path)

    def test_rejects_unpinned_model_and_excessive_request(self):
        self.data["models"][0]["snapshot"] = "latest"
        self.save()
        with self.assertRaisesRegex(ValueError, "snapshot"):
            verify_registration(self.path)
        self.data["models"][0]["snapshot"] = "fixture-1"
        self.data["budget"]["requestMicros"] = 81
        self.save()
        with self.assertRaisesRegex(ValueError, "requestMicros"):
            verify_registration(self.path)
