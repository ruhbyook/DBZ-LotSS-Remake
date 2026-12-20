namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    private static byte[] ComposeBattleItemsCore(PcSession game, byte[] frame, PcBattleItemMenuView view)
    {
        var art = game.Data.FieldMenuArtwork ?? throw new InvalidDataException("Missing source inventory artwork.");
        var text = game.Data.BattleUi!;
        if (game.State.Inventory.Count == 0)
            return PcBattleUiRenderer.ComposeSourceMessage(game, frame, 1);
        if (view.Page is PcBattleItemMenuPage.Wish or PcBattleItemMenuPage.WishTarget)
        {
            if (view.Page == PcBattleItemMenuPage.WishTarget)
                return ComposeUseTarget(game, frame, view.Target, cursor:true, displayTargets:view.Targets);
            var result = PcBattleUiRenderer.ComposeSourceMessage(game, frame, 3);
            var marks = new ushort[1024];
            int[] positions = [0x106,0x206,0x286];
            for(var wish=0;wish<3;wish++)
                if((view.UsedWishes&(0x80>>wish))!=0) marks[positions[wish]/2]=0x252F;
            marks[positions[Math.Clamp(view.Cursor,0,2)]/2]=CursorWord(game.FrameCounter);
            PcBattleUiRenderer.Rasterize(text,marks,result);
            return result;
        }
        if(view.Page==PcBattleItemMenuPage.Target && game.State.Inventory[view.Item].Id==29 && PiccoloCardAvailable(game))
            return ComposePiccoloCard(game,frame,view.Item,view.Target);
        if (view.Page == PcBattleItemMenuPage.Target && !view.HandTargets && !view.EnemyTargets && RecoveryAvailable(game))
            return ComposeUseTarget(game,frame,view.Target,cursor:true,displayTargets:view.Targets);
        var output = frame.ToArray();
        var tiles = new ushort[1024];
        var first = view.Item/8*8;
        var count = Math.Min(8,game.State.Inventory.Count-first);
        DrawWindow(tiles,art.Windows[11],Math.Max(4,count*2+2));
        for(var row=0;row<count;row++)
            if(text.ItemLabels.TryGetValue(game.State.Inventory[first+row].Id,out var label))
                Put(tiles,0x108+row*0x80,label);
        tiles[(art.Windows[11].Cursor+(view.Item-first)*0x80)/2]=CursorWord(game.FrameCounter);
        var itemPortrait = MergeItemPanels(game, view.Item, tiles);
        var priorities = new byte[256 * 239];
        if(view.Page!=PcBattleItemMenuPage.List)
        {
            DrawWindow(tiles,art.Windows[14]);
            Merge(tiles,art.Templates[14]);
            var choice=view.Page==PcBattleItemMenuPage.Detail?view.Cursor:view.Page==PcBattleItemMenuPage.Drop?1:0;
            tiles[(art.Windows[14].Cursor+choice*0x80)/2]=CursorWord(game.FrameCounter);
        }
        if(view.Page==PcBattleItemMenuPage.Target)
        {
            if(view.HandTargets)
            {
                PcBattleUiRenderer.Rasterize(text,tiles,output,pixelPriorities:priorities);
                DrawBattleItemPortrait(itemPortrait,output,priorities);
                DrawCards(game,output);
                var cursor=new ushort[1024];
                cursor[(0x596+view.Target*8)/2]=(ushort)((game.FrameCounter&8)==0?0x2D10:0x2D11);
                PcBattleUiRenderer.Rasterize(text,cursor,output);
                return output;
            }
            DrawWindow(tiles,text.Windows[0x28]);
            if(text.Labels.TryGetValue(0x19,out var heading))Put(tiles,0x4B0,heading);
            foreach(var index in view.Targets)
            {
                var enemy=game.State.Battle!.Enemies[index];
                var destination=text.EnemyRows[enemy.FormationSlot];
                if(text.ActorLabels.TryGetValue(enemy.Id,out var name))Put(tiles,destination,name);
                var gauge=PcBattleUiNumbers.GaugeTiles(enemy.Hp,enemy.MaxHp);
                for(var tile=0;tile<gauge.Length;tile++)tiles[(destination+16)/2+tile]=gauge[tile];
                if(index==view.Target)tiles[(destination-2)/2]=CursorWord(game.FrameCounter);
            }
        }
        if(view.Page==PcBattleItemMenuPage.Drop)
        {
            var window=art.Windows.GetValueOrDefault(0x19,art.Windows[6]);
            DrawWindow(tiles,window);
            Put(tiles,0x5E4,text.Labels[0x20]);
            DrawText(text,tiles,"Yes",0x672);DrawText(text,tiles,"No",0x6F2);
            tiles[(window.Cursor+view.Cursor*0x80)/2]=CursorWord(game.FrameCounter);
        }
        PcBattleUiRenderer.Rasterize(text,tiles,output,pixelPriorities:priorities);
        DrawBattleItemPortrait(itemPortrait,output,priorities);
        return output;
    }
}
