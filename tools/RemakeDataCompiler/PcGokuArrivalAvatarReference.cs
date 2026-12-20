using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGokuArrivalAvatarReference
{
 public static void Run(string rom,string pack,string output)
 {
  if(Directory.Exists(output))throw new IOException("Preserve prior source evidence.");Directory.CreateDirectory(output);
  var raw=File.ReadAllBytes(rom);var source=new OriginalEffectData(raw);using var c=new PcContent(pack,validateImagePixels:false,deferAnimations:true);
  var checks=0;void Check(bool ok,string reason){checks++;if(!ok)throw new InvalidDataException(reason);}
  string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
  Check(Hash(raw)=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C","Unexpected source ROM.");
  var native=Enumerable.Range(0,15).Select(i=>(byte)source.ReadByte(0x03D003+i)).ToArray();
  Check(Convert.ToHexString(native)=="9CD201A9808DD401ADD3018DD5016B","IDA native5C bytes differ.");
  var contexts=new List<object>();var pictures=new List<object>();var decoder=new PcFieldArtConverter(source);int group=c.Data.Map(16).ObjectGroup;
  foreach(var family in new[]{1,0}){
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D2,family);m.WriteByte(0x1D3,group);m.WriteByte(0x1E2,family);m.WriteByte(0x1E3,7);
   var resources=decoder.Resources(family,group,false);var vram=Hash(resources.Vram);var palette=Hash(resources.Palette);var ports=new List<int>();
   var transfers=Cpu.Run(source,m,0x03D003,maxInstructions:64,ppuWrite:(address,_)=>ports.Add(address));
   Check(m.ReadByte(0x1D2)==0&&m.ReadByte(0x1D4)==128&&m.ReadByte(0x1D5)==group,"Wrong source pending graphics group.");
   Check(m.ReadByte(0x1E2)==family&&m.ReadByte(0x1E3)==7&&ports.Count==0&&transfers.Length==0,"Native5C changed the displayed family or resident graphics.");
   Check(Hash(resources.Vram)==vram&&Hash(resources.Palette)==palette,"Resident field graphics changed.");
   contexts.Add(new{BeforeDisplayFamily=family,AfterPendingFamily=m.ReadByte(0x1D2),AfterDisplayedFamily=m.ReadByte(0x1E2),PendingOverride=m.ReadByte(0x1D4),ObjectGroup=group,VideoPortWrites=ports.Count,GraphicsTransfers=transfers.Length,VramSha256=vram,PaletteSha256=palette});
   // Include the retained upward pose7 and ordinary facing controls.
   foreach(var pose in c.Data.StandingPoses.Append((byte)7).Distinct()){
    var table=0x020000|source.ReadWord(0x028000+m.ReadByte(0x1E2)*2);var layout=0x020000|source.ReadWord(table+pose*2);
    var decoded=decoder.Layout(layout,resources.Vram,resources.Palette,0);var id=$"field/player/{family}/{group}/{pose}";var image=c.Image(id);var pixels=c.Pixels(id);
    Check(image.Width==decoded.Width&&image.Height==decoded.Height&&image.OriginX==decoded.X&&image.OriginY==decoded.Y&&pixels.SequenceEqual(decoded.Pixels),"Packaged field actor differs from SNES: "+id);
    var file=$"family{family}-pose{pose}.rgba";File.WriteAllBytes(Path.Combine(output,file),decoded.Pixels);pictures.Add(new{Family=family,Pose=pose,Id=id,Width=image.Width,Height=image.Height,OriginX=image.OriginX,OriginY=image.OriginY,Sha256=Hash(pixels),File=file});
   }
  }
  var scripts=new List<object>();foreach(var id in new[]{47,48,50}){
   var root=0x060000|source.ReadWord(0x06D109+id*2);var bytes=Enumerable.Range(0,128).Select(i=>(byte)source.ReadByte(root+i)).ToArray();
   var hex=Convert.ToHexString(bytes);Check(hex.Contains("1B5C")&&hex.Contains("2910"),"Source arrival script lost native5C/cinematic10.");scripts.Add(new{Script=id,Root=root.ToString("X6"),Bytes=hex});
  }
  File.WriteAllBytes(Path.Combine(output,"source.json"),JsonSerializer.SerializeToUtf8Bytes(new{Passed=true,Checks=checks,SourceSha256=Hash(raw),ValidatedPose=7,Native5C="03:D003",NativeBytes=Convert.ToHexString(native),Contexts=contexts,Pictures=pictures,Scripts=scripts,OfflineOriginalCpuExecuted=true,RuntimeOriginalCpuRequired=false,NoGameWindow=true,NoAudioDevice=true},new JsonSerializerOptions{WriteIndented=true}));
 }
}
