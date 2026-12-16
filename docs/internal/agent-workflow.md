# Local coding-agent workflow

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Contributors and coding agents
**Last verified:** 2026-12-15 against ae89de8
**Code:** `AGENTS.md`, `.github/copilot-instructions.md`, `.github/github-app.yml`, `scripts/kb/check_task.py`, `scripts/kb/test_check_task.py`, `scripts/kb/check_kb.py`, `scripts/Setup.ps1`, `scripts/Test.ps1`, `tests/Release.Tests.ps1`, `scripts/Clean.ps1`

## Record the task before editing

Follow the [repository rules](../../.github/copilot-instructions.md) and the [KB search procedure](knowledge-base.md).
Use the stricter rule if limits differ. Never run GitHub Actions or hosted checks.

Keep one UTF-8 JSON file per task in the local session folder outside Git.
Set `$task` to its full path in PowerShell. Do not include secrets, recordings, or transcripts.
Start with the contract below. Replace the example values with the actual task.

```json
{
  "goal": "Correct a broken KB link",
  "inputs": "The reported link and the current documentation tree",
  "output": "A link to the existing page",
  "constraints": "Documentation only; local checks",
  "done_when": {"links": "KB check: 0 error(s), 0 warning(s)"},
  "evidence": {},
  "history": [],
  "risk": "Low: local link only",
  "next": "Reproduce the link error"
}
```

Give each criterion a unique name and a short, observable expected result.
Run `python scripts\kb\check_task.py --plan $task` before edits. This checks the five contract fields, not completion.
Keep the contract stable. Never weaken a check, remove a criterion, or change an expectation to fit a failure.

## Choose the check first

1. Select the smallest local check that directly measures each criterion. Record its command and expected result.
2. For a bug, reproduce the failure before the fix. Confirm that it fails for the reported reason.
3. Make one focused change. Run the same check again. Compare the observed result with the expected result.
4. Save the command, result, revision or diff, decisions, dead ends, retry count, remaining risk and next step after each attempt.

| Change | Local check from the repository root |
| --- | --- |
| Application or library | Run `.\scripts\Setup.ps1` once per worktree. Use `.\scripts\Test.ps1 -Project $project -Filter $filter` with the affected project and test filter. |
| Release scripts | `pwsh -NoProfile -File .\tests\Release.Tests.ps1` (offline) |
| Task checker | `python -B -m unittest discover -s scripts\kb -p test_check_task.py` |
| Every change | Update the [KB and folder index](knowledge-base.md). Run `python scripts\kb\check_kb.py --diff origin/main` before commit, push and merge. Fix every error. |

Stop a loop on success. Otherwise stop when the same failure occurs twice, after three attempts, or when the budget runs out, whichever comes first.
Do not retry without new evidence. If reproduction or a required check is unavailable, report the gap.
Hand off the expected and observed results, attempts, risk and smallest next step. Do not claim success or merge incomplete work.

## Split work only when necessary

Start with one local loop. Split only at a real dependency boundary.
Give each worker an isolated context, a named output, its inputs, constraints, owned paths, criteria and budget.
Use separate worktrees for concurrent edits. Do not start dependent work until its inputs are ready.
Return the task record with the revision, changed paths, evidence and gaps.
One owner integrates the changes and checks every required result against the combined diff.
Reuse evidence only when its inputs, relevant code, environment and checks still match. Repeat affected checks after integration.

## Check evidence and finish

Keep failed attempts in `history`. For each `done_when` name, put the current result in `evidence` under the same name.
For example, after the local check actually reports zero errors and warnings, the `evidence` object can contain:

```json
{
  "links": {
    "command": "python scripts\\kb\\check_kb.py --diff origin/main",
    "observed": "KB check: 0 error(s), 0 warning(s)",
    "status": "pass"
  }
}
```

Run `python scripts\kb\check_task.py $task` without `--plan`.
The check requires matching names, a nonempty command, `pass` and an exact result match for every criterion.
An invalid record returns exit code 1. The checker never executes commands or proves that a result is true.
Inspect the actual output and diff. A skipped, stale or blocked check is not a pass.

For higher risk, such as recording recovery or updater changes, obtain an independent local review before publication.
Give the reviewer the contract, diff and evidence. Resolve findings and repeat affected checks.
Obtain explicit approval before irreversible actions. A passing check does not grant permission.

On resume, read the record first. Check the worktree, remote branch, pull request and applicable tags or releases before repeating an action.
Record identifiers and outcomes. If the outcome is uncertain, confirm it before retrying.
Inspect workflow triggers before pushing or opening a pull request. Stop if publication would start hosted checks.
Follow the repository changelog rules. Open a pull request against `main` for every change.

## Model merge policy

Check the active model against the [approved lines and version thresholds](../../.github/copilot-instructions.md#definition-of-done-and-merge).
Use the current model catalog or official provider documentation to verify the latest flagship in that line.
The minimum versions do not need an edit for every new release. A new smaller variant does not replace a flagship.
Only eligible models may squash-merge their own checked pull requests without review. Verify the merge commit on remote `main`.
All other models must leave the pull request open for human review and merge. Treat an unknown model as unlisted.
Do not enable automatic merging or ask another agent to merge on your behalf. This also applies to release pull requests.
These instructions govern agent behavior, not GitHub branch permissions.
Follow the [worktree cleanup procedure](../cleanup.md#cleanps1) even when blocked.
