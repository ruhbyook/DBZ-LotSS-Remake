using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private void EditDrops()
    {
        using var dialog = new PcDropDialog(PcModCard.Catalog(content.CampaignData,story.Cards),cast,story.Drops);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.Changed) StoreDrops(dialog.Result);
    }

    private void StoreDrops(PcModDropRule[] rules)
    {
        var next = story with { Drops = rules.Length == 0 ? null : rules };
        library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
        Status.Text = "Item drops updated. Ctrl+Z undoes changes. Ctrl+S saves.";
    }
}

internal sealed class PcDropDialog : StudioForm
{
    private sealed record Enemy(string Name,int? Actor,string? Fighter)
    {
        public PcModDropRule? Rule;
        public override string ToString() => (Rule == null ? "" : "*  ") + Name;
    }

    private readonly PcGameData data;
    private readonly Enemy[] enemies;
    private readonly ListBox names = Choices(), originals = Choices();
    private readonly Label title = Heading("Enemy"), summary = Note("");
    private readonly TextBox search = Box();
    private readonly StudioPicker[] cards = new StudioPicker[PcModDropRule.Limit];
    private readonly NumericUpDown[] chances = new NumericUpDown[PcModDropRule.Limit];
    private readonly int[] ids;
    private readonly CheckBox replace = Toggle("Use custom drops");
    private readonly Button apply;
    private bool syncing;
    internal bool Changed { get; private set; }
    internal PcModDropRule[] Result => enemies.Select(e => e.Rule).OfType<PcModDropRule>().ToArray();

    internal PcDropDialog(PcGameData data,PcModCharacter[] cast,PcModDropRule[]? rules)
    {
        this.data = data;
        Text = "Item drops";
        Font = Body; BackColor = StudioUi.Panel; ForeColor = TextColor;
        FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new(828,510);
        enemies = [
            ..cast.OrderBy(c => c.Name).Select(c => new Enemy($"{c.Name}   /   {c.Id}",null,c.Id)),
            ..PcModDropRule.Enemies(data).OrderBy(a => a.Name).Select(a => new Enemy($"{a.Name}   #{a.Id}",a.Id,null))];
        foreach (var enemy in enemies)
            enemy.Rule = rules?.FirstOrDefault(r => r.Actor == enemy.Actor && r.Fighter == enemy.Fighter);
        ids = data.Items.Select(i => i.Id).Where(PcModDropRule.CanDrop).OrderBy(ItemName).ToArray();

        void Put(Control c,int x,int y,int w,int h = 30)
        {
            c.Dock = DockStyle.None; c.AutoSize = false; c.SetBounds(x,y,w,h); Controls.Add(c);
        }
        Put(Heading("Enemies    /    * edited"),14,14,228);
        search.PlaceholderText = "Find by name or ID";
        Put(search,14,50,228,27);
        Put(names,14,83,228,349);
        names.BackColor = originals.BackColor = Ink;
        StyleList(names); StyleList(originals);
        Put(title,254,14,560);
        Put(replace,264,49,164);
        Put(Note("Clear this box to restore the original group roll."),432,56,380);
        Put(Heading("Item card"),254,85,200);
        Put(Heading("Chance"),454,85,94);
        Put(Heading("Group ID    /    Original odds"),560,85,254);
        Put(originals,560,115,254,208);
        originals.SelectionMode = SelectionMode.None;
        originals.HorizontalScrollbar = true;

        for (int i=0;i<cards.Length;i++)
        {
            int y = 121 + 34*i;
            var card = cards[i] = Pick(194,"Empty");
            card.Items.AddRange(ids.Select(id => $"{ItemName(id)}   #{id}").ToArray());
            var rate = chances[i] = Number(0,100,0);
            Put(card,254,y,194,27); Put(rate,461,y,62,27); Put(Note("%"),529,y+4,18,24);
            card.SelectedIndexChanged += (_,_) =>
            {
                if (syncing) return;
                syncing = true;
                if (card.SelectedIndex == 0) rate.Value = 0;
                else if (rate.Value == 0) rate.Value = Math.Max(1,100-chances.Sum(n => n.Value));
                syncing = false;
                UpdateRule();
            };
            rate.ValueChanged += (_,_) => { if (!syncing) UpdateRule(); };
        }
        Put(summary,254,337,560,32);
        var hint = Note("Each defeated enemy with a custom rule can drop one card. These rules replace the group's usual roll. Leave all six slots empty for no drops. Scripted rewards stay separate.");
        Put(hint,254,376,555,64);
        Put(Note("Rules apply across all maps and levels."),14,464,400);
        var cancel = Tool("Cancel",() => DialogResult = DialogResult.Cancel);
        apply = Tool("Apply changes",() => DialogResult = DialogResult.OK,Blue);
        Put(cancel,580,458,94,34); Put(apply,682,458,132,34);
        CancelButton = cancel;
        search.TextChanged += (_,_) => Filter();
        names.SelectedIndexChanged += (_,_) => { if (!syncing) LoadEnemy(); };
        replace.CheckedChanged += (_,_) => { if (!syncing) UpdateRule(); };
        Filter();
    }

