# Releasing

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against dd5510f
**Code:** `scripts/Release.ps1`, `scripts/Publish.ps1`, `installer`, `.github/workflows/release.yml`

Releases are built, packaged, tagged, and published **locally** with `scripts/Publish.ps1`
and `scripts/Release.ps1`. Do not run GitHub Actions workflows (the repository is on a free
plan). `.github\workflows\release.yml` has no tag-push trigger, so pushing a release tag
never consumes GitHub Actions minutes.

## Release notes (CHANGELOG.md)

Release notes come from `CHANGELOG.md`. Every user-facing change adds a one-line bullet
under `## Unreleased` (`### Added`, `### Changed`, `### Fixed` or `### Removed`) in the
same pull request, ending with the PR number. To release, move those entries under a new
`## vX.Y.Z - YYYY-MM-DD` heading (leave an empty `## Unreleased` above it), merge that to
`main`, then run the local release steps in `docs/releases.md`.

`Release.ps1` copies that section into the GitHub Release body. The manual-run tag step
and the `Prepare` phase fail before tagging or building if the version has no non-empty
section, so a release never ships without notes.

## Triggers

The workflow runs on pushed tags matching `v*` and on manual dispatch. Release scripts
accept `vMAJOR.MINOR.PATCH` and SemVer prereleases such as `v1.2.3-rc.1`; build metadata
is rejected.

Manual release:

```powershell
gh workflow run release.yml --ref main
```

The manual workflow can take an optional version. If omitted, it bumps the patch of the
highest existing stable `vX.Y.Z` tag. It creates the tag on the selected branch's
current commit, then builds and publishes. Existing tags are reused only if already
pointing to that commit.

## What the job does

The job checks out the exact event revision, installs the packagers (`nsis`, `rpm`), sets up
the SDK from `global.json`, restores cached locked packages, runs `Publish.ps1` twice
(self-contained `win-x64` and `linux-x64` app/worker), then uses `Release.ps1` to package
and publish release assets.

It does not install or execute the app, run tests, run benchmarks, or build ordinary CI.

## Assets

From v0.2.18, releases use these filenames, each with a matching `.sha256`:

- `Scenequill-<tag>-win-x64.zip` (portable; also what Windows auto-update downloads)
- `Scenequill-<tag>-win-x64-setup.exe` (NSIS per-user installer, `installer\windows`)
- `Scenequill-<tag>-linux-x64.tar.gz` (with `install.sh`/`uninstall.sh`; Linux home-folder auto-update)
- `scenequill_<version>_amd64.deb` (written by `Release.ps1` itself, no `dpkg-deb` needed)
- `scenequill-<version>-1.x86_64.rpm` (needs `rpmbuild`; skipped with a warning on hosts without it)

For older updaters, the publisher also copies each download except the setup program under its AudioTranscriber filename.
Each copy has the same digest and its own checksum file.

The ZIP, setup executable, tarball, `.deb`, and `.rpm` all contain the complete distribution
and `BUILD-PROVENANCE.json`, which the in-app updater reads to find the installed version. They
omit model weights, credentials, recordings, databases, tool caches, other platforms'
natives, and raw public benchmark transcripts/data. The `.deb`/`.rpm` install to
`/opt/audiotranscriber` with `/usr/bin/audiotranscriber`, a desktop entry, hicolor icons and
AppStream metadata, and declare the system libraries they need.

The in-app updater depends on these names and verifies the download against the available
GitHub digest and checksum file. At least one checksum source is required.

## Local release tests

Run offline release script tests with:

```powershell
pwsh -NoProfile -File .\tests\Release.Tests.ps1
```

More detail is in
[docs/releases.md](../releases.md).
