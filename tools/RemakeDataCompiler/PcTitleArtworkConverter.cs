using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcTitleArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        var partial=destination+".partial";if(File.Exists(destination)||File.Exists(partial)||File.Exists(destination+".title.json"))throw new IOException("Choose fresh title output.");
        var bytes=File.ReadAllBytes(rom);if(Convert.ToHexString(SHA256.HashData(bytes))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Unexpected title source.");
        var source=new OriginalEffectData(bytes);var a=Resolve(source);PcTitleArtwork.Validate(a);
        byte[] document;using(var z=ZipFile.OpenRead(previous))using(var input=z.GetEntry("game.json")!.Open())using(var copy=new MemoryStream()){input.CopyTo(copy);document=copy.ToArray();}
        var root=JsonNode.Parse(document)!.AsObject();if(root["Title"] is not null)throw new InvalidDataException("Title artwork already exists.");root["Title"]=JsonSerializer.SerializeToNode(a);
        var parent=Convert.ToHexString(SHA256.HashData(document));foreach(var parents in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!parents.Any(n=>n?.GetValue<string>()==parent))parents.Add(parent);
        var before=Payloads(previous);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous,partial);using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var stream=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(stream,root);}
            var after=Payloads(partial);if(before.Count!=after.Count||before.Any(k=>!after.TryGetValue(k.Key,out var v)||k.Value!=v))throw new InvalidDataException("Title upgrade changed old payloads.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(JsonSerializer.Serialize(check.Data.Title)!=JsonSerializer.Serialize(a))throw new InvalidDataException("Native title failed strict reload.");File.Move(partial,destination);
        }catch{if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(destination+".title.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,PreservedPayloads=before.Count,ExistingMediaUnchanged=true,NewImages=0,NewAudio=0,RuntimeRomRequired=false,OriginalCpuExecuted=false,FullTitleSequenceQualified=false,Scope="Source Mode1 artwork and512-count component only; cold Mode7/attract sequence remains open."},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static PcTitleArtwork Resolve(OriginalEffectData source)
    {
        byte[] Decode(int address,bool planar){var length=source.ReadWord(address);return OriginalGraphicsDecompressor.Decode(source.ReadByte,address,new byte[length],new bool[length],planar:planar);}
        byte[] Copy(int address,int length)=>Enumerable.Range(0,length).Select(i=>source.ReadByte(address+i)).ToArray();
        PcTitleSprite[] Layout(int pointer)
        {
            int size=(source.ReadByte(pointer)&1)==0?8:16;var pieces=new List<PcTitleSprite>();
            for(int i=1;i<1024;i+=4){var y=source.ReadByte(pointer+i);if(y==128)return pieces.ToArray();var attr=source.ReadByte(pointer+i+2);pieces.Add(new((sbyte)source.ReadByte(pointer+i+3),(sbyte)y,source.ReadByte(pointer+i+1)|((attr&1)<<8),attr,size));}
            throw new InvalidDataException("Unterminated title sprite layout.");
        }
        var palette=new ushort[256];for(int i=0;i<16;i++)palette[i]=(ushort)source.ReadWord(0x00AED3+i*2);
        for(int i=0;i<32;i++)palette[1+i]=(ushort)source.ReadWord(0x00AFE1+i*2);
        for(int i=0;i<16;i++){palette[64+i]=(ushort)source.ReadWord(0x00AED3+i*2);palette[80+i]=(ushort)source.ReadWord(0x00AF45+i*2);palette[128+i]=(ushort)source.ReadWord(0x00AF5F+i*2);}palette[1]=palette[0];
        var after=palette.ToArray();for(int i=0;i<16;i++)after[64+i]=(ushort)source.ReadWord(0x00AEF3+i*2);
        var map=new byte[0x1000];for(int x=0x60A,y=0;;y++){map[x]=source.ReadByte(0x00AE6A+y);x+=2;if(x==0x72C)break;if(x is 0x636 or 0x6B6)x+=0x54;}
        return new(){Logo=Decode(0x00C7DA,true),LogoMap=Decode(0x00EB97,false),Subtitle=Decode(0x0AE400,true),Copyright=Decode(0x00DF39,true),CopyrightMap=map,Objects=Decode(0x00E74A,true),PaletteBefore=palette,PaletteAfter=after,
            Foreground=Enumerable.Range(0,27).Select(i=>i==0?Array.Empty<PcTitleSprite>():Layout(source.ReadWord(0x00F86F+i*2))).ToArray(),
            Phonetics=Enumerable.Range(0,10).Select(i=>Layout(source.ReadWord(0x00FA13+i*2))).ToArray(),CopyrightEven=Copy(0x00AEA7,22),CopyrightOdd=Copy(0x00AEBD,22)};
    }
    private static Dictionary<string,string> Payloads(string path){using var z=ZipFile.OpenRead(path);return z.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var s=e.Open();return Convert.ToHexString(SHA256.HashData(s));});}
}
