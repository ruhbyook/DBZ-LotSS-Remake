using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcDendeActionDiagnostics
{
    internal static object Run(PcContent content,string directory,bool retained=false,bool sourceSeed=false,bool sourceHolds=false,bool direct=false,string? entrySeed=null)
    {
        directory=Path.GetFullPath(directory);var output=Path.Combine(directory,"native-"+content.Identity[..8]);for(var i=2;Directory.Exists(output);i++)output=Path.Combine(directory,"native-"+content.Identity[..8]+"-"+i);Directory.CreateDirectory(output);
        var parent=Path.GetDirectoryName(directory)!;
        var source=Path.Combine(parent,"qa-namek-final-transition-20261202","kept-dende-physical-final-tail-source");
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var r=report.RootElement;
        if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified physical Dende source.");
        var hashes=r.GetProperty("rows").EnumerateArray().ToDictionary(x=>x.GetProperty("frame").GetInt32(),x=>x.Clone());
        var inputs=r.GetProperty("inputs").EnumerateArray().Select(x=>x.GetInt32()).ToArray();
        byte[] Read(int f,string ext)
        {
            var bytes=File.ReadAllBytes(Path.Combine(source,$"frame{f:0000}."+ext));var key=ext=="wram"?"wramSha256":"argbSha256";
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(hashes[f].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed physical Dende sample.");return bytes;
        }
        using var qualified=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(parent,"qa-namek-healer-transform-20261202","healer-check-qualified.json")));
        var seed=entrySeed??Path.Combine(qualified.RootElement.GetProperty("Output").GetString()!,"native-healer-dende-entry.pcsave.json");
        var game=PcSession.LoadSave(content,File.ReadAllText(seed));if(retained)RebuildRetainedEntry(game,Read(2887,"wram"),output);if(direct)PrepareDirectEntry(game);
        var start=sourceSeed?2888:2887;
        if(sourceSeed)
        {
            var n=game.State.Story!.ThirdFrieza!.DendeDeath!;var name=Path.Combine(source,"frame2888");
            var current=n.Current with{Memory=Read(2888,"wram"),Vram=File.ReadAllBytes(name+".vram"),Cgram=File.ReadAllBytes(name+".cgram"),Oam=File.ReadAllBytes(name+".oam")};
            game.State.Story.ThirdFrieza.DendeDeath=n with{Current=current};
            game.State.FieldClockOffset=(current.Memory[0x4f]|current.Memory[0x50]<<8)-2-checked((int)game.State.Ticks);
            game.State.FrameCounterOffset=unchecked((ushort)((current.Memory[0x51]|current.Memory[0x52]<<8)-game.State.Ticks));
        }
        var rows=new List<object>();var matched=0;var futures=0;int? firstMismatch=null;int? stage1=null;int end=2887;
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;
        string Json(object o)=>JsonSerializer.Serialize(o);
        void Save(string name)=>File.WriteAllText(Path.Combine(output,"native-dende-"+name+".pcsave.json"),game.Save());
        Save("entry");
        for(var f=start;f<=3498&&game.DendeDeathActive;f++)
        {
            end=f;var n=game.State.Story!.ThirdFrieza!.DendeDeath!;var b=Read(f,"wram");var expected=Read(f,"argb32");var actual=retained&&f==2887
                ?game.Data.Transformations!.FinalFormFilm!.Healer!.Pictures[game.Data.Transformations.FinalFormFilm.Healer.Frames[^1]].ToArray()
                :PcTransformationRenderer.Render(game);
            var count=0;var xmin=256;var ymin=239;var xmax=-1;var ymax=-1;
            for(var at=0;at<expected.Length;at+=4)if(at>=actual.Length||(expected[at]>>3)!=(actual[at+2]>>3)||(expected[at+1]>>3)!=(actual[at+1]>>3)||(expected[at+2]>>3)!=(actual[at]>>3))
            {count++;var pixel=at/4;var x=pixel%256;var y=pixel/256;xmin=Math.Min(xmin,x);xmax=Math.Max(xmax,x);ymin=Math.Min(ymin,y);ymax=Math.Max(ymax,y);}
            if(count==0)matched++;
            var first=count!=0&&firstMismatch is null;
            if(first){firstMismatch=f;Save("first-mismatch");File.WriteAllBytes(Path.Combine(output,"first-mismatch.rgba"),actual);}
            if(stage1 is null&&n.Stage==1){stage1=f;Save("stage1");}
            if(f>=3263||first||f is 2887 or 2900 or 3000 or 3100 or 3200 or 3263 or 3300 or 3359 or 3400 or 3454 or 3498)File.WriteAllBytes(Path.Combine(output,$"frame{f:0000}.rgba"),actual);
            rows.Add(new{SourceFrame=f,DifferentPixels=count,Bounds=count==0?null:new[]{xmin,ymin,xmax,ymax},Stage=n.Stage,Header=n.Current.Memory[0xb7],SourceHeader=b[0xb7],
                NativeClock=W(n.Current.Memory,0x4f),SourceClock=W(b,0x4f),NativeCounter=W(n.Current.Memory,0x51),SourceCounter=W(b,0x51),NativeWait=n.Current.Memory[0x71b],SourceWait=b[0x71b]});
            var nextSource=sourceHolds?Read(f+1,"wram"):null;
            var hold=sourceHolds&&W(b,0x4f)==W(nextSource!,0x4f)&&W(b,0x51)==W(nextSource!,0x51);
            void Advance(PcSession g)
            {
                if(hold)
                {
                    var clock=g.FieldDrawClock;var counter=g.FrameCounter;g.State.Ticks++;g.State.FieldClockOffset=checked((int)(clock-g.State.Ticks));
                    g.State.FrameCounterOffset=unchecked((ushort)(counter-g.State.Ticks));g.TickMotionAudioRelease();return;
                }
                if((inputs[f]&128)!=0)g.ConfirmDendeDeath();g.TickMotionAudioRelease();g.TickStory();
            }
            if((f-2887)%32==0||game.DendeDeathNeedsConfirmation)
            {
                var copy=PcSession.Restore(content,game.Save());Advance(copy);Advance(game);if(copy.Save()!=game.Save())throw new InvalidDataException("Dende diagnostic saved future diverged.");futures++;
            }
            else Advance(game);
        }
        Save("after-recorded-inputs");
        var result=new{DiagnosticCompleted=true,PhysicalPicturesMatch=matched==3499-start&&end==3498,SourceGraphicsSeedComponent=sourceSeed,RetainedNative2AComponent=retained,SourceClockHoldComponent=sourceHolds,ComparedFrames=rows.Count,ExactFrames=matched,FirstMismatch=firstMismatch,
            NativeStage1SourceFrame=stage1,OriginalStage1SourceFrame=3263,NativeLastComparedSourceFrame=end,OriginalLastActionSourceFrame=3498,
            StillActive=game.DendeDeathActive,Phase=game.State.Phase,Encounter=game.State.Battle?.Encounter,SavedFutures=futures,
            ActualOriginalPadsApplied=true,FullRgb555=true,ExcludedPixels=0,SourceEntry=seed,SourceDirectory=source,Output=output,Rows=rows};
        File.WriteAllText(Path.Combine(output,"diagnostic.json"),Json(result));
        Console.WriteLine($"Dende physical diagnostic: {matched}/{rows.Count} pictures exact; first mismatch {firstMismatch}; output {output}.");
        return result;
    }
    private static void PrepareDirectEntry(PcSession game)
    {
        var old=game.State.Story!.ThirdFrieza!.DendeDeath!;var module=game.Content.NativeBattleGraphics!;
        var g=old.Current;var m=new EffectVmMemory(g.Memory);var video=new EffectVideoMemory(g.Vram,g.Cgram,g.Oam);
        m.WriteByte(0x164B,4);m.WriteByte(0xD51,29);m.WriteByte(0x1E7,1);
        new EffectBattleBackground(module.Data,m).InitializeIndex(4,1);new EffectBattleBackgroundUpload(m,video).Upload();
        new EffectBattleActorSetup(module.Data,m).ResetScroll();m.WriteByte(0x14FC,0);m.WriteByte(0x14FE,1);m.WriteByte(0xAD,0x16);
        m.WriteByte(0x1460,56);m.WriteByte(0x1461,0x97);m.WriteWord(0x1462,0x105);m.WriteWord(0x1464,128);m.WriteByte(0x1466,95);m.WriteByte(0x1467,0);m.WriteByte(0x1468,0x17);
        var player=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),video,new EffectActorPresentationServices(module.Data,_=>{},_=>{}));
        player.ApplyWrites(g.Screens.Select((v,i)=>new EffectVideoWrite(0x2107+i,v)));player.DrawOnly(render:false);
        game.State.Story.ThirdFrieza.DendeDeath=old with{Current=PcBattleGraphicsResidency.Capture(g.ModuleSha256,player.CaptureResidency())};
    }

    private static void RebuildRetainedEntry(PcSession game,byte[] source,string output)
    {
        var old=game.State.Story!.ThirdFrieza!.DendeDeath!;var module=game.Content.NativeBattleGraphics!;
        var ui=(IEffectGraphicsData)typeof(PcSession).GetMethod("BattleResultMessageData",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(game,null)!;
        var m=new EffectVmMemory(old.Current.Memory);var video=new EffectVideoMemory(old.Current.Vram,old.Current.Cgram,old.Current.Oam);
        var visible=game.State.Party.FindIndex(p=>p.Curve==2);var foe=game.State.Story.ThirdFrieza.ThirdOpponent!;
        void Write(EffectSelectedSkillRecord row,int address)=>typeof(EffectSelectedSkillRecord).GetMethod("Write",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(row,new object[]{m,address});
        Write(new(visible,visible,BattleRecordSnapshot.FromRecord(game.State.Party[visible].ToRecord(game.Data))),0x1400);
        Write(new(0,0,BattleRecordSnapshot.FromRecord(foe.ToRecord(game.Data))),0x1440);
        m.WriteWord(0x14C3,visible*32);m.WriteWord(0x14C5,0);m.WriteByte(0x164B,4);m.WriteByte(0xD51,29);
        m.WriteByte(0x14CC,source[0x14CC]);m.WriteByte(0x14CD,source[0x14CD]);m.WriteByte(0x14CE,source[0x14CE]);
        m.WriteWord(0x14CF,source[0x14CF]|source[0x14D0]<<8);m.WriteByte(0x14D1,source[0x14D1]);
        m.WriteByte(0x14FC,0);m.WriteByte(0x14FD,0);m.WriteByte(0x71B,0);m.WriteWord(0x726,65535);
        new EffectBattleBackground(module.Data,m).InitializeIndex(4,1);new EffectBattleBackgroundUpload(m,video).Upload();
        var setup=new EffectBattleActorSetup(module.Data,m);var writes=new EffectBattleSetup(m).Start(0x2A);setup.ResetScroll();
        m.WriteByte(0x1429,15);m.WriteByte(0x1469,15);setup.InitializeActors();m.WriteByte(0x1427,2);m.WriteByte(0x1467,2);m.WriteByte(0x1452,11);
        m.WriteByte(0xB0,0);m.WriteByte(0xB6,4);m.WriteByte(0x153C,0);m.WriteByte(0xD00,0);m.WriteByte(0xD04,0xA8);
        var player=module.CreatePlayer(new EffectActorAnimationSeed(m.Bytes.Span),video,new EffectActorPresentationServices(ui,_=>{},_=>{}));player.ApplyWrites(old.Current.Screens.Select((v,i)=>new EffectVideoWrite(0x2107+i,v)));player.ApplyWrites(writes);
        player.SourceFrameCommit=true;player.InterfaceData=ui;player.UpdateBattleHud=true;var completed=false;var ticks=0;
        for(;ticks<1600;ticks++)
        {
            var messages=new EffectBattleMessages(ui,player.Memory);messages.SetInput(messages.PendingGate is null?(byte)0:(byte)128,0);messages.ExecuteTick();
            if(player.Advance(render:false).Completed){completed=true;break;}
        }
        if(!completed)throw new InvalidDataException("Native2A graphics reconstruction did not complete.");
        m=player.Memory;File.WriteAllBytes(Path.Combine(output,"reconstructed-2A-tail.wram"),m.Bytes.ToArray());
        var victim=BattleRecordSnapshot.FromRecord(game.State.Party[old.Player].ToRecord(game.Data));
        player.ApplyWrites(new EffectBattleSetup(m).Start(0x1C));EffectBattleDendeDeath.Prepare(module.Data,m,new(old.Player,old.Player,victim));
        new EffectBattleActorSetup(module.Data,m).ResetScroll();m.WriteByte(0x14FC,0);m.WriteByte(0x14FE,1);
        var anim=module.CreateAnimation(new EffectActorAnimationSeed(m.Bytes.Span),new EffectActorPresentationServices(ui,_=>{},_=>{}));
        foreach(var slot in new[]{0x1400,0x1440})player.ApplyWrites(anim.ExecuteActorUpdate(slot).PpuWrites);
        m=anim.Memory;m.WriteByte(0xAD,0x16);m.WriteWord(0x4F,source[0x4F]|source[0x50]<<8);m.WriteWord(0x51,source[0x51]|source[0x52]<<8);
        for(var a=0x1300;a<0x1318;a++)m.WriteByte(a,0);
        var current=new EffectBattleGraphicsResidency(m.Bytes.Span,player.Video,new byte[]{0x3C,0x61,0x69,0x73},new byte[]{2,3,4,5});
        game.State.Story.ThirdFrieza.DendeDeath=old with{Current=PcBattleGraphicsResidency.Capture(old.Current.ModuleSha256,current)};
        File.WriteAllText(Path.Combine(output,"reconstruction.json"),JsonSerializer.Serialize(new{Completed=true,GraphicsTicks=ticks+1,SourceResultImported=true,SourceClockImported=true,RuntimeCpuExecuted=false}));
    }

}
