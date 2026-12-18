# SceneQuill knowledge base

**Status:** Implemented
**Last Updated:** 2026-12-17
**Audience:** Users, contributors, and coding agents
**Last verified:** 2026-12-17 against a1cd0a4
**Code:** `SceneQuill.slnx`, `src/SceneQuill.App/MainWindow.axaml.cs`, `src/SceneQuill.App/WindowsAppIdentity.cs`, `src/SceneQuill.App/TranscriptPresentation.cs`, `src/SceneQuill.Application/SpeakerBudget.cs`, `src/SceneQuill.App/Templates/TemplateModels.cs`, `src/SceneQuill.Storage/TranscriptExporter.cs`

Start with a question in `repo-kb`. Read the cited section and follow its **Code:** paths to the source.
The pages describe implemented behavior. Sections marked Planned describe work that is not built.

## Page map

- [Audio](audio.md): How do capture, normalization, archive recovery, and playback work?
- [Application](application.md): How do live recording, device changes and shutdown affect queued work?
- [Benchmark procedure](benchmark.md): How does the local model comparison run?
- [Cleanup](cleanup.md): Which generated files can a contributor remove safely?
- [Diarization](diarization.md): How are voices remembered, and how does the [speaker queue](diarization.md#speaker-queue-and-rechecks) leave room for a virtual tabletop?
- [MCP](mcp.md): How do agents connect to an open desktop, change models, write notes and [run Live AI Tasks](mcp.md#live-ai-tasks)?
- [Privacy](privacy.md): When can audio leave the computer, and where are credentials stored?
- [Providers](providers.md): How do local and hosted speech providers process recognition requests?
- [Releases](releases.md): How are SceneQuill downloads, the MIT license and third-party notices packaged?
- [Storage](storage.md): How do SQLite transactions store sessions, jobs, transcripts, and voice profiles, and how is an already-open library reported?
- [Usage](usage.md): How do I find the running app on the [taskbar](usage.md#layout), record, transcribe, [preview and name speakers while the queue runs](usage.md#setting-who-is-speaking), run scene prompts, export notes, or [update SceneQuill](wiki/Updates-and-Closing.md)?
- [Validation](validation.md): Which local validation limits and evidence apply?
- [Benchmarks](benchmarks/README.md): Where are the historical comparison fixtures and results?
- [Images](images/README.md): Where are the user-interface screenshots?
- [Internal](internal/README.md): What is the KB contract and contributor search procedure?
- [User guide](wiki/Home.md): How do I record a call, name speakers, make notes and share the result?
- [Live files and exports](wiki/Sharing-a-Transcript.md): How do I export selected lines or save a note without sharing the whole session?
- [Guide index](wiki/README.md): Where are the sources for all the wiki pages?

## Main code areas

| Area | Source folder | Starting page |
| --- | --- | --- |
| Contracts and records | `src/SceneQuill.Core` | [Architecture](wiki/Architecture-and-Conventions.md) |
| Capture, imports, playback | `src/SceneQuill.Audio` | [Audio](audio.md) |
| Recognition providers | `src/SceneQuill.Providers` | [Providers](providers.md) |
| Speaker inference | `src/SceneQuill.Diarization`, `src/SceneQuill.Worker` | [Diarization](diarization.md) |
| SQLite and recovery | `src/SceneQuill.Storage` | [Storage](storage.md), [Data and recovery](wiki/Data-and-Recovery.md) |
| Job scheduling and state | `src/SceneQuill.Application` | [Application](application.md) |
| Desktop, templates, updates | `src/SceneQuill.App` | [Usage](usage.md) |
| Notes, built-in folders and transcript outputs | `src/SceneQuill.App/Templates`, `src/SceneQuill.Integrations` | [Output templates](wiki/Output-Templates.md) |
| Discord voice streams | `src/SceneQuill.Discord` | [Discord](wiki/Discord.md) |
| Local build and packages | `scripts`, `installer` | [Developer guide](wiki/Developer-Guide.md), [Releases](releases.md) |
| UI automation | `tools/SceneQuill.UiMcp` | [MCP](mcp.md) |
| Model comparison | `tools/SceneQuill.Benchmarks` | [Benchmark procedure](benchmark.md) |
| Local tests | `tests` | [Validation](validation.md) |
