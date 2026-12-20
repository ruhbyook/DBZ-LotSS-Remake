using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Ordinary selected effect41 setup; the reusable collector owns no move setup.
public static class PcTimeFreezeReference
{
    internal static JsonElement Selected(JsonElement context,bool enemy)
        =>context.GetProperty(enemy?"Enemies":"Party").EnumerateArray().Single(r=>r.GetProperty("Index").GetInt32()==context.GetProperty(enemy?"SelectedEnemyIndex":"SelectedPlayerIndex").GetInt32()).GetProperty("Record");
    public static void ValidateInput(JsonElement context,int hits,int rank,int modifier,int latch,int damage)
    {
        if(context.GetProperty("Map").GetInt32()!=16||context.GetProperty("Flags").GetInt32()!=1||context.GetProperty("Air").GetBoolean()||context.GetProperty("Encounter").GetInt32()!=77||context.GetProperty("Terrain").GetInt32()!=0||context.GetProperty("BackgroundIndex").GetInt32()!=0||context.GetProperty("SourceFlow14C7").GetInt32()!=0||
            Selected(context,false).GetProperty("CardId").GetInt32()!=66||Selected(context,true).GetProperty("CardId").GetInt32()!=37||Selected(context,true).GetProperty("ActionId").GetInt32()!=34||hits is <0 or >4||rank is <1 or >4||modifier!=(hits==0?1:0)||latch is <0 or >255||damage is <0 or >0xFFFFFF)
            throw new InvalidDataException("Unqualified actual grounded Time Freeze source context.");
    }
    internal static void InitializeRecords(EffectVmMemory m,JsonElement context,int modifier,int latch)
    {
        void B(int at,int v)=>m.WriteByte(at,v);void W(int at,int v)=>m.WriteWord(at,v);
        void Record(int at,JsonElement r)
        {
            int I(string name)=>r.GetProperty(name).GetInt32();B(at,I("SlotFlags"));B(at+1,I("CardId"));B(at+2,I("Level"));W(at+3,I("CurrentHp"));W(at+5,I("CurrentKi"));var bp=r.GetProperty("BaseBattlePower").GetInt64();W(at+7,(int)bp);B(at+9,(int)(bp>>16));W(at+10,I("MaxHp"));W(at+12,I("MaxKi"));
            foreach(var(offset,name)in new[]{(14,"PriorityValue"),(18,"ActionId"),(19,"ActionCursor"),(20,"CardAttack"),(21,"CardDefense"),(22,"Mode"),(23,"DefenseScale"),(24,"Control"),(25,"StatusCounter"),(27,"FavoriteCardStyle"),(28,"OriginalRosterIndex"),(29,"ActionMetadata"),(30,"ActionScale")})B(at+offset,I(name));
        }
        foreach(var row in context.GetProperty("Party").EnumerateArray())Record(0xB00+row.GetProperty("Index").GetInt32()*32,row.GetProperty("Record"));
        foreach(var row in context.GetProperty("Enemies").EnumerateArray())Record(0xE00+row.GetProperty("Formation").GetInt32()*32,row.GetProperty("Record"));
        Record(0x1400,Selected(context,false));Record(0x1440,Selected(context,true));
        var selected=context.GetProperty("Enemies").EnumerateArray().Single(r=>r.GetProperty("Index").GetInt32()==context.GetProperty("SelectedEnemyIndex").GetInt32());
        B(0x1452,34);B(0x14C2,1);B(0x14C7,0);B(0x14D3,modifier);B(0x2F,latch);W(0x14C3,context.GetProperty("SelectedPlayerIndex").GetInt32()*32);W(0x14C5,selected.GetProperty("Formation").GetInt32()*32);W(0x14E4,0);B(0x14E8,0);
    }
    public static(PcSkillClip Clip,PcResolvedSkillComponentReference.Evidence Proof) Build(OriginalEffectData source,OriginalBattleGraphics graphics,JsonElement context,int hits,int rank,int modifier,int latch,int damage,Func<byte[],int,byte[]?,string> texture)
    {
        ValidateInput(context,hits,rank,modifier,latch,damage);var collector=new PcResolvedSkillComponentReference(66,37,texture);
        var motion=PcPhysicalMotionReference.Build(source,0x41,false,true,hits==0?0:1+Math.Min(3,rank),1,graphics:graphics,skill:true,playerIdentity:66,enemyIdentity:37,resultOverride:new BattleResultState(hits,rank,damage),
            timeFreeze:context,timeFreezeModifier:modifier,timeFreezeLatch:latch,observeDisplay:collector.Display,observeWrites:collector.Writes,observePalette:collector.Palette,observeEffects:collector.Capture);
        return collector.Complete(motion);
    }
}
