using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;
using Lesson = DbzLotss.RemakePc.PcStudioTutorial.Lesson;

namespace DbzLotss.RemakePc;

// The lesson edits ordinary project files. A copy with its own ID plays as a regular mod.
internal sealed class PcStudioTutorial : Panel
{
    internal const string Id = "studio-tutorial";
    internal static void Install(PcContent game, string mods, string? sagaZip)
    {
        var library = new PcModLibrary(mods, game.CampaignData);
        if (sagaZip != null && library.Install(sagaZip) != "android-saga")
            throw new InvalidDataException("Expected The Android Saga archive.");
        library.Create(game, "Studio Tutorial", Id, ProjectTemplate.Island);
        PcWorkshop.Install(game, library);
    }

    private readonly Label title = new() { Font = Strong, ForeColor = Gold };
    private readonly Label help = new() { Font = Body, ForeColor = TextColor };
    private readonly Button action, toggle;
    private readonly PcModStory original;
    private bool collapsed, tested;
    internal enum Lesson { Question, Arrival, Island, Block, Trail, Return, Route, Keeper, Battle, Victory, Payout, Music, Save, Test, Share, OtherPage, Custom }
    internal Lesson Step { get; private set; }

    internal PcWorkshop? Workshop { get; set; }
    internal void Present(string heading, string instruction, string button)
    {
        title.Text = heading;
        help.Text = instruction;
        action.Text = button;
        action.BackColor = button.StartsWith("Playtest") ? Green : Blue;
    }

    internal bool Guiding => !collapsed;
    internal Button Shortcut => action;
    internal StudioPointer? Pointer { get; set; }
    internal PcModMap Island => original.Maps[0];
    internal int Trail { get; private set; }
    internal int Pond { get; private set; } = -1;

    protected override void Dispose(bool disposing)
    {
        if (disposing) { CancelTest(); Pointer?.Dispose(); }
        base.Dispose(disposing);
    }

    internal PcStudioTutorial(PcModStory original, Action<Lesson> go)
    {
        Name = "tutorial";
        this.original = original;
        Dock = DockStyle.Top;
        BackColor = Color.FromArgb(25, 44, 68);
        action = Tool("", () => go(Step), Blue);
        toggle = Tool("Hide guide", () =>
        {
            collapsed = !collapsed;
            LayoutGuide();
            if (collapsed) Pointer?.HidePointer(); else Pointer?.Track();
        });
        foreach (var b in new[] { action, toggle }) b.AutoSize = false;
        Controls.AddRange([title, help, action, toggle]);
        // LayoutGuide works in display pixels: scale the controls first, then let it place them.
        Fit(this);
        Resize += (_, _) => LayoutGuide();
        LayoutGuide();
    }

    private void LayoutGuide()
    {
        Height = S(collapsed ? 34 : 74);
        title.Bounds = new(S(collapsed ? 18 : 184), S(8), Math.Max(0, Width - S(300)), S(20));
        help.Bounds = new(S(184), S(30), Math.Max(0, Width - S(300)), S(40));
        help.Visible = action.Visible = !collapsed;
        action.Bounds = new(S(18), S(18), S(148), S(36));
        toggle.Bounds = new(Width - S(110), S(collapsed ? 2 : 18), S(98), S(collapsed ? 30 : 36));
        toggle.Text = collapsed ? "Show guide" : "Hide guide";
    }

