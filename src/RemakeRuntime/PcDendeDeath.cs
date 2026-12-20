using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;
public sealed record PcDendeDeathPlayback(PcBattleGraphicsResidency Current,int Player,int Stage=0,int Steps=0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte Confirm {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte Cancel {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PortraitUploadPaused {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FirstCaptionAcknowledged {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? FilmFrame {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReturnFrame {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? EntryDrawing {get;init;}
}
public sealed partial class PcSession
{
    public bool DendeDeathActive=>State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.DendeDeathPlayback,DendeDeath:not null};
    private bool TryBeginDendeDeath(int? precedingIdentity)
    {
        var target=State.Party.FindIndex(p=>p.Id==97&&p.Level>=3&&p.Hp>0&&(p.ToRecord(Data).SlotFlags&64)!=0);
        if(target<0)return false;
        if(Content.NativeBattleGraphics is not{} module||Data.NativeBattleGraphics is not{} asset){CompleteDendeDeath(target);return false;}
        var visible=State.Party.FindIndex(p=>p.Id==precedingIdentity&&p.Id!=97);
        if(visible<0)visible=State.Party.FindIndex(p=>p.Id!=97&&p.Hp>0&&p.BattlePresent);
        if(visible<0)throw new InvalidDataException("Dende's scripted death lost its preceding display actor.");
        var enemy=Data.CreateActor(56);enemy.CurrentHp=enemy.MaxHp;
        var terrain=Data.Map(State.Map).TerrainAt(State.X,State.Y);
        var request=new PcNativeSelectedSkillRequest(State.Party.Select((p,i)=>new PcNativeSelectedSkillRow(i,i,BattleRecordSnapshot.FromRecord(p.ToRecord(Data)))).ToArray(),
            [new(0,0,BattleRecordSnapshot.FromRecord(enemy))],visible,0,true,0,0x1C,new(0,0,0,0,0,0,0,0,0),
            new((byte)State.Map,BattleVisualFlags,85,CombatBackgroundIndex(terrain),(byte)terrain,false,unchecked((ushort)(FieldDrawClock+2)),FrameCounter,false)){CaptionSpeed=checked((byte)TextSpeed)};
        if(precedingIdentity is >=0 and <106)request.Party.Single(p=>p.Index==visible).Record.CardId=(byte)precedingIdentity.Value;
        var input=request.Input(unchecked((ushort)(FieldDrawClock+2)),FrameCounter);
        var baseline=EffectBattleEntryInitializer.Initialize(BattleResultMessageData(),input);
        var initial=EffectOrdinarySkillInitializer.InitializePhysical(module.Data,input,baseline);
        var m=initial.Memory;m.WriteByte(0x1D0,TextSpeed);var victim=BattleRecordSnapshot.FromRecord(State.Party[target].ToRecord(Data));
        EffectBattleDendeDeath.Prepare(module.Data,m,new(target,target,victim));
        new EffectVideoTransfers(module.Data,m,initial.Video).ExecuteBlankingUpload();
        // The preceding2A scene already displays Freeza's right portrait.
        // A fresh ordinary-entry baseline hides both UI slots, so explicitly
        // retain that native UI object before the first1C drawing/upload.
        m.WriteByte(0xD04,0xA8);m.WriteByte(0x61,2);
        new EffectBattlePortrait(module.Data,m).RefreshRight();
        m.WriteWord(0x55,0);new EffectUiPortraits(BattleResultMessageData(),m).AppendObjects();
        new EffectVideoTransfers(module.Data,m,initial.Video).ExecuteBlankingUpload();
        var player=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),initial.Video,new EffectActorPresentationServices(module.Data,_=>{},_=>{}));player.ApplyWrites(initial.PpuWrites);
        var film=Data.Transformations?.DendeBlast is not null;
        if(film)
        {
            // The transformation has already cleared the screen. Keep Freeza's
            // final-form pose instead of starting another ordinary idle entry.
            new EffectBattleBackground(module.Data,player.Memory).InitializeIndex(player.Memory.ReadByte(0x164B),1);
            new EffectBattleBackgroundUpload(player.Memory,player.Video).Upload();
            new EffectBattleActorSetup(module.Data,player.Memory).ResetScroll();
            player.Memory.WriteByte(0x14FC,0);player.Memory.WriteByte(0x14FE,1);player.Memory.WriteByte(0xAD,0x16);
            player.Memory.WriteByte(0x1460,56);player.Memory.WriteByte(0x1461,0x97);player.Memory.WriteWord(0x1462,0x105);
            player.Memory.WriteWord(0x1464,128);player.Memory.WriteByte(0x1466,95);player.Memory.WriteByte(0x1467,0);player.Memory.WriteByte(0x1468,0x17);
            player.DrawOnly(render:false);
        }
        State.Story!.ThirdFrieza!.DendeDeath=new(PcBattleGraphicsResidency.Capture(asset.Sha256,player.CaptureResidency()),target){FilmFrame=film?0:null};
        State.Story.ThirdFrieza.Phase=PcThirdFriezaPhase.DendeDeathPlayback;return true;
    }
    private EffectBattleFramePlayer DendeDeathPlayer(PcDendeDeathPlayback saved,Action<byte>? sound=null)
    {
        var module=Content.ResolveNativeBattleGraphics(saved.Current.ModuleSha256);var g=saved.Current.Graphics();var m=g.CreateMemory();
        if(saved.Stage==1)new EffectBattleActorSetup(module.Data,m).ResetScroll();
        var data=BattleResultMessageData();
        var player=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),g.CreateVideo(),new EffectActorPresentationServices(data,_=>{},r=>sound?.Invoke(r.Sound)));player.InterfaceData=data;
        player.ApplyWrites(g.SettingsWrites());player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=239;return player;
    }
    public bool DendeDeathNeedsConfirmation=>DendeDeathActive&&State.Story!.ThirdFrieza!.DendeDeath!.Stage!=2&&new EffectBattleMessages(BattleResultMessageData(),DendeDeathPlayer(State.Story!.ThirdFrieza!.DendeDeath!).Memory).PendingGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation};
    public void ConfirmDendeDeath(){if(DendeDeathActive){var n=State.Story!.ThirdFrieza!;n.DendeDeath=n.DendeDeath! with{Confirm=128};}}
    public void CancelDendeDeath(){if(DendeDeathActive){var n=State.Story!.ThirdFrieza!;n.DendeDeath=n.DendeDeath! with{Cancel=128};}}
    private void TickDendeDeath()
    {
        var n=State.Story!.ThirdFrieza!;var saved=n.DendeDeath!;
        if(saved.ReturnFrame is{} returning)
        {
            var last=returning+1==Data.Transformations!.DendeBlast!.ReturnBrightness.Length;
            AdvanceGuardFilmClock(last?(byte)0:(byte)1,last?(byte)0:(byte)1);
            if(last)
            {CompleteDendeDeath(saved.Player);n.DendeDeath=null;FinishThirdFriezaTransformation();return;}
            var memory=saved.Current.Memory.ToArray();
            foreach(var at in new[]{0x4F,0x51}){var value=unchecked((ushort)((memory[at]|memory[at+1]<<8)+1));memory[at]=(byte)value;memory[at+1]=(byte)(value>>8);}
            n.DendeDeath=saved with{Current=saved.Current with{Memory=memory},ReturnFrame=returning+1,Confirm=0,Cancel=0};return;
        }
        if(saved.FilmFrame is{} held&&Data.Transformations!.DendeBlast!.Clock[held]==0)
        {
            AdvanceGuardFilmClock(0,0);n.DendeDeath=saved with{FilmFrame=held+1,Confirm=0,Cancel=0};return;
        }
        // The left portrait changes after the first caption. Its decompression
        // consumes a displayed frame before the next logical message update.
        if(Data.Transformations?.DendeBlast is not null&&saved.Stage==1&&saved.FirstCaptionAcknowledged&&!saved.PortraitUploadPaused&&
            saved.Current.Memory[0x71B]==0x80&&saved.Current.Memory[0x725]==7&&saved.Current.Memory[0xD00]==0)
        {
            AdvanceGuardFilmClock(0,0);n.DendeDeath=saved with{PortraitUploadPaused=true,Confirm=0,Cancel=0};return;
        }
        var sounds=new List<byte>();var player=DendeDeathPlayer(saved,sounds.Add);
        var firstAcknowledged=saved.FirstCaptionAcknowledged||saved.Stage==1&&player.Memory.ReadByte(0x71B)==0x83&&(saved.Confirm|saved.Cancel)>=128;
        var messages=new EffectBattleMessages(BattleResultMessageData(),player.Memory,sound:id=>sounds.Add(id));messages.SetInput(saved.Confirm,saved.Cancel);
        if(saved.Stage==0)messages.ExecuteTick();
        var frame=player.Advance(render:saved.Stage==1,afterDrawing:saved.Stage==1?messages.ExecuteTick:null);
        byte[]? entryDrawing=frame.FullRaster?.Pixels;
        if(frame.Completed)
        {
            // Both action headers complete after the already displayed frame.
            // CA07 has masked51; the outer frame still advances both clocks.
            if(saved.Stage==0)entryDrawing=DendeDeathPlayer(saved).DrawOnly(render:true).FullRaster!.Pixels;
            player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);
            player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);
        }
        var previousClock=FieldDrawClock;State.Ticks++;
        var desiredClock=unchecked((ushort)(player.Memory.ReadWord(0x4F)-2));
        var delta=unchecked((short)(desiredClock-unchecked((ushort)previousClock)));
        State.FieldClockOffset=checked((int)(previousClock+delta-State.Ticks));
        State.FrameCounterOffset=unchecked((ushort)(player.Memory.ReadWord(0x51)-State.Ticks));RegisterNativeSelectionSounds(sounds);
        var stage=saved.Stage;
        if(frame.Completed&&stage==0)
        {
            player.Memory.WriteByte(0x14FC,128);player.ApplyWrites(new EffectBattleSetup(player.Memory).Start(0x1D));
            new EffectBattleActorSetup(Content.ResolveNativeBattleGraphics(saved.Current.ModuleSha256).Data,player.Memory).ResetScroll();
            player.Memory.WriteByte(0x1427,2);player.Memory.WriteByte(0x1467,2);stage=1;
        }
        else if(frame.Completed)
        {
            if(saved.FilmFrame is not null||Data.Transformations?.DendeBlast is not null&&saved.EntryDrawing is not null)
            {
                MarkDendeDeath(saved.Player);
                n.DendeDeath=saved with{Current=PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256,player.CaptureResidency()),
                    Stage=2,FilmFrame=null,ReturnFrame=0,EntryDrawing=entryDrawing,Confirm=0,Cancel=0};return;
            }
            CompleteDendeDeath(saved.Player);
            n.DendeDeath=null;FinishThirdFriezaTransformation();return;
        }
        var nextFilm=saved.FilmFrame is{} f&&f+1<Data.Transformations!.DendeBlast!.Frames.Length?(int?)(f+1):null;
        var steps=saved.Steps+(messages.PendingGate is null?1:0);
        n.DendeDeath=saved with{Current=PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256,player.CaptureResidency()),Stage=stage,Steps=steps,
            FilmFrame=nextFilm,Confirm=0,Cancel=0,EntryDrawing=entryDrawing,FirstCaptionAcknowledged=firstAcknowledged};
        if(steps>2400)throw new InvalidDataException("Dende death animation exceeded its source bound.");
    }
    private void MarkDendeDeath(int target)
    {
        var victim=State.Party[target];victim.Hp=0;victim.BodyFlags=128;
        victim.Status=0;victim.QueuedAction=0;victim.ActionCursor=0;
    }
    private void CompleteDendeDeath(int target)
    {
        // 05:91E3 marks the physical victim KO. The following field/battle
        // handoff stores that record and compacts the ready party (03:EF29).
        // Keep his actual level/XP and resources in the reserve roster.
        MarkDendeDeath(target);var victim=State.Party[target];
        var identity=victim.RosterIdentity??victim.Curve;
        State.StoredParty.RemoveAll(p=>(p.RosterIdentity??p.Curve)==identity);
        State.StoredParty.Add(CloneFighter(victim));State.Party.RemoveAt(target);
        State.StoryFlags.Add("frieza:dende-killed");
    }
    internal byte[] RenderDendeDeath()
    {
        var saved=State.Story!.ThirdFrieza!.DendeDeath!;var film=Data.Transformations?.DendeBlast;
        if(saved.FilmFrame is{} frame)return film!.Pictures[film.Frames[frame]].ToArray();
        var pixels=saved.EntryDrawing?.ToArray()??DendeDeathPlayer(saved).DrawOnly(render:true).FullRaster!.Pixels;
        ClearDendeCaptionPortraitGap(pixels,saved);
        return saved.ReturnFrame is{} returning?PcBoboReturnRenderer.Fade(pixels,film!.ReturnBrightness[returning]):pixels;
    }
    private static void ClearDendeCaptionPortraitGap(byte[] pixels,PcDendeDeathPlayback saved)
    {
        if(saved.Stage==0)return;
        // F4 moves the caption portrait down eight pixels (01:D303), leaving
        // the old battle portrait opening exposed to the green backdrop.
        // Check the retained UI geometry and picture together: a frame commit
        // can prepare the next portrait before replacing the cached drawing.
        var memory=saved.Current.Memory;var drawn=false;
        for(var i=0;i<128;i++)
        {
            var at=0x400+i*4;var flags=memory[0x600+i/4]>>(i%4*2)&3;
            if(flags==2&&memory[at]==16&&memory[at+1]==183&&memory[at+2]==0xC0&&memory[at+3]==0x36){drawn=true;break;}
        }
        if(!drawn)return;
        var backdrop=pixels.AsSpan((175*256+16)*4,4);
        for(var y=175;y<183;y++)for(var x=16;x<48;x++)
            if(!pixels.AsSpan((y*256+x)*4,4).SequenceEqual(backdrop))return;
        for(var y=175;y<183;y++)for(var x=16;x<48;x++)
            pixels.AsSpan((y*256+15)*4,4).CopyTo(pixels.AsSpan((y*256+x)*4,4));
    }
    private static void ValidateDendeDeath(PcSave s,PcGameData data)
    {
        var n=s.Story?.ThirdFrieza;
        if(n?.DendeDeath is not{} d){if(n?.Phase==PcThirdFriezaPhase.DendeDeathPlayback)throw new InvalidDataException("Missing Dende death owner.");return;}
        if(n.Phase!=PcThirdFriezaPhase.DendeDeathPlayback||d.Stage is<0 or>2||d.Confirm is not(0 or 128)||d.Cancel is not(0 or 128)||d.Steps is<0 or>2400||(uint)d.Player>=s.Party.Count||s.Party[d.Player] is not{Id:97,Level:>=3}||(d.Stage==2?s.Party[d.Player].Hp!=0||s.Party[d.Player].BodyFlags!=128:s.Party[d.Player].Hp<=0)||
            d.Current.Memory[0xB7]!=(d.Stage==0?0x1C:0x1D)||n.Transformation is not null||s.Battle is not null||s.Dialogue is not null)
            throw new InvalidDataException("Invalid Dende death playback.");
        if(d.EntryDrawing is{} drawing&&(d.Stage==0||drawing.Length!=256*239*4||Enumerable.Range(0,256*239).Any(i=>drawing[i*4+3]!=255)))
            throw new InvalidDataException("Invalid retained Dende stage drawing.");
        if((d.PortraitUploadPaused||d.FirstCaptionAcknowledged)&&d.Stage==0)throw new InvalidDataException("Invalid Dende caption progress.");
        if(d.FilmFrame is{} film&&(data.Transformations?.DendeBlast is not{} art||(uint)film>=art.Frames.Length||d.Stage!=(film<376?0:1))||
            d.ReturnFrame is{} ret&&(data.Transformations?.DendeBlast is not{} back||(uint)ret>=back.ReturnBrightness.Length||d.Stage!=2||d.FilmFrame is not null||d.EntryDrawing is null)||
            d.Stage==2&&d.ReturnFrame is null)throw new InvalidDataException("Invalid Dende blast/return cursor.");
        _=d.Current.Graphics();
    }
}
