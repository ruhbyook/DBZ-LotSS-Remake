using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcLegacyEncounterOrigin(byte Count,byte Repeats);
public sealed record PcLegacyImport(string SourceFormat,string SourceSha256,int SourceMap)
{
    // Initial source provenance, not a running native chase/chapter owner.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcLegacyEncounterOrigin? SourceEncounters { get; init; }
}

// One-way save-file decoding. Processor,video andsound checkpoints are ignored;
// no reference runtime is loaded andno original instructions are executed.
public sealed partial class PcSession
{
    public static PcSession LoadSave(PcContent content,string json)
    {
        using var document=JsonDocument.Parse(json);
        if(document.RootElement.TryGetProperty("Format",out _))
        {
            var game=Restore(content,json);var s=game.State;var c=s.Story?.Frieza?.Combat;
            // Correct only an unpaid encounter. A retained old reward caption,
            // receipt or already-paid outcome keeps its established amount.
            if(c is{Victories:1,RewardForm:0}&&s.VictoryPresentation is null&&
                (s.Phase==PcPhase.Battle&&s.Battle is{Encounter:84,RewardReceipt:null}||s.Phase==PcPhase.Field&&c.SuspendedBattle is{Encounter:84})&&s.EnemyCardIdentities[0]==54)
            {s.EnemyCardIdentities[0]=53;return Restore(content,game.Save());}
            return game;
        }
        return ImportLegacyField(content,json,document.RootElement);
    }
    private static PcSession ImportLegacyField(PcContent content,string json,JsonElement root)
    {
        if(json.Length>16*1024*1024)throw new InvalidDataException("Older save is too large to read.");
        try
        {
            var format=root.GetProperty("format").GetString();
            if(format is not("lotss-clocked-desktop-1" or "lotss-clocked-desktop-2"))throw new InvalidDataException("This older save format is not supported yet.");
            if(root.GetProperty("romIdentity").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("This older save uses a different game-data version.");
            var encoded=root.GetProperty("game").GetProperty("cartridge").GetProperty("hardware").GetProperty("memory");
            if(encoded.ValueKind!=JsonValueKind.String||encoded.GetString()!.Length!=174764)throw new InvalidDataException("Older save has an invalid progress record.");
            var bytes=encoded.GetBytesFromBase64();if(bytes.Length!=131072)throw new InvalidDataException("Older save has an invalid progress record.");
            int B(int at)=>bytes[at];int W(int at)=>B(at)|(B(at+1)<<8);int L(int at)=>W(at)|(B(at+2)<<16);
            var map=B(0x1A0);var flying=(B(0x1BC)&1)!=0;
            if(map is not(0 or 2 or 9 or 10 or 22)||B(0x1A1)!=0||B(0x24)!=0&&!(B(0x24)==2&&flying)||
                B(0x716)!=0||B(0x71B)>=128||B(0x1D9)!=0||B(0x1DA)!=0||(B(0x1BC)&15)>1)
                throw new InvalidDataException("This older save cannot be loaded yet. Imports support early Earth/Namek fields and the qualified neutral approach to first Frieza.");
            if(map==22)ValidateLegacyMap22Boundary(bytes);
            var count=B(0x1BB);var stock=B(0x1B2);
            if(count is <1 or >9||stock>24)throw new InvalidDataException("Older save has invalid party or inventory counts.");
            PcFighter Fighter(int at)
            {
                var flags=B(at);var curve=B(at+28);
                if((flags&128)==0||curve>12||(flags&0x3F)!=0)throw new InvalidDataException("Older save has an unsupported retained character state.");
                return new(){Id=B(at+1),Curve=curve,Level=B(at+2),Hp=W(at+3),Ki=W(at+5),Bp=L(at+7),MaxHp=W(at+10),MaxKi=W(at+12),Experience=L(at+15),
                    BattleRage=(byte)B(at+14),QueuedAction=(byte)B(at+18),ActionCursor=(byte)B(at+19),Attack=(byte)B(at+20),Defense=(byte)B(at+21),Style=(byte)B(at+22),
                    BattleDefense=(byte)B(at+23),Status=(byte)B(at+25),BattleFavorite=(byte)B(at+27),BodyFlags=(byte)flags,Unavailable=(flags&64)==0};
            }
            var state=new PcSave{Content=content.Identity,Phase=PcPhase.Field,Map=map,X=W(0x1A2),Y=W(0x1A4),Facing=B(0xD59),Flying=flying,WorldPlayerGroup=map<9?null:1,
                Zeni=W(0x1B4),AttackRandom=(ushort)W(0x2F),DefenseRandom=(ushort)W(0x31),Ticks=W(0x4F),FrameCounterOffset=unchecked((ushort)(W(0x51)-W(0x4F))),EncounterDelay=(byte)B(0xAA),EncounterRate=(byte)B(0xD8A),Region=B(0xD8B),EncounterAvoidance=(byte)B(0x1BE),
                TrainingAllowance=new(){Map=map==22?22:map<9?0:9,Remaining=B(0x1E4)},TextSpeed=B(0x1D0)==2?null:(byte)B(0x1D0),RadarOrigin=new(),NamekField=map==9?new():null,
                LegacyImport=new(format,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant(),map)};
            for(var i=0;i<count;i++)state.Party.Add(Fighter(0xB00+i*32));
            for(var curve=0;curve<13;curve++)if((B(0x2800+curve*32)&128)!=0)
            {var fighter=Fighter(0x2800+curve*32);if(fighter.Curve!=curve)throw new InvalidDataException("Older save has an invalid stored character identity.");state.StoredParty.Add(fighter);}
            for(var i=0;i<stock;i++)
            {
                var item=new PcInventoryItem(B(0x100+i*2),(byte)B(0x101+i*2));
                if(item.Id==15)
                {
                    var retained=new PcPorungaStock(B(0x2BA1+i*2),(byte)B(0x2BA0+i*2));
                    item=item with{Porunga=retained==PcPorungaStock.Fresh?null:retained};
                    PcPorungaStock.Validate(item);
                }
                state.Inventory.Add(item);
            }
            for(var i=0;i<5;i++)state.Hand.Add(new((byte)B(0x143+i*6),(byte)B(0x144+i*6),(byte)B(0x145+i*6)));
            for(var flag=0;flag<256;flag++)if((B(0x170+flag/8)&(1<<(flag%8)))!=0)state.StoryFlags.Add("quest:"+flag);
            if(map==22)RestoreLegacyMap22Field(content,state,bytes);
            // Validate the resulting native state through the ordinary save path.
            // The legacy bytes andall hardware checkpoints are then discarded.
            return Restore(content,JsonSerializer.Serialize(state));
        }
        catch(Exception ex)when(ex is KeyNotFoundException or InvalidOperationException or FormatException or OverflowException or JsonException)
        {throw new InvalidDataException("Older save is incomplete or contains invalid progress data.",ex);}
    }
    private static void ValidateLegacyMap22Boundary(byte[] bytes)
    {
        // Only inactive script35's pre-first-Frieza field has been qualified.
        // Later Piccolo/fusion fields need their own retained native records.
        if(bytes[0x24]!=0||bytes[0x71B]!=0||bytes[0x1648]!=0||bytes[0x1D8]!=0x35||
            bytes[0x1D2]!=1||bytes[0x1D3]!=0x13||(bytes[0x173]&0x2E)!=0x0E||
            (bytes[0x183]&1)!=0||bytes[0x1B1]!=0||bytes[0x1E4]>12)
            throw new InvalidDataException("This older Namek save is outside the supported neutral approach to first Frieza.");
    }
    private static void RestoreLegacyMap22Field(PcContent content,PcSave state,byte[] bytes)
    {
        int W(int at)=>bytes[at]|(bytes[at+1]<<8);
        if(!state.StoredParty.Any(p=>p.Curve==2)||state.Party.Select(p=>p.Curve).Distinct().Count()!=state.Party.Count||
            state.Party.Any(p=>!state.StoredParty.Any(s=>s.Curve==p.Curve)))
            throw new InvalidDataException("Older Namek save is missing its retained first-Frieza party.");
        // Named gameplay checkpoints only. No machine memory survives import.
        state.FieldTravel=new(){X=W(0x1C0),Y=W(0x1C2),BaseX=W(0x1C4),BaseY=W(0x1C6),PreviousMap=bytes[0x1E5],EntryMap=bytes[0x1F0]};
        state.RadarOrigin=new(){X=W(0x1DE),Y=W(0x1E0)};
        state.LegacyImport=state.LegacyImport! with{SourceEncounters=new(bytes[0x1B0],bytes[0x1B1])};
        state.FieldEncounterCount=bytes[0x1B0];
        // Source03:91FC/93FA rebuild the same ordinary objects from metadata.
        // Reject dynamic removals/relocations rather than silently invent them.
        var view=new PcSession(content,state);
        var objects=Enumerable.Range(0,32).Select(i=>0x1000+i*6).Where(at=>bytes[at]!=0).ToArray();
        var npcs=Enumerable.Range(0,16).Select(i=>0x1180+i*7).Where(at=>bytes[at]!=0).ToArray();
        if(objects.Any(at=>bytes[at]!=(128|(bytes[at]&31)))||npcs.Any(at=>bytes[at]!=(128|(bytes[at]&63))||bytes[at+6]!=0)||
            !objects.Select(at=>((int)bytes[at+1],bytes[at]&31,W(at+2),W(at+4))).SequenceEqual(view.VisibleObjects.Select(o=>(o.Id,o.Type,o.X,o.Y)))||
            !npcs.Select(at=>((int)bytes[at+1],bytes[at]&63,W(at+2),W(at+4))).SequenceEqual(view.VisibleNpcs.Select(n=>(n.Id,n.Type,n.X,n.Y))))
            throw new InvalidDataException("Older Namek save has unsupported changed field objects.");
    }
    private static void ValidateLegacyImport(PcSave state)
    {
        if(state.LegacyImport is not{} info)return;
        if(info.SourceFormat is not("lotss-clocked-desktop-1" or "lotss-clocked-desktop-2")||info.SourceMap is not(0 or 2 or 9 or 10 or 22)||
            (info.SourceMap==22)!=(info.SourceEncounters is not null)||
            info.SourceSha256 is not{Length:64}||info.SourceSha256.Any(c=>!char.IsAsciiHexDigit(c)))throw new InvalidDataException("Invalid older-save import record.");
    }
}
