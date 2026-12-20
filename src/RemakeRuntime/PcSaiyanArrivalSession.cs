namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void BeginSaiyanArrival()
    {
        var owner=State.Story!.Saiyan!;
        if(State.Party.Any(p=>p.Curve==0)||!State.StoredParty.Any(p=>p.Curve==0)||State.StoryFlags.Contains("goku:earth-arrival"))
            throw new InvalidOperationException("Saiyan arrival requires stored Goku.");
        if(owner.SourceStage==4)
        {owner.Phase=PcSaiyanPhase.ArrivalPreparation;State.Story.RemainingTicks=8;}
        else StartSaiyanArrivalScene();
    }
    private void StartSaiyanArrivalScene()
    {
        var owner=State.Story!.Saiyan!;owner.Phase=PcSaiyanPhase.GokuArrival;
        State.Story.Scene=new(){Kind=PcEarlySceneKind.GokuArrival};
        StartMessage(owner.SourceStage==7||owner.SourceStage==2&&QuestFlag(6)?0x9B:0x8E);
    }
    private void ContinueSaiyanArrivalDialogue()
    {
        var scene=State.Story!.Scene!;
        switch(scene.Step)
        {
            case 0:scene.Step=1;scene.Timer=0;scene.Frames=0;break;
            case 3:scene.Step=4;scene.Timer=0;break;
            case 5:
                RestoreEarnedGoku();
                if(State.Story.Saiyan!.Phase==PcSaiyanPhase.VegetaLateArrival)
                {State.StoryFlags.Add("goku:earth-arrival");State.Story.Scene=null;State.Story.Saiyan.Phase=PcSaiyanPhase.VegetaLateReturn;break;}
                scene.Step=6;StartMessage(State.Story.Saiyan!.SourceStage==7?0x9D:0x95);break;
            case 6:
                State.StoryFlags.Add("goku:earth-arrival");State.Story.Scene=null;
                if(SuspendedNappa)ResumeNappaBattle(true);else if(State.Story.Saiyan!.SourceStage==2)ContinueAfterFirstSaibaman();else if(State.Story.Saiyan.SourceStage==4)BeginNappaBattle();else BeginVegetaNegotiation();
                break;
            default:throw new InvalidOperationException("Unexpected Saiyan Goku dialogue.");
        }
    }
    private void ContinueAfterFirstSaibaman()
    {
        var owner=State.Story!.Saiyan!;
        if(QuestFlag(1)){owner.Phase=PcSaiyanPhase.GroupReturn;State.Story.RemainingTicks=16;return;}
        owner.Phase=PcSaiyanPhase.SaibamanGroup;owner.SourceStage=3;BeginBattleCore(19);
    }
    private void BeginNappaBattle()
    {
        var owner=State.Story!.Saiyan!;owner.Phase=PcSaiyanPhase.NappaBattle;owner.SourceStage=5;
        BeginBattleCore(20);
    }
    private static void ValidateSaiyanArrival(PcGameData data,PcSave state)
    {
        var owner=state.Story!.Saiyan!;var scene=state.Story.Scene;
        if(scene?.Kind!=PcEarlySceneKind.GokuArrival||scene.Step is <0 or >6||scene.Actors.Count!=0||scene.Frames<0||
            scene.Frames>data.EarthParty.ApproachFrames.Length||scene.Timer<0||scene.Timer>data.EarthParty.ApproachFrames.Length||
            !state.StoredParty.Any(p=>p.Curve==0)||state.StoryFlags.Contains("goku:earth-arrival"))
            throw new InvalidDataException("Invalid Saiyan Goku approach.");
        if(owner.Phase==PcSaiyanPhase.NappaRoundArrival&&scene.Step==0)throw new InvalidDataException("Round arrival cannot repeat sensing.");
        if(scene.Step==0&&(scene.Timer!=0||scene.Frames!=0)||scene.Step==1&&(scene.Timer!=scene.Frames||scene.Frames>=data.EarthParty.ApproachFrames.Length)||
            scene.Step>=2&&scene.Frames!=data.EarthParty.ApproachFrames.Length||scene.Step==2&&scene.Timer>=24||scene.Step==4&&scene.Timer>=4||
            scene.Step is 3 or 5 or 6&&scene.Timer!=0)
            throw new InvalidDataException("Invalid Saiyan approach clock.");
        var message=scene.Step switch{0=>owner.Phase==PcSaiyanPhase.VegetaLateArrival?0x93:owner.SourceStage==7||owner.SourceStage==2&&state.StoryFlags.Contains("quest:6")?0x9B:0x8E,3=>0x8F,5=>0x90,6=>owner.SourceStage==7?0x9D:0x95,_=>-1};
        if(message<0?state.Dialogue is not null:state.Dialogue?.Script!=message)
            throw new InvalidDataException("Invalid Saiyan approach dialogue.");
        if(scene.Step<6&&state.Party.Any(p=>p.Curve==0)||scene.Step==6&&(state.WorldPlayerGroup!=0||state.Party.Count<9&&!state.Party.Any(p=>p.Curve==0)))
            throw new InvalidDataException("Invalid Saiyan restored Goku.");
    }
}
