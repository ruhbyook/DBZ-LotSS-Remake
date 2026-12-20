using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Pure translated source comparison only; never loaded by the PC game.
public static class PcReferenceEarth
{
    public sealed record Fighter(int Identity,int Curve,int Level,int Hp,int Ki,int MaxHp,int MaxKi,long Bp,int Experience,int Status,int Cursor);
    public sealed record Result(Fighter[] Party,Fighter[] Stored,byte[] Flags,int X,int Y,int Facing,int WorldGroup);
    public static Fighter Construct(byte[] rom,int curve,int level)
    {
        var m=new EffectVmMemory(new byte[0x20000]);new OriginalPlayerConstruction(new OriginalEffectData(rom),m).Construct(0,curve,level);
        return new(m.ReadByte(0xB01),m.ReadByte(0xB1C),m.ReadByte(0xB02),m.ReadWord(0xB03),m.ReadWord(0xB05),m.ReadWord(0xB0A),m.ReadWord(0xB0C),m.ReadLong(0xB07),m.ReadLong(0xB0F),m.ReadByte(0xB19),m.ReadByte(0xB13));
    }
    public static Result Prepare(byte[] rom,PcGameData data,PcSave state)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var source=new OriginalEffectData(rom);
        void Write(int address,PcFighter p)
        {
            var r=p.ToRecord(data);m.WriteByte(address,r.SlotFlags);m.WriteByte(address+1,p.Id);m.WriteByte(address+2,p.Level);
            m.WriteWord(address+3,p.Hp);m.WriteWord(address+5,p.Ki);m.WriteWord(address+7,(int)p.Bp);m.WriteByte(address+9,(int)(p.Bp>>16));
            m.WriteWord(address+10,p.MaxHp);m.WriteWord(address+12,p.MaxKi);m.WriteByte(address+14,r.PriorityValue);
            m.WriteWord(address+15,p.Experience);m.WriteByte(address+17,p.Experience>>16);m.WriteByte(address+19,p.ActionCursor);
            m.WriteByte(address+20,p.Attack);m.WriteByte(address+21,p.Defense);m.WriteByte(address+22,p.Style);m.WriteByte(address+25,p.Status);m.WriteByte(address+28,p.Curve!.Value);
        }
        foreach(var p in state.StoredParty)Write(0x2800+p.Curve!.Value*32,p);
        for(var i=0;i<state.Party.Count;i++)Write(0xB00+i*32,state.Party[i]);
        foreach(var flag in state.StoryFlags.Where(f=>f.StartsWith("quest:")))
        {var id=int.Parse(flag.AsSpan(6));if(id<256)m.WriteByte(0x170+(id>>3),m.ReadByte(0x170+(id>>3))|(1<<(id&7)));}
        m.WriteByte(0x1A0,5);m.WriteByte(0x1B6,state.KingKaiCardsUsed);
        var prepare=new OriginalFieldScenePreparation(source,m);prepare.PrepareCoordinates();prepare.PrepareParty();new OriginalFieldBattleCleanup(source,m).Execute();
        Fighter Read(int a)=>new(m.ReadByte(a+1),m.ReadByte(a+28),m.ReadByte(a+2),m.ReadWord(a+3),m.ReadWord(a+5),m.ReadWord(a+10),m.ReadWord(a+12),m.ReadLong(a+7),m.ReadLong(a+15),m.ReadByte(a+25),m.ReadByte(a+19));
        return new(Enumerable.Range(0,2).Select(i=>Read(0xB00+i*32)).ToArray(),Enumerable.Range(0,7).Select(i=>Read(0x2800+i*32)).ToArray(),
            m.Bytes.Slice(0x170,32).ToArray(),m.ReadWord(0x1C0),m.ReadWord(0x1C2),m.ReadByte(0xD59),m.ReadByte(0x1D2));
    }
}
