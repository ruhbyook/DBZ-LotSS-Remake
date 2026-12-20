using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcShopDialog
{
    internal void VerifyCatalog(string output,Action<bool,string> check)
    {
        void Prepare(Control c)
        {
            _ = c.Handle;
            foreach (Control child in c.Controls) Prepare(child);
            c.PerformLayout();
        }
        Prepare(this);
        check(targets.Count(t => t.Door != null)==33 && templates.Count(t => t.Door != null)==34,"Missing campaign shops.");
        CopyFrom(Array.FindIndex(templates,t => !targets.Contains(t)));
        check(rows.Count>0 && Current.Door==7,"Unused shop should only be a template.");
        foreach (var item in items)
        {
            check(data.BattleUi!.ItemLabels.ContainsKey(item.Id) &&
                data.FieldMenuArtwork!.BattleItems!.Items.ContainsKey(item.Id),"Missing artwork for card "+item.Id);
        }
        SetRows([]);
        for (int i=0;i<24;i++) AddRow();
        check(!add.Enabled && stock.SelectedIndex==23,"Invalid stock limit.");
        ShowMode(true);
        foreach (var target in targets.Where(t => t.Door != null))
        {
            LoadShop(Array.IndexOf(targets,target));
            check(rows.Count>0 && rows.All(r => items.Any(i => i.Id==r.Item)) &&
                rows.Select(r => r.Item).SequenceEqual(PcShopCatalog.Stock(target.Door!.Value)),
                "Missing shop card at "+target.Label);
            ShowMode(true);
        }
        LoadShop(Array.FindIndex(targets,t => t.Door==7));
        ShowMode(false);
        var original=Result;
        AddRow();
        var last=rows[^1];
        MoveRow(-1);
        check(rows[^2]==last,"Move card up failed.");
        MoveRow(1);
        card.SelectedIndex=Array.FindIndex(items,i => i.Id==rows[0].Item);
        check(rows[^1]==last,"Duplicate accepted.");
        RemoveRow();
        check(Result.SequenceEqual(original),"Remove card failed.");
        SetRows([new(2,38,12),new(4,999,0),new(1,0,0)]);
        buy.Value=368;
        sell.Value=19;
        check(rows[0]==new PcModShopRow(2,368,19),"Shop price controls failed.");
        using var pic = new Bitmap(Width,Height);
        DrawToBitmap(pic,new(Point.Empty,Size));
        pic.Save(Path.Combine(output,"shop.png"));
    }

    internal void VerifyCopy(Action<bool,string> check)
    {
        check(Current.New && !apply.Enabled,"Blank merchant was not blank.");
        CopyFrom(Array.FindIndex(templates,t => t.Door==7));
        check(rows[0].Buy==368 && apply.Enabled,"Copy missed campaign edits.");
        buy.Value=309;
        sell.Value=48;
        ShowMode(true);
    }

    internal void VerifyReset() => RestoreStock();
}

