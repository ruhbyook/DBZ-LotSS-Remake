using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeDataCompiler;

internal static class PcPurpleCometPartnerChecks
{
 internal static object Run(PcContent c,byte[] rom,string output)
 {
  if(Directory.Exists(output))throw new IOException("Preserve prior comet rule evidence.");Directory.CreateDirectory(output);
  int checks=0,vectors=0;void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  var rows=new List<object>();
  foreach(int id in new[]{43,46})foreach(bool side in new[]{true,false})foreach(int slot in new[]{0,4})foreach(var roster in new[]{"both","absent","ko","alias","zero-hp-present","wrong"})
  foreach(int ki in new[]{0,7,30,230})foreach(byte cursor in new byte[]{0,3,4,5,6})foreach(byte card in new byte[]{1,8})foreach(int listOwner in new[]{43,46,49}){
   var enemies=Enumerable.Range(0,5).Select(_=>new BattleRecord()).ToArray();var actor=c.Data.CreateActor(id);actor.SlotFlags=64;actor.CurrentHp=actor.MaxHp=5000;actor.CurrentKi=ki;actor.MaxKi=300;actor.ActionId=41;actor.ActionCursor=cursor;actor.CardAttack=card;actor.CardDefense=8;actor.Mode=5;actor.Control=0x88;
   actor.ActionMetadata=177;actor.ActionScale=155;enemies[slot]=actor;int other=slot==0?4:0;var partner=c.Data.CreateActor(id==43?46:43);partner.SlotFlags=64;
   if(roster=="absent")partner.SlotFlags=0;else if(roster=="ko"){partner.SlotFlags=0;partner.CurrentHp=0;}else if(roster=="alias")partner.CardId|=128;else if(roster=="zero-hp-present")partner.CurrentHp=0;else if(roster=="wrong")partner.CardId=49;enemies[other]=partner;
   var source=PcPurpleCometPartnerReference.Evaluate(rom,enemies,slot,listOwner,side);var present=PcPurpleCometRules.PartnersPresent(enemies);
   Check(present==(roster is "both" or "alias" or "zero-hp-present"),"Source physical presence differs.");
   if(!present){var selected=PcPurpleCometRules.SelectReplacement(c.Data,actor,listOwner);byte once=0;var next=PcEnemyActions.ResolveSelected(c.Data,actor,0x21,ref once,slot,selected);actor.ActionId=next.ActionId;actor.ActionMetadata=next.Metadata;actor.ActionScale=next.Scale;}
   Check((actor.ActionId,actor.ActionCursor,actor.Control,actor.ActionMetadata,actor.ActionScale,actor.CurrentKi)==(source.Action,source.Cursor,source.Control,source.Metadata,source.Scale,source.Ki),$"Comet source differs: {id}/{side}/{slot}/{roster}/{ki}/{cursor}/{card}/{listOwner}: PC{actor.ActionId}/{actor.ActionCursor}/{actor.ActionMetadata}/{actor.ActionScale}, source{source.Action}/{source.Cursor}/{source.Metadata}/{source.Scale}");
   Check(source.AttackRandom==0x4321&&source.DefenseRandom==0x9876,"Partner rescan consumed RNG.");
   if(!side)Check(source.PlayerAction==41,"Source player-side quirk was changed.");vectors++;
   if(rows.Count<36||!present&&source.Action==41)rows.Add(new{id,side,slot,roster,ki,cursor,card,listOwner,Present=present,source.Action,source.Cursor});
  }
  var fights=new List<object>();var pictures=new List<object>();
  foreach(var encounter in new[]{78,79,80,104,105}){
   var id=encounter is 79 or 104?46:43;var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=16;g.State.X=896;g.State.Y=2048;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(c.Data,66,1,25)];
   var hero=g.State.Party[0];hero.Hp=hero.MaxHp=60000;hero.Bp=50000;g.BeginBattle(encounter);
   foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=50000;e.Attack=e.Defense=1;e.Style=0;e.Ki=0;}
   int index=g.State.Battle.Enemies.FindIndex(e=>e.Id==id);var actor=g.State.Battle.Enemies[index];actor.Ki=300;actor.Attack=5;actor.Defense=8;actor.Style=5;
   actor.ActionCursor=(byte)Enumerable.Range(0,6).First(cursor=>{var a=actor.ToRecord(c.Data);a.ActionCursor=(byte)cursor;return PcEnemyActions.Resolve(c.Data,a,1).ActionId==41;});
   g.State.AttackRandom=1;g.State.Hand[0]=new(1,8,0);var entry=g.Save();File.WriteAllText(Path.Combine(output,$"encounter-{encounter}-entry.pcsave.json"),entry);var restored=PcSession.Restore(c,entry);var order=new PcOrder(0,0,0,g.BattleOrderTargets(0,0,0).First());g.CommitRound([order]);restored.CommitRound([order]);Check(g.Save()==restored.Save(),"Saved pending round diverged.");
   var moves=g.State.Battle!.Events.Where(e=>e.EnemyActor&&e.Actor==index&&e.Kind==PcBattleEventKind.Damage).ToArray();Check(moves.Length>0,"Selected enemy did not attack.");
   Check(encounter==78?moves[0].Action==41:moves.All(e=>e.Action!=41),"Missing partner still used Purple Comet or intact pair lost it.");
   Check((g.State.Battle.NativeSkills?.Values.Any(v=>v.EnemyAttacks&&v.Action==41)==true)==(encounter==78),"Incorrect Comet movie was queued.");
   var request=g.State.Battle.NativeSkills!.Values.First(v=>v.EnemyAttacks&&v.Enemy==index);
   var sourceActor=request.Enemies.Single(v=>v.Index==request.Enemy).Record.ToRecord();var sourceTarget=request.Party.Single(v=>v.Index==request.Player).Record.ToRecord();
   var calculation=PcReferenceCombat.Calculate(rom,sourceActor,sourceTarget,encounter,request.Result.Staged,request.Result.Latch,request.Result.Modifier,request.Result.RepeatCount,true);
   var flags=ActionPropertyFlagConsumer.Apply(c.Data.Actions.Single(v=>v.Id==request.Action).Flags,calculation.Hits,calculation.Rank);
   Check((request.Result.Hits,request.Result.Rank,request.Result.Damage)==(flags.HitCount,flags.Rank,calculation.Damage),"Replacement damage differs from original calculation.");
   if(encounter!=78)Check(request.Result.Modifier==0,"Reselection recalculated the original pre-Comet scale.");
   var spent=g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Actor==index&&v.Kind==PcBattleEventKind.Damage).Sum(v=>c.Data.Actions.Single(a=>a.Id==v.Action).KiCost);
   Check(actor.Ki-spent==g.State.Battle.Enemies[index].Ki,"Replacement Ki cost was charged incorrectly.");
   File.WriteAllText(Path.Combine(output,$"encounter-{encounter}-after.pcsave.json"),g.Save());
   g.BeginBattlePresentation();
   for(int tick=0;tick<=80;tick++){
    if(tick is 0 or 24 or 80){var save=g.Save();var frame=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));Check(save==g.Save(),"Replacement drawing changed state.");var reload=PcSession.Restore(c,save);Check(PcBattleUiRenderer.Render(reload,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(frame),"Saved replacement picture differs.");var name=$"encounter-{encounter}-tick-{tick}";File.WriteAllText(Path.Combine(output,name+".pcsave.json"),save);File.WriteAllBytes(Path.Combine(output,name+".rgba"),frame);pictures.Add(new{Label=name,Encounter=encounter,Tick=tick,Sha256=Convert.ToHexString(SHA256.HashData(frame))});}
    if(g.BattlePresentationActive)g.TickBattlePresentation();else if(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.BeginBattlePresentation();
   }
   fights.Add(new{Encounter=encounter,Actor=id,Actions=moves.Select(e=>e.Action).ToArray(),ExactSavedFuture=true});
  }
  var result=new{Passed=true,Checks=checks,Vectors=vectors,Fights=fights,Pictures=pictures,SourceObservations=rows,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true,NoOriginalRuntime=true};File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return new{result.Passed,result.Checks,result.Vectors,Fights=fights.Count};
 }
}
