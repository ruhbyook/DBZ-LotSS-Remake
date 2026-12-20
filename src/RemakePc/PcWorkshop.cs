using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using Target = DbzLotss.RemakePc.StudioPointer.Target;

namespace DbzLotss.RemakePc;

// Progress comes from the same project files and pending edits as the editors.
// No tutorial flags, actors or scripts are needed in the game runtime.
internal sealed partial class PcWorkshop
{
    internal const string Id = "studio-workshop";
    internal static void Install(PcContent game, PcModLibrary library)
    {
        library.Create(game, "Studio Tutorial 2 - Advanced", Id, ProjectTemplate.Island);
        var dir = library.DirectoryFor(Id);
        library.AddFighters(game,dir);
        var island = library.StarterIsland();
        var entry = island.Field[0];
        entry.Steps[0] = entry.Steps[0] with { Pages = ["Check the storm beacon?"] };
        entry.Steps[1] = entry.Steps[1] with { Pages = ["The beacon is silent. Check the robot to the north."] };
        var robot = new PcModFieldEvent("sentry",entry.Map,152,88,"fighter/rook/field",
            [new(["Standby."]), new(["Beacon online. Ships can see the reef again!"])])
            { Location="first-map" };
        library.SaveStory(dir,"story.json",island with { Field = [..island.Field,robot] });
    }

    private readonly PcStudioTutorial guide;
    private readonly string root;
    private readonly PcModManifest manifest;
    private readonly Action<string,string> open;
    private readonly Action save, play, copy;
    private StudioPage page = null!;
    private bool tested;
    private record Task(string Title, string Help, string Button, Action Run, Control? Focus = null);
    private Task task = null!;
    private PcModCharacter[] cast = [];
    private PcModAnimation[] moves = [];
    private PcModStory story = null!;
    private bool pending;

    internal PcWorkshop(PcStudioTutorial guide, string root, PcModManifest manifest,
        Action<string,string> open, Action save, Action play, Action copy)
    {
        this.guide=guide; this.root=root; this.manifest=manifest;
        this.open=open; this.save=save; this.play=play; this.copy=copy;
    }

    internal void Update(StudioPage active)
    {
        if (page != active || pending && !active.Dirty)
        {
            cast = PcModFiles.Read<PcModCharacter[]>(root, manifest.Characters!);
            moves = PcModFiles.Read<PcModAnimation[]>(root, manifest.Animations!);
            story = PcModFiles.Read<PcModStory>(root, manifest.Story!);
        }
        page=active;
        pending=page.Dirty;
        if (pending) { guide.CancelTest(); tested=false; }
        task = Next();
        guide.Present("Storm Watch    /    " + task.Title, task.Help, task.Button);
    }
    internal void Go() => task.Run();
    internal bool Ready => task.Run == play;
    internal void Completed() { if (Ready) tested = true; }
    internal Target Target(Dictionary<string,Button> tabs, Button saveButton, Button playButton)
    {
        var control = task.Focus ?? (task.Run == save ? saveButton : task.Run == play ? playButton :
            tabs.GetValueOrDefault(task.Button) ?? guide.Shortcut);
        if (control is DataGridView grid && page is PcAttackEditor { ChargeColumn: int column })
        {
            var r = grid.GetCellDisplayRectangle(column,0,false);
            if (r.IsEmpty && !grid.Visible && grid.Rows.Count > 0)
                r = new(1 + (column==0 ? 0 : grid.Columns[0].Width), grid.ColumnHeadersHeight+1,
                    grid.Columns[column].Width,grid.Rows[0].Height);
            return r.Width > 10 && r.Height > 10 && r.Top >= grid.ColumnHeadersHeight &&
                grid.ClientRectangle.Contains(r) ? new(grid, task.Button, r, true) : new(guide.Shortcut,task.Button);
        }
        return new(control, task.Button, Below: control is Button tab && tabs.ContainsValue(tab));
    }

    private Task Navigate(string tab, string id, string help) => pending ? Save() :
        new("Open " + tab,help,tab,()=>open(tab,id));
    private Task Save() => new("Save this stage","Save to validate this editor and make its changes available to the other tabs. You can reopen this project later.","Save edits", save);
    private Task Tool(string title, string help, string button)
    {
        var target = ButtonNamed(page,button);
        return new(title,help,button,()=>page.UseTool(target),target);
    }
    private Task Select(string title, string id, Control picker) =>
        new(title,"Select " + id + " in the list. Use the blue shortcut to jump there.","Select "+id,()=>page.Navigate(id),picker);

