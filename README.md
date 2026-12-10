<h1 align="center">
  <img src="https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/distaff-title.png" width="366" alt="Distaff">
</h1>

<p align="center">
  <a href="https://github.com/jeffnyman/distaff/actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/jeffnyman/distaff/build.yml?branch=main&style=for-the-badge&label=build" alt="Build"></a>
  <a href="https://www.nuget.org/packages/Distaff"><img src="https://img.shields.io/nuget/v/Distaff?style=for-the-badge&label=nuget" alt="NuGet"></a>
</p>

<p align="center">
  ✨ Long live the classics.
</p>

**Distaff** is a player for Lucasfilm Games' *Loom*, written in C#. It is a port of the parts of
ScummVM's SCUMM engine that Loom uses (SCUMM versions 3 and 4), rebuilt as a .NET library on a
small host of its own, so the same engine plays in a window on the desktop and runs headless under
test.

It plays all three of Loom's English releases, the DOS EGA, the FM Towns and the DOS VGA CD, from
the start to the end, with their sound, and saves in ScummVM's format: a save made in either one
loads in the other.

**Distaff** is not a ScummVM fork, and it plays no other SCUMM game.

| EGA (1990) | FM Towns (1991) | VGA CD (1992) |
|---|---|---|
| ![The Loom in the EGA release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/loom-ega.png) | ![The Loom in the FM Towns release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/loom-fmtowns.png) | ![The Loom in the VGA CD release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/loom-vga.png) |
| ![The woods in the EGA release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/woods-ega.png) | ![The woods in the FM Towns release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/woods-fmtowns.png) | ![The woods in the VGA CD release](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/woods-vga.png) |

## Features

- **All three English releases**, identified by ScummVM's own table of MD5s, and played to the
  end at each of the three proficiency levels (Practice, Standard and Expert).
- **The game's own interface**: the distaff and its drafts, the save screen of the EGA and the FM
  Towns and the VGA CD's menu (F5), the pause and other banners, and the keys ScummVM's original
  interface keeps.
- **Sound as ScummVM plays it**, checked sample for sample against ScummVM's own code:
  - the EGA on the PC speaker, the PCjr/Tandy, the Creative Music System (Game Blaster) or the
    AdLib, and the Roland Upgrade's music on an emulated MT-32 or CM-32L from your own ROMs;
  - the FM Towns' sound on its FM and PCM chips, and its music from its CD audio tracks;
  - the VGA CD's voices and music from its CD audio track, with subtitles.
- **ScummVM-compatible saves**: Distaff's saves load in ScummVM and ScummVM's load here, the
  music playing on from where it was saved.
- **The FM Towns' smooth scrolling**, and ScummVM's semi-smooth option.
- **One self-contained file** for Windows, Linux and macOS, with nothing to install, or a .NET
  tool from NuGet.
- **A page in the browser** that plays a release's folder or zip, its files staying in the browser.
- **A headless mode** that plays from scripted clicks and keys and writes screenshots, sound and
  video, as the tests use it.

## The releases

Loom came out three times in English, and each release differs in more than its pictures.

| | DOS EGA | FM Towns | DOS VGA CD |
|---|---|---|---|
| Released | 1990 | 1991 | 1992 |
| SCUMM version | 3 | 3, in 256 colors | 4 |
| Screen | 320 x 200, 16 colors | 320 x 240, 256 colors | 320 x 200, 256 colors |
| Words | The original script, as text | The EGA's script, as text | Rewritten and shortened for the voices, spoken, with subtitles |
| Music | On the sound card | 16 CD audio tracks | On one CD audio track, with the voices |
| Sound | PC speaker, PCjr/Tandy, Game Blaster or AdLib; the MT-32 with the Roland Upgrade | The Towns' FM and PCM chips | The CD |
| Saving | The game's save screen | The game's save screen | The game's own menu |
| Proficiency | Chosen on screen | Given at boot (`--difficulty`; ScummVM asks for it) | Chosen on screen |

- **The EGA release** is the first, with the original script, and sound for every card of its
  day. Its copy protection asks for a draft from the Book of Patterns that came in the box;
  Distaff skips it, as ScummVM does, unless `--copy-protection` keeps it. The Roland Upgrade, sold
  apart, added music for the MT-32 to the same release.
- **The FM Towns release** is the EGA's scripts in 256 colors. Many of its backgrounds are the ones
  the VGA CD later used, though not all: the Loom itself, above, is its own. Its screen is 240
  rows tall, with a text layer of its own over the picture; its camera scrolls smoothly; and its
  music plays from the CD.
