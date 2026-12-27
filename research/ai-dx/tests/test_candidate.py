from pathlib import Path
import json
import tempfile
import unittest
import zipfile

from cadenza_ai_dx.candidate import PACKAGE_IDS, verify_candidate
from cadenza_ai_dx.protocol import digest_file


class CandidateTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.manifest_path = self.root / "candidate-manifest.json"
        self.manifest = {
            "schemaVersion": 1, "version": "1.0.16-offline.1", "commit": "a" * 40,
            "runId": "synthetic-run", "runAttempt": 1, "dotnetSdk": "10.0.405",
            "workingTreeDirty": True, "packages": [],
        }
        version = self.manifest["version"]
        commit = self.manifest["commit"]
        for name in sorted(PACKAGE_IDS):
            filename = f"{name}.{version}.nupkg"
            path = self.root / filename
            with zipfile.ZipFile(path, "w") as archive:
                archive.writestr(f"{name}.nuspec", (
                    f'<package><metadata><id>{name}</id><version>{version}</version>'
                    f'<repository commit="{commit}"/></metadata></package>'
                ))
            self.manifest["packages"].append(dict(id=name, version=version, commit=commit,
                                                 file=filename, sha256=digest_file(path)))
        self.manifest_path.write_text(json.dumps(self.manifest), encoding="utf-8")

    def test_pack_and_single_os_are_distinct(self):
        evidence = verify_candidate(self.root)
        self.assertEqual("packages-verified", evidence.status)
        self.assertTrue(evidence.working_tree_dirty)
        summary = {
            key: self.manifest[key] for key in ("schemaVersion", "version", "commit", "runId", "runAttempt", "workingTreeDirty")
        }
        summary.update(manifestSha256=evidence.sdk_verification_id, completeMatrix=False, sdkCombinations=5,
                       agentApiChecks=2, results=[{"os": "Windows", "dotnetSdk": "10.0.405",
                                                  "tests": {"unit": 4, "package": 14}}])
        path = self.root / "summary.json"
        path.write_text(json.dumps(summary), encoding="utf-8")
        linked = verify_candidate(self.root, path)
        self.assertEqual("local-consumption-verified", linked.status)
        self.assertEqual(("Windows",), linked.operating_systems)
        summary["manifestSha256"] = "0" * 64
        path.write_text(json.dumps(summary), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "does not match"):
            verify_candidate(self.root, path)

    def test_missing_archive_is_rejected(self):
        (self.root / self.manifest["packages"][0]["file"]).unlink()
        with self.assertRaisesRegex(ValueError, "Missing or changed"):
            verify_candidate(self.root)

    def test_changed_archive_hash_is_rejected(self):
        with (self.root / self.manifest["packages"][0]["file"]).open("ab") as file:
            file.write(b"changed")
        with self.assertRaisesRegex(ValueError, "Missing or changed"):
            verify_candidate(self.root)
