# Managing Sessions

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Application/AppController.cs`, `src/SceneQuill.Storage`

Right-click a session on the left to see its actions. Shift-click selects a range. Ctrl-click adds or removes one selection.
The **Delete** key starts deletion. It does not open the general menu.

## Continue recording

1. Stop the current recording. Wait for any import into the target session to finish.
2. Select the session you want to extend.
3. Open **Record / import** and check the sound devices.
4. Choose **Continue** with the existing session name, not **Start recording**.
5. Check the session name beside **RECORDING**.

Use this after a break if you want one transcript. Use **Start recording** for a separate meeting.

## Merge sessions

Select several sessions and right-click **Merge N selected sessions…**. This is for
split recordings that belong together. After merging, transcript rows from the same
known speaker can also display as one wrapped line when they are close together.

## Delete sessions

Right-click one or more sessions, press **Delete**, or use the trash button above the
list. **Delete sessions** can select sessions by age: older than a week, 30/90 days, 6
months, or a year.

Deleting removes that session's transcript, speakers, and jobs. The app also attempts to
delete its retained audio folders. Files in use can remain; the app reports those folders.
Deletion cannot be undone. Exported files and the live transcript file are left alone.
Stop a recording before deleting its session.

## Re-transcribe with the current phrase pause

**Re-transcribe…** on the Transcript tab re-cuts a recorded or imported session using
the current **Pause that ends a phrase** setting. It replaces chunks, drops old
recognition jobs and recognized lines, and queues recognition plus speaker analysis
again.

Original audio is untouched. Manual speaker labels are kept as time-ranged hints for the
new lines they cover by at least half. Text corrections are discarded because
recognition is redone.

## Jobs

Starting or continuing a recording holds other sessions' queued speech and speaker jobs until capture stops.
The app does not delete their audio or results. Manually paused or canceled jobs stay that way.

**Jobs** shows aggregate counts and the newest 100 job details or errors. Pause, resume,
and cancel affect transcription for the selected session, not recording. Resume is
explicit after fixing a key, consent, quota, model, or FFmpeg issue; the app does not
silently choose another provider.