    internal void UpdateLesson(PcMapEditor? map)
    {
        if (map?.Dirty == true) { CancelTest(); tested = false; }
        if (map != null) map.Guide = this;
        Step = Next(map);
        var (heading, instruction, button) = Step switch
        {
            Lesson.Question => ("Island Rescue    /    Part 1 of 2    /    1. Answer a distress call",
                "Goal: rescue a stranded keeper and earn a bounty. At the pod south of Kame House, ask “Answer the SOS?” Yes goes to go. No ends the event.", "Edit question"),
            Lesson.Arrival => ("Island Rescue    /    2. Tell the player where to look",
                "Step 2 runs only on Yes. Keep the label go and Travel first on first-map. Write a clue like “The keeper is north of the pod.”", "Edit arrival"),
            Lesson.Island => ("Island Rescue    /    3. Mark the trail with a pond",
                "Right-click the highlighted water to copy it. Paint the marked grass east of the trail. Keep the path north from the pod clear. Ctrl+Z undoes a stroke.", "Show island"),
            Lesson.Block => ("Island Rescue    /    4. Keep feet dry",
                "Painting only changes the picture. Choose Block and click your pond. Red marks blocked tiles. Walkable clears a block.", "Select Block"),
            Lesson.Trail => ("Island Rescue    /    Reopen the north path",
                "The north path is blocked. Choose Walkable and clear the highlighted tile. If you painted water here, use Ctrl+Z to undo the paint and try east of the path.", "Clear path"),
            Lesson.Return => ("Island Rescue    /    5. Let players leave at any time",
                "Write a return message like “Back to Kame House.” Give it the step label home. Keep Travel first on return so nobody gets stranded.", "Edit farewell"),
            Lesson.Route => ("Island Rescue    /    6. Check the route before adding the keeper",
                "F5 starts a test. Choose New Game, walk south and press H at the pod. Try No, then Yes. Check the pond and return via the island pod. Close the game to continue.", "Test route   F5"),
            Lesson.Keeper => ("Island Rescue    /    Part 2 of 2    /    1. Place the stranded keeper",
                "Click Place keeper, then the marked tile north of the landing. Name the event keeper. Check the sprite preview and keep Talk on. Leave Repeat off for a single rescue.", "Place keeper"),
            Lesson.Battle => ("Island Rescue    /    2. Defend the keeper",
                "Write a plea for help. Choose a weak Base battle for a new party. Set Next to Following step so victory reaches the rescue.", "Edit battle"),
            Lesson.Victory => ("Island Rescue    /    3. Remember the win",
                "Write the keeper's reply, like “I'm safe! Collect your pay at the pod.” Set flag to safe. The pod can now tell whether you won.", "Edit victory"),
            Lesson.Payout => ("Island Rescue    /    4. Pay once at the exit",
                "Insert a step before home. Needs flag: safe. Otherwise: home. Clear flag: safe. Use Rewards to award 50 Zeni. The next step still takes everyone home.", "Edit payout"),
            Lesson.Music => ("Island Rescue    /    5. Give the island its own sound",
                "Use Map tools → Music and sound. Choose Map / first-map, then a track such as Outdoor (late). Pick Arrival under On entry for a sound that plays once.", "Choose music"),
            Lesson.Save => ("Island Rescue    /    6. Save and check the mission",
                "Ctrl+S validates your edits. Leaving early goes straight home. Winning unlocks the payment, which clears safe to prevent repeat claims.", "Save and check"),
            Lesson.Test => ("Island Rescue    /    7. Test both endings",
                "F5 → New Game. Press H at the south pod. Leave early once, then return, talk to the keeper and win. Check your Zeni before and after the pod. Visit again to test for double pay.", "Playtest   F5"),
            Lesson.Share => ("Island Rescue    /    Publish your own copy",
                "Click Make a copy. Give it your own name, click Create project, then Export ZIP from the copy. Try adding a second island or a cutscene next.", "Make a copy"),
            Lesson.OtherPage => ("Studio Tutorial     /     Back to the island",
                "This lesson uses the Maps tab. You can come back to this editor later.", "Open Maps"),
            _ => ("Studio Tutorial     /     Custom project",
                "The island, entrance or exit has changed. Use Undo or History to recover the lesson, or keep editing and test your own story.", "Check project")
        };
        title.Text = heading;
        help.Text = instruction;
        action.Text = button;
        action.BackColor = Step is Lesson.Test or Lesson.Route ? Green : Blue;
    }