    private Task Next()
    {
        var editor = page as PcCharacterEditor;
        var attacks = page as PcAttackEditor;
        var film = page as PcFilmPreview;
        var map = page as PcMapEditor;
        var fighters = editor?.WorkshopCast ?? cast;
        var spark = fighters.FirstOrDefault(c=>c.Id=="spark");
        var rook = fighters.FirstOrDefault(c=>c.Id=="rook");
        var move = (attacks?.WorkshopMoves ?? moves).FirstOrDefault(m=>m.Id=="surge");
        var script = film?.WorkshopStory ?? map?.WorkingStory ?? story;
        var scene = script.Films.FirstOrDefault(f=>f.Id=="wake");
        var actor = script.Field.FirstOrDefault(e=>e.Id=="sentry");
        if (actor?.Steps.Length is not >= 2 || rook == null)
            return new("Project changed","Restore the sentry and Rook in History or continue editing independently.","Open Maps",()=>open("Maps",""));
        if (spark == null || spark.Sheet == rook.Sheet)
        {
            if (editor == null) return Navigate("Characters",spark?.Id??"","Open Characters in the top toolbar. We'll turn Rook into Spark, the faulty guardian you must defeat to restore the island beacon.");
            if (editor.SelectedFighter != (spark?.Id??"rook")) return Select("Choose the robot",spark?.Id??"rook",editor.ActorPicker);
            if (spark == null) return Tool("1. Build the guardian",
                "Restore the storm beacon by defeating its faulty robot. Duplicate Rook. Use spark as the permanent ID and Spark as the name players see.","Duplicate");
            return Tool("2. Give Spark a new look",
                "Shift the hue by 120 or try another color. This copies all poses and the portrait. For original art, use Edit frames → Replace with a 64 × 64 PNG.","Recolor");
        }
        if (!spark.Poses.Contains("charge"))
        {
            if (editor == null) return Navigate("Characters","spark","Create a pose for the start of Spark's attack.");
            if (editor.SelectedFighter != "spark") return Select("Choose your fighter","spark",editor.ActorPicker);
            return Tool("3. Add a charge pose","Select guard and click Flash copy. Rename the new pose charge, then Apply sheet. You can also add your own transparent 64 × 64 charge.png with Add PNGs.","Edit frames");
        }
        if (editor?.Dirty == true && move == null) return Save();
        if (move == null || move.Name is null or "Ion Lance" || move.DamagePercent == 155 || move.KiCost == 8)
        {
            if (attacks == null) return Navigate("Attacks",move?.Id??"ion-lance","Copy Ion Lance. Its bolt uses a separate sprite that travels between two points during the strike.");
            if (attacks.SelectedMove != (move?.Id??"ion-lance")) return Select("Choose the projectile",move?.Id??"ion-lance",attacks.MovePicker);
            if (move == null) return Tool("4. Copy a projectile move",
                "Copy ion-lance as surge. The copy keeps the keyframes, including the bolt, its path and the impact. The original stays available to Rook.","Copy move");
            return attacks.Tune() is { } target
                ? new("5. Tune the attack","Name it Storm Surge. Try 115% damage and 4 KI. Play previews the timing. Drag the shot endpoints to change its path.",target.Hint,()=>target.Control.Focus(),target.Control)
                : Save();
        }
        if (spark.Levels[0].Attack != "surge" || spark.Levels[0].OtherAttacks?.Contains("piston") != true)
        {
            if (editor == null) return Navigate("Characters","spark","Give Spark its new attack and a free fallback for when it runs out of KI.");
            if (editor.SelectedFighter!="spark") return Select("Choose your fighter","spark",editor.ActorPicker);
            if (!editor.LoadoutReady) return Tool("6. Assign moves to level 1",
                "Set Primary to surge. Under Other moves, check piston and uncheck ion-lance. Piston costs no KI, so Spark can always fight.","Choose moves");
            return Save();
        }
        if (move.Keys[0].Pose != "charge" || move.Keys[0].Frames == 12)
        {
            if (attacks == null) return Navigate("Attacks","surge","Now that Spark owns surge, the attack editor can use the new charge pose.");
            if (attacks.SelectedMove!="surge") return Select("Select the new move","surge",attacks.MovePicker);
            if (attacks.ChargeColumn is int column)
                return new("7. Animate the charge","On row 1, set Pose to charge and change Frames from 12 to 18. Press Enter to commit, then Play to see the flash before the bolt.",
                    column==0 ? "Choose charge" : "Set frames",()=>attacks.FocusKey(column),attacks.KeyGrid);
            return Save();
        }
        if (scene == null || scene.Shots[0].Text == null || !scene.Shots[0].Actors.Any(MovingSpark))
        {
            if (film == null) return Navigate("Cutscenes",scene?.Id??"","Direct Spark's entrance. A shot controls timing and captions. An actor track controls movement.");
            if (scene == null) return Tool("8. Start a cutscene","Create wake on first-map. The initial shot is 120 frames, or two seconds at 60 fps.","New film");
            if (film.SelectedFilm != "wake") return Select("Select the film","wake",film.FilmPicker);
            if (scene.Shots[0].Text == null) return Tool("9. Write a warning","Edit shot 1. Add a caption like “Warning! Beacon offline!” Try pulse for Sound and a 12-frame fade in.","Edit shot");
            return Tool("10. Bring Spark on screen","Add an actor. Pick fighter/spark/field and Use only this. Move from (128, 116) to (152, 88). Confirm, Apply tracks and preview with Play.","Actor tracks");
        }
        var entry = script.Field.FirstOrDefault(e=>e.Id=="entrance");
        var exit = script.Field.FirstOrDefault(e=>e.Id=="exit");
        if (entry?.Steps.Length is not >= 2 || exit?.Steps.Length is not >= 1)
            return new("Missing pod","Restore entrance and exit in History.","Open Maps",()=>open("Maps",""));
        Task Repair(string id, int index, string hint) => map == null ? Navigate("Maps","@"+id,hint) :
            new("Repair the route",hint,"Edit "+id,()=>map.WorkshopEvent(false,id,index));
        if (entry.Steps[0] is not { Yes:"go", No:"end" })
            return Repair("entrance",0,"Set If Yes to go and If No to end.");
        if (entry.Steps[1] is not { Label:"go", Travel:"first-map" })
            return Repair("entrance",1,"Set the step label to go and Travel first to first-map.");
        if (exit.Steps[0].Travel!="return")
            return Repair("exit",0,"Set Travel first to return so players can get home.");
        if (actor.Repeat || actor.Steps[0].Next != null || actor.Image!="fighter/spark/field" || actor.Steps[0].Opponent!="spark" || actor.Steps[0].Film!="wake" || actor.Steps[0].Pages.SequenceEqual(["Standby."]))
        {
            if (map == null) return Navigate("Maps","@sentry","Connect the cutscene and battle to the sentry north of the landing pod.");
            if (actor.Repeat || actor.Image!="fighter/spark/field")
                return new("11. Place Spark","Edit the sentry event. Choose fighter/spark/field for Sprite. Leave Repeat off so the robot disappears after victory.","Edit sentry",()=>map.WorkshopEvent(true));
            return new("12. Connect the fight","Edit sentry step 1. Replace Standby with a challenge, select wake and spark level 1. Set Next to Following step to restore the beacon.","Link battle",()=>map.WorkshopEvent(false));
        }
        if (pending) return Save();
        return tested ? new("Share Storm Watch","Create a copy with your own name and ID. Export ZIP from the copy. Try making a second robot or adding another shot.","Make a copy",copy)
            : new("13. Defeat the guardian","F5 → New Game. Press H at the south pod. Head north on the island and talk to Spark. Check the entrance, attack and victory message, then return south.","Playtest   F5",play);
    }
    private static bool MovingSpark(PcModTrack t) => t.Poses.Contains("fighter/spark/field") &&
        (t.ToX != null && t.ToX != t.X || t.ToY != null && t.ToY != t.Y);
}

