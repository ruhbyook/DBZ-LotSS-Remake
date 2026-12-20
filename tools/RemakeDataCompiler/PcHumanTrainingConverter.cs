using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcHumanTrainingConverter
{
    private sealed record Row(int Frame,int Message,int BeforeLatch,int Latch,bool Ready,bool Confirmed,bool HudRefresh,int Progress,string Motion,string Hud,int[] Sounds);
    public static void Upgrade(string reference,string previous,string destination,string sourceOutput)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||Directory.Exists(sourceOutput))throw new IOException("Choose fresh human training outputs.");
        var textures=new Dictionary<string,byte[]>();var definitions=new Dictionary<string,PcImage>();
        string Add(byte[] pixels,int height)
        {
            var hash=Convert.ToHexString(SHA256.HashData(pixels));var id=$"story/human-training/{height}/{hash}";
            if(!textures.ContainsKey(id)){textures.Add(id,pixels);definitions.Add(id,new(id,id+".rgba",256,height,0,0,hash));}return id;
        }
        var phases=Enumerable.Range(0,4).Select(i=>new PcHumanTrainingPhaseData{Message=158+i,Text=new PcHumanTrainingTextFrame[5][]}).ToArray();var audits=new List<object>();
        for(var speed=0;speed<5;speed++)
        {
            var rows=new List<Row>();
            PcHumanTrainingReference.Probe(reference,Path.Combine(sourceOutput,$"speed-{speed}"),false,256,speed,f=>
            {
                var motion=Add(f.Pixels.AsSpan(0,167*1024).ToArray(),167);var hud=Add(f.Pixels.AsSpan(167*1024,72*1024).ToArray(),72);
                rows.Add(new(f.Frame,f.Message,f.PreviousLatch,f.Latch,f.MotionReady,f.Confirmed,f.HudRefresh,f.TextProgress,motion,hud,f.Sounds));
            },false);
            var starts=Enumerable.Range(0,4).Select(i=>i==0?0:rows.First(x=>x.Message==158+i).Frame).ToArray();
            for(var i=0;i<4;i++)
            {
                var start=starts[i];var end=i==3?rows.Count:starts[i+1];var window=rows.GetRange(start,end-start);var phase=phases[i];
                var textStart=window.First(x=>x.Message==158+i).Frame;
                var ready=window.First(x=>x.Latch is 0x82 or 0x83).Frame;
                var confirm=window.First(x=>x.Confirmed).Frame;
                var finished=window.First(x=>x.Frame>confirm&&x.Latch==0).Frame;
                var motionReady=window.First(x=>x.Ready).Frame;
                phase.Text[speed]=rows.Skip(textStart).Take(ready-textStart+1).Select(x=>new PcHumanTrainingTextFrame(x.Hud,x.Progress)).ToArray();
                var motion=rows.Skip(start).Take(motionReady-start+1).Select(x=>x.Motion).ToArray();
                var close=rows.Skip(confirm).Take(finished-confirm).Select(x=>x.Hud).ToArray();
                var transition=rows.Skip(finished).Take(end-finished).Select(x=>Add(textures[x.Motion].Concat(textures[x.Hud]).ToArray(),239)).ToArray();
                // Once motion has left the arena, the only idle display change is
                // the original arrow. Observe both steady states after page completion.
                phase.HudRefresh[speed]=window.Take(Math.Max(motion.Length,ready-start+2)).Select(x=>x.HudRefresh).ToArray();
                phase.ReadyText[speed]=rows.Skip(ready).Take(33).Select(x=>x.Hud).ToArray();
                phase.ReadyHud[speed]=rows[ready+1].Hud;
                var off=rows.First(x=>x.Frame>=ready+32&&x.Frame<confirm&&(x.Frame&15)==4).Hud;
                var on=rows.First(x=>x.Frame>=ready+32&&x.Frame<confirm&&(x.Frame&15)==12).Hud;
                var sounds=window.Where(x=>x.Frame<=motionReady).SelectMany(x=>x.Sounds.Where(c=>c!=2).Select(c=>new PcMotionCue(x.Frame-start,c))).ToArray();
                phase.SoundsBySpeed[speed]=sounds;
                if(speed==0)
                {phase.TextDelay=textStart-start;phase.LeadHud=rows.Skip(start).Take(textStart-start).Select(x=>x.Hud).ToArray();phase.Motion=motion;phase.Close=close;phase.Transition=transition;phase.Idle=[off,on];phase.ArrowPixels=Enumerable.Range(0,72*256).Where(px=>!textures[off].AsSpan(px*4,4).SequenceEqual(textures[on].AsSpan(px*4,4))).ToArray();phase.Sounds=sounds;}
                else
                {
                    if(!phase.Motion.SequenceEqual(motion)||phase.TextDelay!=textStart-start||phase.Close.Length!=close.Length||phase.Transition.Length!=transition.Length)
                    {
                        var mismatch=Enumerable.Range(0,Math.Min(phase.Motion.Length,motion.Length)).FirstOrDefault(j=>phase.Motion[j]!=motion[j],-1);
                        File.WriteAllText(Path.Combine(sourceOutput,"dependency.json"),JsonSerializer.Serialize(new{Phase=i,Speed=speed,OldMotion=phase.Motion.Length,NewMotion=motion.Length,FirstMismatch=mismatch,OldDelay=phase.TextDelay,NewDelay=textStart-start,OldClose=phase.Close.Length,NewClose=close.Length,OldTransition=phase.Transition.Length,NewTransition=transition.Length,OldSounds=phase.Sounds,NewSounds=sounds},new JsonSerializerOptions{WriteIndented=true}));
                        if(mismatch>=0){File.WriteAllBytes(Path.Combine(sourceOutput,"motion-old.rgba"),textures[phase.Motion[mismatch]]);File.WriteAllBytes(Path.Combine(sourceOutput,"motion-new.rgba"),textures[motion[mismatch]]);}
                        throw new InvalidDataException($"Training phase{i} motion/transition depends on text speed{speed}; qualify the dependency before native playback.");
                    }
                }
                audits.Add(new{Speed=speed,Phase=i,Start=start,TextStart=textStart,Ready=ready,Confirm=confirm,Finished=finished,MotionReady=motionReady,Next=end,MotionFrames=motion.Length,TextFrames=phase.Text[speed].Length,CloseFrames=close.Length,TransitionFrames=transition.Length});
            }
        }
        var metadata=new PcHumanTrainingData{Phases=phases};
        using var zip=ZipFile.OpenRead(previous);byte[] Read(string name){using var s=zip.GetEntry(name)!.Open();using var b=new MemoryStream();s.CopyTo(b);return b.ToArray();}
        var original=Read("game.json");var root=JsonNode.Parse(original)!;
        if(root["Format"]!.GetValue<string>()!="lotss-pc-content-58"||root["HumanTraining"] is not null)throw new InvalidDataException("Expected qualified format58 without human training assets.");
        var images=root["Images"]!.Deserialize<List<PcImage>>()!;var masks=root["ImageMasks"]!.Deserialize<PcImageMaskBankAsset>()!;
        images=PcImageMaskCodec.Read(Read(masks.Entry),masks,images);var preserved=images.Count;images.AddRange(definitions.Values.OrderBy(x=>x.Id,StringComparer.Ordinal));
        var bank=Read(PcSkillBankCodec.Entry);if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bank.AsSpan(14,4))!=preserved)throw new InvalidDataException("Parent animation image count differs.");
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bank.AsSpan(14,4),images.Count);root["BattleArtwork"]!["Skills"]!["BinaryBank"]!["Sha256"]=Convert.ToHexString(SHA256.HashData(bank));
        var newMasks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(newMasks)),images.Count));
        root["Images"]=JsonSerializer.SerializeToNode(images.Select(x=>x with{Priority=null,Columns=null}).ToArray());root["HumanTraining"]=JsonSerializer.SerializeToNode(metadata);
        var identity=Convert.ToHexString(SHA256.HashData(original));foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(x=>x!.GetValue<string>()==identity))list.Add(identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var result=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in zip.Entries)
            {
                using var target=result.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
                if(entry.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);root.WriteTo(writer);}
                else if(entry.FullName==PcImageMaskCodec.Entry)target.Write(newMasks);else if(entry.FullName==PcSkillBankCodec.Entry)target.Write(bank);else{using var s=entry.Open();s.CopyTo(target);}
            }
            foreach(var d in definitions.Values){using var target=result.CreateEntry(d.Entry,CompressionLevel.Fastest).Open();target.Write(textures[d.Id]);}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".human-training.json",JsonSerializer.Serialize(new{Passed=true,PreservedImages=preserved,AddedImages=definitions.Count,Phases=audits,OriginalCpuExecuted=false,RuntimeRequiresRom=false,AudioIntegrated=false,AudioClockVariantsRetained=true,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine(JsonSerializer.Serialize(new{Passed=true,PreservedImages=preserved,AddedImages=definitions.Count,PhaseCount=4,TextSpeeds=5,OriginalCpuExecuted=false}));
    }
}