    private Lesson Next(PcMapEditor? map)
    {
        if (map == null) return Lesson.OtherPage;
        var story = map.WorkingStory;
        var island = story.Maps.FirstOrDefault(m => m.Id == "first-map");
        var entry = story.Field.FirstOrDefault(e => e.Id == "entrance");
        var exit = story.Field.FirstOrDefault(e => e.Id == "exit");
        if (island == null || entry?.Steps.Length is not >= 2 || exit?.Steps.Length is not >= 1)
            return Lesson.Custom;
        if (entry.Steps[0].Pages.SequenceEqual(original.Field[0].Steps[0].Pages)
            || entry.Steps[0].Yes != "go" || entry.Steps[0].No != "end") return Lesson.Question;
        if (entry.Steps[1].Pages.SequenceEqual(original.Field[0].Steps[1].Pages)
            || entry.Steps[1].Label != "go" || entry.Steps[1].Travel != "first-map") return Lesson.Arrival;
        var baseline = original.Maps[0];
        if (island.Width != baseline.Width || island.Height != baseline.Height) return Lesson.Custom;
        var water = baseline.Tiles[6 * island.Width + 3];
        Pond = -1;
        for (int i = 0; i < island.Tiles.Length; i++)
        {
            if (i % island.Width == 9 || island.Tiles[i] != water || baseline.Blocked[i] || baseline.Tiles[i] == water) continue;
            Pond = i;
            if (!island.Blocked[i]) return Lesson.Block;
        }
        for (int row = 5; row <= 9; row++)
        {
            int cell = row * island.Width + 9;
            if (island.Blocked[cell]) { Trail = cell; return Lesson.Trail; }
        }
        if (Pond < 0) return Lesson.Island;
        var home = exit.Steps[^1];
        if (home.Pages.SequenceEqual(original.Field[1].Steps[0].Pages)
            || home.Travel != "return" || home.Label != "home") return Lesson.Return;
        var keeper = story.Field.FirstOrDefault(e => e.Id == "keeper");
        if (keeper == null) return routeTested ? Lesson.Keeper : Lesson.Route;
        if (keeper.Location != island.Id || keeper.Trigger != "talk" || keeper.Repeat || keeper.Steps.Length == 0) return Lesson.Custom;
        if (keeper.Steps[0].Next != null || keeper.Steps[0].Encounter == null || keeper.Steps[0].Pages.SequenceEqual(["Hello!"])) return Lesson.Battle;
        if (keeper.Steps.Length != 2 || exit.Steps.Length > 2) return Lesson.Custom;
        if (keeper.Steps[1].SetFlag != "safe" || keeper.Steps[1].Pages.SequenceEqual(["We made it!"])) return Lesson.Victory;
        if (exit.Steps.Length == 1 || exit.Steps[0] is not
            { IfFlag: "safe", Otherwise: "home", ClearFlag: "safe", Reward.Zeni: > 0, Travel: null, Next: null }
            || exit.Steps[0].Pages.SequenceEqual(["Hello!"])) return Lesson.Payout;
        if (story.Audio?.Any(a => a.Target == "Map / first-map" && a.Music != null && a.Effect != null) != true)
            return Lesson.Music;
        return map.Dirty ? Lesson.Save : tested ? Lesson.Share : Lesson.Test;
    }

    private bool routeTested;
    internal (string Id, int Index)? TargetStep => Step switch
    {
        Lesson.Question => ("entrance", 0),
        Lesson.Arrival => ("entrance", 1),
        Lesson.Return => ("exit", 0),
        Lesson.Battle => ("keeper", 0),
        Lesson.Victory => ("keeper", 1),
        Lesson.Payout => ("exit", 0),
        _ => null
    };

    private System.Threading.EventWaitHandle? completion;
    private System.Windows.Forms.Timer? poll;
    internal void CancelTest()
    {
        poll?.Dispose();
        poll = null;
        completion?.Dispose();
        completion = null;
    }

