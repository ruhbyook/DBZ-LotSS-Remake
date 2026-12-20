using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcCopyFriezaRevealChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var guards=0;var images=0;var receipts=0;var pages=0;var replacements=0;var routes=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Cave reveal canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Cave reveal exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed cave reveal accepted");}
        foreach(var stage in new[]{"frieza-out","puff-in","puff-out"})for(var f=0;f<15;f++)for(var p=0;p<2;p++)
        {
            var expected=PcNamekFairyReference.Fade(rom,stage.EndsWith("out",StringComparison.Ordinal),f,p,stage=="frieza-out"?29:7,stage=="frieza-out"?28:7);
            Check(content.Pixels(PcCopyFriezaArtIds.Field(stage,f,p)).SequenceEqual(expected),"Field illusion pixels match independent original actor fade");images++;
        }
        foreach(var outward in new[]{false,true})for(var f=0;f<15;f++)
        {var expected=PcCopyFriezaArtReference.Battle(rom,outward,f,sourceFade:true);Check(content.Pixels(PcCopyFriezaArtIds.Battle(outward?"frieza-out":"imite-in",f)).SequenceEqual(expected.Pixels),"Battle reveal pixels match actual source first800-byte transfer/fade");images++;}
        Check(content.Data.Map(17).Npcs.Where(n=>n.Id is >=85 and <=90).All(n=>n.Image==PcCopyFriezaArtIds.Ball),"Cave balls use original initial pose2,not generic person pose0");
        Check(content.Pixels(PcCopyFriezaArtIds.Ball).SequenceEqual(PcCopyFriezaArtReference.Field(rom,"ball-full",0,2).Pixels),"Original Dragon Ball layout andpalette");images++;
        Check(content.Data.Maps.SelectMany(m=>m.Npcs).Count(n=>n.Image==PcCopyFriezaArtIds.Ball)==8,"All eight original special-pose Dragon Ball NPCs use correct art,including earlier map10/map11 pickups");
        Check(PcCopyFriezaArtReference.Field(rom,"ball-full",0,2,objects:11).Pixels.SequenceEqual(content.Pixels(PcCopyFriezaArtIds.Ball)),"Earlier Namek field group11 uses the same shared original ball art");
        var source=new OriginalEffectData(rom);var native=Convert.FromHexString("AD6916297F20008057C262C2A9818D6916A9608D4D166BCE4D1610079C4D169C69166BC220AD841138E906008D8411E2206B");
        for(var i=0;i<native.Length;i++)Check(source.ReadByte(0x03C24B+i)==native[i],"Original native2C96-step upward6-pixel loop,not a single6-pixel nudge");
        foreach(var variant in new[]{"round1","round5","timed","krillin","dead-krillin","full-bag","near-full"})
        {
            var origin=variant is "round1" or "round5" or "timed"?variant:"round1";
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"copy-frieza-{origin}-reveal-request")));
            if(variant is "krillin" or "dead-krillin"){var k=PcFighter.Create(content.Data,2,3,20);if(variant=="dead-krillin")k.Hp=0;g.State.Party.Add(k);}
            if(variant is "full-bag" or "near-full")g.State.Inventory=Enumerable.Range(0,variant=="full-bag"?23:22).Select(_=>new PcInventoryItem(0,128)).Prepend(new(33,0x25)).ToList();
            var expectedRise=g.State.Story!.CopyFrieza!.RevealCadence==2?0:576;
            var n=g.State.Story!.CopyFrieza!;var goku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var stats=Json(g.State.Party.Where(p=>p.Hp>0).Select(p=>new{p.Curve,p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience,p.Level}));var zeni=g.State.Zeni;var rng=(g.State.AttackRandom,g.State.DefenseRandom);var hand=Json(g.State.Hand);var gravity=Json(g.State.StoredGravityWins!);var baseline=g.State.Inventory.Select(i=>i.Id).ToArray();
            var rendered=new HashSet<PcCopyFriezaPhase>();var guarded=new HashSet<PcCopyFriezaPhase>();var visible=false;var krillinLine=false;var received=new List<int>();var ticks=0;var rises=0;var lastRise=0;
            while(g.State.Story is not null)
            {
                Check(++ticks<750,"Cave reveal/gifts eventuallyrelease field control");n=g.State.Story!.CopyFrieza!;
                if(variant is "round1" or "timed"&&rendered.Add(n.Phase))
                {
                    var raster=PcFieldRenderer.Render(g);Check(raster.Length==256*224*4,"Native cave phase renders");
                    File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"cave-{variant}-{n.Phase}.rgba"),raster);
                    if(g.CopyFriezaBattleReveal)
                    {
                        var before=g.Save();var changed=PcSession.Restore(content,before);changed.State.Party[0].Hp--;
                        Check(!raster.SequenceEqual(PcFieldRenderer.Render(changed)),"Timed reveal renders current party HP through the shared original interface");
                        Check(g.Save()==before,"Timed reveal projection does not mutate live saved state");
                    }
                }
                if(variant=="round1"&&guarded.Add(n.Phase))
                {
                    Reject(g,s=>s.Story!.CopyFrieza!.Timer=-1);Reject(g,s=>s.Story!.CopyFrieza!.Timer=999);Reject(g,s=>s.Story!.CopyFrieza!.RisePixels++);
                    if(n.Phase<PcCopyFriezaPhase.Dialogue)Reject(g,s=>s.Story!.CopyFrieza!.KrillinPresent=true);
                    if(n.Phase==PcCopyFriezaPhase.Dialogue)Reject(g,s=>s.StoryFlags.Remove("quest:26"));
                    if(n.Phase==PcCopyFriezaPhase.Receipt){Reject(g,s=>s.Dialogue!.SourceValue=33);Reject(g,s=>s.Dialogue!.Money=1);Reject(g,s=>s.Dialogue!.GiftAttributes=36);}
                }
                if(n.Phase==PcCopyFriezaPhase.Rise)
                {if(n.RisePixels!=lastRise){Check(n.RisePixels-lastRise==6,"Every source upward step is6pixels");rises++;lastRise=n.RisePixels;}}
                if(n.Phase==PcCopyFriezaPhase.Dialogue)
                {
                    Check(n.RisePixels==expectedRise&&g.QuestFlag(26)&&g.QuestFlag(10),"Dialogue waits for all96 source rise steps and flags");
                    Check(g.VisibleNpcs.Count==7,"Loaded NPCs remain visible afterflag10 until native2D cleanup");visible=true;
                    Check(g.State.Dialogue!.Script==(variant=="krillin"?310:241),"Ready curve3 selects original conditional dialogue");
                    if(g.CurrentDialoguePage?.Text.Contains("copy",StringComparison.OrdinalIgnoreCase)==true)krillinLine=true;
                }
                if(g.State.Dialogue is not null)
                {
                    if(g.State.Dialogue.PendingGift is{} pending)
                    {
                        var old=g.Save();var protectedSlot=g.State.Inventory.FindIndex(i=>i.Id==33);try{g.ReplaceForGift(protectedSlot);throw new Exception("Protected Dragon Ball discarded");}catch(ArgumentException){Check(g.Save()==old,"Protected replacement rejection is atomic");}
                        var slot=g.State.Inventory.FindIndex(PcSession.CanDiscard);Check(slot>=0,"Full bag fixture has a valid replacement");Step(g,x=>x.ReplaceForGift(slot));replacements++;
                        Check(g.State.Inventory.Any(i=>i.Id==pending&&i.Attributes==0x25),"Pending gift resumes with exact source attributes");
                    }
                    else
                    {
                        if(n.Phase==PcCopyFriezaPhase.Receipt){Check(g.CurrentDialoguePage!.Text.Contains((n.NextBall-32).ToString()),"Receipt shows correct two-through-seven number");received.Add(n.NextBall);receipts++;}
                        Step(g,x=>x.AdvanceDialogue());pages++;
                    }
                }
                else Step(g,x=>x.TickStory());
                Check(Json(g.State.StoredParty.Single(p=>p.Curve==0))==goku&&g.State.Zeni==zeni&&rng==(g.State.AttackRandom,g.State.DefenseRandom)&&hand==Json(g.State.Hand)&&gravity==Json(g.State.StoredGravityWins!),"Cave doesnot overwrite Goku or spend/redraw/reset resources");
            }
            Check(received.SequenceEqual(Enumerable.Range(34,6))&&visible&&lastRise==expectedRise&&rises==expectedRise/6,"All six receipts complete once; only the timed/legacy branch has upward steps");
            Check(krillinLine==(variant=="krillin")&&g.QuestFlag(24)==(variant=="krillin"),"Krillin line/presence flag includes ready actors,excludes dead records");
            Check(g.VisibleNpcs.Count==0&&g.State.Phase==PcPhase.Field&&g.State.PendingFieldScript is null&&g.State.Map==17&&g.State.Dialogue is null,"Native2D clears loaded cave NPCs and releases ordinary controls");
            Check(g.State.Inventory.Where(i=>i.Id is >=34 and <=39).Select(i=>i.Id).SequenceEqual(Enumerable.Range(34,6))&&g.State.Inventory.Where(i=>i.Id is >=34 and <=39).All(i=>i.Attributes==0x25),"Exact six Dragon Balls,attributes andorder");
            Check(Json(g.State.Party.Select(p=>new{p.Curve,p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience,p.Level}))==stats,"Field reconstruction preserves actual living-party resources andXP");
            Check(g.State.Inventory.Count(i=>i.Id==33)==baseline.Count(i=>i==33),"Ginyu one-star ball is never awarded again");
            File.WriteAllText(PcCapturePaths.State(content,output,$"copy-frieza-{variant}-field"),g.Save());routes++;
            var repeat=PcSession.Restore(content,g.Save());var repeatItems=Json(repeat.State.Inventory);var repeatXp=Json(repeat.State.Party.Select(p=>p.Experience));
            for(var i=0;i<24;i++)Step(repeat,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
            Check(repeat.State.Story is null&&repeat.State.PendingFieldScript is null&&Json(repeat.State.Inventory)==repeatItems&&Json(repeat.State.Party.Select(p=>p.Experience))==repeatXp,"Cleared cave recontact cannot repeat encounter,XP orgifts");

            if(variant=="round1")
            {
                // Ordinary flight exits the cave;encounters are explicitly
                // suppressed in this component. Source script34 is retained.
                Step(g,x=>Check(x.ToggleFlight(),"Post-cave flight begins"));
                while(g.State.Y>32){g.State.EncounterDelay=59;Check(g.Move(0,-1,true),"North cave flight continues");}
                while(g.State.X<384){g.State.EncounterDelay=59;Check(g.Move(1,0,true),"Cave exit alignment continues");}
                Step(g,x=>Check(x.ToggleFlight(),"Exit landing succeeds"));for(var i=0;i<24&&g.State.Map==17;i++)Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
                Check(g.State.Map==16&&g.State.PendingFieldScript==52&&g.State.Story is null,"Actual cave exit retains original outside summoning request34,never silently skips it");File.WriteAllText(PcCapturePaths.State(content,output,"porunga-outside-request"),g.Save());
            }
        }
        return [$"Independent cave reveal:{routes} saved outcome/roster/full-bag routes,{images} original fade rasters,{receipts} correctly numbered receipts,{replacements} full-bag replacements,{pages} page confirmations,{guards} malformed guards and{futures} canonical saved futures pass. Both reveal branches,96 upward6-pixel steps,conditional Krillin line,six balls,native2D andordinary exit-to-script34 request are connected.","Assisted ancestors,constructed rosters/bags andencounter-suppressed exit are components,not earned whole-campaign acceptance. The timed reveal uses current party data in the existing PC battle layout;full original battle/choreography/audio/frame cadence remains unfinished. Outside summoning owner,Frieza/finale/endings,script31,other combat/roster/PC acceptance andall53 full requirements remain open. No package or player-file/window/audio changes."];
    }

    internal static object CompareTimedPictures(PcContent content,string manifestPath)
    {
        using var manifest=JsonDocument.Parse(File.ReadAllText(manifestPath));var input=manifest.RootElement;
        string PathValue(string name)=>input.GetProperty(name).GetString()!;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void SameHash(byte[] bytes,string expected,string why)
        {if(!Hash(bytes).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(why);}
        var directory=PathValue("SourceDirectory");var reportBytes=File.ReadAllBytes(Path.Combine(directory,"report.json"));
        SameHash(reportBytes,PathValue("SourceReportSha256"),"Original reveal report changed");
        using var report=JsonDocument.Parse(reportBytes);
        if(!report.RootElement.GetProperty("passed").GetBoolean())throw new InvalidDataException("Original capture did not pass");
        var rows=report.RootElement.GetProperty("rows").EnumerateArray().ToDictionary(x=>x.GetProperty("frame").GetInt32());
        var fixture=File.ReadAllBytes(PathValue("NativeFixture"));SameHash(fixture,PathValue("NativeFixtureSha256"),"Reveal fixture changed");
        var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(fixture));
        var fast=input.TryGetProperty("FastVictory",out var fastInput)&&fastInput.GetBoolean();
        if(fast?g.State.Story?.CopyFrieza is not{Phase:PcCopyFriezaPhase.FastWait,Timer:33,RevealCadence:2,TimedExit:false,ExitCaption:null}
            :g.State.Story?.CopyFrieza is not{Phase:PcCopyFriezaPhase.RevealRequest,RevealCadence:1,RevealHandCount:3})
            throw new InvalidDataException("Expected source-initialized cave reveal boundary");
        // The source field reload clears transient battle state and normalizes
        // item attributes. Earned stats, cards, carried items and RNG stay intact.
        string Resources()=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience}),g.State.StoredParty,g.State.Hand,Items=g.State.Inventory.Select(i=>i.Id),g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        var initial=g.Save();var resources=Resources();
        var start=input.GetProperty("StartFrame").GetInt32();var count=input.GetProperty("FrameCount").GetInt32();
        if(!(fast?start==1863&&count==476:(start==2482&&count==154)||(start==569&&count==504)))throw new InvalidDataException("Wrong original reveal comparison boundary");
        var pictures=0;var futures=0;long pixels=0;
        for(var frame=0;frame<count;frame++)
        {
            var originalFrame=start+frame;var row=rows[originalFrame];
            var source=File.ReadAllBytes(Path.Combine(directory,$"frame{originalFrame:0000}.argb32"));
            var wram=File.ReadAllBytes(Path.Combine(directory,$"frame{originalFrame:0000}.wram"));
            SameHash(source,row.GetProperty("argbSha256").GetString()!,"Original reveal picture changed");
            SameHash(wram,row.GetProperty("wramSha256").GetString()!,"Original reveal records changed");
            if(source.Length!=256*239*4||wram.Length!=0x20000)throw new InvalidDataException("Truncated original reveal files");
            var saved=g.Save();var resumed=PcSession.Restore(content,saved);var native=PcFieldRenderer.Render(g,256,239);
            if(g.Save()!=saved||!native.SequenceEqual(PcFieldRenderer.Render(resumed,256,239)))
                throw new InvalidDataException("Reveal drawing mutates state or changes on reload");
            for(var p=0;p<native.Length;p+=4)for(var channel=0;channel<3;channel++)
                if((native[p+channel]>>3)!=(source[p+2-channel]>>3))
                    throw new InvalidDataException($"Original timed reveal pixel mismatch at{originalFrame}/{p/4}/{channel}");
            pictures++;pixels+=256*239;
            g.TickStory();resumed.TickStory();if(g.Save()!=resumed.Save())throw new InvalidDataException("Reveal saved future differs");futures++;
        }
        var boundary=count==154?g.State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.Reload,Timer:0}
            :g.State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.Dialogue};
        if(!boundary)throw new InvalidDataException("Reveal misses its original boundary");
        if(resources!=Resources())throw new InvalidDataException("Reveal changes earned resources");
        var guards=0;
        foreach(var variant in new[]{-1,3})
        {
            var state=JsonSerializer.Deserialize<PcSave>(initial)!;state.Story!.CopyFrieza!.RevealCadence=variant;Refuse(state);guards++;
        }
        foreach(var variant in new[]{-1,6})
        {
            var state=JsonSerializer.Deserialize<PcSave>(initial)!;state.Story!.CopyFrieza!.RevealHandCount=variant;Refuse(state);guards++;
        }
        void Refuse(PcSave state){try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){return;}throw new InvalidDataException("Malformed reveal metadata accepted");}
        var legacy=JsonSerializer.Deserialize<PcSave>(initial)!;legacy.Story!.CopyFrieza!.RevealCadence=0;legacy.Story.CopyFrieza.RevealHandCount=null;
        if(fast){legacy.Story.CopyFrieza.Phase=PcCopyFriezaPhase.RevealRequest;legacy.Story.CopyFrieza.Timer=0;}
        var old=PcSession.Restore(content,JsonSerializer.Serialize(legacy));var legacyFrames=0;
        while(fast?old.State.Story?.CopyFrieza?.Phase!=PcCopyFriezaPhase.Dialogue:old.CopyFriezaBattleReveal)
        {
            if(legacyFrames++>600)throw new InvalidDataException("Legacy reveal became unbounded");
            var copy=PcSession.Restore(content,old.Save());old.TickStory();copy.TickStory();
            if(old.Save()!=copy.Save())throw new InvalidDataException("Legacy reveal future differs");futures++;
        }
        if(legacyFrames!=(fast?375:113))throw new InvalidDataException("Legacy reveal timing changed");
        SameHash(File.ReadAllBytes(PathValue("NativeFixture")),PathValue("NativeFixtureSha256"),"Read-only fixture was modified");
        return new{Passed=true,ComparedPictures=pictures,ComparedRgb555Pixels=pixels,SavedFutures=futures,MalformedGuards=guards,LegacyFrames=legacyFrames,
            FixedSequentialSourceAlignment=true,SourceCounterAssisted=!fast,SourceHpAssisted=fast,NativeRecordsInitialized=true,NativeHandInitialized=!fast,
            WholeFieldReturnAcceptance=count is 504 or 476,FastVictory=fast,OutgoingCaptionCompared=false,
            NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true,NoEmulatorRuntime=true,CampaignComplete=false};
    }

}
