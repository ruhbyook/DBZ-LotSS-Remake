using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcCombatConverter
{
    internal static void Populate(PcGameData game, OriginalEffectData source)
    {
        byte[] Read(int address, int length) => Enumerable.Range(0, length).Select(i => source.ReadByte(address + i)).ToArray();
        game.KingKaiCardLimits = Read(0x03CC5C, 3); game.KingKaiDuelDrops = Read(0x1D93BA, 4);
        game.Combat = new()
        {
            KaiokenFactors = Read(0x1D8E7B,304),
            SelectorProfiles = Read(0x03903D, game.Actors.Count), RawSelectorCosts = Read(0x03884B, 256),
            SelectorSchedules = Enumerable.Range(0, 17).Select(i => Read(0x030000 | source.ReadWord(0x038FB5 + i*2), 6)).ToArray(),
            LevelCaps = Read(0x03850E, 13),
            ProgressProfiles = Enumerable.Range(0, 128).Select(id => (byte)((source.ReadByte(0x0D8269 + id / 2) >> (id % 2 == 0 ? 4 : 0)) & 15)).ToArray(),
            ProgressDeltas = Read(0x05A03E, 24), TargetPolicies = Read(0x0D8370, 128), TargetWeights = Read(0x05B3ED, 40)
        };
    }

    // Development-only upgrade reuses the already decoded images. It verifies
    // every image hash and the production loader before publishing the new pack.
    internal static void Upgrade(string reference, string previous, string destination, bool story = false, bool training = false, bool journey = false, bool kingKai = false, bool earthReturn = false, bool earthParty = false,bool vegeta = false,bool abilities = false,bool departure = false,bool namek = false,bool village = false,string? villageMedia = null,string? pursuitAssets = null)
    {
        if(villageMedia is null||pursuitAssets is null)throw new ArgumentException("Supply converted village-scenes.zip and decoded pursuit assets as the final developer upgrade arguments.");
        destination = Path.GetFullPath(destination);
        if (File.Exists(destination) || File.Exists(destination + ".partial")) throw new IOException("Preserve earlier content outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var old = ZipFile.OpenRead(previous);
        using var input = old.GetEntry("game.json")!.Open();
        var game = JsonSerializer.Deserialize<PcGameData>(input) ?? throw new InvalidDataException("Missing old data.");
        if (game.Format != (village ? "lotss-pc-content-13" : namek ? "lotss-pc-content-12" : departure ? "lotss-pc-content-11" : abilities ? "lotss-pc-content-10" : vegeta ? "lotss-pc-content-9" : earthParty ? "lotss-pc-content-8" : earthReturn ? "lotss-pc-content-7" : kingKai ? "lotss-pc-content-6" : journey ? "lotss-pc-content-5" : training ? "lotss-pc-content-4" : story ? "lotss-pc-content-3" : "lotss-pc-content-2")) throw new InvalidDataException("Expected the existing decoded world package.");
        var images = game.Images.ToDictionary(i => i.Entry, StringComparer.Ordinal);
        if (old.Entries.Count != images.Count + 1) throw new InvalidDataException("Unexpected old pack entries.");
        Populate(game, new OriginalEffectData(File.ReadAllBytes(reference))); game.Format = "lotss-pc-content-19";
        using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        {
            foreach (var entry in old.Entries.Where(e => e.FullName != "game.json"))
            {
                if (!images.TryGetValue(entry.FullName, out var image)) throw new InvalidDataException("Unexpected image.");
                using var source = entry.Open(); using var buffer = new MemoryStream(); source.CopyTo(buffer); var bytes = buffer.ToArray();
                if (bytes.Length != image.Width * image.Height * 4 || Convert.ToHexString(SHA256.HashData(bytes)) != image.Sha256) throw new InvalidDataException("Old image hash mismatch.");
                using var target = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open(); target.Write(bytes);
            }
            void Image(string id,int width,int height,byte[] bytes,int x,int y)
            {
                var entry="images/"+id+".rgba";
                game.Images.Add(new(id,entry,width,height,x,y,Convert.ToHexString(SHA256.HashData(bytes))));
                using var target=output.CreateEntry(entry,CompressionLevel.Fastest).Open();target.Write(bytes);
            }
            if(!vegeta&&!abilities&&!departure&&!namek&&!village)
            {
            if (!training && !journey && !kingKai && !earthReturn && !earthParty) PcEarlyStoryConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            if (!kingKai && !earthReturn && !earthParty) PcTrainingJourneyConverter.Populate(game, new OriginalEffectData(File.ReadAllBytes(reference)), Image);
            if(!earthParty) PcEarthReturnConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcEarthPartyConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            }
            if(!abilities&&!departure&&!namek&&!village)new PcFieldArtConverter(new OriginalEffectData(File.ReadAllBytes(reference))).PopulateEarthGohan(game,Image);
            PcVegetaDepartureConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcNamekJourneyConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcNamekVillageConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcVillageSceneConverter.Populate(game,villageMedia,Image);
            PcPursuitConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),pursuitAssets,Image);
            PcNamekChildConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcNamekCaveConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            PcNamekCuiConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
            using var json = output.CreateEntry("game.json", CompressionLevel.Fastest).Open(); JsonSerializer.Serialize(json, game);
        }
        using (var checkedContent = new PcContent(destination + ".partial",intermediateFormat:19))
            Console.WriteLine($"Validated independent combat package: {checkedContent.Data.Images.Count} decoded images, with {images.Count} earlier image hashes preserved.");
        File.Move(destination + ".partial", destination);
        File.WriteAllText(destination + ".conversion.json", JsonSerializer.Serialize(new { game.Format, Parent = Path.GetFullPath(previous),
            ParentSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))), Images = game.Images.Count, PreservedImages = images.Count,
            CpuExecuted = false, CopiesCartridge = false, OutputSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination))) }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
