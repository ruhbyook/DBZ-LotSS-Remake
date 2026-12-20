namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    //05:981A sends both group56 and early6E to scene11. Preserve the actual
    //early104 victory and rewarded55 predecessor; do not invent final56/Goku.
    private static void ValidateEarlyEndingOrigin(PcSave s,PcThirdFriezaState n)
    {
        if(n.ArrivalFrame is not null||n.Phase!=PcThirdFriezaPhase.EarlySurrogateVictory||!n.Rewarded||n.SuspendedBattle is not null||n.ThirdOpponent is not{Curve:null,BodyFlags:0}||!EnemyHasIdentity(n.ThirdOpponent,55)||n.ThirdOpponent.BodyChangeOrigin is null&&n.ThirdOpponent.Hp>50||n.SurrogateOpponent is not{Curve:null}||!EnemyHasIdentity(n.SurrogateOpponent,104)||!EnemyDefeated(n.SurrogateOpponent)||n.SurrogateRound is <1 or >3||n.ReadyOrder is not{Length:0}||s.LateFriezaField is not null||s.FirstFriezaField is not null||s.ChaseField is not{FollowingRequested:false,Encounters:0,Repeats:0}||s.X!=n.OriginX||s.Y!=n.OriginY)throw new InvalidDataException("Invalid early6E ending origin.");
    }
}