    internal void PrepareTest(System.Diagnostics.ProcessStartInfo start, Action refresh)
    {
        CancelTest();
        string? goal = Workshop != null ? (Workshop.Ready ? "storm" : null) :
            Step == Lesson.Test ? "rescue" : Step == Lesson.Route ? "route" : null;
        if (goal == null) return;
        completion = PcTutorialRun.Prepare(start, goal);
        poll = new() { Interval = 250 };
        poll.Tick += (_, _) => { if (PollTest()) refresh(); };
        poll.Start();
    }

    internal bool PollTest()
    {
        if (completion?.WaitOne(0) != true) return false;
        CancelTest();
        if (Workshop != null) Workshop.Completed();
        else if (Step == Lesson.Route) routeTested = true;
        else if (Step == Lesson.Test) tested = true;
        return true;
    }
}

internal sealed partial class PcModStudio
{
    private PcStudioTutorial? tutorial;
    private void AttachTutorial()
    {
        tutorial = new PcStudioTutorial(library.StarterIsland(), step =>
        {
            if (tutorial?.Workshop is { } advanced) { advanced.Go(); return; }
            switch (step)
            {
                case Lesson.Trail: MapTool(m => m.ShowTrail()); break;
                case Lesson.Keeper: MapTool(m => m.PlaceKeeper()); break;
                case Lesson.Route: Play(); break;
                case Lesson.Island: MapTool(m => m.ShowIsland(false)); break;
                case Lesson.Block: MapTool(m => m.ShowIsland(true)); break;
                case Lesson.Question or Lesson.Arrival or Lesson.Return or Lesson.Battle or Lesson.Victory or Lesson.Payout:
                    MapTool(m => m.EditLesson()); break;
                case Lesson.Save: SavePage(); break;
                case Lesson.Test: Play(); break;
                case Lesson.Music: MapTool(m => m.IslandMusic()); break;
                case Lesson.Share:
                    NewProject();
                    start?.PrepareTutorialCopy();
                    break;
                case Lesson.OtherPage: OpenPage("Maps"); break;
                default: ReviewProject(); break;
            }
        });
        if (selected?.Id == PcWorkshop.Id)
            tutorial.Workshop = new PcWorkshop(tutorial, Root, package!.Manifest,
                OpenPage, SavePage, Play, () => { NewProject(); start?.PrepareTutorialCopy(); });
        editor.Controls.Add(tutorial);
        editor.Controls.SetChildIndex(tutorial, editor.Controls.Count - 2);
        var guide = tutorial;
        guide.Pointer = new StudioPointer(editor, () =>
        {
            var target = LocateGuide(guide);
            // A guided step in the project column brings the column back.
            if (target is { } t && !ProjectsShown && explorer.Contains(t.Control)) ShowProjects(true);
            return target;
        });
    }

    private StudioPointer.Target? LocateGuide(PcStudioTutorial guide)
    {
        if (!guide.Guiding || start != null || page == null || page.IsDisposed) return null;
        if (guide.Workshop is { } advanced) return advanced.Target(tabs, save, play);
        switch (guide.Step)
        {
            case Lesson.Save: return new(save, "Save your edits");
            case Lesson.Music: return new(guide.Shortcut, "Open Music and sound");
            case Lesson.Route: return new(play, "Test the trip");
            case Lesson.Test: return new(play, "Test your rescue");
            case Lesson.OtherPage: return new(tabs["Maps"], "Back to Maps");
            case Lesson.Share: return new(guide.Shortcut, "Make a copy");
            case Lesson.Custom: return null;
        }
        if (page is not PcMapEditor map) return null;
        if (map.LessonTarget(guide) is { } target) return target;

        // A collapsed or filtered tree can hide an event. The guide shortcut
        // still opens exactly the same editor in that case.
        string? key = guide.Step switch {
            Lesson.Question or Lesson.Arrival => "Events/entrance",
            Lesson.Return => "Events/exit",
            Lesson.Battle or Lesson.Victory => "Events/keeper",
            Lesson.Island => "Maps/first-map",
            _ => null
        };
        if (key != null && tree.Nodes.Find(key, true).FirstOrDefault() is { } node &&
            node.Parent?.IsExpanded == true && node.Bounds.Width > 0 && tree.ClientRectangle.Contains(node.Bounds))
            return new(tree, "Open " + node.Text, node.Bounds, true);
        return new(guide.Shortcut, guide.Shortcut.Text);
    }

