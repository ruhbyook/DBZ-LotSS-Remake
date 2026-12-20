using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcNailChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var pages=0;var rounds=0;var ai=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var clone=PcSession.Restore(content,save);Check(clone.Save()==save,"Canonical Nail save");action(g);action(clone);Check(g.Save()==clone.Save(),"Exact Nail saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Nail state accepted");}
        foreach(var type in new[]{29,39,40,7})foreach(var pose in type==7?new[]{2,3,4,5}:new[]{0,1})
        {
            var id=data.Nail.Art(type,pose);var image=content.Image(id);var actual=new byte[256*224*4];var pixels=content.Pixels(id);
            for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++)pixels.AsSpan((y*image.Width+x)*4,4).CopyTo(actual.AsSpan(((112-image.OriginY+y)*256+128-image.OriginX+x)*4,4));
            Check(actual.SequenceEqual(PcNailReference.Actor(rom,type,pose)),"Nail/Frieza/fallen/orb pixels match independent original OAM writer andpalette");
        }
        var nail=PcGuruReference.Construct(rom,8,36);Check((data.Guru.Nail!.Id,data.Guru.Nail.Level,data.Guru.Nail.Hp,data.Guru.Nail.Ki,data.Guru.Nail.Bp,data.Guru.Nail.Experience)==(nail.Id,nail.Level,nail.Hp,nail.Ki,(long)nail.Bp,nail.Xp),"Native30 fixed Nail construction keeps requested-level XP without inventing displayed level36");
        Check(data.Actor(78) is{Level:40,Hp:850,Ki:360,Bp:400000,Experience:0}&&data.Actor(78).Skills.Length==1,"Frieza78 uses physical-only original actor,not main-story Frieza AI");
        foreach(var attack in Enumerable.Range(1,9))foreach(var mode in new byte[]{0,5})foreach(var cursor in new byte[]{0,1,5})
        {
            var expected=PcReferenceCombat.EnemyAction(rom,78,(byte)attack,mode,850,360,cursor,1,maxHp:850);var actual=data.ResolveEnemyAction(78,0,(byte)attack,mode);
            Check((actual.ActionId,actual.Metadata,actual.Scale)==(expected.Action,expected.Metadata,expected.Scale)&&expected.Action==0,"Original Frieza78 physical-only action/side-data");ai++;
        }
        var source=new OriginalEffectData(rom);var rule=Convert.FromHexString("AD5216C9069008AD700109018D7001");for(var i=0;i<rule.Length;i++)Check(source.ReadByte(0x03D25D+i)==rule[i],"Original native68 checks zero-based planning counter>=6,not sixth round completed");
        foreach(var round in new[]{1,2,6,7,128,129,130,255,256,257,300})Check(PcNailRoundRules.PlanningCounter(round)==PcNailReference.PlanningCounter(round),"Original planning callback counter saturates at128 ratherthan wrapping on long fights");
        var pending=PcSession.LoadSave(content,File.ReadAllText(PcCapturePaths.State(content,output,"summoning-0-guru-request"))).Save();
        for(var variant=0;variant<5;variant++)
        {
            var g=PcSession.Restore(content,pending);g.State.StoryFlags.Remove("quest:0");g.State.StoryFlags.Remove("quest:25");if(variant is 2 or 4)g.State.StoryFlags.Add("quest:25");
            var waiting=Json(g.State.Party);var storedGoku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;var inventory=Json(g.State.Inventory);var oldXp=Json(g.State.Party.Select(p=>p.Experience));
            var seen=new HashSet<PcNailPhase>();var ticks=0;Step(g,x=>x.TickStory());
            while(g.State.Story!.Nail!.Phase!=PcNailPhase.Battle)
            {
                Check(++ticks<650,"Guru/Nail cutaway eventuallystarts original battle");var n=g.State.Story.Nail!;
                if(variant==0&&seen.Add(n.Phase))
                {
                    File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"nail-{n.Phase}.rgba"),PcEarlyStoryRenderer.Render(g));
                    Reject(g,s=>s.Story!.Nail!.Timer=999);Reject(g,s=>s.X++);
                }
                if(n.Phase==PcNailPhase.FriezaDialogue)
                {
                    var house=g.VisibleObjects.Where(o=>o.Image is not null&&Math.Abs(o.X-896)<64&&Math.Abs(o.Y-512)<64).First();var houseArt=$"field/object/1/16/{house.Type}";var image=content.Image(houseArt);var pixels=content.Pixels(houseArt);var rendered=PcEarlyStoryRenderer.Render(g);var found=false;
                    for(var py=0;py<image.Height&&!found;py++)for(var px=0;px<image.Width&&!found;px++){var at=(py*image.Width+px)*4;var x=house.X-image.OriginX+px-768;var y=house.Y-image.OriginY+py-424;if(pixels[at+3]==0||y>=108||(uint)x>=256||(uint)y>=224)continue;Check(pixels.AsSpan(at,4).SequenceEqual(rendered.AsSpan((y*256+x)*4,4)),"Guru's existing static house object appears behind the cutaway fighters");found=true;}Check(found,"Guru house has an uncovered visible pixel");
                }
                if(n.Phase==PcNailPhase.Flight)
                {
                    var picture=PcEarlyStoryRenderer.Render(g);var retained=content.Pixels(data.Nail.FlightFrames[n.Frame]);
                    Check(picture.Length==256*239*4&&picture.AsSpan(0,retained.Length).SequenceEqual(retained),"Fixed-flight order retains all original media rows and restores the lower caption border");
                }
                if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}else Step(g,x=>x.TickStory());
                if(g.State.Story.Nail.Phase!=PcNailPhase.Battle)Check(Json(g.State.Party)==waiting&&Json(g.State.Inventory)==inventory,"Fixed cutaways do not mutate waiting party orballs");
            }
            Check(g.State.Battle?.Encounter==87&&g.State.Battle.Enemies.Single().Id==78&&g.State.Party.Single().Id==34,"Native30 requests original Nail/Frieza encounter87");
            Check(Json(g.State.Story.Nail.WaitingParty)==waiting&&g.State.Story.Nail.WaitingParty.All(p=>g.State.StoredParty.Any(s=>s.Curve==p.Curve&&s.Hp==p.Hp&&s.Ki==p.Ki&&s.Experience==p.Experience)),"Original waiting records stored atbattle entry without resetting their resources");
            var stored=Json(g.State.StoredParty);var nailXp=g.State.Party[0].Experience;
            void Drain(){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
            void Round(){var card=Enumerable.Range(0,5).Where(c=>g.AvailableSkills(0,c).Contains(0)).OrderByDescending(c=>g.State.Hand[c].Attack).First();Step(g,x=>x.CommitRound([new(0,card,0,x.BattleOrderTargets(0,card,0).First())]));Drain();rounds++;}
            Round();
            if(variant==0){while(g.State.Phase==PcPhase.Battle){Check(rounds<150,"Nail physical-only battle reaches a real outcome");Round();}}
            else
            {
                // Explicit terminal components isolate both sides of the source
                // round threshold. One real unmodified round ran first.
                g.State.Battle!.Round=variant is 1 or 3?6:7;g.State.Battle.Events.Clear();g.State.Battle.SkillVisuals=null;g.State.Battle.NativeSkills=null;g.State.Battle.NativeActionCompletions=null;g.State.Battle.Hud=null;g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;
                if(variant is 1 or 2){g.State.Battle.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;}
                else{g.State.Party[0].Hp=0;g.State.Phase=PcPhase.Defeat;}
            }
            var won=g.State.Phase==PcPhase.Victory;var expectedBonus=g.State.Battle!.Round-1>=6;var hp=g.State.Party[0].Hp;var ki=g.State.Party[0].Ki;var savedHand=Json(g.State.Hand);var savedRandom=(g.State.AttackRandom,g.State.DefenseRandom);
            if(won)Step(g,x=>PcBattleDropChecks.FinishVictory(x));else{Check(g.CanReturnFromNailLoss,"Nail defeat offers story continuation");Step(g,x=>x.CompleteNailLoss());}
            Check(g.State.Party[0].Hp==hp&&g.State.Party[0].Ki==ki&&g.State.Party[0].Experience==nailXp&&g.State.Party[0].Level==25,"Nail outcome retains actual HP/Ki/XP;no zero-XP level scan orfake one-HP revival");
            var bursts=0;var postTicks=0;
            while(g.State.Story.Nail.Phase!=PcNailPhase.ReturnCaptionRequest)
            {
                Check(++postTicks<430,"Nail aftermath reaches nextcaption request");var n=g.State.Story.Nail;
                if(n.Phase is PcNailPhase.BurstShake or PcNailPhase.BurstOrbs)bursts++;
                if(variant==2&&n.Phase==PcNailPhase.BurstOrbs&&n.Timer is 1 or 9 or 17)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"nail-burst-{n.Timer}.rgba"),PcEarlyStoryRenderer.Render(g));
                if(variant==0&&seen.Add(n.Phase))File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"nail-{n.Phase}.rgba"),PcEarlyStoryRenderer.Render(g));
                if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}else Step(g,x=>x.TickStory());
            }
            var final=g.State.Story.Nail;Check(final.NextCaption==24&&final.BallsRemoved&&g.QuestFlag(0)==expectedBonus,"Native68 original zero-based six counter bonus andretained caption24 request");
            Check(g.State.Inventory.All(i=>i.Id is <33 or >39)&&g.State.Inventory.Count==JsonSerializer.Deserialize<List<PcInventoryItem>>(inventory)!.Count-7,"Each original numbered ball removed once without consuming other supplies");
            Check((bursts>0)==(variant is 2 or 4)&&bursts is 0 or 84,"Original timed-cave flag alone selects native31 shake/four-orb effect");
            Check(Json(g.State.StoredParty)==stored&&Json(g.State.StoredParty.Single(p=>p.Curve==0))==storedGoku&&Json(g.State.StoredGravityWins!)==gravity&&g.State.Zeni==zeni,"Nail fight/aftermath keeps stored Goku,waiting earned records,gravity counters andZeni");
            Check(Json(g.State.Hand)==savedHand&&(g.State.AttackRandom,g.State.DefenseRandom)==savedRandom,"Aftermath does not redraw/reset battle hand orRNG");
            Reject(g,s=>s.Story!.Nail!.RoundIndex=129);Reject(g,s=>s.StoryFlags.Add("quest:33"));
            Reject(g,s=>s.Story!.Nail!.BallsRemoved=false);Reject(g,s=>s.Story!.Nail!.NextCaption=25);Reject(g,s=>s.Story!.Nail!.Outcome!.Hp++);
            File.WriteAllText(PcCapturePaths.State(content,output,$"nail-{variant}-return-caption-request"),g.Save());
        }
        return [$"Independent Guru/Nail chapter:5 natural/controlled outcome routes,{ai} pure-source Frieza action cases,10 original OAM/palette rasters,220 fixed-flight frames,{rounds} actual rounds,{pages} dialogue confirmations,{guards} malformed guards and{futures} canonical saved futures pass. Native defeat returns without revival,original zero-XP Nail stats remain,balls debit once andzero-based round>=6 controls quest0.","Waiting-party/stored Goku andten gravity counters persist. The source-checked Dende/earlier assisted ancestors andfour explicit terminal round/KO components are not earned whole-campaign acceptance. Native31 sound,full original fades/choreography/audio,caption24/following Dende return,Porunga,later Frieza/finale/endings andall53 full acceptance requirements remain unfinished. No new package orplayer files/window/audio changes;runtime requires no ROM/core."];
    }
}
