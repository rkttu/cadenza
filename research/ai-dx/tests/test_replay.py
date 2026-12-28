from dataclasses import asdict
import json
from pathlib import Path
import tempfile
import unittest

from cadenza_ai_dx.candidate import CandidateEvidence
from cadenza_ai_dx.container_pilot import _fields
from cadenza_ai_dx.grader import grade_pilot_capture, grade_record, replay
from cadenza_ai_dx.pilot import pilot_sources, verify_pilot_sources
from cadenza_ai_dx.protocol import Limits, OfflineStudy
from cadenza_ai_dx.sandbox import container_arguments, require_rootless_limits, require_rootless_podman


ROOT = Path(__file__).resolve().parents[1]
CASES = ROOT / "tests/fixtures/pilot/cases.json"
SOURCES = ROOT.parents[1] / "tests/fixtures"


class ReplayTests(unittest.TestCase):
    def test_five_synthetic_pilots_have_independent_normal_and_boundary_grades(self):
        candidate = CandidateEvidence("a" * 64, "1.0.16-local.1", "1" * 40, True, "packages-verified", ())
        first = replay(CASES, candidate)
        self.assertEqual(first, replay(CASES, candidate))
        self.assertEqual(10, len(first))
        self.assertEqual(5, len({row.task_id for row in first}))
        for row in first:
            self.assertEqual("passed" if row.observation_id == "normal" else "failed", row.functionality)
            self.assertEqual(candidate.sdk_verification_id, row.sdk_verification_id)
            self.assertEqual("packages-verified", row.sdk_status)
            self.assertEqual("synthetic", row.origin)
            self.assertFalse(hasattr(row, "expected"))

    def test_preserves_candidate_independence(self):
        results = replay(CASES)
        self.assertEqual({"unverified"}, {row.sdk_status for row in results})
        self.assertEqual({"passed", "failed"}, {row.functionality for row in results})

    def test_five_source_pairs_match_the_sdk_and_change_the_boundary(self):
        candidate_version = "1.0.16-local.1"
        first = verify_pilot_sources(CASES, SOURCES, candidate_version)
        self.assertEqual(first, verify_pilot_sources(CASES, SOURCES, candidate_version))
        hashes = {row[field] for row in first for field in ("normal_sha256", "boundary_sha256")}
        self.assertEqual(10, len(hashes))
        for pair in pilot_sources(CASES, SOURCES, candidate_version):
            pin = f'#:sdk {pair["sdk"]}@{candidate_version}'
            self.assertEqual(pin, pair["normal"]["app.cs"].splitlines()[0])
            self.assertEqual(pin, pair["boundary"]["app.cs"].splitlines()[0])
            self.assertNotEqual(pair["normal"], pair["boundary"])

    def test_fails_closed_on_pilot_source_drift(self):
        with tempfile.TemporaryDirectory() as directory:
            edited = Path(directory) / "cases.json"
            data = json.loads(CASES.read_text(encoding="utf-8"))
            data["cases"][0]["boundaryEdits"][0]["from"] = "missing"
            edited.write_text(json.dumps(data), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "one known fragment"):
                verify_pilot_sources(edited, SOURCES)

    def test_offline_config_refuses_live_mode_and_invalid_limits(self):
        study = OfflineStudy.load(ROOT / "config/study.example.json")
        self.assertEqual(30, study.limits.timeout_seconds)
        with tempfile.TemporaryDirectory() as temporary:
            path = Path(temporary) / "study.json"
            path.write_text(json.dumps({"schemaVersion": 1, "mode": "live"}), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "offline"):
                OfflineStudy.load(path)
        with self.assertRaisesRegex(ValueError, "cpu"):
            Limits.parse({"cpu": True})

    def test_sandbox_configuration_is_fail_closed(self):
        limits = OfflineStudy.load(ROOT / "config/study.example.json").limits
        with self.assertRaisesRegex(ValueError, "rootless"):
            require_rootless_limits({"SecurityOptions": ["name=seccomp"]})
        info = {"SecurityOptions": ["name=rootless"], "OSType": "linux", "CgroupVersion": "2",
                "MemoryLimit": True, "PidsLimit": True, "CPUCfsQuota": True}
        require_rootless_limits(info)
        for key in ("CPUCfsQuota", "PidsLimit", "MemoryLimit", "OSType", "CgroupVersion"):
            with self.subTest(missing=key), self.assertRaisesRegex(ValueError, "rootless"):
                require_rootless_limits({name: value for name, value in info.items() if name != key})
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            inputs, feed = root / "input", root / "feed"
            inputs.mkdir()
            feed.mkdir()
            image = "mcr.microsoft.com/dotnet/sdk@sha256:" + "a" * 64
            args = container_arguments(image, inputs, feed, limits)
            self.assertEqual("none", args[args.index("--network") + 1])
            self.assertIn("ASPNETCORE_HTTP_PORTS=", args)
            self.assertIn("--read-only", args)
            self.assertEqual("never", args[args.index("--pull") + 1])
            self.assertEqual(str(limits.cpu), args[args.index("--cpus") + 1])
            self.assertEqual(str(limits.processes), args[args.index("--pids-limit") + 1])
            self.assertIn(f"type=bind,source={feed.resolve()},target=/feed,readonly", args)
            self.assertNotIn("docker.sock", " ".join(args))
            with self.assertRaisesRegex(ValueError, "digest"):
                container_arguments("mcr.microsoft.com/dotnet/sdk:latest", inputs, feed, limits)


class SeparateRecordTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.observations = self.root / "collected/observations.json"
        self.rubric = self.root / "rubrics/rubric.json"
        header = {"schemaVersion": 1, "origin": "synthetic", "taskId": "pilot-console"}
        self.record = dict(header, snapshots={
            "initial": {"sha256": "a" * 64, "fields": {"exit": 17, "output": "fixed", "bomFree": False}},
            "final": {"sha256": "b" * 64, "fields": {"exit": 0, "output": "fixed", "bomFree": True}},
        })
        for path in (self.observations, self.rubric):
            path.parent.mkdir()
        self.observations.write_text(json.dumps(self.record), encoding="utf-8")
        self.rubric.write_text(json.dumps(dict(header, expected={
            "functionality": {"exit": 0}, "regression": {"output": "fixed"},
            "nonfunctional": {"bomFree": True},
        })), encoding="utf-8")

    def test_initial_and_final_are_independent_and_report_only_outcomes(self):
        candidate = CandidateEvidence("c" * 64, "1.0.16-local.1", "1" * 40, True, "packages-verified", ())
        grades = grade_record(self.observations, self.rubric, candidate)
        self.assertEqual(grades, grade_record(self.observations, self.rubric, candidate))
        self.assertEqual(["initial", "final"], [row.observation_id for row in grades])
        self.assertEqual(["a" * 64, "b" * 64], [row.snapshot_sha256 for row in grades])
        self.assertEqual(["failed", "passed"], [row.functionality for row in grades])
        self.assertEqual(["passed", "passed"], [row.regression for row in grades])
        self.assertEqual(["failed", "passed"], [row.nonfunctional for row in grades])
        self.assertEqual({candidate.sdk_verification_id}, {row.sdk_verification_id for row in grades})
        report = json.dumps([asdict(row) for row in grades])
        for forbidden in ("expected", "fields", "bomFree", "fixed", "rubric.json"):
            self.assertNotIn(forbidden, report)

    def test_refuses_rubric_from_observation_tree(self):
        exposed = self.observations.parent / "rubric.json"
        exposed.write_bytes(self.rubric.read_bytes())
        with self.assertRaisesRegex(ValueError, "separate"):
            grade_record(self.observations, exposed)

    def test_rejects_invalid_snapshot_and_rejects_real_record(self):
        self.record["snapshots"]["initial"]["sha256"] = "unverified"
        self.observations.write_text(json.dumps(self.record), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "snapshot hash"):
            grade_record(self.observations, self.rubric)
        self.record["origin"] = "registered"
        self.observations.write_text(json.dumps(self.record), encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "trusted synthetic"):
            grade_record(self.observations, self.rubric)

    def test_capture_requires_clean_matrix_and_keeps_rubric_in_its_own_mode(self):
        local = CandidateEvidence("c" * 64, "1.0.16-ci.1", "1" * 40, False,
                                  "local-consumption-verified", ("Linux", "Windows"))
        with self.assertRaisesRegex(ValueError, "clean three-OS"):
            grade_pilot_capture(self.observations, self.rubric, local)
        matrix = CandidateEvidence("c" * 64, "1.0.16-ci.1", "1" * 40, False,
                                   "matrix-consumption-verified", ("Linux", "Windows", "macOS"))
        with self.assertRaisesRegex(ValueError, "trusted isolated-pilot"):
            grade_pilot_capture(self.observations, self.rubric, matrix)
        for path in (self.observations, self.rubric):
            data = json.loads(path.read_text(encoding="utf-8"))
            data["origin"] = "isolated-pilot"
            path.write_text(json.dumps(data), encoding="utf-8")
        self.assertEqual(["failed", "passed"], [
            row.functionality for row in grade_pilot_capture(self.observations, self.rubric, matrix)
        ])


class ContainerCaptureTests(unittest.TestCase):
    def test_podman_requires_a_rootless_linux_host_with_cgroup_v2(self):
        host = {"security": {"rootless": True}, "cgroupVersion": "v2", "os": "linux"}
        require_rootless_podman({"host": host})
        with self.assertRaisesRegex(ValueError, "rootless Linux"):
            require_rootless_podman({"host": dict(host, security={"rootless": False})})

    def test_capture_rejects_candidate_substitution(self):
        digest = "f" * 64
        output = ("candidate_sha256:" + digest + "\nstdout:77u/YQ==\nexit:MTc=\n").encode()
        self.assertEqual({"exitCode": 17, "stdout": "a", "utf8NoBom": False}, _fields(output, "Cadenza", digest))
        with self.assertRaisesRegex(ValueError, "verified candidate SDK"):
            _fields(output, "Cadenza", "0" * 64)
