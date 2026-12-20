using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcCartridgeImport(string SourceSha256, int Slot, bool RecoveredFromBackup, int SourceMap, int SourceScript);
public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcCartridgeImport? CartridgeImport { get; set; }
}

public sealed partial class PcSession
{
    public static string? CartridgeImportIssue(PcContent content, PcCartridgeImage image, int humanSlot)
    {
        try { _ = ImportCartridgeSlot(content, image, humanSlot); return null; }
        catch (InvalidDataException error) { return error.Message; }
    }
    public static PcSession ImportCartridgeSlot(PcContent content, PcCartridgeImage image, int humanSlot)
    {
        ArgumentNullException.ThrowIfNull(content); ArgumentNullException.ThrowIfNull(image);
        var slot = image.Slot(humanSlot);
        if (!slot.Readable) throw new InvalidDataException(slot.Issue ?? "This original slot has no readable game.");
        try { return ImportCartridgeSlotCore(content, image, slot); }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException or OverflowException or ArgumentException)
        { throw new InvalidDataException("This original slot has progress that cannot be reconstructed safely: " + error.Message, error); }
    }
    private static PcSession ImportCartridgeSlotCore(PcContent content, PcCartridgeImage image, PcCartridgeSlot slot)
    {
        int B(int address) => slot.ProgressByte(address);
        int W(int address) => slot.ProgressWord(address);
        int L(int address) => slot.ProgressLong(address);
        var data = content.Data; var map = B(0x1A0);
        if (!data.Maps.Any(m => m.Id == map)) throw new InvalidDataException("This original slot uses an unknown map.");
        var world = data.Map(map);
        // Metadata rooms come from actual enterable original objects. Ordinary
        // rooms share cold Continue's spawn/graphics path; their exterior chapter
        // must still pass its full source-specific reconstruction below.
        PcRoom? room = null;
        if (B(0x1A1) != 0 || world.Interior)
        {
            room = data.Rooms.SingleOrDefault(r => r.Door == B(0x1BD));
            if (B(0x1A1) != 0x80 || !world.Interior || room is null ||
                room.Map != map || room.ObjectGroup != B(0x1D3) ||
                // Guru's upper floor is selected by the lower-room lift, not
                // a second outdoor collision object (SelectGuruRoom50).
                (room.Door == 50 ? room.Map != 52 || room.ExteriorMap != 11 :
                    !data.Maps.Any(m => m.Id == room.ExteriorMap && !m.Interior &&
                        m.Objects.Any(o => o.Id == room.Door && o.Enterable))) ||
                B(0x1D7) >= 128 || (B(0x1BC) & 15) != 0 ||
                !data.Maps.Any(m => m.PlayerGroup == ((B(0x1D4) & 128) != 0 ? B(0x1D4) & 7 : B(0x1D2))))
                throw new InvalidDataException("This saved room does not have a valid ordinary Continue boundary. The original file is unchanged.");
            // Ship floors are a training chapter, not an ordinary building.
            // They require the retained Namek party/day/gravity owner rather
            // than the map20/21 exterior aliases used by generic room metadata.
            if (room.Door is 158 or 159)
                throw new InvalidDataException("This original ship slot needs its retained training/return-party Continue owner. The original file is unchanged.");
        }
        // 03:E66B admits the saved map5/script11 duel; its chapter helper
        // validates the actual cached battle/bench before restoring that owner.
        var savedSaiyanDuel = map == 5 && B(0x1D8) == 0x11;
        if (B(0x1D7) >= 128 && !savedSaiyanDuel || B(0x1D6) != 0 || (B(0x1BC) & 15) > 1)
            throw new InvalidDataException("This saved location is not supported by this version yet. The original file is unchanged.");
        if (B(0x1B2) > 24) throw new InvalidDataException("Original slot inventory count exceeds24.");
        var state = new PcSave {
            Content = content.Identity, Phase = PcPhase.Field, Map = map,
            // 00:8B7A reconstructs position from the persisted saved position,
            // not a PC's later live field coordinates or hardware checkpoint.
            // 00:8C3C calls02:D97D for indoor Continue: source spawn,
            // not the saved walking position (merchant131 was128,131 ->128,168).
            X = room?.SpawnX ?? W(0x1AA), Y = room?.SpawnY ?? W(0x1AC),
            RoomDoor = room?.Door, Facing = 0, Flying = (B(0x1BC) & 1) != 0,
            WorldPlayerGroup = (B(0x1D4) & 128) != 0 ? B(0x1D4) & 7 : room is not null ? B(0x1D2) : world.PlayerGroup,
            Zeni = W(0x1B4), FrameCounterOffset = 0, Ticks = 0, EncounterDelay = 0,
            EncounterAvoidance = (byte)B(0x1BE), FieldEncounterCount = (byte)B(0x1B0),
            TextSpeed = B(0x1D0) == 2 ? null : (byte)B(0x1D0),
            TrainingAllowance = new() { Map = room?.ExteriorMap ?? map, Remaining = B(0x1E4) },
            FieldTravel = new() { X = W(0x1C0), Y = W(0x1C2), BaseX = W(0x1C4), BaseY = W(0x1C6), PreviousMap = B(0x1E5), EntryMap = B(0x1F0) },
            RadarOrigin = new() { X = W(0x1DE), Y = W(0x1E0) },
            CartridgeImport = new(image.SourceSha256, slot.Number, slot.RecoveredFromBackup, map, B(0x1D8)) };
        for (var flag = 0; flag < 256; flag++)
            if ((B(0x170 + flag / 8) & (1 << (flag % 8))) != 0) state.StoryFlags.Add("quest:" + flag);
        for (var identity = 0; identity < 13; identity++)
        {
            var address = 0x2800 + identity * 32;
            // The presence bit is80;40 denotes ready only within a present
            // record. Original cold saves retain arbitrary unoccupied bytes55.
            // Match the existing field importer while validating every present row.
            if ((B(address) & 0x80) == 0) continue;
            if (B(address + 28) != identity) throw new InvalidDataException("Original stored record has a mismatched roster identity.");
            state.StoredParty.Add(ReadCartridgeFighter(slot, address, identity));
        }
        var order = ReadCartridgeOrder(slot, 0x190, 9);
        if (order.Length == 0) throw new InvalidDataException("This original slot has no ready ordinary field party; no revival or replacement is supplied.");
        foreach (var identity in order)
        {
            var stored = state.StoredParty.SingleOrDefault(p => p.Curve == identity)
                ?? throw new InvalidDataException("Original active order refers to a missing stored fighter.");
            if (stored.BodyFlags < 0xC0 || stored.Hp == 0) throw new InvalidDataException("Original active order refers to a fighter who is not ready.");
            state.Party.Add(CloneFighter(stored));
        }
        for (var i = 0; i < B(0x1B2); i++)
        {
            var item = new PcInventoryItem(B(0x100 + i * 2), (byte)B(0x101 + i * 2));
            if (item.Id == 15)
            {
                var stock = new PcPorungaStock(B(0x2BA1 + i * 2), (byte)B(0x2BA0 + i * 2));
                item = item with { Porunga = stock == PcPorungaStock.Fresh ? null : stock }; PcPorungaStock.Validate(item);
            }
            state.Inventory.Add(item);
        }
        // Power-on808018 clears both RNG words and calls01:C236 for five
        // draws. This is explicit canonical cold-PC Continue, not an assertion
        // that SRAM stores arbitrary title/slot-menu clocks or random streams.
        var random = new OriginalRandomState(0, 0);
        for (var i = 0; i < 5; i++) _ = random.GenerateCompactCard(data.HandProfile, 0);
        for (var i = 0; i < 5; i++)
        {
            var address = 0x140 + i * 6;
            if ((B(address) & 0x80) != 0)
            {
                var entry = random.GenerateCompactCard(data.HandProfile, 0);
                state.Hand.Add(new(entry.Attack, entry.Defense, entry.Mode));
            }
            else state.Hand.Add(new((byte)B(address + 3), (byte)B(address + 4), (byte)B(address + 5)));
        }
        state.AttackRandom = random.Attack; state.DefenseRandom = random.Defense;
        var game = new PcSession(content, state);
        // These ordinary room entries retain the exterior chapter's cached
        // owner. Reconstruct it using the real parent map, without replaying entry.
        if (room is not null) state.Map = room.ExteriorMap;
        game.RestoreCartridgeFieldContext(slot);
        state.Map = map;
        // Guru's ordinary restored floors use the same fresh room state as
        // SelectGuruRoom. Lift/turn animation is transient; quest bits retain rewards.
        if (room?.Door is 50 or 63) state.GuruRoom = new();
        game.NormalizeCartridgeFieldReturn();
        // 03:F7A4 starts these two room entry scripts on cold Continue as well
        // as fresh entry. Reuse native chapter owners instead of dropping them.
        if (room?.Door is 4 or 9 && !game.QuestFlag(room.Door == 4 ? 3 : 0))
        {
            state.PendingFieldScript = room.Door == 4 ? 0 : 4;
            game.StartPendingStory();
        }
        // Commit only a fully validated native graph; the byte decoder and its
        // source file remain immutable, including on an unsupported owner.
        return Restore(content, JsonSerializer.Serialize(state));
    }
    private static PcFighter ReadCartridgeFighter(PcCartridgeSlot slot, int address, int? identity)
    {
        int B(int at) => slot.ProgressByte(at);
        int W(int at) => slot.ProgressWord(at);
        return new() { Id = B(address + 1), Curve = identity, Level = B(address + 2),
            Hp = W(address + 3), Ki = W(address + 5), Bp = slot.ProgressLong(address + 7), MaxHp = W(address + 10), MaxKi = W(address + 12),
            Experience = identity is null ? 0 : slot.ProgressLong(address + 15), BodyFlags = (byte)B(address), Unavailable = (B(address) & 0xC0) == 0x80,
            BattleRage = (byte)B(address + 14), QueuedAction = (byte)B(address + 18), ActionCursor = (byte)B(address + 19),
            Attack = (byte)B(address + 20), Defense = (byte)B(address + 21), Style = (byte)B(address + 22), BattleDefense = (byte)B(address + 23),
            Status = (byte)B(address + 25), BattleFavorite = (byte)B(address + 27) };
    }
    private static int[] ReadCartridgeOrder(PcCartridgeSlot slot, int address, int capacity)
    {
        var order = new List<int>();
        for (var i = 0; i <= capacity; i++)
        {
            var identity = slot.ProgressByte(address + i);
            if (identity == 255) return order.ToArray();
            if (i == capacity || identity >= 13 || order.Contains(identity)) throw new InvalidDataException("Original roster order is invalid or exceeds its physical capacity.");
            order.Add(identity);
        }
        throw new InvalidDataException("Original roster order has no terminator.");
    }
    private void NormalizeCartridgeFieldReturn()
    {
        // 00:8B7A ->06:E837 restores active field attributes/status and card
        // usability. Stored rows stay untouched until ordinary source storage.
        foreach (var fighter in State.Party)
        {
            var actor = Data.Actor(fighter.Id); var identity = fighter.Curve!.Value;
            if ((fighter.BodyFlags!.Value & 64) != 0)
            {
                fighter.BattleDefense = checked((byte)actor.Defense); fighter.BattleFavorite = checked((byte)actor.Favorite);
                if (identity == 7 && fighter.Level < 17) fighter.Level = 17;
                if (fighter.Id == 84) fighter.BattleRage = 1;
                else
                {
                    var row = Data.Curves.SingleOrDefault(c => c.Id == (identity is >=8 and <=10 ? 0 : identity))?.Levels.SingleOrDefault(l => l.Level == fighter.Level);
                    if (row is null) throw new InvalidDataException("Original fighter's field Rage row is not available in native data.");
                    fighter.BattleRage = checked((byte)row.Rage);
                }
            }
            fighter.BodyFlags &= 0xC7; fighter.Status = fighter.QueuedAction = fighter.ActionCursor = 0; fighter.StatusGate = 0;
            if (fighter.Id == 58) fighter.Id = 57;
        }
        State.Party.RemoveAll(p => p.Id == 74);
        State.Inventory = State.Inventory.Select(item => {
            var attributes = Data.Items.Single(i => i.Id == item.Id).Attributes;
            return item with { Attributes = (byte)(attributes | ((attributes & 0xC0) == 0x80 ? 1 : 0)) };
        }).ToList();
    }
    private static void ValidateCartridgeImport(PcSave state)
    {
        if (state.CartridgeImport is not { } origin) return;
        if (state.LegacyImport is not null || origin.SourceSha256 is not { Length: 64 } || origin.SourceSha256.Any(c => !char.IsAsciiHexDigit(c)) ||
            origin.Slot is <1 or >3 || origin.SourceMap is <0 or >255 || origin.SourceScript is <0 or >255)
            throw new InvalidDataException("Invalid original cartridge-slot provenance.");
    }
}
