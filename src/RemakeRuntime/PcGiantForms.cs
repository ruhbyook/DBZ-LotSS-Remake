using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

// Independent domain rules from05:D3D6/D3E9,B594/B5AA,A61D/A52E.
public static class PcGiantForms
{
    public static bool IsGiant(int identity)=>identity is 16 or 17 or 77;
    public static int NormalIdentity(int identity)=>identity switch{16=>9,17=>15,77=>66,_=>identity};
    public static void Transform(BattleRecord actor)
    {
        var identity=actor.CardId switch{9=>16,15=>17,66=>77,_=>throw new InvalidOperationException("This actor has no giant form.")};
        actor.CardId=actor.QueuedCardId=(byte)identity;actor.SlotFlags|=2;
        actor.BaseBattlePower=actor.EffectiveBattlePower=actor.BaseBattlePower*10&0xFFFFFF;
    }
    public static bool CutTail(BattleRecord target,int hits)
    {
        if(hits==0||!IsGiant(target.CardId))return false;
        target.QueuedCardId=(byte)NormalIdentity(target.CardId);target.SlotFlags&=0xFD;
        target.CardId=target.QueuedCardId;
        target.BaseBattlePower=target.EffectiveBattlePower=target.BaseBattlePower/10;
        return true;
    }
}
