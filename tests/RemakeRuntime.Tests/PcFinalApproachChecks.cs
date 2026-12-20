using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcFinalApproachChecks
{
    private static PcSession Entry(PcContent c,string root)
    {
        var parent=Path.GetDirectoryName(Path.GetFullPath(root))!;
        var old=Path.Combine(parent,"qa-namek-goku-return-20261202","native-return-B84C203B","goku-return-field.pcsave.json");
        var g=PcSession.LoadSave(c,File.ReadAllText(old));g.State.X=2180;g.State.Y=2720;g.State.Facing=3;g.State.TestAssisted=true;g.Move(0,0);
        if(!g.NativeFinalApproachActive)throw new InvalidDataException("Final landing block did not request its native entrance.");
        var b=File.ReadAllBytes(Path.Combine(root,"intro-lead-full-source","frame0083.wram"));
        g.State.FieldClockOffset=checked((int)(W(b,0x4F)-2-g.State.Ticks));g.State.FrameCounterOffset=unchecked((ushort)(W(b,0x51)-g.State.Ticks));return g;
    }
    private static int W(byte[] b,int at)=>b[at]|b[at+1]<<8;
    internal static object Physical(PcContent c,string root)
    {
        root=Path.GetFullPath(root);var output=Path.Combine(root,"native-final-"+c.Identity[..8]);var prefix=output;for(var n=2;Directory.Exists(output);n++)output=prefix+"-"+n;Directory.CreateDirectory(output);
        var game=Entry(c,root);var entry=game.Save();var checks=0;var guards=0;var futures=0;var exact=0;var all=new List<object>();var gates=new HashSet<string>();
        void Check(bool v,string why){checks++;if(!v)throw new InvalidDataException(why);}
        void Save(string name)=>File.WriteAllText(Path.Combine(output,name+".pcsave.json"),game.Save());Save("entry");
        string Resources()=>JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom,game.State.LateFriezaField});var resources=Resources();
        foreach(Action<PcSave> edit in new Action<PcSave>[] {s=>s.Story!.FinalFrieza!.Approach!.Stage=3,s=>s.Story!.FinalFrieza!.Approach!.Frame=308,s=>s.Story!.FinalFrieza!.Approach!.Confirm=1,s=>s.Story!.FinalFrieza!.IntroFrame=0,s=>s.Story!.FinalFrieza!.Approach!.Caption=new(),s=>s.Story!.FinalFrieza!.Approach!.TotalFrames=-1})
        {
            var bad=JsonSerializer.Deserialize<PcSave>(entry)!;edit(bad);try{PcSession.Restore(c,JsonSerializer.Serialize(bad));}catch(InvalidDataException){guards++;continue;}throw new InvalidDataException("Malformed final approach was accepted.");
        }
        foreach(var (dir,start,end) in new[]{("intro-lead-full-source",83,504),("intro-wait-full-source",1,300),("intro-pages-full-source",1,274)})
        {
            using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,dir,"report.json")));var r=report.RootElement;Check(r.GetProperty("passed").GetBoolean(),"Failed original entrance capture");
            var rows=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());var inputs=r.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            byte[] Read(int frame,string extension)
            {
                var b=File.ReadAllBytes(Path.Combine(root,dir,$"frame{frame:0000}."+extension));var key=extension=="wram"?"wramSha256":"argbSha256";
                Check(Convert.ToHexString(SHA256.HashData(b)).Equals(rows[frame].GetProperty(key).GetString(),StringComparison.OrdinalIgnoreCase),"Changed original entrance sample");return b;
            }
            for(var f=start;f<=end;f++)
            {
                Check(game.NativeFinalApproachActive,"Final entrance ended before the original loading boundary");var owner=game.State.Story!.FinalFrieza!.Approach!;var saved=game.Save();var expected=Read(f,"argb32");var b=Read(f,"wram");var actual=PcEarlyStoryRenderer.Render(game);var count=0;
                Check(saved==game.Save(),"Drawing mutated the native entrance");Check(resources==Resources(),"Entrance changed party, stock, cards or random state");
                for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(actual[at+2]>>3)||(expected[at+1]>>3)!=(actual[at+1]>>3)||(expected[at+2]>>3)!=(actual[at]>>3))count++;
                var clock=unchecked((ushort)(game.FieldDrawClock+2))==W(b,0x4F);var counter=game.FrameCounter==W(b,0x51);
                if(count==0&&clock&&counter)exact++;else if(all.Count==exact){File.WriteAllBytes(Path.Combine(output,"first.rgba"),actual);Save("first-mismatch");}
                all.Add(new{Source=dir,SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter,owner.Stage,owner.Frame});
                if(game.FinalApproachNeedsConfirmation){var m=owner.Caption!.Memory();if(gates.Add($"{m.ReadWord(0x723)}:{m.ReadByte(0x71B)}:{m.ReadWord(0x72A)}"))Save("gate-"+gates.Count);}
                if(dir=="intro-lead-full-source"&&f==148)Save("zoom");if(dir=="intro-pages-full-source"&&f==210)Save("fade");
                var pad=dir=="intro-wait-full-source"&&f==300?128:inputs.Length>f?inputs[f]:0;
                void Tick(PcSession g){if((pad&128)!=0)g.ConfirmFinalApproach();if((pad&32768)!=0)g.CancelFinalApproach();g.TickMotionAudioRelease();g.TickStory();}
                var copy=all.Count%64==0||game.FinalApproachNeedsConfirmation?PcSession.Restore(c,saved):null;if(copy is not null)Tick(copy);Tick(game);
                if(copy is not null){Check(copy.Save()==game.Save(),"Final entrance saved future diverged");futures++;}
            }
        }
        Save("battle");var battle=game.State.Battle;var connected=game.State.Phase==PcPhase.Battle&&battle is{Encounter:86,Round:3,Enemies.Count:1}&&battle.Enemies[0].Id==56&&battle.Enemies[0].Hp==game.State.LateFriezaField!.Opponent.Hp&&game.State.Party.Count==game.State.LateFriezaField.ReadyOrder.Length+1;
        Check(connected,"Final introduction did not restore the waiting party and original opponent");
        for(var n=0;game.FinalPlanningActive&&n<54;n++)game.TickFinalPlanning();
        var orders=game.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,game.BattleOrderTargets(p,i,0).First())).ToArray();game.CommitRound(orders);var events=game.State.Battle!.Events.Count;Check(events>0,"Following final battle produced no round");
        var result=new{Passed=exact==996&&connected&&gates.Count==5,Checks=checks,ComparedFrames=all.Count,ExactFrames=exact,FullRgb555=true,ExcludedPixels=0,SavedFutures=futures,MalformedGuards=guards,ConfirmationGates=gates.Count,ConnectedRoundEvents=events,SourceSnapshotsInjected=false,SourceHoldScheduleInjected=false,Assistance="Retained component party/resources, contact position/facing and entry clocks; no earned campaign claim.",Output=output,Rows=all};
        File.WriteAllText(Path.Combine(output,"comparison.json"),JsonSerializer.Serialize(result));Console.WriteLine($"Final entrance {exact}/996 pictures/clocks exact; {gates.Count} gates; output {output}");return result;
    }
    internal static object Delayed(PcContent c,string root)
    {
        root=Path.GetFullPath(root);var source=Path.Combine(root,"intro-delayed-full-source");var game=Entry(c,root);
        for(var n=0;n<721;n++)game.TickStory();
        if(!game.FinalApproachNeedsConfirmation)throw new InvalidDataException("Expected held Dad caption before delayed source input");
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var r=report.RootElement;var inputs=r.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        var rows=r.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());var all=new List<object>();var exact=0;var futures=0;
        for(var f=1;f<=439;f++)
        {
            var pad=inputs[f-1];if((pad&128)!=0)game.ConfirmFinalApproach();if((pad&32768)!=0)game.CancelFinalApproach();
            var saved=game.Save();var copy=f%64==0||game.FinalApproachNeedsConfirmation?PcSession.Restore(c,saved):null;copy?.TickStory();game.TickStory();
            if(copy is not null){if(copy.Save()!=game.Save())throw new InvalidDataException("Delayed final entrance saved future differs");futures++;}
            if(!game.NativeFinalApproachActive)throw new InvalidDataException("Delayed final entrance completed too early");
            var expected=File.ReadAllBytes(Path.Combine(source,$"frame{f:0000}.argb32"));var b=File.ReadAllBytes(Path.Combine(source,$"frame{f:0000}.wram"));
            if(!Convert.ToHexString(SHA256.HashData(expected)).Equals(rows[f].GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase)||!Convert.ToHexString(SHA256.HashData(b)).Equals(rows[f].GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed delayed source sample");
            var picture=PcEarlyStoryRenderer.Render(game);var count=0;for(var at=0;at<expected.Length;at+=4)if((expected[at]>>3)!=(picture[at+2]>>3)||(expected[at+1]>>3)!=(picture[at+1]>>3)||(expected[at+2]>>3)!=(picture[at]>>3))count++;
            var clock=unchecked((ushort)(game.FieldDrawClock+2))==W(b,0x4F);var counter=game.FrameCounter==W(b,0x51);if(count==0&&clock&&counter)exact++;
            all.Add(new{SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter});
        }
        game.TickStory();var battle=game.State.Battle?.Encounter==86;var result=new{Passed=exact==439&&battle,ComparedFrames=439,ExactFrames=exact,FullRgb555=true,ExcludedPixels=0,SavedFutures=futures,ExtraReadingTicks=new[]{65,49,51},BattleBoundaryMatches=battle,Rows=all};
        Console.WriteLine($"Delayed final entrance {exact}/439 pictures/clocks exact; battle {battle}");return result;
    }
    internal static object Controls(PcContent c,string root)
    {
        var checks=0;var futures=0;var branches=0;var art=c.Data.FinalApproach!;var data=new EffectGraphicsData(art.Resources);
        void Check(bool v,string why){checks++;if(!v)throw new InvalidDataException(why);}
        foreach(byte speed in new byte[]{0,1,2,3,4})foreach(var useB in new[]{false,true})
        {
            var page=PcFinalApproachCaption.Create(data,speed,511,65000);var gates=0;var ticks=0;var held=0;
            while(!page.Complete)
            {
                Check(++ticks<4096,"Bounded final caption active work");byte a=0,b=0;
                if(page.NeedsConfirmation)
                {
                    gates++;var phase=page.Memory().ReadByte(0x71B);
                    for(var n=0;n<65;n++){page.Tick(data,0,0);held++;}Check(page.NeedsConfirmation&&page.Memory().ReadByte(0x71B)==phase,"Final caption failed to wait for input");
                    if(useB&&phase==0x82){page.Tick(data,0,128);Check(page.NeedsConfirmation&&page.Memory().ReadByte(0x71B)==0x82,"Cancel advanced the A-only page");}
                    if(useB&&phase==0x83)b=128;else a=128;
                }
                var save=JsonSerializer.Serialize(page);var copy=JsonSerializer.Deserialize<PcFinalApproachCaption>(save)!;copy.Tick(data,a,b);page.Tick(data,a,b);page.Validate();Check(JsonSerializer.Serialize(copy)==JsonSerializer.Serialize(page),"Final caption saved future differs");futures++;
            }
            Check(gates==5,"Final script must retain its five actual gates");branches++;
        }
        var g=Entry(c,root);var legacy=JsonSerializer.Deserialize<PcSave>(g.Save())!;legacy.Story!.FinalFrieza!.Approach=null;legacy.Story.FinalFrieza.IntroFrame=43;g=PcSession.Restore(c,JsonSerializer.Serialize(legacy));
        Check(g.FinalFriezaIntroActive&&!g.NativeFinalApproachActive,"Legacy zoom must retain its own remaining cursor");
        while(g.FinalFriezaIntroActive)g.TickStory();for(var n=0;n<16;n++)g.TickStory();var pages=0;
        while(g.State.Dialogue is not null){for(var n=0;g.DialogueTextRevealing&&n<4096;n++)g.TickDialogueText();g.AdvanceDialogue();pages++;}
        Check(pages==5&&g.State.Battle?.Encounter==86,"Legacy remaining introduction must still reach the final battle");
        return new{Passed=true,Checks=checks,CaptionBranches=branches,SavedFutures=futures,LegacyMidCameraContinuation=true,AllTextSpeeds=true,RuntimeSourceSnapshots=false};
    }
}
