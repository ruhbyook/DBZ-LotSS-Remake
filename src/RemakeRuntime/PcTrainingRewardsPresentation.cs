using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool BeginTrainingRewardPresentation()
    {
        if(Data.BattleUi?.Results is not{TrainingRewards:true}||Content.NativeBattleGraphics is null||State.Dialogue is not null||State.Battle is not{Presentation:null,RewardReceipt:null} battle||battle.EventCursor!=battle.Events.Count)return false;
        PcTrainingRewardKind kind;
        if(CanCompleteKingKaiAttempt)kind=PcTrainingRewardKind.KingKai;
        else if(CanCompletePiccoloTraining)kind=PcTrainingRewardKind.Piccolo;
        else if(CanCompleteGravityAttempt&&State.Phase==PcPhase.Victory)kind=PcTrainingRewardKind.ShipGravity;
        else return false;
        var hero=State.Party.Single();var won=State.Phase==PcPhase.Victory;var timeout=State.Phase==PcPhase.TrainingTimeout;
        var experience=kind==PcTrainingRewardKind.ShipGravity?Data.GravityRewardExperience[hero.Level]-hero.Experience:won?Data.Actor(85).Experience:32;
        var graphics=EffectBattleEntryInitializer.Initialize(BattleResultMessageData(),VictoryGraphicsInput(battle,training:true));var memory=graphics.CreateMemory();
        memory.WriteByte(0xB0,0x1C);memory.WriteByte(0x1D6,128);
        var resident=PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,new(memory.Bytes.Span,graphics.CreateVideo(),graphics.CopyScreens(),graphics.CopyTiles()));
        State.VictoryPresentation=new(){Training=kind,TrainingBeforeExperience=hero.Experience,Experience=experience,BeforeLevels=[hero.Level],BeforeCurves=[hero.Curve],Caption=new(resident)};
        if(kind==PcTrainingRewardKind.ShipGravity){CompleteTrainingReward(kind);StartVictoryLevels();return true;}
        if(won||timeout){State.VictoryPresentation.Page=PcVictoryPage.TrainingResult;StartVictoryCaption(won?0xA6:0xA8,10,hero.Id);}
        else {State.VictoryPresentation.Page=PcVictoryPage.Experience;StartVictoryCaption(0x61,experience,hero.Id);}
        return true;
    }
    private void CompleteTrainingReward(PcTrainingRewardKind kind)
    {
        switch(kind){case PcTrainingRewardKind.KingKai:CompleteKingKaiAttempt();break;case PcTrainingRewardKind.Piccolo:CompletePiccoloTraining();break;case PcTrainingRewardKind.ShipGravity:CompleteGravityAttempt();break;default:throw new InvalidDataException("Unknown training reward.");}
    }
    private static void ValidateTrainingRewardPresentation(PcContent content,PcSave state,PcVictoryPresentation p)
    {
        if(content.Data.BattleUi?.Results is not{TrainingRewards:true}||!Enum.IsDefined(p.Training!.Value)||
            p.TrainingBeforeExperience is not(>=0 and <=0xFFFFFF)||p.BeforeLevels is not{Length:1}||p.BeforeCurves is not{Length:1}||
            state.Party.Count!=1||p.BeforeCurves[0]!=state.Party[0].Curve||p.BeforeLevels[0] is <1 or >48||p.LevelPlayers is null||
            p.LevelCursor<0||p.LevelPlayers.Any(i=>i!=0)||p.LevelPlayers.Distinct().Count()!=p.LevelPlayers.Length||
            p.Caption is null||p.Caption.Steps<0||p.Caption.Steps>10000||p.Page is not(PcVictoryPage.TrainingResult or PcVictoryPage.Experience or PcVictoryPage.Level))
            throw new InvalidDataException("Invalid training reward caption.");
        var hero=state.Party[0];var kind=p.Training.Value;var ship=kind==PcTrainingRewardKind.ShipGravity;
        var before=p.TrainingBeforeExperience.Value;
        var validExperience=ship?p.Experience==content.Data.GravityRewardExperience[p.BeforeLevels[0]]-before:p.Experience==32||p.Experience==content.Data.Actor(85).Experience;
        if(!validExperience)throw new InvalidDataException("Invalid training reward amount.");
        if(p.Page==PcVictoryPage.Level){
            var owner=kind switch{PcTrainingRewardKind.KingKai=>state.Map==7&&state.Story is null,PcTrainingRewardKind.Piccolo=>state.Map==1&&state.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.TrainingReturn,_=>state.Story?.Gravity?.Phase==PcGravityPhase.Return};
            var expected=ship?content.Data.GravityRewardExperience[p.BeforeLevels[0]]:Math.Min(0xFFFFFF,before+p.Experience);
            if(!owner||state.Phase!=PcPhase.Field||state.Battle is not null||hero.Experience!=expected||hero.Level<=p.BeforeLevels[0]||p.LevelPlayers is not[0]||p.LevelCursor!=0)
                throw new InvalidDataException("Invalid completed training level handoff.");
        }else{
            var owner=kind==PcTrainingRewardKind.KingKai?state.Story?.Stage==PcStoryStage.KingKaiTraining:state.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.Training;
            var won=state.Phase==PcPhase.Victory;
            if(ship||!owner||state.Phase is not(PcPhase.Victory or PcPhase.Defeat or PcPhase.TrainingTimeout)||state.Battle is not{Presentation:null,RewardReceipt:null} b||b.EventCursor!=b.Events.Count||hero.Experience!=before||hero.Level!=p.BeforeLevels[0]||p.Experience!=(won?content.Data.Actor(85).Experience:32)||p.LevelPlayers.Length!=0||p.LevelCursor!=0||p.Page==PcVictoryPage.TrainingResult&&!won&&state.Phase!=PcPhase.TrainingTimeout)
                throw new InvalidDataException("Invalid pending training XP caption.");
        }
        _=content.ResolveNativeBattleGraphics(p.Caption.Current.ModuleSha256);_=p.Caption.Current.Graphics();
    }
}
