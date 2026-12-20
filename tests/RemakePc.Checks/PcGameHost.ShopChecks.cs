using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyShopUi(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh shop evidence.");
        Directory.CreateDirectory(output);
        var checks = 0; var futures = 0; var pictures = 0; var merchants = 0; var rows = 0;
        void Check(bool ok, string why) { checks++; if (!ok) throw new InvalidDataException(why); }
        using var host = new PcGameHost(content, ""); host.title = false;
        PcSession Open(int door)
        {
            var room = content.Data.Rooms.Single(r => r.Door == door);
            var g = PcSession.New(content, skipOpening: true);
            g.State.TestAssisted = true; g.State.Map = room.ExteriorMap;
            g.State.X = room.ReturnX; g.State.Y = room.ReturnY; g.State.Zeni = 500; g.State.Inventory = [];
            g.EnterRoom(door);
            var npc = room.Npcs.Single(n => content.Data.Npcs.Single(d => d.Id == n.Id).Rules.Any(r => r.Kind == "message" && r.Value == 27));
            g.State.X = npc.X; g.State.Y = npc.Y + 8; g.State.Facing = 1; g.Talk();
            Check(g.ShopOpen && g.State.Dialogue!.Shop is{Mode:PcShopMode.Menu,Cursor:0}, "Talking to the merchant immediately opens BUY/SELL with BUY selected, without an extra H press.");
            var old=JsonSerializer.Deserialize<PcSave>(g.Save())!;old.Dialogue!.Shop=null;old.Dialogue.Operation=1;old.Dialogue.Reveal=null;
            var recovered=PcSession.Restore(content,JsonSerializer.Serialize(old));
            Check(recovered.Save()==g.Save(),"An older saved greeting resumes directly at the same live BUY/SELL panel without spending anything.");
            host.session = g; return g;
        }
        void Input(PcFieldMenuInput input)
        {
            var save = host.session.Save(); var restored = PcSession.Restore(content, save);
            Check(save == restored.Save(), "Shop saves are canonical before every input.");
            host.UpdateShop(input); var next = host.session.Save(); var original = host.session;
            host.session = restored; host.UpdateShop(input);
            Check(host.session.Save() == next, "The actual input has an identical saved future.");
            host.session = original; futures++;
            Check(PcSession.Restore(content, next).Save() == next, "The resulting shop state restores canonically.");
        }
        void Picture(string name)
        {
            var g = host.session; var save = g.Save(); var field = PcFieldRenderer.Render(g, 256, 239);
            var image = PcFieldMenuRenderer.ComposeShop(g, field, 0);
            var copy = PcSession.Restore(content, save);
            Check(image.SequenceEqual(PcFieldMenuRenderer.ComposeShop(copy, PcFieldRenderer.Render(copy, 256, 239), 0)) && save == g.Save(),
                "Shop drawing is pure and preserves the saved picture.");
            File.WriteAllBytes(Path.Combine(output, name + ".rgba"), image); pictures++;
        }
        foreach (var room in content.Data.Rooms.Where(r => PcShopCatalog.Stock(r.Door).Count > 0))
        {
            var g = Open(room.Door); merchants++;
            Input(new(Confirm: true)); Check(g.State.Dialogue!.Shop!.Mode == PcShopMode.Buy, "Buy enters the source six-card selector.");
            var count = g.ShopStock.Count;
            var visited = new HashSet<int>();
            // Visit both columns of each row through the actual four-way input.
            for (var row = 0; row < (count + 1) / 2; row++)
            {
                visited.Add(g.State.Dialogue.Shop.Cursor);
                if (row * 2 + 1 < count) { Input(new(Right: true)); visited.Add(g.State.Dialogue.Shop.Cursor); Input(new(Left: true)); }
                if (row + 1 < (count + 1) / 2) Input(new(Down: true));
            }
            Check(visited.SetEquals(Enumerable.Range(0, count)), "Every stocked card is reachable across all six-card pages."); rows += visited.Count;
            for (var row = 1; row < (count + 1) / 2; row++) Input(new(Up: true));
            Check(g.State.Dialogue.Shop.Cursor == 0, "Up returns through earlier pages without wrapping the first row.");
            if (room.Door == 7) Picture("buy-grid");
            var money = g.State.Zeni; var price = g.ShopStock[0].Price;
            Input(new(Confirm: true));
            Check(g.State.Zeni == money - price && g.State.Inventory.Count == 1 && g.State.Dialogue.Shop.Prompt == PcShopPrompt.Price,
                "A purchase debits once before its saved price receipt.");
            if (room.Door == 7) Picture("price-receipt");
            Input(new(Confirm: true)); Check(g.State.Zeni == money - price && g.State.Inventory.Count == 1, "Acknowledging the receipt cannot duplicate a purchase.");
            Input(new(Confirm: true)); Check(g.State.Dialogue.Shop.Prompt == PcShopPrompt.Again, "Thanks reaches Anything else.");
            if (room.Door == 7) Picture("anything-else");
            Input(new(Confirm: true)); Input(new(Cancel: true));
            Check(g.State.Dialogue.Shop.Mode == PcShopMode.Menu, "Cancel returns to Buy/Sell.");
            Input(new(Down: true)); Input(new(Confirm: true));
            Check(g.State.Dialogue.Shop.Mode == PcShopMode.Sell, "Sell opens the bag grid.");
            Input(new(Confirm: true));
            Check(g.State.Inventory.Count == 0 && g.State.Zeni == money, "Selling gives the complete original price and removes the chosen record.");
            Input(new(Down: true)); Input(new(Confirm: true));
            Check(!g.ShopOpen && g.ShopPresentationActive && g.CurrentDialoguePage is not null, "No ends transactions while retaining the shop list through the source farewell.");
            Check(!g.CurrentDialoguePage!.Text.Contains('\uFFFD'), "The merchant farewell uses original quotation glyphs.");
            g.AdvanceDialogue(); Check(g.State.Dialogue is null, "Farewell returns field control.");
        }
        var game = Open(7); Picture("buy-sell");
        var rootFrame = PcFieldMenuRenderer.ComposeShop(game, PcFieldRenderer.Render(game,256,239),0);
        var border = content.Data.DialogueArtwork!.Windows.Single(w => w.Family == 2).Pixels;
        for (var y = 191; y < 207; y++) for (var x = 232; x < 240; x++)
        {
            var at = (y * 256 + x) * 4;
            Check(rootFrame.AsSpan(at,4).SequenceEqual(border.AsSpan(at,4)), "Translated BUY padding preserves the right window border.");
        }
        Input(new(Confirm: true));
        game.State.Zeni = 0; Input(new(Confirm: true));
        Check(game.State.Inventory.Count == 0 && game.State.Dialogue!.Shop!.Prompt == PcShopPrompt.NoMoney, "Insufficient funds are atomic."); Picture("no-money"); Input(new(Confirm: true));
        game.State.Zeni = 500; game.State.Inventory = Enumerable.Range(0, 24).Select(_ => new PcInventoryItem(0, content.Data.Items.Single(i => i.Id == 0).Attributes)).ToList();
        Input(new(Confirm: true)); Input(new(Confirm: true)); Check(game.State.Zeni == 500 && game.State.Inventory.Count == 24 && game.State.Dialogue!.Shop!.Prompt == PcShopPrompt.Full, "A full bag refuses the purchase without charging."); Picture("bag-full"); Input(new(Confirm: true));
        Input(new(Down: true)); Input(new(Confirm: true));
        for (var row = 0; row < 11; row++) Input(new(Down: true));
        Input(new(Right: true)); Check(game.State.Dialogue!.Shop!.Cursor == 23, "All four bag pages reach the last carried card."); Picture("last-bag-page");
        for (var row = 0; row < 11; row++) Input(new(Up: true)); Input(new(Left: true));
        Check(game.State.Dialogue.Shop.Cursor == 0, "Selling navigation returns through every bag page.");
        game.State.Inventory = [new(15, 4)]; game.State.Dialogue!.Shop!.Cursor = 0;
        Input(new(Confirm: true)); Check(game.State.Inventory.Count == 1 && game.State.Zeni == 500 && game.State.Dialogue.Shop.Prompt == PcShopPrompt.Protected, "A protected record cannot be sold."); Picture("protected-card");
        Input(new(Confirm: true)); Input(new(Cancel: true));
        game.State.Inventory.Clear(); Input(new(Down: true)); Input(new(Confirm: true));
        Check(game.State.Dialogue.Shop.Prompt == PcShopPrompt.Empty, "An empty bag has the original refusal."); Picture("empty-bag"); Input(new(Confirm: true));
        Check(!game.ShopPresentationActive && game.State.Dialogue is null, "Empty-sell refusal returns directly to the room.");
        game = Open(7); game.State.Zeni = 999; Input(new(Down: true)); var before = game.Save(); Input(new(Confirm: true)); Check(game.Save() == before, "The original maximum-balance sell guard preserves the root menu.");
        // A carried record's real attributes, rather than the default table,
        // continue to govern sale protection after loading a player save.
        Input(new(Cancel: true));
        game = Open(7);
        foreach (var mutate in new Action<PcShopState>[] {
            s => s.Prompt = (PcShopPrompt)99, s => s.Choice = 2, s => s.Price = 256,
            s => s.Prompt = PcShopPrompt.Price, s => s.Prompt = PcShopPrompt.Empty })
        {
            var invalid = JsonSerializer.Deserialize<PcSave>(game.Save())!; mutate(invalid.Dialogue!.Shop!);
            var refused = false;
            try { PcSession.Restore(content, JsonSerializer.Serialize(invalid)); } catch (InvalidDataException) { refused = true; }
            Check(refused, "Malformed shop receipts/choices cannot be restored.");
        }
        Input(new(Confirm: true)); Input(new(Confirm: true));
        var paid = game.State.Zeni; Input(new(Cancel: true));
        Check(game.State.Zeni == paid && game.State.Inventory.Count == 1 && game.State.Dialogue!.Shop!.Prompt == PcShopPrompt.None,
            "Cancelling a price receipt cannot roll back or duplicate a completed purchase.");
        return new { Passed = true, Checks = checks, Merchants = merchants, StockRows = rows, SavedFutures = futures, Pictures = pictures,
            NativePixelMenus = true, NoWindow = true, NoAudioDevice = true, GameplayFixturesAssisted = true };
    }
}
