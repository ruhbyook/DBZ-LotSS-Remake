using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCartridgeImportChecks
{
    internal static object Run(PcContent content, byte[] rom, byte[] earth, byte[] lateNamek, byte[] thirdSlot)
    {
        var checks = 0; var imports = 0; var sourceRows = 0; var futures = 0; var lateOwners = 0; var refusals = 0; var renders = 0;
        void Check(bool value, string why) { if (!value) throw new InvalidOperationException(why); checks++; }
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        void Step(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save(); var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Imported native predecessor is canonical"); action(game); action(copy);
            Check(game.Save() == copy.Save(), "Imported original slot has exact public saved continuation");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Imported native successor is canonical"); futures++;
        }
        foreach (var v in new[] { (Bytes: earth, Slots: new[] { 1 }), (Bytes: lateNamek, Slots: new[] { 2 }), (Bytes: thirdSlot, Slots: new[] { 2, 3 }) })
        {
            var before = Hash(v.Bytes); var image = PcCartridgeSlots.Decode(v.Bytes);
            foreach (var number in v.Slots)
            {
                var slot = image.Slot(number); var payload = slot.CopyPayload();
                Check(PcSession.CartridgeImportIssue(content, image, number) is null, "Real Earth and late-Namek slot have reconstructed native owners");
                var game = PcSession.ImportCartridgeSlot(content, image, number); imports++;
                Check(Hash(v.Bytes) == before && game.State.CartridgeImport == new PcCartridgeImport(before, number, false, slot.Map!.Value, slot.Script!.Value) &&
                    game.State.LegacyImport is null && !game.State.TestAssisted, "Raw slot uses its own immutable ancestry without old-host or assistance metadata");
                var memory = new EffectVmMemory(new byte[0x20000]);
                for (var i = 0; i < 0x3F0; i++) memory.WriteByte(0x2800 + i, payload[i]);
                for (var i = 0; i < 0xFE; i++) memory.WriteByte(0x100 + i, payload[0x3F0 + i]);
                var order = new List<int>();
                for (var i = 0; i < 9 && memory.ReadByte(0x190 + i) != 255; i++)
                {
                    var identity = memory.ReadByte(0x190 + i); order.Add(identity);
                    for (var field = 0; field < 32; field++) memory.WriteByte(0xB00 + i * 32 + field, memory.ReadByte(0x2800 + identity * 32 + field));
                }
                memory.WriteByte(0x1BB, order.Count);
                var coldRandom = new OriginalRandomState(0, 0);
                for (var i = 0; i < 5; i++) _ = coldRandom.GenerateCompactCard(content.Data.HandProfile, 0);
                memory.WriteWord(0x2F, coldRandom.Attack); memory.WriteWord(0x31, coldRandom.Defense);
                // Offline translated source cleanup only; no original processor
                // or hardware owner is executed or installed in the native game.
                PcNamekFairyReference.Reload(rom, memory);
                Check(game.State.Party.Select(p => p.Curve!.Value).SequenceEqual(order) && game.State.Party.Count == memory.ReadByte(0x1BB),
                    "03:E4F4 restores the saved ready identity order, rather than every ready bank row");
                for (var i = 0; i < game.State.Party.Count; i++) Row(game.State.Party[i], 0xB00 + i * 32, true);
                foreach (var fighter in game.State.StoredParty) Row(fighter, 0x2800 + fighter.Curve!.Value * 32, false);
                void Row(PcFighter fighter, int at, bool active)
                {
                    var record = fighter.ToRecord(content.Data);
                    Check((fighter.Id, fighter.Level, fighter.Hp, fighter.Ki, fighter.MaxHp, fighter.MaxKi, fighter.Bp, fighter.Experience) ==
                        (memory.ReadByte(at + 1), memory.ReadByte(at + 2), memory.ReadWord(at + 3), memory.ReadWord(at + 5), memory.ReadWord(at + 10), memory.ReadWord(at + 12), (long)memory.ReadLong(at + 7), memory.ReadLong(at + 15)),
                        $"Imported slot{number} {(active ? "active" : "stored")} row{fighter.Curve} preserves source resources/identity/XP");
                    Check(record.SlotFlags == memory.ReadByte(at) && record.PriorityValue == memory.ReadByte(at + 14) && record.DefenseScale == memory.ReadByte(at + 23) &&
                        record.FavoriteCardStyle == memory.ReadByte(at + 27) && fighter.Status == memory.ReadByte(at + 25) && fighter.QueuedAction == memory.ReadByte(at + 18) && fighter.ActionCursor == memory.ReadByte(at + 19),
                        $"Imported slot{number} row{fighter.Curve} follows actual field-cleanup flags/Rage/attributes/status/action"); sourceRows++;
                }
                Check(game.State.Hand.Select(c => (c.Attack, c.Defense, c.Style)).SequenceEqual(Enumerable.Range(0, 5).Select(i =>
                    ((byte)memory.ReadByte(0x143 + i * 6), (byte)memory.ReadByte(0x144 + i * 6), (byte)memory.ReadByte(0x145 + i * 6)))), "Imported hand matches source without generating replacement cards");
                Check(game.State.Inventory.Select(i => (i.Id, i.Attributes)).SequenceEqual(Enumerable.Range(0, memory.ReadByte(0x1B2)).Select(i =>
                    (memory.ReadByte(0x100 + i * 2), (byte)memory.ReadByte(0x101 + i * 2)))), "Field usability refresh preserves exact source inventory order and count");
                Check(game.State.AttackRandom == memory.ReadWord(0x2F) && game.State.DefenseRandom == memory.ReadWord(0x31) && game.State.Ticks == 0 &&
                    game.State.FrameCounterOffset == 0 && game.State.Facing == 0 && game.State.EncounterDelay == 0,
                    "Declared canonical cold-PC Continue owns boot-draw seeds/facing/clock, rather than pretending SRAM contains a live random/menu timeline");
                Check(game.State.Map == memory.ReadByte(0x1A0) && game.State.X == memory.ReadWord(0x1AA) && game.State.Y == memory.ReadWord(0x1AC) &&
                    game.State.Zeni == memory.ReadWord(0x1B4) && game.State.TrainingAllowance!.Remaining == memory.ReadByte(0x1E4), "Imported field position, money and finite allowance come from saved progress");
                for (var flag = 0; flag < 256; flag++) Check(game.QuestFlag(flag) == ((memory.ReadByte(0x170 + flag / 8) & (1 << (flag % 8))) != 0), "All persisted quest/training flags are retained");
                if (game.State.Map == 24)
                {
                    var late = game.State.LateFriezaField!;
                    var waiting = new List<int>(); for (var i = 0; i < 9 && memory.ReadByte(0x2AA0 + i) != 255; i++) waiting.Add(memory.ReadByte(0x2AA0 + i));
                    Check(game.State.Phase == PcPhase.Field && game.State.Battle is null && game.State.Story is null && game.State.Party.Count == 1 && game.State.Party[0].Curve == 0 &&
                        late.Round == 4 && late.ReadyOrder.SequenceEqual(waiting), "Late Namek Continue restores actual Goku field and the saved waiting order, with sourceE6CF round4 owner");
                    Check(late.Opponent.Id == 104 && late.Opponent.Hp == memory.ReadWord(0x2B03) && late.Opponent.MaxHp == memory.ReadWord(0x2B0A) &&
                        late.Opponent.Ki == memory.ReadWord(0x2B05) && late.Opponent.Bp == memory.ReadLong(0x2B07) && game.State.ChaseField is { Encounters: 0, FollowingRequested: false },
                        "03:C7D1's cached opponent HP/maxHP and saved body really survive import, without a manufactured new battle or earlier outcome"); lateOwners++;
                }
                var save = game.Save(); var pixels = PcFieldRenderer.Render(game);
                Check(game.Save() == save && pixels.Length == 256 * 224 * 4, "Imported field renders read-only through existing native assets"); renders++;
                Step(game, g => g.Move(0, 0));
                Check(Hash(v.Bytes) == before, "Public native continuation never repairs/writes the developer source battery image");
            }
        }
        var good = PcSession.ImportCartridgeSlot(content, PcCartridgeSlots.Decode(earth), 1).Save();
        foreach (var edit in new Action<JsonNode>[] {
            n => n["CartridgeImport"]!["SourceSha256"] = "bad", n => n["CartridgeImport"]!["Slot"] = 0,
            n => n["CartridgeImport"]!["SourceMap"] = 256, n => n["CartridgeImport"]!["SourceScript"] = -1,
            n => n["LegacyImport"] = JsonNode.Parse("{\"SourceFormat\":\"lotss-clocked-desktop-1\",\"SourceSha256\":\"" + new string('a', 64) + "\",\"SourceMap\":0}") })
        {
            var node = JsonNode.Parse(good)!; edit(node);
            try { PcSession.Restore(content, node.ToJsonString()); throw new InvalidOperationException("Malformed cartridge ancestry admitted"); }
            catch (InvalidDataException) { refusals++; }
        }
        var unsupported = (byte[])earth.Clone(); unsupported[0x100 + 0x490] = 1;
        var sum = 0; for (var i = 0; i < 0x4EE; i += 2) sum = (sum + unsupported[0x100 + i] + unsupported[0x100 + i + 1] * 256) & 65535;
        unsupported[0x100 + 0x4EE] = (byte)sum; unsupported[0x100 + 0x4EF] = (byte)(sum >> 8);
        var unsupportedHash = Hash(unsupported); var outside = PcCartridgeSlots.Decode(unsupported);
        Check(outside.Slot(1).Readable && outside.Slot(1).Map == 1 && PcSession.CartridgeImportIssue(content, outside, 1) is not null && Hash(unsupported) == unsupportedHash,
            "A valid currently unsupported chapter stays visible with its map/reason, never discarded as empty or rewritten"); refusals++;
        return new { Passed = true, Checks = checks, NativeImports = imports, SourceRows = sourceRows, LateNamekOwners = lateOwners, SavedPublicFutures = futures,
            ReadOnlyRenders = renders, Refusals = refusals,
            Scope = "Read-only original three-slot Earth/late-Namek/third-slot data reconstructs native field, exact resources/party/waitingcached104 and canonical public future; source cleanup only offline. Explicit canonical cold-PC random/clock policy; unsupported owners visible. No original CPU/firmware/player ROM, source writes, imported live timeline, earned NewGame or full NK13/campaign claim." };
    }
}
