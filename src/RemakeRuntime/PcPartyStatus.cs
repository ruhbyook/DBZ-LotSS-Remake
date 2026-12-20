namespace DbzLotss.RemakeRuntime;

public sealed record PcPartyStatus(int Index,string Name,int Level,int Hp,int MaxHp,int Ki,int MaxKi,long Bp,int Experience,int? NextLevelExperience,int Defense,string State);
public sealed partial class PcSession
{
    public bool CanOpenPartyStatus=>!SaiyanAmbushActive&&!EncounterIntroductionActive&&(CanOpenCharacterTools||!CardUtilityActive&&State.Phase==PcPhase.Battle&&State.Dialogue is null&&
        State.Battle is{ScouterScan:null} b&&b.EventCursor==b.Events.Count&&
        (InKingKaiTraining&&State.KingKaiMenu==PcKingKaiMenu.GeneralMenu||
         State.Story?.Gravity is{Phase:PcGravityPhase.Training,Menu:PcKingKaiMenu.GeneralMenu}||
         State.Story?.Piccolo is{Phase:PcNamekPiccoloPhase.Training,Menu:PcKingKaiMenu.GeneralMenu}));
    // Copied view records: opening the normal status screen must not mark a
    // run assisted, edit stats, advance time/RNG or change a training owner.
    public IReadOnlyList<PcPartyStatus> PartyStatus=>CharacterTestInfo.Select(info=>
    {
        var p=State.Party[info.PartyIndex];var name=info.Name;
        return new PcPartyStatus(info.PartyIndex,name,p.Level,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience,info.NextLevelExperience,
            p.ToRecord(Data).DefenseScale,p.Hp==0||p.Unavailable?"KO":!p.BattlePresent?"Away":!p.CanReceiveOrders?"Guest":"Active");
    }).ToArray();
}
