using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private readonly StudioPicker tunnelList = Pick(240);
    private readonly ToolStripItem addTunnel;
    private PcTunnelNetwork tunnels = null!;
    private PcModTunnel[] listedEnds = [];
    private sealed record TunnelPlacement(PcModTunnel Source, bool Moving, bool TwoWay, string? ReturnImage);
    private TunnelPlacement? placing;

    private void RefreshTunnels()
    {
        tunnels = new(content.CampaignData,story.Tunnels);
        addTunnel.Enabled = Field == null || Field.Id < 48;
        listedEnds = tunnels.Ends.Values.Where(t => t.From.Map == maps.Text).ToArray();
        tunnelList.Items.Clear();
        tunnelList.Visible = listedEnds.Length > 0;
        if (listedEnds.Length == 0) return;
        tunnelList.Items.Add($"Edit tunnels   /   {listedEnds.Length}");
        foreach (var t in listedEnds)
        {
            string label = t.Removed ? "Removed" : tunnels.Mate(t) != null ? "Two-way" : "One-way";
            tunnelList.Items.Add($"{label}   ({t.From.X}, {t.From.Y})   to   {t.To.Map}");
        }
        tunnelList.SelectedIndex = 0;
    }

    private void PickTunnel()
    {
        if (tunnelList.SelectedIndex < 1) return;
        var end = listedEnds[tunnelList.SelectedIndex-1];
        tunnelList.SelectedIndex = 0;
        mode.SelectedIndex = 8;
        placing = null;
        CenterOn(end.From.X,end.From.Y);
        using var dialog = TunnelDialog(end.From,end);
        dialog.ShowDialog(this);
    }

    internal bool CancelTunnel()
    {
        if (placing == null) return false;
        var origin = placing.Source.From;
        Navigate(origin.Map);
        CenterOn(origin.X,origin.Y);
        return true;
    }

    private PcModTunnel? ExitAt(int cell)
    {
        if (cell < 0 || Room != null) return null;
        int x = cell % Columns * 16 + 8, y = cell / Columns * 16 + 8;
        var ends = tunnels.On(maps.Text);
        return ends.FirstOrDefault(t => t.From.Near(x,y)) ??
            ends.FirstOrDefault(t => t.Image != null && Math.Abs(t.From.X-x) <= 8 &&
                t.From.Y-y is > 8 and <= 24 && content.CampaignData.FieldMarkers!.Images[t.Image].Image.Height > 8);
    }

    private void FollowExit(PcModTunnel t)
    {
        Navigate(t.To.Map);
        EventId = null;
        ShowSteps();
        CenterOn(t.To.X,t.To.Y);
        canvas.Invalidate();
    }

    private void ClickTunnel(int cell,int x,int y)
    {
        if (!addTunnel.Enabled) { Status.Text = "Use Houses for campaign rooms."; return; }
        var point = new PcTunnelPoint(maps.Text,x,y);
        if (placing != null) { PlaceTunnel(point); return; }
        var old = ExitAt(cell);
        using var dialog = TunnelDialog(old?.From ?? point,old);
        dialog.ShowDialog(this);
    }

    // Only store differences from the campaign. One edit includes both ends in history.
    private void SaveTunnels(PcTunnelPoint focus,params PcModTunnel[] changes)
    {
        var edits = (story.Tunnels ?? []).ToDictionary(t => t.Id);
        foreach (var t in changes)
        {
            var original = tunnels.Originals.GetValueOrDefault(t.Id);
            edits.Remove(t.Id);
            if (t.Removed)
            {
                if (original != null) edits[t.Id] = original with { Removed = true };
            }
            else if (t != original) edits[t.Id] = t;
        }
        var next = story with { Tunnels = edits.Count > 0 ? edits.Values.ToArray() : null };
        library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
        RefreshMaps(focus.Map);
        CenterOn(focus.X,focus.Y);
        exits.Checked = true;
        Status.Text = "Tunnel updated. Double-click an exit to follow it. Ctrl+Z undoes the change.";
    }

    private void PlaceTunnel(PcTunnelPoint target)
    {
        var plan = placing!;
        var source = plan.Source;
        var mate = tunnels.Mate(source);
        var changes = new List<PcModTunnel>();
        if (plan.Moving)
        {
            changes.Add(source with { From = target });
            if (mate != null) changes.Add(mate with { To = target });
        }
        else
        {
            changes.Add(source with { To = target });
            if (mate != null) changes.Add(mate with { Removed = true });
            if (plan.TwoWay)
            {
                string key = mate != null && mate.From.Map == target.Map ? mate.Id : NewTunnelId(source.Id);
                changes.Add(new(key,target,tunnels.ReturnPoint(source),plan.ReturnImage));
            }
        }
        SaveTunnels(target,changes.ToArray());
    }

    private string NewTunnelId(string? reserved = null) =>
        Enumerable.Range(1,tunnels.Ends.Count+2).Select(i => "tunnel-" + i)
            .First(id => id != reserved && !tunnels.Ends.ContainsKey(id));

    private Form TunnelDialog(PcTunnelPoint from,PcModTunnel? old)
    {
        const string add = "Add tunnel", redirect = "Change destination", move = "Move this end",
            paint = "Change entrance graphic", remove = "Remove this end", both = "Remove both ends",
            restore = "Restore original";
        var mate = old == null ? null : tunnels.Mate(old);
        var original = old == null ? null : tunnels.Originals.GetValueOrDefault(old.Id);
        var actions = new List<string>();
        if (old == null) actions.Add(add);
        else if (!old.Removed)
        {
            actions.AddRange([redirect,move,paint,remove]);
            if (mate != null) actions.Add(both);
        }
        if (original != null && original != old) actions.Add(restore);
        var action = Pick(240,actions.ToArray());
        var choices = story.Maps.Select(m => m.Id).Concat(campaign.Where(m => m.Id < 48).Select(m => "Campaign " + m.Id)).ToArray();
        var destination = Pick(240,choices);
        destination.SelectedItem = old?.To.Map ?? choices.FirstOrDefault(m => m != from.Map) ?? from.Map;
        var directions = Pick(240,"Two-way (add a return)","One-way");
        directions.SelectedIndex = old != null && mate == null ? 1 : 0;
        var bank = content.CampaignData.FieldMarkers;
        var images = bank?.Images.Keys.ToList() ?? [];
        int cave = 0;
        var names = images.Select(id => bank!.Images[id].Image.Height <= 8 ? "Ground opening" :
            id.StartsWith("field/marker/0/") ? "Earth cave" : "Namek cave " + ++cave).Append("No graphic").ToArray();
        var art = Pick(240,names);
        var back = Pick(240,names);
        int Style(string? id) => id == null ? images.Count : images.IndexOf(id);
        art.SelectedIndex = old == null ? 0 : Style(old.Image);
        back.SelectedIndex = mate?.Image == null ? (old?.Image == null ? 0 : art.SelectedIndex) : Style(mate.Image);
        string? ImageOf(StudioPicker p) => images.ElementAtOrDefault(p.SelectedIndex);
        var preview = new Panel { Height = 84, BackColor = Ink };
        var note = Note(""); note.AutoSize = false; note.Height = 64;
        var rows = new List<(string,Control)>();
        if (old != null)
        {
            var current = Note(old.Removed ? "Removed from this project" : $"To {old.To}");
            current.AutoSize = false; current.Height = 36;
            rows.Add(("Current route",current));
            rows.Add(("Action",action));
        }
        rows.AddRange([("Destination map",destination),("Travel",directions),("Entrance",art),
            ("Return",back),("Preview",preview),("Next step",note)]);
        var form = Prompt($"Tunnel   /   {from}",rows.ToArray());
        preview.Paint += (_,e) =>
        {
            Pixels(e.Graphics);
            void ShowArt(string? id,int x,string label)
            {
                x = S(x);
                if (id != null)
                {
                    e.Graphics.FillRectangle(Brushes.LightSteelBlue,x-S(32),S(3),S(64),S(54));
                    var item = bank!.Images[id];
                    using var bmp = BitmapOf(item.Pixels,item.Image.Width,item.Image.Height);
                    e.Graphics.DrawImage(bmp,x-S(item.Image.Width),S(30-item.Image.Height),S(item.Image.Width*2),S(item.Image.Height*2));
                }
                TextRenderer.DrawText(e.Graphics,label,Small,new Rectangle(x-S(70),S(59),S(140),S(21)),Muted,
                    TextFormatFlags.HorizontalCenter);
            }
            ShowArt(action.Text == restore ? original!.Image : ImageOf(art),72,"Entrance");
            if (back.Enabled) ShowArt(ImageOf(back),218,"Return");
        };
        void Update()
        {
            bool route = action.Text is add or redirect;
            if (action.Text == move && old != null && art.SelectedIndex != Style(old.Image))
                art.SelectedIndex = Style(old.Image);
            destination.Enabled = directions.Enabled = route;
            art.Enabled = route || action.Text == paint;
            back.Enabled = route && directions.SelectedIndex == 0;
            note.ForeColor = Muted;
            note.Text = action.Text switch
            {
                move => "Confirm, then click the new tile. Esc cancels." +
                    (mate != null ? " The paired return will follow." : ""),
                paint => "Only this entrance changes. Travel stays the same.",
                remove => mate == null ? "Remove this entrance from the project." : "The other end stays open as a one-way route.",
                both => $"Remove this entrance and the return at {mate!.From}.",
                restore => $"Restore this end at {original!.From}. Its original destination is {original.To}.",
                _ => "Confirm, then click the landing tile. Esc cancels." +
                    (mate != null ? " This replaces the existing return." : back.Enabled ? " A return will be placed there." : "")
            };
            preview.Invalidate();
        }
        foreach (var box in new[] {action,art,back,directions}) box.SelectedIndexChanged += (_,_) => Update();
        Update();
        form.FormClosing += (_,e) =>
        {
            if (form.DialogResult != DialogResult.OK) return;
            try
            {
                switch (action.Text)
                {
                    case remove: SaveTunnels(from,old! with { Removed = true }); break;
                    case both: SaveTunnels(from,old! with { Removed = true },mate! with { Removed = true }); break;
                    case restore:
                        if (mate != null && original!.From != from)
                            SaveTunnels(original.From,original,mate with { To = tunnels.ReturnPoint(original) });
                        else SaveTunnels(original!.From,original);
                        break;
                    case paint: SaveTunnels(from,old! with { Image = ImageOf(art) }); break;
                    default:
                        bool moving = action.Text == move;
                        var source = old == null ? new PcModTunnel(NewTunnelId(),from,from,ImageOf(art)) :
                            moving ? old : old with { Image = ImageOf(art) };
                        if (!moving) Navigate(destination.Text);
                        if (old != null && !moving && old.To.Map == maps.Text) CenterOn(old.To.X,old.To.Y);
                        mode.SelectedIndex = 8;
                        exits.Checked = true;
                        placing = new(source,moving,directions.SelectedIndex == 0,ImageOf(back));
                        Hint(); canvas.Invalidate();
                        break;
                }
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
