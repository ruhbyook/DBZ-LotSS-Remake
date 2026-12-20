# Notices and attribution

The default repository license is MIT; file-specific notices take precedence.
This source repository contains no cartridge ROM or extracted game media.
The downloadable Windows game includes converted media under the ownership
notice below. The earlier ROM-backed reference build, its native CPU/SPC/APU
code and the offline audio converters are no longer part of this source tree;
they remain in the Git history on the `legacy/rom-backed-reference` branch with
their original notices.

## Standalone Windows game

This Windows PC package contains RemakePc, RemakeRuntime and RemakeCore,
bundled Windows .NET runtime libraries, raylib/raylib-cs, and converted game
data and PCM audio. The player executes the C# game logic and ordinary PCM
playback. It contains no cartridge ROM, original CPU/SPC/APU engine, editor,
firmware image or ROM extraction step.

This package is not MIT-only. Seven source files compiled into the game carry
GPL-3.0-only because their rendering rules derive from bsnes (see below):
PcOpeningRenderer.cs, PcFinalFriezaIntro.cs and PcGameOverEntranceRenderer.cs
in RemakeRuntime, and EffectMode0Renderer.cs, EffectMode7Renderer.cs,
EffectTitleMode7RowsRenderer.cs and EffectSpriteSnapshot.cs in RemakeCore.
Each file's SPDX header is authoritative. Retained GPL and raylib license
texts are in licenses/. Corresponding game source and build inputs must
accompany distributed binaries as a matching source archive; the release
identifies the exact source commit. The repository LICENSE applies to files
without a more specific notice. The data compiler in tools/RemakeDataCompiler
is a developer tool; it is not part of the standalone game.

Microsoft .NET and Windows Desktop licenses and third-party notices accompany
public distributions in licenses/. raylib and raylib-cs use their retained
zlib license notices. Bundled original-game artwork, dialogue and audio remain
the property of their respective rights holders; the project's software
license does not relicense those media. This unofficial project is not
affiliated with or endorsed by the original game's publisher or rights holders.

## bsnes-derived components

Some rendering and decoding rules derive from bsnes by byuu, anomie and blargg,
as preserved in TASEmulators/BizHawk revision
`5524c45c319609563a13dc949260b9b6d1eee48b`. Files carrying an
`SPDX-License-Identifier: GPL-3.0-only` header are under GPL-3.0-only, not the
repository's MIT default. The full license is in `licenses/GPL-3.0-only.txt`.

Besides the seven game files above, the offline data compiler keeps these
source-derived reference decoders in `tools/RemakeDataCompiler`:

| Components | Upstream source/rules |
| --- | --- |
| OriginalDmaTransfers | S-CPU DMA, timing, MMIO and address-speed rules, including MEMSEL |
| OriginalMode0Renderer | Compatibility PPU `render/bg.cpp` and `render/render.cpp` |
| OriginalMode1Renderer | Compatibility PPU Mode-1 depths and priorities |
| OriginalMode7Renderer, OriginalMode7LineCompositor | Compatibility PPU `render/mode7.cpp`, `render/render.cpp` and window/colour rules |
| OriginalLayerWindow | Performance PPU `window/window.cpp` |
| OriginalPpuColorMath | Compatibility PPU `addsub.cpp` five-bit colour arithmetic |
| PcCaptionRasterReference | Offline 2bpp caption raster comparison |

`tests/RemakeRuntime.Tests/PcOpeningLegacyRaster.cs` is a GPL-3.0-only test
reference for the opening renderer.

## Windowing, fonts and Microsoft runtime

Raylib-cs 8.1.0 and raylib 6.0 use the zlib license. Their notices are in
`licenses/raylib-cs-Zlib.txt` and `licenses/raylib-Zlib.txt`. Microsoft .NET and
Windows Desktop licenses and third-party notices accompany the Windows package
in `licenses/`. The optional Segoe UI font is read from the user's Windows
installation and is not redistributed.

Keep the applicable licenses, copyright headers, component attribution and
corresponding source with distributed builds. This notice does not relicense
unrelated code or original-game media.
