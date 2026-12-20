namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static bool UtilityAcknowledgmentAvailable(PcSession game)=>game.CardUtilityAcknowledgmentActive&&ActivationAvailable(game);
    public static byte[] ComposeUtilityAcknowledgment(PcSession game,byte[] frame)
    {
        if(!UtilityAcknowledgmentAvailable(game))throw new InvalidOperationException("No native utility acknowledgment is active.");
        var owner=game.State.CardUtility!;
        return ComposeUsedItem(game,frame,owner.Slot,owner.Context);
    }
}
