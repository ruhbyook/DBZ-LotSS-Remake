using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

var root = Path.Combine(Path.GetTempPath(), "lotss-mod-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
void Write<T>(string file, T value) => File.WriteAllText(Path.Combine(root, file), JsonSerializer.Serialize(value, PcModFiles.Json));
void Reset()
{
    Write("mod.json", new PcModManifest { Id = "test-mod", Name = "Test mod", SkipOpening = true });
    Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Hp = 120 }], Levels = [new() { Curve = 0, Level = 1, Ki = 30 }] });
    Write("dialogue.json", new PcModDialogue { Intro = ["Hello from a mod!"], Replacements = [new() { Script = 4, Operation = 0, Page = 0, Text = "New words." }] });
    Write("sprites.json", new PcModSprites { Replacements = [new() { Image = "hero", File = "hero.png" }] });
    File.WriteAllBytes(Path.Combine(root, "hero.png"), [1, 2, 3, 4]);
}
PcGameData Data() => new()
{
    Actors = [new(0, "Hero", 0, 1, 60, 10, 100, 8, 0, 0, default, [])],
    Curves = [new(0, "Hero", [new(1, 60, 10, 100, 0, 0), new(2, 70, 12, 150, 100, 0)])],
    Messages = [new(4, [new("text", Pages: [new(null, "Old words.")]), new("event", 8)])],
    Images = [new("hero", "hero.rgba", 1, 1, 0, 0, new string('0', 64))]
};
PcModPackage Prepare(PcGameData data) => PcModFiles.Prepare(data, root, (_, _, _) => [1, 2, 3, 255]);
void Refuse(Action edit, string name)
{
    Reset(); var data = Data(); var before = JsonSerializer.Serialize(data); edit();
    try { Prepare(data); throw new Exception("Accepted: " + name); }
    catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException) { checks++; }
    Check(JsonSerializer.Serialize(data) == before, "A failed mod partially changed the game: " + name);
}
try
{
    Reset(); var data = Data(); var before = JsonSerializer.Serialize(data); var plan = Prepare(data);
    Check(JsonSerializer.Serialize(data) == before, "Preparation changed the original data.");
    plan.ApplyTo(data);
    Check(data.Actor(0).Hp == 120 && data.Curves[0].Levels[0].Ki == 30, "Stats were not applied.");
    Check(data.Messages[0].Operations[0].Pages![0].Text == "New words." && data.Messages[0].Operations[1].Value == 8, "Dialogue edits changed events.");
    Check(plan.IntroScript == 5 && data.Messages.Last().Operations[0].Pages![0].Text == "Hello from a mod!", "Intro was not installed.");
    Check(plan.Images["hero"].SequenceEqual(new byte[] { 1, 2, 3, 255 }), "Sprite bytes were not retained.");
    Check(plan.Revision.Length == 64, "Mod revision missing.");
    Refuse(() => File.WriteAllText(Path.Combine(root, "stats.json"), "{oops"), "broken JSON");
    Refuse(() => File.WriteAllText(Path.Combine(root, "stats.json"), "{\"hps\":123}"), "unknown/typo field");
    Refuse(() => Write("mod.json", new PcModManifest { Id = "../escape", Name = "Bad" }), "unsafe id");
    Refuse(() => Write("mod.json", new PcModManifest { Id = "test", Name = "Test", FormatVersion = 2 }), "unknown format");
    Refuse(() => Write("mod.json", new PcModManifest { Id = "test", Name = "Test", Stats = "../outside.json" }), "path traversal");
    Refuse(() => Write("mod.json", new PcModManifest { Id = "test", Name = "Test", Stats = Path.Combine(root, "stats.json") }), "absolute path");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 999, Hp = 1 }] }), "unknown actor");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Hp = 0 }] }), "zero HP");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Ki = -1 }] }), "negative KI");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Bp = long.MaxValue }] }), "BP overflow");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Defense = 256 }] }), "defense overflow");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0 }] }), "empty edit");
    Refuse(() => Write("stats.json", new PcModStats { Actors = [new() { Id = 0, Hp = 1 }, new() { Id = 0, Hp = 2 }] }), "duplicate actor");
    Refuse(() => Write("stats.json", new PcModStats { Levels = [new() { Curve = 99, Level = 1, Hp = 1 }] }), "unknown curve");
    Refuse(() => Write("stats.json", new PcModStats { Levels = [new() { Curve = 0, Level = 50, Hp = 1 }] }), "unknown level");
    Refuse(() => Write("stats.json", new PcModStats { Levels = [new() { Curve = 0, Level = 1, Experience = 101 }] }), "decreasing XP");
    Refuse(() => Write("dialogue.json", new PcModDialogue { Replacements = [new() { Script = 4, Operation = 1, Page = 0, Text = "Hello" }] }), "event overwrite");
    Refuse(() => Write("dialogue.json", new PcModDialogue { Replacements = [new() { Script = 99, Operation = 0, Page = 0, Text = "Hello" }] }), "unknown script");
    Refuse(() => Write("dialogue.json", new PcModDialogue { Replacements = [new() { Script = 4, Operation = 0, Page = 9, Text = "Hello" }] }), "unknown page");
    Refuse(() => Write("dialogue.json", new PcModDialogue { Intro = [new string('x', 25)] }), "word overflow");
    Refuse(() => Write("dialogue.json", new PcModDialogue { Intro = ["one\ntwo\nthree\nfour"] }), "page overflow");
    Refuse(() => Write("sprites.json", new PcModSprites { Replacements = [new() { Image = "missing", File = "hero.png" }] }), "unknown image");
    Refuse(() => Write("sprites.json", new PcModSprites { Replacements = [new() { Image = "hero", File = "missing.png" }] }), "missing PNG");
    Reset();
    try { PcModFiles.Prepare(Data(), root, (_, _, _) => [1]); throw new Exception("Accepted incorrect pixel length."); }
    catch (InvalidDataException) { checks++; }
    Check(PcModFiles.FitPage("Scout\n\"Move!\"") == "Scout\n\u201cMove!\u201d", "Straight quotes did not resolve to game glyphs.");
    Check(PcModFiles.FitPage("\"Wait!\" \"What's that?\"") == "\u201cWait!\u201d \u201cWhat's that?\u201d", "Repeated quotes or apostrophe changed.");
    Check(PcModFiles.FitPage("\u201cHello\u201d") == "\u201cHello\u201d", "Existing typographic quotes changed.");
    Check(PcModFiles.FitPage("A few words that wrap across the page correctly.").Split('\n').All(l => l.Length <= 24), "Word wrapping failed.");
    Write("active.json", new PcModFiles.Selection { Mod = "test-mod" });
    Check(PcModFiles.Select(root) == Path.Combine(root, "test-mod"), "Active mod selection failed.");
    Check(PcModFiles.Select(root, disabled: true) is null, "Disabling mods failed.");
    Check(PcModFiles.Select(root, "other-mod") == Path.Combine(root, "other-mod"), "Explicit selection failed.");
    ContentModuleTests.Run(Check);

    Reset();
    Write("mod.json", new PcModManifest { Id = "kit", Name = "Story kit", SkipOpening = true,
        Story = "story.json", Characters = "characters.json", Animations = "animations.json" });
    var campaign = Data();
    campaign.Maps.Add(new() { Id = 0, Width = 512, Height = 512,
        Regions = [new(0, 512, 0, 512, 0, 1, [9])] });
    campaign.Encounters.Add(new(9, [0]));
    var scene = new PcModStory([], [new(["Incoming!"], Opponent: "visitor", Level: 2), new(["Bye"])]);
    var visitor = new PcModCharacter("visitor", "Visitor", 9, "test.png", ["idle", "bolt"],
        [new(2, 45, 0, 235, 8, 6, "zap")]);
    var key = new PcModKey("idle", 8, 190, 110, Projectile: new("bolt", 180, 110, 60, 110));
    Write("story.json", scene);
    Write("characters.json", new[] { visitor });
    File.WriteAllBytes(Path.Combine(root, "test.png"), [0]);
    void Move(PcModKey frame) => Write("animations.json", new[] { new PcModAnimation("zap", [frame]) });
    PcModPackage Load(byte color = 255) => PcModFiles.Prepare(campaign, root, (_, width, height) =>
    {
        var pixels = new byte[width * height * 4];
        pixels[0] = color; pixels[3] = 255;
        return pixels;
    });
    Move(key);
    var kit = Load();
    Check(kit.Story!.Events["after-namek"][0].Encounter == 9, "No campaign encounter bound.");
    Check(kit.Revision != Load(200).Revision, "Sheet edits did not change revision.");
    Move(key with { Frames = 12 });
    Check(kit.Revision != Load().Revision, "Motion edits did not change revision.");
    void RejectKit(string reason)
    {
        try { Load(); throw new Exception("Accepted invalid " + reason); }
        catch (InvalidDataException) { checks++; }
    }
    foreach (var invalid in new[] { key with { Pose = "missing" }, key with { Sound = "missing" },
        key with { Frames = 0 }, key with { Shake = 9 }, key with { Projectile = new("bad", 10, 10, 20, 20) } })
    {
        Move(invalid);
        RejectKit("keyframe");
    }
    Move(key);
    Write("characters.json", new[] { visitor with { Poses = ["idle", "idle"] } });
    RejectKit("duplicate pose");
    Write("characters.json", new[] { visitor with { Sheet = "../outside.png" } });
    RejectKit("sheet path");
    Write("characters.json", new[] { visitor });
    Write("story.json", scene with { AfterNamek = [new(["Incoming!"], Opponent: "visitor", Level: 3), new(["Bye"])] });
    RejectKit("level");
    var room = PcModMap.Create("shed",campaign.Maps.Single(),true,256,256);
    var choice = new PcModStoryStep(["Go inside?"]) { Yes="inside", No="end" };
    var enter = new PcModStoryStep(["Hello!"]) { Label="inside",Travel=room.Id };
    var branch = new PcModStory([], [choice,enter]) { Maps=[room] };
    Write("story.json",branch);
    Check(Load().Story!.Scripts.Count==2,"A branch did not compile.");
    foreach (var bad in new [] { choice with {No=null}, choice with {Yes="absent"},
        choice with {Next="inside"}, choice with {Travel="unknown"}, choice with {Pages=["a\nb\nc"]},
        choice with {Cue=new("bad",0,0,0,0,99)}, enter with {Next="inside"} })
    {
        Write("story.json",branch with { AfterNamek=[bad,enter] });
        RejectKit("branch or cutscene");
    }
    var large=PcModMap.Create("field",campaign.Maps.Single(),false,256,256,width:32,height:24,fly:true);
    var arrival=enter with { Chapter="two", Travel="field", Arrival=new(440,280), SetFlag="arrived" };
    var extension=branch with { Maps=[large], AfterNamek=[choice,arrival], Campaign=[
        new("warning",1,"before",[new(["Stop!"]) { IfFlag="arrived", Otherwise="end" }]),
        new("skip",2,"skip",[],SetQuest:11)
    ] };
    Write("story.json",extension);
    Check(Load().Story!.Scripts.Count==3,"Chapter and field hook did not compile.");
    foreach(var bad in new[] {
        extension with { Maps=[large with {Width=17}] },
        extension with { Maps=[large with {Interior=true}] },
        extension with { AfterNamek=[arrival with { Arrival=new(800,280) }] },
        extension with { AfterNamek=[arrival with { IfFlag="missing" }] },
        extension with { AfterNamek=[arrival with { SetFlag="quest:1" }] },
        extension with { Campaign=[new("bad",1,"skip",[arrival])] },
        extension with { Campaign=[new("bad",1,"before",[arrival])] },
        extension with { Campaign=[new("bad",1,"replace",[],SetQuest:256)] },
        extension with { Heroes=[new(0,"Alias",[])] },
        extension with { AfterNamek=[arrival with { Join=new(0,128,1) }] }
    })
    {
        Write("story.json",bad);
        RejectKit("invalid story extension");
    }
    Write("story.json",branch with { Maps=[room with { FlightOrigin=new(0,0) }] });
    RejectKit("indoor takeoff");
    Write("story.json",branch with { Maps=[room with { Interior=false, FlightOrigin=new(-16,0) }] });
    RejectKit("off-map flight origin");
    foreach (var item in new PcModScenery[] {
        new("missing", 32, 32, 8, 8), new("hero", 256, 0, 8, 8),
        new("hero", 48, 48, -1, 8), new("hero", room.StartX, room.StartY, 8, 8) })
    {
        Write("story.json",branch with { Maps=[room with { Scenery=[item] }] });
        RejectKit("scenery");
    }
    room.Tiles[0]=int.MaxValue;
    Write("story.json",branch);
    RejectKit("map tile");
    Write("story.json",scene);
    Write("characters.json",new[]{ visitor with {Ai="bogus"} });
    RejectKit("AI");
    Write("characters.json",new[]{ visitor });
    Write("animations.json",new[]{new PcModAnimation("zap",[key],KiCost:1)});
    RejectKit("no affordable move");
    Check(campaign.Actor(0).Name == "Hero" && campaign.Messages.Count == 1, "Authoring modified campaign data.");
    Console.WriteLine($"Mod checks passed ({checks} assertions); no ROM, assets, game window or audio device.");
}
finally
{
    // This directory is a new, private test fixture created above.
    if (Path.GetFileName(root).StartsWith("lotss-mod-tests-", StringComparison.Ordinal)) Directory.Delete(root, true);
}
