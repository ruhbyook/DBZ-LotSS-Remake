using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

// The return's isolated power scene owns graphics and captions, never combat
// results. Its buffers begin empty and are populated by the native asset loaders.
public sealed class PcGokuReturnPower
{
    public PcBattleGraphicsResidency Current {get;set;}=null!;
    public byte[]? Drawing {get;set;}
    public int Frames {get;set;}
    public int Steps {get;set;}
    public int Holds {get;set;}
    public bool Complete {get;set;}
    public static PcGokuReturnPower Create(PcNativeBattleGraphics module,IEffectGraphicsData data,string identity,
        BattleRecordSnapshot hero,byte speed,ushort clock,ushort counter)
    {
        var visual=hero.ToRecord();visual.CardId=0;
        var foe=hero.ToRecord();foe.CardId=27;
        var request=new PcNativeSelectedSkillRequest([new(0,0,BattleRecordSnapshot.FromRecord(visual))],
            [new(0,0,BattleRecordSnapshot.FromRecord(foe))],0,0,false,67,0x62,new(0,0,0,0,0,0,0,0x18,2),
            new(55,1,110,4,0,false,clock,counter,false)){CaptionSpeed=speed};
        var input=request.Input(clock,counter);var baseline=EffectBattleEntryInitializer.Initialize(data,input);
        var initial=EffectOrdinarySkillInitializer.Initialize(data,input,baseline);var m=initial.Memory;
        m.WriteByte(0x61,2);m.WriteByte(0x1D0,speed);m.WriteByte(0x1D1,speed);m.WriteByte(0xAB,25);m.WriteByte(0xAD,1);m.WriteByte(0xB6,5);
        m.WriteByte(0x14FC,0);m.WriteByte(0x14FE,0);m.WriteByte(0x17D2,0x82);m.WriteByte(0xB0,0x18);
        for(var at=0x1500;at<0x1550;at++)m.WriteByte(at,0);
        m.WriteByte(0x1540,4);m.WriteByte(0x1541,2);m.WriteByte(0xD00,0);m.WriteByte(0xD01,0);m.WriteWord(0xD02,0x20C0);
        m.WriteByte(0xD04,0);m.WriteByte(0xD05,27);m.WriteWord(0xD06,0xE0C0);
        m.WriteByte(0x71B,0);m.WriteWord(0x726,65535);
        var p=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),initial.Video,new EffectActorPresentationServices(data,_=>{},_=>{}));p.ApplyWrites(initial.PpuWrites);
        return new(){Current=PcBattleGraphicsResidency.Capture(identity,p.CaptureResidency())};
    }
    private EffectBattleFramePlayer Player(PcNativeBattleGraphics module,IEffectGraphicsData data,Action<byte>? sound=null)
    {
        var g=Current.Graphics();var p=module.CreatePlayer(new EffectActorAnimationSeed(g.CreateMemory().Bytes.Span),g.CreateVideo(),
            new EffectActorPresentationServices(data,_=>{},r=>sound?.Invoke(r.Sound)));
        p.ApplyWrites(g.SettingsWrites());p.InterfaceData=data;p.SourceFrameCommit=true;p.UpdateBattleHud=true;p.CaptureFullRaster=true;p.FullRasterHeight=239;return p;
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NeedsConfirmation=>Current.Memory[0x71B] is 0x82 or 0x83;
    public void Tick(PcNativeBattleGraphics module,IEffectGraphicsData data,byte confirm,byte cancel,Action<byte>? sound=null)
    {
        if(Complete||confirm is not(0 or 128)||cancel is not(0 or 128))throw new InvalidOperationException("Goku power scene is not active.");
        var sounds=new List<byte>();var p=Player(module,data,sounds.Add);var messages=new EffectBattleMessages(data,p.Memory,sound:sounds.Add);messages.SetInput(confirm,cancel);
        var frame=p.Advance(render:true,afterDrawing:messages.ExecuteTick);
        // Initial decompression/upload costs are fixed. Later aura resources
        // each consume one drawing-only frame when the actor changes its tier.
        var initialHolds=Steps switch{0=>7,1=>2,2=>1,3=>3,5=>1,_=>0};
        var aura=p.Memory.ReadByte(0x1540) is 0x29 or 0x2A&&p.Memory.ReadByte(0x1540)!=Current.Memory[0x1540];
        if(Holds<initialHolds||aura&&Holds==0)
        {
            Drawing=Player(module,data).DrawOnly(render:true).FullRaster!.Pixels;Frames++;Holds++;return;
        }
        if(frame.Completed)
        {p.Memory.WriteWord(0x4F,p.Memory.ReadWord(0x4F)+1);p.Memory.WriteWord(0x51,p.Memory.ReadWord(0x51)+1);Complete=true;}
        Drawing=frame.FullRaster!.Pixels;Current=PcBattleGraphicsResidency.Capture(Current.ModuleSha256,p.CaptureResidency());
        Frames++;Steps++;Holds=0;foreach(var id in sounds)sound?.Invoke(id);
    }
    public byte[] Render(PcNativeBattleGraphics module,IEffectGraphicsData data)=>Drawing?.ToArray()??Player(module,data).DrawOnly(render:true).FullRaster!.Pixels;
    public void Validate()
    {
        if(Current is null||Current.Memory is not{Length:0x20000}||Current.Memory[0xB7]!=0x62||Frames<0||Steps<0||Holds is<0 or>7||Steps>Frames||
            Drawing is not null&&(Drawing.Length!=256*239*4||Enumerable.Range(0,256*239).Any(i=>Drawing[i*4+3]!=255)))
            throw new InvalidDataException("Invalid Goku power continuation.");
        _=Current.Graphics();
    }
}
