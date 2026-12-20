// SPDX-License-Identifier: GPL-3.0-only
// Layer-window rules adapted from byuu's bsnes performance PPU, retained in
// BizHawk 5524c45c319609563a13dc949260b9b6d1eee48b: window/window.cpp.
namespace DbzLotss.RemakeGame;

internal static class OriginalLayerWindow
{
    internal static bool Masked(int x, byte selection, byte logic, byte left, byte right, byte secondLeft = 0, byte secondRight = 0)
    {
        var first = (x >= left && x <= right) ^ ((selection & 1) != 0);
        var second = (x >= secondLeft && x <= secondRight) ^ ((selection & 4) != 0);
        if ((selection & 2) == 0) return (selection & 8) != 0 && second;
        if ((selection & 8) == 0) return first;
        return (logic & 3) switch { 0 => first || second, 1 => first && second, 2 => first ^ second, _ => first == second };
    }
}
