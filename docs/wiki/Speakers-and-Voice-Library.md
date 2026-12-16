# Speakers and Voice Library

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users and contributors
**Last verified:** 2026-12-15 against 8cb7c0b
**Code:** `src/AudioTranscriber.App/MainViewModel.cs`, `src/AudioTranscriber.App/MainWindow.axaml`, `src/AudioTranscriber.Application/AppController.cs`, `src/AudioTranscriber.Diarization`, `src/AudioTranscriber.Storage`

Speaker labels are editable display labels, not verified identities. The speaker model
matches voices, not names.

## Set who is speaking

You can label one or more transcript lines by right-clicking and choosing **Set speaker
for …**, by typing a name in **Selected line**, or by renaming on the **Speaker names**
tab.

A name that already exists, case-insensitively, reuses that speaker. Choosing the name
of another speaker merges the two after confirmation. Lines you label show **Set by
you** and later analysis does not change them.

## Fill speakers automatically

Speakers fill in automatically in the background as lines are transcribed, when you
label or rename a speaker, and as remembered voices are matched from the voice library:

1. Right-click a few lines for each person and **Set speaker** (or let remembered voices
   from the voice library match automatically on a new recording).
2. Unlabeled lines are matched by voice automatically using cached per-line voice
   fingerprints, and short unclear gaps between lines of the same speaker are bridged.

Eligible lines are compared with labeled examples of the same track kind (and with
remembered voices from the voice library on output and imported tracks when **Remember
speakers** is on). Microphone tracks without labeled examples are left unchanged. Lines
you labeled are never changed; unclear lines keep their label. It runs locally.

If you want to force a full pass immediately and see the match summary, use **Speaker
names → Fill speakers now**. When you label clear speech, the app also embeds that voice
into the speaker's profile and re-checks unknown speech windows. **Privacy / models →
Analyze selected session speakers** re-checks every window with the current profiles.

## Name the microphone

The microphone track is usually one person: you. Type a name in **Label microphone lines
as** (Record / import) and every microphone line of new recordings gets that speaker. For
an existing session, right-click it (or use **Speaker names**) and choose **Name all
microphone lines…**; lines transcribed later get the same speaker.

Short lines can be labeled but may be too short to learn. Overlap, crowding, similar
voices, character voices, or too little clean speech can stay unknown.

## Remember speakers across sessions with the voice library

When you give a speaker a name, up to three voice samples from that session are saved to
the voice library. They are 256-number embeddings, not audio. A voice keeps the newest
15 samples, at most 3 per session speaker.

New sessions compare automatic speakers such as **Speaker 1** to the library once
that speaker has about 20 seconds of clear speech. A close, clear match renames the
speaker; if that name is already present in the session, the speakers merge.

Automatic matches never add samples, so a wrong match cannot reinforce itself. Rename a
remembered speaker to move samples to the new name, or rename back to **Speaker N** to
keep that session's speaker unnamed.

With voice memory on, Scenequill remembers names automatically when a voice profile becomes available.
Use **Speaker names → Match known voices** to check the open session again.

## Review or correct a remembered voice

1. Open **Privacy / models → Voice library**.
2. Select a voice and a **Recording source**.
3. Select **Play preview** to hear up to eight seconds of labeled speech. Select **Stop** to end playback early.
4. If the speaker is wrong, select **Remove source…** and confirm.

The preview needs the original recording. It plays a representative passage, not an exact copy of the stored voice data.
Removal keeps the recording, transcript labels, and other sources. Removing the last source forgets the voice.
Use **Rename…** for a spelling mistake or **Forget selected voice** to remove all its sources.

For implementation limits and thresholds, see
[docs/diarization.md](../diarization.md).
