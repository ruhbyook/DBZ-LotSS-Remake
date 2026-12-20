using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private bool Outdoors => Field is {} m ? !m.Interior && Room == null : !Area.Interior;
    private PcModHouse? lastEntrance, movingHouse;
    private readonly StudioPicker houseList = Pick(240);
    private PcModHouse[] campaignHouses = [];

    private void RefreshHouses()
    {
        houseList.Items.Clear();
        campaignHouses = Field is not {} map ? [] : map.Objects.Where(o => o.Enterable &&
            content.CampaignData.Rooms.Any(r => r.ExteriorMap == map.Id && r.Door == o.Id))
            .Select(o => story.Houses?.FirstOrDefault(h => h.OriginalDoor == o.Id) ?? PcModHouse.Original(map.Id,o))
            .ToArray();
        houseList.Visible = campaignHouses.Length > 0;
        if (campaignHouses.Length == 0) return;
        houseList.Items.Add($"Edit campaign house   /   {campaignHouses.Length}");
        foreach (var h in campaignHouses)
        {
            string state = h.Removed ? "Removed" : story.Houses?.Contains(h) == true ? "Edited" : "Original";
            houseList.Items.Add($"Door {h.OriginalDoor}    /    {state}    ({h.X}, {h.Y})");
        }
        houseList.SelectedIndex = 0;
    }

    private void PickCampaignHouse()
    {
        if (houseList.SelectedIndex < 1) return;
        var h = campaignHouses[houseList.SelectedIndex-1];
        houseList.SelectedIndex = 0;
        exits.Checked = true;
        CenterOn(h.X,h.Y);
        EditHouse(h.X,h.Y,h);
    }

    internal bool CancelHouseMove()
    {
        if (movingHouse == null) return false;
        mode.SelectedIndex = 0;
        return true;
    }
    private sealed record Building(int X, int Y, string Label, PcRoom? Room, PcModHouse? House, bool Return = false);

    private IEnumerable<PcModHouse> ProjectHouses() => (story.Houses ?? []).Where(h =>
        h.OriginalDoor == null && (Field is {} m ? h.Map == m.Id : h.Location == Area.Id));

    private IEnumerable<Building> Buildings()
    {
        if (Field is {} map)
        {
            if (Room is {} room)
            {
                var entered = lastEntrance is { } h && h.Door == room.Door && story.Houses?.Contains(h) == true ? h :
                    story.Houses?.FirstOrDefault(link => !link.Removed && link.OriginalDoor == room.Door && link.Door == room.Door);
                // Interior exits are terrain triggers, separate from the exterior object.
                var cells = Enumerable.Range(0,map.Terrain.Length).Where(i => map.Terrain[i] == 0x10)
                    .Select(i => new Point(i % (map.Width/8)*8+4, i / (map.Width/8)*8+4)).ToArray();
                if (cells.Length != 0)
                    yield return new((int)cells.Average(p=>p.X), (int)cells.Average(p=>p.Y),
                        $"To map {room.ExteriorMap}", room, entered, true);
                yield break;
            }
            foreach (var h in campaignHouses.Where(h => !h.Removed))
            {
                var linked = content.CampaignData.Rooms.FirstOrDefault(r => r.Door == h.Door);
                string label = linked == null ? "To " + h.Interior : $"Map {linked.Map} / Door {linked.Door}";
                if (h.OriginalDoor != h.Door) label = $"#{h.OriginalDoor}  >  " + label;
                yield return new(h.X,h.Y,label,linked,h);
            }
        }
        else if (Area.Interior)
        {
            var entrances = (story.Houses ?? []).Where(h => !h.Removed && h.Interior == Area.Id).ToArray();
            if ((entrances.FirstOrDefault(h => h == lastEntrance) ?? entrances.FirstOrDefault()) is {} house)
                yield return new(Area.StartX, Area.StartY + PcModHouse.ExitOffset,
                    "To " + (house.Location ?? "map " + house.Map),null,house,true);
            yield break;
        }
        foreach (var house in ProjectHouses())
        {
            var linked = content.CampaignData.Rooms.FirstOrDefault(r => r.Door == house.Door);
            yield return new(house.X,house.Y,linked == null ? "To " + house.Interior :
                $"Map {linked.Map} / Door {linked.Door}",linked,house);
        }
    }

    private Building? BuildingAt(int cell)
    {
        if (cell < 0 || index < 0) return null;
        int x = cell % Columns * 16 + 8, y = cell / Columns * 16 + 8;
        return Buildings().Where(b => Math.Abs(b.X-x) <= 16 && Math.Abs(b.Y-y) <= 16)
            .OrderBy(b => Math.Abs(b.X-x) + Math.Abs(b.Y-y)).FirstOrDefault();
    }

    private Building[] SharedDoors(Building b) => Buildings()
        .Where(d => d.X / 16 == b.X / 16 && d.Y / 16 == b.Y / 16).ToArray();

    private void OpenBuilding(Building b)
    {
        if (ChooseBuilding(b) is {} selected) FollowBuilding(selected);
    }

    private Building? ChooseBuilding(Building b)
    {
        var links = SharedDoors(b);
        if (links.Length > 1)
        {
            var choice = Pick(240,links.Select(d => d.Label).ToArray());
            using var dialog = Prompt("Doors at this location",("Destination",choice));
            if (dialog.ShowDialog(this) != DialogResult.OK) return null;
            b = links[choice.SelectedIndex];
        }
        return b;
    }

    private void FollowBuilding(Building b)
    {
        lastEntrance = b.House;
        if (b.Return)
        {
            var obj = b.House == null ? content.CampaignData.Map(b.Room!.ExteriorMap).Objects.FirstOrDefault(o=>o.Id == b.Room.Door) : null;
            Navigate(b.House?.Location ?? "Campaign " + (b.House?.Map ?? b.Room!.ExteriorMap));
            CenterOn(b.House?.X ?? obj?.X ?? b.Room!.ReturnX, b.House?.Y ?? obj?.Y ?? b.Room!.ReturnY);
        }
        else if (b.Room is {} room)
        {
            Navigate("Campaign " + room.Map);
            SetRoom(room.Door);
            CenterOn(room.SpawnX,room.SpawnY);
        }
        else Navigate(b.House!.Interior!);
        EventId = null;
        ShowSteps();
        canvas.Invalidate();
        Hint();
    }

    private static readonly int[] HouseLayouts = [56, 58, 53, 48, 55, 59];

    private static PcModMap NewInterior(string id, PcMap source)
    {
        // The room floor ends at y=184. Preserve the campaign walls and furniture.
        var area = PcModMap.Create(id,source,true,128,128,height:16) with { StartX = 128, StartY = 160 };
        for (int i = 0; i < area.Blocked.Length; i++)
        {
            int x = i % 16 * 16 + 8, y = i / 16 * 16 + 8;
            area.Blocked[i] = y >= 184 || !PcFieldTerrain.AllowsTerrain(source,x,y,false,0);
        }
        for (int y = 10; y <= 11; y++)
            for (int x = 7; x <= 8; x++) area.Blocked[y*16+x] = false;
        return area;
    }

    private void SaveHouse(PcModHouse? old, PcModHouse? updated, PcModMap? room)
    {
        var original = old?.OriginalDoor is int source ? PcModHouse.Original(Field!.Id,Field.Objects.Single(o=>o.Id==source)) : null;
        if (updated?.Removed == true && original != null) updated = original with { Removed = true };
        if (updated != null && updated == original) updated = null;
        if (original != null && (old == original && updated == null || old == updated)) return;
        var houses = (story.Houses ?? []).Where(h => h != old).ToList();
        if (updated != null) houses.Add(updated);
        var next = story with { Houses = houses.Count == 0 ? null : houses.ToArray(),
            Maps = room == null ? story.Maps : [..story.Maps,room] };
        library.SaveStory(root, file, next, validateOnly:true);
        string current = maps.Text;
        Commit(next);
        RefreshMaps(current);
        lastEntrance = updated;
        exits.Checked = true;
        var target = updated ?? original ?? old!;
        CenterOn(target.X,target.Y);
        Status.Text = updated == null && original != null ? "Original campaign house restored." :
            updated == null || updated.Removed ? "House removed. Its interior is still available." :
            "House linked. Double-click to enter or select House to edit it.";
    }

    private void EditHouse(int x, int y, PcModHouse? old)
    {
        using var dialog = HouseDialog(old?.X ?? x, old?.Y ?? y, old);
        dialog.ShowDialog(this);
    }

    private Form HouseDialog(int x, int y, PcModHouse? old)
    {
        var styles = campaign.SelectMany(m => m.Objects).Where(o => o.Enterable && o.Image != null)
            .DistinctBy(o => o.Image).OrderByDescending(o => o.Image == "field/object/0/3/0").ToArray();
        var art = Pick(240,styles.Select(o => o.Id == 0 ? "Kame House" : o.Image == "field/object/0/3/0" ? "Dome house" :
            $"Building {o.Type}    /    Campaign {campaign.First(m => m.Objects.Contains(o)).Id}").ToArray());
        var areas = story.Maps.Where(m => m.Interior).ToArray();
        var existing = content.CampaignData.Rooms.Where(r => r.ExteriorMap == Field?.Id &&
            (r.Door == old?.OriginalDoor || PcModHouse.CanLink(content.CampaignData,r))).ToArray();
        var destination = Pick(240, new[] { "Create a new interior" }.Concat(areas.Select(m => "Project   /   " + m.Id))
            .Concat(existing.Select(r => $"Campaign {r.Map}   /   Door {r.Door}   /   {r.Npcs.Length} NPCs")).ToArray());
        var layouts = HouseLayouts;
        var layout = Pick(240,"House","Kame House","Shop","Blue hall","Training room","Damaged hall");
        var name = Box(240,Enumerable.Range(1,story.Maps.Length+1).Select(n => "house-" + n).First(id => story.Maps.All(m => m.Id != id)));
        void ShowLink(PcModHouse h)
        {
            art.SelectedIndex = Math.Max(0,Array.FindIndex(styles,o => o.Image == h.Image));
            destination.SelectedIndex = h.Door != null ? 1 + areas.Length + Array.FindIndex(existing,r=>r.Door==h.Door)
                : 1 + Array.FindIndex(areas,m=>m.Id==h.Interior);
        }
        if (old != null) ShowLink(old);
        var preview = new Panel { Height = 146, BackColor = Ink };
        var note = Note(""); note.AutoSize = false; note.Height = 44;
        bool native = old?.OriginalDoor != null;
        var action = Pick(240,"Edit house","Move on map","Remove house");
        if (native) action.Items.Add("Restore original");
        if (old?.Removed == true) action.SelectedIndex = 3;
        var rows = new List<(string,Control)> { ("Exterior",art),("Destination",destination),
            ("New map ID",name),("Floor plan",layout),("Preview",preview),("Return",note) };
        if (old != null) rows.Insert(0,("Action",action));
        if (native)
        {
            var warning = Note(old!.OriginalDoor is 4 or 9 or 63
                ? "This door triggers a scene. Removing or redirecting it can block the story."
                : "Campaign events may depend on this door or its original location.");
            warning.ForeColor = Gold; warning.AutoSize = false; warning.Height = 40;
            rows.Add(("Story",warning));
        }
        var form = Prompt((native ? $"Door {old!.OriginalDoor}" : "House") + $"   /   {maps.Text}   ({x}, {y})",rows.ToArray());
        int Choice() => destination.SelectedIndex - 1;
        PcRoom? Linked() => Choice() >= areas.Length ? existing[Choice()-areas.Length] : null;
        PcModMap? Created() => Choice() < 0 ? NewInterior(name.Text.Trim(),content.CampaignData.Map(layouts[layout.SelectedIndex])) : null;
        Bitmap? facade = null, inside = null;
        void UpdatePreview()
        {
            bool editing = action.SelectedIndex == 0;
            note.ForeColor = Muted;
            art.Enabled = destination.Enabled = editing;
            name.Enabled = layout.Enabled = editing && Choice() < 0;
            note.Text = Linked() != null ? "Shares the original room and its NPCs. Walk out to return here." :
                "Walk down from the start to return here. Keep the tile below the start open.";
            if (!editing) note.Text = action.SelectedIndex switch
            {
                1 => "Confirm, then click the new location. Esc cancels the move.",
                2 => "The interior and its NPCs will remain available.",
                _ => "Reset this house to its original location, exterior and destination."
            };
            var sprite = styles[art.SelectedIndex].Image!;
            var pixels = new byte[40*40*4];
            PcModMap.Sprite(content,pixels,40,40,sprite,20,19);
            facade?.Dispose(); inside?.Dispose();
            facade = BitmapOf(pixels,40,40);
            if (Linked() is {} link)
            {
                var source = content.CampaignData.Map(link.Map);
                var edited = story.MapPatches?.FirstOrDefault(p => p.Map == source.Id)?.Apply(source) ?? source;
                inside = BitmapOf(DrawCampaign(edited,0,0,256,240),256,240);
            }
            else
            {
                var room = Created() ?? areas[Choice()];
                inside = BitmapOf(room.Render(content,256,240,left:Math.Clamp(room.StartX-128,0,room.Width*16-256),
                    top:Math.Clamp(room.StartY-120,0,room.Height*16-240)),256,240);
            }
            preview.Invalidate();
        }
        preview.Paint += (_,e) =>
        {
            Pixels(e.Graphics);
            e.Graphics.DrawImage(facade!,S(8),S(17),S(112),S(112));
            e.Graphics.DrawImage(inside!,S(132),S(5),S(146),S(136));
        };
        form.Disposed += (_,_) => { facade?.Dispose(); inside?.Dispose(); };
        foreach (var box in new[] { art,destination,layout }) box.SelectedIndexChanged += (_,_) => UpdatePreview();
        action.SelectedIndexChanged += (_,_) =>
        {
            if (old == null) return;
            ShowLink(action.SelectedIndex == 3 ? PcModHouse.Original(Field!.Id,
                Field.Objects.Single(o => o.Id == old.OriginalDoor)) : old);
            UpdatePreview();
        };
        UpdatePreview();
        form.FormClosing += (_,e) =>
        {
            if (form.DialogResult != DialogResult.OK) return;
            try
            {
                if (action.SelectedIndex == 1)
                {
                    mode.SelectedIndex = 7;
                    movingHouse = old;
                    Hint(); canvas.Invalidate();
                    return;
                }
                if (action.SelectedIndex == 2) { SaveHouse(old,native ? old! with { Removed = true } : null,null); return; }
                if (action.SelectedIndex == 3) { SaveHouse(old,null,null); return; }
                var created = Created();
                var linked = Linked();
                var target = linked != null ? null : created?.Id ?? areas[Choice()].Id;
                SaveHouse(old,new(Field?.Id,Field == null ? Area.Id : null,x,y,styles[art.SelectedIndex].Image!,target,linked?.Door) { OriginalDoor = old?.OriginalDoor },created);
            }
            catch (InvalidDataException error)
            {
                e.Cancel = true;
                note.ForeColor = Gold;
                note.Text = error.Message;
            }
        };
        return form;
    }
}
