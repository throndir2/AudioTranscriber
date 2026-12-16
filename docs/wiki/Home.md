# SceneQuill user guide

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App`, `src/SceneQuill.Application`, `installer`

<img src="https://raw.githubusercontent.com/throndir2/Scenequill/main/src/SceneQuill.App/Assets/AppIcon.png" alt="SceneQuill icon" width="96">

SceneQuill turns speech into searchable text on Windows and Linux. You can record a call or open a file you already have.
You can do both without a cloud account. Get permission before you record anyone.

**New here?** [Download SceneQuill](https://github.com/throndir2/Scenequill/releases/latest) · [Choose an installer](Installing-AudioTranscriber.md) · [Make a first recording](First-Steps.md)

## What do you want to do?

| I want to… | Start here |
| --- | --- |
| Record my voice and the other people on a call | [Check both sides of a call](Recording-a-Call.md) |
| Record a Discord server with names already attached | [Set up a Discord recording](Discord.md) |
| Use audio, video or captions I already have | [Import a file](Recording-and-Importing.md#importing-media) |
| Find out who “Speaker 17” is | [Listen and name speakers](Speakers-and-Voice-Library.md#listen-to-numbered-speakers) |
| Keep editing while new lines arrive | [Work through the queue](Working-Through-the-Queue.md) |
| Turn a discussion into decisions or a game recap | [Make and review notes](Notes-and-Recaps.md) |
| Send text to a friend or add subtitles to a video | [Choose a file to share](Sharing-a-Transcript.md) |
| Keep a private session on my computer | [Check what leaves the computer](Privacy-and-Uploads.md) |
| Fix missing voices, stalled work or an empty transcript | [Find the symptom](Troubleshooting-FAQ.md) |

<img src="https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/transcript.png" alt="A transcribed game session with every line labeled by speaker">

## Find your way around

A **session** holds one recording or import and its transcript. Select a session on the left to review it.
The red **RECORDING** indicator names the session that is still recording, even if you select a different one.

**Record / import** collects sound. **Jobs** shows what still needs work. **Transcript** lets you listen, correct words and name speakers.
**Notes** makes optional summaries. **Privacy / models** controls downloads, voice memory, uploads and updates.

## Using SceneQuill

| Page | What it helps with |
| --- | --- |
| [Installing](Installing-AudioTranscriber.md) | Windows installer, Linux packages, portable downloads and prerequisites. |
| [First Steps](First-Steps.md) | The default first recording: output, microphone, local Parakeet, models, and consent. |
| [Recording and Importing](Recording-and-Importing.md) | Recording output/mic audio, importing media or WebVTT transcripts, phrase pauses, and live activity. |
| [Transcripts and Search](Transcripts-and-Search.md) | Searching, correcting, playing, exporting, and mirroring transcripts to a live file. |
| [Speakers and Voice Library](Speakers-and-Voice-Library.md) | Naming speakers, filling speakers, remembering voices, and merging names. |
| [Managing Sessions](Managing-Sessions.md) | Continuing recordings, merging, deleting, re-transcribing, and job controls. |
| [Output Templates](Output-Templates.md) | LLM-generated notes, summaries, file context, and output files. |
| [Transcription Providers](Transcription-Providers.md) | Local Parakeet/Whisper, NVIDIA cloud routes, GPU Parakeet, and CUDA downloads. |
| [Discord](Discord.md) | Recording Discord server voice channels with your own bot, speakers named per user. |
| [Privacy and Uploads](Privacy-and-Uploads.md) | Upload consent, credentials, local models, output templates, and participant metadata. |
| [Data and Recovery](Data-and-Recovery.md) | Data root contents, backups, originals, recovery, and isolated libraries. |
| [Updates and Closing](Updates-and-Closing.md) | Self-updates, restart-to-update, and safe shutdown. |
| [Limits and Known Gaps](Limits-and-Known-Gaps.md) | Documented limits around timing, diarization, Discord, and validation. |
| [Troubleshooting / FAQ](Troubleshooting-FAQ.md) | Common fixes from the shipped docs. |

## For developers

Start with [Developer Guide](Developer-Guide.md), then [Architecture and
Conventions](Architecture-and-Conventions.md), [MCP Hooks](MCP-Hooks.md), [Validation and
Testing](Validation-and-Testing.md), [Benchmarks](Benchmarks.md), and [Releasing](Releasing.md).
