# LotSS

**Legend of the Super Saiyan, the 1992 card-battle RPG, as a native Windows
game you can rebuild.** Play the original campaign, or make your own version
of it with LotSS Studio and share it as a mod.

No emulator, ROM or separate firmware is needed. The game, Studio and three
example projects come in one download.

*An unofficial fan project, not affiliated with or endorsed by the original
game's publisher or rights holders. See [About](#about).*

## Play

[Download the Windows x64 release](https://github.com/ruhbyook/DBZ-LotSS-Remake/releases/latest).
Choose **Full** for everything included, or **Lite** if you already have the .NET 8 Desktop Runtime (x64).

Extract the whole ZIP and double-click **LotSS Launcher.exe**. Keep the **Game** folder next to it.
Choose **Play Campaign**, **Play a Mod**, or **Open Studio**.

![LotSS launcher](https://github.com/ruhbyook/DBZ-LotSS-Remake/releases/download/v1.5.4/Launcher.png)

| Action | Key |
| --- | --- |
| Move | Arrows or WASD |
| Confirm / talk | H or Enter |
| Back / field menu | G |
| Search / stop flight | J |
| Save / load | F5 / F9 |
| Pause / settings | Esc |
| Fullscreen | F11 |
| Fast-forward | Hold Tab |

Controls can be changed in settings. The campaign and each mod have their own
five save slots, stored in your Windows user profile.

## Make your own version

Open **Studio** from the launcher and choose **New project**. Start from:

- **Original campaign**: change the original story, maps and NPCs, or add a
  chapter after Namek. The base game stays unchanged.
- **Starter island**: one small island to build on, reached by a pod south of
  Kame House.
- **The Last Relay**: a finished chapter with a recruit, a village, training
  and a two-stage boss, to take apart and change.
- **Copy selected project**: a copy of any project, with separate saves.

Studio edits maps, NPCs, events and dialogue, battles and encounters, shops
and training, characters, sprites, attacks, cutscenes, stats and audio. Press
**F5** to playtest with separate saves, and **Test here** to start at a map,
an event or a single fight.

![LotSS Studio map and event editor](https://github.com/ruhbyook/DBZ-LotSS-Remake/releases/download/v1.5.4/Studio-Maps.png)

When it is ready, **Export ZIP** packs the project into one file. Players add
it with **Install ZIP** in Studio, then choose it under **Play a Mod**. Installing a newer
ZIP of the same mod updates it and keeps players' saves.

### Learn Studio

The download includes three projects under **Play a Mod**:

- **Studio Tutorial** guides you through Island Rescue, a small quest with
  dialogue choices, a fight and a reward.
- **Studio Tutorial 2 - Advanced** teaches custom characters, sprites, attacks
  and cutscenes through Storm Watch.
- **The Android Saga** is a full chapter after Namek, made in Studio. Start
  fresh, or load a campaign END save through **F9 → Right**.

Both tutorials point at where to click, and you can export your work.

### Studio tips

- **Ctrl+Z** / **Ctrl+Y** undo and redo, **Ctrl+S** saves, and **F1** lists
  every shortcut.
- On maps, **Brush**, **Rectangle** and **Fill** below the map tools paint
  tile by tile, a box or a connected area. Right-drag copies a block of tiles
  to stamp.
- **Ctrl+wheel** zooms, and dragging with the middle button moves the map.
- **Ctrl+C** and **Ctrl+V** copy a map event to the tile under the pointer, or
  a step after the selected step, also between projects.
- **Ctrl+B** hides the project column on small screens. Studio remembers its
  window, panel sizes, map zoom and the last page of each project.
- The **...** button beside the project name sets a mod's version, author and
  description, renames it, updates it from a ZIP or deletes it. Deleted
  projects go to the Recycle Bin. Their saves stay unless you choose otherwise.
- Studio follows the Windows display scale. To choose another size, set
  `LOTSS_STUDIO_SCALE` (for example `1.5`) before starting it.

## Making mods

A mod is a folder in the release's `Game/mods` folder, or a ZIP of one. It holds only
your own work: what you change or add, never a copy of the game. Studio writes
and checks these files for you, so most modders never open them.

| File | Contains |
| --- | --- |
| `mod.json` | The mod's ID, name, version, author, description and file list. |
| `story.json` | Maps, events and dialogue steps, NPCs, houses, tunnels, encounters, shops, cutscenes and chapters. |
| `characters.json`, `animations.json` | Custom fighters and their attacks. |
| `stats.json`, `dialogue.json`, `sprites.json` | Changes to campaign stats, text and sprites. |
| `.png` and `.wav` files | Your own artwork and sound. |

- **The ID is permanent.** Saves follow the mod's ID, so keep it when you
  release an update. Change the version number instead.
- **Mods are data, not programs.** A mod cannot run code on a player's
  computer, so installing one is safe in that sense.
- **Limits:** a mod ZIP can hold up to 4,096 files and 512 MB, with up to
  192 MB per file, using `.json`, `.png`, `.wav`, `.txt` and `.cs` files.
  `.cs` files are carried as text and never run.
- **Compatibility:** mods use `formatVersion` 1. Mods made for one release are
  meant to keep working in later releases.
- **Your mod is yours.** Say in its description how others may use or remix
  it. Use your own artwork and sound, or material you have permission to share.

For hand-written mods, see the [example mod](examples/pc-mod/) and the
[content pack examples](examples/).

## Change the game itself

Studio covers story and content. To change game systems, fork the C# source.
[RemakeCore](src/RemakeCore/) holds the shared mechanics,
[RemakeRuntime](src/RemakeRuntime/) runs the campaign and mods, and
[RemakePc](src/RemakePc/) is the game window and Studio. With your own
artwork, audio and content, the same code can run an original game.

<details>
<summary>Build instructions for programmers</summary>

Use Windows x64, .NET SDK 10 and PowerShell 7. Extract a release for its
`Game/content` folder, then run these commands from the repository root.
Adjust the asset paths and choose a fresh output folder.

```powershell
./scripts/verify-pc.ps1
./scripts/publish-pc.ps1 `
  -UseCompiledPacks `
  -ContentPack 'C:\Games\LotSS\Game\content\game.pcdata' `
  -AudioPack 'C:\Games\LotSS\Game\content\audio.pcaudio' `
  -AndroidSagaZip '' `
  -OutputDirectory './generated/my-build'
```

Open **RemakePc.exe** in the output folder. This builds the game with both
tutorials. To bundle the Android Saga too, supply its ZIP with
`-AndroidSagaZip`. Add `-ReleaseZip` for a public ZIP with the launcher, or `-ReleaseZip -FrameworkDependent` for Lite.

See the [tests](tests/), [content examples](examples/),
[schemas](schemas/) and [MCP tools](tools/LotssMcp/) for development.
The game builds from `LotssIndependentPc.sln`.

</details>

## About

LotSS is an unofficial fan project based on *Dragon Ball Z: Super Saiya
Densetsu* (Legend of the Super Saiyan). It is not affiliated with or endorsed
by the original game's publisher or rights holders. Dragon Ball names and the
original game's artwork, dialogue and music belong to their respective owners;
the project's licenses do not cover them.

The code is MIT licensed, except files marked GPL-3.0-only. See
[NOTICE.md](NOTICE.md) for attribution and distribution terms.

For bug reports, include the release version and steps to reproduce the issue.
