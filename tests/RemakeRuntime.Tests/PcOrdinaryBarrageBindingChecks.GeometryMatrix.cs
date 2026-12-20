using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSuperSaiyanGeometryMatrix(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string conversionManifest, string currentContent)
    {
        var checks = 0;
        var frames = 0;
        var sourceAnchorFrames = 0;
        var projectedFrames = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        var packetBytes = File.ReadAllBytes(nativeContext);
        var sourceBytes = File.ReadAllBytes(sourceProof);
        var manifestBytes = File.ReadAllBytes(conversionManifest);
        var packetSha = Sha(packetBytes);
        var sourceSha = Sha(sourceBytes);
        var charged = packetSha == "D344DBAC4B3937709DFCF3136B463012B8A757AC8960E96C80F481931F64C8AD";
        Check(charged || packetSha == "F18B689DCED72E378FB618EC3268F89D31DA32AB4ACC849CCDE3A419E1D6D668",
            "The matrix uses the exact retained actual normal or public Kami6 fixture.");
        Check(sourceSha == (charged ? "15C4BBF7800038F0AAE2CA85947ED17111F45D773340118D3420940DAD89A58D" :
            "264318FF5FCF0AA13DF69F2243578C7481103992DAA924C45F0F4542199E8485") &&
              Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
            "The actual post-header source film and cartridge remain pinned.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var manifestDocument = JsonDocument.Parse(manifestBytes);
        var input = packetDocument.RootElement;
        var source = sourceDocument.RootElement;
        var manifest = manifestDocument.RootElement;
        var row = source.GetProperty("Cases").EnumerateArray().Single();
        Check(source.GetProperty("Passed").GetBoolean() && source.GetProperty("NativeContextSha256").GetString() == packetSha &&
              !source.GetProperty("OriginalCpuExecuted").GetBoolean() && manifest.GetProperty("Passed").GetBoolean(),
            "The actual source film and additive conversion completed successfully.");
        string contentSha;
        using (var inputStream = File.OpenRead(currentContent)) contentSha = Convert.ToHexString(SHA256.HashData(inputStream));
        using (var archive = ZipFile.OpenRead(currentContent))
        using (var gameJson = archive.GetEntry("game.json")!.Open())
            Check(Convert.ToHexString(SHA256.HashData(gameJson)) == content.Identity, "The supplied archive is the loaded native content.");
        Check(manifest.GetProperty("ContentSha256").GetString() == contentSha,
            "The geometry receipt pins the actual converted archive.");
        var comparison = manifest.GetProperty("Comparisons").EnumerateArray().Single(item =>
            item.GetProperty("NativeContextSha256").GetString() == packetSha);
        var actual = input.GetProperty("ActualLocalResult");
        foreach (var field in new[] { "Hits", "Rank", "Modifier" })
            Check(comparison.GetProperty(field).GetInt32() == actual.GetProperty(field).GetInt32(), "The matrix retains actual " + field);
        Check(comparison.GetProperty("SourceProofSha256").GetString() == sourceSha &&
              comparison.GetProperty("Actor").GetInt32() == 59 && comparison.GetProperty("Target").GetInt32() == 56 &&
              comparison.GetProperty("Action").GetInt32() == 3 && comparison.GetProperty("ActualSourcePhase").GetInt32() == 2,
            "Every phase projects the same declared actual actor, recipient and source profile.");
        var clipIndex = comparison.GetProperty("NativeClip").GetInt32();
        var bank = content.Data.BattleArtwork!.Skills!;
        var clip = bank.Clips[clipIndex];
        var data = bank.PaletteAnimations ?? throw new InvalidDataException("Missing indexed source geometry.");
        var phases = comparison.GetProperty("Phases").EnumerateArray().OrderBy(item => item.GetProperty("Phase").GetInt32()).ToArray();
        var actualMotion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var actualHashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var actualCues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        var count = charged ? 652 : 583;
        Check(phases.Select(item => item.GetProperty("Phase").GetInt32()).SequenceEqual(Enumerable.Range(0, 8)) &&
              actualHashes.Length == count && actualMotion.Length == count && clip.Motion.Frames.Length == count &&
              clip.Motion.Cues.SequenceEqual(actualCues), "All eight geometry phases retain the exact movie length and finite cues.");
        var phase51 = input.GetProperty("SourceClock51").GetInt32() & 255;
        foreach (var phaseRow in phases)
        {
            var phase4F = phaseRow.GetProperty("Phase").GetInt32();
            var anchor = phase4F == 2;
            var hashes = phaseRow.GetProperty("SourceFrameHashes").Deserialize<string[]>()!;
            var motions = phaseRow.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            Check(phaseRow.GetProperty("ActualSourceAnchor").GetBoolean() == anchor &&
                  phaseRow.GetProperty("ClockOnlyProjection").GetBoolean() == !anchor &&
                  (phaseRow.GetProperty("SourceClock4F").GetInt32() & 7) == phase4F &&
                  hashes.Length == count && motions.Length == count,
                "Each phase identifies its actual-source or conditional clock-only projection scope.");
            if (anchor)
                Check(phaseRow.GetProperty("SourceClock4F").GetInt32() == input.GetProperty("SourceClock4F").GetInt32() &&
                      hashes.SequenceEqual(actualHashes) && motions.SequenceEqual(actualMotion),
                    "The phase2 anchor is identical to the immutable independent source film.");
            for (var frame = 0; frame < count; frame++)
            {
                var view = data.Frame(clipIndex, phase51, frame, phase4F);
                Check(view.Motion == motions[frame], "Selected geometry mismatch at4Fphase=" + phase4F + ", frame=" + frame);
                var picture = PcResolvedSkillRenderer.Render(content, clip, frame, 59, 56, 0, true,
                    (byte)(charged ? 3 : 0), 0, phase4F, view);
                Check(Sha(picture) == hashes[frame], "Full native geometry frame mismatch at4Fphase=" + phase4F + ", frame=" + frame);
                frames++;
                if (anchor) sourceAnchorFrames++; else projectedFrames++;
            }
        }
        Check(Sha(File.ReadAllBytes(nativeContext)) == packetSha && Sha(File.ReadAllBytes(sourceProof)) == sourceSha &&
              Sha(File.ReadAllBytes(conversionManifest)) == Sha(manifestBytes), "All fixture and receipt inputs remain unchanged.");
        return new { Passed = true, Checks = checks, Charged = charged, NativeClip = clipIndex,
            NativeContextSha256 = packetSha, SourceProofSha256 = sourceSha, ConversionManifestSha256 = Sha(manifestBytes), ContentSha256 = contentSha,
            Clock4FPhases = 8, SourceClock51Phase = phase51, NativeFrameComparisons = frames,
            IndependentActualSourceFrames = sourceAnchorFrames, ConditionalClockOnlyProjectionFrames = projectedFrames,
            AdditionalIndependentSourceFilms = 0, PublicGameplayInputs = 0, OriginalCpuExecuted = false, CampaignComplete = false };
    }
}