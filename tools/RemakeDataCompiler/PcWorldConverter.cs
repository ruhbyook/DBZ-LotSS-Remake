using System.Text;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content;

namespace DbzLotss.RemakeDataCompiler;

// Offline conversion only. Runtime records contain named operations/indices,
// not cartridge addresses, raw scripts or CPU instructions.
internal sealed class PcWorldConverter(OriginalEffectData data)
{
    internal static readonly Dictionary<int, string> Glyphs = JsonSerializer.Deserialize<Dictionary<int, string>>("{\"1\": \" \", \"4\": \"J\", \"5\": \"a\", \"6\": \"R\", \"7\": \"b\", \"8\": \"X\", \"9\": \"c\", \"10\": \"d\", \"11\": \"U\", \"12\": \"e\", \"13\": \"f\", \"14\": \"g\", \"15\": \"M\", \"16\": \"W\", \"17\": \"h\", \"18\": \"Q\", \"19\": \"Z\", \"20\": \"S\", \"21\": \"i\", \"22\": \"j\", \"23\": \"k\", \"24\": \"l\", \"25\": \"m\", \"26\": \"n\", \"27\": \"o\", \"28\": \"-\", \"29\": \"p\", \"62\": \"?\", \"63\": \"!\", \"64\": \"..\", \"66\": \"'\", \"67\": \"-\", \"69\": \"Y\", \"71\": \"T\", \"80\": \"N\", \"81\": \"q\", \"82\": \"r\", \"83\": \"s\", \"84\": \"t\", \"85\": \"u\", \"86\": \"v\", \"87\": \"w\", \"88\": \"x\", \"89\": \"¯\", \"90\": \"O\", \"91\": \"y\", \"92\": \"z\", \"123\": \",\", \"124\": \".\", \"126\": \"“\", \"127\": \"”\", \"128\": \"0\", \"129\": \"1\", \"130\": \"2\", \"131\": \"3\", \"132\": \"4\", \"133\": \"5\", \"134\": \"6\", \"135\": \"7\", \"136\": \"8\", \"137\": \"9\", \"138\": \"H\", \"139\": \"P\", \"140\": \"B\", \"141\": \"K\", \"142\": \"I\", \"143\": \"/\", \"232\": \"A\", \"233\": \"C\", \"234\": \"D\", \"235\": \"E\", \"236\": \"F\", \"237\": \"G\", \"238\": \"L\", \"239\": \"V\"}")!;
    private static readonly Dictionary<int,string> PortraitNames = JsonSerializer.Deserialize<Dictionary<int,string>>("{\"0\": \"Goku\", \"1\": \"Piccolo\", \"2\": \"Raditz\", \"3\": \"Saibaman\", \"4\": \"Saibaman\", \"5\": \"Saibaman\", \"6\": \"Saibaman\", \"7\": \"Saibaman\", \"8\": \"Saibaman\", \"9\": \"Gohan\", \"10\": \"Krillin\", \"11\": \"Tien Shinhan\", \"12\": \"Yamcha\", \"13\": \"Chiaotzu\", \"14\": \"Nappa\", \"15\": \"Vegeta\", \"16\": \"Gohan Oozaru\", \"17\": \"Vegeta Oozaru\", \"18\": \"Appule\", \"19\": \"Appule\", \"20\": \"Appule\", \"21\": \"Henchman Freeza\", \"22\": \"Henchman Freeza\", \"23\": \"Henchman Freeza\", \"24\": \"Kiwi\", \"25\": \"Kiwi\", \"26\": \"Kiwi\", \"27\": \"Dodoria\", \"28\": \"Dodoria\", \"29\": \"Dodoria\", \"30\": \"Zarbon\", \"31\": \"Zarbon Form 2\", \"32\": \"Zarbon Form 2\", \"33\": \"Zarbon Form 2\", \"34\": \"Combattant Namek\", \"35\": \"Combattant Namek\", \"36\": \"Combattant Namek\", \"37\": \"Guldo\", \"38\": \"Guldo\", \"39\": \"Guldo\", \"40\": \"Recoome\", \"41\": \"Recoome\", \"42\": \"Recoome\", \"43\": \"Burter\", \"44\": \"Burter\", \"45\": \"Burter\", \"46\": \"Jeice\", \"47\": \"Jeice\", \"48\": \"Jeice\", \"49\": \"Ginyu\", \"50\": \"Ginyu\", \"51\": \"Ginyu\", \"52\": \"Kai\", \"53\": \"Freeza\", \"54\": \"Freeza Form 2\", \"55\": \"Freeza Form 3\", \"56\": \"Freeza Form 4\", \"57\": \"Goku\", \"58\": \"Goku\", \"59\": \"Goku Super Saiyan\", \"60\": \"Goku Super Saiyan\", \"61\": \"Piccolo\", \"62\": \"Piccolo\", \"63\": \"Gohan Super Saiyan\", \"64\": \"Vegeta\", \"65\": \"Kulilin\", \"66\": \"Gohan\", \"67\": \"Krillin\", \"68\": \"Tien Shinhan\", \"69\": \"Yamcha\", \"70\": \"Chiaotzu\", \"71\": \"Ten Shin Han\", \"72\": \"Yamcha\", \"73\": \"Chiaotzu\", \"74\": \"Vegeta\", \"75\": \"Vegeta Super Saiyan\", \"76\": \"Vegeta Oozaru Super Saiyan\", \"77\": \"Gohan Oozaru\", \"78\": \"Freeza\", \"79\": \"Vegeta Oozaru Super Saiyan\", \"80\": \"Vegeta\", \"81\": \"Raditz\", \"82\": \"Raditz\", \"83\": \"Yajirobe\", \"84\": \"Dende\", \"85\": \"Planet Kai\", \"86\": \"Planet Kai\", \"87\": \"Planet Kai\", \"88\": \"Planet Kai\", \"89\": \"Planet Kai\", \"90\": \"Planet Kai\", \"91\": \"Planet Kai\", \"92\": \"Planet Kai H\", \"93\": \"Planet Kai I\", \"94\": \"Planet Kai J\", \"95\": \"Planet Kai K\", \"96\": \"Raditz\", \"97\": \"Dende\", \"98\": \"Goku\", \"99\": \"Freeza\", \"100\": \"Freeza Form 3\", \"101\": \"Kurillin\", \"102\": \"Gohan Super Saiyan\", \"103\": \"Piccolo\", \"104\": \"Freeza Form 4\", \"105\": \"Kami\", \"106\": \"Master Roshi\", \"107\": \"Bulma\", \"108\": \"Mister Popo\", \"109\": \"Puar\", \"110\": \"Kai\", \"111\": \"Namek Guru\", \"112\": \"Grandpa Gohan\", \"113\": \"Korin\", \"114\": \"Lunch Form 2\", \"115\": \"King Yemma\", \"116\": \"Baba\", \"117\": \"Chichi\", \"118\": \"Oolong\", \"119\": \"Shenron\", \"120\": \"Porunga\", \"121\": \"Scouter Red\", \"122\": \"Scouter Grebt\", \"123\": \"Yajirobe\", \"124\": \"Vegeta\", \"125\": \"Full Moon\", \"126\": \"Bubbles\", \"127\": \"Escape\", \"128\": \"Dragon Radar\", \"129\": \"Frog\", \"130\": \"Turtle\", \"131\": \"Kid Gohan\", \"132\": \"Lunch Form 1\", \"133\": \"Goku\", \"134\": \"Piccolo\", \"135\": \"Saibaman\", \"136\": \"Small Gohan\", \"137\": \"Frog\", \"138\": \"Dragon Ball 1\", \"139\": \"Dragon Ball 2\", \"140\": \"Dragon Ball 3\", \"141\": \"Dragon Ball 4\", \"142\": \"Dragon Ball 5\", \"143\": \"Dragon Ball 6\", \"144\": \"Dragon Ball 7\", \"145\": \"Combattant Namek\", \"146\": \"Combattant Namek\", \"147\": \"Combattant Namek\", \"148\": \"Turtle\", \"149\": \"Planet Kai L\", \"150\": \"Fake Goku\", \"151\": \"Dinosaur\"}")!;
    internal readonly List<string> Warnings = [];

