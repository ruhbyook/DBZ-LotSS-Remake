using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void VerifyTunnels(string output,string path,Action<bool,string> check,Action<string> capture)
    {
        int initial = cursor;
        Navigate("Campaign 0");
        var town = PcModMap.Create("town",Field!,false,1032,1368);
        var cave = town with { Id = "cave", Interior = true };
        Commit(story with { Maps = [town,cave] });
        RefreshMaps("Campaign 0");
        var originals = tunnels.Originals.Values.ToArray();
        check(originals.Length == 72 && originals.Count(t => t.Image != null) == 24,"Tunnel inventory mismatch.");
        var hidden = originals.Select(t => t with { Removed = true }).ToArray();
        PcModStoryBook.Compile(content.CampaignData,story with { Tunnels = hidden });
        var empty = new PcTunnelNetwork(content.CampaignData,hidden);
        foreach (var t in originals)
        {
            check(empty.On(t.From.Map).Length == 0 && empty.Markers(t.From.Map).Length == 0,"Hidden opening is still present.");
            var other = tunnels.Mate(t);
            check(other == null || tunnels.Mate(other) == t,"Ambiguous reverse route for " + t.From);
        }
        check(tunnels.Mate(tunnels.Ends["warp-10-1"]) == null,"One-way campaign exit incorrectly paired.");
        var first = tunnels.Ends["warp-0-0"];
        var opposite = tunnels.Mate(first)!;
        var field = new PcTunnelPoint("Campaign 0",1032,1368);
        var landing = new PcTunnelPoint("town",120,88);
        void Confirm(PcModTunnel? end,string action,PcTunnelPoint point,string? destination = null,
            bool oneWay = false,string? snapshot = null)
        {
            using var dialog = TunnelDialog(point,end);
            var boxes = dialog.Controls.OfType<StudioPicker>().ToArray();
            int i = 0;
            if (end != null)
            {
                boxes[i++].SelectedItem = action;
                check(boxes[0].Text == action,"Missing tunnel command " + action);
            }
            if (destination != null) boxes[i].SelectedItem = destination;
            boxes[i+1].SelectedIndex = oneWay ? 1 : 0;
            if (action == "Change entrance graphic") boxes[i+2].SelectedIndex = 1;
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(dialog);
            if (snapshot != null)
            {
                using var pic = new Bitmap(dialog.Width,dialog.Height);
                dialog.DrawToBitmap(pic,new(Point.Empty,dialog.Size));
                pic.Save(Path.Combine(output,snapshot+".png"));
            }
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        }
        void Place(PcTunnelPoint p)
        {
            check(placing != null && maps.Text == p.Map,"Destination map or tool lost before placement.");
            CenterOn(p.X,p.Y);
            previous = -1;
            PaintAt(new MouseEventArgs(MouseButtons.Left,1,Origin.X+p.X*Unit/16,Origin.Y+p.Y*Unit/16,0));
            check(placing == null,"Placement did not finish.");
        }
        addTunnel.PerformClick();
        check(mode.SelectedIndex == 8 && exits.Checked,"Tunnels did not show exits.");
        CenterOn(first.From.X,first.From.Y);
        capture("tunnels");
        Confirm(first,"Change destination",first.From,"town",snapshot:"tunnel-dialog");
        check(CancelTunnel() && maps.Text == first.From.Map && story.Tunnels == null,"Cancel wrote changes.");
        Confirm(first,"Move this end",first.From);
        Place(field);
        var moved = tunnels.Ends[first.Id];
        check(moved.From == field && tunnels.Mate(moved)?.To == field &&
            ExitAt(864/16*Columns+856/16) == null,"Moving the entrance left an old trigger or return.");
        SaveChanges();
        using (var movedGame = Program.LoadGameContent(path))
        {
            movedGame.ApplyMod(root,PcModTools.ReadPng);
            var session = PcSession.New(movedGame,skipOpening:true);
            var state = session.State;
            state.TestAssisted = true;
            state.X=first.From.X; state.Y=first.From.Y;
            session.Move(0,0);
            check(state.Map == 0 && movedGame.Data.FieldMarkers!.Maps[0].Any(m => m.X == field.X) &&
                !movedGame.Data.FieldMarkers.Maps[0].Any(m => m.X == first.From.X) &&
                movedGame.CampaignData.FieldMarkers!.Maps[0].Any(m => m.X == first.From.X),"Moved artwork or old trigger leaked.");
            state.X=field.X; state.Y=field.Y+8;
            session.Move(0,-1);
            check(state.Map == 2 && state.X == first.To.X && state.Y == first.To.Y,"Moved campaign entrance failed.");
            for (int i=0;i<24 && state.Map==2;i++) session.Move(0,1);
            check(state.Map == 0 && state.X == field.X && state.Y == field.Y,"Directional exit did not follow the move.");
            session = PcSession.Restore(movedGame,session.Save());
            session.Move(0,0);
            check(session.State.Map == 0,"Returning to the field retriggered the moved entrance.");
        }
        Confirm(moved,"Restore original",field);
        check(story.Tunnels == null,"Restoring a move left a patch.");
        Confirm(first,"Remove both ends",first.From);
        check(tunnels.Ends[first.Id].Removed && tunnels.Ends[opposite.Id].Removed && listedEnds.Length == 2,
            "Pair removal lost the restore list.");
        Undo(false);
        check(story.Tunnels == null,"Undo did not restore the pair.");
        Undo(true);
        foreach (var id in new[]{first.Id,opposite.Id})
        {
            var end = tunnels.Ends[id];
            Navigate(end.From.Map);
            Confirm(end,"Restore original",end.From);
        }
        check(story.Tunnels == null && tunnels.Mate(first) == opposite,"Restored ends no longer paired.");
        Navigate(first.From.Map);
        Confirm(first,"Change entrance graphic",first.From);
        check(tunnels.Ends[first.Id].Image != first.Image,"Appearance edit failed.");
        Undo(false);
        Confirm(first,"Change destination",first.From,"town");
        Place(landing);
        var back = tunnels.On("town").Single();
        check(tunnels.Mate(back)?.Id == first.Id && tunnels.Ends[opposite.Id].Removed &&
            back.To == opposite.To,"Redirect did not replace the old return.");
        FollowExit(back);
        check(Field?.Id == 0,"Failed to follow a custom exit.");
        FollowExit(tunnels.Ends[first.Id]);
        check(Field == null && Area.Id == "town","Failed to follow a campaign exit.");
        Confirm(back,"Remove this end",landing);
        check(tunnels.On("town").Length == 0 && tunnels.Ends[first.Id].To == landing,"Single removal deleted both ends.");
        Undo(false);
        Navigate(field.Map);
        Confirm(null,"",field,"town");
        bool invalid = false;
        try { PlaceTunnel(new("town",town.StartX,town.StartY)); } catch (InvalidDataException) { invalid = true; }
        check(invalid && placing != null,"The custom spawn was accepted as an entrance.");
        bool blocked = false;
        try { PlaceTunnel(landing); } catch (InvalidDataException) { blocked = true; }
        check(blocked && placing != null,"Overlapping tunnel was accepted.");
        var second = landing with { X = 184 };
        Place(second);
        capture("tunnel-project");
        var last = landing with { X = 56 };
        Confirm(null,"",last,"cave");
        Place(last with { Map = "cave" });
        var fromCave = second with { Map = "cave" };
        Confirm(null,"",fromCave,field.Map,oneWay:true);
        var exit = field with { X = 1080 };
        Place(exit);
        check(tunnels.On(field.Map).All(t => t.From != exit),"One-way exit created a return.");
        SaveChanges();
        var zip = Path.Combine(output,"tunnels.zip");
        library.Export(root,zip);
        var imported = new PcModLibrary(Path.Combine(output,"tunnel-import"),content.CampaignData);
        var installed = imported.DirectoryFor(imported.Install(zip));
        check(imported.Validate(installed).Revision == library.Validate(root).Revision,"Tunnel export changed the project.");
        using var test = Program.LoadGameContent(path);
        test.ApplyMod(installed,PcModTools.ReadPng);
        var game = PcSession.New(test,skipOpening:true);
        game.State.TestAssisted = true;
        void Walk(int x,int y)
        {
            game.State.X=x; game.State.Y=y+8;
            game.Move(0,-1);
        }
        bool At(PcTunnelPoint p) => (game.State.ModLocation?.Id ?? "Campaign " + game.State.Map) == p.Map &&
            game.State.X == p.X && game.State.Y == p.Y;
        game.State.X=first.From.X; game.State.Y=first.From.Y;
        game.Move(0,0);
        check(At(landing),"Original entrance did not lead into the mod.");
        game = PcSession.Restore(test,game.Save());
        game.Move(0,1);
        check(game.State.ModLocation?.Id == "town","Restoring inside a tunnel bounced back.");
        for (int i=0;i<8;i++) game.Move(0,1);
        for (int i=0;i<2;i++) game.Move(0,-1);
        check(At(opposite.To),"Wrong return to original campaign entrance.");
        Walk(field.X,field.Y);
        check(At(second),"Added campaign trigger failed.");
        _ = PcFieldRenderer.Render(game);
        Walk(last.X,last.Y);
        check(At(last with { Map = "cave" }),"Project to project travel failed.");
        Walk(fromCave.X,fromCave.Y);
        check(At(exit) && game.State.ModTunnelContact == null,"One-way project exit failed.");
        _ = PcFieldRenderer.Render(PcSession.Restore(test,game.Save()));
        while (cursor > initial) Undo(false);
        SaveChanges();
        exits.Checked = false;
    }
}
