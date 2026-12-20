using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Original decoding remains offline; the PC pack receives bounded scene data.
internal static class PcNamekIslandConverter
{
    internal static void Upgrade(string previous,string root,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve previous island conversion.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        var pictures=new List<byte[]>();var indices=new Dictionary<string,int>();var reports=new List<object>();var videoHashes=new List<object>();
        int Picture(byte[] bytes)
        {
            var hash=Convert.ToHexString(SHA256.HashData(bytes));
            if(indices.TryGetValue(hash,out var i))return i;
            indices[hash]=pictures.Count;pictures.Add(bytes);return pictures.Count-1;
        }
        PcIslandVariant Variant(string name,bool flying)
        {
            var directory=Path.Combine(root,name);var reportPath=Path.Combine(directory,"report.json");var reportBytes=File.ReadAllBytes(reportPath);
            using var report=JsonDocument.Parse(reportBytes);var info=report.RootElement;
            if(!info.GetProperty("passed").GetBoolean()||info.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
                info.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified island original.");
            reports.Add(new{Path=Path.GetFullPath(reportPath),Sha256=Convert.ToHexString(SHA256.HashData(reportBytes))});
            var rows=info.GetProperty("rows").EnumerateArray().ToDictionary(r=>r.GetProperty("frame").GetInt32(),r=>r.Clone());
            var memory=new Dictionary<int,byte[]>();var pixels=new Dictionary<int,byte[]>();
            byte[] Raw(int f,string ext)
            {
                var bytes=File.ReadAllBytes(Path.Combine(directory,$"frame{f:0000}."+ext));
                if(ext is "wram" or "argb32")
                {
                    if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(rows[f].GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed island source picture.");
                }
                else videoHashes.Add(new{Source=name,Frame=f,Domain=ext,Sha256=Convert.ToHexString(SHA256.HashData(bytes))});
                return bytes;
            }
            byte[] Memory(int f){if(!memory.TryGetValue(f,out var b))memory[f]=b=Raw(f,"wram");return b;}
            byte[] Pixels(int f)
            {
                if(pixels.TryGetValue(f,out var b))return b;
                b=Raw(f,"argb32");for(var at=0;at<b.Length;at+=4)(b[at],b[at+2])=(b[at+2],b[at]);
                if(b.Length!=256*239*4)throw new InvalidDataException("Island capture dimensions changed.");pixels[f]=b;return b;
            }
            int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;
            byte Mode(int f,int at,bool counter)
            {
                var before=Word(Memory(f),at);var after=Word(Memory(f+1),at);
                if(after==before)return 0;if(after==((before+1)&65535))return 1;
                if(after==(before&0xff00))return 2;if(after==((before&0xff00)|1))return 3;
                if(counter&&after==((before&0xff00)|2))return 4;
                throw new InvalidDataException($"Unsupported island clock step {name}/{f}/{at:X}: {before}->{after}.");
            }
            int Overlay(int f)
            {
                var rgba=OriginalSpriteLayerRenderer.RenderWithPriority(new(Raw(f,"vram"),Raw(f,"cgram"),Raw(f,"oam")),0,239).Pixels;
                return Picture(rgba);
            }
            PcIslandClip Clip(int start,int last,Func<int,PcIslandFrame> frame,int backdrop=0,int prefix=0,int music=0)
            {
                var clip=new PcIslandClip{Prefix=prefix,MusicStart=music,Clock=Mode(start-1,0x4f,false),Counter=Mode(start-1,0x51,true)};
                clip.Frames=Enumerable.Range(start,last-start+1).Select(f=>{var a=frame(f);a.Clock=Mode(f,0x4f,false);a.Counter=Mode(f,0x51,true);return a;}).ToArray();
                if(backdrop!=0)
                {
                    clip.Backdrop=Pixels(backdrop).ToArray();clip.Window=new byte[clip.Backdrop.Length];
                    clip.Backdrop.AsSpan(175*256*4).CopyTo(clip.Window.AsSpan(175*256*4));
                }
                return clip;
            }
            var entry=flying?602:362;var blank=flying?802:561;var returned=flying?897:673;
            var land=flying?1579:1353;var request=flying?1683:1457;var nextBlank=flying?1872:1647;var close=flying?1953:1729;
            PcIslandFrame Live(int f,int picture)
            {
                var b=Memory(f);return new(){Picture=picture,Brightness=b[0x718],Mosaic=(byte)Math.Max(1,16-b[0x718])};
            }
            PcIslandFrame Cinematic(int f)
            {
                var b=Pixels(f);var black=true;for(var at=0;at<b.Length;at+=4)if(b[at]!=0||b[at+1]!=0||b[at+2]!=0){black=false;break;}
                return new(){Picture=black?-2:Picture(b)};
            }
            var result=new PcIslandVariant{
                Entry=Clip(entry,blank-1,f=>f<entry+11?new(){Picture=-1}:f<entry+44?Live(f,-4):Cinematic(f),blank,11,flying?159:158),
                Return=Clip(returned,returned+228,f=>{
                    if(f==returned)return new(){Picture=-3};
                    var a=f<returned+43?Cinematic(f):Memory(f)[0x718]==0?new PcIslandFrame{Picture=-2}:Live(f,-1);
                    if(f==returned+9)a.Action=2;if(f==returned+43)a.Action=3;if(f==returned+109)a.Action=4;if(flying&&f==1122)a.Action=1;return a;
                },music:192),
                Landing=Clip(land,land+102,f=>new(){Picture=-1,Overlay=Overlay(f),MapClockOffset=(byte)(Mode(f-1,0x4f,false)==0?1:0)}),
                Following=Clip(request,nextBlank-1,f=>f<request+33?Live(f,-4):Cinematic(f),nextBlank,music:flying?148:149),
                Closing=Clip(close,close+9,f=>f==close?new(){Picture=-3}:Cinematic(f))
            };
            foreach(var pair in new[]{(Clip:result.Entry,Start:entry),(Clip:result.Return,Start:returned),(Clip:result.Following,Start:request)})
                pair.Clip.MusicStop=Enumerable.Range(pair.Start,pair.Clip.Frames.Length).First(f=>Memory(f)[0x1303]>=128)-pair.Start;
            return result;
        }
        var ground=Variant("fourth-ground-film-source",false);var flying=Variant("fourth-lead-film-source",true);
        var film=new PcNamekIslandData{Pictures=pictures.ToArray(),Ground=ground,Flying=flying};film.Validate();
        using var old=ZipFile.OpenRead(previous);using var stream=old.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();
        if(game["NamekGuardCinematic"]!["Island"] is not null)throw new InvalidDataException("Island scene already present.");
        game["NamekGuardCinematic"]!["Island"]=JsonSerializer.SerializeToNode(film);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update)){updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,Pictures=pictures.Count,OriginalReports=reports,VideoDomains=videoHashes,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Imported independent island lead-away, ground/flying field reconstruction and following entrance ({pictures.Count} resolved pictures).");
    }
}
