using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed class PcCharacterTestDialog : Form
{
    private readonly PcSession session;
    private readonly List<(int Index, NumericUpDown Hp, NumericUpDown Ki, NumericUpDown Xp)> rows = [];
    private readonly Label message = new() { AutoSize = true, MaximumSize = new Size(900, 0) };
    public bool Applied { get; private set; }

    public PcCharacterTestDialog(PcSession session)
    {
        this.session = session;
        Text = "Characters — testing tools"; Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(980, 620);
        MinimumSize = new Size(1000, 500); StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label { AutoSize = true, Text = "The game is paused. Apply edits here, then save normally to keep them.\nHP changes do not trigger healing bonuses. Use a healing card in battle to test those." }, 0, 0);
        var list = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(0, 10, 0, 10) };
        root.Controls.Add(list, 0, 1);
        foreach (var p in session.CharacterTestInfo)
        {
            var box = new GroupBox { Text = $"{p.Name} — level {p.Level}", Width = 920, Height = p.Editable ? 126 : 65, Margin = new Padding(0, 0, 0, 8) };
            if (!p.Editable)
                box.Controls.Add(new Label { AutoSize = true, Location = new Point(14, 30), Text = $"HP {p.Hp}/{p.MaxHp}   Ki {p.Ki}/{p.MaxKi}   — inactive, KO or guest" });
            else
            {
                var line = new FlowLayoutPanel { Location = new Point(12, 26), Size = new Size(890, 35) };
                var hp = Number(p.Hp, 1, p.MaxHp); var ki = Number(p.Ki, 0, p.MaxKi); var xp = Number(p.Experience, 0, 0xFFFFFF, 130);
                AddField(line, $"HP / {p.MaxHp}", hp); AddField(line, $"Ki / {p.MaxKi}", ki); AddField(line, "XP", xp);
                rows.Add((p.PartyIndex, hp, ki, xp));
                var actions = new FlowLayoutPanel { Location = new Point(12, 71), Size = new Size(890, 38) };
                PcCharacterEdit Edit() => new(p.PartyIndex, (int)hp.Value, (int)ki.Value, (int)xp.Value);
                AddButton(actions, "Apply", () => Apply([Edit()]));
                AddButton(actions, "Set HP to 5", () => { hp.Value = Math.Min(5, p.MaxHp); Apply([Edit()]); });
                AddButton(actions, "Heal HP + Ki fully", () => { hp.Value = p.MaxHp; ki.Value = p.MaxKi; Apply([Edit()]); }, 160);
                var next = AddButton(actions, p.NextLevelExperience is null ? "Level cap reached" : "1 XP below next level", () =>
                { xp.Value = p.NextLevelExperience!.Value - 1; Apply([Edit()]); }, 185);
                next.Enabled = p.NextLevelExperience is > 0;
                box.Controls.Add(line); box.Controls.Add(actions);
            }
            list.Controls.Add(box);
        }
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
        footer.Controls.Add(message);
        var buttons = new FlowLayoutPanel { AutoSize = true };
        AddButton(buttons, "Apply all", () => Apply(rows.Select(p => new PcCharacterEdit(p.Index, (int)p.Hp.Value, (int)p.Ki.Value, (int)p.Xp.Value)).ToArray()));
        var close = AddButton(buttons, "Close", Close); close.DialogResult = DialogResult.Cancel; CancelButton = close;
        footer.Controls.Add(buttons); root.Controls.Add(footer, 0, 2); Controls.Add(root);
        message.Text = "XP edits leave level and stats unchanged until a normal level-up. Edits mark this save as assisted testing.";
    }
    private static NumericUpDown Number(int value, int min, int max, int width = 95) => new()
    { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), Width = width, ThousandsSeparator = true };
    private static void AddField(FlowLayoutPanel panel, string label, Control field)
    { panel.Controls.Add(new Label { AutoSize = true, Text = label, Padding = new Padding(0, 5, 0, 0) }); panel.Controls.Add(field); }
    private static Button AddButton(FlowLayoutPanel panel, string text, Action action, int width = 120)
    { var button = new Button { Text = text, Width = width, Height = 32 }; button.Click += (_, _) => action(); panel.Controls.Add(button); return button; }
    private void Apply(IReadOnlyList<PcCharacterEdit> edits)
    {
        try { session.EditCharactersForTesting(edits); Applied = true; message.ForeColor = SystemColors.ControlText; message.Text = "Applied to the current session. Close this window to continue playing."; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.IO.InvalidDataException)
        { message.ForeColor = System.Drawing.Color.Firebrick; message.Text = ex.Message; }
    }
}
