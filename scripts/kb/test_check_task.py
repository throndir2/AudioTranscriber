import unittest

from check_task import check


class TaskCheckTests(unittest.TestCase):
    def setUp(self):
        self.task = {
            "goal": "Check the KB", "inputs": "Current diff", "output": "KB report",
            "constraints": "Local only", "done_when": {"errors": "0", "warnings": "0"},
        }

    def test_plan_needs_expected_results_but_not_proof(self):
        check(self.task, plan=True)
        with self.assertRaisesRegex(ValueError, "evidence"):
            check(self.task)
        self.task["done_when"]["errors"] = " "
        with self.assertRaisesRegex(ValueError, "errors"):
            check(self.task, plan=True)

    def test_each_criterion_needs_its_own_matching_proof(self):
        proof = {"command": "python scripts\\kb\\check_kb.py", "observed": "0", "status": "pass"}
        self.task["evidence"] = {"errors": proof}
        with self.assertRaisesRegex(ValueError, "warnings"):
            check(self.task)
        for change in ({"command": ""}, {"observed": "1"}, {"status": "blocked"}):
            self.task["evidence"]["warnings"] = proof | change
            with self.subTest(change=change), self.assertRaisesRegex(ValueError, "warnings"):
                check(self.task)
        self.task["evidence"]["warnings"] = proof
        check(self.task)
