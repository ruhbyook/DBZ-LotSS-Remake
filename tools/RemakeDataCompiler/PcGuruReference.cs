using System.Reflection;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
// Pure source data/routine comparisons only;never a player dependency.
public static class PcGuruReference
{
    public sealed record Fighter(int Curve,int Id,int Level,int Hp,int Ki,int MaxHp,int MaxKi,int Bp,int Xp,int Status,int Cursor,int Defense,int Favorite,int Flags,int Priority);
    public sealed record Result(Fighter[] Party,Fighter[] Stored,bool Krillin);
    public static Fighter Construct(byte[] rom,int curve,int level)
    {var m=new EffectVmMemory(new byte[0x20000]);new OriginalPlayerConstruction(new OriginalEffectData(rom),m).Construct(0,curve,level);return Read(m,0xB00);}
    public static byte[] ConstructRecord(byte[] rom,int curve,int level,byte[] previous)
    {
        if(previous.Length!=32)throw new ArgumentException("Expected one physical player record.",nameof(previous));
        var memory=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<32;i++)memory.WriteByte(0xB00+i,previous[i]);
        new OriginalPlayerConstruction(new OriginalEffectData(rom),memory).Construct(0,curve,level);
        return Enumerable.Range(0,32).Select(i=>(byte)memory.ReadByte(0xB00+i)).ToArray();
    }
    private static Fighter Read(EffectVmMemory m,int a)=>new(m.ReadByte(a+28),m.ReadByte(a+1),m.ReadByte(a+2),m.ReadWord(a+3),m.ReadWord(a+5),m.ReadWord(a+10),m.ReadWord(a+12),m.ReadLong(a+7),m.ReadLong(a+15),m.ReadByte(a+25),m.ReadByte(a+19),m.ReadByte(a+23),m.ReadByte(a+27),m.ReadByte(a),m.ReadByte(a+14));
    public static Result Grant(byte[] rom,PcGameData data,PcSave s)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        void Write(int a,PcFighter p)
        {
            var b=p.ToRecord(data);m.WriteByte(a,b.SlotFlags);m.WriteByte(a+1,p.Id);m.WriteByte(a+2,p.Level);m.WriteWord(a+3,p.Hp);m.WriteWord(a+5,p.Ki);m.WriteWord(a+7,(int)p.Bp);m.WriteByte(a+9,(int)(p.Bp>>16));m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);m.WriteByte(a+14,b.PriorityValue);m.WriteWord(a+15,p.Experience);m.WriteByte(a+17,p.Experience>>16);m.WriteByte(a+19,p.ActionCursor);m.WriteByte(a+23,b.DefenseScale);m.WriteByte(a+25,p.Status);m.WriteByte(a+27,b.FavoriteCardStyle);m.WriteByte(a+28,p.Curve!.Value);
        }
        for(var i=0;i<s.Party.Count;i++)Write(0xB00+i*32,s.Party[i]);foreach(var p in s.StoredParty)Write(0x2800+p.Curve!.Value*32,p);
        void Store()
        {for(var a=0xB00;a<0xC20;a+=32)if((m.ReadByte(a)&0xC0)!=0){var d=0x2800+m.ReadByte(a+28)*32;for(var b=0;b<32;b++)m.WriteByte(d+b,m.ReadByte(a+b));}}
        foreach(var identity in new[]{11,12})
        {
            Store();var at=-1;for(var a=0xB00;a<0xC20;a+=32)if(m.ReadByte(a)>=192&&m.ReadByte(a+28)==identity){at=a;break;}
            if(at<0)continue;for(var a=at;a<0xC00;a++)m.WriteByte(a,m.ReadByte(a+32));m.WriteByte(0xC00,0);
        }
        for(var a=0xB00;a<0xC20;a+=32)
        {
            var id=m.ReadByte(a+28);if(m.ReadByte(a)<128||id==8||id>=11)continue;
            m.WriteByte(a+1,source.ReadByte(0x03CFFC+id));m.WriteByte(0x10,2);new OriginalPlayerLevelProgression(source,m,(_,_)=>{}).GrantLevels(a);
        }
        // 06:E8EE refreshes defense/favorite/priority only for bit40 records.
        for(var a=0xB00;a<0xC20;a+=32)if((m.ReadByte(a)&64)!=0)
        {m.WriteByte(a+23,source.ReadByte(0x02B21D+m.ReadByte(a+1)*14));m.WriteByte(a+27,source.ReadByte(0x02B214+m.ReadByte(a+1)*14));}
        var party=Enumerable.Range(0,9).Select(i=>Read(m,0xB00+i*32)).Where(p=>(p.Flags&0xC0)!=0).ToArray();
        var stored=s.StoredParty.Select(p=>p.Curve!.Value).Concat(s.Party.Select(p=>p.Curve!.Value)).Distinct().Order().Select(c=>Read(m,0x2800+c*32)).ToArray();return new(party,stored,party.Any(p=>p.Flags>=192&&p.Curve==3));
    }
    public static byte[] WhiteRoom(byte[] rom)
    {
        var map=new OriginalFieldMap(new OriginalEffectData(rom),52,alternate:true);
        // The unchanged pure source renderer receives the same palette edit
        // made by native65. No source decoder or production bytes are patched.
        var palette=(ushort[])typeof(OriginalFieldMap).GetField("palette",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(map)!;
        Array.Fill(palette,(ushort)0x7FFF,32,64);return map.RenderViewport(0,0,256,224);
    }
}