    internal string Name(int table, int index)
    {
        var source = 0x020000 | data.ReadWord(table + index * 2);
        if ((source & 65535) < 0x8000) { Warnings.Add($"Relocated name remains unported: {table:X6}/{index}"); return $"Action {index}"; }
        var length = data.ReadByte(source);
        return string.Concat(Enumerable.Range(1, length).Select(i => Glyph(data.ReadByte(source + i)))).Trim();
    }
    private static string Glyph(int value) => Glyphs.TryGetValue(value, out var text) ? text : $"[glyph:{value:X2}]";

    internal PcDialoguePage[] Text(int family, int index)
    {
        if (family is < 0 or > 7) throw new InvalidDataException("Unmapped text family.");
        var table = data.ReadWord(0x078F16 + family * 3) | data.ReadByte(0x078F18 + family * 3) << 16;
        var bank = table & 0xFF0000;
        var pointer = bank | data.ReadWord(table + index * 2);
        var pages = new List<PcDialoguePage>(); var text = new StringBuilder(); int? portrait = null;
        void Page() { if (text.Length > 0) { pages.Add(new(portrait, text.ToString().Trim('\n'), portrait is {} id && PortraitNames.TryGetValue(id,out var speaker) ? speaker : null, family)); text.Clear(); } }
        var skipLine = false;
        for (var offset = 0; offset < 4096; offset++)
        {
            var token = data.ReadByte(pointer + offset);
            if (token == 0xFF)
            {
                if (data.ReadByte(pointer + offset + 1) == 0xFF) { Page(); return pages.ToArray(); }
                if (!skipLine) text.Append('\n'); skipLine = false; continue;
            }
            if (token == 0xFE) { Page(); skipLine = true; continue; }
            if (token == 0xFD) { Page(); return pages.ToArray(); }
            if (token == 0xF4)
            { portrait = data.ReadByte(pointer + ++offset); if (family == 1) offset++; continue; }
            if (token is >= 0xF6 and <= 0xFB)
            {
                text.Append(token switch { 0xF6 => "{number3}", 0xF7 => "{number2}", 0xF8 => "{number1}",
                    0xF9 => "{action}", 0xFA => "{target}", _ => "{source}" }); continue;
            }
            if (token is >= 0xE0 and <= 0xE7)
            {
                var canned = 0x070000 | data.ReadWord(0x07939E + (token & 15) * 2);
                for (var i = 0; i < 128; i++)
                { var ch = data.ReadByte(canned + i); if (ch == 255) break; text.Append(Glyph(ch)); }
                continue;
            }
            text.Append(token == 0xFC ? " " : Glyph(token)); skipLine = false;
        }
        throw new InvalidDataException($"Unterminated text family {family}, entry {index}.");
    }

