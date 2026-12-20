using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcNamekChaseChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var pure=0;var futures=0;var guards=0;var rounds=0;var pages=0;var movement=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Chase canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Chase exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed chase save accepted");}
        var source=new OriginalEffectData(rom);var encounters=new OriginalFieldEncounterData(source);
        foreach(var count in new[]{0,2,3,4,5,255})foreach(var repeat in Enumerable.Range(0,4))foreach(var clock in new[]{0,1,255})foreach(var started in new[]{false,true})foreach(var arrived in new[]{false,true})foreach(var low in new[]{0,2,14})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,24);m.WriteByte(0x1BC,1);m.WriteByte(0xD8B,1);m.WriteByte(0xD8A,255);m.WriteByte(0xAA,0);m.WriteByte(0x170,started?1:0);m.WriteByte(0x171,arrived?1:0);m.WriteByte(0x1B0,count);m.WriteByte(0x1B1,repeat);m.WriteByte(0x4F,clock);m.WriteByte(0x51,low);
            var expected=new OriginalFieldEncounters(encounters,m).ExecuteTick();var request=PcNamekChaseRules.Request(count,repeat,(byte)clock,started,arrived);
            Check(request==(expected.Script??0),"Source chase threshold,independent field parity,quest8 and fourth request");
            Check(request==0?m.ReadByte(0x1B0)==((count+1)&255)&&m.ReadByte(0x1B1)==repeat:request==63?m.ReadByte(0x1B0)==0&&m.ReadByte(0x1B1)==0:m.ReadByte(0x1B0)==count&&m.ReadByte(0x1B1)==repeat+1,"Original counts ordinary requests rather than wins and resets only fourth request");pure++;
        }
        var original=File.ReadAllText(PcCapturePaths.State(content,output,"guards-0-outcome"));var g=PcSession.Restore(content,original);
        void Arm(PcSession s,int count,int repeat)
        {s.State.FieldEncounterInitialized=true;s.State.ChaseField=new(){Encounters=count,Repeats=repeat,Counter=1};s.State.Ticks&=~1L;s.State.FieldClockOffset=0;s.State.FrameCounterOffset=unchecked((ushort)(1-s.State.Ticks));s.State.EncounterDelay=0;s.State.EncounterRate=15;s.State.Region=1;}
        void Contact(PcSession s){Step(s,x=>x.Move(0,1));Check(s.State.Story?.Chase is not null,"Ordinary movement services armed source encounter gate");}
        void Round(PcSession s,bool strong=false)
        {
            while(s.EncounterIntroductionActive)Step(s,x=>{if(x.EncounterIntroductionReady)x.ConfirmEncounterIntroduction();else x.TickEncounterIntroduction();});
            var p=s.PlanningPlayers.First(i=>s.State.Party[i].Curve==2);var card=Enumerable.Range(0,5).OrderByDescending(i=>strong?s.State.Hand[i].Attack:s.State.Hand[i].Defense).First();
            var players=strong?s.PlanningPlayers.OrderByDescending(i=>s.State.Party[i].Bp).Take(5).ToArray():new[]{p};var cards=Enumerable.Range(0,5).OrderByDescending(i=>s.State.Hand[i].Attack).ToArray();
            var orders=players.Select((player,i)=>new PcOrder(player,strong?cards[i]:card,0,0)).ToArray();
            orders=orders.Select(o=>{var legal=s.BattleOrderTargets(o.Player,o.Card,o.Skill);return o with{Target=legal.Contains(o.Target)?o.Target:legal.First()};}).ToArray();Step(s,x=>x.CommitRound(orders));rounds++;while(s.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(s,x=>x.AdvanceEvent());while(s.State.Story?.Chase?.Phase==PcNamekChasePhase.EscapeEntry)Step(s,x=>x.TickStory());
        }
        // Actual encounter request and a normal round; the later threshold is
        // a declared counter component so no long grinding/replay is hidden.
        var ordinary=PcSession.Restore(content,original);Arm(ordinary,0,0);Step(ordinary,x=>x.Move(0,1));Check(ordinary.State.Battle is not null&&ordinary.State.Story is null&&ordinary.State.ChaseField!.Encounters==1,"Ordinary map24 encounter increments01B0 once");Round(ordinary);Check(ordinary.State.ChaseField!.Encounters==1,"Combat rounds do not increment field encounter count");
        File.WriteAllText(PcCapturePaths.State(content,output,"chase-ordinary-round"),ordinary.Save());
        var stored=Json(g.State.StoredParty);var gravity=Json(g.State.StoredGravityWins!);var supplies=Json(g.State.Inventory);var xp=Json(g.State.Party.Select(p=>p.Experience));
        for(var sequence=1;sequence<=3;sequence++)
        {
            Arm(g,3,sequence-1);Contact(g);Check(g.State.Story!.Chase!.Sequence==sequence&&g.State.Battle is{Encounter:89,Round:1}&&g.State.ChaseField!.Encounters==0,"Fresh repeat chase battle resets ordinary count");
            Reject(g,s=>s.Story!.Chase!.Sequence=4);Reject(g,s=>s.ChaseField!.Repeats=0);Reject(g,s=>s.Story!.Chase!.OriginX++);Reject(g,s=>s.Story!.Chase!.StepsY=1);Reject(g,s=>s.Story!.Chase!.Rounds=1);
            Round(g);Check(g.State.Story!.Chase is{Phase:PcNamekChasePhase.Escape,Rounds:1,Opponent.Hp:>0}&&g.State.Dialogue?.Script==274&&g.State.Battle is null,"Living runner exits after exactly one completed normal round");
            File.WriteAllText(PcCapturePaths.State(content,output,$"chase-{sequence}-escape"),g.Save());while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}while(g.State.Story?.Chase?.Phase==PcNamekChasePhase.EscapeReturn)Step(g,x=>x.TickStory());
            Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&g.State.ChaseField is{Encounters:0}&&g.State.ChaseField.Counter==g.FrameCounter&&g.State.ChaseField.Repeats==sequence,"Repeat escape returns saved field control and preserves the complete original51");
            Check(Json(g.State.StoredParty)==stored&&Json(g.State.StoredGravityWins!)==gravity&&Json(g.State.Inventory)==supplies&&Json(g.State.Party.Select(p=>p.Experience))==xp,"No false chase XP/drop/healing or unrelated stored resource changes");
            File.WriteAllText(PcCapturePaths.State(content,output,$"chase-{sequence}-field"),g.Save());
        }
        var afterRepeats=g.Save();
        // Actual fourth appearance has no combat round. It retains living100,
        // reads original two-page279,then runs native3B, graphics upload and the32-tick wait.
        Arm(g,3,3);Contact(g);while(g.State.Story?.Chase?.Phase==PcNamekChasePhase.LeadEntry)Step(g,x=>x.TickStory());Check(g.State.Story!.Chase is{Sequence:4,Phase:PcNamekChasePhase.LeadAway,Rounds:0,Opponent.Hp:1500}&&g.State.ChaseField is{Repeats:0,Encounters:0}&&g.State.Dialogue?.Script==279,"Fourth source request resets counters and introduces Frieza before any round");
        Reject(g,s=>s.Story!.Chase!.Opponent!.Hp=0);Reject(g,s=>s.Story!.Chase!.Rounds=1);Reject(g,s=>s.Story!.Chase!.Remaining=1);Reject(g,s=>s.ChaseField!.Repeats=3);
        while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
        var phases=new HashSet<PcNamekChasePhase>();while(g.State.Story?.Chase is{} n)
        {
            Check(movement<1100,"Lead-away movement completes");if(phases.Add(n.Phase)){Reject(g,s=>s.Story!.Chase!.StepsX++);Reject(g,s=>s.Story!.Chase!.Remaining=9999);}
            Step(g,x=>x.TickStory());movement++;
        }
        Check(g.State.PendingFieldScript==63&&g.State.ChaseField is{FollowingRequested:true,Repeats:0,Encounters:0}&&g.State.Battle is null&&g.State.Phase==PcPhase.Field&&!g.State.Flying&&g.State.Facing==1&&g.State.X is >=2173 and<=2179&&g.State.Y is>=2685 and<=2691&&!g.QuestFlag(22)&&!g.QuestFlag(23),"Native3B fixed flight,source wait and released next group85 field request");
        Check(Json(g.State.StoredParty)==stored&&Json(g.State.StoredGravityWins!)==gravity&&Json(g.State.Inventory)==supplies&&Json(g.State.Party.Select(p=>p.Experience))==xp,"Fourth introduction/relocation gives no invented combat reward");
        Reject(g,s=>s.ChaseField!.Encounters=1);Reject(g,s=>s.X+=4);Reject(g,s=>s.Flying=true);Reject(g,s=>s.ChaseField!.Counter=2);Reject(g,s=>s.PendingFieldScript=null);Reject(g,s=>s.ChaseField!.Repeats=4);
        File.WriteAllText(PcCapturePaths.State(content,output,"chase-following85-request"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"chase-following85-field.rgba"),PcFieldRenderer.Render(g));
        // Explicit early-KO and player-defeat components preserve both outcomes.
        var early=PcSession.Restore(content,original);Arm(early,3,0);Contact(early);early.State.TestAssisted=true;early.State.Battle!.Enemies[0].Hp=1;early.State.Battle.Enemies[0].Bp=1;Round(early,true);File.WriteAllText(PcCapturePaths.State(content,output,"chase-early-counter-outcome"),early.Save());Check(early.State.Phase==PcPhase.Victory,$"Controlled runner1HP/1BP is a true victory: {early.State.Phase},GohanHP{early.State.Party.Single(p=>p.Curve==1).Hp}");var before=Json(early.State.Party.Select(p=>p.Experience));Step(early,x=>PcBattleDropChecks.FinishVictory(x));Check(early.State.Story is null&&early.State.Phase==PcPhase.Field&&before==Json(early.State.Party.Select(p=>p.Experience)),"Early runner victory stays zeroXP and skips escape message");File.WriteAllText(PcCapturePaths.State(content,output,"chase-early-victory"),early.Save());
        var defeat=PcSession.Restore(content,original);Arm(defeat,3,0);Contact(defeat);defeat.State.Party.Single(p=>p.Curve==1).Hp=0;Round(defeat,true);Check(defeat.State.Phase==PcPhase.Defeat&&defeat.State.Story?.Chase is not null,"Map24 chase Gohan KO retains real defeat despite living Piccolo");File.WriteAllText(PcCapturePaths.State(content,output,"chase-defeat"),defeat.Save());
        var normalDefeat=PcSession.Restore(content,original);normalDefeat.State.Party.Single(p=>p.Curve==1).Hp=0;normalDefeat.BeginBattle(75);Round(normalDefeat,true);Check(normalDefeat.State.Phase==PcPhase.Defeat,"Map24 ordinary combat uses same original Gohan defeat callback");
        // Independent counters survive room caching and malformed saves reject.
        var roomGame=PcSession.Restore(content,afterRepeats);var room=content.Data.Rooms.First(r=>r.ExteriorMap==24);Step(roomGame,x=>x.EnterRoom(room.Door));Step(roomGame,x=>x.ExitRoom());Check(roomGame.State.ChaseField is{Repeats:3,Encounters:0},"Room reload preserves global chase counters");
        Reject(roomGame,s=>s.ChaseField!.Encounters=-1);Reject(roomGame,s=>s.ChaseField!.Encounters=256);Reject(roomGame,s=>s.ChaseField!.Repeats=4);
        var suppressed=PcSession.Restore(content,original);Arm(suppressed,5,2);suppressed.State.Ticks=64;suppressed.State.StoryFlags.Add("quest:8");Step(suppressed,x=>x.Move(0,1));Check(suppressed.State.Battle is null&&suppressed.State.Story is null&&suppressed.State.Region==0&&suppressed.State.ChaseField!.Encounters==0,"Goku arrival flag disables map24 random encounters and clears ordinary counter");
        return [$"Independent Frieza repeat chase: {pure} pure-source trigger/count cases,three actual one-round retreats,fourth no-round introduction,{rounds} normal/component rounds,{pages} dialogue confirmations,{movement} native relocation/wait ticks,{guards} malformed guards and{futures} exact saved futures pass.","Counter3/parity/rate components avoid grinding earlier routes;early1HP/1BP andGohanKO components are not earned campaign acceptance. Full input/RNG and earned-campaign acceptance remain separate; this mechanics check does not qualify every picture or the final fights. No ROM/core executes in the native runtime or checks."];
    }
}
