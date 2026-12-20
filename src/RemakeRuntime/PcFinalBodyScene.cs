namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static void ValidateFinalGokuFormHistory(PcSave state,PcFinalFriezaState final,bool checkLevel=true)
    {
        var goku=state.Party.SingleOrDefault(p=>(p.RosterIdentity??p.Curve)==0);
        // Transformed records a completed story callback. Body Change moves
        // identity and level while the original roster slot and this history
        // remain fixed, including after the battle owner has been retired.
        // BodyChangeOrigin is the first borrowed-body initialization identity,
        // not the transformation's identity; initialization may precede it.
        // Existing general Body Change validation still owns the physical pair.
        if(final.SupportDisplacedGoku)
        {
            if(!final.Transformed||final.InitialPartyCount!=9||state.LateFriezaField?.ReadyOrder.Length!=8||goku is not null)
                throw new InvalidDataException("Invalid displaced final Goku history.");
            if(final.Ending is{} ending&&(ending.Mask&128)!=0)
                throw new InvalidDataException("Invalid displaced Goku ending branch.");
            if(final.Phase==PcFinalFriezaPhase.Battle)
            {
                if(state.Battle is not{Encounter:86,VegetaSupportUsed:true}||state.Party.Count!=9||state.Party[8].Id!=74)
                    throw new InvalidDataException("Missing final Goku displacement owner.");
            }
            else if(final.Phase<PcFinalFriezaPhase.DropReceipt||!EnemyHasIdentity(final.Opponent,56)||!EnemyDefeated(final.Opponent!))
                throw new InvalidDataException("Invalid retired final Goku displacement.");
            return;
        }
        if(final.Transformed)
        {
            if(goku is null||(goku.Id==59?checkLevel&&goku.Level!=48:goku.BodyChangeOrigin is null))
                throw new InvalidDataException("Invalid final transformed Goku.");
        }
        else if(goku is{Id:59}&&(goku.BodyChangeOrigin is null or 59))
            throw new InvalidDataException("Missing final transformed flag.");
    }
}
