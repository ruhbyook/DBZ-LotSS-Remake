using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcFirstEndingConverter
{
    internal static void UpgradeBranches(string romPath,string parentPath,string captureRoot,string destination)
    {
        if(File.Exists(destination))throw new IOException("Preserve prior ending candidates.");
        using var parent=new PcContent(parentPath,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.Ending.FirstCredits is not{Version:1})throw new InvalidDataException("Expected the retained first-credit parent.");
        var authorities=new List<object>();
        int Boundary(string directory,bool first)
        {
            var path=Path.Combine(captureRoot,directory);var bytes=File.ReadAllBytes(Path.Combine(path,"report.json"));using var doc=JsonDocument.Parse(bytes);var r=doc.RootElement;
            if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed staff upload authority.");
            var samples=new List<(int Counter,bool Visible)>();
            foreach(var row in r.GetProperty("rows").EnumerateArray())
            {
                var f=row.GetProperty("frame").GetInt32();var prefix=Path.Combine(path,$"frame{f:0000}");var m=File.ReadAllBytes(prefix+".wram");
                if(!Convert.ToHexString(SHA256.HashData(m)).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed staff upload memory.");
                var t=m[0x73]|m[0x74]<<8;if(m[0x24]!=17||m[0x25]!=3||m[0x82]!=133||t<(first?0xF00:0x1E00)||t>(first?0xF20:0x1E20))continue;
                var p=File.ReadAllBytes(prefix+".argb32");if(!Convert.ToHexString(SHA256.HashData(p)).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed staff upload picture.");
                var visible=false;for(var a=165*256*4;a<p.Length;a+=4)if(p[a]!=0||p[a+1]!=0||p[a+2]!=0){visible=true;break;}samples.Add((t,visible));
            }
            var boundary=samples.Where(s=>s.Visible==first).Min(s=>s.Counter);
            if(!samples.Any(s=>s.Counter==boundary-1&&s.Visible!=first))throw new InvalidDataException("Missing consecutive staff transition pictures.");
            authorities.Add(new{directory,ReportSha256=Convert.ToHexString(SHA256.HashData(bytes)),Visible=first,Counter=boundary});return boundary;
        }
        var start=Boundary("ssj-living-vegeta-fade-staff-start-source",true);var clear=Boundary("ssj-living-vegeta-staff-boundary-source",false);
        var rom=File.ReadAllBytes(romPath);if(Convert.ToHexString(SHA256.HashData(rom))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Changed Vegeta artwork ROM.");
        var source=new OriginalEffectData(rom);var painter=new PcFieldArtConverter(source);var sprites=new List<PcEndingSprite>();var spriteAuthorities=new List<object>();
        var spriteDirectory=Path.Combine(captureRoot,"ssj-living-vegeta-credits-b-source");using var spriteReport=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(spriteDirectory,"report.json")));
        if(!spriteReport.RootElement.GetProperty("passed").GetBoolean()||spriteReport.RootElement.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("Changed Vegeta artwork authority.");
        for(var pose=0;pose<3;pose++)
        {
            var frame=pose==0?1393:1457;var prefix=Path.Combine(spriteDirectory,$"frame{frame:0000}");var row=spriteReport.RootElement.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==frame);
            var picture=File.ReadAllBytes(prefix+".argb32");if(!Convert.ToHexString(SHA256.HashData(picture)).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original Vegeta picture.");
            var video=File.ReadAllBytes(prefix+".vram");var palette=File.ReadAllBytes(prefix+".cgram");var objectPalette=new byte[512];palette.AsSpan(256,256).CopyTo(objectPalette);
            var sprite=painter.Layout(0x00BD4D,video,objectPalette,0,0x46+pose*2,flipLayoutX:true);sprites.Add(new(sprite.Width,sprite.Height,sprite.X,sprite.Y,sprite.Pixels));spriteAuthorities.Add(new{frame,pose,VideoSha256=Convert.ToHexString(SHA256.HashData(video)),PaletteSha256=Convert.ToHexString(SHA256.HashData(palette))});
        }

        using var archive=ZipFile.OpenRead(parentPath);using var stream=archive.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();var native=game["Ending"]!["FirstCredits"]!;
        native["Version"]=2;native["VegetaSprites"]=JsonSerializer.SerializeToNode(sprites);native["StaffFirstVisible"]=start;native["StaffClearVisible"]=clear;
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        File.Copy(parentPath,destination);using(var output=ZipFile.Open(destination,ZipArchiveMode.Update)){output.GetEntry("game.json")!.Delete();using var manifest=output.CreateEntry("game.json",CompressionLevel.Optimal).Open();JsonSerializer.Serialize(manifest,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Parent=parent.Identity,FirstCreditsVersion=2,StaffTransitions=authorities,VegetaArtwork=spriteAuthorities,RuntimeSnapshotsImported=false,ExistingMediaUnchanged=true,PhysicalTimingQualified=false}));
    }

    internal static void Upgrade(string romPath,string parentPath,string captureRoot,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve prior ending candidates.");
        var rom=File.ReadAllBytes(romPath);
        if(Convert.ToHexString(SHA256.HashData(rom))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Changed reference ROM.");
        var source=new OriginalEffectData(rom);using var parent=new PcContent(parentPath,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.Ending.FirstCredits is not null)throw new InvalidDataException("First-credit data already exists.");
        var directory=Path.Combine(captureRoot,"ssj-final-hit-component-source");var reportBytes=File.ReadAllBytes(Path.Combine(directory,"report.json"));using var report=JsonDocument.Parse(reportBytes);var root=report.RootElement;
        if(!root.GetProperty("passed").GetBoolean()||root.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||root.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original ending authority.");
        var row=root.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==4096);
        var picture=File.ReadAllBytes(Path.Combine(directory,"frame4096.argb32"));var palette=File.ReadAllBytes(Path.Combine(directory,"frame4096.cgram"));
        if(picture.Length!=256*239*4||palette.Length!=512||!Convert.ToHexString(SHA256.HashData(picture)).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed frame-border source picture.");
        var colors=new HashSet<int>();for(var index=9;index<=11;index++)colors.Add(palette[index*2]|palette[index*2+1]<<8);
        var frame=new byte[256*239*4];
        // This is a static game-window border asset. Only its three colours
        // inside the border strip are retained; field, actors and text are not.
        for(var y=23;y<159;y++)for(var x=24;x<232;x++)
        {
            if(x is>=32 and<224&&y is>=31 and<151)continue;
            var a=(y*256+x)*4;var rgb=(picture[a+2]>>3)|((picture[a+1]>>3)<<5)|((picture[a]>>3)<<10);
            if(!colors.Contains(rgb))continue;frame[a]=picture[a+2];frame[a+1]=picture[a+1];frame[a+2]=picture[a];frame[a+3]=255;
        }
        var native=new PcFirstEndingData{Frame=frame,FontLevels=Enumerable.Repeat((byte)31,0x2BA0).ToArray()};var credits=new List<PcEndingCredit>();
        void Compile(int pointer,int start,int end)
        {
            var cursor=0x548;var delay=0;var level=31;var visible=new List<int>();
            for(var t=start;t<end;t++)
            {
                native.FontLevels[t]=(byte)level;
                if(t<256)continue;
                if(delay is>0 and<4)level=Math.Max(0,level-1);
                if((t&7)!=0)continue;
                if(delay>0)
                {
                    if(--delay==0){foreach(var index in visible)credits[index]=credits[index] with{End=t+1};visible.Clear();level=31;}
                    // 00:BAxx returns after clearing. The next eligible tick
                    // reads a new glyph; it does not paint in this same tick.
                    continue;
                }
                var value=source.ReadByte(pointer++);
                if(value==255)
                {
                    var next=source.ReadByte(pointer);
                    if(next==0){pointer--;delay=18;}
                    else if(next==255){pointer++;delay=16;cursor=0x548;}
                    else cursor=(cursor&0xFFC0)+0x88;
                    continue;
                }
                if(value>=160)throw new InvalidDataException("Unconverted credit glyph.");
                visible.Add(credits.Count);credits.Add(new(t+1,end,(cursor%64)/2*8,(cursor/64)*8,value));cursor+=2;
            }
        }
        Compile(0x00BD87,0,0xF00);Compile(0x00BEC7,0x1FE0,0x2BA0);
        // A body-resource preparation can defer the next font upload across
        // an NMI without advancing the credit program. Convert its observed
        // glyph visibility into the finite caption data, never a runtime
        // video-memory snapshot or a guessed universal one-frame offset.
        var cadenceDirectory=Path.Combine(captureRoot,"ending-body-cadence-source");
        var cadenceBytes=File.ReadAllBytes(Path.Combine(cadenceDirectory,"report.json"));using var cadence=JsonDocument.Parse(cadenceBytes);
        if(!cadence.RootElement.GetProperty("passed").GetBoolean()||cadence.RootElement.GetProperty("romSha256").GetString()!=root.GetProperty("romSha256").GetString()||cadence.RootElement.GetProperty("nativeCoreSha256").GetString()!=root.GetProperty("nativeCoreSha256").GetString())throw new InvalidDataException("Changed caption-upload authority.");
        var samples=new List<(int Counter,int Frame,byte[] Video)>();
        foreach(var sample in cadence.RootElement.GetProperty("rows").EnumerateArray())
        {
            var sampleFrame=sample.GetProperty("frame").GetInt32();var prefix=Path.Combine(cadenceDirectory,$"frame{sampleFrame:0000}");var memory=File.ReadAllBytes(prefix+".wram");
            if(!Convert.ToHexString(SHA256.HashData(memory)).Equals(sample.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original caption observation.");
            var counter=memory[0x73]|memory[0x74]<<8;if(memory[0x24]!=17||memory[0x82]!=5||counter<256||counter>=0xF00)continue;
            using var registers=JsonDocument.Parse(File.ReadAllBytes(prefix+".registers.json"));if(registers.RootElement.GetProperty("BG1_SCADDR").GetInt32()!=60)throw new InvalidDataException("Changed credit tile-map binding.");
            samples.Add((counter,sampleFrame,File.ReadAllBytes(prefix+".vram")));
        }
        var uploadAdjustments=new List<object>();
        for(var index=0;index<credits.Count;index++)
        {
            var credit=credits[index];var observed=samples.Where(s=>s.Counter==credit.Start).ToArray();if(observed.Length==0)continue;
            var cell=0x7800+(credit.Y/8*32+credit.X/8)*2;
            bool Uploaded(byte[] video)=>((video[cell]|video[cell+1]<<8)&1023)==credit.Glyph;
            if(observed.All(s=>Uploaded(s.Video)))continue;
            var ready=samples.Where(s=>s.Counter>credit.Start&&s.Counter<=credit.Start+4&&Uploaded(s.Video)).OrderBy(s=>s.Counter).FirstOrDefault();
            if(ready.Video is null)throw new InvalidDataException("A credit upload lacks its following observed visibility.");
            credits[index]=credit with{Start=ready.Counter};uploadAdjustments.Add(new{Glyph=index,ProgramCounter=credit.Start,VisibleCounter=ready.Counter,SourceFrame=ready.Frame,VideoSha256=Convert.ToHexString(SHA256.HashData(ready.Video))});
        }
        native.Credits=credits.ToArray();
        using var archive=ZipFile.OpenRead(parentPath);using var manifest=archive.GetEntry("game.json")!.Open();var game=JsonNode.Parse(manifest)!.AsObject();
        game["Ending"]!["FirstCredits"]=JsonSerializer.SerializeToNode(native);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(parentPath,destination);
        using(var output=ZipFile.Open(destination,ZipArchiveMode.Update))
        {
            output.GetEntry("game.json")!.Delete();using var document=output.CreateEntry("game.json",CompressionLevel.Optimal).Open();JsonSerializer.Serialize(document,game);
        }
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Parent=parent.Identity,FirstCreditsVersion=1,StaticBorderSourceSha256=Convert.ToHexString(SHA256.HashData(picture)),SourceReportSha256=Convert.ToHexString(SHA256.HashData(reportBytes)),CaptionCadenceSha256=Convert.ToHexString(SHA256.HashData(cadenceBytes)),CaptionUploadAdjustments=uploadAdjustments,ExistingArtworkAndAudioUnchanged=true,RuntimeSnapshotsImported=false,SourceDisplayTimingQualified=false,Experimental=true}));
        Console.WriteLine("Prepared native first-credit drawing candidate; whole-scene timing remains to be qualified.");
    }
}
