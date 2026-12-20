using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGokuReturnChecks
{
    internal static object Physical(PcContent content,string directory)
    {
        var root=Path.GetFullPath(directory);var parent=Path.GetDirectoryName(root)!;var original=Path.Combine(parent,"qa-namek-dende-action-20261202","original-goku-return-source");
        var fieldEnd=Path.Combine(root,"original-return-field-end-source");
        var prefix=Path.Combine(root,"native-return-"+content.Identity[..8]);var output=prefix;for(var n=2;Directory.Exists(output);n++)output=prefix+"-"+n;Directory.CreateDirectory(output);
        var reports=new Dictionary<string,JsonElement>();var rowsByDirectory=new Dictionary<string,Dictionary<int,JsonElement>>();
        foreach(var path in new[]{original,fieldEnd})
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(path,"report.json")));var r=doc.RootElement.Clone();
            if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
                r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original Goku return source.");
            reports[path]=r;rowsByDirectory[path]=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());
        }
        byte[] Read(int f,string ext)
        {
            var path=f<=2720?original:fieldEnd;var bytes=File.ReadAllBytes(Path.Combine(path,$"frame{f:0000}."+ext));var key=ext=="wram"?"wramSha256":"argbSha256";
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(rowsByDirectory[path][f].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original Goku return picture.");return bytes;
        }
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;int L(byte[] b,int at)=>W(b,at)|b[at+2]<<16;
        var source=Read(1630,"wram");var seed=Path.Combine(parent,"qa-namek-dende-action-20261202","native-B4405299-4","native-dende-after-recorded-inputs.pcsave.json");
        var game=PcSession.LoadSave(content,File.ReadAllText(seed));game.State.TestAssisted=true;game.SetTextSpeed(2);
        // This older picture fixture omitted the real reserve Goku. Import only
        // his authenticated persistent record; no original graphics state enters
        // the native game. This is a declared component, not earned play.
        const int at=0x2800;var hero=PcFighter.Create(content.Data,source[at+1],0,source[at+2]);
        hero.RosterIdentity=0;hero.BodyFlags=source[at];hero.Hp=W(source,at+3);hero.Ki=W(source,at+5);hero.Bp=L(source,at+7);hero.MaxHp=W(source,at+10);hero.MaxKi=W(source,at+12);hero.Experience=L(source,at+15);
        game.State.StoredParty.RemoveAll(p=>(p.RosterIdentity??p.Curve)==0);game.State.StoredParty.Add(hero);
        game.State.Battle!.Enemies.Single().Hp=W(source,0xE03);game.State.Battle.Round=5;game.State.Battle.Events.Clear();game.State.Battle.EventCursor=0;
        typeof(PcSession).GetMethod("TryThirdFriezaArrival",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(game,null);
        game.State.FieldClockOffset=W(source,0x4F)-2-checked((int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(W(source,0x51)-game.State.Ticks));
        game=PcSession.Restore(content,game.Save());
        if(!game.NativeGokuReturnActive||game.State.Dialogue is not null)throw new InvalidDataException("New return did not own its narration.");
        var all=new List<object>();var exact=0;var futures=0;var guards=0;var failed=false;var start=game.Save();var gates=new HashSet<string>();
        var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni});
        void Save(string name)=>File.WriteAllText(Path.Combine(output,"goku-return-"+name+".pcsave.json"),game.Save());
        Save("entry");
        void Reject(Action<PcSave> edit)
        {
            var bad=JsonSerializer.Deserialize<PcSave>(start)!;edit(bad);
            try{PcSession.Restore(content,JsonSerializer.Serialize(bad));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Invalid Goku return state accepted.");
        }
        Reject(s=>s.Story!.ThirdFrieza!.Return!.Stage=7);Reject(s=>s.Story!.ThirdFrieza!.Return!.Frame=13);Reject(s=>s.Story!.ThirdFrieza!.Return!.Confirm=1);
        Reject(s=>s.Story!.ThirdFrieza!.Return!.Stage=1);Reject(s=>s.Story!.ThirdFrieza!.ArrivalFrame=0);Reject(s=>s.Story!.ThirdFrieza!.Return!.Power=new());
        var inputs=reports[fieldEnd].GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        for(var f=1630;f<=2810;f++)
        {
            if(!game.NativeGokuReturnActive)throw new InvalidDataException("Goku return finished before the original field was ready.");
            var owner=game.State.Story!.ThirdFrieza!.Return!;var b=Read(f,"wram");var expected=Read(f,"argb32");var saved=game.Save();var actual=PcEarlyStoryRenderer.Render(game);var count=0;
            if(game.Save()!=saved)throw new InvalidDataException("Goku return rendering changed its saved future.");
            for(var i=0;i<expected.Length;i+=4)if((expected[i]>>3)!=(actual[i+2]>>3)||(expected[i+1]>>3)!=(actual[i+1]>>3)||(expected[i+2]>>3)!=(actual[i]>>3))count++;
            var clock=unchecked((ushort)(game.FieldDrawClock+2))==W(b,0x4F);var counter=game.FrameCounter==W(b,0x51);
            if(count==0&&clock&&counter)exact++;else if(!failed){failed=true;File.WriteAllBytes(Path.Combine(output,"first-mismatch.rgba"),actual);Save("first-mismatch");}
            all.Add(new{SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter,owner.Stage,owner.Frame,owner.TotalFrames});
            if(resources!=JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni}))throw new InvalidDataException("Goku return rewrote resources before its field handoff.");
            var gate=game.GokuReturnNeedsConfirmation?(owner.Stage+":"+(owner.Caption?.Memory().ReadWord(0x723)??owner.Power!.Current.Memory[0x71B])):null;
            if(gate is not null&&gates.Add(gate))Save("gate-"+gates.Count);
            if(f is 1705 or 2026 or 2311 or 2366 or 2579 or 2810)File.WriteAllBytes(Path.Combine(output,$"frame{f:0000}.rgba"),actual);
            void Tick(PcSession g)
            {
                if((inputs[f]&128)!=0)g.ConfirmGokuReturn();if((inputs[f]&32768)!=0)g.CancelGokuReturn();g.TickMotionAudioRelease();g.TickStory();
            }
            var copy=f%64==0||gate is not null?PcSession.Restore(content,saved):null;if(copy is not null)Tick(copy);Tick(game);
            if(copy is not null){if(copy.Save()!=game.Save())throw new InvalidDataException("Goku return saved future diverged.");futures++;}
        }
        Save("field");
        var final=Read(2811,"wram");var player=game.State.Party.Single();
        var growth=player.Id==final[0xB01]&&player.Level==final[0xB02]&&player.Hp==W(final,0xB03)&&player.Ki==W(final,0xB05)&&player.Bp==L(final,0xB07)&&player.Experience==L(final,0xB0F)&&player.MaxHp==W(final,0xB0A)&&player.MaxKi==W(final,0xB0C);
        var complete=!game.NativeGokuReturnActive&&game.State.Story is null&&game.State.X==W(final,0x1A2)&&game.State.Y==W(final,0x1A4)&&game.State.LateFriezaField?.Opponent.Hp==W(final,0xE03)&&growth;
        var result=new{Passed=exact==1181&&complete,ComparedFrames=all.Count,ExactFrames=exact,ExcludedPixels=0,BothClocksMatch=all.All(v=>JsonSerializer.SerializeToElement(v).GetProperty("ClockMatch").GetBoolean()&&JsonSerializer.SerializeToElement(v).GetProperty("CounterMatch").GetBoolean()),SavedFutures=futures,MalformedGuards=guards,FinalStateMatches=complete,GrowthMatches=growth,SourceSnapshotsInjected=false,AssistedEntryAndStoredGokuComponent=true,EarnedCampaignClaim=false,Output=output,Rows=all};
        File.WriteAllText(Path.Combine(output,"comparison.json"),JsonSerializer.Serialize(result));Console.WriteLine($"Goku return: {exact}/{all.Count} pictures and clocks exact; field/growth {complete}; output {output}.");return result;
    }

    internal static object LongerWait(PcContent content,string directory,string entry)
    {
        var root=Path.GetFullPath(directory);var path=Path.Combine(root,"original-return-long-wait-source");
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(path,"report.json")));var r=doc.RootElement;
        if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("Invalid delayed source.");
        var rows=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());var inputs=r.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        var game=PcSession.LoadSave(content,File.ReadAllText(entry));var start=game.Save();var all=new List<object>();var exact=0;var futures=0;var f=50;
        var prefix=Path.Combine(root,"longer-native-"+content.Identity[..8]);var output=prefix;for(var n=2;Directory.Exists(output);n++)output=prefix+"-"+n;Directory.CreateDirectory(output);
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;int L(byte[] b,int at)=>W(b,at)|b[at+2]<<16;
        byte[] Read(int frame,string ext)
        {
            var bytes=File.ReadAllBytes(Path.Combine(path,$"frame{frame:0000}."+ext));var key=ext=="wram"?"wramSha256":"argbSha256";
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(rows[frame].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed delayed source sample.");return bytes;
        }
        while(game.NativeGokuReturnActive&&f<inputs.Length)
        {
            var expected=Read(f,"argb32");var b=Read(f,"wram");var actual=PcEarlyStoryRenderer.Render(game);var count=0;
            for(var i=0;i<expected.Length;i+=4)if((expected[i]>>3)!=(actual[i+2]>>3)||(expected[i+1]>>3)!=(actual[i+1]>>3)||(expected[i+2]>>3)!=(actual[i]>>3))count++;
            var clock=unchecked((ushort)(game.FieldDrawClock+2))==W(b,0x4F);var counter=game.FrameCounter==W(b,0x51);
            if(count==0&&clock&&counter)exact++;else if(all.Count==exact){File.WriteAllBytes(Path.Combine(output,"first.rgba"),actual);File.WriteAllText(Path.Combine(output,"first.pcsave.json"),game.Save());}
            var state=game.State.Story!.ThirdFrieza!.Return!;all.Add(new{SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter,state.Stage,state.Frame});
            void Tick(PcSession g){if((inputs[f]&128)!=0)g.ConfirmGokuReturn();if((inputs[f]&32768)!=0)g.CancelGokuReturn();g.TickMotionAudioRelease();g.TickStory();}
            var copy=f%97==0||game.GokuReturnNeedsConfirmation?PcSession.Restore(content,game.Save()):null;if(copy is not null)Tick(copy);Tick(game);
            if(copy is not null){if(copy.Save()!=game.Save())throw new InvalidDataException("Delayed saved future differs.");futures++;}f++;
        }
        var final=Read(f,"wram");var p=game.State.Party.Single();var complete=!game.NativeGokuReturnActive&&game.State.Story is null&&final[0x24]==0&&final[0x25]==0&&p.Level==final[0xB02]&&p.Hp==W(final,0xB03)&&p.Ki==W(final,0xB05)&&p.Bp==L(final,0xB07)&&p.Experience==L(final,0xB0F);
        var result=new{Passed=exact==all.Count&&complete,ComparedFrames=all.Count,ExactFrames=exact,FinalStateMatches=complete,SavedFutures=futures,SourceSnapshotsInjected=false,SourceHoldScheduleInjected=false,LongerWaits=new[]{65,49,51},Output=output,Rows=all};
        File.WriteAllText(Path.Combine(output,"comparison.json"),JsonSerializer.Serialize(result));Console.WriteLine($"Delayed Goku return: {exact}/{all.Count} pictures/clocks exact; field {complete}.");return result;
    }
    internal static object Controls(PcContent content,string entry)
    {
        var art=content.Data.LateGoku!.Return!.Captions;var data=new DbzLotss.RemakeCore.Content.Effects.EffectGraphicsData(art.Resources);var checks=0;var futures=0;var branches=0;var guards=0;
        void Check(bool value,string name){if(!value)throw new InvalidDataException(name);checks++;}
        foreach(byte speed in new byte[]{0,1,2,3,4})foreach(var useB in new[]{false,true})
        {
            foreach(var kind in new[]{0,1})
            {
                var page=PcGokuReturnCaption.Create(data,kind,speed,511,1024);var ticks=0;var confirms=0;var waited=false;
                while(!page.Complete)
                {
                    Check(++ticks<4096,"Bounded active caption");var confirm=(byte)0;var cancel=(byte)0;
                    if(page.NeedsConfirmation)
                    {
                        if(!waited){var steps=page.ActiveSteps;for(var n=0;n<257;n++)page.Tick(data,0,0);Check(page.NeedsConfirmation&&page.ActiveSteps==steps,"Caption keeps waiting beyond an animation timeout");waited=true;}
                        if(useB&&page.Memory().ReadByte(0x71B)==0x82){page.Tick(data,0,128);Check(page.NeedsConfirmation&&page.Memory().ReadByte(0x71B)==0x82,"B leaves an A-only page intact");}
                        if(useB&&page.Memory().ReadByte(0x71B)==0x83)cancel=128;else confirm=128;confirms++;
                    }
                    if(ticks%47==0||page.NeedsConfirmation)
                    {
                        var copy=JsonSerializer.Deserialize<PcGokuReturnCaption>(JsonSerializer.Serialize(page))!;copy.Tick(data,confirm,cancel);page.Tick(data,confirm,cancel);
                        Check(JsonSerializer.Serialize(copy)==JsonSerializer.Serialize(page),"Caption saved future");futures++;
                    }
                    else page.Tick(data,confirm,cancel);
                    page.Validate();
                }
                Check(confirms==(kind==0?1:3),"Every original field page has exactly one confirmation");
            }
            branches++;
        }
        var game=PcSession.LoadSave(content,File.ReadAllText(entry));var ui=(DbzLotss.RemakeCore.Content.Effects.IEffectGraphicsData)typeof(PcSession).GetMethod("BattleResultMessageData",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(game,null)!;
        foreach(byte speed in new byte[]{0,1,2,3,4})
        {
            var power=PcGokuReturnPower.Create(content.NativeBattleGraphics!,ui,content.Data.NativeBattleGraphics!.Sha256,
                DbzLotss.RemakeCore.Battle.BattleRecordSnapshot.FromRecord(game.State.Party.Single().ToRecord(content.Data)),speed,812,41692);
            for(var t=0;!power.NeedsConfirmation&&t<256;t++)power.Tick(content.NativeBattleGraphics!,ui,0,0);
            Check(power.NeedsConfirmation,"Power caption is interactive at every text speed");
            var before=power.Render(content.NativeBattleGraphics!,ui);var clock=power.Current.Memory[0x4F];
            for(var t=0;t<17;t++)power.Tick(content.NativeBattleGraphics!,ui,0,0);
            Check(power.NeedsConfirmation&&!before.SequenceEqual(power.Render(content.NativeBattleGraphics!,ui)),"Power background continues moving at its gate");
            foreach(var b in new[]{false,true})
            {
                var copy=JsonSerializer.Deserialize<PcGokuReturnPower>(JsonSerializer.Serialize(power))!;
                copy.Tick(content.NativeBattleGraphics!,ui,b?(byte)0:(byte)128,b?(byte)128:(byte)0);copy.Validate();Check(!copy.NeedsConfirmation,"A and B consume the power confirmation");futures++;
            }
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,FieldSpeedAndButtonBranches=branches,PowerSpeedBranches=5,MalformedGuards=guards,AssistedEntry=true,PlayerFilesReadOnly=true};
    }
}
