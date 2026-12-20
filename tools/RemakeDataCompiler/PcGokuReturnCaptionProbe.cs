using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGokuReturnCaptionProbe
{
    public static object Run(PcContent content,string rom,string directory)
    {
        var root=Path.GetFullPath(directory);var parent=Path.GetDirectoryName(root)!;var sourceDirectory=Path.Combine(parent,"qa-namek-dende-action-20261202","original-goku-return-source");
        var output=Path.Combine(root,"caption-native-"+content.Identity[..8]);var prefix=output;for(var n=2;Directory.Exists(output);n++)output=prefix+"-"+n;Directory.CreateDirectory(output);
        var bytes=File.ReadAllBytes(rom);if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("Changed Goku caption ROM.");
        var source=new OriginalEffectData(bytes);var collector=new Collector(source);
        foreach(var kind in new[]{0,1})foreach(byte speed in new byte[]{0,1,2,3,4})
        {
            var page=PcGokuReturnCaption.Create(collector,kind,speed,0,0);
            for(var tick=0;!page.Complete&&tick<4096;tick++)page.Tick(collector,page.NeedsConfirmation?(byte)128:(byte)0,0);
            if(!page.Complete)throw new InvalidDataException("Goku caption did not complete.");
        }
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sourceDirectory,"report.json")));var r=report.RootElement;
        if(!r.GetProperty("passed").GetBoolean())throw new InvalidDataException("Incomplete original Goku capture.");
        var rows=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());var inputs=r.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        byte[] Read(int frame,string extension)
        {
            var b=File.ReadAllBytes(Path.Combine(sourceDirectory,$"frame{frame:0000}."+extension));var key=extension=="wram"?"wramSha256":extension=="argb32"?"argbSha256":null;
            if(key is not null&&!Convert.ToHexString(SHA256.HashData(b)).Equals(rows[frame].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed caption source.");return b;
        }
        byte[] Rgba(int f){var b=Read(f,"argb32");var p=b.ToArray();for(var i=0;i<p.Length;i+=4){p[i]=b[i+2];p[i+2]=b[i];}return p;}
        var cgram=Read(1659,"cgram");var portrait=Rgba(1941);var cropped=new byte[32*32*4];for(var y=0;y<32;y++)portrait.AsSpan(((159+y)*256+32)*4,32*4).CopyTo(cropped.AsSpan(y*32*4));
        var art=new PcGokuReturnCaptionData{Resources=collector.Export(),Palette=Enumerable.Range(0,32).Select(i=>(ushort)(cgram[i*2]|cgram[i*2+1]<<8)).ToArray(),ChamberPortrait=cropped};art.Validate();var data=new EffectGraphicsData(art.Resources);
        var all=new List<object>();var total=0;var exact=0;var futures=0;int? first=null;
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;
        foreach(var (kind,start,end) in new[]{(0,1643,1705),(1,1911,2026)})
        {
            var seed=Read(start,"wram");var page=PcGokuReturnCaption.Create(data,kind,2,(ushort)W(seed,0x4F),(ushort)W(seed,0x51));
            var backdrop=kind==1?Rgba(1911):Enumerable.Range(0,256*239*4).Select(i=>i%4==3?(byte)255:(byte)0).ToArray();
            for(var f=start;f<=end;f++)
            {
                var picture=PcGokuReturnCaptionRenderer.Render(content.Data.BattleUi!,art,page,backdrop);var expected=Read(f,"argb32");var b=Read(f,"wram");var m=page.Memory();var count=0;
                for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(picture[at+2]>>3)||(expected[at+1]>>3)!=(picture[at+1]>>3)||(expected[at+2]>>3)!=(picture[at]>>3))count++;
                total++;if(count==0)exact++;else if(first is null){first=f;File.WriteAllBytes(Path.Combine(output,"first.rgba"),picture);}
                if(f is 1651 or 1653 or 1684 or 1912 or 1922 or 1941 or 1961 or 2000 or 2026)File.WriteAllBytes(Path.Combine(output,$"frame{f:0000}.rgba"),picture);
                all.Add(new{SourceFrame=f,DifferentPixels=count,Clock=m.ReadWord(0x4F),SourceClock=W(b,0x4F),Counter=m.ReadWord(0x51),SourceCounter=W(b,0x51),Wait=m.ReadByte(0x71B),SourceWait=b[0x71B],Portrait=page.DisplayPortrait,Complete=page.Complete});
                void Tick(PcGokuReturnCaption p)
                {
                    if(!p.Complete)p.Tick(data,(inputs[f]&128)!=0?(byte)128:(byte)0,0);
                    else p.TickCompleted();
                }
                var json=JsonSerializer.Serialize(page);var copy=JsonSerializer.Deserialize<PcGokuReturnCaption>(json)!;Tick(copy);Tick(page);page.Validate();
                if(JsonSerializer.Serialize(copy)!=JsonSerializer.Serialize(page))throw new InvalidDataException("Goku caption saved future differs.");futures++;
            }
        }
        File.WriteAllText(Path.Combine(output,"caption-art.json"),JsonSerializer.Serialize(art));
        var result=new{DiagnosticCompleted=true,SourceSnapshotsInjected=false,ComparedFrames=total,ExactFrames=exact,FirstMismatch=first,SavedFutures=futures,SourceFieldScripts=new[]{135,102},Output=output,Rows=all};
        File.WriteAllText(Path.Combine(output,"diagnostic.json"),JsonSerializer.Serialize(result));Console.WriteLine($"Native Goku captions: {exact}/{total} exact, first {first}; output {output}.");return result;
    }
    private sealed class Collector(OriginalEffectData source):IEffectGraphicsData
    {
        private readonly SortedDictionary<int,byte> bytes=[];
        public byte ReadByte(int address){var value=source.ReadByte(address);bytes[EffectGraphicsData.Normalize(address)]=value;return value;}
        public int ReadWord(int address)=>ReadByte(address)|ReadByte(address+1)<<8;
        public int ImpactResourcePointer(byte tier)=>throw new NotSupportedException("Captions have no impact graphics.");
        public EffectGraphicsResource[] Export()
        {
            var result=new List<EffectGraphicsResource>();var start=-1;var block=new List<byte>();
            foreach(var pair in bytes){if(pair.Key!=start+block.Count){if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));start=pair.Key;block.Clear();}block.Add(pair.Value);}
            if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));return result.ToArray();
        }
    }
}
