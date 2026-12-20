using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcReferenceVillageParty
{
    public sealed record Fighter(int Id,int Curve,int Level,int Hp,int Ki,int MaxHp,int MaxKi,long Bp,int Xp,int Cursor,int Status);
    public sealed record Result(Fighter[] Party,Fighter[] Stored,int[] Flags);
    public static Result Prepare(byte[] rom,PcSave state)
    {
        var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);
        void Write(int at,PcFighter p)
        {
            memory.WriteByte(at,p.Hp>0&&!p.Unavailable?0xC0:0x80);memory.WriteByte(at+1,p.Id);memory.WriteByte(at+2,p.Level);
            memory.WriteWord(at+3,p.Hp);memory.WriteWord(at+5,p.Ki);memory.WriteWord(at+7,(int)p.Bp);memory.WriteByte(at+9,(int)(p.Bp>>16));
            memory.WriteWord(at+10,p.MaxHp);memory.WriteWord(at+12,p.MaxKi);memory.WriteWord(at+15,p.Experience);memory.WriteByte(at+17,p.Experience>>16);
            memory.WriteByte(at+19,p.ActionCursor);memory.WriteByte(at+25,p.Status);memory.WriteByte(at+28,p.Curve!.Value);
        }
        foreach(var p in state.StoredParty)Write(0x2800+p.Curve!.Value*32,p);
        for(var i=0;i<state.Party.Count;i++)Write(0xB00+i*32,state.Party[i]);
        foreach(var f in state.StoryFlags.Where(f=>f.StartsWith("quest:")))
        {var id=int.Parse(f.AsSpan(6));memory.WriteByte(0x170+(id>>3),memory.ReadByte(0x170+(id>>3))|1<<(id&7));}
        bool Flag(int id)=>(memory.ReadByte(0x170+(id>>3))&(1<<(id&7)))!=0;
        void Set(int id,bool value=true){var at=0x170+(id>>3);var bit=1<<(id&7);memory.WriteByte(at,value?memory.ReadByte(at)|bit:memory.ReadByte(at)&~bit);}
        Set(7);Set(5);Set(30);if(Flag(4)){if(Flag(6)&&!Flag(28))Set(6,false);Set(28);}
        var slot=0;while(slot<9&&(memory.ReadByte(0xB00+slot*32)&0xC0)==0xC0)slot++;if(slot==9)slot=0;
        new OriginalPlayerConstruction(source,memory).Construct(slot,11,1);
        var order=Enumerable.Range(0,9).Where(i=>memory.ReadByte(0xB00+i*32)>=0xC0).Select(i=>memory.ReadByte(0xB1C+i*32)).ToList();
        for(var i=0;i<9;i++)
        {var at=0xB00+i*32;if((memory.ReadByte(at)&0xC0)!=0){var target=0x2800+memory.ReadByte(at+28)*32;for(var b=0;b<32;b++)memory.WriteByte(target+b,memory.ReadByte(at+b));}}
        var child=order.IndexOf(12);if(child>=0&&child+1<order.Count)(order[child],order[child+1])=(order[child+1],order[child]);
        Fighter Read(int at)=>new(memory.ReadByte(at+1),memory.ReadByte(at+28),memory.ReadByte(at+2),memory.ReadWord(at+3),memory.ReadWord(at+5),memory.ReadWord(at+10),memory.ReadWord(at+12),memory.ReadLong(at+7),memory.ReadLong(at+15),memory.ReadByte(at+19),memory.ReadByte(at+25));
        return new(order.Select(c=>Read(0x2800+c*32)).ToArray(),Enumerable.Range(0,13).Where(c=>memory.ReadByte(0x2800+c*32)>=128).Select(c=>Read(0x2800+c*32)).ToArray(),Enumerable.Range(0,256).Where(Flag).ToArray());
    }
    public static Fighter Values(PcFighter p)=>new(p.Id,p.Curve!.Value,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience,p.ActionCursor,p.Status);
}
