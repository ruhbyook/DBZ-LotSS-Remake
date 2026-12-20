namespace DbzLotss.RemakeRuntime.Examples;

// These defaults become mods/content-example/story.json. Edit that file and
// restart. Use a named opponent or a campaign group from encounters.json.
public static class StoryExample
{
    public static PcModStory Create(PcSpawn start) => new(
        Field: [
            new("the-pod", start.Map, start.X, start.Y + 16, "story/departure/pod",
                Steps: [
                    new(["The hatch is still warm.", "Watch out! Something is clawing its way out!"],
                        Opponent: "scout", Level: 1),
                    new(["Look! A tiny camera!",
                         "It recorded the whole fight. Where did it send the film?"])
                ])
        ],
        AfterNamek: [
            new(["Back on Earth...", "That red light! Look, those two are carrying the same cameras!"],
                Encounter: 75),
            new(["A radio falls from the last soldier's belt.",
                 "A voice comes through the static...",
                 "Combat data received. Begin the android tests."])
        ]);

    // Build an optional field route around the original encounter.
    // The outer event returns the player to the exact spot where they entered.
    public static PcModStory Playable(PcGameData data)
    {
        var start = data.InitialSpawn;
        var story = Create(start);
        var map = PcModMap.Create("relay", data.Map(start.Map), false, start.X, start.Y - 16, includeScenery: true, allowTakeoff: true);
        // Keep walking on the island. Tile centres, like the event coordinates,
        // are in pixels on a 256 x 240 screen.
        map = map with { StartX = 128, StartY = 128 };
        for (int i = 0; i < map.Blocked.Length; i++)
        {
            int x = i % 16, y = i / 16;
            map.Blocked[i] = y < 4 || y > 10 || x < 7 || x > 10 || y > 8 && x > 9;
        }
        const string pod = "story/departure/pod";
        PcModFieldEvent gate = new("hatch", start.Map, start.X, start.Y + 16, pod, [
            new(["Follow the signal?"]) { Yes = "go", No = "end" },
            new(["The receiver is just ahead."]) { Label = "go", Travel = map.Id }
        ], Requires: "the-pod") { Repeat = true };
        PcModFieldEvent receiver = new("receiver", start.Map, 128, 88, pod, [
            new(["Someone is watching us!"]) { Cue = new(pod, 192, 0, 192, 110, 50) },
            new(["Call for backup?"]) { Yes = "backup", No = "end" },
            new(["Two voices answer. One is Krillin. The other calls itself Rook.", "Call Krillin?"]) { Label = "backup", Yes = "friend", No = "unit" },
            new(["Krillin! Cover me!"], Opponent: "scout", Level: 2)
                { Label = "friend", Join = new(10, 3, 5), Next = "clear" },
            new(["Rook online. Stand back!"], Opponent: "scout", Level: 2)
                { Label = "unit", Film = "drop", Join = new(10, 129, 1) },
            new(["The signal went dead."]) { Label = "clear", Leave = 3 }
        ]) { Location = map.Id };
        PcModFieldEvent exit = new("exit", start.Map, 128, 144, pod, [
            new(["Back to the house!"]) { Travel = "return" }
        ]) { Location = map.Id, Trigger = "step", Repeat = true };
        return AddSignalChapter(data, story with
        {
            Field = [..story.Field, gate, receiver, exit],
            Maps = [map],
            AfterNamek = [
                new(["Back on Earth..."]) { Travel = map.Id, Cue = new(pod, 192, 0, 192, 110, 54) },
                new(["Those cameras again!", "Goku, power up!"], Encounter: 75) { Transform = new(0, 59) },
                new(["Trace their signal?"]) { Yes = "radio", No = "end" },
                story.AfterNamek[1] with { Label = "radio" }
            ]
        });
    }

