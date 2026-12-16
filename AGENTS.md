# AudioTranscriber agent bootstrap

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Coding agents
**Last verified:** 2026-12-15 against ae89de8
**Code:** `.github/github-app.yml`, `.github/mcp.json`, `scripts/kb/check_task.py`, `scripts/kb/check_kb.py`

Follow the repository rules in [.github/copilot-instructions.md](.github/copilot-instructions.md).
Use the [source map](docs/README.md) and the [agent workflow](docs/internal/agent-workflow.md).
Before editing, record `goal`, `inputs`, `output`, `constraints` and `done_when` outside Git.
Run `python scripts\kb\check_task.py --plan $task` with the path to that record.

## Knowledge Base First (Required)

Always use the KB when you must find, search, or navigate repository content.
Call `kb_search` on the `repo-kb` MCP server, then open cited sections with `kb_read_section`.
Use their **Code:** lines to select the source. Read only the code needed.
Do not explore with broad grep, glob, directory listings, or file reads.
Use those tools only for exact names that the KB supplied.
If the KB has no answer or a wrong answer, find it in code and fix the page in the same pull request.

## Keep the KB true (Required)

A pull request that changes code, config, scripts, commands, or behavior updates the related KB page.
This includes added, renamed, moved, and deleted items.
Update its **Code:** and **Last verified:** lines and its folder index.
A new feature gets a page or section. Delete a removed feature's page or mark it Superseded.
If no page needs a change, the pull request body states `KB: no change needed` and gives the reason.
Run `python scripts/kb/check_kb.py --diff origin/main` before merge. Fix every error.
Use [the KB contract](docs/internal/knowledge-base.md) and [local check](docs/internal/local-check.md) for details.

## Definition of done

Run the [local checks](docs/internal/agent-workflow.md#choose-the-check-first) for each criterion.
Run `python scripts\kb\check_task.py $task` to check the recorded evidence.
Update the KB and run its check before committing, pushing, and merging.
Always open a pull request. Apply the [model merge policy](.github/copilot-instructions.md#definition-of-done-and-merge), including for releases.
If your model is ineligible or unknown, leave the pull request open for human review and merge.
Follow the [cleanup](docs/cleanup.md) rules. Never run GitHub Actions or hosted validation.
Do not change workflows for KB work.
