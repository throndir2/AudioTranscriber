"""Check a local task contract and its recorded results. Never run recorded commands."""

import argparse
import json
from pathlib import Path


def unique_fields(pairs):
    fields = {}
    for key, value in pairs:
        if key in fields:
            raise ValueError(f"duplicate field: {key}")
        fields[key] = value
    return fields


def text(value):
    return isinstance(value, str) and value.strip()


def check(task, *, plan=False):
    if not isinstance(task, dict):
        raise ValueError("expected a task object")
    for field in ("goal", "inputs", "output", "constraints"):
        if not text(task.get(field)):
            raise ValueError(f"{field}: expected nonempty text")
    criteria = task.get("done_when")
    if not isinstance(criteria, dict) or not criteria:
        raise ValueError("done_when: expected at least one criterion")
    for key, expected in criteria.items():
        if not text(key) or not text(expected):
            raise ValueError(f"done_when.{key}: supply a name and expected result")
    if plan:
        return

    evidence = task.get("evidence")
    if not isinstance(evidence, dict):
        raise ValueError("expected an evidence object")
    for key, expected in criteria.items():
        proof = evidence.get(key)
        if not isinstance(proof, dict) or not text(proof.get("command")):
            raise ValueError(f"evidence.{key}: missing check command")
        if proof.get("status") != "pass" or proof.get("observed") != expected:
            raise ValueError(f"evidence.{key}: check did not pass or result differs from done_when")
    if extra := evidence.keys() - criteria.keys():
        raise ValueError(f"evidence without a criterion: {', '.join(sorted(extra))}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("task", type=Path)
    parser.add_argument("--plan", action="store_true", help="check only the pre-edit contract")
    args = parser.parse_args()
    try:
        record = json.loads(args.task.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_fields)
        check(record, plan=args.plan)
    except (OSError, ValueError) as error:
        parser.exit(1, f"Task check: {error}\n")
    print("Task contract valid" if args.plan else "Recorded evidence matches all criteria")
