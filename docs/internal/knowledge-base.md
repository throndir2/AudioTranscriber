# Knowledge base contract

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Contributors and coding agents
**Last verified:** 2026-12-15 against d32ca08
**Code:** `.github/mcp.json`, `.github/github-app.yml`, `.github/copilot-instructions.md`, `AGENTS.md`, `scripts/Setup.ps1`, `scripts/kb/check_kb.py`, `scripts/kb/test_check_kb.py`, `docs/internal/repo-kb-eval.json`, `scripts/Publish-Wiki.ps1`

## Find code through the knowledge base

Use `repo-kb` to search the Markdown pages in this repository.
Call `kb_search` with the question, then call `kb_read_section` for the cited sections.
Use the page's **Code:** paths to select the source files.
Read only the source needed for the change.
If the search has no answer, use the code to find it and update the page.

The tool uses local keyword search and CPU embeddings. It does not send repository text to a hosted service.
Node.js 20 or later and git are required. No separate package installation is required.
Run `npx -y github:throndir2/repo-kb index` from the repository root to refresh the index.
`Setup.ps1 -InstallKnowledgeBase` also indexes the repository.

## Page contract

Each Markdown page starts with an H1 title, followed by these fields:

```markdown
**Status:** Implemented
**Last Updated:** YYYY-MM-DD
**Audience:** Users or contributors
**Last verified:** YYYY-MM-DD against <short sha>
**Code:** `src/Area/File.cs`, `scripts/Tool.ps1`
```

Use one status: Implemented, Partial, Planned, or Superseded.
Use **Partial** when some described work is not implemented.
A page about implemented code must list its main existing source paths in **Code:**.
Use repository-relative file or folder paths without wildcards. Separate paths with commas.
Keep path text inside backticks. Use forward slashes in Markdown links and Code metadata for portable Git paths.
A folder path covers its files and child folders.
The verification SHA identifies the source revision inspected, not the commit that added the verification field.
Do not update verification fields without checking the related claims.

Describe the code that exists today. Put unbuilt design only under a **Planned** heading.
Mark historical results as historical evidence, not current acceptance results.
Do not report a hardware test or hosted test as passed without evidence.

## Folder indexes and generated pages

Each folder's `README.md` lists every Markdown page and immediate subfolder.
Each link has one line that states the question it answers.
List data files when they help explain a page. Image files do not need separate page entries.
Generated output folders are not part of the KB.

Scripts must regenerate generated pages. Do not edit generated pages by hand.
The checked-in pages are currently maintained source documents, not generated output.
Edit `docs/wiki`, not the public wiki. After merge, run `.\scripts\Publish-Wiki.ps1` from the merged revision.
It skips the folder index, removes contributor metadata and converts links for GitHub Wiki.
It leaves unrelated pages in place. Check the published Home page and links after a page rename.

## Keep the source of truth current

`AGENTS.md` is the short bootstrap. It points to the existing repository rules and the top-level documentation map.
The Copilot instructions and app merge policy require KB-first navigation and the local check.

Update the page, Code map, verification field, and folder index in the same pull request as the related change.
If documentation needs no change, state `KB: no change needed` and give the reason in the pull request body.
Run `python scripts/kb/check_kb.py --diff origin/main` before merging. Fix every error.
See [the local check](local-check.md) for path, index, and changed-source checks.

## Search quality

The evaluation uses real repository questions with expected page paths.
The [evaluation set](repo-kb-eval.json) has 32 questions about the implemented systems and contributor workflow.
Each entry has a `q` question and an `expect` array of acceptable document paths.
Run `npx -y github:throndir2/repo-kb eval docs/internal/repo-kb-eval.json` from the repository root.
The default mode uses keyword search and local embeddings together.

The initial evaluation, before the documentation audit, gave hit@1 78.1%, hit@3 93.8%, and hit@5 96.9%.
The audited pages place all 32 expected answers in the top three results.

The final local hybrid evaluation on 2026-11-14 gave these results:

| Questions | hit@1 | hit@3 | hit@5 |
| --- | --- | --- | --- |
| 32 | 81.3% | 100% | 100% |

A hit means that at least one expected page appears in the first one, three, or five results.
These results measure page retrieval, not the correctness of every statement on a page.
The audit added missing Linux audio, application, and storage coverage.
It also corrected stale claims and kept historical benchmark evidence separate from current behavior.