- **The VGA CD release** gave Loom its voices. Its dialogue was rewritten for them, and is shorter
  throughout; its actors scale with their distance; its glass bell has a scene of its own; and its
  music and voices play from one long CD audio track.

## Installing

**To play without installing anything**, open [jeffnyman.github.io/distaff](https://jeffnyman.github.io/distaff/)
in a desktop browser and pick a release's folder or zip. The page is this repository's browser
host, published with every release; the game's files stay in your browser (see
[In the browser](#in-the-browser)).

The player is a dotnet tool, and the engine a library, both on nuget.org. The player is installed
and run from a terminal (PowerShell or Windows Terminal on Windows, Terminal on macOS) with .NET's
own `dotnet` command.

### The player

The simplest way: download the player for your system from the
[latest release](https://github.com/jeffnyman/distaff/releases/latest) (Windows, Linux, and macOS for Apple silicon or Intel), unpack it
and start `distaff`. It needs nothing else installed, and asks for the folder that holds a Loom
release, remembering it for next time. On macOS the player is not notarised: run
`xattr -d com.apple.quarantine distaff` once after unpacking. The release notes say more.

Or, with .NET, install it as a .NET tool, which `dotnet tool update` keeps current:

1. Install the .NET 10 SDK, once, from [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0)
   (the SDK, not just the runtime: installing a tool needs the SDK). From a terminal instead:
   `winget install Microsoft.DotNet.SDK.10` on Windows, `brew install --cask dotnet-sdk` on macOS
   with Homebrew; on Linux, see
   [Install .NET on Linux](https://learn.microsoft.com/dotnet/core/install/linux) for your
   distribution. `dotnet --version` should then print 10 or later.
2. Install the player:

   ```
   dotnet tool install -g Distaff
   ```

3. Play, pointing it at the folder that holds a release's files (see [Game data](#game-data)):

   ```
   distaff <game folder>
   ```

If the terminal says `distaff` is not found, open a new one: the first tool installed adds
.NET's tools folder (`%USERPROFILE%\.dotnet\tools`, `~/.dotnet/tools`) to the path, and a
terminal already open does not see that. On macOS and Linux with zsh, if a new terminal still
does not find it, `dotnet tool install` printed the line to add to `~/.zprofile`.

`dotnet tool update -g Distaff` moves to the latest release, and `dotnet tool uninstall -g
Distaff` removes it. `distaff --help` lists the options.

Or build it yourself (see [Building](#building)).

### The library

The engine, `Distaff.Audio` with it for the CD audio and the MT-32, and a host: `Distaff.Host.Sdl`
for a window, or `Distaff.Host.Browser` for a web page:

```
dotnet add package Distaff.Scumm
dotnet add package Distaff.Audio
dotnet add package Distaff.Host.Sdl
dotnet add package Distaff.Host.Browser
```

## Game data

Distaff ships no game data: point it at a folder holding one of the releases, as it came on its
disks or CD. The folder can hold the release itself or have it a folder or two down. The FM
Towns' and the VGA CD's audio is read from their CD tracks kept as files beside
the game (`Track1.flac` and on, or `.ogg`), as ScummVM keeps them.

| Release | Index | MD5 | CD audio |
|---|---|---|---|
| DOS EGA, English | `00.LFL` | `37f56ceb13e401a7ac7d9e6b37fecaf7` | |
| FM Towns, English | `00.LFL` | `c5d10e190d4b4d59114b824f2fdbd00e` | `Track1` to `Track16` |
| DOS VGA CD, English | `000.LFL` | `5d88b9d6a88e6f8e90cded9d01b7f082` | `Track1` |

## Running

`distaff <game folder>` plays the release in a window; `distaff` alone asks for the folder in the
system's folder dialog, opening where the last game was found. Its options:

| Option | What it does |
|---|---|
| `--scale N`, `--fullscreen` | The window's size (1 to 8, 3 by default), or the full screen. |
| `--sound speaker\|pcjr\|cms\|adlib\|mt32` | The EGA's sound card; the AdLib by default. |
| `--mt32-roms folder`, `--mt32-model mt32\|cm32l` | The Roland Upgrade on an emulated MT-32, from a folder holding a control and a PCM ROM; the model, when the folder holds both. |
| `--music-volume N`, `--sfx-volume N` | 0 to 256, 192 by default, as ScummVM's. |
| `--text-speed N` | 0 to 9, 6 by default; '+' and '-' change it on the VGA CD. |
| `--no-subtitles` | Hides the VGA CD's lines while they are spoken, as a fresh ScummVM does. |
| `--difficulty practice\|standard\|expert` | The proficiency level, which the FM Towns takes at boot. |
| `--copy-protection` | Keeps the EGA's Book of Patterns check. |
| `--no-smooth-scroll`, `--semi-smooth-scroll` | The FM Towns' scrolling: off, or ScummVM's semi-smooth option. |
| `--load file`, `--saves folder`, `--target name` | Starts from a save; where saves are kept; the name they take (`loom-ega`, `loom-fm`, `loom-vga`, as ScummVM names them). |
| `--random-seed N` | The random numbers' seed, from the clock otherwise. |
| `--version` | Prints the player's version. |

In the game, F5 opens the save screen or the VGA CD's menu, the space bar pauses, Escape skips a
cutscene, and Ctrl+C or Alt+X quits. On starting, Distaff says which release the folder holds and
its index's MD5.

## Headless

The same engine runs without a window, from scripted clicks and keys, and writes what it shows
and plays:

```
distaff <game folder> --run 2000 --click 100:160,92 --key 200:esc --screenshot end.png --wav sound.wav
```

`--save step:file` saves along the way. `--video file.mp4` records the run as a window shows and
plays it, at 60 frames a second and 4 times the screen's size unless `--zoom` says otherwise; it
needs [ffmpeg](https://ffmpeg.org), on the PATH or named with `--ffmpeg`. Other tools: `--room N`
draws a room as a PNG and lists its objects, and `--script N` and `--room-scripts N` disassemble
scripts.

With `DISTAFF_RECORD_VIDEO` naming a folder, the walkthrough tests record each release's whole
game at Practice into it, as `loom-ega.mp4`, `loom-fmtowns.mp4` and `loom-vga.mp4`: the EGA on
the AdLib, the others with their CD audio, each about an hour and a quarter.

## In the browser

The page is published at [jeffnyman.github.io/distaff](https://jeffnyman.github.io/distaff/) with
every release tag (`.github/workflows/pages.yml`, compiled ahead of time). To run it yourself:

```
dotnet run --project src/Distaff.Web               # a development server with the page
dotnet publish src/Distaff.Web -c Release -o out   # static files for any web server
```

- The page asks for a release's folder or its zip; click the picture to give it the keyboard. The
  keys are the window's. A zip is read in the page, file by file, and the release may sit a folder
  or two down inside it, as in a folder.
- The CD releases play their music from the tracks beside the game, FLAC or Ogg Vorbis, as on the
  desktop. For the EGA, the "EGA sound" choice offers the AdLib, the Roland MT-32, the Creative
  Music System, the PCjr/Tandy and the PC speaker; the MT-32 asks for its ROM files once (pick
  them all, or the zip that holds them, and the page finds the pair). The ROMs are kept in the
  browser, and the choice is remembered.
- The FM Towns release asks for its proficiency level in ScummVM's dialog, as the window does
  without `--difficulty`.
- With "Keep in this browser" on (the default), a picked game is stored and listed under "Your
  games" for next time.
- The "Saved games" panel downloads saves (for the desktop player's save folder, or ScummVM's) and
  imports them from either.
- `?game=<url of a manifest.json>` loads a game the server hosts instead (`tools/BrowserSmoke`
  shows the manifest).
- The engine logs to the browser console, where the host also prints its ticks per second;
  `distaffAudio` in the console shows whether sound is flowing (`state`, chunks `pushed` and
  `audible`, `peak`, `underruns`).
- The page is published ahead of time, which the emulated MT-32 needs: on .NET's interpreter it
  falls behind and its music breaks up. That needs the `wasm-tools` workload:
  `dotnet workload install wasm-tools`, then
  `dotnet publish src/Distaff.Web -c Release -p:WasmAot=true`.

## Using the library

`Loom` is the front door. It opens a release from its folder (or one a level or two below it),
plays it headless, looks inside it, or gives a host of your own the engine that plays it:

```csharp
using Distaff.Audio;
using Distaff.Scumm;
using Distaff.Scumm.Graphics;

var game = Loom.Open(folder);
Console.WriteLine(game);                       // Loom (VGA)

var world = game.Play(cdTracks: CdTrackFiles.In(game.Files));
world.Boot();
for (int i = 0; i < 600; i++)
{
    world.Step();
}

File.WriteAllBytes("screen.png", PngWriter.Encode(world.Frame(), 2, 2));
Console.WriteLine(string.Join(" / ", world.MessageLog));
```

A missing folder, a folder with no release, and a release Distaff does not play each throw their
own exception (`DirectoryNotFoundException`, `FileNotFoundException`, `NotSupportedException`).
Headless, the game is played with `Click`, `KeyDown` and `Step`, saved and loaded with `Save` and
`Load`, and watched with `GetActor`, `ActorsHere`, `RunningScripts`, `ShownVerbs` and
`Variables`; `Audio` is its sound, which an audio device may read from a thread of its own, and
`VideoRecorder` records it. `Inspect()` draws a room with its objects and disassembles scripts, as
the player's `--room` and `--script` do:

```csharp
var inspector = Loom.Open(folder).Inspect();
foreach (int number in inspector.Rooms)
{
    var room = inspector.Room(number)!;
    Console.WriteLine($"Room {number}: {room.Width}x{room.Height}, {room.Objects.Count} objects");
}

foreach (var line in inspector.Script(1)!.Lines)
{
    Console.WriteLine(line);                   // [0000] Var[60] = move(0)
}
```

`Distaff.Host.Sdl`'s `SdlHost` runs the engine in a window, with the keyboard, the mouse and the
sound, as the player does:

```csharp
using Distaff.Host.Sdl;

using var host = new SdlHost(new SdlHostOptions { Scale = 3 });
using var engine = game.CreateEngine(host);
engine.CdTracks = CdTrackFiles.In(game.Files);
host.Run(engine);
```

`Distaff.Host.Browser` runs it in a Blazor WebAssembly page instead: `DistaffPlayer` is a canvas
component whose `PlayAsync(game, engine => ...)` starts a release, and `BrowserGameLibrary` reads
a picked folder or zip into a `MemoryGameContainer` for `Loom.Open`, and keeps games in the
browser. `Distaff.Web` is the page built on them.

Every public member is documented, and the public API is promised under semantic versioning:
a change that would break code written against it waits for a new major version. Each library's
surface is kept in `PublicAPI.Shipped.txt`, what is new since the last release in
`PublicAPI.Unshipped.txt`, and a change to it fails the build until it is written there; packing
compares each library with the last release on nuget.org and fails on a member removed or
changed.

## Building

Distaff needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet build
dotnet test
dotnet run --project src/Distaff.Player -- <game folder>
```

A release is one file with the .NET runtime and SDL3 inside:

```
dotnet publish src/Distaff.Player -c Release -r win-x64 -o publish
```

with `linux-x64` or `osx-arm64` for the other systems. Every push builds, tests and publishes on
all three, and packs (`.github/workflows/build.yml`).

`dotnet pack -c Release -o artifacts/packages` packs the NuGet packages: the `Distaff` tool, and
the libraries `Distaff.Scumm` (the engine), `Distaff.Audio` (the CD audio decoders and the MT-32
emulator), `Distaff.Host.Sdl` (the window) and `Distaff.Host.Browser` (the web page's host). A tag such as `v1.0.0` publishes them to nuget.org
(`.github/workflows/publish.yml`), the tag without its "v" their version, and makes the tag's
GitHub release, with the notes the packages carry and the players for Windows, Linux and macOS
(Apple silicon and Intel) attached (`.github/workflows/players.yml`, which also runs by hand).

## How it is checked

Distaff follows ScummVM's code closely, and is checked against ScummVM's own results rather than
by eye:

- **The whole game**: walkthrough tests play each release from the start to the end, at all three
  levels, a section at a time, each starting from the save the one before made, with the optional
  scenes, deaths and wrong drafts as detours. A coverage report lists what they leave unplayed,
  and a sweep tries every draft Bobbin knows on every object the walkthrough finds.
- **Saves**: the walkthrough's saves load in ScummVM, which draws the same screen, and ScummVM's
  saves load and play on here.
- **Sound**: the AdLib, PCjr, CMS, FM Towns and MT-32 output is pinned sample for sample against
  reference tools built from ScummVM's own source (`tools/*-reference`), and iMuse, which plays
  the Roland Upgrade, message for message.
- **Screens**: the banners, the VGA CD's menu and frames after a load, compared pixel for pixel
  with ScummVM's window.

Tests that need the game data look for `loom-ega`, `loom-fmtowns` and `loom-vga` in the folder
`DISTAFF_GAMES` names, or in a `games` folder beside the repository (which `.gitignore` keeps
out); the MT-32 tests look for ROMs in `DISTAFF_MT32_ROMS` or `games/mt32-roms`. A test whose data
is absent passes without checking. [ROADMAP.md](ROADMAP.md) records the work, phase by phase, and
what is left.

## Known limitations

- **Two things not yet compared with ScummVM's window:** the VGA CD's snap scroll banner (Ctrl+R),
  which Distaff shows as ScummVM's code reads but which one run of ScummVM did not show; and the
  frames after a load from inside the game, where a load from the launcher has been compared.
- **English only:** the EGA, FM Towns and VGA CD releases in English. Other languages, the
  Amiga, Atari ST, Macintosh and PC Engine releases, and the FM Towns' Japanese text are not
  played.

## Project layout

| Path | What it is |
|---|---|
| `src/Distaff.Scumm` | The engine: detection, resources, rooms, scripts, actors, text, the interface, saves and sound. |
| `src/Distaff.Audio` | CD audio decoders of its own (FLAC and Ogg Vorbis), and the MT-32 emulator, a port of [Munt](https://github.com/munt/munt). |
| `src/Distaff.Host.Sdl` | SDL3 implementation of the host contract: the window, the input and the audio. |
| `src/Distaff.Host.Browser` | Browser implementation of the host contract as a Blazor component (`DistaffPlayer`): canvas, Web Audio, local storage, folder and zip reading, and a game library in IndexedDB (`BrowserGameLibrary`). |
| `src/Distaff.Player` | The `distaff` player: the window and the headless tools. |
| `src/Distaff.Web` | Blazor WebAssembly page that plays a release's folder or zip you pick, or a game a site hosts. Not packaged. |
| `tests/Distaff.Scumm.Tests` | Unit tests, and the tests that play the real game data. |
| `tests/Distaff.Host.Browser.Tests` | The parts of the browser host that need no browser. |
| `tools` | Generators that port tables from ScummVM's source, the reference tools built from it, and the browser smoke test. |
| `assets` | Images: the title, the screenshots above, the licence's badge, and the packages' icon. |

The host contract (the engine base class, the graphics, input and audio drivers, and a headless
host) comes from [Daventry](https://github.com/jeffnyman/daventry), the AGI and SCI interpreter,
by way of [Maniacal](https://github.com/jeffnyman/maniacal), the Maniac Mansion interpreter.
Distaff shares no code with either at build time.

## Acknowledgements

Distaff stands on [ScummVM](https://www.scummvm.org/)'s SCUMM engine, whose code it follows and
checks itself against, and on [Munt](https://github.com/munt/munt)'s MT-32 emulation. Loom is a
trademark of Lucasfilm Ltd.; the screenshots are of the game as Distaff plays it, for
illustration.

## Author

<p align="center">
  Made with 🤍 by <a href="https://github.com/jeffnyman">Jeff Nyman</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/C%23-512BD4?style=for-the-badge&logo=dotnet&logoColor=white" alt="C#">
</p>

<p align="center">
  <a href="https://testerstories.com" target="_blank" >
    <img src="https://img.shields.io/badge/Website-Jeff%20Nyman-000000?style=social&logo=wordpress" alt="Website - Jeff Nyman">
  </a>
</p>
<p align="center">
  <a href="https://www.linkedin.com/in/jeffnyman/" target="_blank" >
    <img src="https://img.shields.io/badge/LinkedIn-Jeff%20Nyman-0A66C2?style=social&logo=linkedin" alt="LinkedIn - Jeff Nyman">
  </a>
</p>

## Doxazein (δοξάζειν)

<p align="center">
  חֶסֶד וֶאֱמֶת אַל־יַעַזְבֻךָ קָשְׁרֵם עַל־גַּרְגְּרֹתֶיךָ כָּתְבֵם עַל־לוּחַ לִבֶּךָ
</p>

<p align="center">
"Let not mercy and truth forsake thee:<br>
bind them about thy neck;<br>
write them upon the table of thine heart."<br>
<em>Proverbs 3:3</em>
</p>

## License

**Distaff**, A Player for *Loom*\
Copyright (C) 2026 [Jeff Nyman][owner]

[![GNU General Public License version 3](https://raw.githubusercontent.com/jeffnyman/distaff/main/assets/gplv3-127x51.png)][GNU General Public License]

> This program is free software: you can redistribute it and/or modify
> it under the terms of the [GNU General Public License] as published by
> the Free Software Foundation, either version 3 of the License, or
> (at your option) any later version.
>
> This program is distributed in the hope that it will be useful,
> but WITHOUT ANY WARRANTY; without even the implied warranty of
> MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
> [GNU General Public License] for more details.

[owner]: https://github.com/jeffnyman
[GNU General Public License]: https://www.gnu.org/licenses/gpl-3.0.en.html

The MT-32 emulator in `Distaff.Audio/Mt32` is a port of Munt, under the LGPL
2.1 or later; each of its files keeps Munt's copyright notice. Distaff ships
no game data and no MT-32 ROMs.
