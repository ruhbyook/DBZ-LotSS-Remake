using System.IO.Compression;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    // Film checks only read the original image catalogue and scene records.
    // Wait for every worker before publishing mask arrays or using skill clips.
    private PcNativeBattleGraphics? LoadAndValidateArtwork(bool deferAnimations, StartupBankReads reads)
    {
        var hasMasks = Data.Format is "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58";
        var masks = hasMasks ? Data.ImageMasks ?? throw new InvalidDataException("Missing native image masks.") : null;
        if (!hasMasks && Data.ImageMasks is not null)
            throw new InvalidDataException("Unexpected native image mask owner.");
        var hasSkills = Data.Format is "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58";
        var skills = Data.BattleArtwork?.Skills;
        if (hasSkills && skills is not { BinaryBank: not null, Clips.Length: 0 })
            throw new InvalidDataException("Missing native skill bank.");
        var skillAsset = hasSkills ? skills!.BinaryBank : null;
        var paletteAsset = skills?.PaletteBank;
        if (paletteAsset is not null && skills!.PaletteAnimations is not null)
            throw new InvalidDataException("Ambiguous native skill palette owners.");

        var catalogue = Data.Images;
        // The three binary banks each use a separate read-only archive.
        Task<List<PcImage>>? maskTask = masks is null ? null : Task.Run(() =>
            PcImageMaskCodec.Read(reads.Read(masks.Entry), masks, catalogue));
        Task<PcSkillClip[]>? skillTask = skillAsset is null ? null : Task.Run(() =>
            compact != null ? PcSkillBankCodec.ReadPages(compact.Skills, skillAsset, catalogue, reads.Read, deferAnimations) :
            deferAnimations
                ? PcSkillBankCodec.ReadDeferred(reads.Read(skillAsset.Entry), skillAsset, catalogue)
                : PcSkillBankCodec.Read(reads.Read(skillAsset.Entry), skillAsset, catalogue));
        Task<PcSkillPaletteData>? paletteTask = paletteAsset is null || lazyFilms ? null : Task.Run(() =>
            PcSkillPaletteBankCodec.Read(reads.Read(paletteAsset.Entry), paletteAsset, catalogue));
        // This is the only worker using the main archive.
        var graphics = Task.Run(LoadCurrentNativeBattleGraphics);
        var tasks = new List<Task>
        {
            graphics,
            Task.Run(() =>
            {
                if (lazyFilms) return;
                PcNamekGuardCinematicData.Validate(Data);
                PcFriezaReinforcementCinematicData.Validate(Data);
                PcTimedFriezaCinematicData.Validate(Data);
            }),
            Task.Run(() =>
            {
                if (lazyFilms) return;
                Data.FirstFrieza.FusionFilm?.Validate();
                Data.FirstFrieza.TransformationFilm?.Validate();
                Data.FirstFrieza.Map24Film?.Validate();
                Data.FirstFrieza.NamekFusionFilm?.Validate();
            }),
            Task.Run(() =>
            {
                PcLateGokuData.Validate(Data, lazyFilms);
                if (lazyFilms) return;
                Data.FinalApproach?.Validate();
            })
        };
        if (maskTask is not null) tasks.Add(maskTask);
        if (skillTask is not null) tasks.Add(skillTask);
        if (paletteTask is not null) tasks.Add(paletteTask);
        // WhenAll waits for every worker even if one fails. GetAwaiter keeps
        // the original strict decoder exception instead of AggregateException.
        Task.WhenAll(tasks).GetAwaiter().GetResult();
        if (maskTask is not null) Data.Images = maskTask.Result;
        if (skillTask is not null)
        {
            skills!.Clips = skillTask.Result;
            skills.DeferredClipValidation = deferAnimations;
        }
        if (paletteTask is not null) skills!.PaletteAnimations = paletteTask.Result;
        else if (paletteAsset != null)
        {
            var path = reads.Path;
            skills!.deferredPalettes = new(() =>
                PcSkillPaletteBankCodec.Read(ReadStartupEntry(path, paletteAsset.Entry), paletteAsset, catalogue));
        }
        Task.WhenAll(
            Task.Run(() => PcBattleArtwork.Validate(Data)),
            Task.Run(() => PcTransformationData.Validate(Data, lazyFilms)),
            Task.Run(() => PcSuperSaiyanData.Validate(Data))).GetAwaiter().GetResult();
        return graphics.Result;
    }

    // These three self-contained assets have fixed entry names. Their file reads
    // do not depend on game.json, so overlap decompression with document parsing.
    // Descriptor/hash/shape validation still uses the parsed document and still
    // finishes before the content object can reach gameplay.
    private StartupBankReads BeginStartupBankReads(string path, bool defer)
    {
        var pending = new Dictionary<string, Task<byte[]>>(StringComparer.Ordinal);
        foreach (var entry in new[] { PcImageMaskCodec.Entry, PcSkillBankCodec.Entry, PcSkillPaletteBankCodec.Entry })
            if (archive.GetEntry(entry) is not null &&
                !(defer && entry == PcSkillPaletteBankCodec.Entry && archive.GetEntry("compact.json") != null))
                pending.Add(entry, Task.Run(() => ReadStartupEntry(path, entry)));
        return new StartupBankReads(path, pending);
    }

    private sealed class StartupBankReads(string path, Dictionary<string, Task<byte[]>> pending) : IDisposable
    {
        public string Path => path;
        public byte[] Read(string entry) => pending.TryGetValue(entry, out var task)
            ? task.GetAwaiter().GetResult() : ReadStartupEntry(path, entry);

        public void Dispose()
        {
            // A bad document/descriptor must not leave file readers running or
            // replace the original validation exception with a speculative one.
            try { Task.WhenAll(pending.Values).GetAwaiter().GetResult(); }
            catch { /* Relevant read errors are propagated by Read above. */ }
            pending.Clear();
        }
    }

    private static byte[] ReadStartupEntry(string path, string entry)
    {
        using var source = ZipFile.OpenRead(path);
        var asset = source.GetEntry(entry) ?? throw new InvalidDataException("Missing PC content: " + entry);
        var bytes = new byte[checked((int)asset.Length)];
        using var input = asset.Open();
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1) throw new InvalidDataException("PC content length differs: " + entry);
        return bytes;
    }
}
