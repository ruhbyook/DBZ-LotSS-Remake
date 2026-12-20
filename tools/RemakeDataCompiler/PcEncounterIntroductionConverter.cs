using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

public static class PcEncounterIntroductionConverter
{
    public static void Upgrade(string rom, string previous, string destination, string reportPath)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh encounter introduction artwork and report paths.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        // Fresh IDA01:F871 and01:D4A3/D4D1/D4DC qualify rare easy selection,
        // formation reveal and source00's optional0C continuation.
        if(source.ReadWord(0x01F871)!=0xA2AD||source.ReadWord(0x01D4DC)!=0xA2AD)
            throw new InvalidDataException("Unexpected source encounter-introduction owner.");
        var document=Document(previous);var root=JsonNode.Parse(document)!.AsObject();
        var battle=root["BattleUi"]!.AsObject();
        if(battle["Introduction"] is not null)throw new InvalidDataException("Encounter introduction art is already present.");
        var art=Resolve(source);
        battle.Add("Introduction",JsonSerializer.SerializeToNode(art));
        var parent = Hash(document);
        AddIdentity(root["PreviousContentIdentities"]!.AsArray(), parent);
        AddIdentity(root["Opening"]!["CompatibleParentIdentities"]!.AsArray(), parent);
        var beforePayloads = Payloads(previous);
        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous, partial);
            using (var zip = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                zip.GetEntry("game.json")!.Delete();
                using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, root);
            }
            var afterPayloads = Payloads(partial);
            if (beforePayloads.Count != afterPayloads.Count || beforePayloads.Any(pair =>
                !afterPayloads.TryGetValue(pair.Key, out var hash) || hash != pair.Value))
                throw new InvalidDataException("Original non-document package payload changed.");
            using (var check = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if(check.Data.BattleUi!.Introduction?.Pages.Length!=3)
                    throw new InvalidDataException("Original encounter introduction artwork failed reload.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentIdentity = Hash(Document(destination)),
            Scripts = new[] { 0, 12 }, Pages = art.Pages.Length, SetupTicks=art.Pages.Select(p=>p.SetupTicks), ExitTicks=art.Pages.Select(p=>p.ExitTicks),
            PreservedNonDocumentPayloads = beforePayloads.Count, AllNonDocumentPayloadHashesPreserved = true,
            RuntimeRomRequired = false, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static PcEncounterIntroductionArtwork Resolve(OriginalEffectData source)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x61,1);memory.WriteByte(0x25,2);memory.WriteByte(0x27,2);
        memory.WriteByte(0xD66,0x20);memory.WriteByte(0x1D0,2);memory.WriteByte(0xEA2,0x40);
        new OriginalMessageWindows(source,memory).Redraw();
        var script=new OriginalBattleVisualScript(source,memory);script.InitializeFieldTable();script.Start(0);
        var runner=new PcCaptionMessageReference(source,memory,null,_=>{},false);
        var pages=new List<PcEncounterCaptionPage>();var page=new PcEncounterCaptionPage();
        var steps=new List<PcEncounterCaptionStep>();var setup=0;var reveal=0;
        ushort[] Words(EffectVmMemory m)=>Enumerable.Range(0,1024).Select(i=>(ushort)m.ReadWord(0x3000+i*2)).ToArray();
        int ExitTicks(EffectVmMemory completed,bool prepare)
        {
            var m=new EffectVmMemory(completed.Bytes.Span);if(prepare)m.WriteByte(0xEA2,0);
            var r=new PcCaptionMessageReference(source,m,null,_=>{},false);
            m.WriteByte(0x47,128);r.ExecuteTick();m.WriteByte(0x47,0);
            for(var tick=1;tick<=64;tick++)
            {
                m.WriteByte(0x800,0);m.WriteByte(0x808,0);r.ExecuteTick();
                if(m.ReadByte(0x72E)>=128)new OriginalMessageEvents(source,m).Execute();
                if(m.ReadByte(0x71B)<128)return tick;
            }
            throw new InvalidDataException("Original introduction exit did not complete.");
        }
        for(var tick=0;tick<4096;tick++)
        {
            memory.WriteWord(0x4F,tick);memory.WriteByte(0x47,0);memory.WriteByte(0x48,0);
            memory.WriteByte(0x800,0);memory.WriteByte(0x808,0);
            var phase=memory.ReadByte(0x71B)&15;
            if(phase==3)
            {
                page.Steps=steps.ToArray();page.SetupTicks=setup;page.EnemyRevealTick=pages.Count==1?reveal:0;
                page.Continuation=memory.ReadWord(0x728);page.ExitTicks=pages.Count==0?0:ExitTicks(memory,pages.Count==1);
                pages.Add(page);if(pages.Count==3)return new(){Pages=pages.ToArray()};
                memory.WriteByte(0x47,128);runner.ExecuteTick();memory.WriteByte(0x47,0);
                page=new();steps=[];setup=0;reveal=0;continue;
            }
            var before=Words(memory);runner.ExecuteTick();
            if(phase==1)
            {
                var after=Words(memory);steps.Add(new(Enumerable.Range(0,1024).Where(i=>before[i]!=after[i]).Select(i=>new PcEncounterCaptionWrite(i,after[i])).ToArray(),memory.ReadByte(4) is 254 or 255));
            }
            else if(steps.Count==0)setup++;
            if(memory.ReadByte(0x72E)>=128)
            {
                var ev=memory.ReadByte(0x72E)&127;if(ev is not(0 or 2))throw new InvalidDataException("Unexpected introduction event.");
                if(ev==0)reveal=setup;
                new OriginalMessageEvents(source,memory).Execute();
            }
            if((memory.ReadByte(0x71B)&15)==1&&steps.Count==0)page.Border=Words(memory);
        }
        throw new InvalidDataException("Original encounter introduction did not resolve all three pages.");
    }
    private static void Add(JsonObject target, string key, JsonNode value)
    {
        if (target[key] is not null && !JsonNode.DeepEquals(target[key], value))
            throw new InvalidDataException("Existing optional Dende artwork differs.");
        target[key] = value;
    }
    private static void AddIdentity(JsonArray identities, string parent)
    { if (!identities.Any(n => n?.GetValue<string>() == parent)) identities.Add(parent); }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Document(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var source = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open();
        using var buffer = new MemoryStream(); source.CopyTo(buffer); return buffer.ToArray();
    }
    private static Dictionary<string, string> Payloads(string path)
    {
        var result = new Dictionary<string, string>();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.FullName != "game.json"))
        { using var data = entry.Open(); result.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(data))); }
        return result;
    }
}
