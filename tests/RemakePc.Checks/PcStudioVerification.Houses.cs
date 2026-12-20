using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void VerifyHouses(string output, string path, Action<bool,string> check, Action<string> capture)
    {
        int initial = cursor;
        exits.Checked = true;
        int count = 0;
        foreach (var m in campaign.Where(m => m.Objects.Any(o => o.Enterable)))
        {
            Navigate("Campaign " + m.Id);
            foreach (var obj in m.Objects.Where(o => o.Enterable))
            {
                if (!content.CampaignData.Rooms.Any(r => r.ExteriorMap == m.Id && r.Door == obj.Id)) continue;
                var b = BuildingAt(obj.Y/16*Columns + obj.X/16);
                if (b != null) b = SharedDoors(b).SingleOrDefault(d => d.Room?.Door == obj.Id);
                check(b?.Room?.Door == obj.Id, $"Missing door {obj.Id} on map {m.Id}.");
                FollowBuilding(b!);
                check(Door == obj.Id && Field?.Id == b!.Room!.Map, $"Wrong room for door {obj.Id}.");
                if (obj.Id == 0) capture("kame-room");
                var exit = Buildings().FirstOrDefault(d => d.Return);
                check(exit != null, $"Missing return for door {obj.Id}.");
                FollowBuilding(exit!);
                check(Field?.Id == m.Id && !Dirty, "Following a door edited the project.");
                count++;
            }
        }
        check(count == 138, "Missing original building links.");
        File.WriteAllText(Path.Combine(output,"house-count.txt"),count.ToString());
        Navigate("Campaign 0");
        var field = Field!;
        string image = field.Objects.Single(o => o.Id == 2).Image!;
        var inside = NewInterior("house-1",content.CampaignData.Map(56));
        foreach (int id in HouseLayouts)
        {
            var template = NewInterior("house",content.CampaignData.Map(id));
            check(template.Blocked[0] && !template.Blocked[8+9*16] && !template.Blocked[8+11*16],
                $"Check walls and exit for layout {id}.");
        }
        var ground = (from y in Enumerable.Range(85,30).Select(i=>i*16+8)
                      from x in Enumerable.Range(60,40).Select(i=>i*16+8)
                      where !field.Objects.Any(o => Math.Abs(x-o.X)<120 && Math.Abs(y-o.Y)<64)
                         && !field.Npcs.Any(n => Math.Abs(x-n.X)<120 && Math.Abs(y-n.Y)<64)
                         && Enumerable.Range(-4,13).All(i => Enumerable.Range(-2,8).All(j =>
                            PcFieldTerrain.AllowsTerrain(field,x+i*8,y+j*8,false,0)))
                      select new Point(x,y)).First();
        int px = ground.X, py = ground.Y;
        var house = new PcModHouse(0,null,px,py,image,inside.Id,null);
        var second = house with { X = px+48, Interior = null, Door = 0 };
        addHouse.PerformClick();
        check(mode.SelectedIndex == 7,"House tool inactive.");
        using (var dialog = HouseDialog(px,py,null))
        {
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(dialog);
            using var pic = new Bitmap(dialog.Width,dialog.Height);
            dialog.DrawToBitmap(pic,new(Point.Empty,dialog.Size));
            pic.Save(Path.Combine(output,"add-house.png"));
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        }
        check(story.Houses?.Single()==house,"Confirm did not create the pictured house.");
        inside = story.Maps.Single();
        Undo(false);
        check(!Dirty && story.Houses == null && story.Maps.Length == 0,"House undo left a room behind.");
        Undo(true);
        check(story.Houses?.Single()==house && story.Maps.Single()==inside,"House redo lost the link.");
        void LinkExisting(PcModHouse link, int selection)
        {
            using var dialog = HouseDialog(link.X,link.Y,null);
            _ = dialog.Handle;
            dialog.Controls.OfType<StudioPicker>().ElementAt(1).SelectedIndex = selection;
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
            check(story.Houses?.Contains(link) == true,"Confirm lost the selected destination.");
        }
        LinkExisting(second,2);
        var blocked = inside with { Blocked = [..inside.Blocked] };
        blocked.Blocked[11*16+8] = true;
        bool refused = false;
        try { PcModStoryBook.Compile(content.CampaignData,story with { Maps = [blocked] }); }
        catch (InvalidDataException) { refused=true; }
        check(refused,"Blocked interior exit accepted.");
        capture("houses");
        FollowBuilding(BuildingAt(py/16*Columns+px/16)!);
        check(Field == null && Area.Id == inside.Id,"Did not enter project room.");
        capture("house-room");
        FollowBuilding(Buildings().Single(b=>b.Return));
        check(Field?.Id == 0,"Did not leave project room.");
        bool rejected = false;
        try { SaveHouse(null,house,null); } catch (InvalidDataException) { rejected=true; }
        check(rejected && story.Houses?.Length == 2,"Overlapping house accepted.");
        var town = PcModMap.Create("town",field,false,px,py);
        Commit(story with { Maps = [..story.Maps,town] });
        RefreshMaps("town");
        var third = house with { Map=null,Location="town",X=120,Y=88 };
        LinkExisting(third,1);
        FollowBuilding(Buildings().Single());
        FollowBuilding(Buildings().Single());
        check(Field == null && Area.Id == "town","Shared room returned to the wrong exterior in Studio.");
        SaveChanges();
        using var test = Program.LoadGameContent(path);
        test.ApplyMod(root,PcModTools.ReadPng);
        var zip = Path.Combine(output,"houses.zip");
        library.Export(root,zip);
        var imported = new PcModLibrary(Path.Combine(output,"house-import"),content.CampaignData);
        check(imported.Validate(imported.DirectoryFor(imported.Install(zip))).Revision == library.Validate(root).Revision,
            "House links changed on export.");
        foreach (var h in new[] { house,second,third })
        {
            var game = PcSession.New(test,skipOpening:true);
            var s = game.State;
            s.TestAssisted = true;
            if (h.Location != null) s.ModLocation = new(h.Location,new(s.Map,s.X,s.Y,s.Facing));
            s.X=h.X; s.Y=h.Y+PcModHouse.Threshold+6;
            var outside = PcFieldRenderer.Render(game);
            using (var picture = StudioUi.BitmapOf(outside,256,outside.Length / 1024))
                picture.Save(Path.Combine(output,$"field-house-{h.X}.png"));
            for (int i=0;i<7;i++) game.Move(0,-1);
            check(s.ModHouse == h && s.ModLocation?.Id == h.Interior && s.RoomDoor == h.Door,
                $"Walking did not enter {h} at {s.X},{s.Y}.");
            game = PcSession.Restore(test,game.Save());
            check(game.State.ModHouse == h,"Save lost house origin.");
            _ = PcFieldRenderer.Render(game);
            for (int i=0;i<36 && game.State.ModHouse != null;i++) game.Move(0,1);
            s=game.State;
            check(s.ModHouse == null && s.RoomDoor == null && s.ModLocation?.Id == h.Location &&
                s.X == h.X && s.Y == h.Y+PcModHouse.Threshold,$"Wrong house return {h} at {s.X},{s.Y}.");
        }
        SaveHouse(third,null,null);
        check(story.Houses!.Length==2 && story.Maps.Contains(inside),"Removal lost a shared interior.");
        SaveHouse(second,null,null);
        SaveHouse(house,null,null);
        VerifyCampaignHouses(output,path,px,py,inside,check,capture);
        while(cursor>initial) Undo(false);
        SaveChanges();
        exits.Checked = false;
    }
}
