# Desktop usage

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against ff3dbe1
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.App/MainWindow.axaml`, `src/SceneQuill.App/MainWindow.axaml.cs`, `src/SceneQuill.App/TranscriptPresentation.cs`, `tests/SceneQuill.App.Tests/PresentationTests.cs`, `src/SceneQuill.App`, `src/SceneQuill.App/WindowsAppIdentity.cs`, `tests/SceneQuill.App.Tests/WindowsAppIdentityTests.cs`, `tests/SceneQuill.App.Tests/SceneQuill.App.Tests.csproj`, `src/SceneQuill.App/AppUpdater.cs`, `src/SceneQuill.App/Templates/TemplateModels.cs`, `src/SceneQuill.App/TemplatesViewModel.cs`, `src/SceneQuill.Application`, `src/SceneQuill.Audio`, `src/SceneQuill.Storage`, `src/SceneQuill.Providers`, `src/SceneQuill.Diarization`, `src/SceneQuill.Discord`, `src/SceneQuill.Integrations`

SceneQuill is a native .NET 10 x64 Avalonia application for Windows and
Linux. It works out of the
box: open it and click **Start recording**. Defaults are the default system
output device, your default microphone as a separate track (when one exists),
local Parakeet, and English. It never starts audio capture or requests cloud
consent when its window opens. On first start (or when required local components
are missing), a hardware-aware **Setup Wizard** detects your CPU, RAM, and GPU,
lets you choose whether AI summaries/templates use an **External API** (default,
giving your full GPU to transcription) or **Local AI on this PC (Ollama / LM
Studio)** (reserving GPU memory for local AI first), pre-selects the smartest
local setup for this PC (Visual C++ runtime on Windows, Parakeet TDT v3 on
NVIDIA GPU or CPU, speaker diarization models, and optional Whisper), and
installs them with live progress. You can re-run the wizard or change the
**Reserve GPU memory for local AI (Ollama / LM Studio)** preference any time
from **Privacy / models → Transcription**, where a single **Transcription** card
also lets you choose **Local vs Cloud**, **Parakeet vs Whisper**, and **GPU vs
CPU** and clearly displays your active configuration.
Recording and audio import do not require an NVIDIA key. Existing consented jobs
may be resumed by the application controller; active recording sessions are
always prioritized ahead of older queued backlogs. Revoke consent or pause jobs
when you do not want further processing.

## Layout

On Windows, SceneQuill sets its own taskbar identity before creating windows, rather
than inheriting the legacy AudioTranscriber launcher's or development host's identity.
The main window refreshes its bundled icon when Windows creates or restores its taskbar button.

If a second launch finds the library already open, **SceneQuill is already running**
explains that you can switch to the existing window using the taskbar or **Alt+Tab**.
To restart, close the existing window and wait for it to finish closing.

The window uses a dark, candlelit theme. On Windows, it uses a custom title bar;
Linux uses the system window decorations. The Windows title bar shows the selected session and
its status, the recording indicator (a pulsing red **RECORDING** pill with the
recording's session name), a **Record** quick-start button (or **Stop recording**
while capturing), **Restart to update** when an update is staged, and the window
buttons. Drag the title bar to move the window; double-click it to maximize. The
session list is on the left (drag its edge to resize), and the tabs fill the rest.
Right-click a session (or select it and press **Delete**) to delete it. Shift-click
selects a range of sessions and Ctrl-click adds or removes one; right-click the
selection to **Merge N selected sessions…** or **Delete N selected sessions…** (Delete
works too). The trash
button above the list opens **Delete sessions**, where you can check sessions by
hand or check everything older than a week, 30/90 days, 6 months, or a year, and
see how much disk space they use. Deleting removes the session's transcript,
speakers, jobs, and retained audio from this PC and cannot be undone; exported
files and the live transcript file are left alone. Stop a recording before
deleting its session.
**Record / import** puts the start/stop/import actions and settings on the left
and the **Live activity** log, sized to the window, on the right.

## Prerequisites

Release ZIPs bundle FFmpeg/FFprobe (an unmodified LGPL shared build) in the
`ffmpeg` folder next to `SceneQuill.App.exe`; keep that folder with the app.
FFmpeg is resolved in this order: the bundled `ffmpeg` folder, the app folder,
the process PATH, the current user/machine PATH from the registry (so a newly
installed FFmpeg is found even if Explorer's environment is stale), then WinGet,
Scoop, Chocolatey, and `C:\ffmpeg\bin`.

Local Whisper needs Microsoft's Visual C++ 2015-2022 runtime (x64, 14.40 or
newer). On startup the app checks both. If the runtime is missing or outdated it
downloads Microsoft's official installer and runs it automatically (approve the
Windows administrator prompt). **Privacy / models → Prerequisites** shows the current
state, **Install Visual C++ runtime…**, and **Re-check prerequisites**. Recording
and NVIDIA transcription do not need the Visual C++ runtime. A GPU driver with
Vulkan is optional; without it Whisper uses the CPU.

A session whose normalization paused because FFmpeg was missing keeps its original
recording. Choose **Resume transcription** after fixing the prerequisite to replay it.

## Updates

Automatic updates are off by default. SceneQuill keeps your saved choice.
Release builds can update from the repository's **latest GitHub release**
(drafts and prereleases are ignored). This includes copies installed with the
Windows setup, the ZIP, the Linux tarball, and the `.deb`/`.rpm` packages. The
installed version comes from the `BUILD-PROVENANCE.json` shipped in every release
package. Copies installed with the Windows setup from v0.2.9 or earlier lack that
file and cannot update themselves; run the latest setup once to fix this.
Development builds never update. With **Automatically download new releases and install them when the app
closes** on, the app checks shortly after startup and every six
hours, downloads `Scenequill-<tag>-win-x64.zip` into
`%LOCALAPPDATA%\AudioTranscriber.Updates`, and verifies it against both GitHub's
asset SHA-256 digest and the published `.sha256` file before unpacking.

Nothing is replaced while the app runs. **Restart to update** (title bar, or
Privacy / models → Updates) closes the app through the normal safe shutdown, then
a helper waits for it to exit, copies the new files over the application folder,
and reopens it with the same arguments. Otherwise the update installs the next
time you close the app. Only the application folder changes; the library,
recordings, settings, and models are untouched. A folder that needs administrator
rights (for example under Program Files) triggers a Windows approval prompt.
The helper logs to `%LOCALAPPDATA%\AudioTranscriber.Updates\update.log`.
Turn the checkbox off to only check when you choose **Check for updates now**.

## Start and isolated smoke check

From the worktree, use the pinned SDK and the shared NuGet package cache:

```powershell
$env:DOTNET_ROOT = Join-Path $PWD '.tools\dotnet'
$env:DOTNET_CLI_HOME = Join-Path $PWD '.tools\cli-home'
$env:NUGET_PACKAGES = Join-Path $HOME '.nuget\packages'
& .\.tools\dotnet\dotnet.exe run --project src\SceneQuill.App -- --data-root "$PWD\artifacts\desktop-library"
```

The app process is `SceneQuill.App` and its worker is `SceneQuill.Worker`.
Existing installations keep their data paths. A Windows firewall rule for the previous executable does not cover the new executable.
If you use Discord voice, check the firewall status in the Discord panel after you update.
Without `--data-root`, the app uses `%LOCALAPPDATA%\AudioTranscriber` on Windows.
On Linux, it appends `AudioTranscriber` to the platform's local application data
directory. Never put credentials on the command line.

```powershell
& .\.tools\dotnet\dotnet.exe run --project src\SceneQuill.App -- --smoke --data-root "$PWD\artifacts\desktop-smoke"
Get-Content .\artifacts\desktop-smoke\app-smoke.json
```

Smoke mode requires an explicitly supplied isolated library with **no sessions**.
It shows the real Avalonia window, initializes SQLite, enumerates actual output and
microphone endpoints, then writes `app-smoke.json` **inside that data root** and
closes after dispatcher startup. Reusing an empty smoke library is supported;
using a populated library is rejected before constructing the controller, so
existing queued audio cannot upload. It never starts capture, playback, Graph
sign-in, NVIDIA requests, or model downloads. Zero device counts are valid on a
headless/no-audio machine, not evidence of capture coverage. This smoke checks
window/database/device enumeration, **not** actual WASAPI recording, seek quality,
provider accuracy, or live Graph access.

## Record or import

1. Open **Record / import**. Every field has a default: a timestamped session
   name, local Parakeet, and `en`. Provider, language, and the microphone choice
   are remembered from your last recording (a saved Local Whisper default from an
   older version moves to Parakeet once, if Parakeet supports its language).
   Nothing silently translates the transcript. Local Parakeet accepts 25 European
   languages (`en`, `de`, `fr`, …); choose Local Whisper for others. Hosted examples
   include Parakeet `en-GB`, Canary `en-US`, and Whisper `en`; consult the provider's
   supported locales for other languages.
2. Select a local provider for private work. With NVIDIA cloud selected, a configured key permits upload for each new recording or import.
3. The default system output endpoint is preselected. The **separate
   microphone track** is on by default when a microphone exists; loopback does not implicitly contain your microphone.
   Mic rows that speaker analysis hasn't attributed show as **Me (mic)**, so the
   live file separates your lines from everyone else's. **Reduce echo from
   speakers** (on by default) lets you skip the headset: the output track is
   exactly what your speakers played, so before transcribing each mic chunk the
   app runs WebRTC's acoustic echo canceller (AEC3) to subtract that audio from
   the mic. Remote voices are then not transcribed a second time as "Me", while
   your own voice is kept, including when you talk over someone. It only
   affects what is sent for recognition; the original mic audio is kept
   unchanged. With headphones it has nothing to remove and leaves the mic as-is.
   During recording, a mic chunk waits until the matching speaker audio is
   ready (up to about 90 seconds while nothing is playing).
4. Click **Start recording** (or **Record** in the title bar from any tab). The title bar displays recording state and the
   recording's session name, even if a different session is selected. Its red
   **Stop recording** control remains available across tabs. Meter activity is
   drawn from the controller during recording only; idle meters do not open a
   device or monitor private audio.
5. Stop waits for original tails to seal. It does **not** cancel transcription.
   Device removal does not silently select a replacement. Inspect the session
   error and Jobs tab if a device, disk, permission, or processing failure occurs.

For an existing file, click **Import file…** with the same new-session
settings. FFprobe enumerates audio streams. One stream is selected automatically;
multiple streams require an explicit choice. The backend creates the session and
retains its managed original. The status strip shows controller progress and an
indeterminate activity bar where no total is available; it does not invent a
percentage. Cancel operation is separate from recording Stop.

**Import file…** also accepts a WebVTT (`.vtt`) transcript, for example one saved
from a Teams or Zoom meeting. It becomes a new session with the transcript's timed
lines and speaker labels; nothing is transcribed and the session has no audio.
Source labels remain attributed metadata, not verified participant identities.

## Transcript, corrections, speakers, and playback

Select a session, then open **Transcript**. The virtualized DataGrid shows the whole
transcript, with no pages. While a session is recording, new lines appear at the
bottom and the grid keeps scrolling to the newest line as long as you are scrolled to
the end; scroll up to read and it stays put. Search uses effective text (including
saved corrections) and can be combined with a speaker filter; the grid then shows
every matching line. **Find / jump** with a timestamp scrolls that time to the top.
Timestamps accept seconds, `mm:ss`, or `hh:mm:ss`; hours can exceed 23. Refresh
library also refreshes the transcript. Unsaved text in the correction box and a
typed speaker name survive live refreshes of the same line. When you select lines
to set or rename a speaker, queue updates no longer scroll to the last line.

Recognition splits long speech at sentence ends, short pauses and chunk edges. When
consecutive rows on the same track belong to the same known speaker and are at most
~2 seconds apart, the grid shows them merged as one wrapped line (up to ~600
characters), so a long passage reads as one line instead of many fragments. The
TXT export and the live file use the same merged lines; JSON, SRT and WebVTT keep
the individual rows. Merging is display-only: the stored rows keep their own timing,
so it follows speaker changes automatically. Unknown/uncertain rows are never
merged, and merging is off while a search or speaker filter is applied. Setting a
speaker on a merged line labels all of its rows; editing its text changes only the
rows your edit touches.

Click a line to edit it in **Selected line** below the grid (drag the splitter to
resize). The left box is your correction; click **Save text**. The right box is
the preserved raw recognition, and **Restore raw** drops your correction. Hover the
raw box for the line's provenance and timing.

### Setting who is speaking

Open **Transcript → Speaker names** to review the session list, including numbered speakers.
Select a speaker and choose **Play preview**. The app plays up to eight seconds of clear speech from the original recording.
You do not need a saved voice. A preview needs linked audio and a passage that the app could assign to that speaker.
Type a name and press Enter to rename the speaker throughout the session.
New speakers appear at the end of the list as the queue runs.

- **Right-click** one or more lines (Ctrl/Shift-click selects several) and choose
  **Set speaker for …** → an existing speaker, **Unknown / unassigned**, or
  **New speaker…**; or **Type a speaker name…** to enter your own.
- Or pick/type a name in the **Speaker** box of **Selected line** and press Enter
  or **Set speaker**. A name that already exists (case-insensitive) reuses that
  speaker; a new name creates one.
- **Rename "X" everywhere…** (right-click) or the **Speaker names** tab renames a
  speaker on every line. Choosing a name another speaker already has **merges** the
  two after a confirmation: every line of both gets the name.

Lines you label show **Set by you** and are never changed by later analysis.

How labels improve future lines: the speaker model matches **voices, not names**.
When you label a line, the app embeds that line's clear speech (at least about two
seconds; shorter lines are labeled but not learned) into that speaker's voice
profile, then re-checks windows that still contain Unknown speech. If the voice
already belongs to an automatic placeholder such as "Speaker 2", that placeholder is
folded into your named speaker; if it resembles a speaker you named, the status
line suggests renaming to merge them. Merging combines both voice profiles, so
lines from either voice are matched to the one speaker from then on. **Analyze
speakers** re-checks every window of the session with the current profiles.
Speaker names are session display labels, not verified identities.

### Remembering speakers across sessions (voice library)

Name someone once and later recordings name them for you. When you give a speaker
a name (rename, or label their lines), up to three voice samples from that session
are saved to the **voice library**. The samples are 256-number voice embeddings,
not audio. Each new session's automatic speakers ("Speaker 1", "Speaker 2", …) are
compared with the library as soon as speaker analysis finds them. A close, clear
match renames the speaker. If the session already has a speaker with that name,
the two are merged. Nothing re-reads hours of audio: matching uses the voice
profiles that speaker analysis already stores, so it is instant.

- Only names **you** give add samples; automatic matches never feed the library,
  so one wrong match can't reinforce itself. A voice keeps the newest 15 samples
  (at most 3 per session speaker). Naming someone in two or three sessions,
  ideally with different mics or rooms, makes matching much more reliable.
- Matching uses a 0.60 score (lower than the 0.70 used within a session, because
  the same voice sounds less alike across days and mics) and a speaker must be
  clearly closer to one remembered person than to the next. A speaker is first
  compared once it has about 20 seconds of clear speech, so names appear about a
  minute after a person starts talking. A speaker who sounds like two remembered
  people, or like nobody, stays unnamed.
- Renaming a remembered speaker to a different name moves that session's samples
  to the new name. Renaming a speaker back to "Speaker N" keeps it unnamed for good.
- **Speaker names → Match known voices** applies the library to the open session
  now, including one you are still recording or an older one.
  You do not need to save a named voice manually. SceneQuill waits for enough clear speech.
- Speakers you named before the voice library existed are learned automatically
  the first time the app starts with remembering on (oldest session first, so
  each voice keeps its newest samples). **Privacy / models → Voice library →
  Learn from past sessions** does the same again at any time. Only speakers with
  a voice profile (from speaker analysis or labeled lines) can be remembered.
- **Privacy / models → Voice library** lists remembered voices. From there you can
  **Rename…** a voice (choosing another remembered name combines the two),
  **Forget selected voice**, **Forget all voices…**, or turn remembering off.
  Select a voice and its **Recording source**. **Play preview** plays up to eight seconds from the original recording.
  **Remove source…** removes that session speaker's samples. Removing the last source forgets the voice.
  If you deleted the original recording, you can still remove the source but cannot play it.
  Forgetting deletes the samples at once. Past sessions keep their speaker names
  and their own in-session voice profiles.
- Different mics, heavy compression, a cold, or character voices can prevent a
  match. Those speakers simply stay "Speaker N" for you to name.

Double-click a line, right-click → **Play line**, or choose **▶ Play** to play its own track from its stored
start timestamp. **Track playback** separately chooses an original track and
timestamp. Playback is one track at a time, not an undisclosed mix of loopback and
microphone. Stop playback is independent of recording. Coarse cues do not imply
word-accurate seeking; a VTT-only track without linked audio cannot be played.

**Export** writes the entire selected transcript, independent of current
search/page, to TXT, JSON, SRT, or WebVTT. JSON retains raw text/corrections and
timing/source fields. Text/subtitle exports include a provenance sidecar. Export
does not manufacture finer timing than the stored rows.

Right-click a session or a transcript line for **Export full transcript**.
To save only selected lines, right-click the selection and choose **Export this line** or **Export N lines**.
Choose TXT, SRT or WebVTT. The excerpt omits session details and uses saved corrections.
In **Notes** or **Manage templates**, right-click one task with output and choose **Export note…** for Markdown or plain text.
This saves a copy without changing the task's automatic output file.

### Live transcript file (read it in VS Code while recording)

On **Record / import**, **Write transcript to a live text file** is on unless you saved a different choice.
New recordings and media imports write plain text to `Documents\AudioTranscriber\Live transcripts` by default.
Check whether your Documents folder syncs to the cloud. Choose another folder or clear the checkbox before recording private material.
Each session gets its own file in that folder, named after
the session and its start date and time to the second, for example
`Session 2026-10-09 14-05-30.txt`. If a file with that name already exists when a
new session starts, a numeric suffix such as ` (2)` is appended so older transcripts
are never overwritten. To
use one fixed file instead, type a path that ends in a file name, such as
`C:\Notes\live.txt`; that file is overwritten by each new session. Checking the box while
a recording is running starts mirroring that recording immediately; otherwise the
next recording or import is mirrored. Unchecking it stops updates and leaves the file.
The app rewrites that file as soon as each chunk is recognized (and at least every
~3 seconds) whenever the transcript changes, in
the same `[hh:mm:ss.fff - hh:mm:ss.fff] Speaker: text` format as the TXT export.
Corrections and speaker renames are reflected on the next refresh. The status line
under the path shows the last write time, line count, and bytes on disk.

Recordings are cut into short chunks at natural pauses (at least 1.5 seconds,
at most 6 seconds), so a line usually lands in the file a few seconds after
the speaker pauses (Parakeet takes well under a second per chunk; Whisper can take several); silent chunks are skipped. Text is written first with the
speaker shown as `Unknown`; speaker analysis runs separately on ~20-second
windows and fills the names in afterwards.

The file is opened without an exclusive lock (`FileShare.ReadWrite | Delete`) and
closed after each update, so VS Code, Copilot, or any other reader can keep it open
alongside other documents while it grows. VS Code reloads it automatically as long
as you have not edited it. Treat it as read-only: edits made elsewhere are
overwritten. To mirror an existing session instead, select it and click
**Live file** on the Transcript tab; **Stop live file** stops updating and leaves
the file in place.

### Live activity

The **Live activity** panel on Record / import follows the current recording (or
the mirrored / selected session) and shows, with timestamps: audio captured so far,
each chunk as it starts and finishes transcribing (including "no speech detected"),
every new transcript line, errors and waits (for example a model still downloading),
and every live file write. **Copy** puts the log on the clipboard.

### Re-transcribe with a different pause

The **Pause that ends a phrase** setting controls live phrase cuts. It defaults
to 800 ms and accepts 200–3000 ms. Longer pauses make fewer, longer phrases.
The setting applies to the next recording.

Use **Re-transcribe** to cut recorded or imported audio again with the current
pause setting. The app removes the old recognition rows and jobs, then queues
recognition and speaker analysis again. Your original audio stays unchanged.
Text corrections are discarded. Speakers you set by hand are kept as time-based
hints and applied to the new lines, and matching speakers fill in automatically
as the new transcript arrives. Audio endpoints also refresh automatically when
not recording.

### Session library storage

The default library is `%LOCALAPPDATA%\AudioTranscriber` on Windows. The app
stores its SQLite catalog in `library.sqlite3` and session media in that
library's `sessions` folder. A custom `--data-root` changes the library location.
See [Session storage](storage.md) for the database and file layout.

## Output templates (AI notes from the transcript)

The **Notes** tab replaces the Templates tab. Search by task or folder, or choose **All**, **DM**, **Player**, or **Favorites**.
Select a task to see its last output, model, inputs, and refresh status. Choose **Update now** to run it.
Shift-click to select a range. Right-click a selected task for [group actions](wiki/Output-Templates.md#live-notes).
Use **Copy** for the result or **History** for saved versions.
Choose **Edit prompt and inputs** or **Manage templates** for the full editor, folder tree, and shared settings.
Select **Back to notes** to read the result. Changing the filter does not stop live templates or restrict access to DM notes.

Notes turns the transcript into documents you define with a prompt,
for example "Give me DM guidance for the current scene based on the PDFs", a running
session summary, or a list of NPCs, places or items. The list starts with four
starter templates in the **General** folder and the whole TTRPG set in the **TTRPG**
folder; delete the ones you don't need (**Add missing built-in templates** brings
them back).

Notes sorts tasks by folder and name. Search for [TTRPG subfolders](wiki/Output-Templates.md#ttrpg-templates): Campaign, Characters, Combat and rules, Scenes, or Sessions.
For dialogue ideas, select **DM: NPC dialogue** or **Player: Dialogue ideas** in **TTRPG/Scenes** and choose **Update now**.

- **Folders and favorites:** templates are shown in a folder tree. Set a template's
  **Folder** to move it (use `/` for subfolders, leave it empty for the top level);
  **New template** goes into the selected folder. Select ☆ next to a template (or
  tick **Favorite**) to also list it under **★ Favorites** at the top.
- **Template table:** the list is also kept in a CSV table (`templates.csv` in the
  library folder; **Browse…** links another file). **Open table** opens it in Excel,
  LibreOffice or any editor: one row per template with its folder, name, favorite,
  prompt and settings. Add, delete, reorder or edit rows and save; the app picks up
  the changes within a few seconds, and writes changes made in the app back to the
  table. While a spreadsheet app keeps the file locked, the app's own changes wait
  until it is closed. If both change, the table wins.

- **Which session:** templates that use the transcript run on the session being
  recorded, otherwise on the session selected on the left.
- **Keep updating when its inputs change:** the template re-runs whenever its inputs
  change (new or corrected transcript lines, or a new output from a template it
  uses), at most once per **Every (seconds)**. Nothing runs while the inputs are
  unchanged. **Update now** runs it once with the current inputs; **Stop** cancels.
- **Context (inputs):** choose what the model gets: the **Transcript**, the
  **Reference files**, its **Previous output** (it updates its last answer, which
  keeps lists and summaries stable), and the **Outputs of other templates**. A
  template without the transcript runs without any session selected.
- **Chaining:** a template that uses other templates' outputs waits while any of
  them is updating, then re-runs on their fresh results. Templates that would form
  a loop can't be selected. Tip for small local models: give each template one
  narrow job (for example only the turn order, or only the open story beats) and
  combine their outputs in a final template that writes the suggestions.
- **Transcript chars (0 = fill):** with **0** (the default), the template sends as
  much of the transcript as the model's context window holds: the whole session when
  it fits, otherwise the most recent part. The app keeps room for the answer and for
  reference files the model reads. Type a number to send at most that many characters
  of the most recent part (about 3 to 4 characters per token). When the start was
  cut, the template status says so.
- **Context window:** the app asks the server how many tokens the model takes in
  (Ollama, LM Studio, llama.cpp, vLLM, OpenRouter and other servers that report it)
  when you choose **Test** or run a template, and shows it on the connection. For
  Ollama, the app also sets the context size (`num_ctx`) itself and makes it larger as
  the transcript grows, because Ollama otherwise uses only 4,096 tokens on most PCs.
  **Token limit (0 = model's)** caps the tokens templates use. Type the model's limit
  when the server doesn't report one (for example OpenAI or NVIDIA Build), or a lower
  number to keep a local model fast and inside your GPU or system memory.
- **Timestamps on transcript lines:** untick it to send only `Speaker: text`. Each
  line is then about 30 characters shorter, so more of the session fits. The
  **Session summary** starter has it off.
- **Output:** always shown on the right (with **Copy**). **Also write the output to
  a file** rewrites a `.md`/`.txt` file on every update without locking it, so VS
  Code, Obsidian or a browser can keep it open.
- **Versions:** **Save a versioned copy of each update** (on by default) keeps each
  changed output as a timestamped file, in a `<file name> versions` folder next to the
  output file, or in `template-versions` in the library folder. **Keep only the latest
  N versions** deletes older copies (0 keeps all); untick it to keep only the latest
  output. **Open versions folder** shows them.
- **TTRPG templates:** the **TTRPG** folder has ready-made tabletop RPG templates
  (recap, quest log, combat tracker, rulings, lore, locations, calendar, mysteries,
  spotlight, quotes, in-character journal, player handout, next session prep, XP,
  character changes, improv NPCs). They start as manual updates.

**Reference files** are shared by all templates (untick **Reference files** in a
template's inputs). The **context folder** is browsable by the model through
read-only tools (list, search, read) covering PDF, DOCX, Markdown, text, JSON, CSV
and similar files in it and its subfolders; it cannot reach anything outside the
folder. **Always-included files** are sent in full with every update (about 60,000
characters in total), so keep them short: a campaign summary, roster or cheat sheet.
Files are read without locking them. The folder tools need a model with tool
(function) calling; other models still get the transcript and always-included files.

**Table screenshot** (shared by all templates) lets templates see your virtual
tabletop. Pick your Roll20 or Foundry browser window, or a whole screen, from the
**Capture** list (**Refresh** reloads it; a shortened title such as `Roll20` matches
any window whose title contains it), set the **max width** (default 1280 px), and use
**Test capture** to preview. On Windows, window capture can work while other windows
cover it, but not while it is minimized. On Linux, the window list uses `wmctrl`;
window capture needs X11 and ImageMagick `import`. Full-screen capture uses an
available screenshot tool such as `grim`, `gnome-screenshot`, `spectacle`, `scrot`,
or ImageMagick.
Tick **Include a screenshot of the table** on a template to attach a fresh image
on each update; templates updating together share the same frame,
and they also re-run when the screen changes even if the transcript did not. This
needs a vision model (for example Ollama `gemma4:e4b`); keep each template to one
narrow job, such as turn order or token positions.

### Virtual tabletop assistant

**Add table (VTT) templates** adds eight linked templates that show the
one-narrow-job-per-call design for small vision models. Screenshot readers (each
looks at one part of the table):

- **Table: turn order** reads only the initiative tracker.
- **Table: token positions** reads only the battle map: tokens, PC or monster, where
  they are and who is next to whom.
- **Table: health and conditions** reads HP bars or numbers and status markers.
- **Table: dice rolls** reads the latest rolls from the chat log.
- **Table: scene and map** describes the map: place, lighting and fog, exits,
  terrain and hazards (every 2 minutes).

Text-only combiners (no screenshot, so they are cheap):

- **Table: movement** compares the token positions with last time and lists who
  moved, appeared or disappeared.
- **Table: combat log** keeps a round-by-round log from the turn order, rolls,
  health and table talk.
- **Table: DM reminders** uses the turn order, movement, health, scene, the recent
  transcript and your reference files to give up to 8 short reminders: whose turn is
  now and next, monster tactics, creatures low on HP or with conditions, rules to
  remember, and story beats or clues from your notes not presented yet ("Don't
  forget to present …").

Setup: pick your Roll20 (or Foundry) browser window in **Table screenshot**, use a
vision model such as Ollama `gemma4:e4b` for the connection, and point the
**context folder** at your adventure PDF and notes. All of them keep updating on
their own; combiners re-run whenever one of their inputs changes. Untick **Keep
updating** on readers you don't need to save GPU time, and raise **max width** if
small text (names, rolls) is misread.

**LLM connections** are set up in **Privacy / models > Template LLM connections**;
on a template, **Set up…** next to the connection list opens that card. They use the
OpenAI-compatible `/v1/chat/completions` API. Choose
**Add connection** and pick a service: OpenRouter (`https://openrouter.ai/api/v1`), NVIDIA Build
(`https://integrate.api.nvidia.com/v1`), OpenAI, Ollama (`http://localhost:11434/v1`,
or `http://other-pc:11434/v1` for Ollama on another machine started with
`OLLAMA_HOST=0.0.0.0`), LM Studio, or any other OpenAI-compatible server. One connection
is marked **Default**: templates use it unless you pick another connection in the
template's **LLM connection** list (next to its name). A new connection becomes the
default; select another one and choose **Use as default** to change it. Removing a
connection moves the templates that used it to the default. The Ollama preset defaults
to `gemma4:e4b` (Gemma 4 E4B: reads text and images, supports tool calling, runs
locally; install it with `ollama pull gemma4:e4b`). **Load models** lists what
the server offers; **Test** sends a one-line check and also asks the server whether
the model accepts images (Ollama `/api/show` capabilities, LM Studio model type, or
the OpenRouter-style `/models` input modalities). **Check image support** runs just
that check; the result shows under the connection as supported, not supported, or
unknown, and resets when you change the model. API keys are encrypted for your
OS user in the library's `templates.json` and sent only to that connection's URL.
Windows uses DPAPI; Linux uses the protected per-user key described in
[privacy](privacy.md#secrets). Running a template sends the transcript text, and any
reference text the model reads, to that endpoint. A self-hosted Ollama or LM Studio
connection sends the data to the computer where that server runs.

## Processing and privacy

**Jobs** displays all-job aggregate counts and the newest 100 job details/errors.
During recording, queued speech and speaker jobs for other sessions wait. They resume automatically after capture stops unless you paused or canceled them.
Closing saves interrupted local jobs for the next start. An active native operation can still take time to stop.
Pause, resume, and cancel affect transcription for the selected session—not
recording. Original audio is retained. Resume is an explicit action after
repairing a key, consent, quota, or model issue; no alternative provider is chosen
automatically.

Starting a desktop recording or audio import with NVIDIA cloud selected and a configured key grants permission for that session.
This includes a remembered key. Audio from the session's configured tracks is sent to the chosen
NVIDIA service. NVIDIA terms and logging apply; free access has finite,
account/model-dependent quotas and is not guaranteed. Upload only permitted
audio, with no personal or confidential data. A key alone does not change existing permissions.
For a session created without a key, grant permission under **Privacy / models** after adding the key.
**Revoke cloud consent** stops future
uploads; already submitted audio cannot be recalled.

With **local Whisper**, English chunks Whisper is unsure about are re-checked by
local Parakeet when its model is installed, with no upload or consent. Those
transcript lines show `local-parakeet` and the Whisper score in their provenance.
If local Parakeet isn't installed, granting selected-session consent enables a hosted re-check
instead of full upload: only those unsure chunks go to hosted Parakeet (key
required) and show `nvidia-parakeet-tdt-v3`.

Enter a key only in the **Privacy / models** password box. **Use entered key**
clears the field and uses memory-only storage by default. Explicitly checking
Remember uses the operating system's per-user protection. Windows uses DPAPI;
Linux uses the protected per-user key described in [privacy](privacy.md#secrets).
**Clear key** removes the active and remembered key. The UI never binds the secret into a view
model string property, logs it, exports it, or accepts it as an argument.

## Local models

### Recommended setup for this PC

**Privacy / models > Recommended setup for this PC** reads the CPU, RAM and each
graphics card's memory (nvidia-smi for NVIDIA, the Windows display driver for
others; integrated GPUs don't count) and plans what fits:

1. Keep 10% of the card (at least 0.8 GB) for Windows.
2. If templates use an LLM on this PC (Ollama or LM Studio), give it the GPU
   first: the largest Gemma 4 (26B, 12B, E4B, E2B) whose weights plus about
   1.5 GB of runtime and context fit. With no room it falls back to E2B on the
   CPU (16 GB+ RAM, slow) or a hosted connection.
3. Put Parakeet on an NVIDIA CUDA 12 GPU only if about 3 GB is still free;
   otherwise it stays on the CPU, which already runs ~15× real time. On an 8 GB
   card with a local LLM, transcription runs on the CPU.
4. Give Whisper the leftover: large-v3-turbo on the GPU if 2.5 GB is free,
   on the CPU with 12+ threads, otherwise small or base.

Figures are planning estimates, not measurements. Until you choose otherwise,
the plan is the default: the one-time Parakeet GPU question is asked only when
the plan puts Parakeet on the GPU, Whisper's first download uses the planned
size and device, and a fresh Ollama connection uses the planned model.
**Apply recommended settings** applies all of it (GPU downloads still ask
first). **Re-check hardware** probes again.

### Models

The small speaker models (approximately 33.49 MB, 33,488,994 bytes of official
release artifacts: MIT CNRS 2023 segmentation and CC BY 4.0 embedding, with
attribution/package notices) download automatically on first start, so speakers
are labeled by default. They do not need a Hugging Face token. If the automatic
download fails, **Install small diarization models** retries it. Speaker analysis
that waited for the models continues automatically once they are ready;
**Analyze selected session speakers** re-checks every window of a session against
the current voice profiles (including voices learned from lines you labeled).

Short turns, overlap, crowded windows, and character voices can remain uncertain.
The model's local-window limits do not impose a three-person maximum on an entire
session, and labels are not verified identities.

Local Parakeet's CPU model is NVIDIA **Parakeet TDT 0.6B v3** (CC BY 4.0), as
sherpa-onnx's int8 ONNX export: a 487,211,443-byte archive that unpacks to about
640 MB. The app downloads it on first start (unless NVIDIA GPU Parakeet is already
enabled and installed), verifies the archive and each file's SHA256, and uses it
for Parakeet sessions on the CPU (2–4 threads, about 14–20× real time on a desktop
CPU, using ~1 GB of RAM).

On Windows, when the app finds an NVIDIA GPU that can run CUDA 12 (GTX 10-series
or newer, 4 GB+, driver 527.41+), it asks once whether to download the GPU runtime
(about 4.4 GB: NVIDIA's CUDA runtime, cuBLAS and cuDNN, ONNX Runtime's CUDA build,
and the full-precision model, requiring NVIDIA's licence terms). If you say yes,
Parakeet runs on the GPU in a separate worker process, several times faster on
long imports and with almost no CPU load. If you say no, or anything fails, it
uses the CPU model (downloading it automatically if needed).

A single **Local Parakeet** card on **Privacy / models** shows whether Parakeet is
currently active on your GPU or CPU, with **Use NVIDIA GPU…**, **Use CPU only**,
and **Install / repair CPU model…** buttons in one place (see
[provider setup](providers.md)).

Local Whisper's default model is **large-v3-turbo** (1,624,555,275 bytes,
MIT). It's close to large-v3 accuracy at several times the speed. The app
downloads it the first time you record or import with Local Whisper, verifies its
SHA256, and selects it; progress appears under **Start recording**. Local Whisper
jobs queued while it downloads wait and then run automatically. If the download
fails, **Install recommended model (large-v3-turbo)…** on **Privacy & models**
retries it, and blocked audio is transcribed once a model is installed. If
`ggml-large-v3-turbo.bin` is already in the app's `whisper` model folder, it is
selected at startup without downloading. You can also pick any existing
compatible model file.

Inference uses the GPU through **Vulkan** when a Vulkan-capable driver is
present (NVIDIA, AMD, or Intel). A dedicated GPU is preferred over an integrated
one. Otherwise it falls back to the CPU. After each chunk, the status bar
diagnostics show `whisper-runtime:Vulkan` or `whisper-runtime:Cpu`. CUDA
runtimes are not bundled because they would require the CUDA Toolkit. Whisper
transcribes every voice in the mix but does not label speakers; speaker analysis
does that separately. Overlapping speech can be merged or dropped.
The selected file name, path, and size—not any secret—are shown.

In the checkout, `.\scripts\Install-WhisperModel.ps1 -List` lists pinned model
sizes, licenses, and SHA256 values without downloading anything. Its installer
requires explicit license acceptance and acceptance of the exact download byte
count; see [provider setup](providers.md). After an explicitly requested install,
select the resulting `.bin` file in the desktop picker.

## Discord server voice channels

The **Discord** tab records a voice channel in a Discord server (a "guild") through
**your own Discord bot**. Discord sends each person's voice as a separate stream, so
every transcript line is named after the Discord user who said it (their server
nickname, else their display name, else their username). Those names behave like
names you set by hand: speaker analysis never overrides them, and with the speaker
models installed and **Remember voices** on, each person's voice print is learned
from their own lines (after 3, 10 and 30 lines) and saved to the voice library
under their Discord name, so later recordings from any source recognize them.

Discord has no API that creates an application, so the tab walks you through it:

1. **Open the Discord Developer Portal**
   (<https://discord.com/developers/applications>) and choose **New Application**.
2. On **Bot**, choose **Reset Token**, copy the token, paste it into the tab and
   choose **Save and connect**. The token is protected for your OS user in
   `discord.json` in the library folder and is only sent to Discord. Windows
   uses DPAPI; Linux uses the protected per-user key described in
   [privacy](privacy.md#secrets).
   You may turn off **Public Bot**. No privileged gateway intents are needed: the
   bot only asks for servers and voice states.
3. **Add the bot to a server** opens Discord's invite page with only **View
   Channels** and **Connect** (`scope=bot`). You need **Manage Server** there, or
   send the copied link to someone who has it.
4. Pick the server and voice channel, then **Join and record**. This starts a new
   session from the Record / import settings (provider, language, live file) with the
   Discord channel as its output track and no microphone track (Discord already
   carries everyone, including you). **Join only** joins without recording; the
   channel then appears as an output choice on Record / import, so **Continue
   recording** works too. Stop with **Stop recording**; **Leave** is available once
   the recording stops.

Everyone in the channel sees the bot join. Tell people they are being recorded and
get their consent. Bots cannot join DM or group-DM calls; record Windows output
for those. The bot connects automatically when the app starts if it was connected
when the app closed.

Audio is end-to-end encrypted by Discord (DAVE) and decrypted on this PC by
Discord's official `libdave.dll`, which ships beside the app (notices in
`licenses\DISCORD-VOICE-NOTICES.txt`). Opus is decoded in managed code. The streams
are mixed into one 48 kHz stereo original track and then follow the normal archive
and transcription path.

### Network: firewall, UPnP and port forwarding

Voice audio arrives over UDP on one fixed local port (**50505** by default, set on
the tab). Because the bot sends to Discord first, most networks need nothing. The
voice status says **audio arriving** once packets come in; if it says Discord
reports people talking but **no audio arrives**, UDP is blocked. Work down the list:

- **Allow in Windows Firewall** adds an inbound rule *AudioTranscriber Discord voice
  (UDP)* for this app on that port, for all network profiles, after one UAC prompt.
- **UPnP** (on by default) asks the router to forward the port to this PC each time
  the bot joins; the mapping is removed when the app closes. **Try UPnP now** shows
  the router's answer.
- **Forward the port by hand**: the tab shows the steps with this PC's LAN address
  and the router's admin page (default gateway): add a UDP rule from that external
  port to the same internal port on this PC, reserve the PC's IP in DHCP, then leave
  and join again. Carrier-grade NAT can't be forwarded.

## Diagnostics and bug reports

The app writes a local diagnostic log to `logs\audiotranscriber-YYYYMMDD.log` in
the data root (one file per day, kept 14 days, capped at 10 MB per day). It records
startup details (version, Windows, .NET, CPU/RAM), status and error messages, failed
operations with their exception details, recording/import starts, and update
activity. MCP sessions log into their own data root.

To report a problem, open **Privacy / models → Diagnostics and bug reports** and
choose **Save diagnostics ZIP…**. The ZIP contains the log files, the updater's
`update.log`, the Activity panel (without transcript lines), and `summary.txt`
(app version, install and data folders, Windows/.NET, NVIDIA GPU, FFmpeg and Visual
C++ status, model and GPU status, device and session counts). Your Windows profile
path and user name are replaced with placeholders. Open the ZIP to review it, then
attach it to a GitHub issue. **Open log folder** shows the raw logs. If the app
cannot start, the startup error names the log folder.

## Closing safely

Closing while recording or doing foreground work asks for confirmation. The
window waits for active operations and recording stop/seal, then awaits controller
disposal. It does not hide an exit-time cancellation behind capture Stop to skip
audio tails. If safe shutdown fails, the window stays open with a warning.
