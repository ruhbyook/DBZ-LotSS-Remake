using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcShopChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var trades=0;var futures=0;var guards=0;var owners=0;var rows=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var other=PcSession.Restore(content,saved);Check(other.Save()==saved,"Merchant canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Merchant exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action action)
        {var saved=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidOperationException){Check(g.Save()==saved,"Merchant refusal atomic");guards++;return;}throw new InvalidOperationException("Invalid merchant action accepted");}
        void Bad(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed merchant save accepted");}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.StoryFlags,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.FieldTravel,g.State.Map,g.State.X,g.State.Y,g.State.Facing,g.State.Flying,g.State.WorldPlayerGroup,g.State.NamekField,g.State.ChaseField,g.State.FirstFriezaField,g.State.LateFriezaField});
        void Talk(PcSession g,int door)
        {
            var room=data.Rooms.Single(r=>r.Door==door);Step(g,x=>x.EnterRoom(door));var npc=room.Npcs.Single(n=>data.Npcs.Single(d=>d.Id==n.Id).Rules.Any(r=>r.Kind=="message"&&r.Value==27));
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;Step(g,x=>x.Talk());Check(g.State.Dialogue is{Script:27,Operation:1,UnportedEvent:null}&&!g.ShopOpen,"Actual NPC greeting passes source balance event");Step(g,x=>x.AdvanceDialogue());Check(g.ShopOpen&&g.State.Dialogue!.Shop!.Mode==PcShopMode.Menu,"Actual merchant event opens native menu");
        }
        PcSession Open(int door)
        {
            var room=data.Rooms.Single(r=>r.Door==door);var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=room.ExteriorMap;g.State.X=room.ReturnX;g.State.Y=room.ReturnY;g.State.Zeni=999;g.State.Inventory=[];Talk(g,door);return g;
        }
        void Trade(PcSession g,int slot,bool sell)
        {
            var snapshot=Resources(g);var expected=PcShopReference.Trade(rom,g.State.RoomDoor!.Value,g.State.Zeni,g.State.Inventory,slot,sell);
            Step(g,x=>x.TradeShop(slot,sell));Check(g.State.Zeni==expected.Zeni&&g.State.Inventory.SequenceEqual(expected.Inventory),"Native debit/full-price refund,stock attributes and compaction match unchanged original shop");Check(Resources(g)==snapshot,"Trading preserves party/progress/hand/RNG/time and field state");trades++;
        }
        PcShopReference.Check(rom);
        foreach(var room in data.Rooms.Where(r=>r.Door<158))Check(room.ExteriorMap==PcShopReference.Exterior(rom,room.Door),"Actual room return table already matches;no invented late-Namek alias fix");
        foreach(var door in PcShopCatalog.Doors)
        {
            var expected=PcShopReference.View(rom,door,0,[]).Stock;var actual=PcShopCatalog.Stock(door);Check(actual.SequenceEqual(expected.Select(e=>(int)e.Item)),"Every original merchant stock/order retained");rows+=actual.Count;
            if(!data.Rooms.Any(r=>r.Door==door))continue;
            var shop=Open(door);owners++;Check(shop.ShopStock.Select(e=>(e.Slot,e.Item,e.Price,e.Attributes)).SequenceEqual(expected.Select(e=>(e.Slot,(int)e.Item,e.Price,e.Attributes))),"Merchant-specific item prices/attributes match original");
            foreach(var entry in shop.ShopStock)
            {
                var g=PcSession.Restore(content,shop.Save());Step(g,x=>x.ChooseShopMode(PcShopMode.Buy));Step(g,x=>x.SelectShopRow(entry.Slot));Trade(g,entry.Slot,false);
                Step(g,x=>x.BackToShopMenu());Step(g,x=>x.ChooseShopMode(PcShopMode.Sell));Trade(g,0,true);Check(g.State.Zeni==999&&g.State.Inventory.Count==0,"Buying and selling refund the full original price");
            }
            Step(shop,x=>x.LeaveShop());Check(shop.State.Dialogue is{Operation:3,Shop:null}&&shop.CurrentDialoguePage!.Text.Contains("Have a good day"),"Original farewell follows leaving the shop");Step(shop,x=>x.AdvanceDialogue());Step(shop,x=>x.ExitRoom());Check(shop.State.Map==data.Rooms.Single(r=>r.Door==door).ExteriorMap,"Merchant exit resumes correct field");
        }
        var guardsShop=Open(7);Refuse(guardsShop,()=>guardsShop.TradeShop(0,false));Step(guardsShop,x=>x.ChooseShopMode(PcShopMode.Buy));guardsShop.State.Zeni=0;Refuse(guardsShop,()=>guardsShop.TradeShop(0,false));guardsShop.State.Zeni=999;guardsShop.State.Inventory=Enumerable.Repeat(new PcInventoryItem(0,200),24).ToList();Refuse(guardsShop,()=>guardsShop.TradeShop(0,false));Refuse(guardsShop,()=>guardsShop.TradeShop(-1,false));Refuse(guardsShop,()=>guardsShop.TradeShop(100,false));Refuse(guardsShop,()=>guardsShop.TradeShop(0,true));Refuse(guardsShop,()=>guardsShop.ChooseShopMode(PcShopMode.Sell));Refuse(guardsShop,()=>guardsShop.SelectShopRow(-1));Refuse(guardsShop,()=>guardsShop.ExitRoom());Refuse(guardsShop,()=>guardsShop.AdvanceDialogue());Check(!guardsShop.Move(0,1),"Merchant owns field controls");
        Step(guardsShop,x=>x.BackToShopMenu());Step(guardsShop,x=>x.ChooseShopMode(PcShopMode.Sell));
        foreach(var item in data.Items)
        {
            guardsShop.State.Inventory=[new(item.Id,item.Attributes)];guardsShop.State.Dialogue!.Shop!.Cursor=0;var entry=guardsShop.ShopInventory.Single();var reference=PcShopReference.View(rom,7,999,guardsShop.State.Inventory).Inventory.Single();Check((entry.Price,entry.Attributes,entry.CanSell)==(reference.Price,reference.Attributes,reference.CanSell),"All source item sale prices/protection including priceless255");
            if(!entry.CanSell){Refuse(guardsShop,()=>guardsShop.TradeShop(0,true));continue;}Trade(guardsShop,0,true);Check(guardsShop.State.Zeni==999,"Source999 refund cap");
        }
        guardsShop.State.Inventory=[new(22,64)];guardsShop.State.Zeni=0;Check(!PcSession.CanDiscard(guardsShop.State.Inventory[0])&&guardsShop.CanSellShopItem(0),"Sale protection is original attribute4,not forced-discard exclusions");Trade(guardsShop,0,true);Check(guardsShop.State.Zeni==15,"Escape card receives full table refund");
        var exact=Open(16);Step(exact,x=>x.ChooseShopMode(PcShopMode.Buy));exact.State.Zeni=exact.ShopStock[0].Price;Trade(exact,0,false);Check(exact.State.Zeni==0,"Exact funds accepted without underflow");
        var cursor=Open(122);Step(cursor,x=>x.SelectShopRow(1));File.WriteAllText(PcCapturePaths.State(content,output,"shop-menu"),cursor.Save());Step(cursor,x=>x.ChooseShopMode(PcShopMode.Buy));Step(cursor,x=>x.SelectShopRow(cursor.ShopStock.Count-1));File.WriteAllText(PcCapturePaths.State(content,output,"shop-buy-last"),cursor.Save());Trade(cursor,cursor.ShopStock.Count-1,false);Step(cursor,x=>x.BackToShopMenu());Step(cursor,x=>x.ChooseShopMode(PcShopMode.Sell));File.WriteAllText(PcCapturePaths.State(content,output,"shop-sell"),cursor.Save());Trade(cursor,0,true);File.WriteAllText(PcCapturePaths.State(content,output,"shop-empty-sell"),cursor.Save());
        Bad(cursor,s=>s.Dialogue!.Shop!.Door=7);Bad(cursor,s=>s.Dialogue!.Shop!.Mode=(PcShopMode)99);Bad(cursor,s=>s.Dialogue!.Shop!.Cursor=1);Bad(cursor,s=>s.Dialogue!.Operation=3);Bad(cursor,s=>s.Dialogue!.WaitTicks=1);Bad(cursor,s=>s.Dialogue!.Choice=4);Bad(cursor,s=>s.Dialogue!.UnportedEvent="shop");
        var old=JsonSerializer.Deserialize<PcSave>(cursor.Save())!;old.Dialogue!.Shop=null;old.Dialogue.Operation=0;old.Dialogue.UnportedEvent="message event 8";var oldJson=JsonSerializer.Serialize(old);var migrated=PcSession.Restore(content,oldJson);Check(migrated.State.Dialogue is{Operation:1,UnportedEvent:null}&&migrated.State.Zeni==old.Zeni&&migrated.State.Inventory.SequenceEqual(old.Inventory),"Older blocked balance service resumes in memory without spending or player-file edit");Step(migrated,x=>x.AdvanceDialogue());Check(migrated.ShopOpen,"Migrated merchant reaches native menu");File.WriteAllText(PcCapturePaths.State(content,output,"shop-migrated"),migrated.Save());
        var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"escape12070-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        var late=PcSession.Restore(content,File.ReadAllText(Path.Combine(previous,"guards-0-outcome.pcsave.json")));late.State.TestAssisted=true;late.State.Zeni=999;var progress=JsonSerializer.Serialize(new{late.State.NamekField,late.State.ChaseField,late.State.LateFriezaField,late.State.StoryFlags,late.State.Party,late.State.StoredParty});
        Talk(late,122);Step(late,x=>x.ChooseShopMode(PcShopMode.Buy));Trade(late,0,false);File.WriteAllText(PcCapturePaths.State(content,output,"shop-namek-traded"),late.Save());Step(late,x=>x.LeaveShop());Step(late,x=>x.AdvanceDialogue());Step(late,x=>x.ExitRoom());Check(late.State.Map==24&&progress==JsonSerializer.Serialize(new{late.State.NamekField,late.State.ChaseField,late.State.LateFriezaField,late.State.StoryFlags,late.State.Party,late.State.StoredParty}),"Real retained late-Namek merchant visit preserves field records,quest/party/chase ancestry and correct room return");
        File.WriteAllText(PcCapturePaths.State(content,output,"shop-namek-outcome"),late.Save());
        var fieldMetadata=JsonSerializer.Serialize(new{late.State.NamekField,late.State.ChaseField,late.State.LateFriezaField});var healer=data.Rooms.First(r=>r.ExteriorMap==24&&PcFieldTravelRules.HealerRoom(r.Map));var healerObject=data.Map(24).Objects.Single(o=>o.Id==healer.Door);late.State.X=healerObject.X;late.State.Y=healerObject.Y+16;late.State.Facing=1;late.State.Flying=false;late.State.Inventory.Add(new(22,64));Step(late,x=>x.EnterRoom(healer.Door));Step(late,x=>x.UseFieldUtility(x.State.Inventory.Count-1));var escapeTicks=0;while(late.StoryNeedsTicks){Check(++escapeTicks<1000,"Late-Namek room Escape terminates");Step(late,x=>x.TickStory());}Check(late.State.Map==24&&fieldMetadata==JsonSerializer.Serialize(new{late.State.NamekField,late.State.ChaseField,late.State.LateFriezaField}),"Escape from a healing room retains the effective same-field Namek records");File.WriteAllText(PcCapturePaths.State(content,output,"shop-namek-room-escape"),late.Save());
        return [$"Independent merchants: all34 stock records/{rows} rows match original data,{owners} mapped NPC shop/farewell/exit paths,{trades} source-matched native trades,{guards} atomic/save guards and{futures} exact saved futures. Balance/menu events,buy/sell prices/attributes,capacity/funds/protection,999 cap,cursors,old blocked-save resume and retained late-Namek field records pass. Special door9 scene usage,full timing/audio/physical UI and earned campaign acceptance remain unproven."];
    }
}
