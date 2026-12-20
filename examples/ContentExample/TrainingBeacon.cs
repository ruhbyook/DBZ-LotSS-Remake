using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Examples;

// Legacy module for existing training-beacon saves. New stories use StoryExample.cs.
public sealed class TrainingBeacon : IPcContentModule
{
    public void Register(PcContentModuleBuilder content)
    {
        // Keep the starting clearing free of random encounters in this mod.
        content.KeepStartingAreaSafe(radius: 128);

        // 1. Add moves. Damage is fixed for this small teaching example.
        // The core applies KI costs, HP damage and the optional KI drain.
        content.AddAttack(new("training.strike", "Strike", KiCost: 0, Damage: 10));
        content.AddAttack(new("training.spark", "Spark Bolt", KiCost: 6, Damage: 22,
            KiDrain: 2, Projectile: true));
        content.AddAttack(new("training.shock", "Scout Shock", KiCost: 2, Damage: 9,
            Projectile: true));

        // 2. Add a new enemy, using a new string id rather than replacing an actor.
        // AI tries attacks in order, falling back to the first affordable move.
        content.AddEnemy(new("training.volt-scout", "Volt Scout", Hp: 68, Ki: 12,
            Sprite: "training/scout", Attacks: ["training.shock", "training.strike"]));
        content.SetTrainingPlayer(new("training.student", "Student", Hp: 80, Ki: 30,
            Sprite: "actors/0/0", Attacks: ["training.strike", "training.spark"]));

        // 3. Accept at the beacon, beat the scout, return for a one-time reward.
        // The engine places both NPCs near the starting point on the first map.
        // Pages wrap to the game's font/window and are checked when the mod loads.
        content.AddQuest(new("training.beacon", "Beacon trial", "training.volt-scout",
            "training/beacon", RewardZeni: 25,
            Introduction: [
                "Beacon trial! Defeat the Volt Scout, then return here.",
                "Try Spark Bolt! It costs 6 KI and drains 2 enemy KI.",
                "This duel uses training stats. Your party stays safe."
            ],
            Reminder: "Defeat the Volt Scout nearby. Return for 25 Zeni!",
            Victory: "Trial complete! Take your reward and keep exploring.",
            Completed: "You passed the trial. Thanks for testing the scout!"));

        // 4. Original pixel art: each character is one pixel, colors are RRGGBBAA.
        // Edit the rows/palette, or export these images and use a PNG override.
        Dictionary<char, uint> palette = new()
        {
            ['.'] = 0x00000000, ['#'] = 0x172638FF, ['s'] = 0x81B9CCFF,
            ['w'] = 0xE2F8FFFF, ['b'] = 0x257CADFF, ['e'] = 0xFFCE38FF
        };
        content.AddSprite("training/scout", [
            "................", ".......ee.......", ".......##.......", "....########....",
            "...#ssssssss#...", "...#wwwwwwww#...", "...#beeeeeeb#...", "....#ssssss#....",
            ".....######.....", "..###bbwwbb###..", ".#ss#bbeebb#ss#.", ".#ws#bbeebb#sw#.",
            ".#ss#bbbbbb#ss#.", "..##s######s##..", "....#ss##ss#....", "....#ww##ww#....",
            "....#ss##ss#....", "...#bbb##bbb#...", "...##########...", "................"
        ], palette);
        content.AddSprite("training/beacon", [
            ".......ee.......", "......ewee......", ".......ee.......", ".......##.......",
            ".....######.....", "....#wwwwww#....", "....#beeeeb#....", "....#beeeeb#....",
            "....#bbbbbb#....", "....#ssssss#....", ".....#ssss#.....", ".....#ssss#.....",
            ".....#ssss#.....", "....########....", "...#bbbbbbbb#...", "...##########..."
        ], palette);
    }
}