    private void UpdateTutorial()
    {
        if (tutorial?.Workshop is { } advanced && page != null)
        {
            page.Workshop = advanced;
            advanced.Update(page);
        }
        else tutorial?.UpdateLesson(page as PcMapEditor);
    }
}

internal sealed partial class PcMapEditor
{
    internal PcStudioTutorial? Guide { get; set; }

    internal StudioPointer.Target? LessonTarget(PcStudioTutorial guide)
    {
        if (guide.TargetStep is { } target)
        {
            if (guide.Step == Lesson.Payout) return new(guide.Shortcut, "Set up the reward");
            if (EventId != target.Id) return null;
            if (collapsed) return new(toggleSteps, "Show event steps");
            int n = guide.Step == Lesson.Return ? Sequence.Length - 1 : target.Index;
            if (steps.SelectedIndex == n) return new(editAction, $"Edit step {n+1}");
            if (steps.Items.Count > n && steps.ClientRectangle.IntersectsWith(steps.GetItemRectangle(n)))
                return new(steps, $"Select step {n+1}", steps.GetItemRectangle(n));
            return new(guide.Shortcut, guide.Shortcut.Text);
        }
        if (index < 0 || Field != null || Area.Id != "first-map") return null;
        StudioPointer.Target? Tile(int cell, string hint)
        {
            var tile = new Rectangle(Origin.X + cell % Columns * Unit, Origin.Y + cell / Columns * Unit, Unit, Unit);
            return canvas.ClientRectangle.Contains(tile) ? new(canvas, hint, tile) : null;
        }
        if (guide.Step == Lesson.Trail && mode.SelectedIndex == 3)
            return Tile(guide.Trail, "Make walkable") ?? new StudioPointer.Target(guide.Shortcut, "Center island");
        if (guide.Step == Lesson.Keeper && mode.SelectedIndex == 5)
            return Tile(5 * Columns + 9, "Place keeper here") ?? new StudioPointer.Target(guide.Shortcut, "Center island");
        if (guide.Step == Lesson.Block)
        {
            if (mode.SelectedIndex != 2)
            {
                var block = rail.Controls[2];
                var visible = Rectangle.Intersect(rail.ClientRectangle, block.Bounds);
                return visible.Width >= S(18) && visible.Height >= S(18)
                    ? new(rail, "Choose Block", visible, true) : new(guide.Shortcut, "Select Block");
            }
            return Tile(guide.Pond, "Click to block") ?? new StudioPointer.Target(guide.Shortcut, "Find pond");
        }
        if (guide.Step != Lesson.Island) return null;
        bool sampled = mode.SelectedIndex == 1 && brush == guide.Island.Tiles[6 * Columns + 3];
        // The starter crop has sea to the west and a clearing above the exit.
        return (sampled ? Tile(6 * Columns + 10, "Click to paint") : Tile(6 * Columns + 3, "Right-click water"))
            ?? new StudioPointer.Target(guide.Shortcut, "Center island");
    }