    internal PcMessageScript Message(int id)
    {
        var pointer = 0x070000 | data.ReadWord(0x078000 + id * 2);
        var operations = new List<PcMessageOp>(); var family = 0;
        for (var i = 0; i < 128; i++)
        {
            var word = data.ReadWord(pointer + i * 2);
            switch (word & 0xF000)
            {
                case 0: operations.Add(new("text", word, Text(family, word))); break;
                case 0xD000: family = word & 255; break;
                case 0xE000: operations.Add(new("event", word & 255)); break;
                case 0xF000: return new(id, operations.ToArray());
                default: operations.Add(new("unported-message", word)); return new(id, operations.ToArray());
            }
        }
        throw new InvalidDataException("Unterminated field message.");
    }

    private PcNpcRule[] Conversation(int id)
    {
        var start = 0x030000 | data.ReadWord(0x039DF1 + id * 2);
        var addresses = new Dictionary<int, int>(); var pending = new Queue<int>(); var nodes = new List<PcNpcRule>();
        int Node(int address)
        { if (!addresses.TryGetValue(address, out var result)) { result = nodes.Count; addresses.Add(address, result); nodes.Add(new("pending", 0)); pending.Enqueue(address); } return result; }
        Node(start);
        while (pending.TryDequeue(out var address))
        {
            if (addresses.Count > 128) throw new InvalidDataException("Conversation graph exceeds original bounded structure.");
            var command = data.ReadByte(address);
            var node = command >= 128 ? new PcNpcRule("if-flag", command & 31, Node(address + 3), Node(0x030000 | data.ReadWord(address + 1)))
                : (command & 64) != 0 ? new PcNpcRule("set-flag", command & 31, Node(address + 1))
                : new PcNpcRule("message", data.ReadWord(address + 1));
            nodes[addresses[address]] = node;
        }
        return nodes.ToArray();
    }

