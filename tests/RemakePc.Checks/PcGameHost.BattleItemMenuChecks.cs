using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyOriginalBattleItemControls(PcContent content,string outputDirectory)
    {
        if(Directory.Exists(outputDirectory))throw new IOException("Choose fresh battle item menu evidence.");
        Directory.CreateDirectory(outputDirectory);
        var checks=0;var pictures=0;var futures=0;var publicUses=0;
        void Check(bool condition,string reason)
        { checks++;if(!condition)throw new InvalidDataException(reason); }
        using var host=new PcGameHost(content,string.Empty,saveDirectory:Path.Combine(outputDirectory,"isolated profile"));
        host.title=false;
        PcSession Fixture(params int[] items)
        {
            host.session=PcSession.New(content,skipOpening:true);
            host.session.State.TestAssisted=true;
            host.session.BeginBattle(0);
            host.session.State.Inventory=items.Select(id=>new PcInventoryItem(id,content.Data.Items.Single(item=>item.Id==id).Attributes)).ToList();
            host.ResetOrders();
            return host.session;
        }
        void Input(OriginalBattleInput input)
            => Check(host.UpdateOriginalBattlePlanning(input),"The normal original battle input handler owns this item selection.");
        PcBattleItemMenuController Menu()=>host.originalBattleItems??throw new InvalidDataException("The original item chooser was not opened.");
        void Page(PcBattleItemMenuPage page)=>Check(Menu().Page==page,"Unexpected source item menu page: "+page);
        void Picture(string name)
        {
            var saved=host.session.Save();
            var frame=host.ComposeOriginalBattleItems(PcBattleUiRenderer.Render(host.session,host.OriginalBattleSelection()));
            Check(saved==host.session.Save(),"Drawing the source item menu changed gameplay.");
            var copy=PcSession.Restore(content,saved);
            var copied=PcFieldMenuRenderer.ComposeBattleItems(copy,
                PcBattleUiRenderer.Render(copy,host.OriginalBattleSelection()),Menu().View);
            Check(copy.Save()==saved&&copied.AsSpan().SequenceEqual(frame),"A saved item menu state renders the same source picture.");
            File.WriteAllBytes(Path.Combine(outputDirectory,name+".rgba"),frame);pictures++;futures++;
        }
        void Equal(PcSession direct,string reason)
        {
            Check(host.session.Save()==direct.Save(),reason);
            var saved=host.session.Save();
            Check(PcSession.Restore(content,saved).Save()==saved,"Confirmed item result is not a canonical save.");futures++;
        }
        var empty=Fixture();
        Input(new(Items:true));Page(PcBattleItemMenuPage.List);Picture("empty");
        var emptyBefore=empty.Save();Input(new(Confirm:true));
        Check(host.originalBattleItems is null&&empty.Save()==emptyBefore,"Empty item confirmation closes without spending resources.");
        Input(new(Items:true));host.ResetOrders();
        Check(host.originalBattleItems is null,"ResetOrders invalidates stale item controllers for Load/New/other owner changes.");

        var game=Fixture(6);Input(new(Items:true));Page(PcBattleItemMenuPage.List);Picture("list");
        var direct=PcSession.Restore(content,game.Save());
        Input(new(Confirm:true));Page(PcBattleItemMenuPage.Detail);Picture("use-toss");
        Input(new(Cancel:true));Page(PcBattleItemMenuPage.List);
        Equal(direct,"Opening and cancelling the item detail spent resources or RNG.");
        Input(new(Confirm:true));Input(new(Confirm:true));Page(PcBattleItemMenuPage.Target);Picture("ally-target");
        var target=Menu().View.Target;
        Check(game.BattleItemTargets(0).Contains(target),"Use target is not a currently eligible real fighter.");
        Input(new(Confirm:true));direct.BeginBattleRecovery(0,target);publicUses++;
        Equal(direct,"Source Use must stage the timed BP recovery transaction.");
        var countTicks=0;
        while(game.BattleRecoveryActive)
        {
            Check(++countTicks<2000,"BP item count must finish.");
            if(game.BattlePowerItemWaiting){game.ConfirmBattleRecovery();direct.ConfirmBattleRecovery();}
            game.TickBattleRecovery();direct.TickBattleRecovery();
        }
        Equal(direct,"Timed BP use must finish identically before another combat round.");
        var orders=new[]{new PcOrder(0,0,0,0),new PcOrder(1,1,0,0)};
        game.CommitRound(orders);direct.CommitRound(orders);
        Equal(direct,"The next legal combat round changed after item-menu use.");

        game=Fixture(6);Input(new(Items:true));direct=PcSession.Restore(content,game.Save());
        Input(new(Confirm:true));Input(new(Direction:1));Input(new(Confirm:true));Page(PcBattleItemMenuPage.Drop);
        Check(Menu().View.Cursor==0,"Original Drop must default to Yes.");Picture("drop-default-yes");
        Input(new(Direction:1));Picture("drop-no");Input(new(Confirm:true));Page(PcBattleItemMenuPage.Detail);
        Check(Menu().View.Cursor==1,"No must retain the underlying Drop selection.");
        Equal(direct,"Explicit No in Drop removed a card.");
        Input(new(Confirm:true));Page(PcBattleItemMenuPage.Drop);Input(new(Cancel:true));Page(PcBattleItemMenuPage.Detail);
        Check(Menu().View.Cursor==1,"Cancel must return to the same Drop selection.");
        Equal(direct,"Cancelling Drop changed the selected card or resources.");
        Input(new(Confirm:true));Page(PcBattleItemMenuPage.Drop);Input(new(Confirm:true));
        var choice=direct.PrepareInventoryDrop(0);direct.ConfirmInventoryDrop(choice,true);
        Equal(direct,"Source Toss differs from the unchanged inventory drop transaction.");

        game=Fixture(10);Input(new(Items:true));direct=PcSession.Restore(content,game.Save());
        Input(new(Confirm:true));Input(new(Confirm:true));Page(PcBattleItemMenuPage.Target);
        Check(Menu().View.HandTargets,"Actual held hand item did not use hand-card targeting.");Picture("hand-target");
        target=Menu().View.Target;Input(new(Confirm:true));direct.UseBattleItem(0,target);publicUses++;
        Equal(direct,"Source hand-item chooser differs from the public hand-card transaction.");

        game=Fixture(15,15);Input(new(Items:true));direct=PcSession.Restore(content,game.Save());
        Input(new(Confirm:true));Input(new(Confirm:true));Page(PcBattleItemMenuPage.Wish);Picture("wish-fresh");
        Input(new(Confirm:true));direct.UsePorunga(0,PcPorungaWish.Hand);publicUses++;
        Page(PcBattleItemMenuPage.Wish);Equal(direct,"First real Porunga wish changed its normal cost/result.");Picture("wish-used-hand");
        Input(new(Direction:1));Check(Menu().View.Cursor==(int)PcPorungaWish.EnemyHp,"Wish movement failed to skip the used Hand choice.");
        Input(new(Confirm:true));direct.UsePorunga(0,PcPorungaWish.EnemyHp);publicUses++;
        Page(PcBattleItemMenuPage.Wish);Equal(direct,"EnemyHP wish changed its normal cost/result.");
        Input(new(Confirm:true));Page(PcBattleItemMenuPage.WishTarget);Picture("wish-level-target");
        target=Menu().View.Target;Input(new(Confirm:true));direct.UsePorunga(0,PcPorungaWish.Level,target);publicUses++;
        Equal(direct,"Level wish changed its normal cost/result.");
        Check(host.originalBattleItems is null&&game.State.Inventory.Count==1&&game.State.Inventory[0].Porunga is null,
            "Completing three wishes consumed or activated the next distinct Porunga card.");
        Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"Item controls opened a game or audio device.");
        return new{Passed=true,Checks=checks,Pictures=pictures,ExactSavedFutures=futures,
            PublicItemAndWishUses=publicUses,NextLegalRounds=1,
            DeclaredAssistance="Generated NewGame battle0 component; explicitly supplied inventory6/10/15 only. No HP/BP/level/card/RNG edits.",
            SameExistingPublicTransactions=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
