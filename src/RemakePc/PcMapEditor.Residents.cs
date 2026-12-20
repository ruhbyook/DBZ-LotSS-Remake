using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private readonly StudioPicker rooms = Pick(240), residents = Pick(240);
    private readonly Button restoreNpc, linkedScript;
    private PcRoom[] instances = [];
    private PcRoom? Room => (uint)rooms.SelectedIndex < instances.Length ? instances[rooms.SelectedIndex] : null;
    private int? Door => Room?.Door;
    private PcNpcPlacement[] Originals => Room?.Npcs ?? Field?.Npcs ?? [];
    private PcModNpc? SelectedNpc => EventId?.StartsWith('#') == true
        ? PlacementList().FirstOrDefault(n => "#" + n.Key == EventId) : null;

    private void LoadRooms()
    {
        instances = Field is { } map ? content.CampaignData.Rooms.Where(r => r.Map == map.Id)
            .OrderByDescending(r => r.Npcs.Length > 0).ThenBy(r => r.Door).ToArray() : [];
        rooms.Items.Clear();
        rooms.Items.AddRange(instances.Select(r => $"Door {r.Door}   /   Map {r.ExteriorMap}   /   {r.Npcs.Length} NPCs").ToArray());
        rooms.Visible = instances.Length > 0;
        if (instances.Length > 0) rooms.SelectedIndex = 0;
    }

    private void SetRoom(int? door)
    {
        int i = Array.FindIndex(instances, r => r.Door == door);
        if (i < 0 || rooms.SelectedIndex == i) return;
        rooms.SelectedIndex = i;
        SelectRoom();
    }

    private void SelectRoom()
    {
        cache = null;
        EventId = story.Field.FirstOrDefault(OnMap)?.Id;
        mode.SelectedIndex = 0;
        ShowSteps();
        if (Room is { } room) CenterOn(room.SpawnX, room.SpawnY);
        canvas.Invalidate();
    }

    private PcModNpc[] PlacementList()
    {
        if (Field is not { } field) return [];
        return Originals.Select(n => story.Residents?.FirstOrDefault(e => e.Map == field.Id &&
            e.Door == Door && e.Npc == n.Id) ?? PcModNpc.From(field.Id, Door, n)).ToArray();
    }

    private PcNpcDefinition Definition(PcModNpc n) => content.CampaignData.Npcs.Single(d => d.Id == n.Npc);
    private PcNpcPlacement Placement(PcModNpc n) => Originals.Single(p => p.Id == n.Npc);
    private string? NpcImage(PcModNpc n) => n.Image ?? Placement(n).Image;
    private int? AssociatedScript(PcModNpc n) => Definition(n).DirectScript ??
        (n.TriggerCondition == 254 ? null : Placement(n).TriggerScript);
    private string NpcHeading(PcModNpc n) =>
        $"NPC {n.Npc}    /    Map {n.Map}" + (n.Door == null ? "" : $"    Door {n.Door}") +
        $"    ({n.X}, {n.Y})    /    {(n.Removed ? "Removed" : n.Trigger)}" +
        (AssociatedScript(n) is int script ? "    /    " + ScriptName(script) : "");

    private void RefreshResidents()
    {
        var all = PlacementList();
        residents.Items.Clear();
        residents.Visible = all.Length != 0;
        if (all.Length != 0)
        {
            residents.Items.Add($"Find an NPC    /    {all.Length} on map");
            foreach (var n in all)
                residents.Items.Add($"NPC {n.Npc}    ({n.X}, {n.Y})    { (n.Removed ? "removed" : n.Trigger) }");
            residents.SelectedIndex = 1 + Array.FindIndex(all, n => "#" + n.Key == EventId);
        }
        var active = SelectedNpc;
        restoreNpc.Visible = active != null;
        restoreNpc.Enabled = active != null && story.Residents?.Any(e => e.Key == active.Key) == true;
        linkedScript.Visible = active != null && AssociatedScript(active) is int id && ScriptTitles.ContainsKey(id);
        Hint();
    }

    private void NavigateNpc(string id)
    {
        foreach (var map in campaign)
        {
            bool TrySelect(int? door, PcNpcPlacement[] placements)
            {
                if (!placements.Any(n => "#" + PcModNpc.From(map.Id, door, n).Key == id)) return false;
                maps.SelectedItem = "Campaign " + map.Id;
                SetRoom(door);
                SelectNpc(PlacementList().Single(n => "#" + n.Key == id), true);
                return true;
            }
            if (TrySelect(null, map.Npcs)) return;
            foreach (var r in content.CampaignData.Rooms.Where(r => r.Map == map.Id))
                if (TrySelect(r.Door, r.Npcs)) return;
        }
    }

    private void SelectNpc(PcModNpc n, bool center)
    {
        EventId = "#" + n.Key;
        mode.SelectedIndex = 0;
        ShowSteps();
        if (center) CenterOn(n.X, n.Y);
        canvas.Invalidate();
    }

    private void SaveNpc(PcModNpc n)
    {
        var all = (story.Residents ?? []).Where(e => e.Key != n.Key).Append(n).ToArray();
        Commit(story with { Residents = all });
        SelectNpc(n, false);
    }

    private void RestoreNpc()
    {
        if (SelectedNpc is not { } n) return;
        var keep = story.Residents!.Where(e => e.Key != n.Key).ToArray();
        Commit(story with { Residents = keep.Length == 0 ? null : keep });
        SelectNpc(PcModNpc.From(n.Map, n.Door, Placement(n)), true);
    }

    private sealed record NativeRow(string Title, int Rule, PcModText? Page = null)
    {
        public override string ToString() => Title;
    }

    private void ShowOriginal(PcModNpc npc, int select)
    {
        var def = Definition(npc);
        if (AssociatedScript(npc) is int scriptId && ScriptTitles.ContainsKey(scriptId))
            steps.Items.Add(new NativeRow("Script    /    " + ScriptName(scriptId), -1));
        for (int i = 0; i < def.Rules.Length; i++)
        {
            var rule = def.Rules[i];
            if (rule.Kind != "message")
            {
                string name = rule.Kind == "if-flag" ? $"If quest {npc.RuleFlags.GetValueOrDefault(i, rule.Value)} is set, go to {rule.IfSet + 1}, else {rule.Next + 1}"
                    : $"Set quest {npc.RuleFlags.GetValueOrDefault(i, rule.Value)}, then go to {rule.Next + 1}";
                steps.Items.Add(new NativeRow($"{i + 1:00}    {name}", i));
                continue;
            }
            var message = content.CampaignData.Messages.FirstOrDefault(m => m.Id == rule.Value);
            if (message == null) { steps.Items.Add(new NativeRow($"{i + 1:00}    End", i)); continue; }
            for (int op = 0; op < message.Operations.Length; op++)
            {
                var action = message.Operations[op];
                if (action.Pages == null)
                {
                    string detail = action.Value switch
                    {
                        12 => "Give item " + (npc.Item ?? def.SourceValue), 20 => "Give " + (npc.Money ?? def.Money) + " Zeni",
                        9 => "Open shop", 13 => "Healing service", 4 or 11 => "Choice", 0 or 2 => "End dialogue",
                        _ => "Game action " + action.Value
                    };
                    steps.Items.Add(new NativeRow($"{i + 1:00}    {detail}", i));
                    continue;
                }
                for (int j = 0; j < action.Pages.Length; j++)
                {
                    var page = new PcModText { Script = rule.Value, Operation = op, Page = j, Text = action.Pages[j].Text };
                    var text = NpcText(npc, page);
                    steps.Items.Add(new NativeRow($"{i + 1:00}    Dialogue {page.Script}.{op}.{j}    /    {text.Replace('\n', ' ')}", i, page));
                }
            }
        }
        if (select == 0 && steps.Items.Count > 0 && steps.Items[0] is NativeRow { Rule: >= 0 })
            select = Math.Max(0, Array.FindIndex(steps.Items.Cast<NativeRow>().ToArray(), r => r.Page != null));
        if (steps.Items.Count > 0) steps.SelectedIndex = Math.Clamp(select, 0, steps.Items.Count - 1);
        else ShowPage(0);
    }

    private static bool SamePage(PcModText a, PcModText b) => a.Script == b.Script && a.Operation == b.Operation && a.Page == b.Page;
    private string NpcText(PcModNpc n, PcModText p) => n.Lines.FirstOrDefault(l => SamePage(l, p))?.Text ??
        sharedLines.FirstOrDefault(l => SamePage(l, p))?.Text ?? p.Text;

    private void PreviewOriginal(PcModNpc n, int index)
    {
        previewTitle.Text = n.Removed ? "Removed NPC" : n.Trigger == "silent" ? "Silent NPC" : "Campaign interaction";
        if (index >= 0) previewTitle.Text += $"    /    {index + 1} of {steps.Items.Count}";
        preview.Text = steps.SelectedItem is NativeRow row ? row.Page is { } p ? NpcText(n, p) : row.Title
            : "Open Properties to change this interaction.";
    }

    private void SetNpcLine(PcModNpc n, PcModText p, string? text)
    {
        var lines = n.Lines.Where(l => !SamePage(l, p)).ToList();
        if (text != null)
        {
            PcModFiles.FitPage(text);
            lines.Add(new() { Script = p.Script, Operation = p.Operation, Page = p.Page, Text = text });
        }
        SaveNpc(n with { Lines = lines.ToArray() });
    }

    private void EditOriginal(PcModNpc n)
    {
        if (steps.SelectedItem is not NativeRow row) { EditNpc(); return; }
        if (row.Rule < 0) { OpenLinkedScript(); return; }
        int index = steps.SelectedIndex;
        if (row.Page is { } p)
        {
            var draft = Box(290, NpcText(n, p).Replace("\r", "").Replace("\n", "\r\n"), 110);
            var reset = Toggle("Use shared campaign text");
            var example = Heading("");
            example.Dock = DockStyle.None;
            example.Height = 90; example.Font = Body;
            using var dialog = Prompt($"NPC {n.Npc}   /   Keep original actions", ("Dialogue page", draft), ("Preview", example), ("Restore", reset));
            void Preview()
            {
                draft.Enabled = !reset.Checked;
                try
                {
                    example.Text = reset.Checked ? sharedLines.FirstOrDefault(l => SamePage(l, p))?.Text ?? p.Text
                        : draft.Text.Replace("\r", "") == NpcText(n, p) ? NpcText(n, p) : PcModFiles.FitPage(draft.Text);
                    example.ForeColor = TextColor;
                }
                catch (InvalidDataException ex) { example.Text = ex.Message; example.ForeColor = Gold; }
                ((Button)dialog.AcceptButton!).Enabled = example.ForeColor != Gold;
            }
            draft.TextChanged += (_, _) => Preview();
            reset.CheckedChanged += (_, _) => Preview();
            Preview();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            if (!reset.Checked && draft.Text.Replace("\r", "") == NpcText(n, p).Replace("\r", "")) return;
            SetNpcLine(n, p, reset.Checked ? null : draft.Text.Replace("\r", ""));
        }
        else
        {
            var rule = Definition(n).Rules[row.Rule];
            if (rule.Kind == "message") { EditNpc(); return; }
            var flag = Number(0, 255, n.RuleFlags.GetValueOrDefault(row.Rule, rule.Value));
            using var dialog = Prompt($"NPC {n.Npc}   /   {rule.Kind}", ("Quest flag", flag));
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var flags = new Dictionary<int, int>(n.RuleFlags) { [row.Rule] = (int)flag.Value };
            SaveNpc(n with { RuleFlags = flags });
        }
        ShowSteps(index);
    }
}
