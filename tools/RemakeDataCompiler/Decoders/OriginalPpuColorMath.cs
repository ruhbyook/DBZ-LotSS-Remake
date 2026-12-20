// SPDX-License-Identifier: GPL-3.0-only
// Five-bit arithmetic matches blargg/byuu's bsnes compatibility PPU addsub.cpp,
// retained by BizHawk 5524c45c319609563a13dc949260b9b6d1eee48b.
namespace DbzLotss.RemakeGame;

internal static class OriginalPpuColorMath
{
    internal static int Blend(int main,int fixedColor,bool subtract,bool half)
    {
        var result=0;
        for(var channel=0;channel<3;channel++)
        {
            var a=(main>>(channel*5))&31;var b=(fixedColor>>(channel*5))&31;
            var value=subtract?Math.Max(0,a-b):a+b;
            // Addition halves before saturation; subtraction saturates first.
            if(half)value>>=1;
            result|=Math.Min(31,value)<<(channel*5);
        }
        return result;
    }
}
