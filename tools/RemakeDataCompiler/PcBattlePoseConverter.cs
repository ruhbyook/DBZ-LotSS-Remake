using System.IO.Compression;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcBattlePoseConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh content output.");
        using var parent=new PcContent(previous);var data=parent.Data;
        if(data.BattleArtwork is not{} art||art.Poses is not null)throw new InvalidDataException("An arena pack without pose sequences is required.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        art.Poses=Decode(source);data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in data.Images){using var bytes=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(parent.Pixels(image.Id));}
            using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(data));
        }
        File.Move(destination+".partial",destination);
        Console.WriteLine("Converted ten original actor pose sequences: "+string.Join(",",art.Poses.Actions.Select(a=>$"{a.Poses.Length} frames/loop {a.LoopAt}"))+". All images retained; no CPU or runtime animation interpreter.");
    }
    public static PcBattlePoseData Decode(OriginalEffectData source)
    {
        var bank=Enumerable.Range(0,65536).Select(i=>i<32768?(byte)0:source.ReadByte(0x1D0000+i)).ToArray();
        return new(){Actions=Enumerable.Range(0,10).Select(i=>Sequence(bank,i<5,i%5)).ToArray(),
            Families=Enumerable.Range(0,106).Select(i=>source.ReadByte(0x1ECB09+i*4)).ToArray(),
            OffsetMasks=Enumerable.Range(0,12).Select(i=>source.ReadByte(0x059C0B+i)).ToArray(),
            OffsetDistances=Enumerable.Range(0,32).Select(i=>source.ReadWord(0x059C17+i*2)).ToArray()};
    }
    private static PcPoseSequence Sequence(byte[] bank,bool active,int action)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var s=new EffectVmControlState(m){CurrentActorSlotPointer=active?0x1400:0x1440};
        s.CurrentActorPose21=5;s.CurrentActorAction2C=0x80|action;
        var frames=new List<byte>();var seen=new Dictionary<(int,int,int,int),int>();
        for(var i=0;i<4096;i++)
        {
            var key=(s.CurrentActorAction2C,s.CurrentActorActionDelay2D,s.ActorState30,s.CurrentActorPose21&127);
            if(seen.TryGetValue(key,out var loop))return new(){Poses=frames.ToArray(),LoopAt=loop};
            seen.Add(key,frames.Count);frames.Add((byte)(s.CurrentActorPose21&127));
            EffectVmActorActionInterpreter.ExecuteTick(bank,s);
            s.CurrentActorPose21&=127;
            if(s.CurrentActorAction2C==0){frames.Add((byte)s.CurrentActorPose21);return new(){Poses=frames.ToArray()};}
        }
        throw new InvalidDataException("Actor pose sequence has no finite or repeating boundary.");
    }
}
