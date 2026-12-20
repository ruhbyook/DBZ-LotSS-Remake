using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGinyuPartyReference
{
    public sealed record Result(BattleRecord[] Players,BattleRecord[] Enemies,int State);
    private static void Write(EffectVmMemory m,int a,BattleRecord r)
    {m.WriteByte(a,r.SlotFlags);m.WriteByte(a+1,r.CardId);m.WriteByte(a+2,r.Level);m.WriteWord(a+3,r.CurrentHp);m.WriteWord(a+5,r.CurrentKi);m.WriteWord(a+7,(int)r.BaseBattlePower);m.WriteByte(a+9,(int)(r.BaseBattlePower>>16));m.WriteWord(a+10,r.MaxHp);m.WriteWord(a+12,r.MaxKi);m.WriteByte(a+27,r.FavoriteCardStyle);}
    private static BattleRecord Read(EffectVmMemory m,int a)=>new(){SlotFlags=(byte)m.ReadByte(a),CardId=(byte)m.ReadByte(a+1),Level=(byte)m.ReadByte(a+2),CurrentHp=m.ReadWord(a+3),CurrentKi=m.ReadWord(a+5),BaseBattlePower=m.ReadLong(a+7),EffectiveBattlePower=m.ReadLong(a+7),MaxHp=m.ReadWord(a+10),MaxKi=m.ReadWord(a+12),FavoriteCardStyle=(byte)m.ReadByte(a+27)};
    public static Result Complete(byte[] rom,BattleRecord[] players,BattleRecord[] enemies,int pi,int ei,int savedPi,int savedEi,byte savedId,byte favorite,int scenario=80)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var enemyBase=scenario==81?0xE00:0xE20;for(var i=0;i<players.Length;i++)Write(m,0xB00+i*32,players[i]);for(var i=0;i<enemies.Length;i++)Write(m,enemyBase+i*32,enemies[i]);
        Write(m,0x1400,players[pi]);Write(m,0x1440,enemies[ei]);m.WriteByte(0xEA3,scenario);m.WriteByte(0x15F1,2);m.WriteWord(0x15F2,savedPi*32);m.WriteWord(0x15F4,(savedEi+(scenario==81?0:1))*32);m.WriteWord(0x14C3,pi*32);m.WriteWord(0x14C5,(ei+(scenario==81?0:1))*32);m.WriteByte(0x15F7,savedId);m.WriteByte(0x15F9,favorite);
        new OriginalBattleCompletion(new OriginalEffectData(rom),m).PreparePostCopyBackProgress();
        return new(Enumerable.Range(0,players.Length).Select(i=>Read(m,0xB00+i*32)).ToArray(),Enumerable.Range(0,enemies.Length).Select(i=>Read(m,enemyBase+i*32)).ToArray(),m.ReadByte(0x15F1));
    }
    public static Result Repeat(byte[] rom,BattleRecord[] players,BattleRecord[] enemies,int pi,int ei,int previousPi,int scenario=80,int bodyState=2,bool executeSourceCpu=false)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var enemyBase=scenario==81?0xE00:0xE20;for(var i=0;i<players.Length;i++)Write(m,0xB00+i*32,players[i]);for(var i=0;i<enemies.Length;i++)Write(m,enemyBase+i*32,enemies[i]);
        Write(m,0x1400,players[pi]);Write(m,0x1440,enemies[ei]);m.WriteByte(0xEA3,scenario);m.WriteByte(0x15F1,bodyState);m.WriteWord(0x15F2,previousPi*32);m.WriteByte(0x14CC,3);m.WriteByte(0x14CD,3);
        if(executeSourceCpu)
        {
            // 05:A2C2 reads15F1 and uses15F2 for the previous long player.
            var resources=TitleReference.OriginalFieldSourceCpu.Run(new OriginalEffectData(rom),m,0x05A2C2,maxInstructions:4096);
            if(resources.Length!=0)throw new InvalidDataException("Body Change prepass requested a graphics resource.");
        }
        else new OriginalBattleSkillSetup(new OriginalEffectData(rom),m).PrepareBodySwitch();
        var ps=Enumerable.Range(0,players.Length).Select(i=>Read(m,0xB00+i*32)).ToArray();var es=Enumerable.Range(0,enemies.Length).Select(i=>Read(m,enemyBase+i*32)).ToArray();
        var p=Read(m,0x1400);var e=Read(m,0x1440);var state=new BattleState{BodySwitchState=m.ReadByte(0x15F1)};state.PlayerRecords.Add(p);state.OpponentRecords.Add(e);
        EffectVmBattleSlotCommandExecutor.Execute(new byte[]{0x47},0,state,new(BattleSide.Player,0),new(BattleSide.Opponent,0));ps[pi]=p;es[ei]=e;
        return new(ps,es,state.BodySwitchState);
    }
    public static bool Defeated(byte[] rom,BattleRecord[] players)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,16);m.WriteByte(0xEA3,80);for(var i=0;i<players.Length;i++)Write(m,0xB00+i*32,players[i]);return !new OriginalBattleRoster(new OriginalEffectData(rom),m).CheckPlayerDefeat().Zero;
    }
}
