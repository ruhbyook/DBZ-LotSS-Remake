using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcHumanTrainingSoundConverter
{
    public static void Upgrade(string reference,string previous,string destination,string sourceOutput)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||Directory.Exists(sourceOutput))throw new IOException("Choose fresh training sound outputs.");
        using var zip=ZipFile.OpenRead(previous);byte[] Read(string name){using var stream=zip.GetEntry(name)!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);return buffer.ToArray();}
        var original=Read("game.json");var rootData=JsonNode.Parse(original)!;var data=rootData["HumanTraining"]!.Deserialize<PcHumanTrainingData>()!;
        if(data.NativeImpactSounds||data.Phases.Length!=4)throw new InvalidDataException("Expected the qualified visual scene without native impact audio.");
        PcHumanTrainingImpactCue[][]? canonical=null;PcHumanTrainingImpactCue[][]? canonicalTransitions=null;var audits=new List<object>();
        foreach(var (speed,clock) in Enumerable.Range(0,5).Select(s=>(s,0)).Append((0,1)))
        {
            var output=Path.Combine(sourceOutput,$"speed-{speed}-clock-{clock}");PcHumanTrainingReference.Probe(reference,output,false,256,speed,null,false,clock);
            using var source=JsonDocument.Parse(File.ReadAllText(Path.Combine(output,"source.json")));var root=source.RootElement;
            var requests=root.GetProperty("ImpactRequests").Deserialize<PcHumanTrainingSoundRequest[]>()!;
            var changes=root.GetProperty("MessageChanges").EnumerateArray().ToArray();
            var starts=Enumerable.Range(0,4).Select(i=>i==0?0:changes.First(x=>x.GetProperty("Message").GetInt32()==158+i).GetProperty("Frame").GetInt32()).ToArray();
            var cues=new PcHumanTrainingImpactCue[4][];var transitions=new PcHumanTrainingImpactCue[4][];
            for(var i=0;i<4;i++)
            {
                var end=i==3?root.GetProperty("Frames").GetInt32():starts[i+1];var bridge=end-data.Phases[i].Transition.Length;
                var window=requests.Where(x=>x.Frame>=starts[i]&&x.Frame<end).ToArray();
                PcHumanTrainingImpactCue Cue(PcHumanTrainingSoundRequest x,int start)=>new(x.Frame-start,x.ClockDependent?28:x.Command,x.ClockDependent);
                cues[i]=window.Where(x=>x.Frame-starts[i]<data.Phases[i].Motion.Length).Select(x=>Cue(x,starts[i])).ToArray();
                transitions[i]=window.Where(x=>x.Frame>=bridge).Select(x=>Cue(x,bridge)).ToArray();
                if(cues[i].Length+transitions[i].Length!=window.Length)throw new InvalidDataException("An impact request escaped the moving or transition scene owner.");
            }
            if(canonical is null){canonical=cues;canonicalTransitions=transitions;}
            else for(var i=0;i<4;i++)if(!canonical[i].SequenceEqual(cues[i])||!canonicalTransitions![i].SequenceEqual(transitions[i]))throw new InvalidDataException("Training requests depend on dialogue/clock beyond the named native rule.");
            if(requests.Length!=23)throw new InvalidDataException("Unexpected training impact count.");
            audits.Add(new{Speed=speed,Clock=clock,Starts=starts,Requests=requests.Length,Delivered=root.GetProperty("Sounds").GetArrayLength()});
        }
        data.NativeImpactSounds=true;for(var i=0;i<4;i++){data.Phases[i].Impacts=canonical![i];data.Phases[i].TransitionImpacts=canonicalTransitions![i];}rootData["HumanTraining"]=JsonSerializer.SerializeToNode(data);
        var identity=Convert.ToHexString(SHA256.HashData(original));foreach(var list in new[]{rootData["PreviousContentIdentities"]!.AsArray(),rootData["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(x=>x!.GetValue<string>()==identity))list.Add(identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var result=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))foreach(var entry in zip.Entries)
        {
            using var target=result.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
            if(entry.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);rootData.WriteTo(writer);}else{using var stream=entry.Open();stream.CopyTo(target);}
        }
        File.Move(destination+".partial",destination);
        var report=new{Passed=true,SourceCases=audits,ImpactRequests=23,NativeImpactSounds=true,AllImageAndAnimationPayloadsRetained=true,OriginalCpuExecuted=false,AudioEngineExecuted=false,RuntimeRequiresRom=false,ImpactPcmConverted=false,FullCampaignComplete=false};
        File.WriteAllText(destination+".human-sounds.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(JsonSerializer.Serialize(report));
    }
}
