using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    // Match the requests handled by StartPendingStory. Never jump into a
    // different chapter's native code with an incompatible party or room.
    private static readonly Dictionary<int, string> ScriptTitles = new()
    {
        [0]="Popo ambush", [1]="Raditz battle", [2]="Raditz readiness", [3]="Cave guard",
        [4]="Piccolo training", [6]="Earth recruitment I", [7]="Earth recruitment II",
        [8]="Earth recruitment III", [9]="Earth recruitment IV", [10]="Goku returns",
        [17]="Saiyan introduction", [20]="Namek warriors", [21]="Namek survivors", [22]="Namek village",
        [23]="Cui contact", [24]="Cave Dragon Ball", [25]="Cui", [26]="Dodoria", [29]="Namek cave quest",
        [31]="Fairy I", [32]="Fairy II", [33]="Cave switch I", [34]="Cave switch II",
        [35]="Cave switch III", [36]="Cave switch IV", [37]="Cave switch V", [38]="Cave switch VI",
        [39]="Cave switch VII", [40]="Bobo", [41]="Nail double", [42]="Guru entrance",
        [43]="Guru audience", [44]="Guru approach", [45]="Guru departure", [46]="Zarbon",
        [48]="Ginyu duo", [49]="Ginyu chase", [50]="Goku capsule", [51]="Copy Frieza",
        [52]="Summoning", [54]="First Frieza battle", [55]="Nail fusion", [57]="Nail fusion variant",
        [60]="Namek fusion", [61]="Namek chase", [62]="Namek guards", [63]="Chase / third Frieza",
        [64]="Final Frieza", [65]="Card exchange", [66]="Timed Frieza battle", [67]="King Kai",
        [69]="Gravity training", [73]="Saiyan contact", [76]="Piccolo interlude", [81]="Guru return"
    };
    internal static IEnumerable<(int Id, string Name)> CampaignScripts =>
        ScriptTitles.Keys.Select(id => (id, ScriptName(id)));
    private static string ScriptName(int id) => $"{id:00}   {ScriptTitles.GetValueOrDefault(id, "Field request")}";
    private static int? Flag(StudioPicker value) => value.SelectedIndex <= 0 ? null : value.SelectedIndex - 1;
    private static StudioPicker FlagBox(int? flag, bool contact=false)
    {
        var choice=Pick(220, ["None", ..Enumerable.Range(0,256).Select(i =>
            contact && i==254 ? "Disable contact" : $"Campaign flag {i}")]);
        choice.SelectedIndex=(flag ?? -1)+1;
        return choice;
    }

    private void OpenLinkedScript()
    {
        if (SelectedNpc is not { } npc || AssociatedScript(npc) is not int id) return;
        var existing = story.Campaign.FirstOrDefault(e => e.Script == id && (e.Map == null || e.Map == npc.Map));
        if (existing != null) Navigate("@" + existing.Id);
        else EditScript(null, id);
    }

    private void RestoreScript(PcModCampaignEdit edit)
    {
        Commit(story with { Campaign = story.Campaign.Where(h => h.Id != edit.Id).ToArray() });
        EventId = null;
        ShowSteps();
    }

    private void SaveScript(PcModCampaignEdit edit, int? position = null)
    {
        var all = story.Campaign.ToList();
        int i = all.FindIndex(e => e.Id == edit.Id);
        if (i >= 0) all.RemoveAt(i);
        all.Insert(position ?? (i < 0 ? all.Count : i), edit);
        Commit(story with { Campaign = all.ToArray() });
        Navigate("@" + edit.Id);
    }

    private void EditScript(PcModCampaignEdit? old, int? linked = null, bool global = false)
    {
        int initial = old?.Script ?? linked ?? 1;
        var ids = ScriptTitles.Keys.Append(initial).Distinct().Order().ToArray();
        var script = Pick(285, ids.Select(ScriptName).ToArray());
        script.SelectedIndex = Array.IndexOf(ids, initial);
        var name = Box(250, old?.Id ?? NextId());
        name.ReadOnly = old != null;
        var action = Pick(285, "Before original", "Replace original", "Skip original");
        action.SelectedIndex = old?.Mode switch { "replace" => 1, "skip" => 2, _ => 0 };
        var map = Options(campaign.Select(m => "Campaign " + m.Id),
            old?.Map is int m ? "Campaign " + m : linked != null && !global ? maps.Text : null, "All maps");
        var need = FlagName(250,old?.IfFlag);
        var hide = FlagName(250,old?.UnlessFlag);
        int limit = story.Campaign.Length + (old == null ? 1 : 0);
        var order = Number(1, limit, old == null ? limit : Array.IndexOf(story.Campaign, old) + 1);
        var requires = FlagBox(old?.IfQuest); var excludes = FlagBox(old?.UnlessQuest);
        var set = FlagBox(old?.SetQuest); var clear = FlagBox(old?.ClearQuest);
        using var prompt = Prompt(old == null ? "Change a campaign script" : "Campaign script properties",
            ("Original event", script), ("Change ID", name), ("Action", action), ("Scope", map),
            ("Needs mod flag", need), ("Unless mod flag", hide), ("Needs game flag", requires), ("Unless game flag", excludes),
            ("Set game flag", set), ("Clear game flag", clear), ("Order (1 first)", order),
            ("Story effects", Note("Replace and Skip bypass original rewards\nand progression. First matching change wins.")));
        BeforeApply(prompt, name, () =>
        {
            string key = name.Text.Trim();
            if (!PcModFiles.ValidId(key) || key == PcModStoryBook.Ending || story.Field.Any(e => e.Id == key) ||
                story.Campaign.Any(h => h.Id != old?.Id && h.Id == key) || story.Residents?.Any(e => e.Key == key) == true)
                throw new InvalidDataException("Choose a unique change ID.");
        });
        BeforeApply(prompt, script, () =>
        {
            int request = ids[script.SelectedIndex];
            int? scope = map.SelectedIndex == 0 ? null : campaign[map.SelectedIndex - 1].Id;
            if (story.Campaign.Any(h => h.Script == request && h.Id != old?.Id && h.Map == scope &&
                h.IfFlag == Optional(need) && h.UnlessFlag == Optional(hide) && h.IfQuest == Flag(requires) && h.UnlessQuest == Flag(excludes)))
                throw new InvalidDataException("This event already has a change with these conditions. Open it under Events.");
        });
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        string key = name.Text.Trim();
        var mode = new[] { "before", "replace", "skip" }[action.SelectedIndex];
        int request = ids[script.SelectedIndex];
        int? scope = map.SelectedIndex == 0 ? null : campaign[map.SelectedIndex - 1].Id;
        if (mode == "skip" && old?.Steps.Length > 0 &&
            MessageBox.Show(this, "Skipping deletes this change's custom steps. Continue?", "Skip script", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        PcModStoryStep[] sequence = mode == "skip" ? [] : old?.Steps.Length > 0 ? old.Steps : [new(["Hello!"])];
        SaveScript(new(key, request, mode, sequence, scope, Optional(need), Optional(hide), Flag(set), Flag(clear))
        { IfQuest = Flag(requires), UnlessQuest = Flag(excludes) }, (int)order.Value - 1);
        if (mode != "skip" && old?.Steps.Length is null or 0) EditStep(false);
    }

    private void EditNpc(bool replace = false, Action<Form>? inspect = null)
    {
        if (SelectedNpc is not { } n || Field is not { } map) return;
        var original = Placement(n);
        var def = Definition(n);
        var gifts = content.CampaignData.Items.OrderBy(i => i.Id).ToArray();
        var item = Pick(221, gifts.Select(i => $"{i.Id}   {i.Name}").ToArray());
        if (def.SourceKind == "item") item.SelectedIndex = Array.FindIndex(gifts, i => i.Id == (n.Item ?? def.SourceValue));
        var money = Number(0, 999, n.Money ?? def.Money);
        var art = Options(content.CampaignData.Images.Where(i => i.Width <= 64 && i.Height <= 64 &&
            i.Id.StartsWith("field/npc/")).Select(i => i.Id), n.Image, "Original sprite");
        var sprite = new StudioCanvas { Height = 85 };
        sprite.Paint += (_, e) =>
        {
            if ((Value(art) ?? original.Image) is not { } image) return;
            var raw = new byte[80 * 70 * 4];
            PcModMap.Sprite(content, raw, 80, 70, image, 40, 35);
            using var png = BitmapOf(raw, 80, 70);
            Pixels(e.Graphics);
            e.Graphics.DrawImage(png, new Rectangle(S(25), -S(28), S(160), S(140)));
        };
        art.SelectedIndexChanged += (_, _) => sprite.Invalidate();
        var trigger = Pick(250, "Original game actions", "Talk", "Touch or talk", "Step on tile", "Silent");
        string[] kinds = ["original", "talk", "contact", "step", "silent"];
        trigger.SelectedIndex = replace ? 1 : Array.IndexOf(kinds, n.Trigger);
        var x = Number(0, Math.Max(map.Width - 1, original.X), n.X);
        var y = Number(0, Math.Max(map.Height - 1, original.Y), n.Y);
        var width = Number(1, 127, n.HalfWidth); var height = Number(1, 127, n.HalfHeight);
        var dx = Number(-map.Width, map.Width, n.PatrolX); var dy = Number(-map.Height, map.Height, n.PatrolY);
        var hide = FlagBox(n.HiddenFlag); var condition = FlagBox(n.TriggerCondition,true);
        var set = FlagBox(n.SetQuest); var clear = FlagBox(n.ClearQuest);
        var need = FlagName(210,n.IfFlag); var unless = FlagName(210,n.UnlessFlag);
        var repeat = Toggle("Repeat interaction", n.Repeat);
        var removed = Toggle("Remove from this map", n.Removed);
        using var dialog = new StudioForm
        {
            Text = NpcHeading(n), ClientSize = new(794, 536), Font = Body, BackColor = Ink, ForeColor = TextColor,
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
        };
        Panel Column(int left, string title)
        {
            var panel = new Panel { BackColor = StudioUi.Panel, Bounds = new(left, 10, 382, 458) };
            panel.Controls.Add(Heading(title));
            dialog.Controls.Add(panel);
            return panel;
        }
        void Row(Panel panel, int top, string caption, Control a, Control? b = null)
        {
            var label = Note(caption); label.Location = new(12, top + 5);
            a.Location = new(147, top); a.Width = b == null ? 221 : 103;
            panel.Controls.AddRange([label, a]);
            if (b != null) { b.Location = new(265, top); b.Width = 103; panel.Controls.Add(b); }
        }
        var left = Column(10, "Placement and appearance");
        var right = Column(402, "Interaction and conditions");
        Row(left, 47, "Field sprite", art);
        Row(left, 83, "Preview", sprite);
        Row(left, 184, "Position X / Y", x, y);
        Row(left, 222, "Half size X / Y", width, height);
        Row(left, 260, "Patrol offset X / Y", dx, dy);
        Row(left, 302, "Visibility", removed);
        Row(left, 341, "Hide when set", hide);
        var note = Note("Positions and offsets are in pixels. A patrol goes straight\nto the offset and back. Use 0 / 0 for a fixed position.");
        note.Location = new(12, 392); left.Controls.Add(note);
        Row(right, 47, "Trigger", trigger);
        Row(right, 85, "Stop contact on", condition);
        Row(right, 122, "After use", repeat);
        Row(right, 163, "Needs mod flag", need);
        Row(right, 201, "Unless mod flag", unless);
        Row(right, 239, "Set game flag", set);
        Row(right, 277, "Clear game flag", clear);
        if (def.SourceKind == "item") Row(right, 314, "Original item", item);
        else if (def.Money > 0) Row(right, 314, "Original Zeni", money);
        var help = Note(""); help.Location = new(12, 363); right.Controls.Add(help);
        void Explain()
        {
            bool custom = trigger.SelectedIndex is 1 or 2 or 3;
            item.Enabled = money.Enabled = trigger.SelectedIndex == 0;
            repeat.Enabled = set.Enabled = clear.Enabled = custom;
            condition.Enabled = trigger.SelectedIndex == 0 && original.TriggerScript != null && original.TriggerCondition != 254;
            help.Text = custom
                ? "Edit the steps below the map after applying. These\nreplace the original interaction, including its rewards.\nChoose None to leave campaign flags alone."
                : "Original actions keep the game's quest logic.\nChoose a flag to stop contact when it is set,\nor choose Disable contact to turn it off.";
        }
        trigger.SelectedIndexChanged += (_, _) => Explain(); Explain();
        var cancel = Tool("Cancel", () => dialog.DialogResult = DialogResult.Cancel);
        var ok = Tool("Apply NPC", () =>
        {
            if ((x.Value != original.X || y.Value != original.Y || dx.Value != 0 || dy.Value != 0) &&
                (x.Value >= map.Width || y.Value >= map.Height || x.Value + dx.Value < 0 || x.Value + dx.Value >= map.Width ||
                 y.Value + dy.Value < 0 || y.Value + dy.Value >= map.Height))
                throw new InvalidDataException("Keep both ends of the route inside the map.");
            if (trigger.SelectedIndex == 0 && (original.X >= map.Width || original.Y >= map.Height) &&
                (x.Value != original.X || y.Value != original.Y || Flag(condition) != original.TriggerCondition))
                throw new InvalidDataException("This NPC was stored off the map. Choose a custom trigger to place it.");
            dialog.DialogResult = DialogResult.OK;
        }, Blue);
        cancel.Location = new(590, 484); ok.Location = new(674, 484);
        dialog.Controls.AddRange([cancel, ok]); dialog.CancelButton = cancel;
        if (inspect != null) { inspect(dialog); return; }
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var updated = n with
        {
            X = (int)x.Value, Y = (int)y.Value, HalfWidth = (int)width.Value, HalfHeight = (int)height.Value,
            PatrolX = (int)dx.Value, PatrolY = (int)dy.Value, Trigger = kinds[trigger.SelectedIndex],
            Item = def.SourceKind == "item" && item.SelectedIndex >= 0 && gifts[item.SelectedIndex].Id != def.SourceValue ? gifts[item.SelectedIndex].Id : null,
            Money = money.Value == def.Money ? null : (int)money.Value,
            Repeat = repeat.Checked, Removed = removed.Checked, HiddenFlag = Flag(hide), TriggerCondition = Flag(condition),
            IfFlag = Optional(need), UnlessFlag = Optional(unless), SetQuest = Flag(set), ClearQuest = Flag(clear), Image = Value(art)
        };
        bool first = updated.Custom && updated.Steps.Length == 0;
        if (first) updated = updated with { Steps = [new(["Hello!"])] };
        SaveNpc(updated);
        if (first) EditStep(false);
    }
}
