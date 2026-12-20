using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcPowerBoostOriginalChecks
{
    internal static object Run(PcContent content,string directory,PcNativeSelectedSkillRequest template,string output)
    {
        var source=Path.Combine(directory,"power-boost-cadence-source");using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var r=report.RootElement;
        if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original Power Up authority.");
        var authority=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());
        byte[] Read(int frame,string extension)
        {
            var bytes=File.ReadAllBytes(Path.Combine(source,$"frame{frame:0000}."+extension));var hash=extension=="wram"?"wramSha256":extension=="argb32"?"argbSha256":null;
            if(hash is not null&&!Convert.ToHexString(SHA256.HashData(bytes)).Equals(authority[frame].GetProperty(hash).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original Power Up observation.");return bytes;
        }
        using var entryHashes=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"power-boost-entry-hashes.json")));
        foreach(var property in entryHashes.RootElement.EnumerateObject())if(!Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(source,property.Name)))).Equals(property.Value.GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original graphics entry.");
        var ram=Read(768,"wram");int W(int a)=>ram[a]|ram[a+1]<<8;long L(int a)=>W(a)|ram[a+2]<<16;
        BattleRecordSnapshot Record(int a)=>new(){SlotFlags=ram[a],CardId=ram[a+1],Level=ram[a+2],CurrentHp=W(a+3),CurrentKi=W(a+5),BaseBattlePower=L(a+7),MaxHp=W(a+10),MaxKi=W(a+12),PriorityValue=ram[a+14],ActionId=ram[a+18],ActionCursor=ram[a+19],CardAttack=ram[a+20],CardDefense=ram[a+21],Mode=ram[a+22],DefenseScale=ram[a+23],Control=ram[a+24],StatusCounter=ram[a+25],FavoriteCardStyle=ram[a+27],OriginalRosterIndex=ram[a+28],ActionMetadata=ram[a+29],ActionScale=ram[a+30]};
        var party=new[]{new PcNativeSelectedSkillRow(0,0,Record(0xB00)),new PcNativeSelectedSkillRow(1,1,Record(0x1400))};var foes=new[]{new PcNativeSelectedSkillRow(0,0,Record(0x1440))};
        var request=template with{Party=party,Enemies=foes,Player=1,Enemy=0,Result=new(ram[0x14CC],ram[0x14CD],(int)L(0x14CF),ram[0x14CE],ram[0x14D3],ram[0x2F],ram[0x14E8],ram[0x14C7],ram[0x14DF],ram[0x14C1]),PowerBoost=new(0,0,1,4000000,6000000),Header=template.Header! with{VisualId=56,Party=party,Enemies=foes}};
        var registers=JsonSerializer.Deserialize<Dictionary<string,int>>(File.ReadAllText(Path.Combine(source,"frame0768.registers.json")))!;
        var video=new EffectVideoMemory(Read(768,"vram"),Read(768,"cgram"),Read(768,"oam"));
        var entry=new EffectBattleGraphicsResidency(ram,video,Enumerable.Range(1,4).Select(i=>(byte)(registers[$"BG{i}_SCADDR"]|registers[$"BG{i}_SCSIZE"])).ToArray(),Enumerable.Range(1,4).Select(i=>(byte)registers[$"BG{i}_TDADDR"]).ToArray());
        var build=PcNativeSelectedSkillMovie.PrepareInitialized(content.NativeBattleGraphics!,request,entry,1800,sourceFrameCommit:true);if(build.Movie is not{} movie)throw new InvalidDataException(build.UnavailableReason);
        var pictures=new Dictionary<int,(int Frame,int Clock51,byte[] Pixels,long Bp,int Mask)>();const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        for(var i=0;i<movie.Frames;i++)
        {
            var image=movie.RenderFull(i);var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",flags)!.GetValue(movie)!;var graphics=(EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency")!.Invoke(reader,null)!;var m=graphics.CreateMemory();pictures[m.ReadWord(0x4F)]=(i,m.ReadWord(0x51),image.Pixels,m.ReadLong(0x1447),m.ReadByte(0x1529));
        }
        var rows=new List<object>();var exact=0;var missing=0;var stable=0;var different=0;var bpChecks=0;
        // Record the WHOLE available span, including loading and wait failures.
        // The narrow strict visual component is the established post-upload
        // body/result span949..1129; this is not whole-film/cadence acceptance.
        for(var f=769;f<=1129;f++)
        {
            var m=Read(f,"wram");var c=m[0x4F]|m[0x50]<<8;var c51=m[0x51]|m[0x52]<<8;var strict=f is>=949 and<=1129;
            if(!pictures.TryGetValue(c,out var p)||p.Clock51!=c51){missing++;rows.Add(new{Source=f,Clock=c,Clock51=c51,Missing=true});if(strict)throw new InvalidDataException("Power Up post-upload clocks differ.");continue;}
            var expected=Read(f,"argb32");var diff=0;for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(p.Pixels[at+2]>>3)||(expected[at+1]>>3)!=(p.Pixels[at+1]>>3)||(expected[at+2]>>3)!=(p.Pixels[at]>>3))diff++;
            if(diff==0)exact++;else different++;
            if(strict)
            {
                if(diff!=0){File.WriteAllBytes(Path.Combine(output,$"failed-picture-{f}.rgba"),p.Pixels);throw new InvalidDataException("Power Up post-upload full picture differs at "+f);}stable++;
                var bp=(long)(m[0x1447]|m[0x1448]<<8|m[0x1449]<<16);if(p.Bp!=bp||p.Mask!=m[0x1529])throw new InvalidDataException("Power Up applies its BP/mask at the wrong result boundary.");bpChecks++;
            }
            if(f is 785 or 1000 or 1063 or 1125)File.WriteAllBytes(Path.Combine(output,$"original-component-{f}.rgba"),p.Pixels);
            rows.Add(new{Source=f,Clock=c,Clock51=c51,NativeFrame=p.Frame,DifferentPixels=diff,StrictPostUploadComponent=strict});
        }
        var final=movie.FinalGraphicsResidency.CreateMemory();if(final.ReadByte(0x1529)!=1||final.ReadLong(0x1447)!=6000000||stable!=181)throw new InvalidDataException("Power Up lost its result-tail exit.");
        return new{PostUploadComponentPassed=true,StrictComplete239RowPictures=stable,WorkingBpMaskBoundaryChecks=bpChecks,ObservedPictures=rows.Count,ExactPictures=exact,DifferentPictures=different,MissingClockPictures=missing,WholeMovieQualified=false,LoadingAndLateWaitRemainOpen=true,SourceInitializedOnly=true,ProductionEntryUsed=false,StrictPhysicalCadence=false,NativeFrames=movie.Frames,Rows=rows};
    }
}
