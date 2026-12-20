using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcCaveBattleReference
{
    public static object Check(byte[] rom,PcContent content,string fixtures)
    {
        var source=new OriginalEffectData(rom);var checks=0;var equivalence=0;var rows=new List<object>();
        foreach(var label in new[]{"guard","nail"})
        {
            var game=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixtures,label+"-resolved.json")));
            var battle=game.State.Battle!;var map=game.State.Map;var flags=source.ReadByte(0x02E41B+map);
            foreach(var pair in battle.NativeSkills!)
            {
                var r=pair.Value;var original=new EffectVmMemory(new byte[0x20000]);
                original.WriteByte(0x1A0,map);original.WriteByte(0x1E7,flags);original.WriteByte(0xD51,game.Data.Map(map).TerrainAt(game.State.X,game.State.Y));
                new OriginalBattleBackgroundInitialization(source,original).Initialize();
                var native=EffectBattleEntryInitializer.Initialize(content.NativeBattleGraphics!.Data,r.Input(0,0)).CreateMemory();
                foreach(var range in new[]{(Start:0x280,Length:128),(Start:0x1741,Length:128),(Start:0x18000,Length:0x7000)})
                for(var i=0;i<range.Length;i++)
                {checks++;if(native.ReadByte(range.Start+i)!=original.ReadByte(range.Start+i))throw new InvalidDataException("Cave background differs from original05:98C8 at"+(range.Start+i).ToString("X")+" in "+label+" event"+pair.Key);}
                if(label=="nail")
                {
                    var legacy=r with{Environment=r.Environment with{ArenaIndex=3}};
                    var previous=EffectBattleEntryInitializer.Initialize(content.NativeBattleGraphics.Data,legacy.Input(0,0)).CreateMemory();
                    foreach(var range in new[]{(Start:0x280,Length:128),(Start:0x1741,Length:128),(Start:0x18000,Length:0x7000)})
                    for(var i=0;i<range.Length;i++)
                    {equivalence++;if(previous.ReadByte(range.Start+i)!=native.ReadByte(range.Start+i))throw new InvalidDataException("Nail selectors3/18 are not equivalent.");}
                }
                rows.Add(new{Map=map,Event=pair.Key,r.Environment.ArenaIndex,OriginalGroup=original.ReadByte(0x14FB),r.Action,r.EnemyAttacks});
            }
        }
        return new{Passed=true,Checks=checks,EquivalentNailBytes=equivalence,Cases=rows,OriginalCpuExecuted=false,PlayerFilesTouched=false,FullFilmParity=false};
    }
}
