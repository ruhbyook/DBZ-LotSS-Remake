using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcCartridgeSlotChecks
{
    internal static object Run(byte[] earth, byte[] lateNamek, byte[] thirdSlot)
    {
        var checks = 0; var cases = 0; var immutable = 0;
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        void Check(bool value, string why) { if (!value) throw new InvalidOperationException(why); checks++; }
        PcCartridgeImage Decode(byte[] bytes)
        {
            var before = Hash(bytes); var decoded = PcCartridgeSlots.Decode(bytes);
            Check(Hash(bytes) == before && decoded.SourceSha256 == before, "Slot decoding preserves every source byte and records exact ancestry"); immutable++;
            Check(decoded.Slots.Count == 3 && decoded.Slots.Select(s => s.Number).SequenceEqual(new[] { 1, 2, 3 }), "All three slots remain explicitly selectable");
            return decoded;
        }
        Check(Hash(earth) == "1e011f75810c8be4e42f35988d168a8d94c36597754c1b14e3e9bbd9af241532", "Qualified retained Earth original-save bytes");
        Check(Hash(lateNamek) == "64c1eafa1dc27fd8a310fa7cba362317339161fbc87e86aa02e64ab7c96e0e70", "Qualified retained late-Namek original-save bytes");
        Check(Hash(thirdSlot) == "aa53ea062c8bd25ba7b701819db299765f1ceb7ed449f1a3e6bf6e7d743ceef9", "Qualified retained third-slot original-save bytes");
        foreach (var v in new[] { (Bytes: earth, Valid: new[] { 1 }, Map: 0, Script: 0),
            (Bytes: lateNamek, Valid: new[] { 2 }, Map: 24, Script: 63), (Bytes: thirdSlot, Valid: new[] { 2, 3 }, Map: 24, Script: 63) })
        {
            var image = Decode(v.Bytes);
            foreach (var slot in image.Slots)
            {
                Check(slot.Readable == v.Valid.Contains(slot.Number), "Real fixtures retain original slot occupancy, including two late-Namek entries");
                if (!slot.Readable) { Check(slot.Status == PcCartridgeSlotStatus.NoSignature, "Unsigned fixture slot stays unsigned"); continue; }
                Check(slot.Status == PcCartridgeSlotStatus.Valid && slot.Map == v.Map && slot.Script == v.Script && slot.PrimaryChecksumValid && slot.BackupChecksumValid,
                    "Valid late maps remain visible in decoder results instead of being silently hidden as empty");
                var root = 0x100 + (slot.Number - 1) * 0x500; var block = slot.CopyPayload();
                Check(block.SequenceEqual(v.Bytes.AsSpan(root, 0x4F0).ToArray()), "Primary checksum decision retains every selected payload byte");
                var sum = 0; for (var i = 0; i < 0x4EE; i += 2) sum = (sum + block[i] + block[i + 1] * 256) & 65535;
                Check(sum == block[0x4EE] + block[0x4EF] * 256, "03:E6F0 sums little-endian words modulo65536 over exactly4EE bytes");
                var identity = block[0x480];
                Check(slot.LeaderIdentity == identity && slot.LeaderLevel == block[identity * 32 + 2], "Leader preview follows persisted0190 roster order, not arbitrary bank order");
                block[0] ^= 255; Check(block[0] != slot.CopyPayload()[0], "Returned payload cannot mutate the decoder's retained block"); cases++;
            }
        }
        const int primary = 0x100, backup = 0x1100;
        void Stamp(byte[] image, int root)
        {
            var sum = 0; for (var i = 0; i < 0x4EE; i += 2) sum = (sum + image[root + i] + image[root + i + 1] * 256) & 65535;
            image[root + 0x4EE] = (byte)sum; image[root + 0x4EF] = (byte)(sum >> 8);
        }
        var differentBackup = (byte[])earth.Clone(); differentBackup[backup + 0x490] = 9; Stamp(differentBackup, backup);
        var chosen = Decode(differentBackup).Slot(1);
        Check(chosen.Status == PcCartridgeSlotStatus.Valid && chosen.Map == 0 && chosen.CopyPayload().SequenceEqual(earth.AsSpan(primary, 0x4F0).ToArray()),
            "A valid primary wins even when the equally valid backup has different progress"); cases++;
        foreach (var offset in new[] { 0, 3, 0x19F, 0x3DF, 0x3E8, 0x3EF, 0x3F0, 0x480, 0x4ED, 0x4EE, 0x4EF })
        {
            var damaged = (byte[])earth.Clone(); damaged[primary + offset] ^= 1;
            chosen = Decode(damaged).Slot(1);
            Check(chosen.Status == PcCartridgeSlotStatus.RecoveredFromBackup && chosen.RecoveredFromBackup && !chosen.PrimaryChecksumValid && chosen.BackupChecksumValid &&
                chosen.Readable && chosen.CopyPayload().SequenceEqual(earth.AsSpan(backup, 0x4F0).ToArray()),
                $"Primary damage at{offset:X3} selects exact authenticated backup without repair writes");
            var twiceDamaged = (byte[])damaged.Clone(); twiceDamaged[backup + 3] ^= 1; chosen = Decode(twiceDamaged).Slot(1);
            Check(chosen.Status == PcCartridgeSlotStatus.Corrupt && !chosen.Readable && chosen.Map is null && chosen.Issue is not null,
                "Both bad checksums remain a reported damaged slot, never a fabricated field"); cases += 2;
        }
        foreach (var offset in Enumerable.Range(0x3E0, 8))
        {
            var unsigned = (byte[])earth.Clone(); unsigned[primary + offset] ^= 1; chosen = Decode(unsigned).Slot(1);
            Check(chosen.Status == PcCartridgeSlotStatus.NoSignature && !chosen.Readable && chosen.BackupChecksumValid,
                "03:E70E primary-signature admission gate does not resurrect a slot from backup"); cases++;
        }
        var unsignedBackup = (byte[])earth.Clone(); unsignedBackup[primary + 3] ^= 1; unsignedBackup[backup + 0x3E0] ^= 1; Stamp(unsignedBackup, backup);
        chosen = Decode(unsignedBackup).Slot(1);
        Check(chosen.Status == PcCartridgeSlotStatus.RecoveredFromBackup && chosen.BackupChecksumValid && !chosen.SelectedSignatureValid && !chosen.Readable && chosen.Issue is not null,
            "Checksum-selected unsigned backup is reported accurately and never admitted as a native game"); cases++;
        foreach (var size in new[] { 0, 8191, 8193, 32768 })
        {
            try { PcCartridgeSlots.Decode(new byte[size]); throw new InvalidOperationException("Wrong-sized SRAM admitted"); }
            catch (InvalidDataException) { checks++; }
        }
        foreach (var number in new[] { -1, 0, 4 })
        {
            try { Decode(earth).Slot(number); throw new InvalidOperationException("Invalid slot number admitted"); }
            catch (ArgumentOutOfRangeException) { checks++; }
        }
        return new { Passed = true, Checks = checks, SlotCases = cases, ImmutableInputs = immutable, RetainedFixtureImages = 3,
            Scope = "Pure read-only8KiB/three-slot format, source primary-signature gate, LE checksum, primary precedence and backup selection; actual Earth/late-Namek/third-slot developer fixtures. No CPU/ROM/firmware, file repair, earned campaign claim or native-context acceptance from the decoder alone." };
    }
}
