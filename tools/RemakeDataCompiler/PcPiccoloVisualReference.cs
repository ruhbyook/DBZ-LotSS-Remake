using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcPiccoloVisualReference
{
    public sealed record PhysicalProof(int Frames,string[] Hashes,byte[][] Pictures);
    public static PhysicalProof Physical(byte[] rom,int effect,int result,bool enemy,bool strong,int target,PcNativeSelectedSkillResult? actual=null,bool skill=false,ushort clock4F=0,ushort clock51=0)
    {
        var source=new OriginalEffectData(rom);var layers=new PcSkillLayerReference(ownsAllBackgrounds:true,clipArenaHudRow:true);
        var hashes=new List<string>();var pictures=new List<byte[]>();
        var context=System.Text.Json.JsonSerializer.SerializeToElement(new{Flags=2,Map=1,Terrain=0,Encounter=82,BackgroundIndex=10});
        var clip=PcPhysicalMotionReference.Build(source,effect,false,enemy,result,2,strong,playerIdentity:1,enemyIdentity:target,skill:skill,resultOverride:actual is null?null:new DbzLotss.RemakeCore.Battle.Damage.BattleResultState(actual.Hits,actual.Rank,actual.Damage,actual.Companion),
            observeWrites:layers.Writes,observePalette:layers.Palette,
            observeEffects:(_frame,m,v,_front,_actors,_back)=>{var pixels=layers.Reference(m,v,actors:true,fill:true);hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels)));pictures.Add(pixels);},arenaContext:context,initialClock4F:clock4F,initialClock51:clock51);
        return new(clip.Frames.Length,hashes.ToArray(),pictures.ToArray());
    }
    public static byte[] Hud(byte[] rom,PcBattleHudFighter left,PcBattleHudFighter right,bool enemy,bool training)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var v=new OriginalVideoMemory();
        new OriginalBattleScreenResources(source,m,v).Initialize();
        m.WriteByte(0x61,1);m.WriteByte(0x1E7,2);m.WriteByte(0x1D6,training?128:0);m.WriteByte(0xB6,training?enemy?1:0:2);m.WriteByte(0x14C2,enemy?1:0);
        void Fighter(int at,PcBattleHudFighter p)
        {
            m.WriteByte(at+1,p.Id);m.WriteWord(at+3,p.Hp);m.WriteWord(at+5,p.Ki);m.WriteWord(at+7,(int)p.Bp);m.WriteByte(at+9,(int)(p.Bp>>16));m.WriteWord(at+10,p.MaxHp);
            m.WriteByte(at+0x14,p.CardAttack??1);m.WriteByte(at+0x15,p.CardDefense??1);m.WriteByte(at+0x16,p.CardStyle??0);m.WriteByte(at+0x1B,p.Favorite??0);
        }
        Fighter(0x1400,left);Fighter(0x1440,right);Fighter(0xE00,right);m.WriteByte(0x1420,left.Id);m.WriteByte(0x1460,right.Id);
        void Transfer()=>new OriginalVideoTransfers(source,m,v).ExecuteBlankingUpload();
        new OriginalBattleHud(source,m).ExecuteTick();var portraits=new OriginalBattlePortrait(source,m);portraits.RefreshLeft();Transfer();portraits.RefreshRight();Transfer();
        new OriginalBattleSelectionHud(source,m).Draw();new OriginalBattleHud(source,m).ExecuteTick();Transfer();
        for(var i=0;i<512;i+=4)m.WriteByte(0x401+i,240);m.WriteWord(0x55,0);new OriginalUiPortraits(source,m).AppendObjects();
        return OriginalMode0Renderer.Render(new OriginalVideoMemory(v.Vram.Span,m.Bytes.Slice(0x200,512).ToArray(),m.Bytes.Slice(0x400,544).ToArray()),[new(0x3C,2,0,(ushort)(training?0x58:8)),new(0x61,3),new(0x69,4),new(0x73,5)],17,1);
    }
}