    internal PcNpcDefinition Npc(int id)
    {
        if (id == 0x67) return new(id, "none", null, null, 0, [], 0x43);
        if (id == 0x6C) return new(id, "none", null, null, 0, [], 0x4C);
        if (id >= 0x68) return new(id, "unported-setup", null, null, 0, []);
        var setup = id >= 0x60 ? 0x9D20 : data.ReadWord(0x039C32 + id * 2);
        var (kind, source, sourceKind, money) = setup switch
        {
            0x9CF2 => ("none", (int?)0x19, "item", 0), 0x9CFD => ("none", (int?)null, (string?)null, 40),
            0x9D15 => ("none", (int?)0x17, "item", 0), 0x9D21 => ("none", (int?)0x1A, "item", 0),
            0x9D32 => ("launch-presence", (int?)4, "item", 0), 0x9D58 => ("launch-inventory", (int?)0x20, "item", 0),
            0x9D84 => ("none", (int?)4, "item", 0), 0x9D8F => ("none", (int?)0x1D, "item", 0),
            0x9D94 => ("none", (int?)0x12, "item", 0), 0x9DA1 => ("goku-health", (int?)null, (string?)null, 0),
            0x9D20 or 0x9D25 or 0x9D31 or 0x9D83 or 0x9D8E or 0x9DA0 => ("none", (int?)null, (string?)null, 0),
            _ => ("unported-setup", (int?)setup, (string?)null, 0)
        };
        return new(id, kind, source, sourceKind, money, id < 0x68 ? Conversation(id) : []);
    }

    private int[] List(int pointer, int maximum)
    {
        var result = new List<int>();
        for (var i = 0; i <= maximum; i++)
        { var id = data.ReadByte(pointer + i); if (id == 255) return result.ToArray(); result.Add(id); }
        throw new InvalidDataException("Unterminated original field data list.");
    }

    internal PcNpcPlacement[] Placements(int mapOrDoor, bool interior)
    {
        var pointer = 0x020000 | data.ReadWord((interior ? 0x02ED17 : 0x02EAAC) + mapOrDoor * 2);
        return List(pointer, 32).Select(id =>
        {
            var source = (interior ? 0x02EEA2 : 0x02EB67) + id * (interior ? 3 : 5);
            var flags = data.ReadByte(source + (interior ? 2 : 0)) & 127;
            var x = interior ? data.ReadByte(source) : data.ReadWord(source + 1);
            var y = interior ? data.ReadByte(source + 1) : data.ReadWord(source + 3);
            var hide = data.ReadByte((interior ? 0x02EF23 : 0x02ECCF) + id);
            var gate = interior ? 255 : data.ReadByte(0x03F0E9 + id * 2);
            return new PcNpcPlacement(interior ? id : id + 0x30, flags & 63, x, y,
                data.ReadByte(0x039A28 + (flags & 63) * 2), data.ReadByte(0x039A29 + (flags & 63) * 2),
                hide == 255 ? null : hide & 31, interior || gate == 255 ? null : gate,
                interior ? null : data.ReadByte(0x03F0EA + id * 2));
        }).ToArray();
    }

