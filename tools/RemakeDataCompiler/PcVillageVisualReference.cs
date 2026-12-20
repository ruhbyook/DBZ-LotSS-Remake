using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace DbzLotss.RemakeDataCompiler;
public static class PcVillageVisualReference
{
 public static void Dump(string rom,string input,string output,int frames=487)
 {
  Directory.CreateDirectory(output);var data=new OriginalEffectData(File.ReadAllBytes(rom));var m=new EffectVmMemory(File.ReadAllBytes(Path.Combine(input,"source-entry.wram")));var video=new OriginalVideoMemory(File.ReadAllBytes(Path.Combine(input,"source-entry.vram")),File.ReadAllBytes(Path.Combine(input,"source-entry.cgram")),File.ReadAllBytes(Path.Combine(input,"source-entry.oam"))){HdmaEnable=24};video.SetVramAddress(0,128);var frame=new OriginalRetainedBattleFrame(data,data.CreateBattleGraphics(),m,video,new OriginalDivisionRegisters(0));
  if(frames is not(487 or 243))throw new ArgumentException("Unknown fixed village film");
  for(var f=0;f<frames;f++){var start=frame.Begin(0,0,_=>true);var end=frame.ObserveScanline(180);if(end.Result!=OriginalRetainedFrameResult.Completed)throw new InvalidDataException("Invalid source frame");File.WriteAllBytes(Path.Combine(output,$"frame{f:D4}.wram"),m.Bytes.ToArray());}
 }

