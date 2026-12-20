using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private void VerifyCampaignHouses(string output,string path,int x,int y,PcModMap inside,
        Action<bool,string> check, Action<string> capture)
    {
        var all = campaign.SelectMany(m => m.Objects.Where(o => o.Enterable &&
            content.CampaignData.Rooms.Any(r => r.ExteriorMap==m.Id && r.Door==o.Id))
            .Select(o=>PcModHouse.Original(m.Id,o))).ToArray();
        check(all.Length==138,"Unexpected original campaign door count.");
        var edits = all.Select(h=>h with { Image = h.Image == all[0].Image ? all[1].Image : all[0].Image }).ToArray();
        var hidden = all.Select(h=>h with { Removed=true }).ToArray();
        PcModStoryBook.Compile(content.CampaignData,story with { Houses = edits });
        PcModStoryBook.Compile(content.CampaignData,story with { Houses = hidden });
        foreach (var field in campaign.Where(m=>all.Any(h=>h.Map==m.Id)))
        {
            var painted = PcModHouse.ApplyEdits(field,edits);
            var removed = PcModHouse.ApplyEdits(field,hidden);
            foreach (var h in edits.Where(h=>h.Map==field.Id))
            {
                var i=Array.FindIndex(field.Objects,o=>o.Id==h.OriginalDoor);
                check(painted.Objects[i].Image==h.Image && painted.Objects[i].Enterable &&
                    removed.Objects[i].Id==h.OriginalDoor && !removed.Objects[i].Enterable &&
                    removed.Objects[i].HalfWidth==0 && removed.Objects[i].Image==null &&
                    field.Objects[i].Enterable && field.Objects[i].Image!=h.Image,"Campaign edit mutated another object.");
            }
        }
        Navigate("Campaign 0");
        var source = Field!;
        PcModHouse DoorAt(int door) => campaignHouses.Single(h => h.OriginalDoor == door);
        var original = DoorAt(0);
        void Change(int door, int action, string? target = null, bool facade = false, string? snapshot = null)
        {
            var h = DoorAt(door);
            using var dialog = HouseDialog(h.X,h.Y,h);
            var pickers = dialog.Controls.OfType<StudioPicker>().ToArray();
            pickers[0].SelectedIndex = action;
            if (facade) pickers[1].SelectedIndex = 0;
            if (target != null) pickers[2].SelectedIndex = Enumerable.Range(0,pickers[2].Items.Count)
                .Single(i => pickers[2].Items[i]!.ToString()!.Contains(target));
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(dialog);
            if (snapshot != null)
            {
                using var image = new Bitmap(dialog.Width,dialog.Height);
                dialog.DrawToBitmap(image,new(Point.Empty,dialog.Size));
                image.Save(Path.Combine(output,snapshot+".png"));
            }
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        }
        check(houseList.Items.Count == campaignHouses.Length+1,"Campaign house list incomplete.");
        CenterOn(original.X,original.Y);
        capture("original-doors");
        Change(0,1,snapshot:"move-house");
        check(movingHouse == original && CancelHouseMove() && movingHouse == null,"Cancelling a move failed.");
        Change(0,1);
        CenterOn(x,y);
        PaintAt(new MouseEventArgs(MouseButtons.Left,1,Origin.X+x*Unit/16,Origin.Y+y*Unit/16,0));
        check(DoorAt(0) == original with { X=x, Y=y } && movingHouse == null,"Move failed.");
        bool invalid = false;
        try { SaveHouse(DoorAt(0),DoorAt(0) with { X=DoorAt(1).X, Y=DoorAt(1).Y },null); }
        catch (InvalidDataException) { invalid=true; }
        check(invalid && DoorAt(0).X==x,"Overlapping campaign move accepted.");
        Undo(false);
        check(DoorAt(0) == original,"Undo did not put the house back.");
        Undo(true);
        Change(0,0,facade:true,snapshot:"edit-house");
        var moved = DoorAt(0);
        check(moved.Image != original.Image && moved.Door == 0 && moved.X == x,"Changing art changed the linked door.");
        capture("moved-house");
        Change(1,0,"Door 2   /");
        Change(2,2);
        Change(3,0,"Project   /   "+inside.Id);
        check(DoorAt(1).Door == 2 && DoorAt(2).Removed && DoorAt(3).Interior == inside.Id,"House actions lost.");
        check(!Buildings().Any(b=>b.House?.OriginalDoor==2) && houseList.Items.Cast<string>().Any(s=>s.Contains("Removed")),
            "Removed door still shown on map or missing from restore list.");
        var preview = CampaignPreview(source);
        check(preview.Objects.Single(o=>o.Id==2) is { Enterable:false,Image:null } &&
            preview.Objects.Single(o=>o.Id==0).Image==moved.Image,"Incorrect preview objects.");
        check(source.Objects.Single(o=>o.Id==0).X==original.X && source.Objects.Single(o=>o.Id==2).Enterable,"Campaign changed.");
        foreach (var door in new[] {0,1,3})
        {
            var origin = DoorAt(door);
            FollowBuilding(Buildings().Single(b=>b.House?.OriginalDoor==door));
            check(origin.Door is {} d ? Door == d : Field == null && Area.Id == inside.Id,"Wrong editor destination.");
            FollowBuilding(Buildings().Single(b=>b.Return));
            check(Field?.Id==0 && lastEntrance == origin,"Wrong editor return.");
        }
        SaveChanges();
        var zip = Path.Combine(output,"campaign-houses.zip");
        library.Export(root,zip);
        var imported = new PcModLibrary(Path.Combine(output,"campaign-house-import"),content.CampaignData);
        using var test = Program.LoadGameContent(path);
        test.ApplyMod(imported.DirectoryFor(imported.Install(zip)),PcModTools.ReadPng);
        foreach (var door in new[] {0,1,3})
        {
            var h = DoorAt(door);
            var game = PcSession.New(test,skipOpening:true);
            var s = game.State;
            s.TestAssisted = true;
            s.X=h.X; s.Y=h.Y+26;
            check(!game.VisibleObjects.Any(o=>o.Id==2) && game.VisibleObjects.Single(o=>o.Id==0) is {} obj &&
                obj.X==x && obj.Y==y && obj.Image==moved.Image,"Wrong game objects.");
            if (door==0)
            {
                var field = PcFieldRenderer.Render(game);
                using var image = StudioUi.BitmapOf(field,256,field.Length/1024);
                image.Save(Path.Combine(output,"moved-field.png"));
            }
            for (int i=0;i<24 && s.RoomDoor == null && s.ModLocation == null;i++) game.Move(0,-1);
            check(s.RoomDoor==h.Door && s.ModLocation?.Id==h.Interior,
                $"Walking into campaign door {door} failed at ({s.X},{s.Y}).");
            if (door==0) check(game.VisibleNpcs.Count>0,"Moved Kame House lost its NPCs.");
            game=PcSession.Restore(test,game.Save());
            for (int i=0;i<40 && (game.State.RoomDoor!=null || game.State.ModLocation!=null);i++) game.Move(0,1);
            s=game.State;
            check(s.Map==0 && s.RoomDoor==null && s.ModLocation==null && s.ModHouse==null && s.X==h.X &&
                s.Y == h.Y + (door==0 ? PcModHouse.Threshold : 16), $"Wrong campaign return for {door} at ({s.X},{s.Y}).");
        }
        Change(2,3,snapshot:"restore-house");
        check(!DoorAt(2).Removed && DoorAt(1).Door==2 && DoorAt(0)==moved,"Restore affected another edit.");
        foreach (int d in new[] {0,1,3}) Change(d,3);
        check(DoorAt(0)==original && story.Houses==null && story.Maps.Contains(inside) &&
            CampaignPreview(source).Objects.SequenceEqual(source.Objects),"Restore did not recover original campaign.");
    }
}
