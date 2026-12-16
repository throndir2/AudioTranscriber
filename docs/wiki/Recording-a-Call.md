# Record both sides of a call

**Status:** Implemented
**Last Updated:** 2026-12-15
**Audience:** Users
**Last verified:** 2026-12-15 against d32ca08
**Code:** `src/SceneQuill.App/MainWindow.axaml`, `src/SceneQuill.App/MainViewModel.cs`, `src/SceneQuill.Audio`, `src/SceneQuill.Application/EchoReduction.cs`

For a meeting in a browser, Teams or Zoom, record the sound you hear and your microphone separately.
For a Discord server, [the Discord bot](Discord.md) can identify people by their Discord names instead.

## Choose the right sound sources

| What you need | What to select |
| --- | --- |
| A remote conversation | Select the headphones or speakers that play the call. Include your microphone. |
| A lecture you only listen to | Select the device that plays the lecture. Leave the microphone off. |
| Several people around one microphone | Include the shared microphone. Do not give all microphone lines one person's name. |
| A recording saved on disk | [Import the file](Recording-and-Importing.md#importing-media) instead of playing it through speakers. |

The **output** is the device you hear. The **microphone** is the device that hears you.
SceneQuill records the selected output, not just the meeting window. Other apps on that device can also appear in your recording.

## Check the setup before the call

1. Connect your headset before you open the meeting.
2. Check the speaker and microphone choices in the meeting app.
3. Open **Record / import** in SceneQuill.
4. Select the same output device as the meeting app.
5. Select **Include a separate microphone track** if you want your voice.
6. Choose the microphone you actually use for the call.
7. If only you use it, enter your name in **Label microphone lines as**.
8. Make a [short test recording](First-Steps.md) with your own voice and some permitted playback.

**Check the result:** Double-click a line from each source in **Transcript**. You should hear the right voice on each track.
Use **Track playback** if you need to check the audio before text appears.

## During and after the call

1. Get permission from everyone before recording.
2. Silence unrelated notifications and media on the selected device.
3. Choose **Start recording**. Check the red **RECORDING** indicator and the session name.
4. If you change headsets, check **Live activity** for a device error. Do not assume the recording followed the change.
5. Choose **Stop recording** when the call ends.
6. Open [Jobs](Working-Through-the-Queue.md) to check for unfinished work.

If voices appear twice, use headphones and keep **Reduce echo from speakers** on.
This setting changes the audio used for microphone transcription. It does not erase sound from the original recording.

Next: [Name speakers](Speakers-and-Voice-Library.md) · [Make meeting notes](Notes-and-Recaps.md)
