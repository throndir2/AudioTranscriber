# Troubleshooting / FAQ

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against ff3dbe1
**Code:** `src/SceneQuill.App/AppDiagnostics.cs`, `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Application`

## Start with the symptom

| What you see or hear | What to check first |
| --- | --- |
| I hear the meeting but not my own voice | Check **Include a separate microphone track**. The output device usually does not include your voice. |
| I hear only myself | Match the output device to the one in the call app. [Check both tracks](Recording-a-Call.md). |
| There is audio but no text yet | Select the session and open **Jobs**. Check **Live activity** for downloads. Clear the transcript search and speaker filter. |
| Another session stopped making progress | Check for the red **RECORDING** indicator. [Other jobs can wait](Working-Through-the-Queue.md) while you record. |
| There are more speaker numbers than people | [Listen before merging](Speakers-and-Voice-Library.md#listen-to-numbered-speakers). Fix isolated lines separately. |
| The preview has no audio | Check for a linked recording. A `.vtt` import contains text and times only. |
| A summary describes the wrong meeting | Transcript tasks use the active recording first. When it ends, select the intended session and choose **Update now**. |
| My export includes people I filtered out | The Export button saves the whole session. Right-click the [selected lines](Sharing-a-Transcript.md#save-only-the-selected-lines) instead. |
| The app still uses an AudioTranscriber folder | This is intentional. Keep the folder so SceneQuill can find your [recordings and settings](Data-and-Recovery.md). |

## Reporting a problem (diagnostics ZIP)

Describe what you selected, what you expected and what happened. Include the app version and operating system.
Open **Privacy / models → Diagnostics and bug reports** and choose **Save diagnostics ZIP…** if you need more detail.
Review the contents before you attach anything to a [public GitHub issue](https://github.com/throndir2/Scenequill/issues).
Do not post keys, private recordings or transcripts.
It holds the app's local logs (last 14 days), the updater log, the Activity panel
without transcript lines, and a system summary (version, operating system, .NET, GPU,
FFmpeg, prerequisites, and model status). It does not include the audio, database, or
settings files. The app replaces the user name and profile path in text, but error
messages can contain other sensitive details. Open it to review before sharing.
**Open log folder** shows the raw logs in the data root's `logs`
folder; if the app cannot start, the startup error names that folder.

## The app says FFmpeg is missing

Release ZIPs include FFmpeg/FFprobe in the `ffmpeg` folder. Keep that folder next to
`SceneQuill.App.exe`. Development runs look in the bundled folder, app folder,
PATH, registry PATH, WinGet, Scoop, Chocolatey, and `C:\ffmpeg\bin`.

After fixing FFmpeg, choose **Resume transcription** for sessions whose normalization
paused.

## Local Whisper asks for the Visual C++ runtime

Local Whisper needs Microsoft Visual C++ 2015-2022 x64 runtime 14.40 or newer. The app
checks on startup and can run Microsoft's official installer; approve the Windows
prompt.

## A model is still downloading

Default local models download and verify on first start. You can record while this
happens. Queued jobs run automatically once models are ready. Open **Privacy / models** if a download failed.
For local Parakeet on the CPU, choose **Install / repair CPU model…**. For speaker labels, choose **Install small diarization models…**.

## NVIDIA upload does not start

Check that the session has explicit upload consent, the key is set in **Privacy /
models**, the language/provider combination is supported, and the account has quota and
permission. Revoked consent, authentication, permission, quota, and resource errors stop
future uploads until fixed.

## Speakers are unknown or wrong

Label clear lines manually, then use **Transcript → Speaker names → Fill speakers now**.
Very short, overlapping, noisy, compressed, crowded, similar, or
character-voice speech may stay unknown. Labels are display labels, not verified
identities.

## Playback or transcript seek is not word-perfect

Only routes with word timing can support word-level cues. Coarse text keeps coarse
timing. Playback is one stored track at a time, not a hidden mix.

## Can I run more than one app instance?

Only one process can own a data root. Use `--data-root PATH` with the app or
`-DataRoot PATH` with `Start-App.ps1` for an isolated library.

## Can I edit the live transcript file?

Treat it as read-only. The app rewrites it whenever the transcript changes, so external
edits are overwritten.