    internal void Populate(PcGameData game, OriginalRomExtractionReport report)
    {
        game.StandingPoses = Enumerable.Range(0,4).Select(i => data.ReadByte(0x008DF6+i)).ToArray();
        game.WalkingPoses = Enumerable.Range(0,4).Select(i => data.ReadByte(0x0183A8+i*2)).ToArray();
        game.FlyingPoses = Enumerable.Range(0,4).Select(i => data.ReadByte(0x0183B0+i*2)).ToArray();
        var first = game.Map(0); game.InitialSpawn = new(0, first.SpawnX & ~7, first.SpawnY & ~7, 0);
        game.Items = report.Items.Select(i => new PcItemDefinition(i.Index, Name(0x02B0D9, i.Index),
            data.ReadByte(0x01C584 + i.Index), i.Price, i.IsPriceless)).ToList();
        for (var id = 0; id <= 0x77; id++) game.Npcs.Add(Npc(id));
        var messageCount = (data.ReadWord(0x078000) - 0x8000) / 2;
        for (var id = 0; id < messageCount; id++)
        {
            try { game.Messages.Add(Message(id)); }
            catch (InvalidDataException ex)
            { Warnings.Add($"message {id}: {ex.Message}"); game.Messages.Add(new(id, [new("unported-message", id)])); }
        }
        foreach (var map in game.Maps.Where(m => !m.Interior))
        {
            map.PlayerGroup = data.ReadByte(0x028484 + map.Id * 2);
            map.ObjectGroup = data.ReadByte(0x028485 + map.Id * 2);
            map.Npcs = Placements(map.Id, false);
            var objects = List(0x020000 | data.ReadWord(0x02E4C8 + map.Id * 2), 32);
            map.Objects = objects.Select(id =>
            {
                var source = 0x02E629 + id * 5; var flags = data.ReadByte(source); var type = flags & 31;
                return new PcWorldObject(id, type, data.ReadWord(source + 1), data.ReadWord(source + 3),
                    data.ReadByte(0x039AA8 + (flags & 63) * 2), data.ReadByte(0x039AA9 + (flags & 63) * 2),
                    flags < 64 && id < 160 && type < 0x12 && type != 10, type == 15 ? data.ReadByte(0x0392AF + ((id - 0xB8) & 255)) & 31 : null);
            }).ToArray();
            map.Warps = PcFieldMarkersConverter.Warps(data, map.Id);
        }
        foreach (var door in game.Maps.SelectMany(m => m.Objects).Where(o => o.Enterable).Select(o => o.Id).Distinct())
        {
            var type = data.ReadByte(0x02E629 + door * 5) & 31;
            var map = 0x30 + data.ReadByte(0x02E3FB + type);
            if (map >= 64) { Warnings.Add($"door {door}: unported special room {map}"); continue; }
            game.Rooms.Add(new(door, map, data.ReadByte(0x06F98D + door), data.ReadWord(0x02E62A + door * 5) & ~7,
                (data.ReadWord(0x02E62C + door * 5) + 16) & ~7, door == 0x9E ? 0x50 : door == 0x9F ? 0x4C : 128,
                door == 0x9E ? 128 : door == 0x9F ? 0x70 : door == 0x32 ? 0x78 : 0xA8,
                data.ReadByte(0x0284E4 + door), Placements(door, true)));
        }
    }
}
