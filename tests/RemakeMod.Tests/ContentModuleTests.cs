using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeRuntime;

internal static class ContentModuleTests
{
    internal static void Run(Action<bool, string> check)
    {
        var data = new PcGameData { Images = [new("actors/0/0", "hero", 24, 56, 0, 0, "")],
            InitialSpawn = new(0, 256, 256, 0), Maps = [new() { Id = 0, Width = 512, Height = 512, Terrain = new byte[4096] }] };
        TestStoryEvents(check);
        var original = JsonSerializer.Serialize(data);
        var module = PcContentModules.Build("training-beacon", data);
        check(JsonSerializer.Serialize(data) == original, "Module validation mutated campaign data.");
        check(module.Enemies.ContainsKey("training.volt-scout") && module.Attacks.ContainsKey("training.spark"), "New content was not registered.");
        check(module.Npcs.Length == 2 && module.Npcs.Select(n => n.Placement.Id).Distinct().Count() == 2, "Quest NPC placement collided.");
        check(module.Revision == PcContentModules.Build("training-beacon", data).Revision, "Module revision is not deterministic.");
        var player = new BattleActorRef(BattleSide.Player, 0); var enemy = new BattleActorRef(BattleSide.Opponent, 0);
        var battle = ContentBattleSession.FromPack(module.BattlePack, [module.Player.Id], ["training.volt-scout"]);
        battle.SubmitActionChoice(player, "training.spark", enemy);
        var snapshot = battle.CreateSnapshot();
        check(snapshot.Players[0].CurrentKi == 24, "Spark Bolt did not spend 6 KI.");
        check(snapshot.Opponents[0].CurrentHp == 46 && snapshot.Opponents[0].CurrentKi == 10, "Spark Bolt damage/KI drain is wrong.");
        battle = ContentBattleSession.FromSaveState(module.BattlePack, JsonSerializer.Deserialize<ContentBattleSaveState>(JsonSerializer.Serialize(battle.CreateSaveState()))!);
        check(battle.CreateSnapshot().Opponents[0].CurrentHp == 46, "Generic battle did not persist.");
        battle.SubmitActionChoice(enemy, "training.shock", player);
        check(battle.CreateSnapshot().Players[0].CurrentHp == 71, "Enemy's new attack did not execute.");
        for (var turn = 0; turn < 3; turn++) battle.SubmitActionChoice(player, "training.spark", enemy);
        check(battle.IsComplete && battle.Winner == BattleSide.Player, "New enemy cannot be defeated.");
        var poor = ContentBattleSession.FromPack(module.BattlePack, [module.Player.Id], ["training.volt-scout"]);
        poor.State.PlayerRecords[0].CurrentKi = 0;
        check(!poor.GetActionChoices(player).Single(a => a.ActionRef == "training.spark").IsAffordable, "KI affordability was not exposed.");
        try { poor.SubmitActionChoice(player, "training.spark", enemy); throw new Exception("Unaffordable move executed."); }
        catch (InvalidOperationException) { check(true, "KI refusal"); }
        var invalid = new PcContentModuleBuilder("invalid");
        new DbzLotss.RemakeRuntime.Examples.TrainingBeacon().Register(invalid);
        try { invalid.AddAttack(new("training.spark", "Duplicate", 0, 1)); throw new Exception("Duplicate id accepted."); }
        catch (InvalidDataException) { check(true, "Duplicate refusal"); }
        try { invalid.AddSprite("bad", ["##", "#"], new Dictionary<char, uint> { ['#'] = 0xFFFFFFFF }); throw new Exception("Unequal sprite rows accepted."); }
        catch (InvalidDataException) { check(true, "Sprite refusal"); }
        var missing = new PcContentModuleBuilder("missing");
        new DbzLotss.RemakeRuntime.Examples.TrainingBeacon().Register(missing);
        missing.AddEnemy(new("unknown-move", "Bad actor", 1, 0, "training/scout", ["does-not-exist"]));
        try { missing.Build(data); throw new Exception("Unknown move accepted."); }
        catch (InvalidDataException) { check(true, "Missing reference refusal"); }
        data.Images.Add(new("training/scout", "collision", 1, 1, 0, 0, ""));
        try { PcContentModules.Build("training-beacon", data); throw new Exception("Existing sprite replaced by new module."); }
        catch (InvalidDataException) { check(true, "Sprite collision refusal"); }
    }

    private static void TestStoryEvents(Action<bool, string> check)
    {
        var data = new PcGameData
        {
            Images = [new("story/departure/pod", "pod", 16, 16, 0, 0, "")],
            Maps = [new() { Id = 0, Width = 512, Height = 512,
                Regions = [new(0, 512, 0, 512, 0, 1, [0, 75])] }],
            Encounters = [new(0, [1]), new(75, [2, 3]), new(111, [4])]
        };
        var story = DbzLotss.RemakeRuntime.Examples.StoryExample.Create(new(0, 256, 256, 0));
        var pod = story.Field.Single();
        check(pod.Steps[0].Opponent == "scout", "Story lost its named opponent.");
        pod = pod with { Steps = [new(["Fight!"], 0), pod.Steps[1]] };
        var follow = pod with { Id = "transmitter", X = 320, Requires = pod.Id };
        var book = PcModStoryBook.Compile(data, story with { Field = [pod, follow] });
        check(book.Locations[follow.Id].Requires == pod.Id, "Lost story prerequisite.");
        check(book.Events[pod.Id][0].Encounter == 0 && book.Events[PcModStoryBook.Ending][0].Encounter == 75,
            "Story did not retain campaign encounters.");
        check(book.Scripts.Select(s => s.Id).Distinct().Count() == 6 && data.Messages.Count == 0,
            "Compiling story events mutated the campaign or reused a script.");
        void Reject(params PcModFieldEvent[] events)
        {
            try { PcModStoryBook.Compile(data, story with { Field = events }); }
            catch (InvalidDataException) { check(true, "Rejected invalid event."); return; }
            throw new Exception("Invalid story event accepted.");
        }
        Reject(pod with { Steps = [new(["No aftermath"], Opponent: "scout")] });
        Reject(pod with { Steps = [new(["Ambiguous"], 0, "scout"), new(["Bye"])] });
        Reject(pod with { Steps = [new(["No actor"], Level: 1), new(["Bye"])] });
        Reject(follow);
        Reject(pod, pod);
        Reject(pod with { Image = "unknown" });
        Reject(pod with { X = -1 });
        Reject(pod with { Steps = [new(["No aftermath"], 0)] });
        Reject(pod with { Steps = [new(["Scripted boss"], 111), new(["Bye"])] });
        Reject(pod with { Steps = [new([new string('A', 25)])] });
    }
}