    // The same party, hand and bag continue after END. Say no to the radio
    // to return to END, or follow it into a chapter with no time limit.
    private static PcModStory AddSignalChapter(PcGameData data, PcModStory story)
    {
        const string pod = "story/departure/pod";
        const string scout = "field/npc/0/3/12/0";
        int earth = data.InitialSpawn.Map;
        var ridge = PcModMap.Create("ridge", data.Map(earth), false, 1184, 1088,
            width: 40, height: 24, fly: true) with { StartX = 104, StartY = 136 };
        var cave = PcModMap.Create("station", data.Map(2), true, 640, 368)
            with { StartX = 128, StartY = 152 };
        var house = PcModMap.Create("shelter", data.Map(48), true, 128, 112)
            with { StartX = 128, StartY = 152 };
        // One collision bit per 16px cell. The F4 editor paints these too.
        for (int i = 0; i < cave.Blocked.Length; i++)
        {
            int x = i % cave.Width, y = i / cave.Width;
            cave.Blocked[i] = x < 2 || x > 12 || y < 4 || y > 11;
            house.Blocked[i] = x < 5 || x > 10 || y < 6 || y > 11;
        }
        for (int i = 0; i < ridge.Blocked.Length; i++)
            ridge.Blocked[i] = i / ridge.Width < 8 && i % ridge.Width >= 27;

        PcModFieldEvent Door(string id, string from, int x, int y, string to, string page,
            PcModWorldOrigin? arrival = null, string image = pod) =>
            new(id, earth, x, y, image, [new([page]) { Travel = to, Arrival = arrival }])
                { Location = from, Trigger = "step", Repeat = true };

        return story with
        {
            Maps = [..story.Maps, ridge, cave, house],
            // The early guest and the later recruit share art and attacks.
            // Their level curves are independent. XP is cumulative.
            Heroes = [new(128, "Rook", [
                new(1, 420, 100, 92000, 0, 10),
                new(2, 460, 12, 15000, 10, 12),
                new(3, 500, 15, 18000, 50000, 15)
            ], Fighter: "rook"),
                new(129, "Rook", [new(1, 100, 24, 450, 0, 10)], Fighter: "rook")],
            Films = [
                new("drop", [
                    new("ridge", 60, [
                        new(["fighter/rook/dash"], 20, 40, 196, 102),
                        new(["fighter/rook/bolt"], 0, 42, 168, 102, Start: 6)
                    ], ToX: 80, FadeIn: 8, Sound: "pulse"),
                    new("relay", 80, [
                        new([pod], 178, 113),
                        new(["fighter/rook/guard", "fighter/rook/idle"], 80, 111, Every: 20)
                    ], Flash: 1, Sound: "hit", Text: "Signal locked.", FadeOut: 10)
                ]),
                new("blackout", [
                    new("station", 48, [
                        new([pod], 168, 108),
                        new(["fighter/rook/guard"], 62, 108, 94, 108, Duration: 30),
                        new(["fighter/rook/strike"], 94, 108, Start: 30),
                        new(["fighter/rook/bolt"], 118, 108, 168, 108, Start: 30)
                    ], Sound: "pulse"),
                    new("station", 32, [
                        new(["fighter/rook/idle"], 94, 108)
                    ], Flash: 0, Sound: "hit", FadeOut: 22)
                ])
            ],
            // Field script 1 starts the outdoor Raditz battle. Only players
            // who found the pod see this extra line before the regular scene.
            Campaign = [new("camera-warning", 1, "before", [
                new(["That camera is turning. Someone is watching this fight too!"])
            ], Map: earth, IfFlag: "camera")],
            Field = [
                story.Field[0] with { Steps = [
                    story.Field[0].Steps[0], story.Field[0].Steps[1] with { SetFlag = "camera" }
                ] },
                ..story.Field.Skip(1),
                Door("shelter-door", ridge.Id, 56, 136, house.Id, "A light is on inside.",
                    image: "field/object/0/3/4"),
                Door("leave-shelter", house.Id, 128, 176, ridge.Id, "Back outside.", new(80, 136)),
                new("rook", earth, 104, 112, "fighter/rook/field", [
                    new(["I'm Rook. I followed that signal here.", "Take me with you?"])
                        { Yes = "join", No = "end" },
                    new(["The pod is due east. I know how to cut its power."])
                        { Label = "join", Permanent = true, Join = new(10, 128, 1), SetFlag = "backup" }
                ]) { Location = ridge.Id, Chapter = "signal", Repeat = true, UnlessFlag = "backup" },
                Door("tunnel", ridge.Id, 520, 136, cave.Id, "The cable leads into a tunnel."),
                Door("leave-tunnel", cave.Id, 128, 176, ridge.Id, "Outside again.", new(496, 136)),
                new("transmitter", earth, 128, 96, pod, [
                    new(["Rook cuts the power. The last two guards rush in!"], Encounter: 103)
                        { Film = "blackout", IfFlag = "backup", Otherwise = "alarm", Next = "quiet" },
                    new(["An alarm sounds. A scout drops from the ceiling!"], Opponent: "scout", Level: 2)
                        { Label = "alarm" },
                    new(["The guards got the message. Here they come!"], Encounter: 103),
                    new(["The last light goes out.", "Wait. There's another signal to the west!"])
                        { Label = "quiet", SetFlag = "offline" },
                    new(["Back at the shelter...", "Check the room to the west."])
                        { Travel = ridge.Id, Chapter = "watch", Permanent = true, Leave = 128 }
                ]) { Location = cave.Id, Chapter = "signal" },
                new("watchman", earth, 128, 112, scout, [
                    new(["I saved the last transmission. Listen...", "Test unit two is awake."])
                        { Permanent = true, Join = new(10, 128, 1), ClearFlag = "backup" }
                ]) { Location = house.Id, Chapter = "watch", IfFlag = "offline" }
            ],
            AfterNamek = [..story.AfterNamek,
                new(["Talk to the scout, then head east to the pod by the cliffs."])
                    { Chapter = "signal", Travel = ridge.Id }]
        };
    }

