using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcInventoryDropChecks
{
    internal static object Run(PcContent content)
    {
        var checks=0;var futures=0;var refusals=0;var removals=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Drop save");
            action(g);action(copy);Check(copy.Save()==g.Save(),"Exact saved Drop future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Drop result restores without another removal");futures++;
        }
        void Refuse(PcSession g,Action action)
        {
            var before=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidOperationException)
            {Check(g.Save()==before,"Rejected Drop leaves the entire session unchanged");refusals++;return;}
            throw new InvalidOperationException("Unavailable Drop accepted");
        }
        PcSession Fixture(bool full=true)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=24;g.State.X=896;g.State.Y=2008;
            g.State.Zeni=999;g.State.Inventory=Enumerable.Range(0,full?24:4).Select(_=>new PcInventoryItem(29,128)).ToList();
            if(full)
            {
                g.State.Inventory[0]=new(33,4);g.State.Inventory[2]=new(15,146){Porunga=new(100,128)};
                g.State.Inventory[7]=new(22,64);g.State.Inventory[23]=new(15,146){Porunga=new(50,192)};
            }
            return PcSession.Restore(content,g.Save());
        }
        void Drop(PcSession g,int slot)
        {
            var expected=JsonSerializer.Deserialize<PcSave>(g.Save())!;expected.Inventory.RemoveAt(slot);
            Step(g,x=>Check(x.ConfirmInventoryDrop(x.PrepareInventoryDrop(slot),true),"Yes removes the selected card"));
            Check(Json(g.State)==Json(expected),"Only the chosen whole inventory entry changes");removals++;
        }
        void OpenShop(PcSession g)
        {
            if(g.State.RoomDoor is null)Step(g,x=>x.EnterRoom(122));
            var room=content.Data.Rooms.Single(r=>r.Door==122);
            var npc=room.Npcs.Single(n=>content.Data.Npcs.Single(d=>d.Id==n.Id).Rules.Any(r=>r.Kind=="message"&&r.Value==27));
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;
            Step(g,x=>x.Talk());Step(g,x=>x.AdvanceDialogue());Check(g.ShopOpen,"Actual late-Namek merchant opens");
            Step(g,x=>x.ChooseShopMode(PcShopMode.Buy));
        }
        void LeaveShop(PcSession g)
        {
            Step(g,x=>x.LeaveShop());
            for(var i=0;g.State.Dialogue is not null;i++){Check(i<10,"Merchant farewell finishes");Step(g,x=>x.AdvanceDialogue());}
        }
        var field=Fixture();var original=field.Save();
        var no=field.PrepareInventoryDrop(11);Check(field.Save()==original,"Opening confirmation spends nothing and adds no saved UI state");
        Check(!field.ConfirmInventoryDrop(no,false)&&field.Save()==original,"No or cancel keeps the complete full bag");
        Refuse(field,()=>field.ConfirmInventoryDrop(no,true));
        Check(!field.CanDropInventoryItem(0)&&!field.CanDropInventoryItem(-1)&&!field.CanDropInventoryItem(24),"Protected Dragon Ball and invalid rows are unavailable");
        Refuse(field,()=>field.PrepareInventoryDrop(0));Refuse(field,()=>field.PrepareInventoryDrop(-1));Refuse(field,()=>field.PrepareInventoryDrop(24));
        Check(!PcSession.CanDiscard(field.State.Inventory[7])&&field.CanDropInventoryItem(7),"Ordinary Escape Drop is independent of forced-gift exclusions");
        var pending=field.PrepareInventoryDrop(11);var restored=PcSession.Restore(content,field.Save());
        Refuse(restored,()=>restored.ConfirmInventoryDrop(pending,true));Check(restored.Save()==original,"Loading the pre-confirmation save retains every card");
        var repeat=field.PrepareInventoryDrop(11);Check(field.State.Inventory[11]==field.State.Inventory[12],"Selected later-page support has an identical successor");
        Drop(field,11);Refuse(field,()=>field.ConfirmInventoryDrop(repeat,true));
        Check(field.State.Inventory.Count==23&&field.State.Inventory[11].Id==29&&field.State.Inventory[2].Porunga==new PcPorungaStock(100,128)&&field.State.Inventory[^1].Porunga==new PcPorungaStock(50,192),"One later-page duplicate leaves the successor and both Porunga stocks intact");
        // A full bag genuinely blocks Buy; ordinary Drop makes room without a
        // sale, item effect, gift replacement, funds change or campaign replay.
        var shop=Fixture();OpenShop(shop);Check(!shop.CanBuyShopItem(0),"Full late-Namek bag blocks a normal purchase");
        Refuse(shop,()=>shop.PrepareInventoryDrop(11));LeaveShop(shop);Drop(shop,11);OpenShop(shop);
        var bought=shop.ShopStock[0];var money=shop.State.Zeni;
        Step(shop,x=>x.TradeShop(0,false));Check(shop.State.Inventory.Count==24&&shop.State.Inventory[^1]==new PcInventoryItem(bought.Item,bought.Attributes)&&shop.State.Zeni==money-bought.Price,"Drop enables one real native merchant purchase with its normal price");
        LeaveShop(shop);Step(shop,x=>x.ExitRoom());Check(shop.State.Map==24&&shop.State.RoomDoor is null,"Merchant returns ordinary late-Namek field control");
        var battle=Fixture(false);battle.State.Inventory=[new(13,64),new(15,146){Porunga=new(100,128)},new(15,146){Porunga=new(50,192)},new(29,128)];
        Step(battle,x=>x.BeginBattle(18));var round=battle.State.Battle!.Round;var hand=Json(battle.State.Hand);
        Drop(battle,0);Drop(battle,1);
        Check(battle.State.Inventory[0].Porunga==new PcPorungaStock(100,128)&&battle.State.Inventory[1].Id==29,"Battle Drop compacts partial stock and drops only the selected second Porunga");
        var changed=battle.PrepareInventoryDrop(0);Step(battle,x=>x.UsePorunga(0,PcPorungaWish.EnemyHp,-1));
        Check(battle.State.Inventory[0].Porunga==new PcPorungaStock(50,160)&&battle.State.Battle!.Round==round&&Json(battle.State.Hand)==hand,"Kept Porunga continues with its saved unused wishes and no round or hand change");
        Refuse(battle,()=>battle.ConfirmInventoryDrop(changed,true));Drop(battle,0);
        Check(battle.State.Inventory.Count==1&&battle.State.Inventory[0].Id==29&&battle.State.Battle!.Round==round,"Dropping the remaining partial Porunga leaves the adjacent support and turn intact");
        var final=Fixture(false);final.State.Inventory=[new(22,64)];Drop(final,0);
        Check(final.State.Inventory.Count==0&&!final.CanDropInventoryItem(0),"Dropping the last card leaves a valid empty saved bag");Refuse(final,()=>final.PrepareInventoryDrop(0));
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,SelectedCardsRemoved=removals,AtomicRefusals=refusals,FullBagPurchase=true,PartialPorungaPreserved=true,NoNewSaveFields=true,AssistedFixtures=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,FullCampaignComplete=false};
    }
}
