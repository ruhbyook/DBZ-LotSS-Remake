using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcSecondEndingChecks
{
    internal static string[] RunScrollRestore(PcContent content, string fixture)
        => VerifyScrollRestore(content, File.ReadAllText(fixture));

    private static string[] VerifyScrollRestore(PcContent content, string saved)
    {
        var game = PcSession.Restore(content, saved);
        var credits = game.ActiveEnding;
        if (credits is not { Phase: PcEndingPhase.SecondCredits, Second: { Counter: 639, ScrollY: 109 } })
            throw new InvalidDataException("Expected the retained second credits at counter 639.");

        while (credits.Second.Counter < 655)
            game.TickStory();

        var rejected = 0;
        void RejectScrollY(int value)
        {
            var state = JsonSerializer.Deserialize<PcSave>(game.Save())!;
            var ending = state.Story!.FinalFrieza?.Ending ?? state.Story.ThirdFrieza!.Ending!;
            ending.Second!.ScrollY = value;
            try
            {
                PcSession.Restore(content, JsonSerializer.Serialize(state));
            }
            catch (InvalidDataException error) when (error.Message == "Invalid second-ending choreography.")
            {
                rejected++;
                return;
            }
            throw new InvalidOperationException($"Unexpectedly accepted ScrollY {value} at counter {ending.Second.Counter}.");
        }

        RejectScrollY(110);
        var futures = 0;
        for (var counter = 656; counter <= 704; counter++)
        {
            var restored = PcSession.Restore(content, game.Save());
            game.TickStory();
            restored.TickStory();
            var expectedY = counter == 704 ? 108 : (counter & 1) == 0 ? 110 : 109;
            var second = game.ActiveEnding!.Second!;
            var snapshot = game.Save();
            if (second.Counter != counter || second.ScrollY != expectedY || restored.Save() != snapshot)
                throw new InvalidOperationException($"Second credits diverged at counter {counter}.");
            try
            {
                if (PcSession.Restore(content, snapshot).Save() != snapshot)
                    throw new InvalidOperationException($"Second credits save changed at counter {counter}.");
            }
            catch (InvalidDataException error)
            {
                throw new InvalidOperationException($"A live second credits save at counter {counter}, ScrollY {second.ScrollY}, could not be restored.", error);
            }
            futures++;
            if (counter == 656) RejectScrollY(111);
            if (counter is 657 or 704) RejectScrollY(110);
        }
        return [$"Second credits departure passed {futures} saved futures and {rejected} invalid scroll refusals."];
    }

    internal static string[] Run(PcContent content,string output)
    {
        void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
        var futures=0;var ticks=0;var guards=0;var poses=0;var images=0;
        void Step(PcSession game,Action<PcSession> action){var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Second ending canonical restore");action(game);action(copy);Check(copy.Save()==game.Save(),"Second ending exact saved future");_=PcSession.Restore(content,game.Save());futures++;}
        void Reject(PcSession game,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid second ending save accepted");}
        var stars=new PcSecondEndingState{Counter=0x400,StarX=Enumerable.Repeat((byte)255,16).ToArray(),StarY=Enumerable.Repeat((byte)20,16).ToArray()};var calls=0;PcSecondEndingRules.AdvanceStars(stars,()=>{calls++;return 99;});
        Check(stars.StarX.SequenceEqual(Enumerable.Range(0,16).Select(i=>(byte)new[]{255,0,0,1}[i%4]))&&stars.StarY.SequenceEqual(Enumerable.Range(0,16).Select(i=>(byte)(i%4==0?20:99)))&&calls==12,"Original A898 four speed groups and carry-only random Y");
        var before=File.ReadAllText(PcCapturePaths.State(content,output,"ending-optional-victory"));var play=PcSession.Restore(content,before);var ending=play.State.Story!.FinalFrieza!.Ending!;
        Check(ending is{Phase:PcEndingPhase.SecondEndingRequest,Mask:129,Second:null,OptionalOpponent.Hp:0}&&play.StoryNeedsTicks,"Existing actual optional victory now resumes second ending");
        var resources=JsonSerializer.Serialize(new{play.State.Party,play.State.StoredParty,play.State.Inventory,play.State.Hand,play.State.Zeni});
        Step(play,s=>s.TickStory());ending=play.State.Story!.FinalFrieza!.Ending!;Check(ending.Second is{Counter:128,ShipPose:0,ShipY:96,ScrollY:109},"Original B340 second ending initialization");
        Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second=null);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.Counter=127);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.Counter=2927);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.ShipPose=3);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.ShipY=-5);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.ScrollX=1);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.ScrollY=110);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.OptionalOpponent=null);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Mask=1);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Phase=PcEndingPhase.FirstCredits);
        // Source counter/pose/Y/scrollX/scrollY retained in original1850 checkpoints.
        var expected=new[]{(128,0,96,0,109),(383,0,96,0,109),(639,4,96,0,109),(895,8,-4,0,-28),(1150,8,96,-286,-12),(1406,8,96,-798,-12),(1662,8,96,-1310,-12),(1914,8,7,0,-3),(2170,4,96,0,109),(2426,4,96,0,109),(2682,0,96,0,109),(2927,0,96,0,109)};
        foreach(var p in expected)
        {
            while(play.State.Story!.FinalFrieza!.Ending!.Second!.Counter<p.Item1){var count=Math.Min(16,p.Item1-play.State.Story!.FinalFrieza!.Ending!.Second!.Counter);Step(play,s=>{for(var i=0;i<count;i++)s.TickStory();});ticks+=count;}
            var s=play.State.Story!.FinalFrieza!.Ending!.Second!;Check((s.Counter,s.ShipPose,s.ShipY,s.ScrollX,s.ScrollY)==p,$"Retained original second-ending pose at{p.Item1}: {JsonSerializer.Serialize(s)}");poses++;
            if(p.Item1==639)VerifyScrollRestore(content,play.Save());
            var pixels=PcEarlyStoryRenderer.Render(play);Check(pixels.Length==256*224*4&&Enumerable.Range(0,256*224).All(i=>pixels[i*4+3]==255),"Second ending complete PC raster");File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"second-{p.Item1}.rgba"),pixels);File.WriteAllText(PcCapturePaths.State(content,output,$"second-{p.Item1}"),play.Save());images++;
        }
        Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.StarX=[]);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.StarY=null!);
        Check(play.State.Story!.FinalFrieza!.Ending is{Phase:PcEndingPhase.EndReveal,Counter:0,Second.Counter:2927}&&play.State.StoryFlags.Contains("campaign:second-ending"),"Source B6F branches to shared END reveal");
        for(var i=0;i<PcEndingRules.RevealTicks;i++){Step(play,s=>s.TickStory());ticks++;}
        Check(play.State.Story!.FinalFrieza!.Ending is{Phase:PcEndingPhase.EndCard,Counter:160,Mask:129,OptionalOpponent.Hp:0}&&!play.StoryNeedsTicks&&play.State.Battle is null,"Optional win reaches stable second END with frozen original mask");
        Check(JsonSerializer.Serialize(new{play.State.Party,play.State.StoredParty,play.State.Inventory,play.State.Hand,play.State.Zeni})==resources,"Second ending preserves actual injured party,stored records,XP,items,cards and Zeni");
        Check(PcEarlyStoryRenderer.Render(play).SequenceEqual(content.Pixels(content.Data.Ending.EndCard)),"Second terminal shares exact original END artwork");File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"second-end.rgba"),PcEarlyStoryRenderer.Render(play));File.WriteAllText(PcCapturePaths.State(content,output,"second-end"),play.Save());
        Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Second!.Counter--);Reject(play,s=>s.Story!.FinalFrieza!.Ending!.Counter--);
        return [$"Independent second ending: {poses} retained original motion states,{ticks} native ticks,{images} rendered checkpoints,{guards} malformed guards and{futures} exact saved futures pass.","Actual assisted optional victory now owns second-ending ship departure,space flight,landing,typed epilogue and shared stable END with unchanged resources/frozen mask. This is inherited assisted component evidence (the successful fixture may use a small foe);normal-strength optional victory,whole campaign,exact color/star/global timing/audio/input/RNG and full PC acceptance remain unfinished. No source CPU/core executes."];
    }
}
