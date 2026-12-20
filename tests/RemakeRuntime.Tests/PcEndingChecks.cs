using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
internal static class PcEndingChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var setup=0;var ai=0;var ticks=0;var futures=0;var guards=0;var rounds=0;var victories=0;var losses=0;var itemUses=0;
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Ending canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Ending exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid ending save accepted");}
        foreach(var mask in Enumerable.Range(0,256))foreach(var form in new[]{57,59})foreach(var missing in new[]{false,true})
        {
            var party=Enumerable.Range(0,8).Where(i=>!missing||i!=0).Select(i=>new BattleRecord{CardId=(byte)(i==0?form:15),OriginalRosterIndex=(byte)i,SlotFlags=(byte)((mask&(1<<i))!=0?192:128)}).Reverse().ToArray();
            var expected=PcReferenceCombat.EndingSetup(rom,party);var actual=PcEndingRules.Initialize(party);Check(actual==expected.Mask&&party.Select(p=>p.SlotFlags).SequenceEqual(expected.Flags),"Original ending survivor mask/non-SS Vegeta readiness rule");setup++;
        }
        foreach(byte card in new byte[]{1,4,8})foreach(byte mode in new byte[]{0,5})foreach(var ki in new[]{0,10,23,50,95,180})foreach(byte cursor in new byte[]{0,2,5})foreach(byte flags in new byte[]{0,16,128,240})foreach(var hp in new[]{1,193,511})foreach(var maxKi in new[]{0,189,999})
        {
            var p=new BattleRecord{CardId=59,CurrentHp=hp,MaxHp=800,MaxKi=maxKi,SlotFlags=192};var a=data.CreateActor(75);a.CardAttack=card;a.Mode=mode;a.CurrentKi=ki;a.ActionCursor=cursor;var state=flags;var actual=PcOptionalVegetaActions.Resolve(data,a,[p],7,ref state);
            var expected=PcReferenceCombat.EnemyAction(rom,75,card,mode,a.CurrentHp,ki,cursor,7,players:[p],adaptiveFlags:flags,maxHp:a.MaxHp);
            Check((actual.ActionId,actual.Metadata,actual.Scale,a.ActionCursor,a.Control,state)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.ResolverFlags),$"Original optional AI card{card}/mode{mode}/ki{ki}/cursor{cursor}/flags{flags}/hp{hp}/maxKi{maxKi}: {actual}/flags{state} vs{expected}");ai++;
        }
        var parent=File.ReadAllText(PcCapturePaths.State(content,output,"final-6-outcome"));var g=PcSession.Restore(content,parent);Check(g.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.EndingRequest,Ending:null},"Retained native final victory resumes exact ending request");
        var stats=Json(g.State.Party.Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Experience)));var stock=Json(g.State.Inventory);var bench=Json(g.State.StoredParty);
        Step(g,s=>s.TickStory());Check(g.State.Story!.FinalFrieza!.Ending is{Mask:1,Counter:0},"Actual Goku-only survivor mask enters first native ending");
        Reject(g,s=>s.Story!.FinalFrieza!.Ending!.Mask=256);Reject(g,s=>s.Story!.FinalFrieza!.Ending!.Counter=-1);Reject(g,s=>s.Story!.FinalFrieza!.Ending!.HeroX=999);Reject(g,s=>s.LateFriezaField=null);Reject(g,s=>s.Story!.FinalFrieza!.InitialPartyCount=0);Reject(g,s=>s.Story!.FinalFrieza!.Rewarded=false);Reject(g,s=>s.Story!.FinalFrieza!.Ending!.OptionalOpponent=new(){Id=75,Hp=0});
        void AdvanceTo(PcSession play,int target)
        {
            while(play.State.Story!.FinalFrieza!.Ending!.Counter<target)
            {
                var count=Math.Min(64,target-play.State.Story.FinalFrieza.Ending.Counter);Step(play,s=>{for(var i=0;i<count;i++)s.TickStory();});ticks+=count;
            }
        }
        foreach(var counter in new[]{256,1024,4608,7900}){AdvanceTo(g,counter);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"ending-first-{counter}.rgba"),PcEarlyStoryRenderer.Render(g));File.WriteAllText(PcCapturePaths.State(content,output,$"ending-first-{counter}"),g.Save());}
        AdvanceTo(g,PcEndingRules.NormalEnd-1);Step(g,s=>s.TickStory());ticks++;Check(g.State.Story!.FinalFrieza!.Ending is{Phase:PcEndingPhase.EndReveal,Counter:0},"No ready Vegeta reaches ordinary end-card reveal");
        AdvanceTo(g,PcEndingRules.RevealTicks);Check(g.State.Story!.FinalFrieza!.Ending!.Phase==PcEndingPhase.EndCard&&!g.StoryNeedsTicks,"Original END card remains stopped rather than restarting field/campaign");
        Check(Json(g.State.Party.Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Experience)))==stats&&Json(g.State.Inventory)==stock&&Json(g.State.StoredParty)==bench,"Normal ending preserves actual fighter resources/XP,inventory and stored party");
        Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(data.Ending.EndCard)),"Native terminal END card uses the retained original pixels");File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"ending-normal-end.rgba"),PcEarlyStoryRenderer.Render(g));File.WriteAllText(PcCapturePaths.State(content,output,"ending-normal-end"),g.Save());
        Reject(g,s=>s.Story!.FinalFrieza!.Ending!.Phase=PcEndingPhase.OptionalBattle);Reject(g,s=>s.Story!.FinalFrieza!.Ending!.Counter--);
        var art=PcSession.Restore(content,parent);Step(art,s=>s.TickStory());art.State.Story!.FinalFrieza!.Ending!.Mask=191;AdvanceTo(art,3250);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"ending-source-art-3250.rgba"),PcEarlyStoryRenderer.Render(art));
        var optional=PcSession.Restore(content,parent);var vegeta=optional.State.Party.Single(p=>p.Curve==7);var cached=optional.State.StoredParty.Single(p=>p.Curve==7);vegeta.Hp=cached.Hp;vegeta.Ki=cached.Ki;vegeta.Bp=cached.Bp;vegeta.BodyFlags=192;
        var before=Json(optional.State.Party.Where(p=>p.Curve!=7).Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Experience)));var vegetaBefore=Json(vegeta);
        Step(optional,s=>s.TickStory());Check(optional.State.Story!.FinalFrieza!.Ending!.Mask==129,"Declared ready-Vegeta component unlocks the source optional branch");
        foreach(var counter in new[]{7900,9000,10560}){AdvanceTo(optional,counter);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"ending-optional-scene-{counter}.rgba"),PcEarlyStoryRenderer.Render(optional));}AdvanceTo(optional,PcEndingRules.OptionalEnd-1);Step(optional,s=>s.TickStory());ticks++;
        Check(optional.State.Battle is{Encounter:111,Round:1,Enemies.Count:1}&&optional.State.Battle.Enemies[0] is{Id:75,Hp:1500,Ki:180}&&optional.State.Party.All(p=>p.Curve!=7),"Native ending removes only ready Vegeta and creates fresh75 optional battle");
        Check(Json(optional.State.StoredParty.Single(p=>p.Curve==7))==vegetaBefore&&Json(optional.State.Party.Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Experience)))==before,"Optional initialization stores actual Vegeta and preserves remaining injured survivors");
        string? actualVictory=null;var entry=optional.Save();File.WriteAllText(PcCapturePaths.State(content,output,"ending-optional-battle"),entry);
        Reject(optional,s=>s.Battle!.EnemyAdaptiveFlags=1);Reject(optional,s=>s.Story!.FinalFrieza!.Ending!.Counter--);Reject(optional,s=>s.Battle!.Enemies[0].Id=15);
        void Round(PcSession play)
        {
            var chosen=play.PlanningPlayers.OrderByDescending(i=>play.State.Party[i].Bp).Take(5).ToArray();var cards=Enumerable.Range(0,5).OrderByDescending(i=>play.State.Hand[i].Attack).ToList();var orders=new List<PcOrder>();
            foreach(var p in chosen){var c=play.State.Party[p].Curve==0?cards.FirstOrDefault(c=>play.State.Hand[c].Style==5,cards[0]):cards[0];var skill=play.AvailableSkills(p,c).Where(x=>x>=0).OrderByDescending(x=>data.ResolveAction(play.State.Party[p].Id,x,play.State.Hand[c].Attack).Scale).First();orders.Add(new(p,c,skill,play.BattleOrderTargets(p,c,skill).First()));cards.Remove(c);}
            Step(play,s=>s.CommitRound(orders));rounds++;while(play.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(play,s=>s.AdvanceEvent());
        }
        for(var variant=0;variant<3;variant++)
        {
            var play=PcSession.Restore(content,entry);if(variant!=0)play.State.TestAssisted=true;if(variant==1){play.State.Battle!.Enemies[0].Hp=1;play.State.Battle.Enemies[0].Bp=1;}
            if(variant==2){play.State.Inventory.Add(new(6,0));for(var i=0;i<4;i++)play.State.Inventory.Add(new(8,0));}
            var inventoryBefore=play.State.Inventory.Count;var xp=play.State.Party.Select(p=>p.Experience).ToArray();
            for(var r=0;play.State.Phase==PcPhase.Battle;r++)
            {
                Check(r<128,"Optional native battle reaches actual outcome");var target=play.PlanningPlayers.FirstOrDefault(i=>play.State.Party[i].Curve==0,-1);
                for(var uses=0;target>=0&&uses<24;uses++)
                {var p=play.State.Party[target];var slot=Enumerable.Range(0,play.State.Inventory.Count).FirstOrDefault(i=>play.BattleItemTargets(i).Contains(target)&&((play.State.Inventory[i].Id is 0 or 1 or 2 or 8)&&p.Hp<p.MaxHp*3/4||(play.State.Inventory[i].Id is 3 or 4)&&p.Ki<p.MaxKi/4||play.State.Inventory[i].Id is 5 or 6),-1);if(slot<0)break;Step(play,s=>s.UseBattleItem(slot,target));itemUses++;}Round(play);
            }
            if(play.State.Phase==PcPhase.Defeat){losses++;Check(variant!=1,"Small foe component wins optional battle");}
            else
            {var count=play.State.Inventory.Count;Step(play,s=>PcBattleDropChecks.FinishVictory(s));Check(play.State.Story!.FinalFrieza!.Ending is{Phase:PcEndingPhase.SecondEndingRequest,OptionalOpponent.Hp:0}&&play.State.Battle is null,"Actual optional win requests original scene12");Check(play.State.Party.Select(p=>p.Experience).SequenceEqual(xp)&&play.State.Inventory.Count==count,"Zero-XP optional win grants no fabricated item/XP reward");victories++;actualVictory??=play.Save();}
            Check(play.State.Inventory.Count<=inventoryBefore,"Optional combat never invents supplies");File.WriteAllText(PcCapturePaths.State(content,output,$"ending-optional-{variant}-outcome"),play.Save());
        }
        Check(actualVictory is not null,"At least one optional component reached an actual victory");
        File.WriteAllText(PcCapturePaths.State(content,output,"ending-optional-victory"),actualVictory!);
        var kiPlay=PcSession.Restore(content,entry);kiPlay.State.Battle!.Enemies[0].Style=5;kiPlay.State.Battle.Enemies[0].Ki=50;Round(kiPlay);Check(kiPlay.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Action==29)&&kiPlay.State.Battle.Enemies[0].Ki<50,"Actual optional adaptive Galick Gun event spends Ki");File.WriteAllText(PcCapturePaths.State(content,output,"ending-optional-galick"),kiPlay.Save());
        return [$"Independent first ending: {setup} source survivor masks,{ai} pure optional AI comparisons,{ticks} native ending ticks,{rounds} optional normal/component rounds,{itemUses} actual item uses,{victories} optional victories,{losses} defeats,{guards} malformed guards and{futures} exact saved futures pass.","Original first-credits art/typed staff roll/parallax/actors and normal END card now run natively; ready SS Goku/Vegeta unlocks optional75 without healing. Optional win requests second ending12,which remains unfinished. Native movie event timing,color effects,full presentation/audio/input/RNG,earned whole campaign andall53 acceptance remain open. Ready/HP/supply components are not earned campaign evidence;no source CPU/emulator core executes."];
    }
}