    private string ItemName(int id) => id switch
    {
        5 => "Kaio", 18 => "Yajirobe", 20 => "Moon",
        _ => data.Items.First(i => i.Id == id).Name
    };

    private void Filter()
    {
        syncing = true;
        var current = names.SelectedItem;
        names.Items.Clear();
        foreach (var e in enemies)
            if (e.Name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)) names.Items.Add(e);
        if (names.Items.Count > 0) names.SelectedIndex = current != null && names.Items.Contains(current) ? names.Items.IndexOf(current) : 0;
        syncing = false;
        LoadEnemy();
    }

    private void LoadEnemy()
    {
        syncing = true;
        var enemy = names.SelectedItem as Enemy;
        title.Text = enemy == null ? "No matching enemies" :
            (enemy.Actor != null ? "Campaign" : "Project") + "    /    " + enemy.Name;
        replace.Enabled = enemy != null;
        replace.Checked = enemy?.Rule != null;
        for (int i=0;i<cards.Length;i++)
        {
            var entry = enemy?.Rule?.Items.ElementAtOrDefault(i);
            cards[i].SelectedIndex = entry == null ? 0 : Array.IndexOf(ids,entry.Item)+1;
            chances[i].Value = entry?.Chance ?? 0;
        }
        originals.Items.Clear();
        if (enemy?.Actor is int actor)
        {
            foreach (var group in data.Encounters.Where(g => g.Slots.Contains(actor)))
            {
                var table = data.BattleDropChoices[group.Id];
                var odds = table.GroupBy(items => items.Length == 0 ? "None" : string.Join(" + ",items.Select(ItemName)));
                foreach (var o in odds)
                    originals.Items.Add($"#{group.Id}    {o.Key}    {100.0*o.Count()/table.Length:0.##}%");
            }
        }
        else if (enemy != null)
        {
            originals.Items.Add("Uses the formation's roll.");
            originals.Items.Add("It can vary by group.");
        }
        originals.HorizontalExtent = originals.Items.Cast<string>()
            .Select(line => TextRenderer.MeasureText(line,Body).Width+20).DefaultIfEmpty().Max();
        syncing = false;
        UpdateRule(false);
    }

    private void UpdateRule(bool edit = true)
    {
        var rows = new List<PcModDropItem>();
        for (int i=0;i<cards.Length;i++)
        {
            cards[i].Enabled = replace.Checked;
            chances[i].Enabled = replace.Checked && cards[i].SelectedIndex > 0;
            if (chances[i].Enabled) rows.Add(new(ids[cards[i].SelectedIndex-1],(int)chances[i].Value));
        }
        int total = rows.Sum(r => r.Chance);
        string? error = total > 100 ? $"Total is {total}%. Lower the chances to 100% or less." :
            rows.Any(r => r.Chance == 0) ? "Set a chance or choose Empty to remove the item." :
            rows.DistinctBy(r => r.Item).Count() != rows.Count ? "Use each card only once." : null;
        search.Enabled = names.Enabled = error == null;
        apply.Enabled = error == null && (Changed || edit);
        summary.ForeColor = error != null ? Gold : Cyan;
        summary.Text = error ?? (!replace.Enabled ? "" : !replace.Checked ? "Original group roll" :
            $"Card drop   {total}%        /        No drop   {100-total}%");
        if (!edit || error != null || names.SelectedItem is not Enemy enemy) return;
        Changed = true;
        enemy.Rule = replace.Checked ? new(enemy.Actor,enemy.Fighter,rows.ToArray()) : null;
        names.Invalidate();
    }
}
