using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcEarthDragonConverter
{
 public static void Upgrade(string previous,string sourceFolder,string destination)
 {
  if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh dragon package.");
  var notes=JsonSerializer.Deserialize<Note[]>(File.ReadAllText(Path.Combine(sourceFolder,"frames.json")))!;
  if(notes.Length!=750||notes[^1].Scene!=8||notes[^1].Phase!=4)throw new InvalidDataException("Incomplete source dragon scene.");
  byte[] bytes;using(var z=ZipFile.OpenRead(previous))using(var s=z.GetEntry("game.json")!.Open())using(var b=new MemoryStream()){s.CopyTo(b);bytes=b.ToArray();}
  var root=JsonNode.Parse(bytes)!.AsObject();var images=root["Images"]!.AsArray();var movie=new PcEarthDragonMovie{Frames=new string[notes.Length],Phases=notes.Select(n=>n.Phase).ToArray(),MusicStopFrame=Array.FindIndex(notes,n=>n.Music==0x84)};
  movie.Holds=notes.Where(n=>n.Gate&&n.GateAge==1).Select(n=>new PcEarthDragonHold(n.Tick,64)).ToArray();
  if(movie.Holds.Length!=2||movie.Holds.Any(h=>!notes.Skip(h.Start).Take(64).All(n=>n.Gate&&!n.Confirm)||!notes[h.Start+64].Confirm))throw new InvalidDataException("Unqualified source confirmation loop.");
  var unique=new Dictionary<string,byte[]>();var hashes=new List<string>();
  for(var f=0;f<notes.Length;f++){
   var pixels=File.ReadAllBytes(Path.Combine(sourceFolder,$"frame-{f:D4}.rgba"));if(pixels.Length!=256*239*4)throw new InvalidDataException("Wrong original dragon frame size.");
   var hash=Convert.ToHexString(SHA256.HashData(pixels));var id="story/earth-dragon/"+hash;movie.Frames[f]=id;hashes.Add(hash);
   if(!unique.TryAdd(id,pixels))continue;
   images.Add(JsonSerializer.SerializeToNode(new PcImage(id,"images/"+id+".rgba",256,239,0,0,hash)));
  }
  root["EarthReturn"]!["DragonMovie"]=JsonSerializer.SerializeToNode(movie);var parent=Convert.ToHexString(SHA256.HashData(bytes));
  foreach(var a in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!a.Any(n=>n!.GetValue<string>()==parent))a.Add(parent);
  byte[] masks;using(var z=ZipFile.OpenRead(previous))using(var input=z.GetEntry(PcImageMaskCodec.Entry)!.Open())using(var buffer=new MemoryStream()){input.CopyTo(buffer);masks=buffer.ToArray();}
  var extended=new byte[masks.Length+unique.Count*8];masks.CopyTo(extended,0);Array.Fill(extended,(byte)255,masks.Length,extended.Length-masks.Length);System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(extended.AsSpan(10,4),images.Count);
  root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(extended)),images.Count));
  var banks=new Dictionary<string,byte[]>();
  using(var original=ZipFile.OpenRead(previous))foreach(var name in new[]{"BinaryBank","PaletteBank"}){
   var descriptor=root["BattleArtwork"]!["Skills"]![name]!.AsObject();var entry=descriptor["Entry"]!.GetValue<string>();using var input=original.GetEntry(entry)!.Open();using var buffer=new MemoryStream();input.CopyTo(buffer);var data=buffer.ToArray();
   if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(14,4))!=images.Count-unique.Count)throw new InvalidDataException("Animation image catalogue ancestry differs.");
   System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14,4),images.Count);descriptor["Sha256"]=Convert.ToHexString(SHA256.HashData(data));if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;banks.Add(entry,data);
  }
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
  using(var z=ZipFile.Open(destination+".partial",ZipArchiveMode.Update)){
   foreach(var(entry,data) in banks){z.GetEntry(entry)!.Delete();using var bank=z.CreateEntry(entry,CompressionLevel.Fastest).Open();bank.Write(data);}
   z.GetEntry(PcImageMaskCodec.Entry)!.Delete();using(var mask=z.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())mask.Write(extended);
   z.GetEntry("game.json")!.Delete();using(var s=z.CreateEntry("game.json",CompressionLevel.Fastest).Open())JsonSerializer.Serialize(s,root);
   foreach(var(id,pixels) in unique){using var s=z.CreateEntry("images/"+id+".rgba",CompressionLevel.Fastest).Open();s.Write(pixels);}
  }
  using(var c=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))if(c.Data.EarthReturn.DragonMovie!.Frames.Length!=750)throw new InvalidDataException("Dragon movie loader mismatch.");
  File.Move(destination+".partial",destination);File.WriteAllText(destination+".earth-dragon.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,Frames=notes.Length,UniqueImages=unique.Count,Holds=movie.Holds,FrameSha256=hashes,Source="Original scene08 at04:B2A2/B3E0,default text pace2; two full64-frame input loops",SourceCpuExecutedOffline=true,RuntimeCpuExecuted=false,RuntimeRomRequired=false,ExistingMediaPreserved=true},new JsonSerializerOptions{WriteIndented=true}));
 }
 private sealed class Note{public int Tick{get;set;}public bool Gate{get;set;}public int GateAge{get;set;}public bool Confirm{get;set;}public int Phase{get;set;}public int Scene{get;set;}public int Music{get;set;}}
}
