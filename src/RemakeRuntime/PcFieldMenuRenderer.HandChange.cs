namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static bool HandChangeAvailable(PcSession game)=>Available(game)&&
        game.Data.FieldMenuArtwork!.Windows.ContainsKey(0x17)&&
        new[]{0xFF29,0xFF3E,0xFF3F,0xFF40}.All(game.Data.BattleUi!.Resources.ContainsKey);
    public static byte[] ComposeHandChange(PcSession game,byte[] frame)
    {
        var n=game.State.HandChange??throw new InvalidOperationException("No hand-changing item is active.");
        return ComposeHandChangeCore(game,frame,n);
    }
    public static byte[] ComposeHandUtility(PcSession game,byte[] frame)
    {
        var owner=game.State.CardUtility??throw new InvalidOperationException("No card utility is active.");
        if(owner.Item!=25)throw new InvalidOperationException("This card utility does not change the hand.");
        var n=new PcHandChange{Item=25,Slot=owner.Slot,Target=Math.Min(4,owner.Cursor),Context=owner.Context};
        var timer=owner.Phase==PcCardUtilityPhase.Waiting?Math.Max(0,owner.Timer-1):owner.Phase==PcCardUtilityPhase.AfterSwap&&owner.Timer==0?94:0;
        return ComposeHandChangeCore(game,frame,n,timer);
    }
    private static byte[] ComposeHandChangeCore(PcSession game,byte[] frame,PcHandChange n,int? overrideTimer=null)
    {
        if(!HandChangeAvailable(game))throw new InvalidDataException("Original hand-changing artwork is unavailable.");
        var result=n.Context==PcPhase.Field
            ?Compose(game,frame,new(PcFieldMenuPage.ItemDetail){Gift=game.FullBagGiftUsing,Item=n.Slot,RootCursor=game.FieldCommands.ToList().IndexOf(PcFieldCommand.Items)},game.FrameCounter)
            :ComposeBattleItems(game,frame,new(PcBattleItemMenuPage.Detail,n.Slot,0,0,[],false,false,0));
        if(n.PorungaWish)result=ComposeBattleItems(game,result,new(PcBattleItemMenuPage.Wish,n.Slot,0,0,[],false,false,game.State.Inventory[n.Slot].Porunga?.UsedWishes??0));
        var words=new ushort[1024];
        // Source window17: destination0090,22x9. The retained original
        // item captures show these exact top-of-screen card lanes.
        DrawWindow(words,game.Data.FieldMenuArtwork!.Windows[0x17]);
        for(var i=0;i<5;i++)
        {
            var origin=0x112+i*8;var c=game.State.Hand[i];
            if((n.BackMask&(1<<i))!=0){Resource(0xFF29,origin);continue;}
            Resource(0x0827,origin);Resource(0x080F+c.Attack,origin);
            Resource(c.Style==7?0xFF43:0xFF20+c.Style,origin+0x82);
            Resource(0x0817+c.Defense,origin+0x104);
        }
        var target=n.ActiveCard;var timer=(overrideTimer??n.DisplayTimer)&~1;
        if(n.Item!=13 && (n.Item!=15||n.ProgramSteps is>=2 and<=486))
        {
            var c=game.State.Hand[target];
            // 01:EF1B/EF7F/EFBD/F011 draw source resources, not a scaled
            // card or generic flash. Odd timer callbacks retain prior words.
            if(n.Item==25)
            {
                // 01:F04A: attack shows old defense after48, defense shows
                // old attack after64. The 96-frame mutation resets073E;
                // EC7C then waits on073F, leaving the new hand stationary.
                var old=game.State.CardUtility!.OriginalHand[target];
                Resource((timer&4)==0?0x080F+(timer>=48?old.Defense:c.Attack):0xFF3E,0x112+target*8);
                Resource((timer&4)==0?0x0817+(timer>=64?old.Attack:c.Defense):0xFF3F,0x216+target*8);
            }
            if(n.Item is 10 or 15 or 28)FlashAttack(c.Attack);
            if(n.Item is 11 or 15 or 28)FlashDefense(c.Defense);
            if(n.Item is 12 or 15 or 28)FlashStyle(c.Style);
        }
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!,words,result);
        return result;
        void Resource(int key,int destination)
        {
            var art=game.Data.BattleUi!.Resources[key];
            for(var y=0;y<art.Rows;y++)for(var x=0;x<art.Columns;x++)
                words[destination/2+y*32+x]=art.Words[y*art.Columns+x];
        }
        void FlashAttack(int value)=>Resource((timer&4)==0?0x0800+(timer<48?0x0F+value:0x17):0xFF3E,0x112+target*8);
        void FlashDefense(int value)=>Resource((timer&4)==0?0x0800+(timer<48?0x17+value:0x1F):0xFF3F,0x216+target*8);
        void FlashStyle(int value)=>Resource((timer&4)!=0?0xFF40:0xFF00+(timer>=48?(n.Item==28?0x43:0x25):value==7?0x43:0x20+value),0x194+target*8);
    }
}