    // The PNG cells follow the pose list from left to right.
    public static PcModCharacter[] Characters() => [
        new("scout", "Scout", Template: -1, Sheet: "scout.png",
            Poses: ["idle", "guard", "dash", "strike", "pulse"],
            Levels: [
                new(Level: 1, Hp: 290, Ki: 20, Bp: 380, Defense: 20, Experience: 12, Attack: "pulse-shot", OtherAttacks: ["rush"]),
                new(Level: 2, Hp: 340, Ki: 20, Bp: 410, Defense: 22, Experience: 18, Attack: "rush", OtherAttacks: ["pulse-shot"])
            ], Portrait: "scout-face.png", Ai: "cycle"),
        new("rook", "Rook", Template: -1, Sheet: "rook.png",
            Poses: ["idle", "guard", "dash", "strike", "hurt", "bolt", "field"],
            Levels: [new(1, 100, 24, 450, 20, 12, "piston", ["ion-lance"])],
            Portrait: "rook-face.png")
    ];

    public static PcModAnimation[] Animations() => [
        new("pulse-shot", [
            new("guard", 12, 192, 111),
            new("strike", 6, 178, 109, Sound: "pulse"),
            new("strike", 14, 180, 109, Projectile: new("pulse", 159, 109, 60, 111)),
            new("guard", 8, 186, 110, Shake: 4, Sound: "hit", Impact: true),
            new("idle", 10, 192, 111)
        ], Name: "Pulse Shot", DamagePercent: 120, KiCost: 4),
        new("rush", [
            new("guard", 10, 192, 111),
            new("dash", 12, 100, 111, Sound: "pulse"),
            new("strike", 8, 90, 111, Shake: 3, Sound: "hit", Impact: true),
            new("guard", 15, 192, 111)
        ], Name: "Rush"),
        new("piston", [
            new("guard", 8, 192, 111),
            new("dash", 10, 92, 111),
            new("strike", 6, 86, 111, Shake: 3, Sound: "hit", Impact: true),
            new("guard", 14, 192, 111)
        ], Name: "Piston"),
        new("ion-lance", [
            new("guard", 12, 192, 111),
            new("strike", 8, 184, 111, Sound: "pulse"),
            new("strike", 16, 184, 111, Projectile: new("bolt", 156, 110, 60, 110)),
            new("strike", 6, 184, 111, Shake: 4, Sound: "hit", Impact: true),
            new("idle", 12, 192, 111)
        ], Name: "Ion Lance", DamagePercent: 155, KiCost: 8)
    ];
}
