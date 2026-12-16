# Installing SceneQuill

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against d32ca08
**Code:** `installer`, `scripts/Release.ps1`, `src/SceneQuill.App/AppUpdater.cs`, `src/SceneQuill.App/Prerequisites.cs`

SceneQuill runs on Windows x64 and Linux x64. Open the [latest release](https://github.com/throndir2/Scenequill/releases/latest) and expand **Assets**.
On Windows, choose the Scenequill file ending in **-setup.exe**. You do not need the source code or a separate .NET installation.
Files ending in `.sha256` are for checking downloads. They are not installers. Builds are unsigned.

Files named AudioTranscriber support older updaters. You only need one download.
If a Linux package is missing, use the Linux `.tar.gz` file. After installation, [make a test recording](First-Steps.md).

| System | Asset | Install |
| --- | --- | --- |
| Windows 10/11 | `Scenequill-<tag>-win-x64-setup.exe` | Run it. Installs for your user into `%LOCALAPPDATA%\Programs\AudioTranscriber` with a Start menu shortcut and an uninstaller (Settings → Apps). Add `/S` for a silent install. |
| Windows (portable) | `Scenequill-<tag>-win-x64.zip` | Extract to a folder you can write to and run `SceneQuill.App.exe`. Keep the whole folder together. |
| Ubuntu, Debian, Mint, Pop!_OS | `scenequill_<version>_amd64.deb` | `sudo apt install ./scenequill_<version>_amd64.deb` |
| Fedora, openSUSE, RHEL | `scenequill-<version>-1.x86_64.rpm` | `sudo dnf install ./scenequill-<version>-1.x86_64.rpm` (`zypper install` on openSUSE) |
| Any other Linux | `Scenequill-<tag>-linux-x64.tar.gz` | Extract, then `./install.sh` (home-folder install) or `./install.sh --system` (`/opt`, uses sudo). `./uninstall.sh` removes it. |

The packages bundle the .NET runtime, FFmpeg/FFprobe, SQLite and the speech/speaker
runtimes. System prerequisites can still be required. The packages also
include documentation, model notices, dependency license files and a package inventory
under `licenses`.

## Prerequisites

**Windows:** local Whisper needs the Microsoft Visual C++ 2015-2022 x64 runtime (14.40 or
newer). The setup installs it if it is missing, and the app checks again on startup and
runs Microsoft's official installer if needed (approve the Windows prompt).

**Linux:** the app uses a few system libraries: the PulseAudio client (`libpulse`, served
by PipeWire on modern desktops) and `pactl` for recording, ICU, fontconfig and X11 for the
window (it runs under Wayland through XWayland). Package managers resolve the declared dependencies. `install.sh` checks selected libraries
and `pactl`, not every prerequisite. It offers to install dependencies
with `apt-get`, `dnf`, `zypper` or `pacman` (`--yes` answers for you).
Its package lists are fixed and can differ from your distribution's package names.

The default local models download on first start and are verified before use. You can
start recording while they download; queued audio is transcribed when they are ready.

## Linux package installation

Use `scenequill` to start the app after installation. The old `audiotranscriber` command also works.

Use the `.deb` package on Debian-based systems or the `.rpm` package on RPM-based
systems. The table above gives the package names and installation commands. The tarball
also includes a home-folder installer.

Run `uninstall.sh` from the extracted tarball to remove a home-folder installation.
Use `uninstall.sh --system` for a system installation. The installer removes these
scripts from the installed application folder.

## Linux notes

- Recording captures the **monitor** of the selected output (what you hear) plus the
  selected microphone, through PulseAudio or PipeWire (`pipewire-pulse`).
- GPU Parakeet is Windows-only for now; Linux runs Parakeet on the CPU. Whisper can use the
  GPU through Vulkan (`libvulkan1`).
- Saved keys are encrypted with a random per-user key in `~/.config/AudioTranscriber`
  (readable only by your account). Windows uses DPAPI.
- The app appears in your launcher as **SceneQuill** with its icon, and in GNOME
  Software / KDE Discover through its AppStream metadata.

## Updates

Automatic updates are off by default. Choose SceneQuill downloads. Files with the old name support older updaters. With
automatic updates on, the app downloads and verifies the new version in the background,
then installs it when the app closes or when you choose **Restart to update**:

- Windows (setup or ZIP): the files are replaced in place.
- Linux home-folder installs (`install.sh`): the tarball is applied in place.
- Linux `.deb`/`.rpm` installs: the new package is installed through `apt`/`dnf` after you
  approve the system password prompt.

For details, see [Updates and Closing](Updates-and-Closing.md) and the source docs at
[docs/usage.md](../usage.md).
