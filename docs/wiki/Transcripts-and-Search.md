# Transcripts and Search

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against ff3dbe1
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.App/TranscriptPresentation.cs`, `src/SceneQuill.Storage`

Select a session and open **Transcript**. The grid shows the whole transcript. During
recording, new lines appear at the bottom and the grid follows them while you are
already scrolled to the end with no line selected. Select a line to review it while the [queue runs](Working-Through-the-Queue.md).

![The selected line appears below the transcript beside the original words](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/transcript.png)

## Search and jump

Search uses effective text, including saved corrections, and can be combined with a
speaker filter. **Find / jump** accepts seconds, `mm:ss`, or `hh:mm:ss`; hours can
exceed 23.

## Corrections

Click a line to edit it below the grid. The left box is your correction; **Save text**
stores it. The right box preserves raw recognition. **Restore raw** removes your
correction. Raw recognition and corrections stay separate.

Consecutive rows from the same known speaker and track may be displayed as one wrapped
line when close together. This is display-only; JSON, SRT, and WebVTT keep the original
rows.

## Playback

Double-click a line, choose **▶ Play**, or right-click **Play line**. Playback uses that
line's own track and stored start timestamp. **Track playback** lets you choose an
original track and timestamp separately.

Playback is one track at a time. Coarse cues do not become word-accurate seeking, and a
VTT-only track without linked audio cannot be played.

## Exports

**Export** writes the whole selected transcript, independent of the current search, as
TXT, JSON, SRT, or WebVTT. JSON keeps raw text, corrections, timing, and source fields.
Full text and subtitle exports include a separate file with source information.
Right-click a selection to [export only those lines](Sharing-a-Transcript.md#save-only-the-selected-lines) without the extra file.

## Live transcript file

On **Record / import**, **Write transcript to a live text file** starts on for new setups.
SceneQuill keeps your saved choice, including Off. Clear the checkbox to stop automatic writes.
The default folder is `Documents\AudioTranscriber\Live transcripts`. Each session gets
its own file, named after the session and its start date and time to the second, for
example `Session 2026-10-09 14-05-30.txt`. If a file with that name already exists when
a new session starts, a numeric suffix such as ` (2)` is appended so older transcripts
are not overwritten. To use one fixed file, type a path that ends in a file
name, such as `C:\Notes\live.txt`. The app checks for changes every three seconds and
also reacts when recognized text changes. It rewrites the file only when its content changes.

The live file uses the same merged TXT-style lines as export: `[hh:mm:ss.fff -
hh:mm:ss.fff] Speaker: text`. Corrections and speaker renames appear on the next
refresh. The file is not locked exclusively, so VS Code or another reader can keep it
open. Treat it as read-only because edits are overwritten.
