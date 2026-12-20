using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor : StudioPage
{
    private readonly string root, file;
    private readonly PcModLibrary library;
    private readonly PcContent content;
    private readonly PcModStoryBook sprites;
    private readonly PcModCharacter[] cast;
    private readonly PcModText[] sharedLines;
    private PcModStory story;
    private readonly List<PcModStory> history = [];
    private int cursor, saved, index = -1, zoom = 2, brush, hover = -1, previous = -1;
    private bool stroke, syncing;
    private readonly PcStudioLayout layout = PcStudioLayout.Current;
    private readonly StudioPicker maps = Pick(132), mode = Pick(105, "Select", "Paint", "Block", "Walkable", "Start", "Add event", "Move event", "House", "Tunnels", "Encounters", "Merchant", "Trainer"),
        scale = Pick(75, "100%", "150%", "200%", "250%", "300%", "400%");
    private readonly CheckBox grid = Toggle("Grid", false), walls = Toggle("Walls"), exits = Toggle("Exits");
    private readonly StudioCanvas canvas = new() { Dock = DockStyle.Fill, AutoScroll = true }, palette = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly Label title = Heading("Tile palette"), details = Heading("Map properties"), location = Note("");
    private readonly Button undo, redo;
    private readonly List<int> tiles = [];
    private int[] canonical = [];
    private Bitmap? sheet, terrain;
    private (PcModStory Story, string? Event, int Left, int Top, int Width, int Height)? cache;
    private int sourceId = -1;
    private readonly PcMap[] campaign;
    private readonly FlowLayoutPanel rail;
    private readonly Button settings, link;
    private readonly ToolStripItem addHouse;
    private PcMap? Field => index >= story.Maps.Length ? campaign[index - story.Maps.Length] : null;
    private PcModMap Area => story.Maps[index];
    private int Columns => Field is { } map ? map.Width / 16 : Area.Width;
    private int Rows => Field is { } map ? map.Height / 16 : Area.Height;
    private bool OnMap(PcModFieldEvent e) => Field is { } map ? e.Location == null && e.Map == map.Id && e.Door == Door : e.Location == Area.Id;
    // Zoom percentages are in 96-DPI pixels, so a tile stays the same size next to the interface.
    private int Unit => S(new[] { 16, 24, 32, 40, 48, 64 }[zoom]);
    internal override bool Dirty => cursor != saved;
    internal override bool CanUndo => cursor > 0;
    internal override bool CanRedo => cursor < history.Count - 1;

    internal PcMapEditor(string root, PcModLibrary library, PcModPackage plan, PcContent game)
    {
        this.library = library; this.root = root; content = game;
        sprites = plan.Story!;
        campaign = content.CampaignData.Maps.OrderBy(m => m.Id).ToArray();
        restoreNpc = Tool("Restore NPC", RestoreNpc);
        linkedScript = Tool("Open script", OpenLinkedScript);
        maps.DropDownWidth = 252;
        settings = Tool("Map settings", Settings);
        link = Tool("Link entrance", Link);
        BuildEncounterPanel();
        file = plan.Manifest.Story!;
        story = PcModFiles.Read<PcModStory>(root, file);
        sharedLines = PcModFiles.Read<PcModDialogue>(root, plan.Manifest.Dialogue).Replacements;
        cast = plan.Manifest.Characters is { } path ? PcModFiles.Read<PcModCharacter[]>(root, path) : [];
        history.Add(story);
        undo = Tool("Undo", () => Undo(false)); redo = Tool("Redo", () => Undo(true));
        zoom = PcStudioLayout.Clamp(layout.MapZoom, zoom, 0, scale.Items.Count - 1);
        eventHeight = layout.EventHeight is { } height ? Math.Clamp(height, 120, 600) : null;
        scale.SelectedIndex = zoom;
        location.Size = new(248, 56); location.AutoSize = false;
        var inspector = new Panel { Dock = DockStyle.Right, Width = PcStudioLayout.Clamp(layout.InspectorWidth, 264, 200, 520), BackColor = StudioUi.Panel, Padding = new(4, 0, 0, 0) };
        rooms.SelectionChangeCommitted += (_, _) => SelectRoom();
        residents.SelectionChangeCommitted += (_, _) =>
        {
            if (residents.SelectedIndex > 0) SelectNpc(PlacementList()[residents.SelectedIndex - 1], true);
        };
        houseList.DropDownWidth = 340;
        houseList.SelectionChangeCommitted += (_,_) => Guard(PickCampaignHouse);
        tunnelList.DropDownWidth = 390;
        tunnelList.SelectionChangeCommitted += (_,_) => Guard(PickTunnel);
        var props = Bar(rooms, residents, houseList, tunnelList, location);
        bool hideProperties=false;
        Button fold=null!;
        fold=Tool("Hide",()=>{
            hideProperties=!hideProperties;
            props.Visible=!hideProperties;
            fold.Text=hideProperties ? "Show" : "Hide";
        });
        fold.Dock=DockStyle.Right;
        details.Controls.Add(fold);
        props.Dock = DockStyle.Bottom; details.Dock = DockStyle.Bottom;
        // Long campaign property lists must leave room for at least one tile row.
        props.AutoScroll = true;
        // Allow for the vertical scrollbar without adding a horizontal one.
        foreach (Control row in props.Controls) row.Width = 222;
        location.Height = 62;
        props.WrapContents = false;
        props.FlowDirection = FlowDirection.TopDown;
        var actions = Bar(settings, link);
        actions.AutoSize = false;
        actions.Size = new(222, 40);
        actions.Margin = Padding.Empty;
        props.Controls.Add(actions);
        // Keep at least two rows of tiles above the properties.
        inspector.Resize += (_, _) =>
            props.MaximumSize = new(0, Math.Max(S(props, 70), inspector.ClientSize.Height - S(props, 176)));
        inspector.Controls.AddRange([palette, title, details, props]);
        rail = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            Width = 43,
            FlowDirection = FlowDirection.TopDown,
            BackColor = StudioUi.Panel,
            WrapContents = false,
            Padding = new(1, 3, 0, 0)
        };
        var tips = new ToolTip { InitialDelay = 200 };
        rail.Disposed += (_, _) => tips.Dispose();
        foreach (string symbol in new[] { "\uE8B0", "\uE790", "\uE72E", "\uE75C", "\uE7C1", "\uE8FA", "\uE7C2" })
        {
            int tool = rail.Controls.Count;
            var b = Tool("", () => mode.SelectedIndex = tool, tool == 0 ? Blue : Surface, symbol);
            b.AutoSize = false; b.Padding = Padding.Empty; b.Text = ""; b.Size = new(36, 28); b.MinimumSize = new(34, 28);
            b.AccessibleName = mode.Items[tool]?.ToString();
            tips.SetToolTip(b, b.AccessibleName);
            rail.Controls.Add(b);
        }
        mode.SelectedIndexChanged += (_, _) =>
        {
            for (int i = 0; i < RailModes; i++) rail.Controls[i].BackColor = i == mode.SelectedIndex ? Blue : Surface;
        };
        var central = new Panel { Dock = DockStyle.Fill, Padding = new(0, 0, 3, 0) };
        var more=MenuButton("Map tools",
            ("Houses and doors",()=>mode.SelectedIndex=7),
            ("Tunnels and exits",()=>mode.SelectedIndex=8),
            ("Random encounters",()=>mode.SelectedIndex=EncounterTool),
            ("Shops",()=>OpenShops()), ("Training",()=>EditTraining()),
            ("Tilesets",EditTiles), ("Music and sound",EditSound),
            ("Find an event",PickEvent),("Campaign settings",CampaignTools));
        var entries=more.ContextMenuStrip!.Items;
        addHouse=entries[0];addTunnel=entries[1];encounterButton=entries[2];
        var toolbar = Bar(maps,Tool("Add map",AddMap,Blue),more,mode,scale,grid,walls,exits,undo,redo);
        WireBrushes();
        foreach (var button in toolbar.Controls.OfType<Button>()) button.Padding = new(1,1,1,1);
        // Keep Undo and Redo together at the minimum Studio width.
        foreach (Control tool in toolbar.Controls)
            tool.Margin = new Padding(1, tool.Margin.Top, 1, tool.Margin.Bottom);
        // A short window wraps the map tools into a second column instead of clipping them.
        central.Resize += (_, _) =>
        {
            var first = rail.Controls[0];
            int rows = Math.Max(1, (central.ClientSize.Height - rail.Padding.Vertical - ShapeGap) / (first.Height + first.Margin.Vertical));
            int columns = (rail.Controls.Count + rows - 1) / rows;
            rail.Width = rail.Padding.Horizontal + columns * (first.Width + first.Margin.Horizontal) + 1;
        };
        rail.WrapContents = true;
        central.Controls.AddRange([canvas,rail]);
        encounterPanel.Visible = false;
        // Drag the inspector edge and the event panel top to share space.
        var side = new Splitter { Dock = DockStyle.Right, Width = 4, BackColor = Ink, MinSize = 200, MinExtra = 260 };
        var panel = ScriptBar();
        if (layout.StepsHidden) InvokeOnClick(toggleSteps, EventArgs.Empty);
        eventDivider.SplitterMoved += (_, _) =>
        {
            if (collapsed || !FullEventPanel) return;
            layout.EventHeight = eventHeight = PcStudioLayout.Logical(eventPanel.Height);
        };
        side.SplitterMoved += (_, _) => layout.InspectorWidth = PcStudioLayout.Logical(inspector.Width);
        Controls.AddRange([central, side, inspector, encounterPanel, eventDivider, panel, toolbar]);
        maps.SelectedIndexChanged += (_, _) => { if (!syncing) Guard(() => SelectMap(maps.SelectedIndex)); };
        mode.SelectedIndexChanged += (_, _) =>
        {
            bool encounters = mode.SelectedIndex == EncounterTool && encounterButton.Enabled;
            showingEncounters = encounters;
            eventPanel.Visible = !encounters;
            inspector.Visible = side.Visible = !encounters;
            SizeEventPanel();
            encounterPanel.Visible = encounters;
            if (encounters) RefreshZones();
            if (mode.SelectedIndex != 7) movingHouse = null;
            if (mode.SelectedIndex != MerchantTool) pendingStock=null;
            if (mode.SelectedIndex != 8) placing = null;
            if (mode.SelectedIndex is 7 or 8) exits.Checked = true;
            Hint(); canvas.Invalidate();
        };
        grid.CheckedChanged += (_, _) => canvas.Invalidate();
        walls.CheckedChanged += (_, _) => canvas.Invalidate();
        exits.CheckedChanged += (_, _) => { canvas.Invalidate(); Hint(); };
        encounterButton.ToolTipText="Design enemy groups and paint encounter zones.";
        addTunnel.ToolTipText="Click an exit to edit it or open ground to start a new tunnel.";
        addHouse.ToolTipText="Click open ground to add a house or an existing house to edit it.";
        tips.SetToolTip(exits, "Show buildings and travel points. Double-click in Select mode to follow a link.");
        scale.SelectedIndexChanged += (_, _) =>
        {
            if (index < 0) { zoom = scale.SelectedIndex; return; }
            int x = (canvas.ClientSize.Width / 2 - Origin.X) * 16 / Unit;
            int y = (canvas.ClientSize.Height / 2 - Origin.Y) * 16 / Unit;
            zoom = scale.SelectedIndex; layout.MapZoom = zoom; ResizeMap();
            if (zoomAnchor is { } anchor && canvas.IsHandleCreated)
            {
                canvas.PerformLayout();
                canvas.PanTo(new(anchor.X * Unit / 16 - anchor.At.X, anchor.Y * Unit / 16 - anchor.At.Y));
            }
            else CenterOn(x, y);
            zoomAnchor = null;
        };
        canvas.Paint += (_, e) => Draw(e.Graphics);
        // Painting changes the tile array after the undo snapshot notifies observers.
        canvas.MouseUp += (_, e) => { Guard(() => FinishShape(e)); if (stroke && e.Button == MouseButtons.Left) Notify(); };
        canvas.MouseDown += (_, e) => { draggingZone = false; stroke = false; previous = -1; ResetShape(); Guard(() => PaintAt(e)); };
        canvas.MouseDoubleClick += (_, e) =>
        {
            if (mode.SelectedIndex != 0 || e.Button != MouseButtons.Left) return;
            if (CurrentEvent?.Training!=null) Guard(()=>EditTraining());
            else if (CurrentEvent?.Shop != null || NativeShop) Guard(() => OpenShops());
            else if (SelectedNpc != null) Guard(() => EditNpc());
            else if (BuildingAt(CellAt(e.Location)) is { } building) Guard(() => OpenBuilding(building));
            else if (ExitAt(CellAt(e.Location)) is { } warp) Guard(() => FollowExit(warp));
        };
        canvas.MouseMove += (_, e) =>
        {
            int cell = CellAt(e.Location);
            if (cell != hover) { hover = cell; canvas.Invalidate(); Hint(); }
            if (e.Button == MouseButtons.Left && (mode.SelectedIndex is >= 1 and <= 3 || mode.SelectedIndex == EncounterTool && draggingZone)) Guard(() => PaintAt(e));
        };
        canvas.MouseLeave += (_, _) => { hover = -1; canvas.Invalidate(); };
        Size previousViewport = canvas.ClientSize;
        canvas.SizeChanged += (_, _) =>
        {
            var old = previousViewport;
            previousViewport = canvas.ClientSize;
            if (index < 0 || !canvas.Created || pendingFocus != null ||
                old.Width <= 0 || old.Height <= 0 || canvas.Width <= 0 || canvas.Height <= 0) return;
            // Keep the part being edited on screen when the inspector, event
            // panel or Studio itself changes size. Coalesce layout passes.
            var scroll = canvas.AutoScrollPosition;
            pendingFocus = new Point(
                (Math.Min(old.Width, Columns * Unit) / 2 - scroll.X) * 16 / Unit,
                (Math.Min(old.Height, Rows * Unit) / 2 - scroll.Y) * 16 / Unit);
        };
        canvas.Scroll += (_, _) => canvas.Invalidate();
        palette.Scroll += (_, _) => palette.Invalidate();
        palette.Paint += (_, e) => DrawPalette(e.Graphics);
        palette.MouseDown += (_, e) =>
        {
            int x = e.X - S(5), y = e.Y - palette.AutoScrollPosition.Y - S(5);
            if (x < 0 || x >= S(234) || y < 0) return;
            int n = y / S(39) * 6 + x / S(39);
            if (n >= tiles.Count) return;
            SetBrush(tiles[n]);
        };
        RefreshMaps(story.Maps.FirstOrDefault()?.Id);
        if (story.Maps.Length == 0 && story.Field.Length > 0) Navigate("@" + story.Field[0].Id);
    }
    internal event Action<PcModStory>? MapsChanged;
    private void RefreshMaps(string? current)
    {
        syncing = true;
        maps.Items.Clear(); maps.Items.AddRange(story.Maps.Select(m => m.Id).ToArray());
        maps.Items.AddRange(campaign.Select(m => "Campaign " + m.Id).ToArray());
        syncing = false;
        int n = maps.Items.IndexOf(current ?? "");
        if (n < 0 && maps.Items.Count > 0) n = 0;
        if (n < 0) SelectMap(-1); else maps.SelectedIndex = n;
        HistoryState();
    }
    private void SelectMap(int n)
    {
        index = n; cache = null; hover = -1; movingHouse = null; placing = null;
        if (n < 0) return;
        var field = Field;
        stroke = false; previous = -1;
        BuildPalette();
        brush = field == null ? Area.Tiles[0] : tiles[0];
        title.Text = $"Tile palette   /   {tiles.Count} tiles";
        link.Text = field == null ? "Link entrance" : "Map events";
        mode.SelectedIndex = 0;
        addHouse.Enabled = Outdoors;
        encounterButton.Enabled = field == null || field.Id < 48;
        RefreshTunnels();
        LoadRooms();
        RefreshHouses();
        EventId = story.Field.FirstOrDefault(OnMap)?.Id;
        ResizeMap(); ShowSteps(); Hint();
        if (field == null) CenterOn(Area.StartX, Area.StartY);
        else if (CurrentEvent is { } e) CenterOn(e.X, e.Y);
        else if (Room is { } room) CenterOn(room.SpawnX, room.SpawnY);
        else { var spawn = CampaignStart(field); CenterOn(spawn.X, spawn.Y); }
    }
    private Point? pendingFocus;
    private void CenterOn(int x, int y)
    {
        if (!canvas.IsHandleCreated) { pendingFocus = new(x, y); return; }
        pendingFocus = null;
        canvas.PerformLayout();
        canvas.PanTo(new Point(x * Unit / 16 - canvas.ClientSize.Width / 2, y * Unit / 16 - canvas.ClientSize.Height / 2));
    }
    private void ResizeMap()
    {
        canvas.AutoScrollMinSize = index < 0 ? Size.Empty : new(Columns * Unit, Rows * Unit);
        canvas.AutoScrollPosition = Point.Empty;
        canvas.Invalidate(); palette.Invalidate();
    }
    // A long map line wraps. Grow the box rather than hide the Start line.
    private void FitLocation()
    {
        bool fitted = Factor == 1f || S(location, 100) != 100;
        int width = fitted ? location.Width : S(location.Width);
        int needed = TextRenderer.MeasureText(location.Text, location.Font, new Size(width, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(4);
        location.Height = fitted ? Math.Max(S(62), needed) : Math.Max(62, (int)Math.Ceiling(needed / Factor));
    }
    private void Hint()
    {
        if (index < 0) { Status.Text = "Add a map, or choose a campaign event from the explorer."; location.Text = "No custom maps"; return; }
        if (Field is { } field)
        {
            var spawn = CampaignStart(field);
            location.Text = $"Campaign {field.Id}    /    {Columns} x {Rows} tiles\nStart    {spawn.X}, {spawn.Y} px\nChanges apply to this mod only.";
        }
        else
            location.Text = $"{Area.Id}    /    {Area.Width} x {Area.Height} tiles\n{(Area.Interior ? "Interior" : Area.Fly ? "Outdoor with flight" : "Outdoor")}    /    {(Area.Tileset==null ? "Source "+Area.Source : "Custom tiles")}\nStart    {Area.StartX}, {Area.StartY} px";
        FitLocation();
        addHouse.Enabled = Outdoors;
        string text = mode.SelectedIndex switch
        {
            TrainerTool => "Click open ground to place a trainer. Esc cancels.",
            MerchantTool => "Click open ground to place a merchant. Esc cancels.",
            EncounterTool => EncounterHint(),
            8 when placing != null => placing.Moving ? "Click the new position. Esc cancels." :
                $"From {placing.Source.From}   /   Click the landing tile on {maps.Text}. Esc cancels.",
            8 => addTunnel.Enabled ? "Click an exit to edit it or open ground to add a tunnel." : "Use Houses for campaign rooms.",
            7 when movingHouse != null => "Click open ground to move the house. Esc cancels.",
            7 => Outdoors ? "Click a house to edit or move it. Click open ground to add one." : "Choose an outdoor map to place houses.",
            0 when BuildingAt(hover) is { } b => $"Double-click to open {b.Label}." + (b.House != null && !b.Return ? " Use Houses to edit." : ""),
            0 when SelectedNpc != null => "Choose Edit NPC to change this character. Move event changes its position. Restore removes your changes.",
            0 when ExitAt(hover) is { } warp => $"Double-click to follow this exit to {warp.To}. Use Tunnels to edit.",
            0 => "Double-click a building or NPC. Turn on Exits to see destinations.",
            >= 1 and <= 3 => ShapeHint(),
            4 => "Click a walkable tile to move the player start.",
            5 => "Click a walkable tile to place a character or marker.",
            _ => "Click a new position for the selected event."
        };
        if (Field != null && mode.SelectedIndex is >= 1 and <= 3) text += " Shift+drag restores the original.";
        Status.Text = (hover >= 0 ? $"Tile {hover % Columns}, {hover / Columns}    /    " : "") + text;
    }

    private byte[]? customPalette;
    private void BuildPalette()
    {
        var source = Field ?? content.CampaignData.Map(Area.Source);
        var atlas=Field==null ? Area.Tileset : null;
        if (source.Id==sourceId && ReferenceEquals(customPalette,atlas)) return;
        customPalette=atlas;
        int cols = source.Width / 16, stride = source.Width / 8;
        var unique = new Dictionary<(int, int, int, int), int>();
        canonical = new int[atlas?.Length/1024 ?? cols * (source.Height / 16)];
        tiles.Clear();
        for (int i = 0; i < canonical.Length; i++)
        {
            if(atlas!=null) { canonical[i]=i;tiles.Add(i);continue; }
            int k = i / cols * stride * 2 + i % cols * 2;
            var t = source.Tiles;
            var key = (t[k], t[k + 1], t[k + stride], t[k + stride + 1]);
            if (unique.TryAdd(key, i)) tiles.Add(i);
            canonical[i] = unique[key];
        }
        int rows = (tiles.Count + 15) / 16;
        var sample = new PcModMap("palette", source.Id, source.Interior,
            tiles.Concat(new int[rows * 16 - tiles.Count]).ToArray(), []) { Width = 16, Height = rows, Tileset=atlas };
        sheet?.Dispose();
        sheet = BitmapOf(sample.Render(content, 256, rows * 16), 256, rows * 16);
        sourceId = source.Id;
        palette.AutoScrollPosition = Point.Empty;
        palette.AutoScrollMinSize = new(0, S(10) + (tiles.Count + 5) / 6 * S(39));
        title.Text = $"Tile palette   /   {tiles.Count} tiles";
    }
    private void DrawPalette(Graphics g)
    {
        if (sheet == null || index < 0) return;
        Pixels(g);
        using var active = new Pen(Cyan, S(3f));
        int cell = S(39), offset = palette.AutoScrollPosition.Y + S(5);
        for (int i = Math.Max(0, -offset / cell * 6); i < tiles.Count; i++)
        {
            int x = S(5) + i % 6 * cell, y = offset + i / 6 * cell;
            if (y >= palette.ClientSize.Height) break;
            g.DrawImage(sheet, new Rectangle(x + S(2), y + S(2), S(35), S(35)), new Rectangle(i % 16 * 16, i / 16 * 16, 16, 16), GraphicsUnit.Pixel);
            if (tiles[i] == canonical[brush]) g.DrawRectangle(active, x + S(1), y + S(1), S(36), S(36));
        }
    }
    private Point Origin => new(canvas.AutoScrollPosition.X + Math.Max(0, (canvas.ClientSize.Width - Columns * Unit) / 2),
        canvas.AutoScrollPosition.Y + Math.Max(0, (canvas.ClientSize.Height - Rows * Unit) / 2));
    private int CellAt(Point p)
    {
        if (index < 0) return -1;
        int x = p.X - Origin.X, y = p.Y - Origin.Y;
        return x < 0 || y < 0 || x >= Columns * Unit || y >= Rows * Unit ? -1 : y / Unit * Columns + x / Unit;
    }
    private void Draw(Graphics g)
    {
        if (index < 0)
        {
            TextRenderer.DrawText(g, "Add a map to start painting", Strong, canvas.ClientRectangle, Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return;
        }
        if (pendingFocus is { } target) CenterOn(target.X, target.Y);
        int u = Unit; var at = Origin;
        int x0 = Math.Max(0, -at.X / u), y0 = Math.Max(0, -at.Y / u);
        int cols = Math.Min(Columns - x0, canvas.ClientSize.Width / u + 2), rows = Math.Min(Rows - y0, canvas.ClientSize.Height / u + 2);
        if (cols <= 0 || rows <= 0) return;
        var preview = Field is { } source ? CampaignPreview(source) : null;
        var view = (story, EventId, x0, y0, cols, rows);
        if (terrain == null || cache != view)
        {
            var pixels = preview != null ? DrawCampaign(preview, x0 * 16, y0 * 16, cols * 16, rows * 16) :
                Area.Render(content, cols * 16, rows * 16, left: x0 * 16, top: y0 * 16);
            if (preview == null) tunnels.DrawProject(Area.Id,pixels,cols*16,rows*16,x0*16,y0*16);
            foreach (var h in ProjectHouses())
                PcModMap.Sprite(content, pixels, cols*16, rows*16, h.Image, h.X-x0*16, h.Y-y0*16);
            foreach (var npc in PlacementList().Where(n => !n.Removed))
            {
                string? art = NpcImage(npc);
                if (art != null && npc.X >= x0 * 16 - 64 && npc.Y >= y0 * 16 - 64 &&
                    npc.X < (x0 + cols) * 16 + 64 && npc.Y < (y0 + rows) * 16 + 64)
                    PcModMap.Sprite(content, pixels, cols * 16, rows * 16, art, npc.X - x0 * 16, npc.Y - y0 * 16);
            }
            foreach (var ev in story.Field.Where(OnMap).OrderBy(e => e.Id == EventId))
                PcModMap.Sprite(content, pixels, cols * 16, rows * 16, ev.Image, ev.X - x0 * 16, ev.Y - y0 * 16, sprites: sprites);
            terrain?.Dispose();
            terrain = BitmapOf(pixels, cols * 16, rows * 16);
            cache = view;
        }
        Pixels(g);
        g.DrawImage(terrain, new Rectangle(at.X + u * x0, at.Y + u * y0, cols * u, rows * u));
        if (mode.SelectedIndex == EncounterTool && encounterButton.Enabled) DrawZones(g,at,u,x0,y0,cols,rows);
        using var red = new SolidBrush(Color.FromArgb(141, 222, 39, 50));
        using var edge = new Pen(Color.FromArgb(52, 0, 0, 0));
        using var start = new Pen(Color.DeepSkyBlue, S(3f));
        using var selected = new Pen(Gold, S(3f));
        using var focus = new Pen(Color.White, S(2f));
        for (int y = y0; y < y0 + rows; y++) for (int x = x0; x < x0 + cols; x++)
            {
                var r = new Rectangle(at.X + x * u, at.Y + y * u, u, u);
                int k = y * Columns + x;
                if (walls.Checked)
                {
                    if (preview != null)
                    {
                        for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                            if (!PcFieldTerrain.AllowsTerrain(preview, x * 16 + dx * 8 + 4, y * 16 + dy * 8 + 4, false, 0))
                                g.FillRectangle(red, r.X + dx * u / 2, r.Y + dy * u / 2, u / 2, u / 2);
                    }
                    else if (Area.Blocked[k]) g.FillRectangle(red, r);
                }
                if (grid.Checked) g.DrawRectangle(edge, r);
                if (hover == k) g.DrawRectangle(focus, r);
            }
        DrawBrushes(g, at, u);
        void Mark(int x, int y, Pen pen, string text, bool below = false)
        {
            int px = at.X + x * u / 16, py = at.Y + y * u / 16;
            g.DrawRectangle(pen, px - u / 2, py - u / 2, u, u);
            int labelY = below ? py + u / 2 + S(2) : py - u / 2 - S(16);
            TextRenderer.DrawText(g, text, Small, new Point(px - u / 2, labelY), Color.White, Ink);
        }
        if (Field == null) Mark(Area.StartX, Area.StartY, start, "Start");
        else if (Patch?.Start != null || mode.SelectedIndex == 4)
        {
            var spawn = CampaignStart(Field);
            Mark(spawn.X, spawn.Y, start, "Start");
        }
        if (exits.Checked)
            foreach (var t in tunnels.On(maps.Text))
                Mark(t.From.X,t.From.Y,selected,"To " + t.To.Map.Replace("Campaign ","map "),below:t.From.Y < Rows*16-24);
        if (placing != null && hover >= 0)
            Mark(hover%Columns*16+8,hover/Columns*16+8,start,placing.Moving ? "Move here" : "Land here");
        if (exits.Checked)
            foreach (var group in Buildings().GroupBy(b => (b.X / 16, b.Y / 16)))
            {
                var door = group.First();
                Mark(door.X, door.Y, selected, group.Count() > 1 ? $"{group.Count()} doors" : door.Label, below: !door.Return);
            }
        if (movingHouse != null && hover >= 0)
            Mark(hover%Columns*16+8,hover/Columns*16+8,start,"Move here");
        using var npcPen = new Pen(Cyan, S(2f));
        foreach (var npc in PlacementList())
        {
            bool active = EventId == "#" + npc.Key;
            if (npc.Removed && !active) continue;
            if (active && (npc.PatrolX != 0 || npc.PatrolY != 0))
                g.DrawLine(selected, at.X + npc.X * u / 16, at.Y + npc.Y * u / 16,
                    at.X + (npc.X + npc.PatrolX) * u / 16, at.Y + (npc.Y + npc.PatrolY) * u / 16);
            Mark(npc.X, npc.Y, active ? selected : npcPen, npc.Removed ? "Removed" : $"NPC {npc.Npc}");
        }
        foreach (var ev in story.Field.Where(OnMap).OrderBy(e => e.Id == EventId)) Mark(ev.X, ev.Y, ev.Id == EventId ? selected : focus, ev.Id);
    }

    // Draw the visible terrain first, then the original scenery and project events.
    private byte[] DrawCampaign(PcMap map, int left, int top, int width, int height)
    {
        var pixels = PcFieldRenderer.RenderMap(content, map, left, top, width, height);
        DrawEntrances(map, pixels, left, top, width, height);
        foreach (var obj in map.Objects)
        {
            if (obj.ConsumedFlag != null || string.IsNullOrEmpty(obj.Image) ||
                obj.X < left - 128 || obj.X > left + width + 128 || obj.Y < top - 128 || obj.Y > top + height + 128) continue;
            if (content.Data.Images.Any(i => i.Id == obj.Image))
                PcModMap.Sprite(content, pixels, width, height, obj.Image, obj.X - left, obj.Y - top);
        }
        return pixels;
    }
    private void SetBrush(int value)
    {
        brush = value; stamp = null; mode.SelectedIndex = 1; palette.Invalidate();
        title.Text = "Tile palette   /   Brush " + value;
        Hint();
    }
    private void PaintAt(MouseEventArgs e)
    {
        int cell = CellAt(e.Location);
        if (cell < 0 || cell == previous || e.Button == MouseButtons.Middle) return;
        previous = cell;
        if (mode.SelectedIndex == EncounterTool) { PaintZone(cell,e.Button,(ModifierKeys & Keys.Shift) != 0); return; }
        if (e.Button == MouseButtons.Right) { if (copyFrom < 0) { SetBrush(TileAt(cell)); copyFrom = cell; } copyEnd = cell; canvas.Invalidate(); return; }
        if (e.Button != MouseButtons.Left) return;
        if (Painting && ApplyShape(cell)) { canvas.Invalidate(); return; }
        int x = cell % Columns * 16 + 8, y = cell / Columns * 16 + 8;
        if (mode.SelectedIndex == 8) { ClickTunnel(cell,x,y); return; }
        if (mode.SelectedIndex == 7)
        {
            if (!Outdoors) return;
            if (movingHouse is {} pending) SaveHouse(pending,pending with { X=x, Y=y, Removed=false },null);
            else if (BuildingAt(cell) is {} b)
            {
                if (ChooseBuilding(b)?.House is {} picked) EditHouse(x,y,picked);
            }
            else EditHouse(x,y,null);
            return;
        }
        if (Field is { } source && mode.SelectedIndex is >= 1 and <= 4)
        {
            PaintCampaign(source, cell, x, y);
            return;
        }
        var scene = story.Field.FirstOrDefault(s => OnMap(s) && s.X / 16 == x / 16 && s.Y / 16 == y / 16);
        var hit = PlacementList().Where(n => !n.Removed && Math.Abs(n.X - x) <= 12 && Math.Abs(n.Y - y) <= 12)
            .OrderBy(n => Math.Abs(n.X - x) + Math.Abs(n.Y - y)).FirstOrDefault();
        if (mode.SelectedIndex == 0 && hit != null && scene == null) { SelectNpc(hit, false); return; }
        if (mode.SelectedIndex == 6 && SelectedNpc is { } moving)
        {
            if (x + moving.PatrolX < 0 || y + moving.PatrolY < 0 || x + moving.PatrolX >= Columns * 16 || y + moving.PatrolY >= Rows * 16)
                throw new InvalidDataException("This move would put the end of the patrol outside the map.");
            if (scene != null || hit != null && hit.Key != moving.Key)
                throw new InvalidDataException("Choose a free spot for the NPC.");
            SaveNpc(moving with { X = x, Y = y });
            mode.SelectedIndex = 0;
            return;
        }
        if (Field is { } field && mode.SelectedIndex >= 5 &&
            (x >= field.Width - 8 || y >= field.Height - 8 || hit != null))
        {
            Status.Text = "Choose a spot inside the map and away from other characters.";
            return;
        }
        if (Field == null && mode.SelectedIndex >= 4 && (y >= Rows * 16 - 8 || Area.Blocked[cell] ||
            Area.Scenery.Any(o => Math.Abs(o.X - x) < o.HalfWidth && Math.Abs(o.Y - y) < o.HalfHeight)))
        {
            Status.Text = "Choose open ground, at least one tile above the bottom edge.";
            return;
        }
        switch (mode.SelectedIndex)
        {
            case 0:
                EventId = scene?.Id;
                ShowSteps(); canvas.Invalidate();
                return;
            case 1:
            case 2:
            case 3:
                PaintTile(cell, brush);
                break;
            case 4: SetArea(Area with { StartX = x, StartY = y }); Hint(); break;
            case TrainerTool:
            case MerchantTool:
                if (scene != null || hit != null || Field==null && Math.Abs(Area.StartX-x)<14 && Math.Abs(Area.StartY-y)<14)
                { Status.Text="Choose open ground away from the start and other characters."; return; }
                if(mode.SelectedIndex==TrainerTool) EditTraining(x,y); else PlaceMerchant(x,y);
                return;
            case 5:
            case 6:
                if (scene != null) throw new InvalidDataException("This tile already has an event.");
                if (mode.SelectedIndex == 5) EditEvent(true, x, y);
                else if (CurrentEvent is { } ev && OnMap(ev)) ReplaceEvent(ev with { X = x, Y = y });
                else throw new InvalidDataException("Select an event on this map first.");
                mode.SelectedIndex = 0; break;
        }
        canvas.Invalidate();
    }
    private void SetArea(PcModMap map)
    {
        var areas = story.Maps.ToArray(); areas[index] = map; Commit(story with { Maps = areas });
    }
    private void Commit(PcModStory next)
    {
        if (saved > cursor) saved = -1;
        history.RemoveRange(cursor + 1, history.Count - cursor - 1);
        history.Add(story = next); cursor++;
        if (history.Count > 48) { history.RemoveAt(0); cursor--; saved--; }
        HistoryState(); canvas.Invalidate();
    }
    private (int Maps,int Field,int Scripts) explorerCounts;
    private void HistoryState()
    {
        undo.Enabled = cursor > 0;
        redo.Enabled = cursor < history.Count - 1;
        var counts = (story.Maps.Length,story.Field.Length,story.Campaign.Length);
        if (explorerCounts != counts)
        {
            explorerCounts = counts;
            MapsChanged?.Invoke(story);
        }
        Notify();
    }
    internal override void Undo(bool forward)
    {
        int target = cursor + (forward ? 1 : -1);
        if ((uint)target >= history.Count) return;
        string? map = maps.Text, ev = EventId;
        int? door = Door;
        int tool = mode.SelectedIndex, oldBrush = brush, zone = BrushId, region = RegionId;
        var scroll = canvas.AutoScrollPosition;
        var paletteScroll = palette.AutoScrollPosition;
        story = history[cursor = target];
        RefreshMaps(map);
        if (map == maps.Text && door != Door) SetRoom(door);
        if (ev != null && ev.StartsWith('#') && PlacementList().FirstOrDefault(n => "#" + n.Key == ev) is { } npc)
            SelectNpc(npc, false);
        else if (ev != null && (ev == PcModStoryBook.Ending || story.Field.Any(x => x.Id == ev) || story.Campaign.Any(x => x.Id == ev))) Navigate("@" + ev);
        if (map == maps.Text)
        {
            mode.SelectedIndex = tool;
            if (tool == EncounterTool) RefreshZones(zone,region);
            if ((uint)oldBrush < canonical.Length) brush = oldBrush;
            canvas.PanTo(new(-scroll.X, -scroll.Y));
            palette.PanTo(new(-paletteScroll.X, -paletteScroll.Y));
        }
    }
    internal override void SaveChanges(bool validateOnly = false)
    {
        library.SaveStory(root, file, story, validateOnly);
        if (validateOnly) return;
        stroke = false; saved = cursor; HistoryState(); Status.Text = "Story saved. Press F5 to test.";
    }
    private void AddMap()
    {
        var start = content.Data.InitialSpawn;
        var name = Box(190, "area-" + (story.Maps.Length + 1));
        var sources = content.Data.Maps.Where(m => m.Width >= 16 && m.Height >= 16).OrderBy(m => m.Id).ToArray();
        var source = Pick(220, sources.Select(m => $"{m.Id}    {(m.Interior ? "Interior" : "Outdoor")}    {m.Width / 16} x {m.Height / 16} tiles").ToArray());
        var width = Number(16, 256, 16); var height = Number(15, 256, 15);
        var indoors = Toggle("Interior"); var fly = Toggle("Allow flight");
        using var prompt = Prompt("Add map", ("Map ID", name), ("Copy tiles from", source), ("Columns", width), ("Rows", height), ("Map type", indoors), ("Travel", fly));
        BeforeApply(prompt, name, () =>
        {
            string id=name.Text.Trim();
            if (!PcModFiles.ValidId(id) || id == "return" || story.Maps.Any(m => m.Id == id)) throw new InvalidDataException("Enter a unique map ID.");
        });
        BeforeApply(prompt, fly, () =>
        {
            if (indoors.Checked && fly.Checked) throw new InvalidDataException("Flight requires an outdoor map.");
        });
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        var src = sources[source.SelectedIndex]; string id = name.Text.Trim();
        var area = PcModMap.Create(id, src, indoors.Checked, src.Id == start.Map ? start.X : src.SpawnX, src.Id == start.Map ? start.Y : src.SpawnY,
            width: (int)width.Value, height: (int)height.Value, fly: fly.Checked);
        var exit = new PcModFieldEvent(NextId(), start.Map, 136, 216, "story/departure/pod", [new(["Back to the field."]) { Travel = "return" }])
        { Location = id, Repeat = true, Trigger = "step" };
        Commit(story with { Maps = [.. story.Maps, area], Field = [.. story.Field, exit] }); RefreshMaps(id);
        Status.Text = "Return event added. Use Tunnels to connect this map or Link entrance to create an event.";
    }
    private void Settings()
    {
        if (index < 0) return;
        if (Field is { } field) { CampaignSettings(field); return; }
        var inside = Toggle("Interior", Area.Interior); var fly = Toggle("Fly on this map", Area.Fly);
        var x = Number(6, Area.Width * 16 - 7, Area.StartX); var y = Number(8, Area.Height * 16 - 9, Area.StartY);
        if (Area.FlightOrigin != null) inside.Enabled = fly.Enabled = false;
        using var prompt = Prompt(Area.Id, ("Map type", inside), ("Travel", fly), ("Start X (pixels)", x), ("Start Y (pixels)", y));
        BeforeApply(prompt, fly, () =>
        {
            if (inside.Checked && fly.Checked) throw new InvalidDataException("Flight requires an outdoor map.");
        });
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        SetArea(Area with { Interior = inside.Checked, Fly = fly.Checked, StartX = (int)x.Value, StartY = (int)y.Value }); Hint();
    }
    private void Link()
    {
        if (index < 0) return;
        if (Field != null)
        {
            var events = story.Field.Where(OnMap).ToArray();
            if (events.Length == 0) { mode.SelectedIndex = 5; Status.Text = "No events yet. Click the map to add one."; return; }
            var pick = Pick(240, events.Select(e => $"{e.Id}    ({e.X}, {e.Y})").ToArray());
            using var dialog = Prompt(maps.Text, ("Map events", pick));
            if (dialog.ShowDialog(this) == DialogResult.OK) Navigate("@" + events[pick.SelectedIndex].Id);
            return;
        }
        var start = content.Data.InitialSpawn;
        var map = Number(0, content.Data.Maps.Max(m => m.Id), start.Map);
        var x = Number(8, 65535, start.X); var y = Number(8, 65535, start.Y + 16);
        var text = Box(200, "Let's go inside.");
        using var prompt = Prompt("Campaign entrance to " + Area.Id, ("Campaign map", map), ("X (pixels)", x), ("Y (pixels)", y), ("Message", text));
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        int px = (int)x.Value, py = (int)y.Value;
        var src = content.Data.Maps.FirstOrDefault(m => m.Id == (int)map.Value) ?? throw new InvalidDataException("Unknown map.");
        if (story.Field.Any(s => s.Location == null && s.Map == src.Id && Math.Abs(s.X - px) < 14 && Math.Abs(s.Y - py) < 14) ||
            src.Npcs.Any(n => Math.Abs(n.X - px) < 14 && Math.Abs(n.Y - py) < 14)) throw new InvalidDataException("This spot is occupied.");
        var entry = new PcModFieldEvent(NextId(), src.Id, px, py, "story/departure/pod",
            [new([text.Text]), new(["Here we are."]) { Travel = Area.Id }])
        { Repeat = true };
        Commit(story with { Field = [.. story.Field, entry] }); Navigate("@" + entry.Id);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { sheet?.Dispose(); terrain?.Dispose(); }
        base.Dispose(disposing);
    }
}
