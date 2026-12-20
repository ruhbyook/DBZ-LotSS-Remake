using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBodyActionRescanConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh resolved coefficient pack.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var rows=new List<PcBodyActionRescan>();
        foreach(var actor in new[]{0,1,9,10,11,12,13,14,15,16,17,43,46,49,57,58,66,67,70,71,72,73,74,77,79,80,98})
        {
            var pointer=source.ReadWord(0x02B7D2+actor*2);int List(int i)=>source.ReadByte(0x020000|((pointer+i)&65535));
            if(pointer<0x8000||pointer>0xFF00)throw new InvalidDataException("Invalid original action coefficient source.");
            var indices=Enumerable.Repeat(-1,256).ToArray();
            for(var at=1;at<65536-pointer;at++){var key=List(at);if(indices[key]<0)indices[key]=(at-1)&255;}
            var values=new PcActionCoefficients?[256];var count=List(0);
            for(var key=0;key<256;key++)if(indices[key] is var index&&index>=0)
                values[key]=new((byte)List((count+index+1)&255),(byte)List((count*2+((index*2)&255)+1)&255));
            var indexed=Enumerable.Range(0,256).Select(i=>new PcActionCoefficients((byte)List((count+i+1)&255),(byte)List((count*2+((i*2)&255)+1)&255))).ToArray();
            rows.Add(new(actor,values,indexed));
        }
        using var old=ZipFile.OpenRead(previous);byte[] document;using(var input=old.GetEntry("game.json")!.Open()){using var memory=new MemoryStream();input.CopyTo(memory);document=memory.ToArray();}
        var parent=Convert.ToHexString(SHA256.HashData(document));var root=JsonNode.Parse(document)!;
        if(root["Format"]!.GetValue<string>()!="lotss-pc-content-55")throw new InvalidDataException("Expected current native content.");
        root["Combat"]!["BodyRescans"]=JsonSerializer.SerializeToNode(rows);var identities=root["PreviousContentIdentities"]!.AsArray();if(!identities.Any(n=>n!.GetValue<string>()==parent))identities.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var preserved=0;
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))foreach(var entry in old.Entries)
        {
            using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
            if(entry.FullName=="game.json")target.Write(JsonSerializer.SerializeToUtf8Bytes(root));
            else{using var input=entry.Open();input.CopyTo(target);preserved++;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".rescans.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,Rows=rows.Count,ResolvedKeys=rows.Sum(r=>r.Values.Count(v=>v is not null)),PreservedNonDocumentEntries=preserved,ImagesRecreated=false,ScenesRecreated=false,CpuExecuted=false,RuntimeRomRequired=false,RuntimeQualified=false,CampaignComplete=false}));
        Console.WriteLine($"Added {rows.Count} native party-body coefficient rows; copied every image/clip/mask entry unchanged. Gameplay qualification remains separate.");
    }
}
