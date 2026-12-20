using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

// Local authenticated original exports remain outside Git and the player package.
public static class PcBodySwitchUploadChecks
{
    private sealed record Input(string Request,string EntryWram,string ArenaPrefix,
        string ReferenceDirectory,int FirstFrame,int LastFrame,Dictionary<string,string> Files);

    public static object RunConfigured(PcContent content,string configPath)
    {
        var config=JsonSerializer.Deserialize<Input>(File.ReadAllText(configPath))
            ??throw new InvalidDataException("Missing body-change source comparison input.");
        foreach(var (path,expected) in config.Files)
            if(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))!=expected)
                throw new InvalidDataException("Changed original body-change comparison input: "+path);
        if(config.FirstFrame<1||config.LastFrame<config.FirstFrame)
            throw new InvalidDataException("Invalid body-change source frame range.");
        var memory=File.ReadAllBytes(config.EntryWram);
        if(!memory.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(config.ReferenceDirectory,"fixture.wram"))))
            throw new InvalidDataException("Original capture did not start from the declared controlled entry.");
        using var sourceReport=JsonDocument.Parse(File.ReadAllText(Path.Combine(config.ReferenceDirectory,"report.json")));
        if(!sourceReport.RootElement.GetProperty("passed").GetBoolean()||
            sourceReport.RootElement.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")
            throw new InvalidDataException("Original source capture is not authenticated.");
        var request=JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(File.ReadAllText(config.Request))!;
        var registers=JsonSerializer.Deserialize<Dictionary<string,int>>(File.ReadAllText(config.ArenaPrefix+".registers.json"))!;
        var video=new EffectVideoMemory(File.ReadAllBytes(config.ArenaPrefix+".vram"),
            File.ReadAllBytes(config.ArenaPrefix+".cgram"),File.ReadAllBytes(config.ArenaPrefix+".oam"));
        var entry=new EffectBattleGraphicsResidency(memory,video,
            Enumerable.Range(1,4).Select(i=>(byte)(registers[$"BG{i}_SCADDR"]|registers[$"BG{i}_SCSIZE"])).ToArray(),
            Enumerable.Range(1,4).Select(i=>(byte)registers[$"BG{i}_TDADDR"]).ToArray());
        var result=PcNativeSelectedSkillMovie.PrepareInitialized(content.NativeBattleGraphics!,request,entry,1600,sourceFrameCommit:true);
        if(result.Movie is not{} movie)throw new InvalidDataException(result.UnavailableReason);
        var frames=new Dictionary<int,(byte[] Pixels,int Clock51)>();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        for(var i=0;i<movie.Frames;i++)
        {
            var image=movie.RenderFull(i);
            var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",flags)!.GetValue(movie)!;
            var state=(EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency")!.Invoke(reader,null)!;
            var m=state.CreateMemory();
            frames[m.ReadWord(0x4F)]=(image.Pixels,m.ReadWord(0x51));
        }
        var pictures=0;
        for(var source=config.FirstFrame;source<=config.LastFrame;source++)
        {
            var prefix=Path.Combine(config.ReferenceDirectory,$"frame{source:D4}");
            var wram=File.ReadAllBytes(prefix+".wram");
            var clock=wram[0x4F]|wram[0x50]<<8;
            if(!frames.TryGetValue(clock,out var frame)||frame.Clock51!=(wram[0x51]|wram[0x52]<<8))
                throw new InvalidDataException("Body-change clocks differ at source frame "+source);
            var original=File.ReadAllBytes(prefix+".argb32");
            for(var p=0;p<256*168;p++)
                for(var channel=0;channel<3;channel++)
                    if((original[p*4+2-channel]>>3)!=(frame.Pixels[p*4+channel]>>3))
                        throw new InvalidDataException($"Stolen-body picture differs at source frame {source},pixel {p}.");
            pictures++;
        }
        return new{Passed=true,ComparedPictures=pictures,ComparedRgb555Pixels=pictures*256*168,
            SourceFirstFrame=config.FirstFrame,SourceLastFrame=config.LastFrame,NativeMovieFrames=movie.Frames,
            FixedGameClockAlignment=true,FullUpperField168Rows=true,SourceInitializedOnly=true,
            NativeProductionEntryUsed=false,StrictVideoFrameCadence=false,WholeFilmParity=false,
            OriginalSourceFilesVerified=config.Files.Count,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
