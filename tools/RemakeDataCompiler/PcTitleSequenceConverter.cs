using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTitleSequenceConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(report))throw new IOException("Choose fresh native title sequence outputs.");
        var raw=File.ReadAllBytes(rom);var sourceSha=Convert.ToHexString(SHA256.HashData(raw));if(sourceSha!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Unexpected title source.");
        var source=new OriginalEffectData(raw);if(source.ReadByte(0x00809C)!=0x20||source.ReadWord(0x00809D)!=0x9D97||source.ReadWord(0x00A961)!=0x5620)throw new InvalidDataException("Unexpected title root/poll contract.");
        byte[] document;using(var zip=ZipFile.OpenRead(previous))using(var input=zip.GetEntry("game.json")!.Open())using(var copy=new MemoryStream()){input.CopyTo(copy);document=copy.ToArray();}
        var root=JsonNode.Parse(document)!.AsObject();if(root["Title"] is null||root["Title"]!["Sequence"] is not null)throw new InvalidDataException("Package native Mode1 title artwork first, once.");
        var vram=new BlobStore();var palettes=new BlobStore();var objects=new BlobStore();var mode1=new BlobStore();
        var engine=new PcTitleSequenceSource(source);var cold=new List<PcTitleSequenceFrame>();var attract=new List<PcTitleSequenceFrame>();var skips=new List<object>();int skipWaits=0;var skipKinds=new HashSet<string>();
        PcTitleSequenceFrame Frame(PcTitleSequenceSource s,PcTitleSequenceSource.Step step,bool isCold)=>s.Frame(step,isCold,vram.Add,palettes.Add,objects.Add,mode1.Add);
        void QualifySkip(PcTitleSequenceSource before,PcTitleSequenceFrame frame)
        {
            if(!frame.InputBoundary||!frame.PrimaryEnabled)return;
            var kind=frame.Mode==0?(frame.SourceCounter>=0x619?"attract-approach":"attract-math"):frame.ScaleRows is not null?"perspective":frame.View.B!=0?"rotation":(frame.Screen&1)==0?"cold-objects":"cold-map";
            if(!skipKinds.Add(kind))return;
            var probe=before.Copy();probe.Advance(held:0x1000,stopAtStart:true);
            if(probe.Cpu.ProgramCounter!=0xA153)throw new InvalidDataException("Original primary did not reach A153: "+kind+"/"+probe.Cpu.ProgramCounter.ToString("X"));
            int waits=0;for(int i=0;i<64;i++){var step=probe.Advance(held:0x1000,stopAtFlat:true);if(step.Interval)waits++;if(step.Flat)break;}
            if(probe.Cpu.ProgramCounter!=0xA36D||probe.Memory.ReadWord(0x73)!=512||probe.Memory.ReadWord(0x4B)!=0x1000||waits==0)throw new InvalidDataException("Original held primary lost its flat entry.");
            if(skipWaits!=0&&skipWaits!=waits)throw new InvalidDataException("Title skips have different source rebuild clocks.");skipWaits=waits;skips.Add(new{Kind=kind,SourceCounter=frame.SourceCounter,Waits=waits,SameHeldDoesNotEnterMenu=true});
        }
        for(int i=0;i<4096;i++)
        {
            var before=engine.Copy();var step=engine.Advance(stopAtFlat:true);if(step.Flat)break;
            if(step.Interval){var frame=Frame(engine,step,true);cold.Add(frame);QualifySkip(before,frame);}
        }
        if(engine.Cpu.ProgramCounter!=0xA36D||engine.Memory.ReadWord(0x73)!=512||cold.Count==0)throw new InvalidDataException("Cold title did not naturally reach native flat entry.");
        var firstRng=(ushort)engine.Memory.ReadWord(0x2F);var flatEntry=engine.Copy();
        var sourceFrames=report+".frames";if(Directory.Exists(sourceFrames))throw new IOException("Preserve previous title source evidence.");Directory.CreateDirectory(sourceFrames);
        File.WriteAllText(Path.Combine(sourceFrames,"first-flat-reference.json"),JsonSerializer.Serialize(new{Memory=engine.Memory.Bytes.ToArray(),Vram=engine.Video.Vram.ToArray(),Cgram=engine.Video.Cgram.ToArray(),Oam=engine.Video.Oam.ToArray(),VramAddress=engine.Video.VramWordAddress,VramControl=engine.Video.VramControl,Counter=512,SourcePc="00:A36D",SourceRomSha256=sourceSha,DeveloperOnlySourceCheckpoint=true}));
        // 00:A9B1 checks the flat-title flag7C, then branches to00:A9C1.
        // Stop before00:A9C8 reads real SRAM save signatures ($7004E0,X).
        // This qualifies the native primary request, not cartridge save-menu
        // choices; the PC retains its independent managed F9 save access.
        var select=flatEntry.Copy();select.Advance(held:0x2000,stopAtMenu:true);if(select.Cpu.ProgramCounter==0xA9C1)throw new InvalidDataException("Original Select unexpectedly entered the title menu.");
        var primary=flatEntry.Copy();primary.Advance(held:0x1000,stopAtMenu:true);if(primary.Cpu.ProgramCounter!=0xA9C1||primary.Memory.ReadByte(0x7C)!=1||(primary.Memory.ReadByte(0x48)&0x10)==0||primary.Memory.ReadByte(0xD91)>=128)throw new InvalidDataException("Original flat primary did not reach its native menu dispatch.");
        for(int i=0;i<1024;i++){var step=engine.Advance(stopAtFlatExit:true);if(engine.Cpu.ProgramCounter==0xA394&&engine.Memory.ReadWord(0x73)==1)break;}
        if(engine.Cpu.ProgramCounter!=0xA394)throw new InvalidDataException("Native flat component did not reach its exact source timeout.");
        for(int i=0;i<4096;i++)
        {
            var before=engine.Copy();var step=engine.Advance(stopAtRestart:true);if(step.Restart)break;
            if(step.Interval){var frame=Frame(engine,step,false);attract.Add(frame);QualifySkip(before,frame);}
        }
        if(engine.Cpu.ProgramCounter!=0x9DA0||attract.Count==0)throw new InvalidDataException("Attract title did not return to cold root.");
        var secondCold=new List<string>();var repeatCold=new List<PcTitleSequenceFrame>();
        for(int i=0;i<4096;i++){var step=engine.Advance(stopAtFlat:true);if(step.Flat)break;if(step.Interval){var frame=Frame(engine,step,true);repeatCold.Add(frame);secondCold.Add(frame.ExpectedPixelsSha256);}}
        if(secondCold.Count!=cold.Count||engine.Cpu.ProgramCounter!=0xA36D)throw new InvalidDataException("Title repeat source clocks differ.");
        var secondRng=(ushort)engine.Memory.ReadWord(0x2F);
        // Repeat residency is source-owned, not a particle RNG reset. Qualify
        // the next complete attract and cold cycle against these templates.
        for(int i=0;i<1024;i++){engine.Advance(stopAtFlatExit:true);if(engine.Cpu.ProgramCounter==0xA394&&engine.Memory.ReadWord(0x73)==1)break;}
        if(engine.Cpu.ProgramCounter!=0xA394)throw new InvalidDataException("Repeated flat title did not reach native timeout.");
        int repeatedAttract=0;
        for(int i=0;i<4096;i++){var step=engine.Advance(stopAtRestart:true);if(step.Restart)break;if(step.Interval){var frame=Frame(engine,step,false);if(repeatedAttract>=attract.Count||frame.ExpectedPixelsSha256!=attract[repeatedAttract].ExpectedPixelsSha256)throw new InvalidDataException("Repeated attract graphics differ at "+repeatedAttract);repeatedAttract++;}}
        if(engine.Cpu.ProgramCounter!=0x9DA0||repeatedAttract!=attract.Count)throw new InvalidDataException("Repeated attract source clocks differ.");
        var thirdCold=new List<string>();
        for(int i=0;i<4096;i++){var step=engine.Advance(stopAtFlat:true);if(step.Flat)break;if(step.Interval)thirdCold.Add(Frame(engine,step,true).ExpectedPixelsSha256);}
        if(thirdCold.Count!=cold.Count||engine.Cpu.ProgramCounter!=0xA36D)throw new InvalidDataException("Third cold title clocks differ.");
        var thirdRng=(ushort)engine.Memory.ReadWord(0x2F);
        PcTitleParticleLayout Layout(int pointer)
        {
            var large=(source.ReadByte(pointer)&1)!=0;var parts=new List<PcTitleSprite>();for(int i=1;i<1024;i+=4){var y=source.ReadByte(pointer+i);if(y==128)return new(large,parts.ToArray());parts.Add(new((sbyte)source.ReadByte(pointer+i+3),(sbyte)y,source.ReadByte(pointer+i+1),source.ReadByte(pointer+i+2),large?64:8));}throw new InvalidDataException("Unterminated title particle layout.");
        }
        var data=new PcTitleSequenceData{Vram=vram.Items.ToArray(),Palettes=palettes.Items.ToArray(),Objects=objects.Items.ToArray(),Mode1Transitions=mode1.Items.ToArray(),Cold=cold.ToArray(),Attract=attract.ToArray(),RepeatCold=repeatCold.ToArray(),
            ParticleLayouts=Enumerable.Range(0,12).Select(i=>Layout(source.ReadWord(0x00F773+i*2))).ToArray(),Sine=Enumerable.Range(0,128).Select(i=>source.ReadByte(0x0481FE+i)).ToArray(),StartRebuildWaits=skipWaits,FirstColdFinalRng=firstRng,SecondColdExpectedSha256=secondCold.ToArray(),ThirdColdExpectedSha256=thirdCold.ToArray(),SecondColdFinalRng=secondRng,ThirdColdFinalRng=thirdRng};
        var packed=PcTitleSequenceCodec.Write(data);var asset=new PcTitleSequenceAsset(PcTitleSequenceAsset.EntryName,Convert.ToHexString(SHA256.HashData(packed)),packed.Length,cold.Count,attract.Count);_=PcTitleSequenceCodec.Read(packed,asset);
        root["Title"]!["Sequence"]=JsonSerializer.SerializeToNode(asset);var parent=Convert.ToHexString(SHA256.HashData(document));foreach(var a in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!a.Any(n=>n?.GetValue<string>()==parent))a.Add(parent);
        var beforePayloads=Payloads(previous);var partial=destination+".partial";Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous,partial);using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using(var stream=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open())JsonSerializer.Serialize(stream,root);using var bank=zip.CreateEntry(asset.Entry,CompressionLevel.Optimal).Open();bank.Write(packed);}
            var after=Payloads(partial);if(after.Count!=beforePayloads.Count+1||beforePayloads.Any(k=>!after.TryGetValue(k.Key,out var value)||value!=k.Value))throw new InvalidDataException("Title sequence changed previous media.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(check.TitleSequence().Cold.Length!=cold.Count)throw new InvalidDataException("Native title bank failed strict reload.");File.Move(partial,destination);
        }catch{if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceRomSha256=sourceSha,ParentIdentity=parent,ColdFrames=cold.Count,AttractFrames=attract.Count,SecondColdFrames=secondCold.Count,RepeatedColdGraphicsFrames=repeatCold.Count,RepeatedAttractExactFrames=repeatedAttract,ThirdColdFrames=thirdCold.Count,StartRebuildWaits=skipWaits,StartSourceQualifications=skips,
            FlatSelectIgnored=true,FlatPrimaryOriginalDestination=primary.Cpu.ProgramCounter.ToString("X"),VramBlobs=vram.Items.Count,PaletteBlobs=palettes.Items.Count,ObjectBlobs=objects.Items.Count,Mode1TransitionImages=mode1.Items.Count,BankBytes=packed.Length,PreservedPreviousMedia=beforePayloads.Count,
            RuntimeRomRequired=false,RuntimeCpuRequired=false,DeveloperOnlySourceExecutor=true,AudioAcknowledgeExplicitlySkipped=true,FullNativeParityQualified=false,Scope="Source resolved graphics/control bank; native renderer/particle chain must pass separate focused regression before022 closure."},new JsonSerializerOptions{WriteIndented=true}));
    }
    private sealed class BlobStore
    {
        internal readonly List<byte[]> Items=[];private readonly Dictionary<string,int> indices=[];
        internal int Add(byte[] bytes){var key=Convert.ToHexString(SHA256.HashData(bytes));if(indices.TryGetValue(key,out var index)){if(!Items[index].AsSpan().SequenceEqual(bytes))throw new InvalidDataException("Title graphics hash collision.");return index;}index=Items.Count;indices.Add(key,index);Items.Add(bytes);return index;}
    }
    private static Dictionary<string,string> Payloads(string path){using var z=ZipFile.OpenRead(path);return z.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var input=e.Open();return Convert.ToHexString(SHA256.HashData(input));});}
}
