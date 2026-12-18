# Changelog

All notable user-facing changes to SceneQuill are recorded here. Each GitHub Release uses its version's section below as its release notes.

Format: newest first; each version is `## vX.Y.Z - YYYY-MM-DD` with `### Added`,
`### Changed`, `### Fixed`, or `### Removed` groups. Pending changes go under
`## Unreleased` until a release is cut.

## Unreleased

## v0.2.29 - 2026-12-17

### Added
- Live Tasks can suggest actions during recordings. Trusted MCP agents can manage tasks, write notes and change models without restarting SceneQuill. (#127)

## v0.2.28 - 2026-12-16

### Added
- SceneQuill now includes the MIT License, which permits commercial use. Third-party components keep their own licenses. (#125)

## v0.2.27 - 2026-12-16

### Added
- Right-click a session, transcript lines or a note to export the full transcript, a selected passage or the note output. (#123)

### Changed
- Live transcript files are on by default for new setups. SceneQuill keeps your saved choice. (#123)

## v0.2.26 - 2026-12-15

### Fixed
- SceneQuill refreshes its Windows taskbar icon and now tells you how to switch to the open window if you launch it twice. (#121)

## v0.2.25 - 2026-12-15

### Changed
- Notes now converts PDF references to Markdown with page headings and bullet lists on your computer. (#119)

## v0.2.24 - 2026-12-15

### Added
- In Manage templates, Shift-click a range and right-click a selected task to set automatic or manual updates for the group. (#116)

### Changed
- Notes now sorts tasks by folder and name. Built-in templates use shorter names and five TTRPG subfolders. (#115)

## v0.2.23 - 2026-12-15

### Changed
- Speaker checks reuse previous voice analysis and run in parallel when resources allow, slowing down while you record to leave room for your virtual tabletop. (#113)

## v0.2.22 - 2026-12-15

### Changed
- The app and speaker worker now appear as SceneQuill.App and SceneQuill.Worker. Your library, settings and old shortcuts still work. (#111)

## v0.2.21 - 2026-12-15

### Added
- Select a speaker in Transcript → Speaker names, listen to a short preview, and rename them across the session. (#109)

### Fixed
- The transcript no longer jumps to the last line when you set or rename speakers while the queue runs. (#109)

## v0.2.20 - 2026-12-15

### Added

- In Privacy / models → Voice library, preview labeled speech and remove a mistaken recording source without deleting the recording or other sources. (#107)

### Changed

- With voice memory on, Scenequill remembers speakers you name as soon as their voice profiles are ready. You no longer need a separate button. (#107)

## v0.2.19 - 2026-12-15

### Added

- Shift-click a range of Notes tasks and right-click to switch them to live or manual, stop runs, or change favorites. (#105)

### Changed

- A new desktop recording or import with NVIDIA cloud selected and a configured key no longer requires an extra upload checkbox. Local sessions do not opt in. (#105)

### Fixed

- Other sessions’ queued transcription and speaker jobs now wait during recording and resume afterward without losing progress. (#105)
- Closing the app no longer waits up to 65 seconds before canceling local recognition. Switching Whisper between CPU and GPU retries interrupted audio. (#105)

## v0.2.18 - 2026-12-15

### Added

- “DM: What should I say next?” gives guidance on an NPC’s motives, tone, and reactions over several exchanges, even when the transcript lags behind play. (#102)

### Changed

- The Templates tab is now Notes. Search tasks, filter by DM, Player or Favorites, and read results beside the list. Manage templates keeps the full editor. (#102)
- Choose Scenequill downloads for new installations. Older apps can update directly using identical files with the AudioTranscriber name. (#102)

## v0.2.17 - 2026-12-15

### Changed

- Scenequill now checks the renamed GitHub repository and accepts both Scenequill and AudioTranscriber update filenames. (#100)

## v0.2.16 - 2026-12-15

### Added

- Open Templates → TTRPG for three manual prompts: suggest a player reply, summarize the last scene, or help the DM move play forward. (#98)

### Changed

- AudioTranscriber is now Scenequill. Your library, settings, and download filenames stay the same. (#98)
- Automatic app updates are off unless you previously saved an explicit choice. You can still check manually under Privacy / models → Updates. (#98)

## v0.2.15 - 2026-12-10

### Added

- Speakers now fill in automatically in the background as lines are transcribed, when you label or rename a speaker, and on fresh one-click recordings by matching lines directly against remembered voices in your Voice Library. (#96)
- Audio output and microphone devices now refresh automatically when not recording, so plugging in a headset or USB mic updates the device list without clicking **Refresh devices**. (#96)

### Changed

- Removed the now-redundant **Fill speakers from my labels** and **Analyze speakers** buttons from the main **Transcript** toolbar for a cleaner one-click recording workflow (manual **Fill speakers now** remains available under **Speaker names**, and **Analyze selected session speakers** remains under **Privacy / models**). (#96)

## v0.2.14 - 2026-12-10

### Fixed

- Fixed local GPU Parakeet transcription reporting "The Parakeet model is not installed" after the Setup Wizard closed when GPU Parakeet was already installed; the CUDA worker now starts automatically after the wizard and queued chunks wait for GPU initialization instead of failing as blocked. (#95)

## v0.2.13 - 2026-12-10

### Added

- Added an explicit **External API vs Local AI (Ollama / LM Studio)** choice to the **Setup Wizard** (live-updating GPU vs CPU recommendations) and a **Reserve GPU memory for local AI (Ollama / LM Studio)** toggle in **Privacy / models → Transcription**. (#94)

### Changed

- Defaulted fresh installs to **External API** for AI summaries/templates so 8 GB NVIDIA GPUs recommend GPU Parakeet and GPU Whisper by default instead of reserving GPU memory for a local LLM first, and kept the NVIDIA GPU option visible in the Setup Wizard even when Local AI is selected. (#94)

## v0.2.12 - 2026-12-10

### Added

- Added a hardware-aware **Setup Wizard** that opens on first run (or when required local components are missing), detects your CPU, RAM, and GPU, pre-selects the smartest local setup for your PC, and installs Visual C++ runtime, Parakeet (GPU or CPU), speaker diarization models, and optional Whisper with live progress. Re-run it anytime from **Privacy / models → Transcription → Run setup wizard…**. (#92)

### Changed

- Unified **Privacy / models** into a single **Transcription** card at the top showing your active configuration summary with clear **Local vs Cloud**, **Parakeet vs Whisper**, and **GPU vs CPU** choices, and updated the **Record / import** provider dropdown to show live model and device labels plus a notice when changing providers mid-recording. (#92)
- Combined **Local Parakeet** and **Parakeet on the NVIDIA GPU** into a single **Local Parakeet** card on **Privacy / models** that clearly shows whether Parakeet is active on your NVIDIA GPU or CPU, and skips downloading the 465 MiB CPU model at startup when GPU Parakeet is already installed. (#91)
- **Re-transcribe…** can now switch an existing session to your currently selected transcription provider. (#92)

### Fixed

- Active recording sessions are now prioritized ahead of older queued backlogs so live transcription continues immediately without waiting for previous sessions to finish. (#92)
- Updated the pinned speaker diarization model manifest (`wespeaker_en_voxceleb_resnet34_LM.onnx`) to match the current upstream release and automatically replace stale/mismatched model files on disk so speaker labeling works again. (#92)
- Updated the pinned Local Parakeet CPU model manifest (`sherpa-onnx-nemo-parakeet-tdt-0.6b-v3-int8.tar.bz2`) to match the current upstream release so automatic and manual CPU model downloads succeed again. (#91)

## v0.2.11 - 2026-12-06

### Fixed

- Live transcript files in the default folder now include the start date and time to the second (for example `Session 2026-10-09 14-05-30.txt`) and append a number if a file already exists, so starting a new session never overwrites an older transcript. (#86)
- Naming speakers on transcript lines and running **Fill speakers from my labels** now combine all labeled lines for each speaker, merge matching automatic "Speaker N" profiles, and save those voices to the voice library so future lines and recordings name people automatically. (#87)
- The first-time **Run Parakeet on your NVIDIA GPU?** popup (and other confirmation dialogs) now loads the app theme colors instead of appearing transparent with invisible text. (#87)
- GitHub Release assets now display their real filenames (including version and `win-x64` / `linux-x64`) on the Releases page instead of raw `sha256:` hashes. (#87)
- Menus, flyouts, autocomplete dropdowns, and editable combo boxes now use opaque dark theme backgrounds and borders without double inner borders. (#88)

## v0.2.10 - 2026-10-11

### Fixed

- Copies installed with the Windows setup now update themselves automatically. Setup from v0.2.9 or earlier showed "Development build" and never updated; run the new setup once to fix it. (#72)

## v0.2.9 - 2026-10-09

### Added

- Templates are shown in a **folder tree**: set a template's folder (with `/` for subfolders) to organize them, and **New template** adds to the selected folder. (#62)
- Star templates as **favorites** to list them under **★ Favorites** at the top of the tree. (#62)
- The template list is kept in a **template table** (`templates.csv`), so you can add, remove, reorder and edit templates in Excel, LibreOffice or any editor; changes show up in the app within seconds, and **Browse…** links another table file. (#62)

### Changed

- All 16 TTRPG templates are now in the list from the start, in the **TTRPG** folder; existing lists get them once. Delete the ones you don't need; **Add missing built-in templates** brings deleted starter and TTRPG templates back. The TTRPG library picker is gone. (#62)

### Fixed

- Speakers you named in earlier sessions are now recognized by voice much more often while you record: an automatic "Speaker N" gets the remembered name once that speaker has about 20 seconds of clear speech. (#67)

## v0.2.8 - 2026-10-09

### Added

- Templates can fill the model's whole context window, so long sessions (such as a multi-hour D&D game) are sent in full when they fit. Set **Transcript chars** to 0 (now the default); the connection shows the model's context window and has a **Token limit** to cap it. (#61)

### Changed

- Templates that used the old default of 60,000 transcript characters now fill the model's context window instead. Type a number to set a fixed limit again. (#61)

### Fixed

- Templates on Ollama no longer lose most of a long transcript: the app now sets Ollama's context size to fit the prompt instead of using Ollama's 4,096-token default. (#61)

## v0.2.7 - 2026-10-09

### Changed

- **Import file…** on Record / import now also takes a WebVTT (`.vtt`) transcript and opens it as a new session with its timed lines and speaker labels. (#63)

### Removed

- The **VTT / Teams** tab and the Microsoft Teams transcript download are gone. Import `.vtt` files with **Import file…** instead. (#63)

## v0.2.6 - 2026-10-09

### Changed

- LLM connection setup (add, edit, default, models, API keys, test) moved from the Templates tab to the Privacy / models tab; a **Set up…** button next to each template's connection list opens it. (#59)

## v0.2.5 - 2026-10-09

### Changed

- Each session now gets its own live transcript file, named after the session (for example `Session 2026-10-09 14-05.txt`), in `Documents\AudioTranscriber\Live transcripts` by default. Type a path that ends in a file name to keep using one fixed file. (#60)

## v0.2.4 - 2026-10-09

### Changed

- Output templates now use the LLM connection marked **Default** in the connections list, unless you pick another connection in the template's **LLM connection** list (now next to the template name). A connection you add becomes the default. (#56)
- The LLM connections card is simpler: a list of connections, an **Add connection** menu, and one editor for the selected connection, with a **Check image support** button. (#56)

### Fixed

- A template no longer keeps using the first connection (for example Ollama) after you add another one, such as NVIDIA Build. (#56)

## v0.2.3 - 2026-10-09

### Added

- Templates have a **Timestamps on transcript lines** option. Untick it to send only `Speaker: text`, so more of a long session fits; the **Session summary** starter has it off. (#55)

### Changed

- A template's status now says when the start of a long transcript was cut because of **Transcript characters**, so whole-session summaries no longer skip the start without notice. (#55)

## v0.2.2 - 2026-10-08

### Fixed

- The app looks like before again on Windows: the dark title bar with the logo, gold small-caps section headings, tab icons and styled buttons, lists and tables are back, and the error banner shows only when there is an error. (#53)
- Right-click menus work again on transcript lines (set speaker, play line, edit text) and on sessions in the library (continue recording, merge, delete). (#53)
- Windows setup no longer shows a false Microsoft Visual C++ runtime error, installs that runtime when it is really missing, and closes a running copy of the app before it updates it. (#53)
- Jobs no longer fail with "Reparse-point paths are not accepted" when the library or a model folder is under a OneDrive, moved or linked folder. (#53)

## v0.2.1 - 2026-10-06

### Added

- **Add table templates** now also adds templates for token movement, health and conditions, dice rolls from the chat log, the scene and map, and a round-by-round combat log; DM reminders use them to flag low-HP creatures and conditions. (#50)
- **TTRPG template library** on the Templates tab: 16 ready-made tabletop RPG templates (recap, quest log, combat tracker, rulings, lore, locations, calendar, mysteries and clues, spotlight, quotes, in-character journal, spoiler-free player handout, next-session prep, XP and rewards, character changes, improv NPCs), added one at a time or all at once. (#51)
- Templates save a **versioned copy** of each changed update (timestamped files next to the output file, or in the library), with **Keep only the latest N versions** to limit them, an option to turn versioning off, and **Open versions folder**. (#51)

## v0.2.0 - 2026-10-06

### Added

- **Linux support** (x64): the same app runs on Ubuntu, Debian, Fedora and other distributions, recording the output device and microphone through PulseAudio/PipeWire. (#47)
- **Installers**: a per-user Windows setup (Start menu shortcut, uninstaller, Visual C++ runtime check), Linux `.deb` and `.rpm` packages that install their prerequisites automatically, and a Linux `.tar.gz` with `install.sh`; Linux installs add a desktop entry, icons and software-center metadata. (#47)
- Record Discord server voice channels with your own bot (Discord tab): guided app setup with Developer Portal and invite links, every line named after the Discord user speaking, their voice prints learned into the voice library, and Windows Firewall, UPnP and port-forwarding help. (#45)
- Diagnostic logging, plus **Save diagnostics ZIP…** and **Open log folder** on the Privacy / models tab for bug reports. (#43)
- **Recommended setup for this PC** (Privacy / models) reads the CPU, RAM and graphics card memory and fits the engines to them, like a self-hosting calculator: a local template LLM (Ollama) gets the GPU first with the largest Gemma 4 that fits; Parakeet moves to the GPU only when there is room left (otherwise it stays on the fast CPU path); Whisper gets the biggest size the leftover GPU memory or CPU can keep up with, and a new checkbox runs Whisper on the GPU or CPU. **Apply recommended settings** applies it; these are also the defaults until you change a setting. (#44)
- **Add table (VTT) templates** adds a ready-made virtual tabletop assistant: turn order and token positions read from your table screenshot feed live DM reminders (whose turn, monster tactics, rules, story beats not presented yet). (#42)
- Templates can use other templates' outputs, reference files and their own previous output as context, and re-run automatically when those inputs change. (#39)
- Templates can include a screenshot of your virtual tabletop (Roll20, Foundry or any window or screen) for vision models, set up in the new **Table screenshot** card. (#40)
- Output template connections can check whether the selected model accepts images (**Check image support**, also run by **Test**). (#37)

### Changed

- The Ollama connection preset defaults to the `gemma4:e4b` model. (#37)
- The desktop UI is rebuilt on Avalonia (same layout and dark gold theme on Windows and Linux) with the Inter font. (#47)
- Installed Linux copies update themselves too: home-folder installs in place, `.deb`/`.rpm` installs through the system package manager. (#47)

## v0.1.33 - 2026-10-05

### Added

- Re-transcribe a session using the current phrase pause setting. (#36)

## v0.1.32 - 2026-10-04

### Changed

- The live phrase pause is configurable, and its default is raised to 800 ms. (#35)

## v0.1.31 - 2026-10-04

### Added

- Output templates: LLM prompts that are kept updated from the live transcript. (#34)

## v0.1.30 - 2026-09-30

### Added

- Speakers named in past sessions are learned into the voice library. (#33)

## v0.1.29 - 2026-09-30

No changes; rebuild of v0.1.28.

## v0.1.28 - 2026-09-28

### Fixed

- Re-picking the same speaker for another line now works. (#32)

## v0.1.27 - 2026-09-28

### Changed

- Transcription providers are labeled Local CPU, Local GPU, or Internet (NVIDIA cloud). (#31)

## v0.1.26 - 2026-09-28

### Fixed

- Lists stay dark while the window is disabled during close. (#30)

## v0.1.25 - 2026-09-28

### Added

- Voice library: named speakers are remembered across sessions and matched automatically, with controls to rename, forget, or turn remembering off. (#29)

## v0.1.24 - 2026-09-28

### Added

- Shift-click or Ctrl-click to select several sessions. (#28)

### Changed

- The title bar shows the app icon. (#28)

## v0.1.23 - 2026-09-28

### Changed

- All microphone lines can be named, and consecutive same-speaker lines are joined after a speaker fill. (#27)

## v0.1.22 - 2026-09-28

### Added

- Fill in speakers across a recording from the lines you labeled. (#26)

## v0.1.21 - 2026-09-28

### Added

- Continue recording into an existing session, and merge split sessions. (#25)

## v0.1.20 - 2026-09-27

### Changed

- The whole transcript is shown and follows new lines while recording. (#24)

## v0.1.19 - 2026-09-27

### Added

- Delete sessions from the session list (right-click, Delete key, or in bulk by age). (#23)

### Fixed

- The app icon is set on every window so the taskbar shows it. (#22)

## v0.1.18 - 2026-09-27

### Changed

- Consecutive same-speaker transcript rows are merged into one line. (#21)

## v0.1.17 - 2026-09-27

### Added

- Parakeet TDT runs on NVIDIA GPUs via an automatically installed CUDA runtime. (#20)

## v0.1.16 - 2026-09-27

### Changed

- Local CPU Parakeet is the default transcription engine; Whisper remains optional. (#19)

## v0.1.15 - 2026-09-27

### Changed

- Redesigned desktop UI with a dark D&D theme and a compact custom title bar. (#18)

## v0.1.14 - 2026-09-27

### Added

- Parakeet runs on the local NVIDIA GPU when the machine supports it. (#17)

## v0.1.13 - 2026-09-27

### Added

- Falls back to hosted Parakeet when local Whisper is unsure. (#16)

## v0.1.12 - 2026-09-26

### Added

- Right-click speaker labeling that teaches the voice model. (#15)

### Fixed

- The line editor is no longer hidden. (#15)

## v0.1.11 - 2026-09-26

### Changed

- Lower live transcription latency with pause-aligned short chunks and speech-first scheduling. (#14)

## v0.1.10 - 2026-09-26

### Added

- Microphone echo reduction (WebRTC AEC3), so no headset is needed. (#12)

## v0.1.9 - 2026-09-26

### Added

- Live activity log.

### Fixed

- The live transcript file is written during recordings. (#11)

## v0.1.8 - 2026-09-26

### Added

- Headless and UI automation hooks for the MCP server. (#10)

### Fixed

- The diarization worker launches correctly. (#10)

## v0.1.7 - 2026-09-26

### Changed

- Works out of the box: default models download automatically and the microphone is on by default. (#9)

## v0.1.6 - 2026-09-26

### Added

- Automatic updates from the latest GitHub release. (#8)

## v0.1.5 - 2026-09-26

### Added

- FFmpeg is bundled, and prerequisites are checked at startup. (#7)

## v0.1.4 - 2026-09-26

### Added

- App icon for the desktop app and speaker worker. (#6)

## v0.1.3 - 2026-09-26

### Changed

- Unattributed microphone rows are labeled "Me (mic)", with a headphone hint. (#5)

## v0.1.2 - 2026-09-26

### Changed

- Local Whisper defaults to large-v3-turbo with Vulkan GPU acceleration. (#4)

## v0.1.1 - 2026-09-26

### Added

- A session's transcript is mirrored to a text file every few seconds without locking it, so editors can follow it live.

## v0.1.0 - 2026-09-12

Initial release: Windows recording-first audio transcriber with local
transcription, speaker diarization, and session library.
