namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekDodoriaData
{
    public string[] BeamFrames { get; set; }=[];
    public string FieldActor { get; set; }="field/dodoria";
}
public enum PcNamekDodoriaPhase { EntryFade, Beam, FieldFade, Explosions, Dialogue, Battle, VictoryWait, VictoryDialogue, AftermathBoundary }
public sealed class PcNamekDodoriaState
{
    public PcNamekDodoriaPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Dialogue { get; set; }
    public PcNativeEffectAudioHistory? BeamAudio { get; set; }
}
public sealed partial class PcSession
{
    public bool NamekShipDestroyed=>QuestFlag(24)&&(State.Story?.Dodoria is not {} d||d.Phase>=PcNamekDodoriaPhase.Dialogue);
    public bool PendingDodoriaAftermath=>State.Story?.Dodoria?.Phase==PcNamekDodoriaPhase.AftermathBoundary;
    private bool DodoriaNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekDodoria&&State.Story.Dodoria?.Phase is PcNamekDodoriaPhase.EntryFade or PcNamekDodoriaPhase.Beam or PcNamekDodoriaPhase.FieldFade or PcNamekDodoriaPhase.Explosions or PcNamekDodoriaPhase.VictoryWait;
    private void BeginNamekDodoria()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying||!QuestFlag(0)||!QuestFlag(3)||!QuestFlag(7)||!QuestFlag(27)||!QuestFlag(24))
            throw new InvalidOperationException("Dodoria needs the earned capsule-field request.");
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.NamekDodoria,Dodoria=new(){OriginX=State.X,OriginY=State.Y},Scene=new(){Kind=PcEarlySceneKind.NamekDodoria}};
    }
    private void TickNamekDodoria()
    {
        try {
        State.Ticks++;State.Story!.Scene!.Frames++;var n=State.Story.Dodoria!;
        // 03:BDF2 requests program0/0E once every eight field counter ticks.
        if(n.Phase==PcNamekDodoriaPhase.Explosions&&(FrameCounter&7)==0)RequestFieldFlightAudio(14);
        var length=n.Phase switch{PcNamekDodoriaPhase.EntryFade or PcNamekDodoriaPhase.FieldFade=>33,PcNamekDodoriaPhase.Beam=>Data.NamekDodoria.BeamFrames.Length,PcNamekDodoriaPhase.Explosions=>128,PcNamekDodoriaPhase.VictoryWait=>16,_=>throw new InvalidOperationException("No timed Dodoria phase.")};
        if(++n.Timer<length)return;n.Timer=0;
        switch(n.Phase)
        {
            case PcNamekDodoriaPhase.EntryFade:n.Phase=PcNamekDodoriaPhase.Beam;break;
            case PcNamekDodoriaPhase.Beam:n.Phase=PcNamekDodoriaPhase.FieldFade;RequestFieldFlightAudio(128);break;
            case PcNamekDodoriaPhase.FieldFade:n.Phase=PcNamekDodoriaPhase.Explosions;break;
            case PcNamekDodoriaPhase.Explosions:
                // Native4C (03:CC5F) sets quest33 when ready roster identity5 is present; it never clears a prior flag.
                if(State.Party.Take(9).Any(p=>!p.Unavailable&&p.Hp>0&&(p.RosterIdentity??p.Curve)==5))QuestFlag(33,true);
                n.Phase=PcNamekDodoriaPhase.Dialogue;n.Dialogue=QuestFlag(33)?0xD2:0x130;StartMessage(n.Dialogue);break;
            case PcNamekDodoriaPhase.VictoryWait:n.Phase=PcNamekDodoriaPhase.VictoryDialogue;n.Dialogue=0xD3;StartMessage(n.Dialogue);break;
        }
    }
        finally { EnsureDodoriaBeamAudio();SyncDodoriaFieldAudioClock(returned:true); }
    }
    private void ContinueNamekDodoriaDialogue()
    {
        var n=State.Story!.Dodoria!;
        if(n.Phase==PcNamekDodoriaPhase.Dialogue){n.Phase=PcNamekDodoriaPhase.Battle;n.Dialogue=0;BeginBattleCore(37);}
        else if(n.Phase==PcNamekDodoriaPhase.VictoryDialogue){n.Phase=PcNamekDodoriaPhase.AftermathBoundary;n.Dialogue=0;BeginGokuShipAftermath();}
        else throw new InvalidOperationException("Unexpected Dodoria narration.");
    }
    private void ReturnFromDodoriaVictory()
    {CleanupNamekBattleParty();var n=State.Story!.Dodoria!;n.Phase=PcNamekDodoriaPhase.VictoryWait;n.Timer=0;}
    private static void ValidateNamekDodoria(PcSave state,PcGameData data)
    {
        var story=state.Story!;var n=story.Dodoria;
        if(n is null||!Enum.IsDefined(n.Phase)||state.Map!=9||state.RoomDoor is not null||state.Flying||state.PendingFieldScript is not null||
            n.OriginX!=state.X||n.OriginY!=state.Y||story.Scene is not{Kind:PcEarlySceneKind.NamekDodoria} scene||scene.Step!=0||scene.Timer!=0||scene.Frames<0||scene.Actors.Count!=0||scene.Departure is not null||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0||
            story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||
            new[]{0,3,7,24,27}.Any(q=>!state.StoryFlags.Contains("quest:"+q)))throw new InvalidDataException("Invalid retained Dodoria story.");
        ValidateDodoriaBeamAudio(data,n);
        var battle=n.Phase==PcNamekDodoriaPhase.Battle;
        if(battle?(state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||state.Battle is not{Encounter:37} b||b.Enemies.Count!=1||b.Enemies[0].Id!=27):state.Phase!=PcPhase.Field||state.Battle is not null)
            throw new InvalidDataException("Invalid Dodoria encounter owner.");
        var limit=n.Phase switch{PcNamekDodoriaPhase.EntryFade or PcNamekDodoriaPhase.FieldFade=>33,PcNamekDodoriaPhase.Beam=>data.NamekDodoria.BeamFrames.Length,PcNamekDodoriaPhase.Explosions=>128,PcNamekDodoriaPhase.VictoryWait=>16,_=>1};
        var elapsed=n.Phase switch{PcNamekDodoriaPhase.EntryFade=>n.Timer,PcNamekDodoriaPhase.Beam=>33+n.Timer,PcNamekDodoriaPhase.FieldFade=>228+n.Timer,PcNamekDodoriaPhase.Explosions=>261+n.Timer,PcNamekDodoriaPhase.VictoryWait=>389+n.Timer,PcNamekDodoriaPhase.VictoryDialogue or PcNamekDodoriaPhase.AftermathBoundary=>405,_=>389};
        if(n.Timer<0||n.Timer>=limit||scene.Frames!=elapsed)throw new InvalidDataException("Invalid Dodoria clock.");
        var message=n.Phase switch{PcNamekDodoriaPhase.Dialogue=>state.StoryFlags.Contains("quest:33")?0xD2:0x130,PcNamekDodoriaPhase.VictoryDialogue=>0xD3,_=>0};
        if(message<0||(message==0?(n.Dialogue!=0||state.Dialogue is not null):n.Dialogue!=message||state.Dialogue?.Script!=message))
            throw new InvalidDataException("Invalid Dodoria dialogue.");
    }
}
public static class PcNamekDodoriaRenderer
{
    public static byte[] Render(PcSession g)
    {
        var n=g.State.Story!.Dodoria!;if(n.Phase==PcNamekDodoriaPhase.Beam)return g.Content.Pixels(g.Data.NamekDodoria.BeamFrames[n.Timer]).ToArray();
        var image=PcFieldRenderer.Render(g);
        var fade=g.Data.TrainingJourney.FieldEntryBrightness;
        var brightness=n.Phase==PcNamekDodoriaPhase.EntryFade?15-fade[n.Timer]:n.Phase==PcNamekDodoriaPhase.FieldFade?fade[n.Timer]:15;
        if(brightness<15)for(var i=0;i<image.Length;i++)if((i&3)!=3)image[i]=(byte)(image[i]*brightness/15);return image;
    }
}
