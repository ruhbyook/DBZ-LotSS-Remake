namespace DbzLotss.RemakeRuntime;
public static class PcFullBagGiftRenderer
{
    public static byte[] Render(PcSession game)
    {
        if(!game.FullBagGiftPresentation)throw new InvalidOperationException("No gift selector presentation is active.");
        var n=game.State.GiftMenu!;
        var field=game.State.Story?.Scene is not null?PcEarlyStoryRenderer.Render(game):PcFieldRenderer.Render(game,256,239);
        if(game.FullBagGiftPage is{} page)
        {
            if(n.Reveal is{} r)page=page with{Text=page.Text[..r.Cursor]};
            return PcDialogueRenderer.ComposePage(game,field,page,n.Cursor,game.State.Ticks,
                revealing:game.FullBagGiftTextRevealing,inlineKind:n.Phase==PcFullBagGiftPhase.Question?4:null);
        }
        var mode=n.Phase switch{PcFullBagGiftPhase.Items=>PcFieldMenuPage.Items,PcFullBagGiftPhase.Detail=>PcFieldMenuPage.ItemDetail,
            PcFullBagGiftPhase.Targets=>PcFieldMenuPage.ItemTarget,PcFullBagGiftPhase.Drop=>PcFieldMenuPage.ItemDrop,_=>throw new InvalidDataException("Unknown gift selector page.")};
        return PcFieldMenuRenderer.Compose(game,field,new(mode,n.Cursor){Item=n.Item,Targets=n.Targets,Gift=true,RefusalTemplate=n.Refusal},n.MenuClock);
    }
}
