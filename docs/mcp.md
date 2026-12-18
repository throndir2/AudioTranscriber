# MCP hooks

**Status:** Implemented
**Last Updated:** 2026-12-17
**Audience:** Users and contributors
**Last verified:** 2026-12-17 against a1cd0a4
**Code:** `src/SceneQuill.App`, `src/SceneQuill.App/Mcp`, `src/SceneQuill.App/LiveTasks.cs`, `src/SceneQuill.App/LiveTaskPanel.cs`, `src/SceneQuill.App/Templates/LiveCompletion.cs`, `src/SceneQuill.Application/AppController.cs`, `src/SceneQuill.Storage/LibraryStore.cs`, `tests/SceneQuill.App.Tests/LiveTaskTests.cs`, `tests/SceneQuill.App.Tests/SceneQuill.App.Tests.csproj`, `tools/SceneQuill.UiMcp`, `scripts/Start-Mcp.ps1`, `.mcp.json`

SceneQuill supports three standard input and output [Model Context Protocol](https://modelcontextprotocol.io/) modes for agents.

| Mode | Command | What it drives |
| --- | --- | --- |
| Desktop | `SceneQuill.App.exe --mcp-desktop [--data-root PATH]` | Connect to the running desktop without opening another window or database |
| Headless | `SceneQuill.App.exe --mcp [--data-root PATH]` | The real recording/transcription engine (`AppController`) with no Avalonia window |
| UI | `SceneQuill.UiMcp.exe [--data-root PATH]` (or `scripts\Start-Mcp.ps1 -Mode ui`) | A small Windows-only UI Automation client that launches the Avalonia desktop app and clicks through it |

Desktop mode uses your normal library unless you specify a different root. It fails if that desktop is not running.
Headless and UI modes use an isolated library unless you specify a root.
With an explicit root, `--mcp` first tries the open desktop. Otherwise it starts the headless engine.
Only one process can own a library. The desktop may download default models on first start.

## Setup

The repository's `.mcp.json` registers the isolated servers (`audiotranscriber`, `audiotranscriber-ui`).
For a trusted agent, set its command to the installed SceneQuill executable and its argument to `--mcp-desktop`.
For development, use `scripts\Start-Mcp.ps1 -Mode desktop` after you start the desktop.
The script builds the development app or tool and sends build output to standard error.

```powershell
.\scripts\Setup.ps1
.\scripts\Start-Mcp.ps1 -Mode headless
.\scripts\Start-Mcp.ps1 -Mode ui -AppPath C:\AudioTranscriber\SceneQuill.App.exe
```

`-AppPath` in UI mode points the UI MCP tool at a published Avalonia app build. The headless MCP remains built into `SceneQuill.App` and is handled before Avalonia initializes, so it works on headless hosts.

## Live AI Tasks

The desktop hosts the headless tools and the tools below on a named pipe for the current user and library.
The client only forwards messages. Closing a client does not stop capture.
Only connect trusted agents. They can read the library, control recordings and change saved settings.

1. Use `get_active_recording` for the session name and live folder. Use `get_live_transcript` for up to 500 recent segments.
2. Use `list_llm_connections` to find a configured connection. `set_llm_model` changes its model for subsequent requests without a restart.
3. Call `create_live_task` with a `task` object. For example:

```json
{
  "task": {
    "name": "Turn advisor",
    "instructions": "Suggest one action when the GM calls on my character. Use only verified abilities.",
    "profile": "Thursday game",
    "enabled": true,
    "contextual": true,
    "windowSegments": 40,
    "cooldownSeconds": 5,
    "debounceMs": 350
  }
}
```

4. Use `attach_task_context` with `id` and an absolute `path`. Use `update_live_task` with `id` and only the changed `task` fields.
5. Use `get_live_task_status` for streaming text, usage, last trigger and errors. Use `get_live_task_results` for the last 50 recommendations.

`list_live_tasks` and `get_live_task` show settings. `duplicate_live_task` creates a paused copy without external consent.
Use `enable_live_task`, `disable_live_task`, `delete_live_task` or `run_live_task` with the task `id`.
Manual runs accept an optional `question`. A paused task can still run manually during a matching recording.

For standard Notes, use `list_notes`, `get_note`, `create_note`, `update_note` and `run_note`.
Supply `name`, `instructions` and an optional `connection_id` to create a manual transcript template.
Read the output with `get_note`. Connection tools never return saved keys.

### Desktop controls and limits

Open **Live Tasks**. Select **New** or **Turn advisor**. Edit the example profile, character file and instructions before use.
Select **Save**, then **Resume**. Select **Float** for a compact window above the game.
Updates do not activate the window. Use **Dismiss** to hide the latest answer without deleting history.
Sound alerts are available on Windows.

- Leave `profile` blank for all recordings. Otherwise use the exact session name or the final folder name of the enabled live transcript path.
- Leave `connectionId` null for the default connection. An empty `model` uses its current model.
- Automatic tasks check new segments. `speakers`, `phrases` and `pattern` (regular expression) must match the same segment unless `matchAny` is true.
- `contextual` lets the model skip advice while updating memory. It can still incur charges. `automatic: false` permits manual runs only.
- `debounceMs` groups incoming lines. `intervalSeconds` sets the minimum update interval. Unchanged input does not start another call.
- `cooldownSeconds` separates automatic calls. `callsPerMinute` limits all attempts per task. One request runs per task at a time.
- `windowSegments` selects 1 to 500 recent lines. References can include Markdown, TXT, JSON and PDF files, up to 60,000 extracted characters in total.
- `sessionBudgetUsd` requires `pricePerMillion` in US dollars. Use the higher input or output price. Zero disables the budget.
  The app estimates a reservation before each call. It uses reported usage when available and estimates missing token counts.
  This is not a provider billing cap. Failed or canceled requests can still cost money.

The desktop reads recent rows after transcript changes. It runs file extraction and provider calls outside capture.
Stopping recording cancels live requests. The app checks the active session again before sending data.
Response time depends on transcription, provider speed and the selected limits.

## Headless tools

`status`, `list_devices`, `list_providers`, `install_whisper_model` (tiny/base for quick tests), `set_whisper_model`, `install_diarization_models`, `start_recording`, `stop_recording`, `levels`, `play_audio`, `import_audio`, `list_sessions`, `session_details`, `wait_for_jobs`, `get_transcript`, `analyze_speakers`, `control_jobs`, `rename_speaker`, `assign_speaker`, `export_transcript`, `delete_sessions`, `notifications`.

Typical loopback test: `start_recording` → `play_audio` → `stop_recording` → `wait_for_jobs` → `get_transcript`.

## UI tools

`launch_app`, `attach_app`, `close_app`, `snapshot`, `find`, `click`, `set_text`, `select_option`, `read_text`, `read_grid`, `wait_for`, `press_key`, `screenshot`, `play_audio`, `app_status`.

`snapshot` lists every control of every app window with `[eN]` refs; other tools accept a `ref` or a `name` (+ `control_type`). `click right=true` right-clicks (context menus then appear in `snapshot`), and `press_key` accepts chords such as `Shift+Down`. Avalonia dialogs and native Open/Save dialogs appear as extra windows in the UIA tree.

## Test audio

`scripts\New-SpeechFixture.ps1` writes a ~58 s two-voice conversation and its script to `artifacts\fixtures` using local Windows SAPI. Nothing is downloaded or uploaded.