 private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
 // The two active body work records and backdrop controller identify a logical
 // film stage independently of differing party stats, clocks and stale buffers.
 private static string Stage(byte[] memory)
 {
  if(memory.Length!=0x20000)throw new InvalidDataException("Invalid source WRAM");
  return Convert.ToHexString(memory.AsSpan(0x1420,32))+Convert.ToHexString(memory.AsSpan(0x1460,32))+
   Convert.ToHexString(memory.AsSpan(0x1500,24))+Convert.ToHexString(new[]{memory[0xAB],memory[0xB0],memory[0xAE],memory[0xAF],memory[0x29]});
 }
 public static object Upgrade(string configuration)
 {
  using var config=JsonDocument.Parse(File.ReadAllBytes(configuration));var c=config.RootElement;var previous=c.GetProperty("ParentPack").GetString()!;var destination=c.GetProperty("OutputPack").GetString()!;
  if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous packages");
  using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);using var input=ZipFile.OpenRead(previous);using var manifest=input.GetEntry("game.json")!.Open();var root=JsonNode.Parse(manifest)!;
  var images=parent.Data.Images.ToList();var added=new Dictionary<string,byte[]>();var names=new Dictionary<string,string>();var rows=new List<object>();var changedFrames=0;
  foreach(var scene in c.GetProperty("Scenes").EnumerateArray())
  {
   var property=scene.GetProperty("Property").GetString()!;if(property is not("FirstBattleFrames" or "SecondBattleFrames"))throw new InvalidDataException("Unknown village film");
   var native=scene.GetProperty("NativeStages").GetString()!;var source=scene.GetProperty("SourceCapture").GetString()!;var proofBytes=File.ReadAllBytes(Path.Combine(source,"report.json"));using var proof=JsonDocument.Parse(proofBytes);var pr=proof.RootElement;
   if(!pr.GetProperty("passed").GetBoolean()||pr.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||pr.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unauthenticated original reference capture");
   var lookup=new Dictionary<string,List<int>>();foreach(var path in Directory.EnumerateFiles(source,"frame*.wram").Order())
   {var frame=int.Parse(Path.GetFileNameWithoutExtension(path).AsSpan(5));var key=Stage(File.ReadAllBytes(path));if(!lookup.TryGetValue(key,out var list))lookup.Add(key,list=[]);list.Add(frame);}
   var old=property=="FirstBattleFrames"?parent.Data.NamekVillage.FirstBattleFrames:parent.Data.NamekVillage.SecondBattleFrames;var replacements=new List<string>();var previousFrame=0;
   for(var index=0;index<old.Length;index++)
   {
    var memory=File.ReadAllBytes(Path.Combine(native,$"frame{index:D4}.wram"));var key=Stage(memory);if(!lookup.TryGetValue(key,out var candidates))throw new InvalidDataException($"No exact original body/background stage for {property}/{index}");
    var available=candidates.Where(frame=>frame>=previousFrame).ToArray();if(available.Length==0)throw new InvalidDataException("Original stage order differs");var frame=available[0];foreach(var next in available.Skip(1)){if(next!=frame+1)break;frame=next;}previousFrame=frame;
    var argb=File.ReadAllBytes(Path.Combine(source,$"frame{frame:D4}.argb32"));if(argb.Length!=256*239*4)throw new InvalidDataException("Expected complete original239-row picture");var rgba=new byte[argb.Length];for(var at=0;at<rgba.Length;at+=4){for(var channel=0;channel<3;channel++){var color=argb[at+2-channel]>>3;rgba[at+channel]=(byte)(color<<3|color>>2);}rgba[at+3]=255;}
    var hash=Hash(rgba);if(!names.TryGetValue(hash,out var id)){id="story/namek/village-snes/"+hash;names.Add(hash,id);var entry="images/"+id+".rgba";images.Add(new(id,entry,256,239,0,0,hash));added.Add(entry,rgba);root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(images[^1]));}
    replacements.Add(id);var before=parent.Pixels(old[index]);var different=0;for(var at=0;at<before.Length;at+=4)if(before[at]>>3!=rgba[at]>>3||before[at+1]>>3!=rgba[at+1]>>3||before[at+2]>>3!=rgba[at+2]>>3)different++;if(different>0)changedFrames++;
    rows.Add(new{Scene=property,NativeFrame=index,SourceFrame=frame,ExactStageSha256=Hash(Convert.FromHexString(key)),SourceReportSha256=Hash(proofBytes),PixelSha256=hash,DifferentOriginal224RowPixels=different,CompleteRows=239});
   }
   root["NamekVillage"]![property]=JsonSerializer.SerializeToNode(replacements);
  }
  root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
  var changed=new Dictionary<string,byte[]>();foreach(var name in new[]{"BinaryBank","PaletteBank"})
  {
   var descriptor=root["BattleArtwork"]!["Skills"]![name]!.AsObject();var entry=descriptor["Entry"]!.GetValue<string>();using var s=input.GetEntry(entry)!.Open();using var buffer=new MemoryStream();s.CopyTo(buffer);var bytes=buffer.ToArray();if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14))!=parent.Data.Images.Count)throw new InvalidDataException("Invalid image ancestry");System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14),images.Count);descriptor["Sha256"]=Hash(bytes);if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;changed.Add(entry,bytes);
  }
  var masks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));changed.Add(PcImageMaskCodec.Entry,masks);
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
  {
   foreach(var entry in input.Entries){using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();if(entry.FullName=="game.json")JsonSerializer.Serialize(target,root);else if(changed.TryGetValue(entry.FullName,out var bytes))target.Write(bytes);else{using var original=entry.Open();original.CopyTo(target);}}
   foreach(var(entry,bytes)in added){using var stream=output.CreateEntry(entry,CompressionLevel.Fastest).Open();stream.Write(bytes);}
  }
  using(var verified=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))foreach(var id in names.Values){var image=verified.Image(id);if(Hash(verified.Pixels(id))!=image.Sha256)throw new InvalidDataException("Corrected image differs");}
  using(var output=ZipFile.OpenRead(destination+".partial"))foreach(var entry in input.Entries.Where(e=>e.FullName!="game.json"&&!changed.ContainsKey(e.FullName))){using var original=entry.Open();using var retained=output.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(original).SequenceEqual(SHA256.HashData(retained)))throw new InvalidDataException("Unrelated package payload changed");}
  File.Move(destination+".partial",destination);var report=new{Passed=true,Changed224RowFrames=changedFrames,ComparedFrames=rows.Count,AddedImages=added.Count,ParentIdentity=parent.Identity,UnchangedFilmLengths=true,UnchangedSoundCues=true,Source="Actual pinned BSNES pictures matched in order by active actor and background controls; no nearest-picture fitting or new runtime reference dependency",Rows=rows};File.WriteAllText(destination+".visuals.json",JsonSerializer.Serialize(report));return new{report.Passed,report.ComparedFrames,report.Changed224RowFrames,report.AddedImages};
 }
}
