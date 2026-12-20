using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcCartridgeFileChecks
{
    internal static object Run(PcContent content, string lateSramPath, string report, int humanSlot = 2)
    {
        var folder = Path.GetFullPath(report + ".cartridge-files");
        if (Directory.Exists(folder)) throw new IOException("Preserve previous cartridge-file evidence; choose a fresh report.");
        Directory.CreateDirectory(folder);
        var checks = 0; var failures = 0; var recoveredLoads = 0;
        void Check(bool value, string why) { if (!value) throw new InvalidOperationException(why); checks++; }
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var sourcePath = Path.GetFullPath(lateSramPath);
        var source = File.ReadAllBytes(sourcePath); var sourceHash = Hash(source);
        Check(sourceHash == "64c1eafa1dc27fd8a310fa7cba362317339161fbc87e86aa02e64ab7c96e0e70" && humanSlot == 2,
            "Filesystem acceptance uses the actual qualified late8195 original slot2 fixture");
        var sourceWritten = File.GetLastWriteTimeUtc(sourcePath); var sourceAttributes = File.GetAttributes(sourcePath);
        var live = PcSession.New(content, skipOpening: true); var originalLive = live; var originalSave = live.Save();
        // The Host evaluates and validates the successor before assigning it.
        // The same ordinary read API is exercised here without an OS dialog.
        void ReplaceFromCartridge(string path, int selected) => live = PcSaveFiles.ReadCartridge(content, path, selected);
        var actual = PcSaveFiles.ReadCartridge(content, sourcePath, humanSlot);
        var native = actual.Save();
        Check(actual.State is { Map: 24, Phase: PcPhase.Field, Battle: null, Story: null } && actual.State.LateFriezaField is { Round: 4, Opponent.Id: 104 } &&
            actual.State.CartridgeImport is { Slot: 2, RecoveredFromBackup: false } origin && origin.SourceSha256 == sourceHash,
            "Actual filesystem import returns its qualified late-Namek field, cached Frieza and cartridge ancestry");
        Check(ReferenceEquals(live, originalLive) && live.Save() == originalSave, "Reading a candidate does not replace the already open game");
        void SourcePreserved(string why)
        {
            Check(Hash(File.ReadAllBytes(sourcePath)) == sourceHash && File.GetLastWriteTimeUtc(sourcePath) == sourceWritten && File.GetAttributes(sourcePath) == sourceAttributes,
                why + ": original battery bytes, write time and attributes stay unchanged");
        }
        SourcePreserved("Successful raw import");
        var raw = Path.Combine(folder, "late-original.sram"); File.WriteAllBytes(raw, source);
        var rawAttributes = File.GetAttributes(raw); File.SetAttributes(raw, rawAttributes | FileAttributes.ReadOnly);
        try
        {
            ReplaceFromCartridge(raw, humanSlot);
            Check(live.Save() == native && Hash(File.ReadAllBytes(raw)) == sourceHash && (File.GetAttributes(raw) & FileAttributes.ReadOnly) != 0,
                "Read-only cartridge input loads without repair writes or attribute changes");
        }
        finally { File.SetAttributes(raw, rawAttributes); }
        var nativePath = Path.Combine(folder, "imported.pcsave.json"); PcSaveFiles.Write(live, nativePath);
        Check(File.ReadAllText(nativePath) == native && PcSaveFiles.Read(content, nativePath).Save() == native,
            "Cartridge import saves and reloads through the actual native filesystem path with exact ancestry/state");
        var baseline = live.Save(); var current = live;
        void StableLive(string why)
        {
            Check(ReferenceEquals(live, current) && live.Save() == baseline, why + ": the open native game is unchanged");
            Check(Hash(File.ReadAllBytes(raw)) == sourceHash, why + ": owned valid cartridge copy is unchanged");
            Check(File.ReadAllText(nativePath) == native, why + ": existing native snapshot is unchanged");
            SourcePreserved(why);
        }
        void Recovery(string why)
        {
            var candidate = PcSaveFiles.ReadCartridge(content, raw, humanSlot);
            Check(candidate.Save() == native, why + ": a later valid cartridge selection still reconstructs the exact saved game"); recoveredLoads++;
            StableLive(why + " recovery");
        }
        void Reject(string path, Func<Exception, bool> expected, string why)
        {
            var exists = File.Exists(path); var digest = exists ? Hash(File.ReadAllBytes(path)) : null;
            var rejected = false;
            try { ReplaceFromCartridge(path, humanSlot); }
            catch (Exception error) when (expected(error)) { rejected = true; failures++; }
            Check(rejected, why + ": actual read path reports the expected recoverable failure");
            Check(exists ? Hash(File.ReadAllBytes(path)) == digest : !File.Exists(path), why + ": failed input is not repaired, replaced or created");
            StableLive(why); Recovery(why);
        }
        var shortFile = Path.Combine(folder, "wrong-size.srm"); File.WriteAllBytes(shortFile, source[..^1]);
        Reject(shortFile, error => error is InvalidDataException, "Wrong-size input");
        var corrupt = (byte[])source.Clone(); var root = 0x100 + (humanSlot - 1) * 0x500;
        corrupt[root + 3] ^= 1; corrupt[root + 0x1000 + 3] ^= 1;
        var corruptFile = Path.Combine(folder, "corrupt.sav"); File.WriteAllBytes(corruptFile, corrupt);
        Reject(corruptFile, error => error is InvalidDataException, "Corrupt primary and backup");
        var unsignedFile = Path.Combine(folder, "no-game.srm"); File.WriteAllBytes(unsignedFile, new byte[8192]);
        Reject(unsignedFile, error => error is InvalidDataException, "No signed game in selected slot");
        // This component deliberately changes a diagnostic COPY only. A valid
        // byte-format slot with an unowned saved location must stay visible and
        // refused, rather than being mapped to an invented outdoor session.
        var unsupported = (byte[])source.Clone(); unsupported[root + 0x491] = 128;
        var sum = 0; for (var i = 0; i < 0x4EE; i += 2) sum = (sum + unsupported[root + i] + unsupported[root + i + 1] * 256) & 65535;
        unsupported[root + 0x4EE] = (byte)sum; unsupported[root + 0x4EF] = (byte)(sum >> 8);
        var unsupportedFile = Path.Combine(folder, "unsupported-location.sram"); File.WriteAllBytes(unsupportedFile, unsupported);
        var visible = PcCartridgeSlots.Decode(File.ReadAllBytes(unsupportedFile)).Slot(humanSlot);
        Check(visible.Readable && visible.Status == PcCartridgeSlotStatus.Valid && visible.Map == 24 &&
            PcSession.CartridgeImportIssue(content, PcCartridgeSlots.Decode(unsupported), humanSlot) is not null,
            "Unsupported saved location remains a visible signed slot with a reason");
        Reject(unsupportedFile, error => error is InvalidDataException, "Unsupported saved location");
        Reject(Path.Combine(folder, "missing.srm"), error => error is FileNotFoundException, "Missing input");
        using (var held = new FileStream(raw, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var rejected = false;
            try { ReplaceFromCartridge(raw, humanSlot); }
            catch (IOException) { rejected = true; failures++; }
            Check(rejected && ReferenceEquals(live, current) && live.Save() == baseline, "Locked input is recoverably refused without replacing the open game");
        }
        StableLive("Locked input after release"); Recovery("Locked input after release");
        ReplaceFromCartridge(raw, humanSlot);
        Check(!ReferenceEquals(live, current) && live.Save() == native, "A successful retry replaces the session only after complete cartridge reconstruction");
        var rescue = Path.Combine(folder, "continued.pcsave.json"); PcSaveFiles.Write(live, rescue);
        Check(PcSaveFiles.Read(content, rescue).Save() == native, "Ordinary native Save/Load remains available after cartridge read failures");
        SourcePreserved("Completed filesystem acceptance");
        return new { Passed = true, Checks = checks, ExpectedReadFailures = failures, RecoveredValidSelections = recoveredLoads,
            ActualFixturePath = sourcePath, SourceSha256 = sourceHash, SourceUnchanged = true, SelectedHumanSlot = humanSlot,
            ReadOnlyInputAccepted = true, NativeFilesystemRoundTrip = true, Files = folder,
            PlayerFilesTouched = false, GameWindowOpened = false, OriginalCpuExecuted = false, EarnedCampaignClaim = false,
            Scope = "Actual read-only qualified late-Namek cartridge file -> native owner -> native saved file; wrong-size, damaged, unsupported, unsigned, missing and locked inputs preserve original bytes/live session, followed by valid selection recovery. Diagnostic copies only; no player/source writes or campaign outcome claim." };
    }
}
