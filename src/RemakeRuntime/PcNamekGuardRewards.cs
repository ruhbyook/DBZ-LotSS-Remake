namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static void ValidateGuardVictoryPresentation(PcContent content,PcSave state,PcVictoryPresentation outcome)
    {
        if(outcome.GuardWave is not(>=0 and<=2)||outcome.Training is not null||outcome.TrainingBeforeExperience is not null||
            state.Story?.Guards is not{} guard||state.Dialogue is not null||outcome.Experience<=0||
            outcome.BeforeLevels is not{Length:>=1 and<=9}||outcome.BeforeLevels.Any(v=>v is<0 or>255)||
            outcome.BeforeCurves is null||outcome.BeforeCurves.Length!=outcome.BeforeLevels.Length||
            outcome.LevelPlayers is null||outcome.LevelPlayers.Any(i=>(uint)i>=state.Party.Count)||
            outcome.LevelPlayers.Distinct().Count()!=outcome.LevelPlayers.Length||outcome.LevelCursor<0||outcome.LevelCursor>outcome.LevelPlayers.Length||
            outcome.Caption is null||outcome.Caption.Steps<0)throw new InvalidDataException("Invalid guard reward caption.");
        var valid=outcome.Page switch
        {
            PcVictoryPage.Experience=>guard.Wave==outcome.GuardWave&&guard.Phase==PcNamekGuardPhase.Soldiers&&state.Phase==PcPhase.Victory&&
                state.Battle is{Presentation:null,RewardReceipt:null} battle&&battle.EventCursor==battle.Events.Count,
            PcVictoryPage.Item=>guard.Wave==outcome.GuardWave&&guard.Phase==PcNamekGuardPhase.DropReceipt&&state.Phase==PcPhase.Field&&state.Battle is null&&guard.Drop is not null&&guard.Reward==outcome.Experience,
            PcVictoryPage.Level=>guard.Wave==outcome.GuardWave+1&&guard.Phase==PcNamekGuardPhase.Wait&&guard.Timer==0&&
                state.Phase==PcPhase.Field&&state.Battle is null&&outcome.LevelCursor<outcome.LevelPlayers.Length,
            _=>false
        };
        if(!valid)throw new InvalidDataException("Invalid guard reward handoff.");
        _=content.ResolveNativeBattleGraphics(outcome.Caption.Current.ModuleSha256);_=outcome.Caption.Current.Graphics();
    }
}
