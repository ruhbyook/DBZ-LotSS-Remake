using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Power;
internal static class PcStockBattlePowerChecks
{
    internal static object Run(PcContent c,PcContent old,byte[] rom,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior stock BP checks.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var migrations=0;var encounters=0;var dynamicGroups=new List<int>();var rounds=0;var pictures=0;var header=rom.Length%32768;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        long Read(int pc)=>rom[header+pc]|rom[header+pc+1]<<8|rom[header+pc+2]<<16;
        string Json(object o)=>JsonSerializer.Serialize(o);
        var stock=c.Data.Actors.ToDictionary(a=>a.Id,a=>Read(0x13214+a.Id*14+4));
        int[] offsets=[0x14155,0x14365,0x14575,0x14785,0x14995,0x14BA5,0x14DB5,0x14FC5,0x135F0,0x135FE,0x1360C,0x151D5];
        var growthRows=0;var actorChanges=0;var growthChanges=0;
        foreach(var a in c.Data.Actors){Check(a.Bp==stock[a.Id],$"Original actor BP:{a.Id}");var before=old.Data.Actor(a.Id);if(before.Bp!=a.Bp)actorChanges++;Check(Json(before with{Bp=a.Bp})==Json(a),"Only actor BP is changed.");}
        foreach(var curve in c.Data.Curves)foreach(var row in curve.Levels){var bp=Read(offsets[curve.Id]+(row.Level-1)*11);Check(row.Bp==bp,"Every growth BP row matches stock source.");var before=old.Data.Curves.Single(x=>x.Id==curve.Id).Levels.Single(x=>x.Level==row.Level);if(before.Bp!=row.Bp)growthChanges++;Check(Json(before with{Bp=row.Bp})==Json(row),"Only growth BP changed.");growthRows++;}
        foreach(var a in c.Data.Actors)for(var latch=0;latch<256;latch++)Check(EnemyBattlePowerSetup.Adjust((int)a.Bp,(byte)latch,c.Data.EnemyBpOffsets)==EnemyBattlePowerSetup.Adjust((int)stock[a.Id],(byte)latch,c.Data.EnemyBpOffsets),"All enemy setup latches use the original base.");
        for(var level=0;level<256;level++){var addr=0x1C5BA+unchecked((byte)((level-33)*3));Check(c.Data.FirstFrieza.ArrivalPower[level]==Read(addr),"Every Piccolo arrival BP index matches source.");}
        for(var i=0;i<304;i++)Check(c.Data.Combat.KaiokenFactors[i]==rom[header+0xE8E7B+i],"Kaio-ken factor table matches source.");
        PcSession Battle(PcContent content,int encounter)
        {var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(content.Data,66,1,25)];g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.BeginBattle(encounter);return g;}
        foreach(var group in c.Data.Encounters.Where(e=>e.Slots.Any(i=>i.HasValue)))
        {
            if(group.Slots.Where(i=>i.HasValue).Any(i=>c.Data.Actor(i!.Value).Hp<1||c.Data.Actor(i!.Value).Bp<1)){dynamicGroups.Add(group.Id);continue;}
            var g=Battle(c,group.Id);var prior=Battle(old,group.Id);var before=prior.Save();var restored=PcSession.Restore(c,before);var fixedCount=0;
            foreach(var pair in g.State.Battle!.Enemies.Zip(restored.State.Battle!.Enemies)){Check(pair.First.Bp==pair.Second.Bp,$"Restored encounter BP matches stock new encounter:{group.Id}/{pair.First.Id}");if(prior.State.Battle!.Enemies.Single(e=>e.FormationSlot==pair.First.FormationSlot).Bp!=pair.First.Bp)fixedCount++;}
            migrations+=fixedCount;Check(Json(g.State.Party)==Json(prior.State.Party)&&g.State.AttackRandom==prior.State.AttackRandom&&g.State.DefenseRandom==prior.State.DefenseRandom,"New original encounters preserve party and setup RNG cadence.");
            var canonical=PcSession.Restore(c,restored.Save()).Save();if(restored.Save()!=canonical){File.WriteAllText(Path.Combine(output,"failed-first.json"),restored.Save());File.WriteAllText(Path.Combine(output,"failed-second.json"),canonical);}Check(restored.Save()==canonical,$"Corrected battle save is canonical:{group.Id}");futures++;encounters++;
            if(group.Id is 20 or 21 or 36 or 37 or 56 or 57 or 38 or 111){var name=$"encounter-{group.Id}";File.WriteAllText(Path.Combine(output,name+"-old.pcsave.json"),before);File.WriteAllText(Path.Combine(output,name+"-fixed.pcsave.json"),restored.Save());File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcBattleUiRenderer.Render(restored,new(PcBattleUiMode.Commands,0,0,0,0,0,[]){EnemyInfo=true}));File.WriteAllBytes(Path.Combine(output,name+"-installed.rgba"),PcBattleUiRenderer.Render(restored,new(PcBattleUiMode.Commands,0,0,0,0,0,[])));pictures++;}
        }
        foreach(var curveId in new[]{1,3,4,5,6})
        {
            var g=PcSession.New(c,skipOpening:true);var actor=curveId switch{1=>66,3=>70,4=>71,5=>72,_=>73};var p=PcFighter.Create(c.Data,actor,curveId,46);p.Bp=12345;g.State.Party=[p];
            var cap=c.Data.Combat.LevelCaps[curveId];var end=Math.Min(48,(int)cap);p.Experience=c.Data.Curves.Single(x=>x.Id==curveId).Levels.Single(x=>x.Level==end).Experience;
            typeof(PcSession).GetMethod("AwardExperience",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,[0]);
            var expected=12345L;for(var lv=47;lv<=end;lv++)expected=(expected+Read(offsets[curveId]+(lv-1)*11))&0xFFFFFF;
            Check(p.Level==end&&p.Bp==expected,"Actual earned level processing adds corrected original BP increments.");Check(PcSession.Restore(c,g.Save()).State.Party[0].Bp==expected,"Earned corrected BP survives reload.");futures++;
        }
        foreach(var id in new[]{35,36})foreach(byte? card in new byte?[]{null,5,6})
        {
            var g=Battle(old,38);var p=PcFighter.Create(old.Data,id);p.Curve=id==35?9:10;p.RosterIdentity=p.Curve;p.PowerCard=card;p.BattlePowerBackup=p.Bp;p.Bp=card switch{5=>p.Bp*5/4,6=>p.Bp*3/2,_=>p.Bp};g.State.Party.Add(p);
            var fixedSave=PcSession.Restore(c,g.Save());var actual=fixedSave.State.Party[1];var expected=card switch{5=>stock[id]*5/4,6=>stock[id]*3/2,_=>stock[id]};Check(actual.Bp==expected&&actual.BattlePowerBackup==stock[id],"Fixed Namekian base and recognised boosted BP are corrected.");migrations++;
        }
        foreach(var encounter in new[]{21,37,56,83,111})
        {
            var g=Battle(old,encounter);g.State.Hand[0]=new(1,8,0);var target=g.BattleOrderTargets(0,0,0).First();g.CommitRound([new(0,0,0,target)]);rounds++;
            if(g.State.Battle!.Events.Count==0)continue;g.BeginBattlePresentation();var saved=g.Save();var fixedSave=PcSession.Restore(c,saved);
            Check(Json(g.State.Battle.Events)==Json(fixedSave.State.Battle!.Events)&&Json(g.State.Party)==Json(fixedSave.State.Party)&&Json(g.State.Battle.Enemies)==Json(fixedSave.State.Battle.Enemies),"In-flight action keeps resolved damage and fighter state.");
            File.WriteAllText(Path.Combine(output,$"active-{encounter}.pcsave.json"),saved);
            var ticks=0;while(fixedSave.State.Battle!.EventCursor<fixedSave.State.Battle.Events.Count){Check(++ticks<5000,"Retained action finishes.");if(fixedSave.BattlePresentationActive){if(fixedSave.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})fixedSave.ConfirmNativeSelection();fixedSave.TickBattlePresentation();}else fixedSave.AdvanceEvent();}
            foreach(var e in fixedSave.State.Battle.Enemies.Where(e=>e.Id!=17)){var previous=old.Data.Actor(e.Id).Bp;if(previous!=stock[e.Id])Check(e.Bp==EnemyBattlePowerSetup.Adjust((int)stock[e.Id],0,c.Data.EnemyBpOffsets)||e.Bp==EnemyBattlePowerSetup.Adjust((int)stock[e.Id],1,c.Data.EnemyBpOffsets),"Original BP takes effect at next planning boundary.");}
            Check(PcSession.Restore(c,fixedSave.Save()).Save()==fixedSave.Save(),"Finished old round reloads canonically.");futures++;
        }
        foreach(var legacy in new[]{true,false})
        {
            var origin=legacy?old:c;var heal=Battle(origin,37);var p=PcFighter.Create(origin.Data,66,1,47);p.Bp=123456;p.Hp=5;heal.State.Party=[p];heal.State.Inventory=[new(8,origin.Data.Items.Single(i=>i.Id==8).Attributes)];heal.BeginBattleRecovery(0,0);
            var expected=p.Bp+(legacy?2758250:758250);var fixedHeal=PcSession.Restore(c,heal.Save());Check(fixedHeal.State.BattleRecovery!.Goals[0].Bp==expected,"Existing high-level recovery reward is retained; new recovery uses the stock row.");
            var ticks=0;while(fixedHeal.BattleRecoveryActive){Check(++ticks<5000,"High-level recovery completes.");fixedHeal.TickBattleRecovery(true);if(ticks%192==0){fixedHeal=PcSession.Restore(c,fixedHeal.Save());futures++;}}
            Check(fixedHeal.State.Party[0].Bp==expected&&!fixedHeal.State.PendingStockPowerRepair,"Recovery finishes without replacing earned BP.");
        }
        foreach(var id in new[]{35,36})
        {
            var boost=Battle(old,38);var p=PcFighter.Create(old.Data,id);p.Curve=id==35?9:10;p.BattlePowerBackup=p.Bp;boost.State.Party.Add(p);boost.State.Inventory=[new(5,old.Data.Items.Single(i=>i.Id==5).Attributes)];boost.BeginBattleRecovery(0,1);var fixedBoost=PcSession.Restore(c,boost.Save());var ticks=0;
            while(fixedBoost.BattleRecoveryActive){Check(++ticks<1000,"Retained fixed-companion BP count finishes.");fixedBoost.TickBattleRecovery(fixedBoost.BattlePowerItemWaiting);if(ticks%32==0){fixedBoost=PcSession.Restore(c,fixedBoost.Save());futures++;}}
            Check(fixedBoost.State.Party[1].Bp==stock[id]*5/4&&!fixedBoost.State.PendingStockPowerRepair,"Completed companion BP count applies corrected endpoints once.");
        }
        var giant=Battle(old,21);var ape=giant.State.Battle!.Enemies[0];ape.Id=17;ape.Bp=270000;var fixedApe=PcSession.Restore(c,giant.Save());Check(fixedApe.State.Battle!.Enemies[0].Bp==180000,"Older transformed Vegeta uses original base times ten.");
        var stockRoll=Battle(c,45);var roll=stockRoll.State.Battle!.Enemies.FirstOrDefault(e=>e.Id==20);if(roll is not null){roll.Bp=5600;Check(PcSession.Restore(c,stockRoll.Save()).State.Battle!.Enemies.First(e=>e.Id==20).Bp==5600,"Original high roll cannot be reinterpreted as the edited low roll.");}
        var guard=Battle(old,37);guard.State.Battle!.Enemies[0].Bp=25001;Check(PcSession.Restore(c,guard.Save()).State.Battle!.Enemies[0].Bp==25001,"Unknown custom BP is retained.");
        var borrowed=Battle(old,old.Data.Encounters.First(e=>e.Slots.Contains(5)).Id);var copied=borrowed.State.Battle!.Enemies.First(e=>e.Id==5);copied.Id=27;copied.Bp=25000;copied.CopyOrigin=5;copied.BodyFlags=64;copied.BattleRage=0;copied.BattleFavorite=3;Check(PcSession.Restore(c,borrowed.Save()).State.Battle!.Enemies.Single(e=>e.CopyOrigin==5).Bp==25000,"Copied body BP is retained.");
        var result=new{Passed=true,Checks=checks,Actors=c.Data.Actors.Count,ActorChanges=actorChanges,GrowthRows=growthRows,GrowthChanges=growthChanges,EncounterSetupLatches=c.Data.Actors.Count*256,StaticEncounters=encounters,DynamicEncounterGroups=dynamicGroups,PlanningMigrations=migrations,SavedFutures=futures,OldResolvedRounds=rounds,Pictures=pictures,NoPlayerFileWrites=true,NoGameWindow=true,NoAudioDevice=true,AssistedComponentEvidence=true};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
