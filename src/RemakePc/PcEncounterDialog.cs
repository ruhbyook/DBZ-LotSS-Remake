using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed class PcEncounterDialog : StudioForm
{
    private readonly ListBox groups = new() { BackColor = Ink, ForeColor = TextColor, BorderStyle = BorderStyle.None,
        DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false, ItemHeight = S(42) };
    private readonly Panel preview = new() { BackColor = Ink };
    private readonly StudioPicker[] slots = Enumerable.Range(0,5).Select(_ => Pick(260)).ToArray();
    private readonly NumericUpDown weight = Number(1,1000,1), chance;
    private readonly TextBox name;
    private readonly Label percent = Note("");
    private readonly Button remove,add;
    private readonly List<PcModFormation> entries;
    private readonly List<(PcModEnemy Member,string Name,Bitmap Sprite)> options = [];
    private readonly int id;
    private bool syncing;
    internal PcModZone Result => new(id,name.Text.Trim(),(int)chance.Value,entries.ToArray());

    internal PcEncounterDialog(PcGameData data,PcModCharacter[] cast,string root,PcModZone zone,bool region)
    {
        id = zone.Id;
        Text = region ? "Edit campaign region" : "Encounter zone";
        Font = Body; BackColor = StudioUi.Panel; ForeColor = TextColor;
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new(746,476);
        void Put(Control c,int x,int y,int w,int h = 29)
        {
            c.Dock = DockStyle.None; c.AutoSize = false; c.SetBounds(x,y,w,h); Controls.Add(c);
        }
        var original = PcModStoryBook.AvailableEncounters(data).OrderBy(g => g.Id).ToArray();
        foreach (var actor in original.SelectMany(g => g.Slots.OfType<int>()).Distinct().Select(data.Actor).OrderBy(a=>a.Name))
        {
            var sprite = data.BattleUi!.PlanningActors[actor.Id];
            options.Add((new(actor.Id),$"{actor.Name}   /   {actor.Bp} BP   #{actor.Id}",BitmapOf(sprite.Pixels,sprite.Width,sprite.Height)));
        }
        foreach (var fighter in cast)
        {
            using var sheet = new Bitmap(PcModFiles.FileIn(root,fighter.Sheet));
            int idle = Array.IndexOf(fighter.Poses,"idle")*64;
            foreach (var rank in fighter.Levels)
                options.Add((new(null,fighter.Id,rank.Level),$"{fighter.Name}   /   Lv {rank.Level}   /   {fighter.Id}",
                    sheet.Clone(new Rectangle(idle,0,64,64),sheet.PixelFormat)));
        }
        var starter = new PcModFormation(1,[options[0].Member]);
        entries = zone.Groups.Length == 0 ? [starter] : zone.Groups.ToList();
        name = Box(210,zone.Name); name.MaxLength = 40;
        chance = Number(1,100,zone.Chance);
        Put(Note("Zone name"),16,20,78);
        Put(name,98,16,214);
        Put(Note("Battle chance"),344,20,95);
        Put(chance,442,16,68);
        Put(Note("% per 120 movement ticks"),516,20,210);
        Put(Heading("Enemy groups   /   relative chance"),16,58,310,32);
        Put(groups,16,90,310,253);
        add = Tool("+ Group",() => { entries.Add(starter); Reload(entries.Count-1); },Blue);
        remove = Tool("Remove",() => { int i=groups.SelectedIndex; entries.RemoveAt(i); Reload(Math.Min(i,entries.Count-1)); });
        Put(add,16,351,92); Put(remove,114,351,90);
        Put(Heading("Selected group"),342,58,388,32);
        Put(preview,342,90,388,82);
        var preset = Pick(240,"Load a campaign group...");
        preset.DropDownWidth = 390;
        foreach (var g in original)
            preset.Items.Add($"#{g.Id}   {string.Join(", ",g.Slots.OfType<int>().Select(i => data.Actor(i).Name))}");
        preset.SelectionChangeCommitted += (_,_) =>
        {
            if (preset.SelectedIndex == 0) return;
            var members = original[preset.SelectedIndex-1].Slots.OfType<int>().Select(i => new PcModEnemy(i)).ToArray();
            int i = groups.SelectedIndex;
            entries[i] = entries[i] with { Members = members };
            preset.SelectedIndex = 0;
            LoadGroup();
        };
        Put(preset,342,179,388,27);
        for (int i=0;i<slots.Length;i++)
        {
            var slot = slots[i];
            slot.Items.Add("Empty");
            slot.Items.AddRange(options.Select(o => o.Name).ToArray());
            slot.SelectedIndexChanged += (_,_) => Change();
            Put(Note($"Enemy {i+1}"),348,218+i*32,76);
            Put(slot,426,214+i*32,304,27);
        }
        Put(Note("Weight"),348,384,74);
        Put(weight,426,380,72);
        Put(percent,508,384,218);
        percent.ForeColor = Cyan;
        var hint = Note("Weights 3 and 1 give a 75% / 25% split. An empty slot is skipped.");
        Put(hint,16,429,495,39);
        var cancel = Tool("Cancel",() => DialogResult = DialogResult.Cancel);
        var apply = Tool(region ? "Apply region" : "Save zone",() =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || entries.Any(g => g.Members.Length == 0))
            {
                hint.Text = "Name the zone and choose at least one enemy in every group.";
                hint.ForeColor = Gold;
                return;
            }
            DialogResult = DialogResult.OK;
        },Blue);
        Put(cancel,521,425,88,34); Put(apply,615,425,115,34);
        AcceptButton = apply; CancelButton = cancel;
        weight.ValueChanged += (_,_) => Change();
        groups.SelectedIndexChanged += (_,_) => { if (!syncing && groups.SelectedIndex >= 0) LoadGroup(); };
        groups.DrawItem += (_,e) =>
        {
            if ((uint)e.Index >= entries.Count) return;
            var entry = entries[e.Index];
            var r = e.Bounds;
            using var fill = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Blue : Ink);
            e.Graphics.FillRectangle(fill,r);
            TextRenderer.DrawText(e.Graphics,$"Group {e.Index+1}    /    {Share(entry)}",Strong,new Point(r.X+S(8),r.Y+S(4)),TextColor);
            string description = string.Join(", ",entry.Members.Select(m => m.Actor is {} a ? data.Actor(a).Name : m.Fighter+" L"+m.Level));
            TextRenderer.DrawText(e.Graphics,description.Length == 0 ? "Choose an enemy" : description,Small,
                new Rectangle(r.X+S(8),r.Y+S(21),r.Width-S(16),S(20)),TextColor,TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
        };
        preview.Paint += (_,e) =>
        {
            Pixels(e.Graphics);
            var active = slots.Where(s => s.SelectedIndex > 0).ToArray();
            for (int i=0;i<active.Length;i++)
            {
                var image = options[active[i].SelectedIndex-1].Sprite;
                int x = preview.Width/2 + (2*i+1-active.Length)*S(37);
                double scale = Math.Min(1.25,70.0/Math.Max(image.Width,image.Height))*Factor;
                int w = (int)(image.Width*scale), h = (int)(image.Height*scale);
                e.Graphics.DrawImage(image,x-w/2,S(41)-h/2,w,h);
            }
        };
        Reload(0);
    }

    private string Share(PcModFormation g) => $"{100.0*g.Weight/entries.Sum(e=>e.Weight):0.##}%";

    private void Reload(int index)
    {
        syncing = true;
        groups.Items.Clear();
        for (int i=0;i<entries.Count;i++) groups.Items.Add("Group " + (i+1));
        groups.SelectedIndex = index;
        remove.Enabled = entries.Count > 1;
        add.Enabled = entries.Count < 16;
        LoadGroup();
    }

    private void LoadGroup()
    {
        syncing = true;
        var entry = entries[groups.SelectedIndex];
        weight.Value = entry.Weight;
        for (int i=0;i<slots.Length;i++)
            slots[i].SelectedIndex = i < entry.Members.Length ? options.FindIndex(o => o.Member == entry.Members[i])+1 : 0;
        syncing = false;
        Change();
    }

    private void Change()
    {
        if (syncing) return;
        var members = slots.Where(s => s.SelectedIndex > 0).Select(s => options[s.SelectedIndex-1].Member).ToArray();
        var entry = entries[groups.SelectedIndex] = new((int)weight.Value,members);
        percent.Text = Share(entry) + " of battles";
        preview.Invalidate();
        groups.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var option in options) option.Sprite.Dispose();
        base.Dispose(disposing);
    }
}
