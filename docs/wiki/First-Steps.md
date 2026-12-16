# First Steps

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Application/AppController.cs`, `src/SceneQuill.Providers`

Start with a short test before you record something important. You do not need an account or an API key.
If you already have a file, go to [Recording and importing](Recording-and-Importing.md#importing-media).

## Make a first recording

1. [Install SceneQuill](Installing-AudioTranscriber.md) and open it.
2. If the setup wizard appears, choose local transcription. You can reopen it under **Privacy / models → Run setup wizard…**.
3. Open **Record / import**. Give the session a name you will recognize, such as “Sound check”.
4. Choose **Parakeet TDT v3 · Local (CPU)** and a [supported language](Transcription-Providers.md#local-parakeet-the-default).
5. Choose the device you listen through. Select **Include a separate microphone track** to record yourself.
6. Choose **Start recording**. Check for the red **RECORDING** indicator.
7. Say a short sentence such as “The next meeting starts at ten.” Leave a pause.
8. Choose **Stop recording**. Open **Jobs** to see whether the app is still processing the sound.
9. Select “Sound check” on the left. Open **Transcript** and double-click the sentence to hear it.
10. If a word is wrong, edit the text under **Selected line** and choose **Save text**.

**Ready to record:** You can hear your voice and see the sentence in the transcript.
If text is missing, check [the queue](Working-Through-the-Queue.md) before you record again.
For a remote meeting, [check both sides of the call](Recording-a-Call.md).

![Record and import controls with the microphone off. Turn it on to record yourself.](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/record.png)

## What the first session uses

On a new installation, check these choices. The app remembers settings from earlier recordings.

- Output device: the computer's default playback device.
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
