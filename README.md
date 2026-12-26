# BTF Press Recorder

[Türkçe](README.tr.md)

A small Windows program that records you while you play a TV reporter in [Before The Fall](https://steamcommunity.com/sharedfiles/filedetails/?id=3835122133), a mod for Project Zomboid
(Build 42). You talk into your own microphone, your cameraman counts down from five, and the report ends up as a video with
your voice on it.

A Project Zomboid mod can only tell how loud you are; it cannot record sound or picture. This program does that part and
sits beside the game.

![The recorder while a report is being filmed](docs/recording_en.png)

> The reporter's job is not in the public version of the mod yet. It comes with a later update.

## What it does

- Records your voice while the camera in the game runs, and films the part of the game that is inside the viewfinder.
- Listens for the word you taught your cameraman ("record", "cut", or anything else, in any language).
- Puts a filter on your voice: studio, television, radio, telephone, walkie-talkie, old tape, street, loudspeaker, bad signal.
- Saves the finished report as an MP4.

## Using it

1. Download `BTF Press Recorder.exe` from [Releases](../../releases) and start it, before or during the game. There is
   nothing to install. The file is not signed, so Windows may warn you the first time; you can also build it yourself (below),
   which is the way to get it as long as there is no release yet.
2. Leave the window open and start a shift as a reporter.
3. Hold the talk key (K) near your cameraman and say your word. The game asks for your permission first.
4. After the take, pick a sound in the game's editing room and send it to the station. It then shows up under
   "Latest reports".

The language follows the game (English or Turkish).

You need 64-bit Windows 10 or 11 and a microphone.

## Privacy

- The microphone is open only while the game asks for it: while you hold the talk key (and 0.7 seconds after), during the
  countdown, and while REC is on. The window always says so.
- The picture is taken only while REC is on, and only of the game. If another window is in front of a full-screen game, it is
  not filmed. You can switch the picture off.
- There is no network code in the program. Everything stays in
  `C:\Users\<you>\Zomboid\mod_storage\<mod>\press`: `films` holds the finished reports, `takes` the recordings.
- Of the words you teach it, only numbers that describe their sound are kept, not the recording.

## Building it

```
build.cmd
```

It uses the C# compiler that comes with Windows (.NET Framework 4), so nothing has to be installed. The program ends up in
`build`. `build.cmd test` also builds the tests and runs the ones that need no window. They use made-up voices, never your
microphone.

| File | What is in it |
| --- | --- |
| `src/Recorder.cs` | the link to the game, and what is recorded when |
| `src/Film.cs` | filming the game and writing the MP4 (Media Foundation, Direct3D 11) |
| `src/Wave.cs` | microphone and loudspeaker |
| `src/Dsp.cs` | the filters, and what is measured in a voice |
| `src/Cue.cs` | recognising the taught words |
| `src/Window.cs`, `Stage.cs`, `Skin.cs` | the window |

The game and the program talk through two small text files. [PROTOCOL.md](PROTOCOL.md) describes them, in case you want to
use the recorder with a mod of your own.

## Licence

[MIT](LICENSE). This is a fan project and has nothing to do with The Indie Stone, who make Project Zomboid.
