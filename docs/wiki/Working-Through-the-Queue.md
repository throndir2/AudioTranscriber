# Work through the queue without losing your place

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.App/MainWindow.axaml.cs`, `src/SceneQuill.Application/AppController.cs`, `src/SceneQuill.Application/SpeakerBudget.cs`

You can review finished lines while the app works on the rest. You do not need to pause the queue to name speakers.
Recording saves sound. Transcription turns it into words. Speaker analysis checks who spoke. These steps can finish at different times.

## Read the Jobs tab

Select the session on the left. Open **Jobs** and check the counts for that session.

![Six paused jobs for Harbor council. Resume transcription is beside Pause transcription.](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/jobs.png)

| Status | What to do |
| --- | --- |
| Queued or retrying | Check **Live activity** for a download or retry message. Check whether another session is recording. |
| Running | Let the job finish. You can still review earlier lines. |
| Complete | Review the result in **Transcript**. Other jobs may still need time to add names. |
| Failed or blocked | Read the error before retrying. Check [models, media files and cloud access](Troubleshooting-FAQ.md). |
| Paused or canceled | Check why processing stopped. Use **Resume transcription** for paused work when you are ready. |

During recording, SceneQuill gives the active session priority. Other sessions can wait until recording stops.
Speaker checks can also slow down to leave resources for your call or game.
Stopping the recording does not undo a manual pause or cancellation.

## Review a long session in stages

1. Open **Transcript** and scroll to a line you want to check.
2. Select the line. Double-click it to hear the original audio.
3. Use **Selected line** to fix one label or [Speaker names](Speakers-and-Voice-Library.md#listen-to-numbered-speakers) to name a whole group.
4. Choose **Save text** for any changes to the words before you select another line.
5. Note the timestamp before switching sessions. Use **Find / jump** to return to it later.

Queue updates do not force you to the last line while you edit. A name change can join nearby lines from the same speaker.
To follow new lines again, clear the line selection and scroll to the end.

## Choose the right stop control

| Goal | Control |
| --- | --- |
| Finish capturing sound and let the queue continue | **Stop recording** |
| Temporarily stop transcription for the selected session | **Jobs → Pause transcription** |
| Stop listening to a sample | **Stop** beside the playback controls |
| Stop a note from updating automatically | Right-click the task in **Notes** and choose **Set to manual** |

**Do not use Re-transcribe to restart a stalled job.** It replaces recognized text and discards corrections.
See [Managing sessions](Managing-Sessions.md) before you start over.

Before you [export](Sharing-a-Transcript.md), check for remaining jobs and listen to the last passage.
An export is a copy. Later changes do not update it.
