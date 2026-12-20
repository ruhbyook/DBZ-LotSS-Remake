using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    private sealed record CompactIndex(string Identity, string Document, string Motion,
        Dictionary<string, string> Scenes, List<TilePage> Pages, PcSkillBankCodec.Page[] Skills,
        string? Poses = null);
    private CompactIndex? compact;
    private bool lazyFilms;
    private static string SceneName(string name) => "scenes/" + name + ".json";
    private static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    // Convert a verified independent pack. The original document's hash is the
    // save key. The smaller document and each external bank get separate hashes.
    public static void PackCompact(string source, string destination)
    {
        using var input = ZipFile.OpenRead(source);
        if (input.GetEntry("compact.json") != null) throw new InvalidDataException("Already packed.");
        using var file = new FileStream(destination, FileMode.CreateNew);
        using var output = new ZipArchive(file, ZipArchiveMode.Create);
        var asset = input.GetEntry("game.json")!;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var raw = asset.Open();
        using var document = new DocumentReadStream(raw, hash, checked((int)asset.Length));
        var data = JsonSerializer.Deserialize<PcGameData>(document, DocumentJsonOptions)!;
        if (document.BytesRead != asset.Length) throw new InvalidDataException("Incomplete document.");
        string identity = Convert.ToHexString(hash.GetHashAndReset());
        string Write(string path, byte[] bytes)
        {
            using var stream = output.CreateEntry(path).Open();
            stream.Write(bytes);
            return Digest(bytes);
        }
        var scenes = new Dictionary<string, string>();
        void Extract<T>(string name, T? scene) where T : class
        {
            if (scene != null)
                scenes.Add(name, Write(SceneName(name), JsonSerializer.SerializeToUtf8Bytes(scene, DocumentJsonOptions)));
        }
        Extract("FinalApproach", data.FinalApproach);
        data.FinalApproach = null;
        Extract("NamekGuardCinematic", data.NamekGuardCinematic);
        data.NamekGuardCinematic = null;
        Extract("FriezaReinforcementCinematic", data.FriezaReinforcementCinematic);
        data.FriezaReinforcementCinematic = null;
        Extract("TimedFriezaCinematic", data.TimedFriezaCinematic);
        data.TimedFriezaCinematic = null;
        Extract("FirstFrieza.FusionFilm", data.FirstFrieza?.FusionFilm);
        if (data.FirstFrieza != null) data.FirstFrieza.FusionFilm = null;
        Extract("FirstFrieza.TransformationFilm", data.FirstFrieza?.TransformationFilm);
        if (data.FirstFrieza != null) data.FirstFrieza.TransformationFilm = null;
        Extract("FirstFrieza.Map24Film", data.FirstFrieza?.Map24Film);
        if (data.FirstFrieza != null) data.FirstFrieza.Map24Film = null;
        Extract("FirstFrieza.NamekFusionFilm", data.FirstFrieza?.NamekFusionFilm);
        if (data.FirstFrieza != null) data.FirstFrieza.NamekFusionFilm = null;
        Extract("Transformations.FinalFormFilm", data.Transformations?.FinalFormFilm);
        if (data.Transformations != null) data.Transformations.FinalFormFilm = null;
        Extract("Transformations.DendeBlast", data.Transformations?.DendeBlast);
        if (data.Transformations != null) data.Transformations.DendeBlast = null;
        Extract("LateGoku.Return", data.LateGoku?.Return);
        if (data.LateGoku != null) data.LateGoku.Return = null;
        Write("title/boot.json", JsonSerializer.SerializeToUtf8Bytes(data.Title, DocumentJsonOptions));
        var motion = Write("motion.bin", EncodeMotion(data));
        var core = Write("game.json", JsonSerializer.SerializeToUtf8Bytes(data, DocumentJsonOptions));
        var pages = new List<TilePage>();
        var poses = Write(PoseEntry, PackPoses(input, data.Images.Where(IsCharacter)));
        PackTiles(input, output, data.Images.Where(image => !IsCharacter(image)).ToList(), pages);
        var skills = PcSkillBankCodec.PackPages(ReadStartupEntry(source, PcSkillBankCodec.Entry),
            data.BattleArtwork!.Skills!.BinaryBank!, data.Images, output);
        var images = data.Images.Select(i => i.Entry).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in input.Entries)
        {
            if (entry.FullName == PcSkillBankCodec.Entry || entry.FullName == "game.json" || images.Contains(entry.FullName)) continue;
            using var original = entry.Open();
            using var copy = output.CreateEntry(entry.FullName).Open();
            original.CopyTo(copy);
        }
        Write("compact.json", JsonSerializer.SerializeToUtf8Bytes(new CompactIndex(identity, core, motion, scenes, pages, skills, poses)));
    }

    private string OpenCompact(string path, string digest, bool defer)
    {
        if (archive.GetEntry("compact.json") == null) return digest;
        compact = JsonSerializer.Deserialize<CompactIndex>(Read("compact.json"))
            ?? throw new InvalidDataException("Missing pack index.");
        if (digest != compact.Document || compact.Identity.Length != 64 || !compact.Identity.All(Uri.IsHexDigit))
            throw new InvalidDataException("Invalid compact game document.");
        if (compact.Poses != null) IndexPoses(compact.Poses);
        IndexTiles(compact.Pages);
        for (int p = 0; p < compact.Skills.Length; p++)
        {
            var page = compact.Skills[p];
            long stored = page.CommandBytes == 0 ? page.Lengths.Sum(n => (long)n) : page.CommandBytes;
            if (stored is < 1 or > 16000000 || archive.GetEntry(PcSkillBankCodec.PageName(p))?.Length != stored)
                throw new InvalidDataException("Missing skill page.");
        }
        var motion = Read("motion.bin");
        if (Digest(motion) != compact.Motion) throw new InvalidDataException("Invalid motion data.");
        DecodeMotion(motion);
        lazyFilms = defer;
        var found = 0;
        Lazy<T>? Scene<T>(string name, Action<T> validate) where T : class
        {
            if (!compact.Scenes.TryGetValue(name, out var checksum)) return null;
            if (archive.GetEntry(SceneName(name))?.Length is not (> 0 and <= 300000000))
                throw new InvalidDataException("Missing scene: " + name);
            found++;
            return new Lazy<T>(() =>
            {
                var bytes = ReadStartupEntry(path, SceneName(name));
                if (Digest(bytes) != checksum) throw new InvalidDataException("Damaged scene: " + name);
                var value = JsonSerializer.Deserialize<T>(bytes, DocumentJsonOptions)
                    ?? throw new InvalidDataException("Empty scene: " + name);
                if (defer) validate(value);
                return value;
            });
        }
        Data.deferredFinalApproach = Scene<PcFinalApproachData>("FinalApproach",
            film => film.Validate());
        Data.deferredNamekGuardCinematic = Scene<PcNamekGuardCinematicData>("NamekGuardCinematic",
            film => PcNamekGuardCinematicData.Validate(new PcGameData { NamekGuardCinematic = film, Images = Data.Images, Format = Data.Format }));
        Data.deferredFriezaReinforcementCinematic = Scene<PcFriezaReinforcementCinematicData>("FriezaReinforcementCinematic",
            film => PcFriezaReinforcementCinematicData.Validate(new PcGameData { FriezaReinforcementCinematic = film, Images = Data.Images, Format = Data.Format }));
        Data.deferredTimedFriezaCinematic = Scene<PcTimedFriezaCinematicData>("TimedFriezaCinematic",
            film => PcTimedFriezaCinematicData.Validate(new PcGameData { TimedFriezaCinematic = film, Images = Data.Images, Format = Data.Format }));
        Data.FirstFrieza.deferredFusionFilm = Scene<PcNailFusionFilmData>("FirstFrieza.FusionFilm",
            film => film.Validate());
        Data.FirstFrieza.deferredTransformationFilm = Scene<PcFirstFriezaTransformFilmData>("FirstFrieza.TransformationFilm",
            film => film.Validate());
        Data.FirstFrieza.deferredMap24Film = Scene<PcMap24FilmData>("FirstFrieza.Map24Film",
            film => film.Validate());
        Data.FirstFrieza.deferredNamekFusionFilm = Scene<PcNamekFusionFilmData>("FirstFrieza.NamekFusionFilm",
            film => film.Validate());
        if (Data.Transformations != null) Data.Transformations.deferredFinalFormFilm = Scene<PcFinalFormFilmData>("Transformations.FinalFormFilm",
            film => film.Validate());
        if (Data.Transformations != null) Data.Transformations.deferredDendeBlast = Scene<PcDendeBlastFilmData>("Transformations.DendeBlast",
            film => film.Validate());
        if (Data.LateGoku != null) Data.LateGoku.deferredReturn = Scene<PcGokuReturnData>("LateGoku.Return",
            film => film.Validate());
        if (found != compact.Scenes.Count) throw new InvalidDataException("Unknown compact scene.");
        return compact.Identity;
    }

    // One signed delta per motion channel. Keep cues and clip ordering in the
    // catalogue so that normal combat validation and playback stay unchanged.
    private static byte[] EncodeMotion(PcGameData data)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        foreach (var clip in data.BattleArtwork!.Motion!.Clips)
        {
            writer.Write(clip.Frames.Length);
            var prev = new int[15];
            void Delta(int i, int value)
            {
                int d = unchecked(value - prev[i]);
                writer.Write7BitEncodedInt((d << 1) ^ (d >> 31));
                prev[i] = value;
            }
            foreach (var f in clip.Frames)
            {
                Delta(0, f.LeftX);
                Delta(1, f.LeftY);
                Delta(2, f.LeftPose);
                Delta(3, f.LeftFlags);
                Delta(4, f.RightX);
                Delta(5, f.RightY);
                Delta(6, f.RightPose);
                Delta(7, f.RightFlags);
                Delta(8, f.CameraX);
                Delta(9, f.CameraY);
                Delta(10, f.NearX);
                Delta(11, f.NearY);
                Delta(12, f.FarX);
                Delta(13, f.FarY);
                Delta(14, f.Layers);
            }
            clip.Frames = [];
        }
        return stream.ToArray();
    }

    private void DecodeMotion(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes, false));
        foreach (var clip in Data.BattleArtwork!.Motion!.Clips)
        {
            int count = reader.ReadInt32();
            if (clip.Frames.Length != 0 || count is < 1 or > 1800) throw new InvalidDataException("Invalid motion length.");
            clip.Frames = new PcMotionFrame[count];
            var prev = new int[15];
            int Next(int i)
            {
                int d = reader.Read7BitEncodedInt();
                return prev[i] = unchecked(prev[i] + ((d >>> 1) ^ -(d & 1)));
            }
            for (int i = 0; i < count; i++)
                clip.Frames[i] = new(Next(0), Next(1), Next(2), Next(3), Next(4), Next(5), Next(6), Next(7),
                    Next(8), Next(9), Next(10), Next(11), Next(12), Next(13), Next(14));
        }
        if (reader.BaseStream.Position != bytes.Length) throw new InvalidDataException("Unexpected motion data.");
    }
}
