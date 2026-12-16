# Privacy and Uploads

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against ff3dbe1
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.App/MainWindow.axaml`, `src/SceneQuill.Providers`, `src/SceneQuill.App/AppDiagnostics.cs`, `src/SceneQuill.App/Templates`, `src/SceneQuill.Discord`

SceneQuill is local by default. Recording, retaining originals, importing,
playback, editing, local Parakeet, local Whisper, and local speaker analysis do not
require NVIDIA credentials. Local Whisper can use hosted Parakeet as a low-confidence
fallback only when the session has upload consent and a key.

## Keep a session on this computer

1. Select **Local (private, on this PC)** under **Privacy / models**.
2. Check the transcription model under **Record / import** before starting a new session.
3. Leave upload permission off. For an existing session, check its own permission separately.
4. Skip **Notes** or choose a text model running on this computer. Check automatic tasks too.
5. Turn off voice memory if you do not want the app to recognize speakers in later recordings.
6. Check **Record / import → Write transcript to a live text file**. New setups save plain text under Documents by default.
7. Turn this off or choose a private folder if Documents syncs to a cloud service.

The first model download needs an internet connection. Downloading a model does not send your recording.

![Local transcription selected. The voice memory setting is separate, on the right.](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/privacy-models.png)

## Recording consent

Start capture deliberately and keep the visible recording state in view. Obtain the
permission required for everyone whose audio you record. The app does not start desktop
capture merely because it was opened or because a model was selected.

## NVIDIA upload consent

Starting a desktop recording or import with NVIDIA cloud selected and a configured key permits uploads for the new session.
This includes remembered keys. Entering a key does not change permissions on existing sessions or enable local Whisper uploads.
Use **Privacy / models** to grant or revoke permission on a selected session. Upload permission covers
every enabled track, so separate microphone and output transcription can send both
tracks. Revoking consent stops future submissions; it cannot recall audio already
received.

Only send material permitted by NVIDIA's current endpoint terms. The docs note NVIDIA
material warning against uploading confidential or personal information and describe
logging. Trial access is not a privacy guarantee or unlimited quota.

Missing local models do not cause a cloud upload. The optional low-confidence Whisper
fallback is subject to the same explicit session consent.

## Credentials

Use memory-only keys unless you explicitly choose persistence. Windows protects saved
keys with DPAPI CurrentUser. Linux uses a per-user key under the XDG configuration
directory, normally `~/.config/AudioTranscriber/secret.key`. Keys do not belong in logs, transcripts, examples, model
catalogs, command-line arguments, benchmark output, or environment variables.

The authorized benchmark credential reader takes a configuration path, never a key
argument, and does not print parsed configuration.

## Output templates

Templates send transcript text, always-included files, and any reference text the model
reads to the selected LLM connection. Hosted services such as OpenRouter, NVIDIA Build,
and OpenAI apply their own terms, logging, and quotas. Ollama and LM Studio can run
locally or on another configured host.

Template file tools are read-only and limited to the chosen context folder and
always-included files.

## Discord recordings

Discord voice channels are recorded through your own visible bot, never a user token or
selfbot. Everyone in the channel sees the bot join; get their consent. The bot token is
encrypted in `discord.json` and sent only to Discord.
Discord display names become speaker names, and with **Remember voices** on their voice
prints (embeddings, never audio) are saved in the local voice library. Optional network
help adds a Windows Firewall rule (UAC) and a router UPnP mapping for the voice UDP port
only. See [Discord](Discord.md).

## Diagnostic logs

The app keeps a local log in the data root's `logs` folder. It is never uploaded. It
records app events, status and error messages, and exception details (which can
include file paths, session or device names, and provider error text). The diagnostics
bundle excludes audio, transcript rows, the library database, and settings files.
**Save diagnostics ZIP…** replaces your
Windows profile path and user name; review the ZIP before attaching it to a public
issue.

## Speaker data

Speaker profiles and voice-library entries are local biometric-like voice data:
embeddings, not audio. Store them in the private user data directory. Exports never
include embeddings. Delete voice-library entries from **Privacy / models → Voice
library**.

More detail is in
[docs/privacy.md](../privacy.md).
