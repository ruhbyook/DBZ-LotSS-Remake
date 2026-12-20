using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;
public sealed record PcSaiyanContactZoom(EffectMode7View View,int Frames,ushort EntryClock51,byte MainScreen);
public sealed class PcSaiyanContactAmbush
{
    public int Stage {get;set;}=-2; // -2 source297; -1 sourceC618; 0..13 sequence17.
    public int Cursor {get;set;}
    public int Pace {get;set;}
    public int Delay {get;set;}
    public bool Fast {get;set;}
    public bool Closing {get;set;}
    public bool Confirm {get;set;}
    public bool Cancel {get;set;}
    public long StartTicks {get;set;}
    public ushort AttackRandom {get;set;}
    public ushort DefenseRandom {get;set;}
    public int Zeni {get;set;}
    public PcCard[] Hand {get;set;}=[];
    public PcInventoryItem[] Inventory {get;set;}=[];
    public PcFighter[] Before {get;set;}=[];
    public int[] Targets {get;set;}=[];
    public int NativeSteps {get;set;}
    public PcBattleGraphicsResidency? Native {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PcSaiyanContactZoom? SharedZoom {get;set;}
}
public sealed partial class PcSession
{
    private static T AmbushCopy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value,SaveOptions))!;
    public bool SaiyanAmbushActive=>State.Story?.Saiyan?.Contact is not null;
    public bool SaiyanAmbushAnnouncement=>State.Story?.Saiyan?.Contact?.Stage==-2;
    public bool SaiyanAmbushCaptionReady=>State.Story?.Saiyan?.Contact is{Stage:-2,Delay:0,Closing:false} n&&n.Cursor==Data.BattleUi!.SaiyanContact!.Steps.Length;
    public EffectCaptionGate? SaiyanAmbushGate=>State.Story?.Saiyan?.Contact is{Stage:>=-1,SharedZoom:null} n?AmbushPlayer(n).Messages.PendingGate:null;
    private void BeginSaiyanAmbush()
    {
        if(Data.BattleUi?.SaiyanContact is not{} page)return; // Earlier converted packs keep their existing saved entry path.
        var targets=State.Party.Select((p,i)=>(p,i)).Where(t=>(t.p.ToRecord(Data).SlotFlags&0xC0)==0xC0).Select(t=>t.i).Take(4).ToArray();
        if(targets.Length==0)throw new InvalidOperationException("The contact ambush has no source-ready reserve.");
        State.Battle!.ScouterScan=null;
        State.Story!.Saiyan!.Contact=new(){Delay=page.SetupTicks,StartTicks=State.Ticks,AttackRandom=State.AttackRandom,DefenseRandom=State.DefenseRandom,
            Zeni=State.Zeni,Hand=State.Hand.ToArray(),Inventory=State.Inventory.ToArray(),Before=AmbushCopy(State.Party.ToArray()),Targets=targets};
    }
    public void ConfirmSaiyanAmbush(bool cancel=false)
    {
        var n=State.Story?.Saiyan?.Contact??throw new InvalidOperationException("No contact ambush is active.");
        if(n.SharedZoom is not null)return;
        if(n.Stage!=-2){if(cancel)n.Cancel=true;else n.Confirm=true;return;}
        if(n.Delay>0||n.Closing)return;
        if(!SaiyanAmbushCaptionReady){n.Fast=true;n.Pace=0;return;}
        n.Closing=true;n.Delay=Data.BattleUi!.SaiyanContact!.ExitTicks;
        if(n.Delay==0)StartSaiyanAmbushGraphics(n);
    }
    public void TickSaiyanAmbush()
    {
        var n=State.Story?.Saiyan?.Contact??throw new InvalidOperationException("No contact ambush is active.");
        TickIdleNativeGraphicsClock();State.Ticks=checked(State.Ticks+1);
        if(n.Stage==-2)
        {
            var page=Data.BattleUi!.SaiyanContact!;
            if(n.Delay>0){if(--n.Delay==0&&n.Closing)StartSaiyanAmbushGraphics(n);return;}
            if(n.Cursor==page.Steps.Length)return;
            var speed=n.Fast?0:TextSpeed;if(++n.Pace<PcTextPacing.Interval(speed))return;n.Pace=0;
            for(int i=0;i<PcTextPacing.Writes(speed)&&n.Cursor<page.Steps.Length;i++){var step=page.Steps[n.Cursor++];if(i<PcTextPacing.Writes(speed)-1&&step.StopTick)return;}return;
        }
        var sounds=new List<byte>();
        if(TickSaiyanContactZoom(n,sounds)){RegisterNativeSelectionSounds(sounds);return;}
        var (player,messages)=AmbushPlayer(n,sounds.Add);
        player.Memory.WriteByte(0x1D0,TextSpeed);
        messages.SetInput(n.Confirm?(byte)128:(byte)0,n.Cancel?(byte)128:(byte)0);n.Confirm=n.Cancel=false;messages.ExecuteTick();
        var frame=player.Advance(render:false);
        // The visual kernel stops its private clock when graphics finish;
        // the surrounding source sequence/NMI continues during caption waits.
        if(frame.Completed){player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);}
        RegisterNativeSelectionSounds(sounds);n.Native=PcBattleGraphicsResidency.Capture(n.Native!.ModuleSha256,player.CaptureResidency());n.NativeSteps++;
        State.FrameCounterOffset=unchecked((ushort)(player.Memory.ReadWord(0x51)-State.Ticks));
        if((player.Memory.ReadByte(0xB8)&0xC0)!=0xC0||player.Memory.ReadByte(0x14FC)!=0||messages.Active)return;
        AdvanceSaiyanAmbushStage(n);
    }
    private void StartSaiyanAmbushGraphics(PcSaiyanContactAmbush n)
    {
        n.Stage=-1;n.Delay=n.Cursor=n.Pace=0;n.Fast=n.Closing=false;
        var module=Content.NativeBattleGraphics??throw new InvalidDataException("Missing native contact graphics.");var b=State.Battle!;var terrain=Data.Map(State.Map).TerrainAt(State.X,State.Y);
        var input=new EffectOrdinarySkillInput(State.Party.Select((p,i)=>new EffectSelectedSkillRecord(i,i,BattleRecordSnapshot.FromRecord(p.ToRecord(Data)))),
            b.Enemies.Select((p,i)=>new EffectSelectedSkillRecord(i,p.FormationSlot,BattleRecordSnapshot.FromRecord(p.ToRecord(Data)))),n.Targets[0],0,true,0,0x1F,
            new(new(3,3,0),0,0,0,2,0,0x17),new((byte)State.Map,BattleVisualFlags,(byte)b.Encounter,CombatBackgroundIndex(terrain),(byte)terrain,false,unchecked((ushort)State.Ticks),FrameCounter,false));
        var graphics=EffectSaiyanContactGraphics.Initialize(module.Data,input,(byte)TextSpeed);
        n.Native=PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,graphics);
    }
    private (EffectBattleFramePlayer Player,EffectBattleMessages Messages) AmbushPlayer(PcSaiyanContactAmbush n,Action<byte>? sound=null)
    {
        var graphics=n.Native!.Graphics();var module=Content.ResolveNativeBattleGraphics(n.Native.ModuleSha256);var messages=BattleResultMessageData();
        var services=new EffectActorPresentationServices(messages,_=>{},r=>sound?.Invoke(r.Sound));var player=module.CreatePlayer(new(graphics.CreateMemory().Bytes.Span),graphics.CreateVideo(),services);player.ApplyWrites(graphics.SettingsWrites());
        player.InterfaceData=messages;player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=239;
        return(player,new EffectBattleMessages(messages,player.Memory,sound:id=>sound?.Invoke(id)));
    }
    private void AdvanceSaiyanAmbushStage(PcSaiyanContactAmbush n)
    {
        var stage=n.Stage+1;
        if(stage>=14){FinishSaiyanAmbush();return;}
        var module=Content.ResolveNativeBattleGraphics(n.Native!.ModuleSha256);var graphics=n.Native.Graphics();
        if(stage is 3 or 7 or 11)
        {
            var target=(stage+1)/4;if(target>=n.Targets.Length){FinishSaiyanAmbush();return;}
            graphics=EffectSaiyanContactGraphics.NextActor(module.Data,BattleResultMessageData(),graphics,(byte)n.Before[n.Targets[target]].Id);
        }
        else if(stage is 0 or 4 or 8 or 12)graphics=EffectSaiyanContactGraphics.StartEffect(module.Data,graphics,new[]{0x22,0x05,0x0A,0x3B}[stage/4],true);
        else if(stage is 1 or 5 or 9 or 13)graphics=EffectSaiyanContactGraphics.StartDefeat(BattleResultMessageData(),graphics);
        else graphics=EffectSaiyanContactGraphics.StartEffect(module.Data,graphics,0x1F,false);
        var m=graphics.CreateMemory();m.WriteByte(0xAC,stage+1);graphics=new(m.Bytes.Span,graphics.CreateVideo(),graphics.CopyScreens(),graphics.CopyTiles());
        n.Stage=stage;n.Native=PcBattleGraphicsResidency.Capture(n.Native.ModuleSha256,graphics);
    }
    private void FinishSaiyanAmbush()
    {
        // Native sequence17 exits mode82. No visual working HP is applied.
        State.Story!.Saiyan!.Contact=null;State.Battle=null;State.Phase=PcPhase.Field;ReturnFromSaiyanVictory();
    }
    // Effect0A requests the same source scene12 strong-impact zoom as ordinary
    // native attacks. DP24=8C is a scene handoff, not a graphics-frame wait.
    private bool TickSaiyanContactZoom(PcSaiyanContactAmbush n,List<byte> sounds)
    {
        var module=Content.ResolveNativeBattleGraphics(n.Native!.ModuleSha256);
        EffectBattleSharedZoom zoom;
        if(n.SharedZoom is null)
        {
            if(n.Native.Memory[0x24]<128)return false;
            zoom=module.CreateSharedZoom(n.Native.Graphics(),checked((byte)(Data.NativeEffectAudio?.Bank??2)),sounds.Add);
        }
        else zoom=module.RestoreSharedZoom(SaiyanContactZoomCheckpoint(n),sounds.Add);
        // This existing scene owner advances the Mode7 choreography, real
        // source clocks and its own return; no domain HP/stock is committed.
        zoom.Advance(render:false);n.NativeSteps++;
        if(zoom.Completed)
        {
            var returned=module.ReturnSharedZoom(zoom.Capture(),(byte)zoom.Memory.ReadByte(0x15DB));sounds.AddRange(returned.Sounds);
            n.Native=PcBattleGraphicsResidency.Capture(n.Native.ModuleSha256,returned.Graphics);n.SharedZoom=null;
        }
        else
        {
            var saved=zoom.Capture();n.Native=PcBattleGraphicsResidency.Capture(n.Native.ModuleSha256,saved.Graphics);
            n.SharedZoom=new(saved.View,saved.Frames,saved.EntryClock51,saved.MainScreen);
        }
        n.Confirm=n.Cancel=false;var memory=n.Native.Graphics().CreateMemory();
        State.FrameCounterOffset=unchecked((ushort)(memory.ReadWord(0x51)-State.Ticks));return true;
    }
    private static EffectSharedZoomCheckpoint SaiyanContactZoomCheckpoint(PcSaiyanContactAmbush n)
    {
        var z=n.SharedZoom??throw new InvalidDataException("Contact zoom lost its native owner.");
        return new(n.Native!.Graphics(),z.View,z.Frames,z.EntryClock51){MainScreen=z.MainScreen};
    }
    public byte[]? RenderSaiyanAmbushGraphics()
    {
        if(State.Story?.Saiyan?.Contact is not{Stage:>=-1} n)return null;
        if(n.SharedZoom is not null)return Content.ResolveNativeBattleGraphics(n.Native!.ModuleSha256).RestoreSharedZoom(SaiyanContactZoomCheckpoint(n)).Advance(render:true).Pixels;
        return AmbushPlayer(n).Player.DrawOnly(render:true).FullRaster?.Pixels;
    }
    private static void ValidateSaiyanAmbush(PcContent content,PcSave state)
    {
        var n=state.Story?.Saiyan?.Contact;if(n is null)return;
        static bool Equal<T>(T a,T b)=>JsonSerializer.Serialize(a,SaveOptions)==JsonSerializer.Serialize(b,SaveOptions);
        if(content.Data.BattleUi?.SaiyanContact is not{} page||state.Story!.Saiyan!.Phase!=PcSaiyanPhase.ContactBattle||state.Phase!=PcPhase.Battle||state.Battle is not{Encounter:20,Round:1,ScouterScan:null,Presentation:null,Introduction:null} b||b.Enemies.Count!=1||b.Enemies[0].Id!=14||b.Events.Count!=0||b.EventCursor!=0||state.Dialogue is not null||state.PendingFieldScript is not null||state.ItemActivation is not null||state.CardUtility is not null||state.HandChange is not null||state.BattleRecovery is not null||
            n.Stage is<-2 or>13||n.StartTicks<0||n.StartTicks>state.Ticks||n.NativeSteps is<0 or>65536||n.NativeSteps>state.Ticks-n.StartTicks||n.Before is null||n.Targets is null||n.Inventory is null||n.Hand is null||!Equal(n.Before,state.Party.ToArray())||!Equal(n.Inventory,state.Inventory.ToArray())||!Equal(n.Hand,state.Hand.ToArray())||n.Zeni!=state.Zeni||n.AttackRandom!=state.AttackRandom||n.DefenseRandom!=state.DefenseRandom||
            !n.Targets.SequenceEqual(n.Before.Select((p,i)=>(p,i)).Where(t=>(t.p.ToRecord(content.Data).SlotFlags&0xC0)==0xC0).Select(t=>t.i).Take(4))||n.Targets.Length==0)
            throw new InvalidDataException("Invalid saved Saiyan contact ambush.");
        if(n.Stage==-2)
        {
            if(n.Native is not null||n.SharedZoom is not null||n.NativeSteps!=0||n.Confirm||n.Cancel||n.Cursor<0||n.Cursor>page.Steps.Length||n.Pace<0||n.Pace>=PcTextPacing.Interval(n.Fast?0:state.TextSpeed??2)||n.Cursor==page.Steps.Length&&n.Pace!=0||n.Delay<0||n.Delay>(n.Closing?page.ExitTicks:page.SetupTicks)||n.Closing&&(n.Delay==0||n.Cursor!=page.Steps.Length)||!n.Closing&&n.Delay>0&&(n.Cursor!=0||n.Pace!=0||n.Fast))throw new InvalidDataException("Invalid contact opening caption.");
        }
        else
        {
            if(n.Native is null||n.Native.ModuleSha256!=content.Data.NativeBattleGraphics?.Sha256||n.Delay!=0||n.Cursor!=0||n.Pace!=0||n.Fast||n.Closing)throw new InvalidDataException("Invalid contact native owner.");
            if(n.SharedZoom is{} z)
            {
                // Restore validates its native request class, clocks, raster
                // ownership and scene12 state; a completed owner must retire.
                if(z.View is null||n.Stage is not(0 or 4 or 8 or 12)||z.Frames<1||z.Frames>n.NativeSteps||n.Confirm||n.Cancel||
                    content.ResolveNativeBattleGraphics(n.Native.ModuleSha256).RestoreSharedZoom(SaiyanContactZoomCheckpoint(n)).Completed)
                    throw new InvalidDataException("Invalid contact shared zoom owner.");
            }
            var m=n.Native.Graphics().CreateMemory();var row=n.Stage<0?0:(n.Stage+1)/4;row=Math.Min(row,n.Targets.Length-1);
            var effect=n.Stage<0||n.Stage%4 is 2 or 3?0x1F:new[]{0x22,0x05,0x0A,0x3B}[n.Stage/4];
            if(m.ReadByte(0xB7)!=effect||m.ReadByte(0x14C1)!=0x17||m.ReadByte(0x14C2)!=1||m.ReadByte(0x1441)!=14||m.ReadByte(0x1401)!=n.Before[n.Targets[row]].Id||m.ReadByte(0x1D0)>4||m.ReadByte(0x14E8)!=0||m.ReadByte(0xAC)!=(n.Stage<0?0:n.Stage+1))throw new InvalidDataException("Invalid contact visual identity/sequence.");
        }
    }
}
