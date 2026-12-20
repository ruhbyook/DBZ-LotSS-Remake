using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // 05:9010..909F: a finished opponent in encounter14hex still runs
    // effect69 when identity1 is ready. This precedes ordinary victory.
    private void QueueNappaFinale(BattleRecord[] players, BattleRecord[] enemies)
    {
        var battle=State.Battle!;
        if(battle.Encounter!=20 || enemies.Any(e=>e.CurrentHp>0&&(e.SlotFlags&64)!=0))return;
        var piccolo=Array.FindIndex(players,p=>(p.SlotFlags&64)!=0&&PcGiantForms.NormalIdentity(p.CardId)==1&&p.CurrentHp>0);
        if(piccolo<0)return;
        var index=battle.Events.Count;
        if(Content.NativeBattleGraphics is not null)
        {
            var foes=enemies.Select(p=>BattleRecordSnapshot.FromRecord(p).ToRecord()).ToArray();foes[0].ActionId=74;
            var terrain=Data.Map(State.Map).TerrainAt(State.X,State.Y);
            var request=new PcNativeSelectedSkillRequest(
                players.Select((p,i)=>new PcNativeSelectedSkillRow(i,i,BattleRecordSnapshot.FromRecord(p))).ToArray(),
                foes.Select((p,i)=>new PcNativeSelectedSkillRow(i,battle.Enemies[i].FormationSlot,BattleRecordSnapshot.FromRecord(p))).ToArray(),
                piccolo,0,true,74,0x69,new(0,0,0,0,0,0,0,0,0),
                new((byte)State.Map,BattleVisualFlags,(byte)battle.Encounter,CombatBackgroundIndex(terrain),(byte)terrain,State.Flying,unchecked((ushort)State.Ticks),FrameCounter,false))
                {CaptionSpeed=(byte)TextSpeed,OwnsGraphicsEntry=true};
            (battle.NativeSkills??=[]).Add(index,request);
        }
        var hp=players[piccolo].CurrentHp;PostDamageController.ApplyKoCleanup(players[piccolo]);
        battle.AppendEvent(new(0,true,piccolo,74,hp,false,true,PcBattleEventKind.NappaSacrifice));
        State.StoryFlags.Add("nappa:piccolo-sacrificed");
    }
    private static bool NappaFinaleRequest(PcNativeSelectedSkillRequest request)
        => request is {Action:74,Effect:0x69,EnemyAttacks:true,Header:null,Group:null,OwnsGraphicsEntry:true};
    public bool NappaFinaleActive=>State.Battle is{Presentation.NativeGraphics.Interactive:not null} b &&
        b.NativeSkills?.GetValueOrDefault(b.EventCursor) is{} request&&NappaFinaleRequest(request);
    private bool TryBeginNappaFinale(PcBattleState battle,PcBattleGraphicsResidency? entry)
    {
        if(battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not{} request||!NappaFinaleRequest(request))return false;
        if(entry is null)throw new InvalidDataException("The Nappa finale lost its native graphics entry.");
        var graphics=entry.Graphics();var memory=graphics.CreateMemory();
        memory.WriteByte(0xB0,0);memory.WriteByte(0x1412,0);memory.WriteByte(0xAB,0x1B);memory.WriteByte(0xAC,0);memory.WriteByte(0xAD,0x1B);memory.WriteByte(0x153B,0);
        entry=PcBattleGraphicsResidency.Capture(entry.ModuleSha256,new(memory.Bytes.Span,graphics.CreateVideo(),graphics.CopyScreens(),graphics.CopyTiles()));
        RegisterNativeSelectionSounds([4]);
        battle.Presentation=new(){Event=battle.EventCursor,PlayerIdentity=request.Party.Single(p=>p.Index==request.Player).Record.CardId,
            EnemyIdentity=14,EnemyAttacks=true,Frames=1,NativeGraphics=new(entry,null,0,null){Interactive=new(entry)}};
        return true;
    }
    private (EffectBattleFramePlayer Player,EffectBattleMessages Messages) NappaFinalePlayer(PcNativeInteractiveGraphics live,Action<byte>? sound=null)
    {
        var module=Content.ResolveNativeBattleGraphics(live.Current.ModuleSha256);var current=live.Current.Graphics();
        var data=BattleResultMessageData();var services=new EffectActorPresentationServices(data,_=>{},r=>sound?.Invoke(r.Sound));
        var player=module.CreatePlayer(new EffectActorAnimationSeed(current.CreateMemory().Bytes.Span),current.CreateVideo(),services);
        player.ApplyWrites(current.SettingsWrites());
        if(DiscardNappaPointsCaption(player.Memory))new EffectBattleHud(data,player.Memory).ExecuteTick();
        var messages=new EffectBattleMessages(data,player.Memory,sound:sound);
        player.InterfaceData=data;player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=239;
        return(player,messages);
    }
    // The English patch maps visual146 to07:B207, inside "experience points!".
    // It is not sacrifice dialogue. Discard only that caption, retaining the
    // impact, Piccolo portrait and later "Look out, Gohan" / "Mr.Piccolo" lines.
    // Clear the owned tilemap too, so saves made after its letters appeared heal.
    private static bool DiscardNappaPointsCaption(EffectVmMemory memory)
    {
        if(memory.ReadWord(0x14E4)!=0x146)return false;
        var changed=memory.ReadByte(0x71B)!=0||memory.ReadByte(0x72E)!=0;
        for(var row=0;row<6;row++)for(var column=0;column<18;column++)
        {
            var address=0x35CE+row*64+column*2;
            changed|=memory.ReadWord(address)!=1;memory.WriteWord(address,1);
        }
        memory.WriteByte(0x71B,0);memory.WriteByte(0x72E,0);
        memory.WriteWord(0x72A,0);memory.WriteWord(0x726,0);memory.WriteByte(0x730,0);
        return changed;
    }
    private PcBattleEvent? TickNappaFinale(PcBattleState battle,PcBattlePresentation presentation)
    {
        var shadow=presentation.NativeGraphics!;var live=shadow.Interactive!;var sounds=new List<byte>();
        var (player,messages)=NappaFinalePlayer(live,sounds.Add);var consumed=live.ConsumedConfirmations;byte confirm=0,cancel=0;
        // A saved confirmation for the removed caption must not block a later line.
        while(consumed<live.Confirmations.Length&&live.Confirmations[consumed].VisualId==0x146)consumed++;
        if(messages.PendingGate is{} gate&&consumed<live.Confirmations.Length&&live.Confirmations[consumed].VisualId==gate.VisualId)
        {var input=live.Confirmations[consumed++];confirm=input.Confirm;cancel=input.Cancel;}
        messages.SetInput(confirm,cancel);messages.ExecuteTick();var frame=player.Advance(render:false);
        // The enclosing source sequence continues ticking its message after the
        // graphics interpreter reaches its terminator.
        if(frame.Completed){player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);}
        var next=PcBattleGraphicsResidency.Capture(live.Current.ModuleSha256,player.CaptureResidency());
        var done=frame.Completed&&!messages.Active&&player.Memory.ReadByte(0x14FC)==0;
        presentation.NativeGraphics=shadow with{NativeFrames=live.Steps+1,Exit=done?next:null,
            Interactive=live with{Current=next,Steps=live.Steps+1,Completed=done,ConsumedConfirmations=consumed}};
        presentation.Frame++;presentation.Frames=presentation.Frame+1;RegisterNativeSelectionSounds(sounds);
        State.FrameCounterOffset=unchecked((ushort)(player.Memory.ReadWord(0x51)-State.Ticks));
        if(!done)return null;
        battle.NativeGraphicsResidency=next;battle.NativeGraphicsResidencyUnavailable=null;
        nativeCompletedGraphicsEvent=presentation.Event;battle.Presentation=null;return AdvanceEvent();
    }
    private EffectBattleRaster? RenderNappaFinaleFull()
        =>NappaFinaleActive?NappaFinalePlayer(State.Battle!.Presentation!.NativeGraphics!.Interactive!).Player.DrawOnly(render:true).FullRaster:null;
    private static void ValidateNappaFinalePresentation(PcSave state)
    {
        var b=state.Battle!;var p=b.Presentation!;var graphics=p.NativeGraphics!;var live=graphics.Interactive!;
        if(p.Event!=b.EventCursor||p.Frame<0||p.Frame!=live.Steps||p.Frames!=p.Frame+1||p.NativeHeader is not null||p.NativeSkill is not null||
            p.NativeResult is not null||p.SuperSaiyanTrack is not null||p.MotionClip is not null||p.SkillClip is not null||p.PoseTimeline||
            !p.EnemyAttacks||p.PlayerIdentity!=1||p.EnemyIdentity!=14||live.Completed||graphics.Exit is not null||
            live.Steps!=graphics.NativeFrames||live.Current.ModuleSha256!=graphics.Entry.ModuleSha256||graphics.UnavailableReason is not null||
            live.Confirmations is null||live.ConsumedConfirmations<0||live.ConsumedConfirmations>live.Confirmations.Length||
            live.Confirmations.Any(c=>c is null)||b.RewardsGranted||state.Dialogue is not null)
            throw new InvalidDataException("Invalid Nappa finale playback.");
        _=live.Current.Graphics();
    }

    private static void ValidateNappaFinale(PcSave state)
    {
        if(state.Battle is not{} b)return;
        var events=b.Events.Select((value,index)=>(value,index)).Where(row=>row.value.Kind==PcBattleEventKind.NappaSacrifice).ToArray();
        if(events.Length>1)throw new InvalidDataException("Repeated Nappa sacrifice.");
        foreach(var (value,index) in events)
        {
            if(b.Encounter!=20||b.Enemies.Count!=1||b.Enemies[0].Id!=14||b.Enemies[0].Hp!=0||value.Actor!=0||!value.EnemyActor||
                value.Action!=74||value.Damage<=0||value.Missed||!value.Ko||(uint)value.Target>=state.Party.Count||
                state.Party[value.Target].Id!=1||state.Party[value.Target].Curve!=2||state.Party[value.Target].Hp!=0||
                !state.StoryFlags.Contains("nappa:piccolo-sacrificed")||index!=b.Events.Count-1)
                throw new InvalidDataException("Invalid Nappa sacrifice event.");
        }
        foreach(var (index,request) in b.NativeSkills??[])
        {
            if(request is null||(uint)index>=b.Events.Count)throw new InvalidDataException("Invalid Nappa request index.");
            if(request.Effect!=0x69&&b.Events[index].Kind!=PcBattleEventKind.NappaSacrifice)continue;
            if(!NappaFinaleRequest(request)||events.Length!=1||events[0].index!=index||request.Player!=events[0].value.Target||request.Enemy!=0||
                request.Party.Single(p=>p.Index==request.Player).Record.CardId!=1||request.Enemies.Length!=1||
                request.Enemies[0].Record.CardId!=14||request.Enemies[0].Record.CurrentHp!=0||request.Result is not{Hits:0,Rank:0,Damage:0,Flow:0,Staged:0}||
                request.EscapeAttempt is not null||request.StatusSkipped||request.GohanReaction is not null||request.HelperSupport is not null||
                request.Copy is not null||request.BodySwitch is not null||request.DefenseBoost is not null||request.MoonSupport is not null||
                request.SpiritBombCharge is not null||request.PhysicalEntry is not null||request.ProjectileReturn is not null||request.ActionStartEvent is not null)
                throw new InvalidDataException("Invalid Nappa sacrifice request.");
        }
    }
    private static void RepairLegacyNappaSurvivor(PcSave state)
    {
        // Repair only the already-finished Earth handoff. Never apply this to
        // an ongoing Nappa round, a later Namek revival, or the source contact loss.
        var owner=state.SaiyanField??state.Story?.Saiyan;
        if(state.Map!=5||state.Phase!=PcPhase.Field||state.Battle is not null||owner?.Vegeta is null||
            !state.StoryFlags.Contains("quest:7")||state.StoryFlags.Contains("nappa:piccolo-sacrificed")||
            !state.Party.Any(p=>p.Curve!=2&&p.Hp>0&&!p.Unavailable))return;
        var affected=state.Party.Concat(owner.Vegeta.Survivors).Where(p=>p.Curve==2&&p.Hp>0).ToArray();
        if(affected.Length==0)return;
        foreach(var p in affected)p.Hp=0;
        foreach(var p in state.StoredParty.Where(p=>p.Curve==2))p.Hp=0;
        state.Party.RemoveAll(p=>p.Curve==2);owner.Vegeta.Survivors.RemoveAll(p=>p.Curve==2);
        owner.OriginalOrder=owner.OriginalOrder.Where(c=>c!=2).ToArray();
        state.StoryFlags.Add("nappa:piccolo-sacrificed");
    }

}
