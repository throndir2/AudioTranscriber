# Application orchestration

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Contributors
**Last verified:** 2026-12-15 against 6947a9e
**Code:** `src/SceneQuill.Application`, `src/SceneQuill.Application/AppController.cs`, `src/SceneQuill.Application/SpeakerBudget.cs`, `src/SceneQuill.Core`, `src/SceneQuill.App`, `src/SceneQuill.Storage/LibraryStore.cs`, `tests/SceneQuill.Application.Tests/ControllerTests.cs`

`SceneQuill.Application` coordinates a session from capture or import
through transcription, speaker analysis, playback, and export. The desktop
window and headless MCP tools use this application layer.

## Service boundaries

`IAppController` is the application-facing contract used by the desktop view
models. `AppController` implements it and owns the session operations, selected
provider settings, job scheduling, cloud-consent checks, and speaker updates.
The controller receives audio and provider services through constructor
parameters, so tests can supply controlled implementations.

`SceneQuill.Core` defines the shared records and service contracts. For
example, `IAudioCaptureService` starts and stops capture, while
`IMediaNormalizer` prepares local audio and `IAudioPlaybackService` plays a
track. Core types describe tracks, chunks, provider requests, transcript
segments, and session-time coordinates. The UI and platform audio code stay
outside Core.

## Recording and transcription flow

1. The controller creates a session and its output and optional microphone
   tracks, then starts the capture service.
2. Sealed native chunks are registered in the library. The media normalizer
   reads them and writes bounded mono PCM16 chunks at 16 kHz.
3. The controller queues recognition work for the session's selected provider.
   When diarization models are available, it also queues local speaker work.
4. During capture, both schedulers claim only jobs for the recording session.
   The controller checks the session again after the database claim.
   The controller invokes the selected service, records the
   response, and commits transcript rows or speaker data. `ResplitSessionAsync`
   can also switch an existing session to a newly selected provider before
   re-transcribing.
5. Transcript-change events tell the desktop view models to refresh. The controller checks upload permission for each session.

When recording starts, older local Whisper and speaker jobs can yield. Active Parakeet and hosted requests can finish.
Interrupted local jobs return to the queue without using a retry. A revoked lease cannot undo a manual pause or cancellation.
Stopping capture releases the other sessions. Closing cancels local processing after sealing capture.
Hosted requests, including active NVIDIA rechecks of Whisper results, retain their 65-second grace period.

This flow does not select another provider after a general provider failure.
Local Whisper has the separately documented, consent-gated low-confidence
fallback in [ASR providers](providers.md#low-confidence-fallback-for-local-whisper).

## Speaker worker budget

The speaker scheduler starts conservatively and reevaluates between batches.
It allows one two-thread worker per six logical CPUs (minimum one, maximum four).
Recording, CPU transcription, unknown or high CPU load (65% or more), or less than
2 GiB of available physical memory limit it to one. Unavailable readings default to one.
At 45% CPU load, during GPU transcription, or with limited graphics headroom,
it allows at most two. These limits apply to queued speaker windows, not the
separate transcription or manual voice enrollment processes.

## Desktop and MCP entry points

The Avalonia app creates `AppController` for its desktop window. The
`--mcp` startup option instead creates the same controller for the headless
MCP server. The separate UI MCP tool operates the real desktop app through
Windows UI Automation. See [MCP hooks](mcp.md).

The service boundaries are implementation details, not a promise that every
operation runs in a separate process. Speaker inference uses the owned worker
process described in [local speaker diarization](diarization.md). The controller
invokes the ASR services; some inference paths use native libraries in-process.
