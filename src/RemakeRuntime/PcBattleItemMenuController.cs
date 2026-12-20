namespace DbzLotss.RemakeRuntime;

public enum PcBattleItemMenuPage { List, Detail, Target, Drop, Wish, WishTarget }
public sealed record PcBattleItemMenuView(PcBattleItemMenuPage Page, int Item, int Cursor,
    int Target, int[] Targets, bool EnemyTargets, bool HandTargets, byte UsedWishes)
{
    public int? RefusalTemplate { get; init; }
}

// Unsaved source menu selection. Every confirmed operation goes through the
// existing session transaction; cancelling never reconstructs combat state.
public sealed class PcBattleItemMenuController
{
    private readonly PcSession game;
    private PcInventoryDropChoice? drop;
    private int item;
    private int cursor;
    private int target;
    private int[] targets = [];
    private int? refusalTemplate;
    public bool Active { get; private set; } = true;
    public bool OrdersInvalidated { get; private set; }
    public PcBattleItemMenuPage Page { get; private set; }
    public PcBattleItemMenuView View => new(Page, item, cursor, target, targets.ToArray(),
        game.BattleItemTargetsEnemies(item), game.ItemTargetsHand(item),
        (uint)item < game.State.Inventory.Count ? game.State.Inventory[item].Porunga?.UsedWishes ?? 0 : (byte)0) { RefusalTemplate = refusalTemplate };

    public PcBattleItemMenuController(PcSession game, int selectedItem = 0, bool resetClock = true)
    {
        if (!game.CanOpenBattleItems) throw new InvalidOperationException("Battle items are unavailable.");
        this.game = game;
        item = Math.Clamp(selectedItem, 0, Math.Max(0, game.State.Inventory.Count - 1));
        cursor = item;
        if(resetClock)game.BeginBattleMenuClock();
    }

    public void Update(PcFieldMenuInput input)
    {
        if (!Active) return;
        var before = Page;
        UpdateCore(input);
        if (Active && Page != before) game.BeginBattleMenuClock();
    }

