<div align="center">

<img src="src/SceneQuill.App/Assets/AppIcon.png" alt="SceneQuill icon" width="112">

# SceneQuill

**Status:** Implemented

**Last Updated:** 2026-12-16

**Audience:** Users and contributors

**Last verified:** 2026-12-16 against ae1b886

**Code:** `src/SceneQuill.App`, `src/SceneQuill.Application`, `src/SceneQuill.Audio`, `src/SceneQuill.Diarization`, `src/SceneQuill.Providers`, `src/SceneQuill.Storage`, `src/SceneQuill.Integrations`, `src/SceneQuill.Discord`

### Record the conversation. Find who said what. Turn it into session notes.

SceneQuill (formerly AudioTranscriber) turns tabletop games, meetings, and interviews into searchable transcripts on Windows and Linux.
Use optional AI templates to recap a scene, suggest dialogue, or track decisions.
Choose a SceneQuill download. Older apps use identical AudioTranscriber downloads. Data folders keep their existing names.

[![Latest release](https://img.shields.io/github/v/release/throndir2/Scenequill?style=for-the-badge&color=c9a227&label=latest)](https://github.com/throndir2/Scenequill/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/throndir2/Scenequill/total?style=for-the-badge&color=a67c00)](https://github.com/throndir2/Scenequill/releases)
![Windows x64](https://img.shields.io/badge/Windows-x64-8d6e1f?style=for-the-badge&logo=windows&logoColor=white)
![Linux x64](https://img.shields.io/badge/Linux-x64-8d6e1f?style=for-the-badge&logo=linux&logoColor=white)
![Runs locally](https://img.shields.io/badge/runs-local%20by%20default-6b5414?style=for-the-badge)
![Free](https://img.shields.io/badge/price-free-4e3d0e?style=for-the-badge)

<a href="https://github.com/throndir2/Scenequill/releases/latest"><img src="https://img.shields.io/badge/Download-for%20Windows-c9a227?style=for-the-badge&logo=windows&logoColor=white" alt="Download SceneQuill for Windows" height="44"></a>
&nbsp;
<a href="https://github.com/throndir2/Scenequill/releases/latest"><img src="https://img.shields.io/badge/Download-for%20Linux-c9a227?style=for-the-badge&logo=linux&logoColor=white" alt="Download SceneQuill for Linux" height="44"></a>
&nbsp;
<a href="https://www.buymeacoffee.com/throndir" target="_blank"><img src="https://cdn.buymeacoffee.com/buttons/v2/default-yellow.png" alt="Buy Me A Coffee" height="44"></a>

[Features](#-everything-it-does) · [Screenshots](#-take-a-look) · [Get started](#-up-and-running-in-a-minute) · [Wiki](https://github.com/throndir2/Scenequill/wiki)

</div>

<br>

<img src="docs/images/transcript.png" alt="SceneQuill with a line from Speaker 3 selected in a fictional lighthouse adventure">

<p align="center"><i>A game night, transcribed on your own computer with every speaker named. Label two lines yourself and the app labels the rest by voice.</i></p>

---

## 🎧 Never take notes again

Press **Record** and SceneQuill captures whatever your PC is playing (a
call, a stream, a game session, a lecture) plus your own microphone. It writes
the words down **live** as people talk, figures out **who is talking**, and
keeps everything in a library you can search.

Local sessions run **on your own PC**: they need no account, API key, upload, or
subscription. You can choose hosted providers and approve specific uploads.
The speech model downloads by itself the first time you start the app.

<table>
<tr>
<td align="center" width="25%">🔴<br><b>One click</b><br>Every setting has a working default</td>
<td align="center" width="25%">⚡<br><b>Fast</b><br>14–20× real time on a desktop CPU</td>
<td align="center" width="25%">🗣️<br><b>Knows voices</b><br>Speakers get named and remembered</td>
<td align="center" width="25%">🔒<br><b>Private</b><br>Nothing leaves your PC unless you allow it</td>
</tr>
</table>

## 💡 Made for

> 🎲 **Tabletop game night.** Record the whole session, ask an AI for *"DM guidance for the current scene"* from your own adventure PDFs, and get a list of NPCs and loot that updates as you play. Running Roll20 or Foundry? The **VTT assistant** reads the turn order and battle map from a screenshot and reminds you whose turn it is, what the monsters should do, and which clues you haven't revealed yet.

> 💼 **Meetings and calls.** Teams, Zoom, Discord, whatever your PC plays. Your microphone is its own track and echo reduction means no headset is needed.

> 🎮 **Discord servers.** Invite your own bot to a voice channel and every line is named after the Discord user who said it, no speaker guessing needed.

> 🎓 **Lectures and long recordings.** Import hours of audio or video and come back to a timestamped, searchable transcript. Click any line to hear it.

> 🎬 **Subtitles.** Export SRT or WebVTT with timestamps, or plain text and JSON.

> 🤖 **AI agents.** Built-in MCP servers let Copilot, Claude and other agents record, transcribe and read transcripts for you.

## ✨ Everything it does

<table>
<tr>
<td width="50%" valign="top">

### 🎙️ Record anything
- Captures the **output device** you pick (WASAPI on Windows, PulseAudio/PipeWire on Linux), so it hears everything your PC plays.
- Records **Discord server voice channels** through your own bot, with every line named after the Discord user who said it.
- Adds your **microphone as a separate track**, with **echo reduction** so the call isn't transcribed twice.
- **Import** long audio or video files (FFmpeg is bundled).
- **Continue** a session later, or **merge** sessions that got split.
- The original audio is saved first, so a slow PC never loses a word.

</td>
<td width="50%" valign="top">

### ⚡ Fast, accurate, local
- **NVIDIA Parakeet TDT v3** on your CPU by default: 25 European languages, detected automatically.
- In a small 48-clip test, it made **about a third fewer word errors** than Whisper large-v3-turbo and used far less CPU ([historical results](docs/providers.md#local-parakeet-default)).
- Have an **NVIDIA GPU**? On Windows the app offers to run Parakeet on it instead.
- **Recommended setup for this PC** reads your CPU, RAM and graphics card and fits the speech models and a local AI model to them.
- **Local Whisper** for any other language.
- Optional **NVIDIA cloud** models, only when you allow it for a session.

</td>
</tr>
<tr>
<td valign="top">

### 🗣️ Knows who's talking
- **Automatic speaker labels**, worked out on your PC.
- Right-click a line to **name the speaker**. Matching speakers fill in automatically by voice as lines arrive and as you label them.
- The **voice library** remembers people, so the next recording names them for you.
- Gave someone two names? Use the same name twice and they **merge**.
- Name your **microphone** once and every mic line follows.

</td>
<td valign="top">

### 🔎 A transcript you can use
- **Live text** while you record, with a pause setting for short or long lines.
- **Search** every line, **filter by speaker**, **jump** to a time.
- **Double-click** a line to play the audio.
- **Fix mistakes** without losing what the model originally heard.
- **Re-transcribe** a session with a different phrase pause.

</td>
</tr>
<tr>
<td valign="top">

### 🧠 AI notes that keep up
- **Output templates**: write a prompt once (*session summary*, *DM guidance*, *NPCs*, *action items*) and an AI keeps the answer current as the transcript grows.
- Works with **OpenRouter, NVIDIA Build, OpenAI**, or a model on your own PC with **Ollama or LM Studio**.
- Point it at a folder of **PDFs and notes** to use as reference.
- **Chain templates** together, and let vision models see a **screenshot of your virtual tabletop** (Roll20, Foundry or any window). A ready-made **VTT assistant** turns it into live DM reminders.
- Results show up in the app and can be written to a file.

</td>
<td valign="top">

### 📤 Takes your words anywhere
- Export **text, JSON, SRT and WebVTT**.
- A **live transcript file** that refreshes as you talk. Keep it open in VS Code or any other app.
- Import **WebVTT** transcripts (for example from Teams or Zoom) as new sessions.
- **MCP servers** for AI agents, both headless and driving the real window.

</td>
</tr>
</table>

**Plus the small things:** real installers for Windows and Linux (`.exe`, `.deb`,
`.rpm` when available), optional updates from GitHub releases (off by default, checked against SHA-256 before
installing), a live activity log that shows what's happening, a jobs view with
pause, resume and cancel, bulk-deleting old sessions, safe recovery after a crash, a
one-click **diagnostics ZIP** for bug reports (with your user name scrubbed), and a
dark gold theme.

## 📸 Take a look

<table>
<tr>
<td width="50%"><img src="docs/images/record.png" alt="Record / import tab with Start recording, new-session settings and live activity"><p align="center"><b>Press Start and go</b><br>Sensible defaults, live activity on the side.</p></td>
<td width="50%"><img src="docs/images/speakers.png" alt="Speaker 3 selected with Play preview and a new name, Ferry keeper"><p align="center"><b>Listen before you rename</b><br>Preview a speaker and change their name throughout the session.</p></td>
</tr>
<tr>
<td><img src="docs/images/templates.png" alt="Notes task list and an example recap of the lighthouse adventure"><p align="center"><b>Review a recap</b><br>Read, copy or update a note from the transcript.</p></td>
<td><img src="docs/images/note-editor.png" alt="Template editor with prompt, update interval and transcript input"><p align="center"><b>Choose what goes into a note</b><br>Edit the prompt and select the inputs.</p></td>
</tr>
<tr>
<td><img src="docs/images/jobs.png" alt="Jobs tab with six paused jobs and the Resume transcription button"><p align="center"><b>Manage the queue</b><br>Pause processing without stopping the recording.</p></td>
<td><img src="docs/images/privacy-models.png" alt="Privacy / models with local transcription and the voice library"><p align="center"><b>Choose what stays local</b><br>Review speech models and voice memory.</p></td>
</tr>
</table>

<p align="center"><sub>Windows screenshots with fictional sessions and an example recap. See the <a href="docs/wiki/Discord.md">Discord setup guide</a> for server recording.</sub></p>

## 🚀 Up and running in a minute

1. **[Download the latest release](https://github.com/throndir2/Scenequill/releases/latest)** for your system:

   | System | Download | Install |
   | --- | --- | --- |
   | **Windows 10/11 x64** | `Scenequill-<version>-win-x64-setup.exe` | Run it. Installs for your user only (no admin) with a Start menu shortcut and an uninstaller. Prefer no installer? Extract the `win-x64.zip` and run `SceneQuill.App.exe`. |
   | **Ubuntu / Debian / Mint** | `scenequill_<version>_amd64.deb` | `sudo apt install ./scenequill_<version>_amd64.deb` |
   | **Fedora / openSUSE** | `scenequill-<version>-1.x86_64.rpm` | `sudo dnf install ./scenequill-<version>-1.x86_64.rpm` |
   | **Any other Linux** | `Scenequill-<version>-linux-x64.tar.gz` | Extract it and run `./install.sh` (installs to your home folder; `--system` for `/opt`). |

2. Start **SceneQuill** from the Start menu or your app launcher. The speech and
   speaker models download and verify themselves on first start (you can record while
   they download).
3. Click **Start recording**. That's it. 🎉

> [!NOTE]
> SceneQuill runs on 64-bit Windows and Linux. Everything it needs, including
> FFmpeg and the .NET runtime, is bundled. On Linux, `apt`/`dnf` install the few system
> libraries it uses (PulseAudio/PipeWire client, ICU, X11, fontconfig) automatically, and
> `install.sh` offers to install them with your distro's package manager. On Windows the
> installer isn't code-signed, so SmartScreen may ask you to confirm; if the Microsoft
> Visual C++ runtime is missing, the installer and app run Microsoft's installer for you.
> GPU Parakeet is Windows-only for now; Linux runs Parakeet on the CPU.

New to it? The **[First Steps](https://github.com/throndir2/Scenequill/wiki/First-Steps)**
page in the wiki walks through your first session. You can also [record a call](docs/wiki/Recording-a-Call.md),
[review the queue](docs/wiki/Working-Through-the-Queue.md), [make a recap](docs/wiki/Notes-and-Recaps.md) or [share a transcript](docs/wiki/Sharing-a-Transcript.md).

## 🔒 Private by design

- **Local by default.** Recording, transcription and speaker labels all run on your PC.
- **Local by default.** Starting a desktop recording or import with NVIDIA cloud selected and a configured key permits upload of all enabled audio tracks.
- **Keys stay out of files.** An NVIDIA key is kept in memory unless you ask the app to remember it, encrypted for your user account.
- **Your audio is safe.** Originals stay on disk with checksums, so transcripts can be rebuilt at any time.

More in [Privacy and Uploads](https://github.com/throndir2/Scenequill/wiki/Privacy-and-Uploads).

## ☕ Support SceneQuill

Made by one person. If it saves you some note-taking, a coffee helps keep it going!

<a href="https://www.buymeacoffee.com/throndir" target="_blank"><img src="https://cdn.buymeacoffee.com/buttons/v2/default-yellow.png" alt="Buy Me A Coffee" height="44"></a>

## 📚 Learn more

The **[SceneQuill Wiki](https://github.com/throndir2/Scenequill/wiki)** has
a guide for every feature, troubleshooting, known limits, and everything for
developers:

| Using it | Building it |
| --- | --- |
| [First Steps](https://github.com/throndir2/Scenequill/wiki/First-Steps) · [Recording and Importing](https://github.com/throndir2/Scenequill/wiki/Recording-and-Importing) · [Transcripts and Search](https://github.com/throndir2/Scenequill/wiki/Transcripts-and-Search) · [Speakers and Voice Library](https://github.com/throndir2/Scenequill/wiki/Speakers-and-Voice-Library) · [Output Templates](https://github.com/throndir2/Scenequill/wiki/Output-Templates) · [Transcription Providers](https://github.com/throndir2/Scenequill/wiki/Transcription-Providers) · [Troubleshooting](https://github.com/throndir2/Scenequill/wiki/Troubleshooting-FAQ) | [Developer Guide](https://github.com/throndir2/Scenequill/wiki/Developer-Guide) · [Architecture](https://github.com/throndir2/Scenequill/wiki/Architecture-and-Conventions) · [MCP Hooks](https://github.com/throndir2/Scenequill/wiki/MCP-Hooks) · [Validation and Testing](https://github.com/throndir2/Scenequill/wiki/Validation-and-Testing) · [Benchmarks](https://github.com/throndir2/Scenequill/wiki/Benchmarks) · [Releasing](https://github.com/throndir2/Scenequill/wiki/Releasing) |

The wiki's source lives in [`docs/wiki`](docs/wiki), and detailed reference docs
are in [`docs`](docs).

**Building from source** (PowerShell on Windows x64; `Publish.ps1 -Runtime linux-x64` cross-builds Linux):

```powershell
.\scripts\Setup.ps1      # pinned .NET 10 SDK into .tools, nothing global
.\scripts\Start-App.ps1  # run the app
.\scripts\Test.ps1       # run the tests
.\scripts\Publish.ps1    # build artifacts\publish\win-x64 (-Runtime linux-x64 for Linux)
.\scripts\Clean.ps1      # delete build output; -All also deletes .tools and .models (docs\cleanup.md)
```

## License

SceneQuill uses the [MIT License](LICENSE). You may use, modify and distribute it, including for commercial purposes.
Keep the copyright and permission notices with copies or substantial portions of the software.
Third-party libraries, tools and models retain their own licenses. See the `licenses` folder in the download and the notices supplied with each model.
