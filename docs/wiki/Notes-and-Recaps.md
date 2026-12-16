# Make meeting notes or a game recap

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against 68d5d53
**Code:** `src/SceneQuill.App/MainWindow.axaml`, `src/SceneQuill.App/TemplatesViewModel.cs`, `src/SceneQuill.App/Templates`

A transcript records what people said. A note is a draft that a text model writes from the inputs you select.
If you only need the words or subtitles, [export the transcript](Sharing-a-Transcript.md). You do not need a text model.

## Make a first note

1. Finish recording before you make notes for a different session. Transcript tasks use the active recording first.
2. Select the session on the left.
3. Check important names, amounts and dates in **Transcript**.
4. Open **Privacy / models → Template LLM connections**. An LLM is a model that reads and writes text.
5. Select **Add connection** and choose a service you use. For a local server, see [connection settings](Output-Templates.md#llm-connections).
6. Choose a model and select **Test**.
7. Open **Notes** and select **Session summary** in **General**.
8. Select **Edit prompt and inputs**. Check the connection and select **Transcript** as the input.
9. Leave reference files, screenshots and automatic updates off for the first run.
10. Choose **Back to notes**, then **Update now**.
11. Read the result before you use **Copy**. Use **History** to compare saved versions.

![Notes with a fictional lighthouse recap and the controls for updating or copying it](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/templates.png)

**Privacy:** Local speech recognition does not make notes local. A hosted connection receives the inputs you send and can charge for each run.
Check [Privacy and uploads](Privacy-and-Uploads.md#output-templates) before using private material.

## Example: decisions from a meeting

![Edit prompt and inputs with only the transcript selected](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/note-editor.png)

Use **Edit prompt and inputs** to give the task instructions like these:

> List confirmed decisions first. Then list each action, its owner and the due date.
> Write “not stated” for a missing owner or date. Put suggestions that nobody approved under Open questions.

If the note says “Lee will send the draft on Friday,” search for “Friday” in the transcript.
Play the surrounding lines. Check whether Lee agreed or someone only suggested the date.

## Example: a recap for players

Choose a task under **Player**. Check its inputs before you run it. The **DM** and **Player** filters do not restrict access to information.

> Write a short recap for players. List places visited, people met and unfinished goals.
> Use only events the characters witnessed. Mark rumors as rumors. Do not invent motives or future events.

Remove private material from the inputs first. A prompt cannot guarantee that a model will keep a secret.
Read the whole recap for spoilers before you share it.

## Change several tasks at once

1. Select the first task in **Notes** or **Manage templates**. Select a task, not a folder.
2. Hold Shift and left-click the last task in the range.
3. Right-click a highlighted task. Check that the selected range contains only the tasks you want.
4. Choose **Set to manual** to prevent future automatic runs. Choose **Set to live (automatic)** to run when inputs change.

![Menu for three manual tasks. Set to live is available and Set to manual is dimmed.](https://raw.githubusercontent.com/throndir2/Scenequill/main/docs/images/note-menu.png)

Use **Stop running tasks** to cancel work already in progress. Stopping a run does not turn off automatic updates.
To stop current and future runs, set the tasks to manual and then stop them.

## If a note misses the beginning

Check the task status for a warning that the transcript was shortened. A model can read only a limited amount of text at once.
**Transcript chars (0 = fill)** uses the space available. It does not guarantee that the whole session fits.
Use fewer reference files or choose a model that can read more text. Run the task again and check the result.

Next: [Live updates and saved copies](Output-Templates.md#live-notes) · [Scene prompts](Output-Templates.md#scene-prompts)
