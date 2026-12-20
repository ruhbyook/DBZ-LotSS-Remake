using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNailMessengerConverter
{
    public static void Upgrade(string romPath,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Choose fresh messenger content outputs.");
        var rom=File.ReadAllBytes(romPath);var source=new OriginalEffectData(rom);
        var rule=Convert.FromHexString("03079002F00304020A056901161B31");
        for(int i=0;i<rule.Length;i++)if(source.ReadByte(0x06DADF+i)!=rule[i])throw new InvalidDataException("Unexpected source messenger script.");
        var path=0x060000|source.ReadWord(0x06DFAE+20);
        if((source.ReadWord(path)|(source.ReadByte(path+2)<<16))!=0x880100||source.ReadByte(path+3)!=255)throw new InvalidDataException("Unexpected actor motion0A.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        byte[] manifest;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())using(var bytes=new MemoryStream()){stream.CopyTo(bytes);manifest=bytes.ToArray();}
        var game=JsonNode.Parse(manifest)!.AsObject();if(game["Nail"]!["Messenger"] is not null)throw new InvalidDataException("Messenger content already exists.");
        var sprites=new List<PcBattleUiSprite>();
        for(int pose=0;pose<2;pose++)
        {
            var full=PcNailReference.Actor(rom,7,pose);var xs=new List<int>();var ys=new List<int>();
            for(int y=0;y<224;y++)for(int x=0;x<256;x++)if(full[(y*256+x)*4+3]!=0){xs.Add(x);ys.Add(y);}
            if(xs.Count==0)throw new InvalidDataException("Empty source messenger.");var x0=xs.Min();var y0=ys.Min();var width=xs.Max()-x0+1;var height=ys.Max()-y0+1;
            if(width>32||height>32)throw new InvalidDataException("Unexpected messenger sprite bounds.");
            var pixels=new byte[width*height*4];for(int y=0;y<height;y++)full.AsSpan(((y0+y)*256+x0)*4,width*4).CopyTo(pixels.AsSpan(y*width*4));
            sprites.Add(new(width,height,x0-128,y0-112,pixels));
        }
        game["Nail"]!["Messenger"]=JsonSerializer.SerializeToNode(sprites);
        var message=game["Messages"]!.AsArray().Single(m=>m!["Id"]!.GetValue<int>()==361)!;
        var op=message["Operations"]!.AsArray().Single(o=>o!["Kind"]!.GetValue<string>()=="text")!;
        if(op["Value"]!.GetValue<int>()!=268||op["Pages"]!.AsArray().Count!=0)throw new InvalidDataException("Unexpected original empty text268.");
        // The cartridge still draws an inherited Freeza portrait/window and
        // waits for A on this empty patched text. Preserve that input gate.
        op["Pages"]=JsonSerializer.SerializeToNode(new[]{new PcDialoguePage(53,"",Speaker:"Freeza",Family:2)});
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var verified=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        if(verified.Data.Nail.Messenger is not{Length:2}||verified.Data.Messages.Single(m=>m.Id==361).Operations.Single().Pages is not{Length:1})throw new InvalidDataException("Messenger content failed native load.");
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=verified.Identity,SourceRomSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceScript="06:DADF",SourceMotion="06:E01A 00 01 88 FF",EmptyPatchedPage=361,EmbeddedSprites=sprites.Select(s=>new{s.Width,s.Height,s.OriginX,s.OriginY,Sha256=Convert.ToHexString(SHA256.HashData(s.Pixels))}),ExistingArchiveMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Converted the two source messenger poses and the original empty confirmation page.");
    }
}
