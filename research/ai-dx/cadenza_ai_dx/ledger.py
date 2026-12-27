from contextlib import contextmanager
from pathlib import Path
import sqlite3


class Ledger:
    """Local accounting for offline replay. Amounts are nonnegative integer microunits."""

    def __init__(self, path: Path, budget: int):
        if type(budget) is not int or budget < 0:
            raise ValueError("Budget must use nonnegative integer microunits.")
        self.path = path
        self.budget = budget
        with self._transaction() as db:
            db.execute("CREATE TABLE IF NOT EXISTS budget (id INTEGER PRIMARY KEY CHECK (id = 1), amount INTEGER NOT NULL)")
            db.execute("INSERT OR IGNORE INTO budget VALUES (1, ?)", (budget,))
            (recorded_budget,) = db.execute("SELECT amount FROM budget WHERE id = 1").fetchone()
            if recorded_budget != budget:
                raise ValueError("The budget differs from the existing ledger.")
            db.execute("""
                CREATE TABLE IF NOT EXISTS attempts (
                    slot TEXT NOT NULL, seq INTEGER NOT NULL, kind TEXT NOT NULL,
                    reserved INTEGER NOT NULL, charged INTEGER, outcome TEXT,
                    PRIMARY KEY (slot, seq)
                )
                """)

    @contextmanager
    def _transaction(self):
        db = sqlite3.connect(self.path, isolation_level=None)
        try:
            db.execute("BEGIN IMMEDIATE")
            yield db
            db.commit()
        except BaseException:
            db.rollback()
            raise
        finally:
            db.close()

    @staticmethod
    def _remaining(db: sqlite3.Connection, budget: int) -> int:
        (used,) = db.execute("SELECT COALESCE(SUM(COALESCE(charged, reserved)), 0) FROM attempts").fetchone()
        return budget - used

    def remaining(self) -> int:
        with self._transaction() as db:
            return self._remaining(db, self.budget)

    def reserve(self, slot: str, kind: str, maximum: int) -> int:
        if not slot or kind not in {"initial", "repair", "infra-retry"} or type(maximum) is not int or maximum < 0:
            raise ValueError("Invalid reservation.")
        with self._transaction() as db:
            history = db.execute("SELECT kind, outcome FROM attempts WHERE slot = ? ORDER BY seq", (slot,)).fetchall()
            if not history and kind != "initial":
                raise ValueError("The first attempt must be initial.")
            if history:
                _, outcome = history[-1]
                if outcome is None:
                    raise ValueError("Reconcile the pending attempt first.")
                if (kind == "initial" or outcome == "passed"
                        or (kind == "repair" and (outcome != "failed" or sum(k == kind for k, _ in history) >= 2))
                        or (kind == "infra-retry" and (outcome != "infrastructure" or any(k == kind for k, _ in history)))):
                    raise ValueError("Attempt order or retry limit violated.")
            if maximum > self._remaining(db, self.budget):
                raise ValueError("Budget cannot reserve this attempt.")
            sequence = len(history) + 1
            db.execute("INSERT INTO attempts VALUES (?, ?, ?, ?, NULL, NULL)", (slot, sequence, kind, maximum))
            return sequence

    def settle(self, slot: str, sequence: int, charged: int, outcome: str) -> None:
        if type(charged) is not int or charged < 0 or outcome not in {"passed", "failed", "infrastructure"}:
            raise ValueError("Invalid attempt outcome.")
        with self._transaction() as db:
            current = db.execute("SELECT charged, outcome FROM attempts WHERE slot = ? AND seq = ?", (slot, sequence)).fetchone()
            if current is None:
                raise ValueError("Unknown attempt.")
            if current == (charged, outcome):
                return
            if current != (None, None):
                raise ValueError("Attempt already has a different settlement.")
            db.execute("UPDATE attempts SET charged = ?, outcome = ? WHERE slot = ? AND seq = ?",
                       (charged, outcome, slot, sequence))
