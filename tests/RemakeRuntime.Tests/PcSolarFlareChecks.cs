using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSolarFlareChecks
{
    private static string Hash(byte[] pixels)=>Convert.ToHexString(SHA256.HashData(pixels));
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {foreach(var key in visuals.Where(p=>p.Value?["Action"]?.GetValue<int>()==4).Select(p=>p.Key).ToArray())visuals.Remove(key);if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");}
        return node.ToJsonString();
    }
    private static PcSession Display(PcContent content,JsonElement row)
    {
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(21);var battle=game.State.Battle!;
        var actor=row.GetProperty("Actor").GetInt32();var target=row.GetProperty("Target").GetInt32();var enemy=row.GetProperty("Enemy").GetBoolean();var result=row.GetProperty("Result").GetInt32();var playerId=enemy?target:actor;var enemyId=enemy?actor:target;
        game.State.Party=[PcFighter.Create(content.Data,playerId,0,20)];battle.Enemies=[PcFighter.Create(content.Data,enemyId,0,20)];battle.Enemies[0].FormationSlot=0;game.State.EnemyCardIdentities[0]=enemyId;
        battle.Events=[new(0,enemy,0,4,0,result==0,false,PcBattleEventKind.SolarFlare)];battle.EventCursor=0;
        battle.SkillVisuals=new(){{0,new(4,result,row.GetProperty("Flags").GetInt32(),row.GetProperty("Air").GetBoolean(),playerId,enemyId){Scene=row.GetProperty("Scene").GetInt32(),Context=row.GetProperty("Context").GetInt32()}}};game.BeginBattlePresentation();return game;
    }
    private static (PcSession Game,PcOrder Order) PublicFixture(PcContent content,int actor,int target,int seed,bool group=false)
    {
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=5;game.State.X=game.State.Y=128;game.State.Party=[PcFighter.Create(content.Data,actor,0,20)];
        var player=game.State.Party[0];player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=250;player.Bp=10000;player.BattleRage=0;if(group)player.BodyFlags=208;
        game.BeginBattle(21);var battle=game.State.Battle!;battle.Enemies=[PcFighter.Create(content.Data,target,0,20)];if(group)battle.Enemies.Add(PcFighter.Create(content.Data,21,0,20));
        for(var i=0;i<battle.Enemies.Count;i++){var enemy=battle.Enemies[i];enemy.Hp=enemy.MaxHp=60000;enemy.Ki=0;enemy.Bp=10000;enemy.BattleRage=0;enemy.Attack=0;enemy.Defense=0;enemy.Style=0;enemy.FormationSlot=i;game.State.EnemyCardIdentities[i]=enemy.Id;}
        var selected=(from attack in Enumerable.Range(0,9) from slot in game.SupportedSkills(actor) where content.Data.ResolveAction(actor,slot,(byte)attack).ActionId==4 select (Attack:attack,Slot:slot)).Last();
        game.State.Hand[0]=new((byte)selected.Attack,8,5);game.State.AttackRandom=(ushort)seed;
        return(game,new(0,0,selected.Slot,group?PcSession.AllBattleTargets:0));
    }
    internal static object Run(PcContent content,string proofPath,string parentPath,string audioPath)
    {
        using var proof=JsonDocument.Parse(File.ReadAllText(proofPath));var evidence=proof.RootElement;using var parent=new PcContent(parentPath);var bank=content.Data.BattleArtwork!.Skills!;var audio=new PcAudioBank(audioPath);PcSolarFlareAudio.ValidateBank(content.Data,audio);
        if(!evidence.GetProperty("Passed").GetBoolean())throw new InvalidDataException("Expected strict Solar conversion proof.");
        var checks=0;var rasters=0;var futures=0;var pcm=0;var ticks=0;var rounds=0;var refusals=0;var terrainSamples=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action){var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Solar save");action(game);action(copy);Check(game.Save()==copy.Save(),"Exact public Solar saved future");futures++;}
        void Reject(PcSession game,Action<PcSave> edit){var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{_=PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){refusals++;return;}throw new InvalidOperationException("Malformed Solar owner accepted.");}
        var rows=evidence.GetProperty("Contexts").EnumerateArray().ToArray();
        foreach(var row in rows)Check(bank.Find(row.GetProperty("Actor").GetInt32(),4,row.GetProperty("Enemy").GetBoolean(),row.GetProperty("Air").GetBoolean(),row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),row.GetProperty("Context").GetInt32(),row.GetProperty("Scene").GetInt32(),row.GetProperty("Target").GetInt32())==row.GetProperty("Clip").GetInt32(),"Every Solar context resolves its qualified clip");
        foreach(var row in rows.GroupBy(r=>r.GetProperty("Clip").GetInt32()).Select(g=>g.First()))
        {
            var game=Display(content,row);var clock=game.State.Battle!.Presentation!;var hashes=evidence.GetProperty("SourceFrameHashes").GetProperty(clock.SkillClip!.Value.ToString());Check(clock.Frames==hashes.GetArrayLength(),"Solar uses complete source interval");
            foreach(var frame in new[]{0,10,clock.Frames/2,clock.Frames-1}.Distinct()){clock.Frame=frame;var before=game.Save();Check(Hash(PcBattleRenderer.Render(game,includeTerrain:false))==hashes[frame].GetString(),$"Solar source raster clip{clock.SkillClip}/frame{frame}");Check(before==game.Save(),"Rendering Solar is read-only");rasters++;}
        }
        // These are complete opaque source rasters with actual field planes
        // initialized before the move, not an empty fixture's transparency.
        var arenaBindings=new List<object>();var initialArenas=new List<(int Target,string Hash)>();var returnedArenas=new List<(int Target,string Hash)>();
        Check(evidence.GetProperty("OpaqueArenaCases").GetArrayLength()==4,"Both ordinary and giant Solar have two independent opaque source arenas");
        foreach(var arenaCase in evidence.GetProperty("OpaqueArenaCases").EnumerateArray())
        {
            var ordinary=rows.Single(r=>r.GetProperty("Scene").GetInt32()==(arenaCase.GetProperty("Recipient").GetInt32() is 16 or 17 or 77?13:0)&&r.GetProperty("Target").GetInt32()==arenaCase.GetProperty("Recipient").GetInt32()&&r.GetProperty("Enemy").GetBoolean()==arenaCase.GetProperty("Enemy").GetBoolean()&&r.GetProperty("Air").GetBoolean()==arenaCase.GetProperty("Air").GetBoolean()&&r.GetProperty("Actor").GetInt32()==arenaCase.GetProperty("Actor").GetInt32()&&r.GetProperty("Result").GetInt32()==arenaCase.GetProperty("Result").GetInt32()&&r.GetProperty("Flags").GetInt32()==arenaCase.GetProperty("Flags").GetInt32()&&r.GetProperty("Context").GetInt32()==1);
            var display=Display(content,ordinary);var presentation=display.State.Battle!.Presentation!;var terrain=arenaCase.GetProperty("Terrain").GetByte();var flags=arenaCase.GetProperty("Flags").GetInt32();
            // 05:98C8 ignores map identity when flags1 selects its terrain
            // branch. Bind that exact source selector to a real native field;
            // Map0 itself has different flags and is not that field context.
            var location=content.Data.Maps.Where(m=>!m.Interior&&content.Data.BattleArtwork!.MapFlags[m.Id]==flags).Select(m=>(Map:m,At:Array.FindIndex(m.Terrain,t=>t==terrain))).FirstOrDefault(p=>p.At>=0);Check(location.Map is not null,"Source flags/terrain selector has a real native field location");var map=location.Map!;var at=location.At;display.State.Map=map.Id;display.State.X=at%(map.Width/8)*8;display.State.Y=at/(map.Width/8)*8;var sourceArena=terrain==2?4:0;Check(flags==1&&terrain is 0 or 2&&display.ScriptedBattleBackground is null&&content.Data.BattleArtwork!.BackgroundIndex(map.Id,terrain)==sourceArena,"Native field uses the exact source arena selector");arenaBindings.Add(new{SourceMap=arenaCase.GetProperty("Map").GetInt32(),NativeMap=map.Id,X=display.State.X,Y=display.State.Y,Flags=flags,Terrain=(int)terrain,Background=sourceArena,Target=arenaCase.GetProperty("Recipient").GetInt32()});
            var hashes=arenaCase.GetProperty("FrameHashes");Check(hashes.GetArrayLength()==presentation.Frames,"Opaque field source interval matches native movie");
            for(var frame=0;frame<presentation.Frames;frame++)
            {presentation.Frame=frame;var actual=PcBattleRenderer.Render(display);Check(Hash(actual)==hashes[frame].GetString(),$"Live arena source/native Solar frame{frame}/terrain{terrain}");if(frame==0)initialArenas.Add((arenaCase.GetProperty("Recipient").GetInt32(),Hash(actual)));terrainSamples++;}
            display.TickBattlePresentation();Check(display.State.Battle!.Presentation is null,"Source cutaway retires before normal arena returns");returnedArenas.Add((arenaCase.GetProperty("Recipient").GetInt32(),Hash(PcBattleRenderer.Render(display))));
        }
        Check(initialArenas.Count>=2&&initialArenas.GroupBy(a=>a.Target).All(g=>g.Count()==2&&g.Select(a=>a.Hash).Distinct().Count()==2),"Solar starts with two visibly distinct actual arenas");Check(returnedArenas.GroupBy(a=>a.Target).All(g=>g.Select(a=>a.Hash).Distinct().Count()==2),"Each actual arena returns after source cutaway retirement");
        foreach(var actor in PcSolarFlareContext.Casters)
        {
            var fixture=PublicFixture(content,actor,21,3);var cost=fixture.Game.SkillCost(0,0,fixture.Order.Skill);var ki=fixture.Game.State.Party[0].Ki;Check(cost==6,"Actual Solar source cost remains6");Step(fixture.Game,g=>g.CommitRound([fixture.Order]));
            var old=PublicFixture(parent,actor,21,3);old.Game.CommitRound([old.Order]);Check(Domain(fixture.Game)==Domain(old.Game),"Solar visuals preserve parent statuses,HP,Ki,RNG and queues");
            Check(fixture.Game.State.Party[0].Ki==ki-cost,"Solar spends its exact cost once");Check(fixture.Game.State.Battle!.Enemies.All(e=>e.Hp==60000),"Solar applies status without HP damage");Check(fixture.Game.State.Battle!.SkillVisuals?.Any(p=>p.Value.Action==4)==true,$"Actual Solar caller{actor} supplies source presentation");rounds++;
        }
        PcSession? missed=null;var missedSeed=-1;
        for(var seed=0;seed<64&&missed is null;seed++)
        {
            var fixture=PublicFixture(content,0,21,seed);fixture.Game.State.Party[0].Bp=1;fixture.Game.CommitRound([fixture.Order]);
            if(!fixture.Game.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SolarFlare&&!e.EnemyActor&&e.Missed))continue;
            missed=fixture.Game;missedSeed=seed;
        }
        Check(missed is not null,"Actual public Solar miss fixture exists");var parentMiss=PublicFixture(parent,0,21,missedSeed);parentMiss.Game.State.Party[0].Bp=1;parentMiss.Game.CommitRound([parentMiss.Order]);Check(Domain(missed!)==Domain(parentMiss.Game),"Miss animation preserves actual source status/RNG/resources");
        var missGame=missed!;var missBattle=missGame.State.Battle!;var missIndex=missBattle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.SolarFlare&&!e.EnemyActor&&e.Missed);Check(missBattle.SkillVisuals![missIndex].Result==0&&missGame.State.Party[0].Ki==244,"Miss still owns its full cast and source cost");while(missBattle.EventCursor<missIndex)missGame.AdvanceEvent();Step(missGame,g=>g.BeginBattlePresentation());Check(missBattle.Presentation!.Frames==197,"Miss plays the complete source cast rather than a generic status flash");rounds++;
        foreach(var target in new[]{21,16,17,77})
        {
            var fixture=PublicFixture(content,0,target,3,group:target==21);var game=fixture.Game;var beforeKi=game.State.Party[0].Ki;var cost=game.SkillCost(0,0,fixture.Order.Skill);Step(game,g=>g.CommitRound([fixture.Order]));Check(game.State.Party[0].Ki==beforeKi-cost,"Grouped Solar debits Ki once for all contacts");var battle=game.State.Battle!;var solar=battle.Events.Select((e,i)=>(e,i)).Where(v=>v.e.Kind==PcBattleEventKind.SolarFlare&&!v.e.EnemyActor).ToArray();
            Check(solar.Length==(target==21?2:1),"Solar status contacts follow actual group cardinality");Check(battle.SkillVisuals!.Count(p=>p.Value.Action==4)==1,"Grouped Solar has one full cast movie");
            var index=solar[0].i;while(battle.EventCursor<index)Step(game,g=>g.AdvanceEvent());Step(game,g=>g.BeginBattlePresentation());var clock=battle.Presentation!;var movie=bank.Clips[clock.SkillClip!.Value];var hashes=evidence.GetProperty("SourceFrameHashes").GetProperty(clock.SkillClip!.Value.ToString());var cue=PcBattleAudioPlayback.Key(movie.Motion);Check(audio.Contains(cue),"Actual Solar owns finite source sound");
            Reject(game,s=>s.Battle!.Presentation!.Frames++);if(target!=21){var retained=battle.SkillVisuals![index];Reject(game,s=>s.Battle!.SkillVisuals![index]=retained with{Context=3});}
            for(var frame=0;frame<clock.Frames;frame++)
            {
                Check(Hash(PcBattleRenderer.Render(game,includeTerrain:false))==hashes[frame].GetString(),"Actual Solar source/native frame");rasters++;
                if(frame==0||frame==clock.Frames/2||frame==clock.Frames-1)
                {
                    var saved=game.Save();var loaded=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(loaded)),"Saved Solar pixels resume exactly");var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(loaded);var samples=new short[128];mixer.Mix(samples);Check(playback.ActiveCue==cue&&samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,samples.Length)),"Saved Solar PCM follows source frame clock");pcm++;Step(game,g=>g.TickBattlePresentation());
                }
                else game.TickBattlePresentation();ticks++;
            }
            Check(battle.EventCursor==index+1&&battle.Presentation is null,"Solar cast advances its event once");
            if(target==21)
            {while(battle.EventCursor<solar[1].i)game.AdvanceEvent();game.BeginBattlePresentation();Check(battle.Presentation!.SkillClip is null,"Follow-on group status receipt does not repeat full cast");var first=PcBattleRenderer.Render(game);battle.Presentation!.Frame=21;Check(first.SequenceEqual(PcBattleRenderer.Render(game)),"Follow-on status receipt has no invented generic flash");}
            rounds++;
        }
        return new{Passed=true,Checks=checks,ConvertedContexts=rows.Length,NativeRasterSamples=rasters,PublicRounds=rounds,PresentationTicks=ticks,SavedFutures=futures,SavedPcm=pcm,MalformedRefusals=refusals,LiveArenaSamples=terrainSamples,OpaqueArenaBindings=arenaBindings,OriginalCpuExecuted=false,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
