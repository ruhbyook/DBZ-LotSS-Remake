using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Buffers.Binary;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekShipUpgrade
{
 public static void Run(string rom,string previous,string destination)
 {
  if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh ship package.");
  using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);using var original=ZipFile.OpenRead(previous);var added=new Dictionary<string,byte[]>();var images=parent.Data.Images.ToList();
  PcNamekJourneyConverter.PopulateSpace(parent.Data,new OriginalEffectData(File.ReadAllBytes(rom)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";if(images.Any(i=>i.Id==id))throw new InvalidDataException("Ship artwork already present.");images.Add(new(id,entry,w,h,x,y,Hash(rgba)));added.Add(entry,rgba);});
  using var input=original.GetEntry("game.json")!.Open();var root=JsonNode.Parse(input)!;root["NamekJourney"]=JsonSerializer.SerializeToNode(parent.Data.NamekJourney);root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
  foreach(var i in images.Skip(parent.Data.Images.Count))root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(i));
  var banks=new Dictionary<string,byte[]>();foreach(var name in new[]{"BinaryBank","PaletteBank"}){var descriptor=root["BattleArtwork"]!["Skills"]![name]!.AsObject();var entry=descriptor["Entry"]!.GetValue<string>();using var s=original.GetEntry(entry)!.Open();using var b=new MemoryStream();s.CopyTo(b);var bytes=b.ToArray();if(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14))!=parent.Data.Images.Count)throw new InvalidDataException("Image ancestry differs.");BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14),images.Count);descriptor["Sha256"]=Hash(bytes);if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;banks[entry]=bytes;}
  var masks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));banks[PcImageMaskCodec.Entry]=masks;
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
  using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create)){
   foreach(var entry in original.Entries){using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();if(entry.FullName=="game.json")JsonSerializer.Serialize(target,root);else if(banks.TryGetValue(entry.FullName,out var bytes))target.Write(bytes);else{using var s=entry.Open();s.CopyTo(target);}}
   foreach(var(entry,bytes)in added){using var s=output.CreateEntry(entry,CompressionLevel.Fastest).Open();s.Write(bytes);}
  }
  using var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true);using var result=ZipFile.OpenRead(destination+".partial");var retained=0;
  foreach(var entry in original.Entries.Where(e=>e.FullName!="game.json"&&!banks.ContainsKey(e.FullName))){using var a=entry.Open();using var b=result.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Retained ship package entry differs.");retained++;}
  var identity=check.Identity;check.Dispose();result.Dispose();File.Move(destination+".partial",destination);
  File.WriteAllText(destination+".ship.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=identity,RetainedEntries=retained,AddedImages=added.Count,OutputSha256=Hash(File.ReadAllBytes(destination))}));
 }
 private static string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
}
