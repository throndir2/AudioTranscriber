# Export and share a transcript

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against ff3dbe1
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.App/MainWindow.axaml.cs`, `src/SceneQuill.App/DesktopDialogs.cs`, `src/SceneQuill.App/TemplatesViewModel.cs`, `src/SceneQuill.Storage/TranscriptExporter.cs`, `src/SceneQuill.Storage/LiveTranscriptFile.cs`, `tests/SceneQuill.Storage.Tests/PersistenceTests.cs`

**The Export button saves the entire session**, even after a search or speaker filter.
Use the right-click menu for a shorter passage or a note.

## Save only the selected lines

1. Save your corrections in **Transcript**.
2. Select a line. Hold Shift to select a range or Ctrl to add individual lines.
3. Right-click a selected line. Choose **Export this line** or **Export N lines**. Check the count.
4. Choose TXT, SRT or WebVTT and save the file.

TXT keeps the lines as displayed. Subtitles keep the original times and individual cues.
Excerpts include speaker names but no session header, raw alternatives or separate source file.

## Save one note

Right-click one task with output in **Notes** or **Manage templates**. Choose **Export note…**.
Save a Markdown (`.md`) or plain text (`.txt`) copy. This does not run the task or change its output settings.

## Choose a format

| What the recipient needs | Format | What to check |
| --- | --- | --- |
| A document to read | TXT, plain text | Consecutive lines from one speaker can appear together. |
| Subtitles for a video player | SRT | Check the player supports SRT and compare the first and last subtitles with the audio. |
| Captions for a website or another SceneQuill session | WebVTT, a `.vtt` file | Captions include times, not the recording. |
| Detailed data for another application | JSON | The file can include original words, corrections, timing and source details. |

## Save the full transcript

1. Select the correct session on the left.
2. Check **Jobs** for unfinished or blocked work.
3. Open **Transcript**. Check speaker names and save your text corrections.
4. Right-click the session and choose **Export full transcript**. Select a file type and location.
5. Open the saved file outside SceneQuill. Check the first and last lines, names and timestamps.
6. Review the file for private information before sending it.

Text and subtitle exports include a separate file with information about the source.
Review that file separately. Do not send it unless the recipient needs it.
If you corrected sensitive words, avoid sharing JSON without checking the original text too.

## Choose between a live file, an export and a backup

- **Live file:** [On by default](Transcripts-and-Search.md#live-transcript-file) for new setups. SceneQuill rewrites the file, including changes to names. Do not edit it.
- **Export:** Use this for a copy at one point in time. Export again after further corrections.
- **Backup:** Close SceneQuill and [copy the whole library](Data-and-Recovery.md#sqlite-library-location-and-backup) to keep audio and editable sessions.

Deleting a session does not remove exported files or the live file. Check shared folders and copies separately.