    private StudioPointer? GuideDialogue(Form dialog, int step, TextBox pages, Button apply,
        StudioPicker yes, StudioPicker no, StudioPicker travel, TextBox label, StudioPicker battle,
        TextBox set, TextBox need, StudioPicker fallback, TextBox clear, Button rewards,
        Func<PcModReward?> reward, StudioPicker next)
    {
        if (Guide is not { Guiding: true } guide) return null;
        var lesson = guide.Step;
        if (lesson == Lesson.Keeper && EventId == "keeper") lesson = Lesson.Battle;
        else if (guide.TargetStep is not { } target || target.Id != EventId ||
            step != (lesson == Lesson.Return ? Sequence.Length - 1 : target.Index)) return null;
        var (placeholder, hint) = lesson switch
        {
            Lesson.Question => ("Visit the island?", "Type your question here"),
            Lesson.Arrival => ("Here we are!", "Point north to the keeper"),
            Lesson.Return => ("Heading home.", "Write your farewell here"),
            Lesson.Battle => ("Hello!", "Ask for help against the attackers"),
            Lesson.Victory => ("We made it!", "Send the player to the pod for payment"),
            _ => ("Hello!", "Write the bounty message")
        };
        var pointer = new StudioPointer(dialog, () =>
        {
            var text = pages.Text.Trim();
            if (text.Length == 0 || text == placeholder)
                return new(pages, hint);
            switch (lesson)
            {
                case Lesson.Question:
                    if (Value(yes) != "go") return new(yes, "Choose go");
                    if (Value(no) != "end") return new(no, "Choose end");
                    break;
                case Lesson.Arrival:
                    if (Value(travel) != "first-map") return new(travel, "Choose first-map");
                    break;
                case Lesson.Return:
                    if (Optional(label) != "home") return new(label, "Type home for the return step");
                    if (Value(travel) != "return") return new(travel, "Choose return");
                    break;
                case Lesson.Battle:
                    if (Value(next) != null) return new(next, "Choose Following step");
                    if (battle.SelectedIndex <= 0) return new(battle, $"Choose group {PracticeGroup()} for a starter fight");
                    break;
                case Lesson.Victory:
                    if (Optional(set) != "safe") return new(set, "Type safe to remember victory");
                    break;
                case Lesson.Payout:
                    if (Optional(need) != "safe") return new(need, "Type safe to check for victory");
                    if (Value(fallback) != "home") return new(fallback, "Choose home to skip unpaid claims");
                    if (Optional(clear) != "safe") return new(clear, "Type safe to consume the claim");
                    if (Value(travel) != null) return new(travel, "Choose None");
                    if (Value(next) != null) return new(next, "Choose Following step");
                    if (reward() is not { Zeni: > 0 }) return new(rewards, "Set the bounty in Rewards");
                    break;
            }
            return new(apply, "Apply your changes");
        });
        dialog.Shown += (_, _) => { pages.Focus(); pages.SelectAll(); pointer.Track(); };
        return pointer;
    }

    private int PracticeGroup() => PcModStoryBook.AvailableEncounters(content.Data)
        .OrderBy(g => g.Slots.OfType<int>().Sum(i => content.Data.Actor(i).Bp)).First().Id;

    internal void ShowIsland(bool block)
    {
        Navigate("first-map");
        if (canvas.ClientSize.Height < S(320)) scale.SelectedIndex = 0;
        if (block && Guide is { Pond: >= 0 } guide)
        {
            mode.SelectedIndex = 2;
            CenterOn(guide.Pond % Columns * 16 + 8, guide.Pond / Columns * 16 + 8);
        }
        else CenterOn(Area.StartX, Area.StartY);
    }

    internal void ShowTrail()
    {
        ShowIsland(false);
        mode.SelectedIndex = 3;
    }

    internal void IslandMusic()
    {
        Navigate("first-map");
        EditSound();
    }

    internal void PlaceKeeper()
    {
        ShowIsland(false);
        mode.SelectedIndex = 5;
    }

    internal void EditLesson()
    {
        if (Guide?.TargetStep is not { } target) return;
        Navigate("@" + target.Id);
        steps.SelectedIndex = Guide.Step == Lesson.Return ? Sequence.Length - 1 : target.Index;
        bool insert = Guide.Step == Lesson.Payout && Sequence.Length == 1;
        EditStep(insert, prepend: insert);
    }
}
