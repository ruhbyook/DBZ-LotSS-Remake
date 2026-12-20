using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcDendeSummoningBallsConverter
{
    public static PcBattleUiSprite SourceSprite(byte[] rom)
    {
        var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(1);gfx.LoadGroup(17);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,17);gfx.LoadPalettes(memory);
        var offsets=Convert.FromHexString("0C04180815010608000007011107");
        for(int i=0;i<offsets.Length;i++)if(source.ReadByte(0x04C5D9+i)!=offsets[i])throw new InvalidDataException("Unexpected source seven-ball layout.");
        // 04:C583 uses Y-16/X-8, adds the seven fixed pairs, and C5E7
        // stamps the small15A/FB objects. Resolve them offline, not at runtime.
        memory.WriteWord(0x55,28);
        for(int i=0;i<7;i++){var a=0x400+i*4;memory.WriteByte(a,120+offsets[i*2+1]);memory.WriteByte(a+1,96+offsets[i*2]);memory.WriteByte(a+2,0x5A);memory.WriteByte(a+3,0xFB);}
        var full=PcZarbonReference.OamPixels(memory,gfx.Vram.Span,out _);var pixels=new byte[16*32*4];
        for(int y=0;y<32;y++)full.AsSpan(((96+y)*256+120)*4,16*4).CopyTo(pixels.AsSpan(y*16*4));return new(16,32,-8,-16,pixels);
    }
    public static void Upgrade(string romPath,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Choose fresh summoning-ball content outputs.");
        var rom=File.ReadAllBytes(romPath);using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);JsonObject game;
        using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open()){game=JsonNode.Parse(stream)!.AsObject();}
        if(game["Dende"]!["SummoningBalls"] is not null)throw new InvalidDataException("Summoning balls already exist.");
        var sprite=SourceSprite(rom);game["Dende"]!["SummoningBalls"]=JsonSerializer.SerializeToNode(sprite);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var checkedContent=new PcContent(destination,validateImagePixels:false,deferAnimations:true);if(checkedContent.Data.Dende.SummoningBalls is not{Width:16,Height:32})throw new InvalidDataException("Missing resolved summoning balls.");
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=checkedContent.Identity,SourceRomSha256=Convert.ToHexString(SHA256.HashData(rom)),SourcePlacement="04:C583/C5D9/C5E7",WorldX=1280,WorldY=272,SpriteSha256=Convert.ToHexString(SHA256.HashData(sprite.Pixels)),ExistingArchiveMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("Resolved the original seven-ball layout at the summoning spot.");
    }
}
