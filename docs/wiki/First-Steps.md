# First Steps

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against 2a42bfe
**Code:** `src/AudioTranscriber.App/MainViewModel.cs`, `src/AudioTranscriber.Application/AppController.cs`, `src/AudioTranscriber.Providers`

The fastest path is: extract the release ZIP, run `AudioTranscriber.App.exe`, and click
**Start recording**.

## What the first session uses

Every field has a working default:

- Output device: the default Windows output endpoint.
- Microphone: your default microphone as a separate track when one exists.
- Echo reduction: on by default, so speaker audio picked up by the mic is removed before mic transcription instead of being transcribed twice.
- Transcription: local **Parakeet TDT v3** on the CPU, with English selected.
- Cloud upload: off. No NVIDIA key, upload consent, or cloud service is needed.

Parakeet also detects 24 other European languages. Use Local Whisper for other
languages.

## Model downloads

On first start, the app downloads and verifies:

- Parakeet TDT v3, a 487,170,055-byte archive that unpacks to about 640 MiB.
- Small speaker-labeling models, about 33.49 MB.

You can record while these download. Audio waits in durable jobs and is processed when
the models are ready. The recommended Local Whisper model downloads only when a Whisper
session needs it. The hardware plan selects its size.

## While recording

The title bar shows a red **RECORDING** state and the recording session name even if you
click another session. Stop recording seals original audio; it does not cancel
transcription. Use **Jobs** to pause, resume, or cancel processing separately.

Open **Transcript** to search, correct text, set speakers, double-click a row to play
it, and export TXT, JSON, SRT, or WebVTT.

## Optional choices

If the hardware plan recommends a supported NVIDIA GPU, the app asks whether to download the CUDA
runtime and full-precision Parakeet model to run Parakeet locally on the
GPU. Declining keeps CPU Parakeet.

With an NVIDIA key configured, starting a desktop recording or import with an NVIDIA cloud provider permits uploads.
Review [Privacy and Uploads](Privacy-and-Uploads.md) first.
