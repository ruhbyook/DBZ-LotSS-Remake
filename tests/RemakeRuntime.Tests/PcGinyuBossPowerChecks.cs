using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Power;
internal static class PcGinyuBossPowerChecks
{
    internal static object Run(PcContent content,PcContent old,byte[] rom,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior Ginyu BP evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var migrations=0;var rounds=0;var header=rom.Length%32768;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        void Future(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var other=PcSession.Restore(content,saved);Check(other.Save()==saved,"Boss BP save is not canonical");action(g);action(other);Check(other.Save()==g.Save(),"Boss BP saved future differs");futures++;}
        PcSession Battle(PcContent c,int encounter)
        {var g=PcSession.New(c,skipOpening:true);g.State.Map=16;g.State.X=896;g.State.Y=2048;g.State.WorldPlayerGroup=1;g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(c.Data,66,1,25)];g.BeginBattle(encounter);return g;}
        var ids=new[]{37,40,43,46,49};var stock=new Dictionary<int,long>();
        foreach(var id in ids)
        {
            var offset=header+0x13214+id*14;var bp=(long)(rom[offset+4]|rom[offset+5]<<8|rom[offset+6]<<16);stock[id]=bp;
            Check(content.Data.Actor(id).Bp==bp&&old.Data.Actor(id).Bp!=bp,"Boss BP does not match original V1.1 record");
            for(var latch=0;latch<256;latch++)Check(EnemyBattlePowerSetup.Adjust((int)bp,(byte)latch,content.Data.EnemyBpOffsets)==bp,"Main boss BP must not scale or vary with random latch");
        }
        foreach(var actor in content.Data.Actors)
        {
            var before=Copy(old.Data.Actor(actor.Id));if(stock.TryGetValue(actor.Id,out var bp))before=before with{Bp=bp};
            Check(JsonSerializer.Serialize(before)==JsonSerializer.Serialize(actor),"Unrelated actor field changed");
        }
        foreach(var encounter in new[]{77,78,79,80,81,104,105})
        {
            var previous=Battle(old,encounter);foreach(var e in previous.State.Battle!.Enemies){e.Hp-=7;e.Ki=Math.Max(0,e.Ki-1);e.Status=0x81;}
            var saved=previous.Save();var corrected=PcSession.Restore(content,saved);
            foreach(var pair in previous.State.Battle.Enemies.Zip(corrected.State.Battle!.Enemies))
            {
                var expected=Copy(pair.First);if(stock.TryGetValue(expected.Id,out var bp))expected.Bp=bp;
                if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(pair.Second))File.WriteAllText(Path.Combine(output,"failed-enemy.json"),JsonSerializer.Serialize(new{Encounter=encounter,Before=pair.First,Expected=expected,Actual=pair.Second},new JsonSerializerOptions{WriteIndented=true}));
                Check(JsonSerializer.Serialize(expected)==JsonSerializer.Serialize(pair.Second),"Saved enemy correction changed HP/Ki/status or another field");
                Check(pair.Second.ToRecord(content.Data).BaseBattlePower==pair.Second.Bp,"Combat record ignores corrected BP");migrations++;
            }
            Check(JsonSerializer.Serialize(previous.State.Party)==JsonSerializer.Serialize(corrected.State.Party)&&previous.State.AttackRandom==corrected.State.AttackRandom&&previous.State.DefenseRandom==corrected.State.DefenseRandom&&previous.State.Ticks==corrected.State.Ticks,"BP correction altered party/RNG/time");
            Check(PcSession.Restore(content,corrected.Save()).Save()==corrected.Save(),"Boss correction repeated on canonical reload");
            if(encounter==77)
            {
                File.WriteAllText(Path.Combine(output,"recoome-guldo-old.pcsave.json"),saved);File.WriteAllText(Path.Combine(output,"recoome-guldo-corrected.pcsave.json"),corrected.Save());
                foreach(var (g,name) in new[]{(previous,"before"),(corrected,"after")})File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]){EnemyInfo=true}));
            }
            if(encounter==78)
            {
                File.WriteAllText(Path.Combine(output,"jeice-burter-old.pcsave.json"),saved);
                File.WriteAllText(Path.Combine(output,"jeice-burter-corrected.pcsave.json"),corrected.Save());
                foreach(var (g,name) in new[]{(previous,"jeice-burter-before"),(corrected,"jeice-burter-after")})
                    File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]){EnemyInfo=true}));
            }
            var fresh=Battle(content,encounter);foreach(var enemy in fresh.State.Battle!.Enemies)if(stock.TryGetValue(enemy.Id,out var bp))Check(enemy.Bp==bp,"New encounter uses edited boss BP");
            var target=fresh.BattleOrderTargets(0,0,0).First();Future(fresh,g=>g.CommitRound([new(0,0,0,target)]));rounds++;
            while(fresh.State.Battle!.EventCursor<fresh.State.Battle.Events.Count)Future(fresh,g=>g.AdvanceEvent());
        }
        foreach(var playerBp in new long[]{1,65000,9999999})
        {var g=PcSession.New(content,skipOpening:true);g.State.Party[0].Bp=playerBp;g.BeginBattle(77);Check(g.State.Battle!.Enemies.Single(e=>e.Id==40).Bp==65000&&g.State.Battle.Enemies.Single(e=>e.Id==37).Bp==13500,"Boss BP depends on player strength");}
        foreach(var value in new[]{85001L,127500L})
        {var g=Battle(old,77);g.State.Battle!.Enemies.Single(e=>e.Id==40).Bp=value;Check(PcSession.Restore(content,g.Save()).State.Battle!.Enemies.Single(e=>e.Id==40).Bp==value,"Unrecognised/boosted boss BP was overwritten");}
        var borrowed=Battle(old,81);var body=borrowed.State.Battle!.Enemies[0];body.Id=40;body.Bp=85000;
        Check(PcSession.Restore(content,borrowed.Save()).State.Battle!.Enemies[0].Bp==body.Bp,"Borrowed Ginyu body stats must not be overwritten");
        var connected=PcSession.New(content,skipOpening:true);connected.State.Map=16;connected.State.X=904;connected.State.Y=2008;connected.State.WorldPlayerGroup=1;connected.State.StoredGravityWins=new byte[10];connected.State.Party=[PcFighter.Create(content.Data,66,1,25)];connected.State.StoredParty=[PcFighter.Create(content.Data,57,0,34)];connected.State.StoryFlags.Clear();connected.State.StoryFlags.UnionWith(new[]{"quest:17","quest:27","quest:28","quest:29","quest:31"});connected.State.Story=new(){Stage=PcStoryStage.NamekGinyuField,GinyuField=new()};
        for(var i=0;connected.State.Battle is null;i++)
        {if(i>600)throw new InvalidDataException("Ginyu field contact stalled");if(connected.State.Dialogue is not null)Future(connected,g=>g.AdvanceDialogue());else connected.TickStory();}
        Check(connected.State.Battle!.Encounter==77&&connected.State.Battle.Enemies.Single(e=>e.Id==40).Bp==65000&&connected.State.Battle.Enemies.Single(e=>e.Id==37).Bp==13500,"Actual field contact did not construct original boss BP");
        File.WriteAllText(Path.Combine(output,"connected-recoome.pcsave.json"),connected.Save());
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,MigratedEnemies=migrations,EncounterVariants=7,PublicRounds=rounds,MainBosses=stock,NoPlayerFileWrites=true,NoGameWindow=true,NoAudioDevice=true,AssistedComponentEvidence=true};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
