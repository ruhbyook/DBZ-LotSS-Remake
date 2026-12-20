using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcFriezaCombatChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var vectors=0;var ai=0;var rounds=0;var pages=0;var guards=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Frieza combat canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Frieza combat exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Frieza combat owner accepted");}
        foreach(var identity in new[]{53,54})foreach(var hp in new[]{1,19,20,21,299,300,301,520})foreach(var damage in new[]{0,1,2,100,65535,65536})foreach(var hit in new[]{0,1})foreach(var rank in new[]{0,1,2,3})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D6,128);m.WriteByte(0x1440,64);m.WriteByte(0x1441,identity);m.WriteWord(0x1443,hp);m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteWord(0x14CF,damage);m.WriteByte(0x14D1,damage>>16);m.WriteByte(0x17C1,identity);
            new OriginalBattleResultApplication(source,m).Apply();
            var target=new BattleRecord{CardId=(byte)identity,SlotFlags=64,CurrentHp=hp,MaxHp=520};var result=new BattleResultState(hit,rank,damage);
            PostDamageController.Apply(target,result,BattleSide.Opponent,scenarioId:83);PcFriezaThreshold.Apply(target,result);
            Check((target.CurrentHp,target.SlotFlags)==(m.ReadWord(0x1443),m.ReadByte(0x1440)),"Original Frieza surviving threshold/equality/lethal/miss/rank rules");vectors++;
        }
        foreach(var attack in Enumerable.Range(1,9))foreach(var ki in new[]{0,1,5,20,100,360})foreach(var mode in new byte[]{0,5})foreach(var cursor in new byte[]{0,1,2,5})foreach(var latch in new byte[]{0,1})
        {var actor=data.CreateActor(54);actor.CurrentKi=ki;actor.CardAttack=(byte)attack;actor.Mode=mode;actor.ActionCursor=cursor;var actual=PcEnemyActions.Resolve(data,actor,latch);var expected=PcReferenceCombat.EnemyAction(rom,54,(byte)attack,mode,520,ki,cursor,latch,maxHp:520);Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor),"Original second-form Frieza affordable cursor and expanded EnergyWave");ai++;}
        int Drop(int encounter,int latch)
        {
            var at=0x1D934E+encounter*4;var value=latch&15;var selected=-1;
            for(var i=0;i<4;i+=2){var threshold=source.ReadByte(at+i);if(threshold>value){value=15;selected=source.ReadByte(at+i+1);}else value-=threshold;}
            return selected;
        }
        foreach(var encounter in new[]{83,84})foreach(var latch in Enumerable.Range(0,16))Check(Drop(encounter,latch)==(encounter==84?14:-1),"Original two-row Frieza drop tables across all sixteen latches");
        for(var variant=0;variant<5;variant++)
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"first-frieza-{(variant==4?1:variant)}-next-battle-request")));if(variant==4)while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(1,data.Items.Single(i=>i.Id==1).Attributes));
            var inventory=g.State.Inventory.ToList();var resources=Json(new{g.State.StoredParty,g.State.StoredGravityWins,g.State.Zeni});var parentHp=g.State.FirstFriezaField!.Opponent!.Hp;
            Step(g,s=>s.TickStory());Check(g.State.Battle is{Encounter:83,Round:1}&&g.State.Battle.Enemies.Single() is{Id:53,Hp:500,Ki:360},"Script3A starts a fresh Frieza enemy rather than the suspended first-round foe");Check(Json(new{g.State.StoredParty,g.State.StoredGravityWins,g.State.Zeni})==resources&&Json(g.State.Inventory)==Json(inventory)&&parentHp>0,"Fresh entry preserves stored party and resources");
            Reject(g,s=>s.Story!.Frieza!.Combat=null);Reject(g,s=>s.Story!.Frieza!.Combat!.Victories=1);Reject(g,s=>s.Story!.Frieza!.Combat!.Timer=1);Reject(g,s=>s.Battle!.Encounter=84);Reject(g,s=>s.Story!.Frieza!.Frame=999);Reject(g,s=>s.Story!.Frieza!.Combat!.OriginX++);
            void Fight(bool controlled)
            {
                if(controlled)g.State.Battle!.Enemies[0].Hp=g.State.Battle.Encounter==83?301:21; // Explicit threshold component.
                for(var i=0;g.State.Phase==PcPhase.Battle||g.State.Story!.Frieza!.Combat!.SuspendedBattle is not null;i++)
                {
                    Check(i<10000,"Native Frieza battle and reinforcement reach an actual outcome");if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;continue;}if(g.StoryNeedsTicks){Step(g,s=>s.TickStory());continue;}var cards=Enumerable.Range(0,5).OrderByDescending(c=>g.State.Hand[c].Attack).ToArray();var players=g.PlanningPlayers.Take(5).ToArray();
                    Step(g,s=>s.CommitRound(players.Select((p,j)=>new PcOrder(p,cards[j],0,s.BattleOrderTargets(p,cards[j],0).First())).ToArray()));rounds++;
                    while(g.State.Battle is{} pending&&pending.EventCursor<pending.Events.Count)Step(g,s=>s.AdvanceEvent());
                }
            }
            void Reward(int encounter,int[] previousXp)
            {
                if(variant==1&&encounter==83)g.State.AttackRandom=(ushort)(g.State.AttackRandom&0xFFF0); // Explicit equality/no-drop latch component.
                if(previousXp.Length<g.State.Party.Count)previousXp=previousXp.Concat(g.State.Party.Skip(previousXp.Length).Select(p=>p.Experience)).ToArray();
                var drop=Drop(encounter,g.State.AttackRandom);var earned=g.State.Party.Select((p,i)=>p.Hp>0&&!p.Unavailable?previousXp[i]+8000:previousXp[i]).ToArray();
                Step(g,s=>PcBattleDropChecks.FinishVictory(s));
                if(drop>=0&&inventory.Count<24)
                {
                    inventory.Add(new(drop,0));Check(g.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.DropReceipt&&g.State.Party.Select(p=>p.Experience).SequenceEqual(previousXp),"Original drop receipt precedes XP");
                    Check(g.State.Dialogue is{Script:65536+100,SourceKind:"item"}&&g.State.Dialogue.SourceValue==drop&&Json(g.State.Inventory)==Json(inventory),"Original Frieza drop added once");
                    Check(g.CurrentDialoguePage!.Text.Contains(8000.ToString()),"Original translation battle receipt retains the previously formatted XP number");Reject(g,s=>s.Dialogue!.Money=0);
                    Reject(g,s=>s.Story!.Frieza!.Combat!.RewardForm=0);Reject(g,s=>s.Story!.Frieza!.Combat!.PendingDrop=19);
                    while(g.State.Story.Frieza.Combat.Phase==PcFriezaCombatPhase.DropReceipt){Step(g,s=>s.AdvanceDialogue());pages++;}
                }
                else Check(g.State.Story!.Frieza!.Combat!.Phase!=PcFriezaCombatPhase.DropReceipt,"Full-bag or absent drops skip receipt without replacement");
                Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(earned)&&Json(g.State.Inventory)==Json(inventory),"Original Frieza XP and drops retained exactly once");
                var saved=g.Save();var rejected=false;try{PcBattleDropChecks.FinishVictory(g);}catch(InvalidOperationException){rejected=true;}Check(rejected&&saved==g.Save(),"Frieza completed rewards cannot repeat");
            }
            var xp=g.State.Party.Select(p=>p.Experience).ToArray();Fight(variant!=0);
            Check(g.State.Phase==PcPhase.Victory,"First Frieza form reaches actual native victory");var first=g.State.Battle!.Enemies[0];Check(first.Hp==300&&first.BodyFlags==0,"First form withdraws alive at300HP");
            Reward(83,xp);
            Check(g.State.Dialogue?.Script==65536+248&&g.CurrentDialoguePage!.Text.Contains("Wait"),"Original battle text248 is distinct from field script248's Nail conversation");
            for(var i=0;g.State.Phase==PcPhase.Field;i++){Check(i<1800,"Transformation dialogue/movie progresses");if(g.TransformationActive)Step(g,s=>s.TickStory());else{Step(g,s=>s.AdvanceDialogue());pages++;}}
            Check(g.State.Battle is{Encounter:84,Round:1}&&g.State.Battle.Enemies.Single() is{Id:54,Hp:520,Ki:360},"Original transformed identity36 loads fresh encounter54/second-form stats");
            Check(g.State.Story!.Frieza!.Combat!.Victories==1,"Transformation does not repeat rewards");
            File.WriteAllText(PcCapturePaths.State(content,output,$"frieza-combat-{variant}-second-form"),g.Save());
            if(variant==2)
            {g.State.Party.First(p=>p.Curve==1).Hp=0;Step(g,s=>s.CommitRound(s.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,s.BattleOrderTargets(p,i,0).First())).ToArray()));Check(g.State.Phase==PcPhase.Defeat&&g.State.Story!.Frieza!.Combat!.Victories==1,"Second-form required-Gohan KO preserves defeat and prior XP");}
            else
            {
                xp=g.State.Party.Select(p=>p.Experience).ToArray();Fight(variant!=0);
                if(g.State.Phase==PcPhase.Victory)
                {
                    Check(g.State.Battle!.Enemies[0].Hp is 0 or 20&&g.State.Battle.Enemies[0].BodyFlags==0,"Second form ends at its living20HP threshold or a lethal KO");Reward(84,xp);
                    while(g.State.Story!.Frieza!.Combat!.Phase!=PcFriezaCombatPhase.SceneRequest)
                    {if(g.State.Story.Frieza.Combat.Phase==PcFriezaCombatPhase.PartyDialogue)Check(g.State.Dialogue?.Script==(variant==3?314:260),"Original occupied-Piccolo branch selects the aftermath conversation");if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}else Step(g,s=>s.TickStory());}
                    Check(g.State.Story.Frieza.Combat.Victories==2&&g.StoryNeedsTicks,"Original script3A aftermath retains map24/native37 scene request");
                    Reject(g,s=>s.Story!.Frieza!.Combat!.Victories=1);Reject(g,s=>s.Story!.Frieza!.Combat!.Opponent!.Id=53);
                }
                else Check(variant==0&&g.State.Phase==PcPhase.Defeat,"Unaltered inherited stats retain actual second-form defeat");
            }
            Check(Json(new{g.State.StoredParty,g.State.StoredGravityWins,g.State.Zeni})==resources&&Json(g.State.Inventory)==Json(inventory),"Stored Goku/Piccolo/Nail/gravity and supplies persist across forms");
            File.WriteAllText(PcCapturePaths.State(content,output,$"frieza-combat-{variant}-outcome"),g.Save());
        }
        return [$"Independent Frieza forms:5 retained native outcome routes,{vectors} pure-source threshold cases,{ai} second-form AI cases,{rounds} actual normal/component rounds,{pages} original dialogue confirmations,{guards} malformed guards and{futures} exact saved futures pass. Fresh53/54 enemies,300/20HP withdrawals and8000XP per form from retained identity53,strict empty-row rejection/Shenron drops,full-bag skipping andpre-XP receipts are connected.","Assisted inherited stats,controlled301/21HP opponents,drop latch/fullbag andGohan-KO components are not earned uninterrupted campaign acceptance. Original transformation/arrival animation/timing,map24 NPC/guard/chase story,later forms/finale,other gameplay andall53 acceptance remain open;runtime usesno ROM/core."];
    }
}
