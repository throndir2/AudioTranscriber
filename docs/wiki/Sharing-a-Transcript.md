# Export and share a transcript

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Storage/TranscriptExporter.cs`, `src/SceneQuill.Storage/LiveTranscriptFile.cs`

**Export includes the entire session.** A search or speaker filter changes what you see, not what goes into the file.
To share a short passage, make a separate copy with only the text you intend to send.

## Choose a format

| What the recipient needs | Format | What to check |
| --- | --- | --- |
| A document to read | TXT, plain text | Consecutive lines from one speaker can appear together. |
| Subtitles for a video player | SRT | Check the player supports SRT and compare the first and last subtitles with the audio. |
| Captions for a website or another SceneQuill session | WebVTT, a `.vtt` file | Captions include times, not the recording. |
| Detailed data for another application | JSON | The file can include original words, corrections, timing and source details. |

## Save the file

1. Select the correct session on the left.
2. Check **Jobs** for unfinished or blocked work.
3. Open **Transcript**. Check speaker names and save your text corrections.
4. Choose **Export…** and select a file type and location.
5. Open the saved file outside SceneQuill. Check the first and last lines, names and timestamps.
6. Review the file for private information before sending it.

Text and subtitle exports include a separate file with information about the source.
Review that file separately. Do not send it unless the recipient needs it.
If you corrected sensitive words, avoid sharing JSON without checking the original text too.

## Choose between a live file, an export and a backup

- **Live file:** Use this to follow a session in another app. SceneQuill rewrites the file, including changes to names. Do not edit it.
- **Export:** Use this for a copy at one point in time. Export again after further corrections.
- **Backup:** Close SceneQuill and [copy the whole library](Data-and-Recovery.md#sqlite-library-location-and-backup) to keep audio and editable sessions.

Deleting a session does not remove exported files or the live file. Check shared folders and copies separately.
