using System.Text.Json;
using System.Reflection;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGiantPhysicalDiagnostic
{
    public static void Run(string reference,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose fresh Oozaru frame diagnostics.");Directory.CreateDirectory(destination);
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var layers=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);
        var clip=PcPhysicalMotionReference.Build(source,0x6D,false,true,0,0,false,new OriginalBattleGraphics(bytes),playerIdentity:0,enemyIdentity:17,resultOverride:new BattleResultState(0,0,100),giantPhysical:true,
            observeEffects:(frame,m,v,_,_,_)=>
            {
                if(frame is not(0 or 10))return;var prefix=Path.Combine(destination,$"frame{frame}");
                File.WriteAllBytes(prefix+".memory.bin",m.Bytes.ToArray());File.WriteAllBytes(prefix+".vram.bin",v.Vram.ToArray());File.WriteAllBytes(prefix+".palette.bin",v.Cgram.ToArray());File.WriteAllBytes(prefix+".oam.bin",v.Oam.ToArray());
                File.WriteAllBytes(prefix+".rgba",layers.Reference(m,v,actors:true,fill:layers.Flashed));
                var screens=(byte[])typeof(PcSkillLayerReference).GetField("screens",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(layers)!;
                var tiles=(byte[])typeof(PcSkillLayerReference).GetField("tiles",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(layers)!;
                var oam=v.Oam.ToArray();for(var at=m.ReadWord(0x55);at<512;at+=4)oam[at+1]=240;
                var snapshot=new OriginalVideoMemory(v.Vram.Span,v.Cgram.Span,oam);
                var planes=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
                File.WriteAllBytes(prefix+".all-layers.rgba",OriginalMode0Renderer.Render(snapshot,planes,(byte)((m.ReadByte(0xB0)&14)|16),opaqueBackdrop:layers.Flashed).AsSpan(40*256*4,128*256*4).ToArray());
                File.WriteAllText(prefix+".layers.json",JsonSerializer.Serialize(new{Screens=screens.Select(b=>(int)b).ToArray(),Tiles=tiles.Select(b=>(int)b).ToArray(),Active=m.ReadByte(0xB0),TerrainMask=layers.TerrainMask(m),Flashed=layers.Flashed}));
            },observeWrites:layers.Writes,observePalette:layers.Palette);
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(new{Passed=true,Player=0,Enemy=17,EnemyAttacks=true,Effect=0x6D,Flags=0,Air=false,Strong=false,Hits=0,Rank=0,Frames=clip.Frames.Length,OriginalCpuExecuted=false}));
    }
}
