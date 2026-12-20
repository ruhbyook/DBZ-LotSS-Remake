using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSearchConverter
{
    public static PcSearchDefinition Definition(OriginalEffectData source,int id)
    {
        if(id is <160 or >210)throw new ArgumentOutOfRangeException(nameof(id));
        var index=id-160;var prepare=source.ReadWord(0x03A10D+index*2);
        var (kind,item)=prepare switch
        {
            0xA173=>(PcSearchPreparation.Item,(int?)1),0xA1B7=>(PcSearchPreparation.Item,(int?)8),0xA1BD=>(PcSearchPreparation.Item,(int?)18),
            0xA1F5=>(PcSearchPreparation.Item,(int?)14),0xA1FB=>(PcSearchPreparation.Item,(int?)13),0xA200=>(PcSearchPreparation.Item,(int?)10),
            0xA205=>(PcSearchPreparation.Item,(int?)22),0xA20A=>(PcSearchPreparation.Item,(int?)5),0xA210=>(PcSearchPreparation.Item,(int?)0),
            0xA22D=>(PcSearchPreparation.Item,(int?)7),0xA232=>(PcSearchPreparation.Item,(int?)28),0xA237=>(PcSearchPreparation.Item,(int?)12),
            0xA23C=>(PcSearchPreparation.Item,(int?)17),0xA241=>(PcSearchPreparation.Item,(int?)29),0xA246=>(PcSearchPreparation.Item,(int?)6),
            0xA178 or 0xA22A=>(PcSearchPreparation.DamageTrap,(int?)null),0xA215=>(PcSearchPreparation.Money,(int?)null),0xA1C2=>(PcSearchPreparation.Theft,(int?)null),
            0xA1B6 or 0xA1BC or 0xA1FA or 0xA20F=>(PcSearchPreparation.None,(int?)null),_=>throw new InvalidDataException("Unknown Search setup.")
        };
        var p=0x030000|source.ReadWord(0x03A24B+index*2);int? flag=null;var setBefore=false;var always=false;var repeat=-1;
        if(source.ReadByte(p)>=128){flag=source.ReadByte(p)&31;var other=0x030000|source.ReadWord(p+1);if(source.ReadByte(other)!=32)throw new InvalidDataException("Unknown Search repeat rule.");repeat=source.ReadWord(other+1);p+=3;}
        if((source.ReadByte(p)&0xC0)==64){var set=source.ReadByte(p)&31;if(flag is{} f&&f!=set)throw new InvalidDataException("Unexpected Search flag chain.");always=flag is null;flag=set;setBefore=true;p++;}
        if(source.ReadByte(p)!=32)throw new InvalidDataException("Unknown Search message rule.");var first=source.ReadWord(p+1);
        return new(id,kind,item,flag,setBefore,first,repeat<0?first:repeat,always);
    }
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh Search content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,49);using var zip=ZipFile.OpenRead(previous);using var input=zip.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(input)!;
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var art=new PcFieldArtConverter(source);var added=new Dictionary<string,byte[]>();var preserved=game.Images.Count;
        game.Search=new(){Objects=Enumerable.Range(160,51).Select(id=>Definition(source,id)).ToArray(),OpenedImages=new string[2]};
        for(var family=0;family<2;family++)
        {
            var group=family==0?6:12;var resources=art.Resources(family,group,false);
            var frame=art.Layout(0x020000|source.ReadWord(0x02802E+16*2),resources.Vram,resources.Palette,1);
            var id=$"field/search-open/{family}/{group}";var entry=$"search/{family}.rgba";added.Add(entry,frame.Pixels);
            game.Images.Add(new(id,entry,frame.Width,frame.Height,frame.X,frame.Y,Convert.ToHexString(SHA256.HashData(frame.Pixels)),frame.Priority));game.Search.OpenedImages[family]=id;
        }
        game.Format="lotss-pc-content-50";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();game.Opening!.CompatibleParentIdentities=game.Opening.CompatibleParentIdentities.Append(parent.Identity).Distinct().ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in game.Images){using var target=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();target.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var targetJson=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();targetJson.Write(JsonSerializer.SerializeToUtf8Bytes(game));
        }
        using(var checkedContent=new PcContent(destination+".partial",50))Console.WriteLine($"Validated {preserved} preserved images, two Search images and51 resolved definitions.");
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,game.Format,PreservedImages=preserved,NewImages=added.Count,Objects=51,OriginalCpuExecuted=false,AudioEngineExecuted=false,RuntimeRequiresRom=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
