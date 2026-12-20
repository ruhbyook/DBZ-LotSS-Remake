using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcGinyuSoloChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var guards=0;var ai=0;var body=0;var rounds=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        string Record(object o)=>JsonSerializer.Serialize(o);
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Ginyu solo canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Ginyu solo exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Record(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed solo Ginyu accepted");}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        Check(source.ReadWord(0x038A11+49*2)==0x8C62&&source.ReadWord(0x038A11+57*2)==0x8CFC&&source.ReadWord(0x038A11+58*2)==0x8D2D,"Actual Ginyu andswapped-Goku AI roots");
        var handoff=Convert.FromHexString("AD4816101AADD801C932D013AD71012908D00CADA30EC951D005ADFA1530016BAD710109088D7101ADF115F00FAD73012910F004A94F8011A950800DAD73012910F004A9688002A9698DA30E9CFA15AD730109308D73019C400C");
        for(var i=0;i<handoff.Length;i++)Check(source.ReadByte(0x03FD64+i)==handoff[i],"Exact original03:FD64 party handoff and allfour encounter variants");
        foreach(var attack in Enumerable.Range(1,9))foreach(var hp in new[]{1,5,197,198,199,396})foreach(var ki in new[]{0,1,3,4,8,9,300})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})
        {
            var actor=data.CreateActor(49);actor.CurrentHp=hp;actor.CurrentKi=ki;actor.CardAttack=(byte)attack;actor.ActionCursor=(byte)cursor;actor.Mode=mode;
            var expected=PcReferenceCombat.EnemyAction(rom,49,(byte)attack,mode,hp,ki,(byte)cursor,1,maxHp:396);var actual=PcEnemyActions.Resolve(data,actor,1);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),$"Original Ginyu half-HP proposal/card schedule:{attack}/{hp}/{ki}/{cursor}/{mode}:actual{Record(new{actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control})}/expected{Record(expected)}");ai++;
        }
        foreach(var pHp in new[]{1,5,580})foreach(var eHp in new[]{1,198,396})foreach(var level in new[]{33,36})foreach(var flags in new byte[]{0xC0,0xE0})
        {
            var p=data.CreateActor(57,0,level);var e=data.CreateActor(49);p.CurrentHp=pHp;p.MaxHp=600;p.CurrentKi=22;p.MaxKi=80;p.BaseBattlePower=p.EffectiveBattlePower=33413;p.SlotFlags=flags;p.PriorityValue=17;p.ActionCursor=3;p.StatusCounter=0x84;p.OriginalRosterIndex=0;p.FavoriteCardStyle=0;e.CurrentHp=eHp;e.SlotFlags=0x40;e.PriorityValue=29;e.ActionCursor=2;e.StatusCounter=0x82;e.OriginalRosterIndex=49;p.Control=e.Control=128;
            var pc=BattleRecordSnapshot.FromRecord(p).ToRecord();var ec=BattleRecordSnapshot.FromRecord(e).ToRecord();var state=new BattleState{BodySwitchState=1};state.PlayerRecords.Add(pc);state.OpponentRecords.Add(ec);
            EffectVmBattleSlotCommandExecutor.Execute(new byte[]{0x47},0,state,new(BattleSide.Opponent,0),new(BattleSide.Player,0));PcGinyuBodyRules.Stage(p,e);
            Check(Record(BattleRecordSnapshot.FromRecord(p))==Record(BattleRecordSnapshot.FromRecord(pc))&&Record(BattleRecordSnapshot.FromRecord(e))==Record(BattleRecordSnapshot.FromRecord(ec)),"Typed independent body swap matches verified pure command47 prefix/style/tail semantics");body++;
        }
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"goku-ginyu-burter-solo-request"));var g=PcSession.Restore(content,origin);var stored=Record(g.State.StoredParty);var inventory=Record(g.State.Inventory);var trained=Record(g.State.Party.Single());Step(g,x=>x.TickStory());
        Check(g.State.Battle is{Encounter:81,Round:1}&&g.State.Battle.Enemies.Single().Hp==396&&g.State.Battle.Enemies.Single().Ki==300&&g.State.Party.Single().Hp==580,"Actual stored arrival enters original solo Goku/Ginyu encounter");
        Check(stored==Record(g.State.StoredParty)&&inventory==Record(g.State.Inventory),"Solo entry preserves stored party/inventory");File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-solo-first-planning"),g.Save());
        Reject(g,s=>s.Story!.GinyuSolo!.ForcedBodySwitchHandoff=true);
        Reject(g,s=>s.Story!.GinyuSolo!.BodyState=1);Reject(g,s=>s.Party[0].BattleRage=null);Reject(g,s=>s.Battle!.Encounter=80);Reject(g,s=>s.Story!.GinyuSolo!.Arrival.WaitingOrder=[1,1]);Reject(g,s=>s.Story!.GinyuSolo!.Arrival.Timer=1);Reject(g,s=>s.Story!.Guru=new());
        var real=PcSession.Restore(content,g.Save());Step(real,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));Drain(real);rounds++;File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-solo-first-round"),real.Save());
        // Controlled one-HP finishing hit must replace a stale physical enemy
        // order withcard9/BodySwitch without consuming the N.Frog card.
        var forced=PcSession.Restore(content,g.Save());var p0=forced.State.Party[0];p0.Hp=p0.MaxHp=60000;p0.Bp=0x700000;p0.BattlePowerBackup=p0.Bp;p0.PowerCard=5;forced.State.Hand[0]=new(8,8,0);var e0=forced.State.Battle!.Enemies[0];e0.Hp=5;e0.Bp=1;e0.Attack=e0.Defense=1;e0.Style=0;forced.State.Inventory.Add(new(24,0x84));
        Step(forced,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Check(forced.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch)&&forced.State.Story!.GinyuSolo!.BodyState==2,"Native finishing hit forces Body Switch despite prequeued physical order");
        Check(forced.State.Party[0].Id==49&&forced.State.Party[0].Hp==10&&forced.State.Battle.Enemies[0].Id==57&&forced.State.Inventory.Any(i=>i.Id==24),"Source body prefix/Ginyu10HP/frog notconsumed in encounter81");
        Check(forced.State.Party[0].PowerCard is null&&forced.State.Battle.Enemies[0].PowerCard==5&&(forced.State.Battle.Enemies[0].ToRecord(data).SlotFlags&0x20)!=0,"Power-card prefix flags travel with the swapped body and survive native record reconstruction");
        Check(forced.State.Phase==PcPhase.Defeat&&forced.State.Story.GinyuSolo.ForcedBodySwitchHandoff,
            "Finishing-hit replacement retains original15FA81 loss through the pending exchange film");
        Drain(forced);Check(forced.State.Phase==PcPhase.Field&&forced.State.Story!.GinyuSolo!.Phase==PcGinyuSoloPhase.DefeatCleanup&&forced.State.Party[0].Hp==1,
            "Forced exchange ends automatically with no extra solo order or turn");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-solo-controlled-switched"),forced.Save());
        // Repeated manual exchange and opponent-KO mechanics belong to an
        // actual voluntary switch, which does not set the forced loss latch.
        var switched=PcSession.Restore(content,g.Save());var volunteer=switched.State.Party[0];
        volunteer.Hp=volunteer.MaxHp=60000;volunteer.Bp=200000;volunteer.BattlePowerBackup=200000;
        switched.State.Battle!.Enemies[0].Hp=198;switched.State.Battle.Enemies[0].Attack=8;switched.State.Battle.Enemies[0].Defense=8;switched.State.Battle.Enemies[0].Style=5;switched.State.Hand[0]=new(1,1,0);
        Step(switched,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Drain(switched);
        Check(switched.State.Phase==PcPhase.Battle&&switched.State.Story!.GinyuSolo is{BodyState:2,ForcedBodySwitchHandoff:false},
            "Voluntary Body Change preserves its distinct continuing solo branch");
        var fallback=PcSession.Restore(content,g.Save());fallback.State.Party[0].Hp=fallback.State.Party[0].MaxHp=60000;fallback.State.Party[0].Bp=1;fallback.State.Hand[0]=new(1,1,0);var rejecting=fallback.State.Battle!.Enemies[0];rejecting.Hp=198;rejecting.Attack=8;rejecting.Defense=8;rejecting.Style=5;
        Step(fallback,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Check(fallback.State.Story!.GinyuSolo!.BodyState==0&&fallback.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Action==10)&&!fallback.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch),"Weaker Goku rejects voluntary Body Change through original target policy11 EnergyWave override");Drain(fallback);
        var support=PcSession.Restore(content,g.Save());support.State.Inventory.Add(new(19,0x84));Step(support,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==19),-1));Drain(support);var hero=support.State.Party[0];hero.Hp=hero.MaxHp=60000;hero.Bp=0x700000;hero.BattlePowerBackup=hero.Bp;support.State.Hand[0]=new(8,8,0);var supportedFoe=support.State.Battle!.Enemies[0];supportedFoe.Hp=5;supportedFoe.Bp=1;supportedFoe.Attack=supportedFoe.Defense=1;supportedFoe.Style=0;
        Step(support,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Check(support.State.Story!.GinyuSolo!.BodyState==2&&support.State.Party.Count==2&&support.State.Party[1].Id==74,"Existing Vegeta support remains a separate physical record during solo Goku's body switch");Drain(support);
        var repeat=PcSession.Restore(content,switched.Save());repeat.State.Hand[0]=new(8,8,5);repeat.State.Battle!.Enemies[0].Bp=1;repeat.State.Battle.Enemies[0].Attack=1;repeat.State.Battle.Enemies[0].Defense=1;repeat.State.Battle.Enemies[0].Style=0;repeat.State.Battle.Enemies[0].Status=0x81;
        var expectedRepeat=PcGinyuSoloReference.Repeat(rom,repeat.State.Party[0].ToRecord(data),repeat.State.Battle.Enemies[0].ToRecord(data));
        Step(repeat,x=>x.CommitRound([new(0,0,4,0)]));rounds++;
        object BodyPrefix(BattleRecord r)=>new{r.SlotFlags,r.CardId,r.Level,r.CurrentHp,r.CurrentKi,r.BaseBattlePower,r.MaxHp,r.MaxKi,r.FavoriteCardStyle};
        Check(Record(BodyPrefix(repeat.State.Party[0].ToRecord(data)))==Record(BodyPrefix(expectedRepeat.Player))&&Record(BodyPrefix(repeat.State.Battle.Enemies[0].ToRecord(data)))==Record(BodyPrefix(expectedRepeat.Enemy)),"Actual repeated manual Body Switch preserves the literal source51 prepass/working-body behavior");Drain(repeat);
        // Controlled opponent/player KOs use the live swapped bodies. Their
        // restoration moves the body prefix but preserves physical XP/status.
        foreach(var knocked in new[]{"player","enemy"})
        {
            var p=data.CreateActor(49);var e=data.CreateActor(57,0,36);p.SlotFlags=0xC0;p.CurrentHp=10;p.FavoriteCardStyle=4;e.SlotFlags=0x40;e.CurrentHp=500;e.FavoriteCardStyle=0;var n=new PcGinyuSoloState{BodyState=2,SavedEnemyId=49,SavedEnemyFavorite=4};
            if(knocked=="player"){p.CurrentHp=0;p.SlotFlags=128;}else{e.CurrentHp=0;e.SlotFlags=0;}
            var expected=PcGinyuSoloReference.Knockout(rom,p,e,knocked=="player");PcGinyuBodyRules.RestoreKnockouts(p,e,n);
            object Prefix(BattleRecord r)=>new{r.SlotFlags,r.CardId,r.Level,r.CurrentHp,r.CurrentKi,r.BaseBattlePower,r.MaxHp,r.MaxKi,r.FavoriteCardStyle};
            Check(Record(Prefix(p))==Record(Prefix(expected.Player))&&Record(Prefix(e))==Record(Prefix(expected.Enemy))&&n.BodyState==expected.State,"Pure original completion matches independent switched KO restoration");Check(knocked=="player"?p.CardId==57&&p.CurrentHp==0&&e.CardId==49&&n.BodyState==2:p.CardId==57&&p.CurrentHp==6&&e.SlotFlags==0&&n.BodyState==0,"Original switched-body KO restore/6HP removal");body++;
        }
        var win=PcSession.Restore(content,switched.Save());win.State.Party[0].Hp=win.State.Party[0].MaxHp=60000;win.State.Party[0].Bp=0x700000;win.State.Hand[0]=new(8,8,0);win.State.Battle!.Enemies[0].Hp=1;win.State.Battle.Enemies[0].Bp=1;win.State.Battle.Enemies[0].Attack=win.State.Battle.Enemies[0].Defense=1;win.State.Battle.Enemies[0].Style=0;
        var beforeXp=win.State.Party[0].Experience;Step(win,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Check(win.State.Phase==PcPhase.Victory&&win.State.Party[0].Hp==6&&win.State.Story!.GinyuSolo!.BodyState==0,"Actual opponent KO restores Goku6HP andremoves source1HP clamp after switch");Drain(win);Step(win,x=>PcBattleDropChecks.FinishVictory(x));Check(win.State.Party[0].Experience==beforeXp+data.Actor(49).Experience&&win.State.Story!.GinyuSolo!.Phase==PcGinyuSoloPhase.VictorySceneRequest,"Source original49 victory XP once and pending field reconstruction");File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-solo-controlled-victory-request"),win.Save());
        foreach(var survivor in new[]{"burter","jeice"})foreach(var swapped in new[]{false,true})
        {
            var start=File.ReadAllText(PcCapturePaths.State(content,output,$"goku-ginyu-{survivor}-solo-request"));var fight=PcSession.Restore(content,start);Step(fight,x=>x.TickStory());var before=Record(fight.State.StoredParty);var xp=fight.State.Party[0].Experience;
            if(swapped)
            {
                fight.State.Battle!.Enemies[0].Hp=198;fight.State.Battle.Enemies[0].Style=5;fight.State.Battle.Enemies[0].Attack=8;fight.State.Battle.Enemies[0].Defense=8;fight.State.Hand[0]=new(1,1,0);fight.State.Party[0].Bp=200000;fight.State.Party[0].BattlePowerBackup=200000;
                Step(fight,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Drain(fight);Check(fight.State.Story!.GinyuSolo!.BodyState==2,"Half-HP Ginyu chooses Body Switch against a stronger Goku");
            }
            Check(fight.State.Phase==PcPhase.Battle,"KO component retains actual battle");var victim=fight.State.Party[0];victim.Hp=1;victim.Bp=1;victim.Ki=0;var enemy=fight.State.Battle!.Enemies[0];enemy.Bp=0x700000;enemy.Attack=8;enemy.Defense=8;enemy.Style=0;fight.State.Hand[0]=new(1,1,0);
            Step(fight,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));rounds++;Drain(fight);
            Check(fight.State.Story!.GinyuSolo!.Phase==PcGinyuSoloPhase.DefeatCleanup&&fight.State.Phase==PcPhase.Field&&fight.State.Party[0].Hp==1&&fight.State.Party[0].Experience==xp,"Original solo story loss recovers1HP without game-over or XP");
            Step(fight,x=>x.TickStory());var n=fight.State.Story!.GinyuSolo!;var next=(swapped?79:104)+(survivor=="burter"?1:0);
            Check(n.Phase==PcGinyuSoloPhase.PartyBattleRequest&&n.NextEncounter==next&&fight.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,7})&&before==Record(fight.State.StoredParty)&&fight.QuestFlag(11)&&fight.QuestFlag(28)&&fight.QuestFlag(29),"Exact four source group79/80/104/105/waiting-party restoration,prebattle stored Goku remains unchanged");
            File.WriteAllText(PcCapturePaths.State(content,output,$"ginyu-party-{survivor}-{(swapped?"swapped":"plain")}-request"),fight.Save());Reject(fight,s=>s.Story!.GinyuSolo!.NextEncounter=81);Reject(fight,s=>s.StoryFlags.Remove("quest:11"));
        }
        return [$"Independent solo Ginyu:{ai} source AI vectors,{body} body-prefix/KO components,{rounds} actual normal/controlled rounds,allfour waiting-party requests,{guards} malformed guards and{futures} canonical saved futures pass. Forced1HP/card9/BodySwitch,Ginyu10HP andsource loss1HP/noXP/frog preservation are connected.","First round keeps the saved party;predecessors and altered-stat/switch/KO outcomes are controlled components,not earned uninterrupted campaign acceptance. Waiting-party Ginyu encounters79/80/104/105,cinematic11/general body-switch/full skill/global alias/audio choreography andfull independent PC game remain unfinished. No ROM/raw script/source CPU/SPC/APU/reference assembly executes in the player."];
    }
}
