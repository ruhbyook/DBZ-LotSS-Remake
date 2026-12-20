namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static bool NamekHealingCardAvailable(PcSession game)=>game.NamekHealingCardPresentationActive&&Available(game)&&game.Data.FieldMenuArtwork!.NamekHealingCards is not null&&game.Data.DialogueArtwork is not null;
    public static byte[] ComposeNamekHealingCard(PcSession game,byte[] field)
    {
        if(!NamekHealingCardAvailable(game))throw new InvalidOperationException("Source Namek healing-card artwork unavailable.");
        var art=game.Data.FieldMenuArtwork!;var native=art.NamekHealingCards!;var owner=game.State.Story!.Survivors!;
        // The original keeps the cleared lower question window and its held
        // Yes cursor; only the upper list cursor is serviced by03:BB87.
        var result=PcDialogueRenderer.ComposePage(game,field,new(null,"",Family:3),continuation:false);
        var held=owner.HeldMenu;
        var cards=held?.Cards??game.State.Inventory.Select(item=>item.Id).ToArray();
        var selection=held?.Selection??owner.Selection;
        var words=new ushort[1024];DrawWindow(words,art.Windows[0x3B]);var first=selection/6*6;
        for(var i=0;i<Math.Min(6,cards.Length-first);i++)
            Put(words,native.Positions[i],game.Data.BattleUi!.ItemLabels[cards[first+i]]);
        var cursor=CursorWord(held?.Ticks??game.FrameCounter);words[(native.Positions[selection%6]-2)/2]=cursor;words[native.LowerCursor/2]=(ushort)(0x2927+owner.HeldChoicePhase);
        // The retained native selector carries the first field-party portrait.
        // Reuse the existing original portrait pixels/palette, never actor art.
        DrawPartyHead(game,0,result,art.PortraitPositions[0]);
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!,words,result);return result;
    }
}
