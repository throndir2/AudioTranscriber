# Transcription Providers

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.Providers`, `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Application/AppController.cs`

The transcription provider turns sound into text in the original language. It does not translate the conversation.

| If you want… | Choose… |
| --- | --- |
| A first recording without a cloud account | Local Parakeet if it supports your language. |
| A language outside the Parakeet list | Local Whisper. Allow time for the first model download. |
| To keep speech on your computer | Use a local provider. Leave upload permission off, including for Whisper fallback. |
| To use NVIDIA's hosted service | Read [what gets uploaded](Privacy-and-Uploads.md#nvidia-upload-consent) before you start. |
| Summaries instead of speech recognition | Set up [Notes](Notes-and-Recaps.md) separately. |

A model is a download that helps the app recognize speech. A local NVIDIA graphics card is not the NVIDIA cloud service.
If a local model fails, the app does not silently switch to the cloud.

## Recommended setup for this PC

**Privacy / models > Recommended setup for this PC** reads the CPU, RAM and each
graphics card's memory (integrated GPUs don't count) and plans what fits, like a
self-hosting calculator:

1. Keep 10% of the card (at least 0.8 GB) for the desktop and driver.
2. If templates use an LLM on this PC (Ollama or LM Studio), it gets the GPU first: the
   largest Gemma 4 (26B, 12B, E4B, E2B) that fits. With no room it falls back to E2B on
   the CPU (16 GB+ RAM, slow) or a hosted connection.
3. Parakeet moves to an NVIDIA CUDA 12 GPU only if about 3 GB is still free; otherwise
   it stays on the CPU, which already runs ~15× real time.
4. Whisper gets the leftover: large-v3-turbo on the GPU if 2.5 GB is free, or on the CPU
   with at least 12 threads and 8 GB RAM. Otherwise the plan selects small or base.
   A checkbox runs Whisper on the GPU or CPU.

The figures are planning estimates. The plan selects the default Whisper device and model
when no choice has been saved. **Apply recommended settings** applies available choices
(GPU downloads still ask first);
**Re-check hardware** probes again.

## Local recognizers without audio uploads

Local Parakeet and Local Whisper run recognition on this computer. You can choose either
provider when you create a session. Local Whisper can also use hosted Parakeet for
low-confidence audio, but only when the session has upload consent and a key.

### Local Parakeet, the default

New sessions default to `local-parakeet`: NVIDIA Parakeet TDT 0.6B v3 through
sherpa-onnx on the local CPU. It needs no key and uploads nothing.

The app downloads a 487,170,055-byte int8 ONNX archive on first start, verifies it, and
stores about 640 MiB on disk. It covers 25 European languages: `bg`, `cs`, `da`, `de`,
`el`, `en`, `es`, `et`, `fi`, `fr`, `hr`, `hu`, `it`, `lt`, `lv`, `mt`, `nl`, `pl`,
`pt`, `ro`, `ru`, `sk`, `sl`, `sv`, `uk`.

Historical local comparisons are described in [Benchmarks](Benchmarks.md).
They are not universal quality or speed promises.

## Parakeet on an NVIDIA GPU

If the hardware plan recommends an NVIDIA GPU that can run CUDA 12, it asks before downloading
the CUDA runtime, cuBLAS, cuDNN, ONNX Runtime CUDA build, and the
full-precision model. Requirements are compute capability 6.0+ (GTX 10-series or newer),
4 GB+ GPU memory, and driver 527.41+.

No Docker, admin install, key, or upload consent is involved. If you decline or anything
fails, CPU Parakeet remains available. Change the choice later in **Privacy / models**.

### Local Whisper

Local Whisper is available for languages Parakeet does not support. Its first download
uses the hardware plan's model, or large-v3-turbo when no plan is available.
Large-v3-turbo is 1,624,555,275 bytes. The download starts when a Local Whisper session
needs it. Existing compatible GGML model files can also be selected.

Whisper uses Vulkan when a Vulkan-capable driver is present; otherwise it uses the CPU.
Whisper transcribes every voice in the mix but does not label speakers.

Unsure English Whisper chunks below the default confidence threshold 0.85 are re-checked
by local Parakeet when available, with no upload. If local Parakeet is unavailable,
hosted Parakeet can be used only with NVIDIA consent, a key, and an English session.

## NVIDIA cloud routes

Optional hosted routes are `nvidia-parakeet-tdt-v3`, `nvidia-canary`, and
`nvidia-whisper-large-v3`. Parakeet returns word offsets on the successful documented
route; Canary and hosted Whisper return coarse input intervals. These routes do not
advertise native diarization in this app.

Starting a desktop recording or import with NVIDIA cloud selected and a configured key grants permission for that session. Account quota, endpoint
availability, logging, and terms are NVIDIA's. Authentication, permission, quota, or
resource errors need attention; the app does not silently reroute.

Deep details live in
[docs/providers.md](../providers.md).
