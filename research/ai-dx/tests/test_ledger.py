from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import tempfile
import unittest

from cadenza_ai_dx.ledger import Ledger


class LedgerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.db = Path(self.temp.name) / "ledger.sqlite3"
        self.ledger = Ledger(self.db, 100)

    def test_resume_keeps_reservation_until_idempotent_settlement(self):
        attempt = self.ledger.reserve("one", "initial", 60)
        resumed = Ledger(self.db, 100)
        self.assertEqual(40, resumed.remaining())
        with self.assertRaisesRegex(ValueError, "pending"):
            resumed.reserve("one", "infra-retry", 20)
        resumed.settle("one", attempt, 30, "passed")
        resumed.settle("one", attempt, 30, "passed")
        self.assertEqual(70, resumed.remaining())
        with self.assertRaisesRegex(ValueError, "different settlement"):
            resumed.settle("one", attempt, 31, "passed")

    def test_only_one_infrastructure_retry(self):
        first = self.ledger.reserve("one", "initial", 10)
        self.ledger.settle("one", first, 7, "infrastructure")
        second = self.ledger.reserve("one", "infra-retry", 10)
        self.ledger.settle("one", second, 5, "infrastructure")
        with self.assertRaisesRegex(ValueError, "retry limit"):
            self.ledger.reserve("one", "infra-retry", 10)

    def test_two_repairs_and_budget_conflict(self):
        first = self.ledger.reserve("one", "initial", 10)
        self.ledger.settle("one", first, 10, "failed")
        for _ in range(2):
            repair = self.ledger.reserve("one", "repair", 10)
            self.ledger.settle("one", repair, 10, "failed")
        with self.assertRaisesRegex(ValueError, "retry limit"):
            self.ledger.reserve("one", "repair", 10)
        with self.assertRaisesRegex(ValueError, "Budget"):
            self.ledger.reserve("two", "initial", 71)

    def test_concurrent_reservations_do_not_overspend(self):
        def reserve(slot: str) -> bool:
            try:
                self.ledger.reserve(slot, "initial", 70)
            except ValueError as error:
                self.assertIn("Budget", str(error))
                return False
            return True

        with ThreadPoolExecutor(max_workers=2) as executor:
            accepted = list(executor.map(reserve, ["one", "two"]))
        self.assertEqual(1, accepted.count(True))
        self.assertEqual(30, self.ledger.remaining())