internal sealed partial class PcMapEditor
{
    internal void WorkshopEvent(bool properties, string id="sentry", int index=0)
    {
        Navigate("@"+id);
        if (properties) EditEvent(false);
        else { steps.SelectedIndex=index; EditStep(false); }
    }
}

internal sealed partial class PcCharacterEditor
{
    internal PcModCharacter[] WorkshopCast => cast.ToArray();
    internal string SelectedFighter => Actor.Id;
    internal Control ActorPicker => select;
    internal bool LoadoutReady => ranks.Rows.Count>0 && ranks.Rows[0].Cells[6].Value?.ToString()=="surge" && Extra(ranks.Rows[0]).Contains("piston");
}

internal sealed partial class PcAttackEditor
{
    internal PcModAnimation[] WorkshopMoves => moves;
    internal string SelectedMove => moves[current].Id;
    internal Control MovePicker => selector;
    internal DataGridView KeyGrid => grid;
    internal int? ChargeColumn => grid.Rows.Count==0 || grid.Rows[0].Cells[0].Value?.ToString()!="charge" ? 0 :
        !int.TryParse(grid.Rows[0].Cells[1].Value?.ToString(), out int frames) || frames==12 ? 1 : null;
    internal void FocusKey(int column)
    {
        grid.Focus();
        grid.CurrentCell=grid.Rows[0].Cells[column];
        grid.BeginEdit(true);
    }
    internal Target? Tune()
    {
        if (label.Text.Trim() is "" or "Ion Lance") return new(label,"Name the move");
        if (damage.Value==155) return new(damage,"Set damage");
        if (ki.Value==8) return new(ki,"Set KI cost");
        return null;
    }
}

internal sealed partial class PcFilmPreview
{
    internal PcModStory WorkshopStory => story;
    internal string SelectedFilm => films.Text;
    internal Control FilmPicker => films;
}