internal sealed partial class PcMapEditor
{
    internal void VerifyShops(string output,string path,Action<bool,string> check,Action<string> capture)
    {
        int initial=cursor;
        Navigate("Campaign 0");
        var town=PcModMap.Create("town",Field!,false,1032,1368);
        Commit(story with { Maps=[town] });
        RefreshMaps("Campaign 0");
        using (var dialog=new PcShopDialog(content,story,7,null,false))
        {
            dialog.VerifyCatalog(output,check);
            ApplyShop(dialog);
        }
        Undo(false);
        check(story.Shops==null,"Shop history did not undo.");
        Undo(true);
        using (var dialog=new PcShopDialog(content,story,7,null,false))
        {
            dialog.VerifyReset();
            ApplyShop(dialog);
            check(story.Shops==null,"Restore kept the override.");
            Undo(false);
        }
        using (var dialog=new PcShopDialog(content,story,null,null,true))
        {
            dialog.VerifyCopy(check);
            ApplyShop(dialog);
            PlaceMerchant(1032,1368);
            check(CurrentEvent?.Shop?[0].Buy==309 && story.Shops![7][0].Buy==368,"Merchant copy edited source.");
            Navigate("town");
            ApplyShop(dialog);
            PlaceMerchant(104,88);
            check(CurrentEvent?.Location=="town" && CurrentEvent.Shop!=null,"Missing town shop.");
            Navigate("@"+EventId);
            capture("shop-map");
            ReplaceEvent(CurrentEvent! with { X=120 });
            check(CurrentEvent!.X==120 && CurrentEvent.Shop![0].Buy==309,"Moving a shop lost its prices.");
            Undo(false);
            check(story.Field.Last().X==104,"Move undo failed.");
        }
        void Reject(int door,params PcModShopRow[] rows)
        {
            bool refused=false;
            try { library.SaveStory(root,file,story with { Shops=new() { [door]=rows } },validateOnly:true); }
            catch (InvalidDataException) { refused=true; }
            check(refused,"Invalid shop was allowed.");
        }
        Reject(7);
        Reject(7,new PcModShopRow(2,1000,0));
        Reject(7,new PcModShopRow(2,1,-1));
        Reject(7,new PcModShopRow(999,1,1));
        Reject(7,new PcModShopRow(2,1,1),new PcModShopRow(2,0,0));
        Reject(7,Enumerable.Range(0,25).Select(i => new PcModShopRow(i,0,0)).ToArray());
        Reject(999,new PcModShopRow(2,0,0));
        SaveChanges();
        var zip=Path.Combine(output,"shops.zip");
        library.Export(root,zip);
        var imported=new PcModLibrary(Path.Combine(output,"shop-import"),content.CampaignData);
        var installed=imported.DirectoryFor(imported.Install(zip));
        check(imported.Validate(installed).Revision==library.Validate(root).Revision,"Shop export changed the project.");
        using var test=Program.LoadGameContent(path);
        test.ApplyMod(installed,PcModTools.ReadPng);
        string receipt="";
        foreach (string where in new[]{"original","field","town"})
        {
            var game=PcSession.New(test,skipOpening:true);
            var s=game.State;
            s.TestAssisted=true; s.Inventory=[]; s.Zeni=500;
            if (where=="original")
            {
                var room=test.Data.Rooms.Single(r => r.Door==7);
                s.Map=room.ExteriorMap; s.X=room.ReturnX; s.Y=room.ReturnY;
                game.EnterRoom(7);
                var npc=room.Npcs.Single(n => test.Data.Npcs.Single(d => d.Id==n.Id).Rules.Any(r => r.Kind=="message" && r.Value==27));
                s.X=npc.X; s.Y=npc.Y+8;
            }
            else if (where=="town")
            {
                s.ModLocation=new("town",new(s.Map,s.X,s.Y,s.Facing));
                s.X=104; s.Y=104;
            }
            else { s.X=1032; s.Y=1384; }
            s.Facing=1; game.Talk();
            int buy=where=="original" ? 368 : 309, sell=where=="original" ? 19 : 48;
            check(game.ShopOpen && game.ShopStock.Count==3 && game.ShopStock[0].Price==buy,where+" merchant did not open.");
            game.ConfirmShop();
            var field=PcFieldRenderer.Render(game,256,239);
            var menu=PcFieldMenuRenderer.ComposeShop(game,field,0);
            var restored=PcSession.Restore(test,game.Save());
            check(menu.SequenceEqual(PcFieldMenuRenderer.ComposeShop(restored,PcFieldRenderer.Render(restored,256,239),0)),
                "Merchant picture changed on reload.");
            check(!game.CanBuyShopItem(1) && game.CanBuyShopItem(2),"Affordability incorrect.");
            s.Inventory=Enumerable.Repeat(new PcInventoryItem(1,0),24).ToList();
            check(!game.CanBuyShopItem(2),"Free card bypassed full inventory.");
            s.Inventory=[];
            game.ConfirmShop();
            check(s.Zeni==500-buy && s.Inventory.Single().Id==2 && game.ShopDialoguePage.Text.Contains(buy.ToString()),"Wrong purchase.");
            var saved=game.Save();
            if (where=="original") receipt=saved;
            game=PcSession.Restore(test,saved);
            check(game.Save()==saved,"Shop receipt changed on reload.");
            game.CancelShop(); game.CancelShop();
            game.ChooseShopMode(PcShopMode.Sell);
            check(game.ShopInventory.Single().Price==sell,"Wrong resale price.");
            game.State.Inventory.Add(new(0,4));
            check(!game.CanSellShopItem(1) && game.ShopInventory[1].Price==test.Data.Items.Single(i => i.Id==0).Price,
                "Unlisted or protected items changed.");
            game.State.Inventory.RemoveAt(1);
            game.ConfirmShop();
            game=PcSession.Restore(test,game.Save());
            check(game.State.Zeni==500-buy+sell && game.State.Inventory.Count==0,"Wrong sale.");
            game.CancelShop();
            game=PcSession.Restore(test,game.Save());
            check(!game.ShopOpen && game.ShopPresentationActive,"Missing farewell.");
            game.AdvanceDialogue();
            game.Talk();
            check(game.ShopOpen,"Cannot revisit "+where+" merchant.");
        }
        Commit(story with { Shops=null });
        SaveChanges();
        using (var edited=Program.LoadGameContent(path))
        {
            edited.ApplyMod(root,PcModTools.ReadPng);
            var game=PcSession.Restore(edited,receipt);
            check(game.ShopStock[0].Price==368 && game.State.Zeni==132,"Restoring stock changed an open receipt.");
        }
        while (cursor>initial) Undo(false);
        SaveChanges();
        Navigate("Campaign 0");
    }
}
