using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcNailPowerChecks
{
    internal static object Run(PcContent content,PcContent legacy,byte[] stockRom,string cutawaySeed,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior Nail power evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var migrated=0;var refusals=0;var routes=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        void Future(PcSession g,Action<PcSession> action)
        {var save=g.Save();var other=PcSession.Restore(content,save);Check(other.Save()==save,"Corrected Nail save is canonical");action(g);action(other);Check(g.Save()==other.Save(),"Nail saved future differs");futures++;}
        void Until(PcSession g,Func<bool> done)
        {for(var i=0;!done();i++){if(i>3000)throw new InvalidOperationException("Nail branch stalled");Future(g,x=>{if(x.State.Dialogue is not null)x.AdvanceDialogue();else x.TickStory();});}}
        PcSession Battle(PcContent c)
        {var g=PcSession.New(c,skipOpening:true);g.State.Map=34;g.State.X=128;g.State.Y=100;g.State.Party=[Copy(c.Data.Guru.Nail!)];g.BeginBattle(109);return g;}
        void Image(PcSession g,string name)
        {File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Fighters,0,0,0,0,0,[])));File.WriteAllText(Path.Combine(output,name+".pcsave.json"),g.Save());}
        var source=PcGuruReference.Construct(stockRom,8,36);var nail=content.Data.Guru.Nail!;
        Check(source.Bp==42000&&legacy.Data.Actor(34).Bp==952000&&legacy.Data.Guru.Nail!.Bp==952000,"Original and edited source controls");
        Check((nail.Id,nail.Level,nail.Hp,nail.Ki,nail.MaxHp,nail.MaxKi,nail.Bp,nail.Experience)==(source.Id,source.Level,source.Hp,source.Ki,source.MaxHp,source.MaxKi,(long)source.Bp,source.Xp),"Nail matches original player construction");
        foreach(var actor in content.Data.Actors.Where(a=>a.Id!=34))Check(JsonSerializer.Serialize(actor)==JsonSerializer.Serialize(legacy.Data.Actor(actor.Id)),"Unrelated actor changed");
        var old=Battle(legacy);Image(old,"before-edited-bp");
        var restored=PcSession.Restore(content,old.Save());Check(restored.State.Party[0].Bp==42000&&restored.State.Party[0].BattlePowerBackup==42000,"In-battle Nail and rollback BP corrected");Image(restored,"after-original-bp");migrated++;
        Check(restored.State.Party[0].ToRecord(content.Data).BaseBattlePower==42000,"Combat uses corrected BP");
        foreach(var hp in new[]{0,5,375})
        {
            var g=PcSession.New(legacy,skipOpening:true);var p=Copy(legacy.Data.Guru.Nail!);p.Hp=hp;p.Ki=17;p.Status=0x81;g.State.Party.Add(p);
            var before=g.Save();var fixedSave=PcSession.Restore(content,before);var corrected=fixedSave.State.Party.Last();
            Check((corrected.Bp,corrected.Hp,corrected.Ki,corrected.Status,corrected.Experience)==(42000L,hp,17,(byte)0x81,65150),"Field correction preserves HP/Ki/status/XP");
            Check((g.State.Ticks,g.State.AttackRandom,g.State.DefenseRandom)==(fixedSave.State.Ticks,fixedSave.State.AttackRandom,fixedSave.State.DefenseRandom),"Stat correction advanced clock/RNG");migrated++;
            g.State.Party.Remove(p);g.State.StoredParty.Add(p);var stored=PcSession.Restore(content,g.Save());Check(stored.State.StoredParty.Single().Bp==42000,"Stored Nail corrected");migrated++;
        }
        foreach(var item in new[]{5,6})
        {
            var g=Battle(legacy);g.State.Inventory=[new(item,legacy.Data.Items.Single(i=>i.Id==item).Attributes)];g.BeginBattleRecovery(0,0);
            while(true)
            {
                var save=g.Save();var fixedSave=PcSession.Restore(content,save);var n=fixedSave.State.BattleRecovery!;
                var expected=42000L;for(var i=0;i<n.RestoreTicks;i++)expected=PcPowerItemCount.Step(expected,item==5?52500:63000);
                Check(fixedSave.State.Party[0].Bp==expected&&n.Before[0].Bp==42000&&n.Goals[0].Bp==(item==5?52500:63000)&&fixedSave.State.Party[0].BattlePowerBackup==42000,"Active BP-card endpoints/count-up corrected");
                Future(fixedSave,x=>x.TickBattleRecovery(x.BattlePowerItemWaiting));migrated++;
                if(g.BattlePowerItemWaiting)
                {
                    var waiting=PcSession.Restore(content,save);Future(waiting,x=>x.TickBattleRecovery(true));Check(waiting.State.Party[0].Bp==(item==5?52500:63000)&&!waiting.BattleRecoveryActive,"BP boost stays active after count-up");
                    File.WriteAllText(Path.Combine(output,$"boost-{item}-old.pcsave.json"),save);File.WriteAllText(Path.Combine(output,$"boost-{item}-new.pcsave.json"),waiting.Save());break;
                }
                // Reject an invented intermediate value instead of laundering it.
                if(g.State.BattleRecovery!.RestoreTicks==1)
                {var bad=Copy(g.State);bad.Party[0].Bp++;try{PcSession.Restore(content,JsonSerializer.Serialize(bad));throw new InvalidOperationException("Malformed Nail count accepted");}catch(InvalidDataException){refusals++;}}
                g.TickBattleRecovery();
            }
        }
        var unchanged=Battle(legacy);unchanged.State.Party[0].Bp=42424;unchanged.State.Party[0].BattlePowerBackup=42424;
        Check(PcSession.Restore(content,unchanged.Save()).State.Party[0].Bp==42424,"Unrecognised Nail edits preserved");
        unchanged.State.Party[0].Id=0;unchanged.State.Party[0].Curve=0;unchanged.State.Party[0].Bp=952000;
        Check(PcSession.Restore(content,unchanged.Save()).State.Party[0].Bp==952000,"Other fighters are not stat-migrated");
        // Actual alternate cave introduction, not a manually inserted recruit.
        var cave=PcSession.New(content,skipOpening:true);cave.State.Map=34;cave.State.X=128;cave.State.Y=100;cave.Move(0,0);
        Check(cave.State.Story?.NailDouble?.Phase==PcNailDoublePhase.Introduction,"Cave alternative did not start");Until(cave,()=>cave.State.Battle is not null);
        Check(cave.State.Party.Single(p=>p.Curve==8).Bp==42000&&cave.State.Battle!.Encounter==109,"Cave alternative constructs stock Nail");Image(cave,"cave-branch");routes++;
        // Actual Guru gift/power/farewell chain constructs the same fixed record.
        var guru=PcSession.New(content,skipOpening:true);guru.State.Map=52;guru.State.RoomDoor=50;guru.State.X=128;guru.State.Y=120;guru.State.Facing=1;guru.State.GuruRoom=new();guru.State.Party=[PcFighter.Create(content.Data,9,1,15)];guru.Move(0,0);
        Check(guru.State.Story?.Guru?.Phase==PcGuruPhase.Gift,"Guru grant did not start");Until(guru,()=>guru.State.Story is null);
        Check(guru.State.Party.Single(p=>p.Curve==8).Bp==42000,"Guru recruitment constructs stock Nail");File.WriteAllText(Path.Combine(output,"guru-recruited.pcsave.json"),guru.Save());routes++;
        var seed=File.ReadAllText(cutawaySeed);var cutaway=PcSession.Restore(content,seed);Until(cutaway,()=>cutaway.State.Battle is not null);
        Check(cutaway.State.Party is[{Curve:8,Bp:42000}]&&cutaway.State.Battle!.Encounter==87,"Freeza cutaway constructs stock Nail");Image(cutaway,"freeza-cutaway");routes++;
        Check(seed==File.ReadAllText(cutawaySeed),"Cutaway input was modified");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,MigratedCases=migrated,MalformedRefusals=refusals,ConnectedBranches=routes,SourceBp=source.Bp,PlayerFilesTouched=false,AssistedComponentEvidence=true};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
