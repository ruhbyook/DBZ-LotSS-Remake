using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcGokuPowerDiagnostics
{
    internal static object Run(PcContent content,string directory,bool holds,bool drawHolds=false,bool fresh=false,bool owned=false)
    {
        var root=Path.GetFullPath(directory);var parent=Path.GetDirectoryName(root)!;var source=Path.Combine(parent,"qa-namek-dende-action-20261202","original-goku-return-source");
        var prefix=Path.Combine(root,"power-native-"+content.Identity[..8]);var output=prefix;for(var n=2;Directory.Exists(output);n++)output=prefix+"-"+n;Directory.CreateDirectory(output);
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var r=report.RootElement;
        if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("Invalid original return source.");
        var rows=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());var inputs=r.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        byte[] Read(int frame,string extension)
        {
            var bytes=File.ReadAllBytes(Path.Combine(source,$"frame{frame:0000}."+extension));var key=extension=="wram"?"wramSha256":extension=="argb32"?"argbSha256":null;
            if(key is not null&&!Convert.ToHexString(SHA256.HashData(bytes)).Equals(rows[frame].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original Goku sample.");return bytes;
        }
        using var h=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(parent,"qa-namek-dende-action-20261202","healer-regression-blast.json")));
        var game=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(h.RootElement.GetProperty("Output").GetString()!,"native-healer-dende-entry.pcsave.json")));
        var data=(IEffectGraphicsData)typeof(PcSession).GetMethod("BattleResultMessageData",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(game,null)!;
        var module=content.NativeBattleGraphics!;var current=new EffectBattleGraphicsResidency(Read(2311,"wram"),new EffectVideoMemory(Read(2311,"vram"),Read(2311,"cgram"),Read(2311,"oam")),new byte[]{0x3C,0x61,0x69,0x73},new byte[]{2,3,4,5});
        if(fresh)
        {
            var hero=content.Data.CreateActor(0,0,26);var foe=content.Data.CreateActor(27);
            var request=new PcNativeSelectedSkillRequest([new(0,0,DbzLotss.RemakeCore.Battle.BattleRecordSnapshot.FromRecord(hero))],
                [new(0,0,DbzLotss.RemakeCore.Battle.BattleRecordSnapshot.FromRecord(foe))],0,0,false,67,0x62,new(0,0,0,0,0,0,0,0x18,2),
                new(55,1,110,4,0,false,812,41692,false)){CaptionSpeed=2};
            var input=request.Input(812,41692);var baseline=EffectBattleEntryInitializer.Initialize(data,input);
            var initial=EffectOrdinarySkillInitializer.Initialize(data,input,baseline);var m=initial.Memory;
            m.WriteByte(0x61,2);m.WriteByte(0x1D0,2);m.WriteByte(0x1D1,2);m.WriteByte(0xAB,25);m.WriteByte(0xAD,1);m.WriteByte(0xB6,5);
            m.WriteByte(0x14FC,0);m.WriteByte(0x14FE,0);m.WriteByte(0x17D2,0x82);m.WriteByte(0xB0,0x18);
            for(var at=0x1500;at<0x1550;at++)m.WriteByte(at,0);
            m.WriteByte(0x1540,4);m.WriteByte(0x1541,2);m.WriteByte(0xD00,0);m.WriteByte(0xD01,0);m.WriteWord(0xD02,0x20C0);
            m.WriteByte(0xD04,0);m.WriteByte(0xD05,27);m.WriteWord(0xD06,0xE0C0);
            m.WriteByte(0x71B,0);m.WriteWord(0x726,65535);
            var p=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),initial.Video,new EffectActorPresentationServices(data,_=>{},_=>{}));p.ApplyWrites(initial.PpuWrites);
            current=p.CaptureResidency();File.WriteAllBytes(Path.Combine(output,"fresh-entry.wram"),m.Bytes.ToArray());
        }
        EffectBattleFramePlayer Player()
        {
            var player=module.CreatePlayer(new EffectActorAnimationSeed(current.CreateMemory().Bytes.Span),current.CreateVideo(),new EffectActorPresentationServices(data,_=>{},_=>{}));
            player.ApplyWrites(current.SettingsWrites());player.InterfaceData=data;player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=239;return player;
        }
        bool mustBlank(int f)=>f<2319;
        var nativePower=owned?PcGokuReturnPower.Create(module,data,content.Data.NativeBattleGraphics!.Sha256,
            DbzLotss.RemakeCore.Battle.BattleRecordSnapshot.FromRecord(content.Data.CreateActor(0,0,26)),2,812,41692):null;
        using var prepared=owned?JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"prepared-return.json"))):null;
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;var all=new List<object>();byte[]? displayed=null;var exact=0;int? first=null;var end=2311;
        for(var f=2311;f<=2579;f++)
        {
            end=f;var expected=Read(f,"argb32");var native=nativePower is not null?nativePower.Render(module,data):displayed??Player().DrawOnly(render:true).FullRaster!.Pixels;
            if(nativePower is not null&&nativePower.Frames<19)native=Convert.FromBase64String(prepared!.RootElement.GetProperty("Data").GetProperty("Pictures")[prepared.RootElement.GetProperty("Data").GetProperty("PowerEntry")[nativePower.Frames].GetInt32()].GetString()!);if(!owned&&mustBlank(f))for(var at=0;at<native.Length;at+=4){native[at]=native[at+1]=native[at+2]=0;native[at+3]=255;}var b=Read(f,"wram");var m=nativePower is not null?new EffectVmMemory(nativePower.Current.Memory):current.CreateMemory();var count=0;
            for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(native[at+2]>>3)||(expected[at+1]>>3)!=(native[at+1]>>3)||(expected[at+2]>>3)!=(native[at]>>3))count++;
            if(count==0)exact++;else if(first is null){first=f;File.WriteAllBytes(Path.Combine(output,"first.rgba"),native);}
            if(f is 2311 or 2340 or 2366 or 2369 or 2400 or 2500 or 2579)File.WriteAllBytes(Path.Combine(output,$"frame{f:0000}.rgba"),native);
            all.Add(new{SourceFrame=f,DifferentPixels=count,Clock=m.ReadWord(0x4F),SourceClock=W(b,0x4F),Counter=m.ReadWord(0x51),SourceCounter=W(b,0x51),Wait=m.ReadByte(0x71B),SourceWait=b[0x71B],Loading=m.ReadByte(0x1546),Fx=m.ReadByte(0x1540),FxPhase=m.ReadByte(0x1542),FxState=m.ReadByte(0x1543),FxTimer=m.ReadByte(0x1544)});
            if(nativePower is not null)
            {
                var saved=JsonSerializer.Serialize(nativePower);var copy=JsonSerializer.Deserialize<PcGokuReturnPower>(saved)!;
                nativePower.Tick(module,data,(inputs[f]&128)!=0?(byte)128:(byte)0,0);copy.Tick(module,data,(inputs[f]&128)!=0?(byte)128:(byte)0,0);
                nativePower.Validate();if(JsonSerializer.Serialize(nativePower)!=JsonSerializer.Serialize(copy))throw new InvalidDataException("Power saved future differs.");
                if(nativePower.Complete)break;continue;
            }
            var next=Read(f+1,"wram");if(holds&&W(b,0x4F)==W(next,0x4F)&&W(b,0x51)==W(next,0x51))
            {
                if(drawHolds){var stalled=Player();displayed=stalled.DrawOnly(render:true).FullRaster!.Pixels;File.AppendAllText(Path.Combine(output,"hold-requests.jsonl"),JsonSerializer.Serialize(new{Frame=f,Before=m.ReadByte(0x1546),After=stalled.Memory.ReadByte(0x1546),Fx=m.ReadByte(0x1540),Phase=m.ReadByte(0x1542),State=m.ReadByte(0x1543),Timer=m.ReadByte(0x1544),D=m.ReadByte(0xAD)})+Environment.NewLine);if(m.ReadByte(0xAD)<3)for(var at=0;at<displayed.Length;at+=4){displayed[at]=displayed[at+1]=displayed[at+2]=0;displayed[at+3]=255;}}
                continue;
            }
            var p=Player();var messages=new EffectBattleMessages(data,p.Memory,sound:_=>{});messages.SetInput((inputs[f]&128)!=0?(byte)128:(byte)0,0);
            var frame=p.Advance(render:true,afterDrawing:messages.ExecuteTick);displayed=frame.FullRaster!.Pixels;current=p.CaptureResidency();if(frame.Completed)break;
        }
        var result=new{DiagnosticCompleted=true,SourceGraphicsSeedComponent=!fresh&&!owned,SourceHoldComponent=holds&&!owned,OwnedPowerComponent=owned,DrawDuringHoldComponent=drawHolds,WholeSceneQualified=false,ComparedFrames=all.Count,ExactFrames=exact,FirstMismatch=first,LastSourceFrame=end,Output=output,Rows=all};
        File.WriteAllText(Path.Combine(output,"diagnostic.json"),JsonSerializer.Serialize(result));Console.WriteLine($"Power62 source-seeded diagnostic: {exact}/{all.Count} exact, first {first}, last {end}.");return result;
    }
}

