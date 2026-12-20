using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcTransformationPlaybackChecks
{
    internal static string[] Run(PcContent content,string inputsPath,string audioPath,string output,bool helperOnly=false)
    {
        using var manifest=JsonDocument.Parse(File.ReadAllText(inputsPath));var bank=new PcAudioBank(audioPath);
        var checks=0;var futures=0;var guards=0;var wins=0;var ticks=0;var pcm=0;var renders=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical transformation save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact transformation saved future");_=PcSession.Restore(content,g.Save());futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(saved);
            try{PcSession.Restore(content,Json(saved));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed transformation owner accepted");
        }
        PcTransformationState Scene(PcSave s)=>s.Story!.ThirdFrieza?.Transformation??s.Story.Frieza!.Transformation!;
        string Resources(PcSession g)=>Json(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.Hand,g.State.AttackRandom});
        PcSession Win(string route,bool helper=false)
        {
            var input=File.ReadAllText(manifest.RootElement.GetProperty(route).GetString()!);var g=PcSession.Restore(content,input);
            if(route=="Combat")g.TickStory();
            if(route=="Third")while(g.State.Dialogue is not null)g.AdvanceDialogue();
            var baseline=g.Save();
            for(var seed=0;seed<64;seed++)
            {
                g=PcSession.Restore(content,baseline);g.State.TestAssisted=true;g.State.Phase=PcPhase.Battle;g.State.AttackRandom=(ushort)seed;
                var b=g.State.Battle!;b.Round=1;b.Events.Clear();b.EventCursor=0;b.PhysicalVisuals=null;b.SkillVisuals=null;b.Presentation=null;
                foreach(var p in g.State.Party){p.Hp=p.MaxHp;p.Unavailable=false;p.BodyFlags=192;p.Bp=0x700000;p.BattlePowerBackup=p.Bp;}
                var enemy=b.Enemies.Single();enemy.Hp=1;enemy.Bp=1;enemy.Status=255;enemy.Attack=1;enemy.Defense=1;enemy.BodyFlags=64;
                g.State.Hand[0]=new((byte)(helper?1:8),8,0);var player=g.PlanningPlayers.First();
                if(helper){g.State.Inventory.Add(new(18,132));g.UseBattleItem(g.State.Inventory.Count-1,0);}
                g.CommitRound([new(player,0,0,0)]);b=g.State.Battle!;
                if(g.State.Phase!=PcPhase.Victory||helper&&!b.Events.Any(e=>e.Kind==PcBattleEventKind.YajirobeSupport))continue;
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
                var expected=b.SkillVisuals?.OrderBy(p=>p.Key).LastOrDefault().Value?.PlayerIdentity??b.PhysicalVisuals?.OrderBy(p=>p.Key).LastOrDefault().Value?.PlayerIdentity??g.State.Party[player].Id;
                Step(g,s=>PcBattleDropChecks.FinishVictory(s));wins++;
                Check(Scene(g.State).Player==expected,"Winning working display actor captured before cleanup");return g;
            }
            throw new InvalidOperationException($"Controlled Frieza finish {route}/helper{helper} did not reach victory");
        }
        foreach(var route in helperOnly?Array.Empty<string>():new[]{"Early","Combat","Third"})
        {
            var won=Win(route);var retained=won.Save();
            foreach(var display in new[]{-1,16,83})
            {
                var g=PcSession.Restore(content,retained);
                if(display>=0)
                {
                    // Explicit display-context component, separate from the actual
                    // native winning turn above. Large/helper rasters are source-qualified.
                    var scene=Scene(g.State);scene.Player=display;scene.Clip=content.Data.Transformations!.Tracks.Single(t=>t.From==scene.From&&t.Player==display).Clip;
                }
                var xp=Json(g.State.Party.Select(p=>p.Experience));
                if(route=="Early")Step(g,s=>s.TickStory());
                for(var i=0;!g.TransformationActive;i++)
                {
                    Check(i<64&&g.State.Dialogue is not null,"Transformation follows all original dialogue pages");Step(g,s=>s.AdvanceDialogue());
                }
                Check(g.StoryNeedsTicks&&g.State.Battle is null&&g.State.Dialogue is null,"Native story owns the animation clock");
                var locked=g.Save();Check(!g.Move(1,0)&&!g.CanOpenFieldItems&&g.Save()==locked,"Movie gates movement and field actions without altering the save");
                var start=g.Save();var sceneNow=g.ActiveTransformation!;var complete=sceneNow.FullFrame is not null;var frames=complete?content.Data.FirstFrieza.TransformationFilm!.Frames.Length:content.Data.BattleArtwork!.Skills!.Clips[sceneNow.Clip].Motion.Frames.Length;
                Check(sceneNow.Frame==0&&frames==(complete?928:route=="Third"?573:620),"Original finite transformation duration");
                Reject(g,s=>Scene(s).Frame=-1);Reject(g,s=>Scene(s).Frame=frames);Reject(g,s=>Scene(s).From=54);Reject(g,s=>Scene(s).Player=999);Reject(g,s=>Scene(s).Clip=0);
                Reject(g,s=>{if(s.Story!.ThirdFrieza is{} third)third.Transformation=null;else s.Story.Frieza!.Transformation=null;});
                Reject(g,s=>s.Dialogue=new(){Script=1});Reject(g,s=>s.Phase=PcPhase.Battle);
                var resource=Resources(g);
                for(var f=0;f<frames;f++)
                {
                    Check((g.ActiveTransformation!.FullFrame??g.ActiveTransformation.Frame)==f,"Continuous saved frame clock");
                    if(f is 0 or 118 or 246||f==frames-1)
                    {
                        var clip=content.Data.BattleArtwork.Skills.Clips[g.ActiveTransformation.Clip];var pixels=PcTransformationRenderer.Render(g);var arena=complete?Array.Empty<byte>():PcTransformationRenderer.RenderArena(content,clip,f,includeTerrain:false);
                        if(complete)Check(pixels.Length==256*239*4,"Complete transformation retains the full viewport");else Check(pixels.AsSpan(256*40*4,arena.Length).SequenceEqual(arena),"Story renders the exact qualified battle arena");
                        Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(pixels),"Shared story render route plays transformation");renders++;
                        var mixer=new PcAudioMixer(bank){Volume=1};var sound=new PcBattleAudioPlayback(bank,mixer);sound.Synchronize(g);
                        var key=PcBattleAudioPlayback.Key(clip.Motion);var position=f*PcAudioBank.SampleRate/60;
                        if(complete&&position+256>bank.Clip(key).Frames)Check(sound.ActiveCue is null,"Retained transformation sound cannot seek past its end");
                        else
                        {
                            Check(sound.ActiveCue==key&&sound.SamplePosition==position,"Restored transformation PCM resumes at saved frame");
                            var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(bank.Clip(key).Samples.AsSpan(position*2,512).ToArray()),"Restored PCM matches the converted timeline");pcm++;
                        }
                        if(f==118)File.WriteAllText(PcCapturePaths.State(content,output,$"transform-{route}-{display}-playing"),g.Save());
                        File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"transform-{route}-{display}-{f}.rgba"),pixels);
                    }
                    var before=g.FrameCounter;Step(g,s=>s.TickStory());ticks++;
                    if(f<frames-1)Check(Resources(g)==resource,"Playback cannot heal, award XP, spend items or draw cards");
                    else Check((g.FrameCounter&255)==(complete?content.Data.FirstFrieza.TransformationFilm!.EndCounterLow:(((before&0xF9)|2)+1&255)),"Source final-frame low-bit alignment");
                }
                Check(!g.TransformationActive&&Json(g.State.Party.Select(p=>p.Experience))==Json(PcSession.Restore(content,start).State.Party.Select(p=>p.Experience)),"Movie completion does not grant duplicate XP");
                if(route=="Early")Check(g.State.Story!.Frieza!.Phase==PcFirstFriezaPhase.CaptionFadeOut&&g.State.FirstFriezaField!.EarlyFormVictory&&g.State.FirstFriezaField.Opponent is{Id:54,Hp:520},"Early victory returns to Piccolo cutaway with fresh second form");
                if(route=="Combat")Check(g.State.Story!.Frieza!.Combat is{Phase:PcFriezaCombatPhase.SecondIntroduction,Victories:1,SuspendedBattle.Encounter:84}&&g.State.Dialogue?.Script==271,"Normal victory reaches the original second-form introduction");
                if(route=="Third")Check(g.State.Battle is{Encounter:110,Round:2}&&g.State.Battle.Enemies.Single().Id==104&&g.State.Story!.ThirdFrieza!.Rewarded,"Third form reaches surrogate104 at round2");
                File.WriteAllText(PcCapturePaths.State(content,output,$"transform-{route}-{display}-after"),g.Save());
                if(route!="Early")
                {
                    while(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());
                    var player=g.PlanningPlayers.First();Step(g,s=>s.CommitRound([new(player,0,0,0)]));
                    while(g.State.Battle is{} pending&&pending.EventCursor<pending.Events.Count)Step(g,s=>s.AdvanceEvent());
                    while(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());
                    while(g.FriezaReinforcementActive)Step(g,s=>s.TickStory());
                    while(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());
                    Check(g.State.Battle!.Round==(route=="Third"?3:2),"Fresh transformed fight accepts and completes an actual native round");
                }
                Console.WriteLine($"Qualified native {route}/display{display}: {frames} saved frames, PCM and correct next owner.");
            }
        }
        foreach(var route in new[]{"Early","Combat","Third"})
        {
            var g=Win(route,helper:true);Check(Scene(g.State).Player==83,"Actual Yajirobe finishing blow retains the hidden source actor");
            if(route=="Early")g.TickStory();while(g.State.Dialogue is not null)g.AdvanceDialogue();
            Check(g.ActiveTransformation?.Player==83,"Actual helper victory starts its own transformation variant");_=PcSession.Restore(content,g.Save());
        }
        // Older pre-movie saves have no cached working actor. Explicitly test
        // their leader-based migration without fabricating historical context.
        foreach(var route in helperOnly?Array.Empty<string>():new[]{"Combat","Third"})
        {
            var g=Win(route);if(g.State.Story!.ThirdFrieza is{} third)third.Transformation=null;else g.State.Story.Frieza!.Transformation=null;
            while(g.State.Dialogue is not null)g.AdvanceDialogue();Check(g.ActiveTransformation?.Player==g.State.Party[0].Id,"Old pre-movie save chooses its retained leader context");_=PcSession.Restore(content,g.Save());
        }
        return [$"Frieza native playback: {checks} checks, {wins} controlled native victories, {ticks} movie ticks, {futures} exact saved futures, {guards} malformed refusals, {renders} connected rasters and {pcm} saved PCM segments. Assisted components; campaign acceptance remains open."];
    }
}
