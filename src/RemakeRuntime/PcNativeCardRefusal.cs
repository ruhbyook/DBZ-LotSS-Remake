using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // 05:8388 selects E8 for the source128 refusal. 05:90CC owns its
    // static body and message, not CA10's ordinary actor-program update.
    private bool TryBeginNativeCardRefusal(PcBattleState battle)
    {
        if (Data.BattleUi?.Results is not { CardRefusal: true } ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset ||
            battle.Events[battle.EventCursor] is not { Kind: PcBattleEventKind.CardRefused, EnemyActor: false } e ||
            (uint)e.Actor >= State.Party.Count || State.Party[e.Actor].Id != 80) return false;
        // A refusal is entered from the command screen, whose ordinary
        // battle-entry upload has retired the previous round's effect arena.
        // Reusing its last attack residency can combine speed-line graphics
        // with ordinary maps/palettes, producing white landscape silhouettes.
        var resident = EffectBattleEntryInitializer.Initialize(module.Data,CardRefusalInput(battle,e.Actor));
        var memory = resident.CreateMemory();
        memory.WriteByte(0x1D0,TextSpeed);
        // Source entry5 hides both portrait windows. The ordinary previous
        // turn has retired the other body/auxiliary lanes before this entry.
        memory.WriteByte(0xB6,5);memory.WriteByte(0xAB,0x15);memory.WriteByte(0xAC,0);
        memory.WriteByte(0x14C2,0);memory.WriteByte(0x14EB,0x80);
        memory.WriteByte(0x1460,0x80);memory.WriteByte(0x1480,0x80);memory.WriteByte(0x14A0,0x80);
        var messages = BattleResultMessageData();
        var script = new EffectBattleVisualScript(messages,memory);script.InitializeBattleTable();script.StartSelected(0xE8);
        new EffectBattleActorSetup(messages,memory).ResetScroll();
        // 05:90D9..90FA, exact identity/pose, flip/colour lane and position.
        memory.WriteWord(0x1420,0xA40F);memory.WriteWord(0x1422,0x42);
        memory.WriteWord(0x1424,0x40);memory.WriteWord(0x1426,0x70);
        new EffectActorPalette(messages,memory).LoadPalette(0x1400);memory.WriteByte(0xB7,0);
        var flags=State.Party[e.Actor].ToRecord(Data).SlotFlags&0x24;
        memory.WriteByte(0x153B,flags==0x20?0x82:flags==0x24?0x83:0x80);
        new EffectBattleHud(messages,memory).ExecuteTick();
        var current=new EffectBattleGraphicsResidency(memory.Bytes.Span,resident.CreateVideo(),resident.CopyScreens(),resident.CopyTiles());
        battle.Presentation=new(){Event=battle.EventCursor,Frames=1,PlayerIdentity=80,EnemyIdentity=battle.Enemies[0].Id,
            NativeResult=new(PcBattleGraphicsResidency.Capture(asset.Sha256,current)){CardRefusal=true,OrdinaryRefusalArena=true,SourceFrameCommit=true}};
        return true;
    }

    private EffectOrdinarySkillInput CardRefusalInput(PcBattleState battle,int actor)
    {
        var terrain = BattleTerrain;
        return new EffectOrdinarySkillInput(
            State.Party.Select((p,i)=>new EffectSelectedSkillRecord(i,i,BattleRecordSnapshot.FromRecord(p.ToRecord(Data)))),
            battle.Enemies.Select((p,i)=>new EffectSelectedSkillRecord(i,p.FormationSlot,BattleRecordSnapshot.FromRecord(p.ToRecord(Data)))),
            actor,0,false,0,0,
            new(new(0,0,0),0,0,0,0,0,0),
            new((byte)State.Map,BattleVisualFlags,(byte)battle.Encounter,CombatBackgroundIndex(terrain),(byte)terrain,State.Flying,
                unchecked((ushort)State.Ticks),FrameCounter,false));
    }

    private (EffectBattleFramePlayer Player,EffectBattleMessages Messages) CardRefusalPlayer(PcNativeResultPlayback state,Action<byte>? sound)
    {
        var graphics=state.OrdinaryRefusalArena?state.Current.Graphics():LegacyCardRefusalArena(state);var module=Content.ResolveNativeBattleGraphics(state.Current.ModuleSha256);
        var data=BattleResultMessageData();
        var player=new EffectBattleFramePlayer(module.CreateAnimation(new(graphics.CreateMemory().Bytes.Span),NativeSelectionCallbacks(module,sound)),data,graphics.CreateVideo());
        player.ApplyWrites(graphics.SettingsWrites());player.InterfaceData=data;player.SourceFrameCommit=true;
        player.CaptureFullRaster=true;player.FullRasterHeight=PcBattleUiRenderer.Height;
        var messages=new EffectBattleMessages(data,player.Memory,sound:id=>sound?.Invoke(id));messages.SetInput(state.Confirm,state.Cancel);
        return(player,messages);
    }

    // 05:82E4 latches AB into AD before the source state handler. The
    // static90CC path does not run actor programs, but still owns this frame
    // gate and830D commit exactly as the native selection lifecycle does.
    private EffectBattleDrawingFrame DrawNativeCardRefusal(EffectBattleFramePlayer player,bool render)
    {
        var data=BattleResultMessageData();
        return player.DrawOnly(render,()=>
        {
            var gate=new EffectBattleTransition(data,player.Memory).ExecuteFrameGate();
            if(gate.Transition is{} update)
            {
                player.ApplyWrites(update.PpuWrites);
                if(update.State>=0x8C)player.ApplyWrites(new EffectVideoTransfers(data,player.Memory,player.Video).ExecuteBlankingUpload().RegisterWrites);
            }
            if(gate.SkipRemainingUpdates)return true;
            new EffectBattleHud(data,player.Memory).ExecuteTick();return false;
        });
    }

    private PcBattleEvent? TickNativeCardRefusal(PcBattleState battle,PcBattlePresentation presentation)
    {
        var saved=presentation.NativeResult!;var sounds=new List<byte>();var(player,messages)=CardRefusalPlayer(saved,sounds.Add);
        messages.ExecuteTick();DrawNativeCardRefusal(player,render:false);RegisterNativeSelectionSounds(sounds);
        // FD selects the source phase6 automatic timer. No A/B gate, no
        // guessed movie duration, and no second gameplay/RNG transaction.
        if(!messages.Active)
        {
            player.Memory.WriteByte(0xAB,1);player.CommitFrame();
            battle.NativeGraphicsResidency=PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256,player.CaptureResidency());
            battle.NativeGraphicsResidencyUnavailable=null;nativeCompletedGraphicsEvent=presentation.Event;
            battle.Presentation=null;return AdvanceEvent();
        }
        player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);
        player.CommitFrame();
        presentation.NativeResult=saved with{Current=PcBattleGraphicsResidency.Capture(saved.Current.ModuleSha256,player.CaptureResidency()),Steps=checked(saved.Steps+1),OrdinaryRefusalArena=true,Confirm=0,Cancel=0};
        return null;
    }

    private static void ValidateNativeCardRefusal(PcGameData data,PcSave state)
    {
        var b=state.Battle!;var p=b.Presentation!;var owner=p.NativeResult!;
        if(data.BattleUi?.Results is not{CardRefusal:true} || p.Event!=b.EventCursor || (uint)p.Event>=b.Events.Count ||
            b.Events[p.Event] is not{Kind:PcBattleEventKind.CardRefused,EnemyActor:false} e || (uint)e.Actor>=state.Party.Count || state.Party[e.Actor].Id!=80 ||
            p.PlayerIdentity!=80 || p.EnemyIdentity!=b.Enemies[0].Id || p.EnemyAttacks || p.Frame!=0 || p.Frames!=1 ||
            p.NativeSkill is not null || p.NativeHeader is not null || p.NativeGraphics is not null || p.MotionClip is not null ||
            p.SkillClip is not null || p.PoseTimeline || p.SuperSaiyanTrack is not null || p.SyougekihaResultCaption is not null ||
            owner.PursuitIntro || !owner.SourceFrameCommit || owner.Steps is <0 or >65535 || state.Dialogue is not null || b.RewardReceipt is not null)
            throw new InvalidDataException("Invalid saved Vegeta refusal owner.");
        var m=owner.Current.Graphics().CreateMemory();
        if(m.ReadWord(0x14E4)!=0xE8 || m.ReadByte(0xB6)!=5 || m.ReadByte(0xAB)!=0x15 || m.ReadByte(0xB7)!=0 ||
            m.ReadByte(0x1420)!=15 || (m.ReadByte(0x1421)&0x7F)!=0x24 || m.ReadWord(0x1422)!=0x42 ||
            m.ReadWord(0x1424)!=0x40 || m.ReadWord(0x1426)!=0x70 || m.ReadByte(0x1460)<128 ||
            m.ReadByte(0x1480)<128 || m.ReadByte(0x14A0)<128 || m.ReadByte(0x71B)<128)
            throw new InvalidDataException("Vegeta refusal lost its source body/message state.");
    }
}
