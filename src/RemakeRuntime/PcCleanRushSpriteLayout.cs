using System.Runtime.CompilerServices;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Recoome's family19 uses an extremely fragmented speed-smear for pose2.
// This PC display amendment reuses its intact pose1 with the same layout.
// The native pose, movement, transfers, palettes and audio are untouched.
internal static class PcCleanRushSpriteLayout
{
    private static readonly ConditionalWeakTable<PcNativeBattleGraphics,byte[]> Tiles=new();
    internal static Func<EffectVideoMemory,EffectVideoMemory>? Capture(PcNativeBattleGraphics module,ReadOnlyMemory<byte> native)
    {
        if(native.Span[0xB7]!=9)return null;
        var destinations=new List<int>();
        foreach(var lane in new[]{0,2})
        {
            var actor=module.Data.ReadWord(0x059B89+lane);
            if(native.Span[actor+0x20] is not(40 or 41 or 42)||native.Span[actor+0x28]!=2)continue;
            destinations.Add(module.Data.ReadWord(0x05C011+lane)*2);
        }
        if(destinations.Count==0)return null;
        var tiles=Tiles.GetValue(module,m=>
        {
            // Pose1 uploads23 tiles and retains the24th from the preceding
            // standing pose. Both source layouts contain the same24 pieces.
            var standing=m.Actors.Load(40,5);var flying=m.Actors.Load(40,1,standing.Memory);
            return flying.Memory.Tiles.AsSpan(0,24*32).ToArray();
        });
        return video=>
        {
            var vram=video.Vram.ToArray();foreach(var start in destinations)tiles.CopyTo(vram,start);
            var view=new EffectVideoMemory(vram,video.Cgram.Span,video.Oam.Span);view.OamPorts.Restore(video.OamPorts.State);return view;
        };
    }
}
