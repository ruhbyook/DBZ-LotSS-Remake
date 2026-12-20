using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Update, rename and delete against disposable folders. A local folder stands
// in for the Recycle Bin and another for the player's saves.
internal sealed partial class PcModStudio
{
    internal static void VerifyProjects(PcContent content, string output, Action<bool, string> check)
    {
        var area = Path.Combine(output, "projects");
        var saves = Path.Combine(area, "saves");
        var bin = Directory.CreateDirectory(Path.Combine(area, "recycled")).FullName;
        var discarded = new List<string>();
        void Recycle(string path)
        {
            discarded.Add(Path.GetFullPath(path));
            Directory.Move(path, Path.Combine(bin, discarded.Count + " " + Path.GetFileName(path)));
        }
        PcModLibrary Library(string name) => new(Path.Combine(area, name), content.CampaignData) { Discard = Recycle, SavesRoot = saves };
        string Export(PcModLibrary from, string folder, string zip)
        {
            zip = Path.Combine(area, zip);
            from.Export(from.DirectoryFor(folder), zip);
            return zip;
        }
        bool Refused(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
        }

        // Details live in mod.json and show in lists. The ID never changes.
        var source = Library("source");
        var dir = source.DirectoryFor(source.Create(content, "Keeper", "keeper", ProjectTemplate.Island));
        source.Describe(dir, " Keeper ", "1.0", "Tester", "Line one\r\nLine two");
        var described = source.List().Single();
        check(described is { Name: "Keeper", Id: "keeper", Version: "1.0", Author: "Tester", Description: "Line one\nLine two" } &&
            described.Credits == "v1.0   /   by Tester", "Project details were not saved.");
        var revision = source.Validate(dir).Revision;
        check(Refused(() => source.Describe(dir, "Keeper", "1 0", null, null)) &&
            Refused(() => source.Describe(dir, "Keeper", null, new string('a', 81), null)) &&
            Refused(() => source.Describe(dir, " ", null, null, null)) &&
            source.Validate(dir).Revision == revision, "Invalid project details were saved.");
        var first = Export(source, "keeper", "keeper-1.0.zip");
        source.Describe(dir, "Keeper Deluxe", "1.1", "Tester", null);
        var second = Export(source, "keeper", "keeper-1.1.zip");
        var latest = source.Validate(dir).Revision;
        var other = Export(source, source.Create(content, "Other", "other", ProjectTemplate.Island), "other.zip");
        var cased = Library("cased");
        var shouting = Export(cased, cased.Create(content, "Keeper", "Keeper", ProjectTemplate.Island), "shouting.zip");

        // An update replaces the files in the same folder. Saves and the default stay.
        var library = Library("mods");
        check(library.Install(first) == "keeper", "First install failed.");
        var folder = library.DirectoryFor("keeper");
        library.Activate("keeper");
        var save = Path.Combine(PcModTools.SaveDirectory("keeper", false, saves), "latest.pcsave.json");
        var test = Path.Combine(PcModTools.SaveDirectory("keeper", true, saves), "latest.pcsave.json");
        foreach (var file in new[] { save, test })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "{}");
        }
        File.WriteAllText(Path.Combine(folder, "notes.txt"), "old");
        check(Refused(() => library.Install(second)), "A ZIP with an installed ID was added without asking.");
        string? question = null;
        check(library.Install(second, (installed, incoming) => { question = UpdateQuestion(installed, incoming); return false; }) == null &&
            library.List().Single().Version == "1.0" && discarded.Count == 0, "Declining the update changed the mod.");
        check(question?.StartsWith("Replace Keeper (version 1.0) with Keeper Deluxe (version 1.1) from this ZIP?") == true,
            "Unexpected update question: " + question);
        check(UpdateQuestion(library.List().Single(), new PcModManifest { Id = "keeper", Name = "Keeper", Version = "0.9" })
            .StartsWith("This ZIP holds an older version."), "An older ZIP was not flagged.");
        check(Refused(() => library.Install(shouting, (_, _) => true)) && library.List().Single().Version == "1.0",
            "A ZIP whose ID differs only in case replaced the mod.");
        check(Refused(() => library.Install(other, (_, _) => true, "keeper")) && library.List().Count() == 1,
            "Update from ZIP installed a different mod.");
        check(library.Install(second, (_, _) => true) == "keeper", "Update failed.");
        check(library.Validate(folder).Revision == latest && !File.Exists(Path.Combine(folder, "notes.txt")),
            "The update did not replace the old files.");
        check(library.DefaultFolder == "keeper" && File.Exists(save) && File.Exists(test), "The update lost saves or the default choice.");
        check(discarded.Count == 1 && Path.GetFileName(discarded[0]).StartsWith("keeper (before update ") &&
            !PcModFiles.ValidId(Path.GetFileName(discarded[0])) && library.List().Count() == 1, "The old version did not go to the Recycle Bin.");

        // Delete clears the default and keeps saves unless asked.
        library.Delete("keeper", false);
        check(!Path.Exists(folder) && discarded[^1] == Path.GetFullPath(folder) && library.DefaultFolder == null &&
            File.Exists(save) && File.Exists(test), "Delete lost saves or left the default choice.");
        check(library.Install(first) == "keeper" && File.Exists(save), "Reinstalling after a delete failed.");
        library.Delete("keeper", true);
        check(!File.Exists(save) && !File.Exists(test) && discarded.Count == 5, "Delete with saves left them behind.");

        // Studio: update the open project, rename it, then delete it from the start page.
        check(library.Install(first) == "keeper" && library.Install(other) == "other", "Studio projects were not installed.");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        File.WriteAllText(save, "{}");
        using var studio = new PcModStudio(content, false, true, "keeper", Path.Combine(area, "mods"));
        studio.library.Discard = Recycle;
        studio.library.SavesRoot = saves;
        studio.WindowState = FormWindowState.Normal;
        studio.ClientSize = StudioUi.S(new Size(1060, 640));
        void Prepare(Control c)
        {
            _ = c.Handle;
            foreach (Control child in c.Controls) Prepare(child);
            c.PerformLayout();
        }
        void Capture(Control c, string name)
        {
            Prepare(c);
            using var image = new Bitmap(c.Width, c.Height);
            c.DrawToBitmap(image, new(Point.Empty, c.Size));
            image.Save(Path.Combine(output, name + ".png"));
        }
        DialogResult Confirm(Form dialog, string capture, Action fill)
        {
            Prepare(dialog);
            fill();
            Capture(dialog, capture);
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
            return dialog.DialogResult;
        }
        studio.InitializeForChecks("keeper");
        check(studio.selected?.Version == "1.0" && studio.manage.Enabled && studio.manage.AccessibleName == "Project actions",
            "The project menu is missing.");
        studio.pickZip = () => second;
        studio.answer = text => { question = text; return true; };
        studio.UpdateProject();
        check(studio.selected is { Folder: "keeper", Name: "Keeper Deluxe", Version: "1.1" } && studio.Current != null &&
            question!.Contains("Keeper Deluxe") && studio.status.Text.StartsWith("Updated Keeper Deluxe to version 1.1") &&
            File.Exists(save), "Studio did not update the open project.");
        var page = studio.Current;
        TextBox Box(Form dialog, string name) => StudioVerificationChildren(dialog).OfType<TextBox>().Single(b => b.AccessibleName == name);
        studio.present = dialog => Confirm(dialog, "project-details", () =>
        {
            Box(dialog, "Name").Text = "Keeper Gold";
            Box(dialog, "Version").Text = "2.0";
            Box(dialog, "Description").Text = "Guard the island.\r\nA test project.";
        });
        studio.ProjectDetails();
        check(studio.selected is { Name: "Keeper Gold", Version: "2.0", Description: "Guard the island.\nA test project." } &&
            studio.projects.Text == "Keeper Gold" && studio.Text.StartsWith("Keeper Gold") && studio.Current == page &&
            PcModFiles.Read<PcModManifest>(folder, "mod.json").Id == "keeper", "Renaming did not update the project.");
        var named = library.Validate(folder).Revision;
        studio.present = dialog => Confirm(dialog, "project-details-invalid", () => Box(dialog, "Version").Text = "two point oh");
        studio.ProjectDetails();
        check(library.Validate(folder).Revision == named && studio.selected?.Version == "2.0", "Invalid details were saved.");
        Capture(studio, "projects");
        studio.NewProject();
        check(studio.start != null, "New project did not open the start page.");
        Capture(studio, "projects-start");
        CheckBox? remove = null;
        studio.present = dialog => Confirm(dialog, "project-delete", () =>
        {
            remove = StudioVerificationChildren(dialog).OfType<CheckBox>().Single();
            check(!remove.Checked && ((Button)dialog.AcceptButton!).Text.Trim() == "Delete", "Delete would remove saves by default.");
        });
        int before = discarded.Count;
        studio.start!.DeleteSelected();
        check(remove != null && !Path.Exists(folder) && discarded.Count == before + 1 && File.Exists(save), "Studio delete failed or lost saves.");
        check(studio.selected == null && studio.start != null && !studio.manage.Enabled &&
            studio.projects.Items.Cast<PcModLibrary.Entry>().Select(e => e.Id).SequenceEqual(["other"]),
            "Studio still offered the deleted project.");
    }

    private static IEnumerable<Control> StudioVerificationChildren(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in StudioVerificationChildren(child)) yield return nested;
        }
    }
}
