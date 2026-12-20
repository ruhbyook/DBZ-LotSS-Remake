using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcShopDialog : StudioForm
{
    internal sealed record Target(string Label,int? Door,string? Event,PcModShopRow[] Stock)
    {
        public bool New => Door == null && Event == null;
    }

    private readonly Target[] targets, templates;
    private readonly PcGameData data;
    private readonly StudioPicker shop = Pick(300), source = Pick(240), card = Pick(180);
    private readonly ListBox stock = Choices();
    private readonly NumericUpDown buy = Number(0,999,0), sell = Number(0,999,0);
    private readonly Label info = Note("");
    private readonly Button apply, add, remove, up, down, restore, buyView, sellView;
    private readonly Panel preview = new() { BackColor = Ink };
    private readonly List<PcModShopRow> rows = [];
    private readonly PcItemDefinition[] items;
    private readonly PcSession sample;
    private readonly byte[] field;
    private Bitmap? picture;
    private bool syncing, selling;
    private int selected;
    internal Target Current => targets[selected];
    internal PcModShopRow[] Result => rows.ToArray();
    internal bool Reset { get; private set; }

    internal PcShopDialog(PcContent content,PcModStory story,int? door,string? merchant,bool create)
    {
        data = PcModCard.Catalog(content.CampaignData,story.Cards);
        Text = "Shops";
        Font = Body; BackColor = StudioUi.Panel; ForeColor = TextColor;
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new(952,566);
        Target Campaign(int id)
        {
            var room = data.Rooms.SingleOrDefault(r => r.Door == id);
            if (room == null) return new($"Door {id}   /   Unused inventory",id,null,PcModShopRow.Original(data,id));
            var custom = story.Shops?.GetValueOrDefault(id);
            return new($"Door {id}   /   Campaign {room.ExteriorMap}   ({room.ReturnX}, {room.ReturnY})" +
                (custom != null ? "   *" : ""),id,null,custom ?? PcModShopRow.Original(data,id));
        }
        templates = [new("New merchant on this map",null,null,[]),
            ..story.Field.Where(e => e.Shop != null).Select(e => new Target(
                $"{e.Id}   /   {e.Location ?? "Campaign "+e.Map}   ({e.X}, {e.Y})",null,e.Id,e.Shop!)),
            ..PcShopCatalog.Doors.Select(Campaign)];
        targets = templates.Where(t => t.Door == null || data.Rooms.Any(r => r.Door == t.Door)).ToArray();
        items = data.Items.Where(i => PcModDropRule.CanDrop(i.Id)).OrderBy(i => i.Name).ToArray();
        // Keep the preview independent of the player's party, wallet and save.
        sample = PcSession.ShopPreview(content,data);
        var room = data.Rooms.Single(r => r.Door == 7);
        sample.State.Map = room.Map; sample.State.RoomDoor = room.Door;
        sample.State.X = room.SpawnX; sample.State.Y = room.SpawnY;
        sample.State.Facing = 1; sample.State.Zeni = 500;
        field = PcFieldRenderer.Render(sample,256,239);

        void Put(Control c,int x,int y,int w,int h = 30)
        {
            c.Dock = DockStyle.None; c.AutoSize = false; c.SetBounds(x,y,w,h); Controls.Add(c);
        }
        Put(Heading("Shop"),14,12,400);
        shop.Items.AddRange(targets.Select(t => t.Label).ToArray());
        shop.DropDownWidth = 475;
        Put(shop,14,49,288,27);
        Put(Tool("+ New",() => shop.SelectedIndex=0,Blue),310,48,104);
        source.Items.Add("Copy inventory from...");
        source.Items.AddRange(templates.Skip(1).Select(t => t.Label).ToArray());
        source.DropDownWidth = 475; source.SelectedIndex=0;
        Put(source,14,84,288,27);
        restore = Tool("Restore",RestoreStock);
        Put(restore,310,83,104);
        Put(Heading("Inventory"),14,121,234);
        Put(Heading("Buy"),248,121,78);
        Put(Heading("Sell"),326,121,88);
        stock.BackColor = Ink; stock.ItemHeight = S(25);
        stock.DrawItem += (_,e) =>
        {
            if ((uint)e.Index >= rows.Count) return;
            var row = rows[e.Index];
            using var brush = new SolidBrush((e.State & DrawItemState.Selected)!=0 ? Blue : Ink);
            e.Graphics.FillRectangle(brush,e.Bounds);
            void Cell(string text,int x) => TextRenderer.DrawText(e.Graphics,text,Body,new Point(S(x),e.Bounds.Y+S(3)),TextColor);
            Cell($"{e.Index+1:00}    {NameOf(row.Item)}    #{row.Item}",10);
            Cell(row.Buy.ToString(),244); Cell(row.Sell.ToString(),322);
        };
        Put(stock,14,151,400,198);
        Put(up=Tool("Up",() => MoveRow(-1)),14,355,63);
        Put(down=Tool("Down",() => MoveRow(1)),82,355,67);
        Put(remove=Tool("Remove",RemoveRow),154,355,87);
        Put(add=Tool("+ Card",AddRow,Blue),309,355,105);
        Put(Note("Item card"),14,397,212,21);
        Put(Note("Buy price"),248,397,76,21);
        Put(Note("Sell price"),331,397,82,21);
        card.Items.AddRange(items.Select(i => $"{NameOf(i.Id)}   #{i.Id}").ToArray());
        Put(card,14,420,223,27); Put(buy,248,420,74,27); Put(sell,331,420,83,27);
        Put(info,16,460,394,55);
        Put(Heading("Shop preview    /    Sample room"),426,12,362);
        Put(buyView=Tool("Buy",() => ShowMode(false)),788,12,73);
        Put(sellView=Tool("Sell",() => ShowMode(true)),866,12,72);
        Put(preview,426,49,512,478);
        preview.Paint += (_,e) =>
        {
            if (picture == null)
            {
                TextRenderer.DrawText(e.Graphics,"Add a card or copy a shop to preview it.",Body,preview.ClientRectangle,
                    Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                return;
            }
            Pixels(e.Graphics);
            e.Graphics.DrawImage(picture,preview.ClientRectangle);
        };
        Put(Note("Sell preview uses a sample bag with one of each stocked card."),428,535,506,24);
        var cancel = Tool("Cancel",() => DialogResult = DialogResult.Cancel);
        apply = Tool("Apply changes",() => DialogResult = DialogResult.OK,Blue);
        Put(cancel,14,518,100,34); Put(apply,122,518,292,34);
        CancelButton = cancel;
        shop.SelectedIndexChanged += (_,_) =>
        {
            if (syncing || shop.SelectedIndex < 0 || shop.SelectedIndex == selected) return;
            if (!rows.SequenceEqual(Current.Stock) && MessageBox.Show(this,"Discard your changes to this shop?",
                "Switch shop",MessageBoxButtons.OKCancel) != DialogResult.OK)
            {
                syncing = true; shop.SelectedIndex = selected; syncing = false;
                return;
            }
            LoadShop(shop.SelectedIndex);
        };
        source.SelectionChangeCommitted += (_,_) =>
        {
            if (source.SelectedIndex > 0) CopyFrom(source.SelectedIndex);
            source.SelectedIndex = 0;
        };
        stock.SelectedIndexChanged += (_,_) => { if (!syncing) LoadRow(); };
        card.SelectedIndexChanged += (_,_) => ChangeRow(true);
        buy.ValueChanged += (_,_) => ChangeRow(false);
        sell.ValueChanged += (_,_) => ChangeRow(false);
        int target = create ? 0 : Array.FindIndex(targets,t => merchant != null ? t.Event==merchant : t.Door==(door ?? 7));
        LoadShop(target < 0 ? 0 : target);
    }

    private string NameOf(int id) => id switch
    {
        5 => "Kaio", 18 => "Yajirobe", 20 => "Moon",
        _ => data.Items.First(i => i.Id == id).Name
    };

    private void LoadShop(int index)
    {
        selected=index;
        syncing=true; shop.SelectedIndex=index; syncing=false;
        restore.Text = Current.Door != null ? "Restore" : Current.New ? "Clear" : "Revert";
        SetRows(Current.Stock);
    }

    private void SetRows(PcModShopRow[] value)
    {
        rows.Clear(); rows.AddRange(value);
        Reset=false;
        Reload(0);
    }

    private void CopyFrom(int index) => SetRows(templates[index].Stock);

    private void RestoreStock()
    {
        SetRows(Current.Door is int door ? PcModShopRow.Original(data,door) : Current.Stock);
        Reset = Current.Door != null;
        if (Reset) info.Text = "Original inventory and prices restored. Apply to remove this override.";
    }

    private void Reload(int index)
    {
        syncing=true;
        stock.Items.Clear();
        for (int i=0;i<rows.Count;i++) stock.Items.Add(i);
        stock.SelectedIndex = Math.Min(index,rows.Count-1);
        syncing=false;
        LoadRow();
    }

    private void LoadRow()
    {
        syncing=true;
        int n=stock.SelectedIndex;
        var row = n<0 ? null : rows[n];
        card.SelectedIndex = row==null ? -1 : Array.FindIndex(items,i => i.Id==row.Item);
        buy.Value=row?.Buy ?? 0; sell.Value=row?.Sell ?? 0;
        up.Enabled=n>0; down.Enabled=n>=0 && n+1<rows.Count;
        add.Enabled=rows.Count<PcModShopRow.Limit;
        card.Enabled=buy.Enabled=sell.Enabled=remove.Enabled=n>=0;
        syncing=false;
        ShowMode(selling);
    }

    private void MoveRow(int delta)
    {
        int n=stock.SelectedIndex, to=n+delta;
        (rows[n],rows[to])=(rows[to],rows[n]);
        Reset=false; Reload(to);
    }

    private void RemoveRow()
    {
        int n=stock.SelectedIndex;
        rows.RemoveAt(n); Reset=false; Reload(n);
    }

    private void AddRow()
    {
        var item = items.First(i => rows.All(r => r.Item!=i.Id));
        rows.Add(new(item.Id,item.Price,item.Price));
        Reset=false; Reload(rows.Count-1);
        card.Focus();
    }

    private void ChangeRow(bool newCard)
    {
        if (syncing || stock.SelectedIndex<0 || card.SelectedIndex<0) return;
        var item=items[card.SelectedIndex];
        if (newCard)
        {
            if (rows[stock.SelectedIndex].Item==item.Id) return;
            if (rows.Any(r => r.Item==item.Id))
            {
                LoadRow(); info.Text="That card is already in this shop."; info.ForeColor=Gold; return;
            }
            syncing=true; buy.Value=sell.Value=item.Price; syncing=false;
        }
        rows[stock.SelectedIndex]=new(item.Id,(int)buy.Value,(int)sell.Value);
        Reset=false; stock.Invalidate();
        ShowMode(!newCard && (sell.ContainsFocus || !buy.ContainsFocus && selling));
    }

    private void ShowMode(bool sellMode)
    {
        selling=sellMode;
        sellView.BackColor=selling ? Blue : Surface;
        buyView.BackColor=selling ? Surface : Blue;
        apply.Enabled=rows.Count>0;
        apply.Text=Current.New ? "Place merchant on map" : "Apply changes";
        bool profit=rows.Any(r => r.Sell>r.Buy);
        info.ForeColor=profit ? Gold : Muted;
        info.Text=rows.Count==0 ? "Start with + Card or copy an existing inventory." :
            profit ? "A card can be sold back for more than it costs." :
            "Prices are in Zeni (0 to 999). Unlisted cards keep their usual resale value.";
        picture?.Dispose(); picture=null;
        if (rows.Count>0 && stock.SelectedIndex>=0)
        {
            sample.State.Inventory = rows.Select(r => new PcInventoryItem(r.Item,0)).ToList();
            sample.State.Dialogue = new() { Script=27, Operation=2, Shop=new()
            {
                Door=7, Rows=Result, Mode=selling ? PcShopMode.Sell : PcShopMode.Buy, Cursor=stock.SelectedIndex
            }};
            picture=BitmapOf(PcFieldMenuRenderer.ComposeShop(sample,field,0),256,239);
        }
        preview.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) picture?.Dispose();
        base.Dispose(disposing);
    }
}
