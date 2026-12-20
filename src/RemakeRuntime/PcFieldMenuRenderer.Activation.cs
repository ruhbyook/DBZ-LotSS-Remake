namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static bool ActivationAvailable(PcSession game) => Available(game) &&
        game.Data.FieldMenuArtwork!.Windows.ContainsKey(0x1A) && game.Data.BattleUi!.Labels.ContainsKey(0x1A);
    public static byte[] ComposeItemActivation(PcSession game,byte[] frame)
    {
        var owner=game.State.ItemActivation??throw new InvalidOperationException("No item confirmation is active.");
        return ComposeUsedItem(game,frame,owner.Slot,owner.Context);
    }
    // Shared source01:AB4F/AB76 used-item panel, also scheduled by EB73.
    private static byte[] ComposeUsedItem(PcSession game,byte[] frame,int slot,PcPhase context)
    {
        if(!ActivationAvailable(game))throw new InvalidDataException("Original item confirmation artwork is unavailable.");
        var result=context==PcPhase.Field
            ?Compose(game,frame,new(PcFieldMenuPage.ItemDetail){Item=slot,Gift=game.FullBagGiftUsing,
                RootCursor=game.FieldCommands.ToList().IndexOf(PcFieldCommand.Items)},game.FrameCounter)
            :ComposeBattleItems(game,frame,new(PcBattleItemMenuPage.Detail,slot,0,0,[],false,false,0));
        var words=new ushort[1024];
        DrawWindow(words,game.Data.FieldMenuArtwork!.Windows[0x1A]);
        // AB76: ItemLabel at01A0, followed by source label1A at022E.
        Put(words,0x01A0,game.Data.BattleUi!.ItemLabels[game.State.Inventory[slot].Id]);
        words[(0x01A0 + game.Data.BattleUi.ItemLabels[game.State.Inventory[slot].Id].Length * 2) / 2] = 0x2430;
        Put(words,0x022E,game.Data.BattleUi.Labels[0x1A]);
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi,words,result);
        return result;
    }
}