    private void UpdateCore(PcFieldMenuInput input)
    {
        if (!game.CanOpenBattleItems) { Active = false; return; }
        if (refusalTemplate is not null)
        {
            if (input.Confirm || input.Cancel) refusalTemplate = null;
            return;
        }
        if (input.Cancel)
        {
            if (Page == PcBattleItemMenuPage.List) { Active = false; return; }
            if (drop is not null) game.ConfirmInventoryDrop(drop, false);
            drop = null;
            Page = Page switch { PcBattleItemMenuPage.WishTarget => PcBattleItemMenuPage.Wish,
                PcBattleItemMenuPage.Drop => PcBattleItemMenuPage.Detail, _ => PcBattleItemMenuPage.List };
            cursor = Page == PcBattleItemMenuPage.List ? item : Page == PcBattleItemMenuPage.Detail ? 1 : (int)PcPorungaWish.Level;
            return;
        }
        var count = Page switch
        {
            PcBattleItemMenuPage.List => game.State.Inventory.Count,
            PcBattleItemMenuPage.Target or PcBattleItemMenuPage.WishTarget => targets.Length,
            PcBattleItemMenuPage.Wish => game.AvailablePorungaWishes(item).Count,
            _ => 2
        };
        if (count == 0) { if (Page == PcBattleItemMenuPage.List && input.Confirm) Active = false; return; }
        var direction = input.Down || input.Right ? 1 : input.Up || input.Left ? -1 : 0;
        if (Page == PcBattleItemMenuPage.Wish)
        {
            var wishes = game.AvailablePorungaWishes(item);
            var at = wishes.ToList().IndexOf((PcPorungaWish)cursor);
            if (at < 0) at = 0;
            if (direction != 0) at = (at + direction + wishes.Count) % wishes.Count;
            cursor = (int)wishes[at];
        }
        else if (direction != 0) cursor = (cursor + direction + count) % count;
        if (Page == PcBattleItemMenuPage.List) item = cursor;
        if (Page is PcBattleItemMenuPage.Target or PcBattleItemMenuPage.WishTarget) target = targets[cursor];
        if (!input.Confirm) return;
        switch (Page)
        {
            case PcBattleItemMenuPage.List:
                Page = PcBattleItemMenuPage.Detail; cursor = 0;
                break;
            case PcBattleItemMenuPage.Detail:
                if (cursor == 1)
                {
                    if (!game.CanDropInventoryItem(item)) { Refuse(0x33); return; }
                    drop = game.PrepareInventoryDrop(item);
                    Page = PcBattleItemMenuPage.Drop; cursor = 0;
                    break;
                }
                if (game.CanUsePorunga(item))
                { Page = PcBattleItemMenuPage.Wish; cursor = FirstWish(); break; }
                targets = game.BattleItemSelectionTargets(item).ToArray();
                if (targets.Length != 0)
                { Page = PcBattleItemMenuPage.Target; cursor = 0; target = targets[0]; break; }
                if (game.CanUseShenron(item) || game.CanUseLaunchAlternate(item) || game.CanUseVegetaSupport(item) ||
                    game.CanUseMoon(item) || game.CanUseGohanSupport(item) || game.CanUseOolong(item) || game.CanUseCardUtility(item) || game.CanUseBattleScouter(item))
                    Use(-1);
                else Refuse(0x32);
                break;
            case PcBattleItemMenuPage.Target:
                if (!game.BattleItemTargets(item).Contains(targets[cursor]))
                {
                    var id = game.State.Inventory[item].Id;
                    // Captured10..12 share the ordinary34 refusal. Card28 keeps
                    // its safe refusal until its original message is qualified.
                    if (id is >= 0 and <= 4 or 8 or >= 10 and <= 12) Refuse(0x34);
                    // 01:B0A0/window2C prints the selected roster name + Again?.
                    if (id is 5 or 6) Refuse(0x2C);
                    break;
                }
                Use(targets[cursor]);
                break;
            case PcBattleItemMenuPage.Drop:
                var dropped = game.ConfirmInventoryDrop(drop!, cursor == 0); drop = null;
                if (!dropped) { Page = PcBattleItemMenuPage.Detail; cursor = 1; break; }
                if (game.State.Inventory.Count == 0) { Active = false; break; }
                item = Math.Clamp(item, 0, game.State.Inventory.Count - 1);
                Page = PcBattleItemMenuPage.List; cursor = item;
                break;
            case PcBattleItemMenuPage.Wish:
                if (cursor == (int)PcPorungaWish.Level)
                {
                    targets = game.PorungaLevelTargets(item).ToArray();
                    if (targets.Length == 0) return;
                    Page = PcBattleItemMenuPage.WishTarget; cursor = 0; target = targets[0];
                }
                else Wish((PcPorungaWish)cursor, -1);
                break;
            case PcBattleItemMenuPage.WishTarget:
                Wish(PcPorungaWish.Level, targets[cursor]);
                break;
        }
    }

    private void Refuse(int template)
    {
        // Older packages keep safe refusal without substituting desktop text.
        if (PcFieldMenuRenderer.RefusalAvailable(game, template)) refusalTemplate = template;
    }

    public void ResumePorungaWishes()
    {
        if(!game.CanUsePorunga(item))throw new InvalidOperationException("No remaining Porunga wishes.");
        Page=PcBattleItemMenuPage.Wish;cursor=FirstWish();
    }

    private int FirstWish() => (int)game.AvailablePorungaWishes(item).FirstOrDefault();
    private void Wish(PcPorungaWish wish, int selected)
    {
        var keepOpen = game.AvailablePorungaWishes(item).Count > 1;
        if(wish==PcPorungaWish.Hand&&game.CanPresentHandChange(item,-1,porungaWish:true))
        {game.BeginHandChange(item,-1,porungaWish:true);OrdersInvalidated=true;Active=false;return;}
        game.UsePorunga(item, wish, selected);
        OrdersInvalidated = true;
        if (keepOpen && game.CanUsePorunga(item)) { Page = PcBattleItemMenuPage.Wish; cursor = FirstWish(); }
        else Active = false;
    }
    private void Use(int selected)
    {
        var id = game.State.Inventory[item].Id;
        if(game.CanPresentHandChange(item,selected))game.BeginHandChange(item,selected);
        else if(game.CanPresentBattleRecovery(item))game.BeginBattleRecovery(item,selected);
        else if(game.CanPresentItemActivation(item))game.BeginItemActivation(item);
        else game.UseBattleItem(item, selected);
        OrdersInvalidated = id is 13 or 25 || PcSession.SupportedHandItem(id);
        Active = false;
    }
}
