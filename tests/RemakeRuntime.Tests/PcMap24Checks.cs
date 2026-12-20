using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcMap24Checks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var pages=0;var arrivals=0;var fields=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Piccolo/map24 canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Piccolo/map24 exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Piccolo/map24 owner accepted");}
        var source=new OriginalEffectData(rom);var setup=Convert.FromHexString("A93B8DD801A9808D4816A9148DD301A9018DD2018DE2012203EF03A9C08D72016B");
        for(var i=0;i<setup.Length;i++)Check(source.ReadByte(0x03EEE2+i)==setup[i],"Original map24 scene-six owner/flags/roster restore");
        Check(source.ReadWord(0x06D109+59*2)==0xDBF9&&source.ReadWord(0x06DBF9)==0x0505,"Original map24 script3B/message261");
        var joined=new List<string>();var continuedRequests=new List<string>();
        foreach(var variant in new[]{1,2,3})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"frieza-combat-{variant}-second-form")));
            if(variant==2){var p=g.State.StoredParty.Single(p=>p.Curve==2);p.Hp=7;p.Ki=1;} // Explicit damaged-bench component.
            var originalCount=g.State.Party.Count;var originalStored=Json(g.State.StoredParty);var xp=Json(g.State.Party.Select(p=>p.Experience));
            var cards=Enumerable.Range(0,5).OrderByDescending(i=>g.State.Hand[i].Defense).ToArray();
            Step(g,s=>s.CommitRound(s.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,cards[i],0,0)).ToArray()));
            while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());
            if(variant==3)
            {Check(g.State.Phase==PcPhase.Battle&&g.State.Party.Count==originalCount&&g.State.Story!.Frieza!.Combat!.InterventionComplete&&g.State.Dialogue is null,"Occupied Piccolo skips duplicate arrival");continue;}
            Check(g.State.Story!.Frieza!.Combat is{Phase:PcFriezaCombatPhase.CallPiccolo,SuspendedBattle:{Encounter:84}}&&g.State.Dialogue?.Script==273,"First surviving second-form round requests original Piccolo dialogue");
            var frozen=Json(g.State.Story!.Frieza!.Combat!.SuspendedBattle!);var resources=Json(new{g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins,g.State.Zeni});var actualParty=Json(g.State.Party);
            Reject(g,s=>s.Story!.Frieza!.Combat!.SuspendedBattle!.Encounter=83);Reject(g,s=>s.Story!.Frieza!.Combat!.SuspendedBattle=null);Reject(g,s=>s.StoredParty.RemoveAll(p=>p.Curve==2));
            while(g.State.Story.Frieza.Combat.Phase==PcFriezaCombatPhase.CallPiccolo){Step(g,s=>s.AdvanceDialogue());pages++;}
            while(g.FriezaReinforcementActive)Step(g,s=>s.TickStory());
            var order=new[]{2}.Concat(g.State.FirstFriezaField!.ReviveOrder).ToArray();
            Check(g.State.Party.Skip(originalCount).Select(p=>p.Curve!.Value).SequenceEqual(order)&&g.State.Dialogue?.Script==272,"Original ready bench appends in Piccolo/human order");
            Check(Json(g.State.Party.Take(originalCount))==actualParty,"Arrival preserves actual first-round damage/status");
            foreach(var p in g.State.Party.Skip(originalCount))
            {var expected=JsonSerializer.Deserialize<PcFighter>(Json(g.State.StoredParty.Single(s=>s.Curve==p.Curve)))!;expected.BattlePowerBackup=expected.Bp;Check(Json(p)==Json(expected),"Arrival copies existing earned bench without healing or reconstruction");}
            Check(variant!=2||g.State.Party.Single(p=>p.Curve==2) is{Hp:7,Ki:1},"Damaged Piccolo arrives with7HP/1Ki");
            while(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}
            Check(g.State.Phase==PcPhase.Battle&&Json(g.State.Battle!)==frozen&&Json(g.State.StoredParty)==originalStored&&Json(new{g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins,g.State.Zeni})==resources,"Original enemy/events/round/cards/RNG/stored resources resume exactly");
            Check(Json(g.State.Party.Take(originalCount).Select(p=>p.Experience))==xp&&!g.QuestFlag(1)&&g.State.Story.Frieza.Combat.InterventionComplete,"Arrival adds no XP and does not invent occupied-Piccolo quest1");
            Step(g,s=>s.AdvanceEvent());Check(g.State.Party.Count==originalCount+order.Length&&g.State.Dialogue is null,"Piccolo arrival cannot repeat");
            var path=PcCapturePaths.State(content,output,$"piccolo-intervention-{variant}-resumed");File.WriteAllText(path,g.Save());joined.Add(path);arrivals++;
            if(variant==1)
            {
                // Explicit21HP opponent component connects the already joined
                // roster through actual card combat/rewards into the new map.
                g.State.Battle!.Enemies[0].Hp=21;
                for(var round=0;g.State.Phase==PcPhase.Battle;round++)
                {
                    Check(round<16,"Joined Piccolo victory component finishes");var card=Enumerable.Range(0,5).OrderByDescending(i=>g.State.Hand[i].Attack).First();var piccolo=g.State.Party.FindIndex(p=>p.Curve==2);
                    Step(g,s=>s.CommitRound([new(piccolo,card,0,0)]));
                    while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());
                }
                Check(g.State.Phase==PcPhase.Victory,"Actual Piccolo card resolves the controlled opponent");Step(g,s=>PcBattleDropChecks.FinishVictory(s));
                while(g.State.Story!.Frieza!.Combat!.Phase!=PcFriezaCombatPhase.SceneRequest)
                {if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}else Step(g,s=>s.TickStory());}
                var request=PcCapturePaths.State(content,output,"map24-piccolo-victory-request");File.WriteAllText(request,g.Save());continuedRequests.Add(request);
            }
        }
        // Existing controlled victories continue without retroactive party insertion.
        var entries=new List<string>(continuedRequests);foreach(var variant in new[]{1,3,4})entries.Add(PcCapturePaths.State(content,output,$"frieza-combat-{variant}-outcome"));
        foreach(var path in entries)
        {
            var g=PcSession.Restore(content,File.ReadAllText(path));var active=g.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(Json(p))!).ToArray();var ready=active.Where(p=>p.ToRecord(data).SlotFlags>=192).ToArray();
            var protectedStored=Json(g.State.StoredParty.Where(p=>active.All(a=>a.Curve!=p.Curve)));var hand=Json(g.State.Hand);var rng=(g.State.AttackRandom,g.State.DefenseRandom);var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;
            var inventory=g.State.Inventory.Select(item=>{var attr=data.Items.Single(i=>i.Id==item.Id).Attributes;return new PcInventoryItem(item.Id,(byte)(attr|((attr&0xC0)==0x80?1:0)));}).ToArray();
            g.State.StoryFlags.Add("quest:160");var high=Json(g.State.StoryFlags.Where(x=>x.StartsWith("quest:")&&int.TryParse(x[6..],out var id)&&id>=128).Order());
            Step(g,s=>s.TickStory());Check(g.State.Story?.Map24?.Phase==PcMap24Phase.FadeOut&&g.State.FirstFriezaField is null,"Native37 transfers ownership to map24 entry");
            var seen=new HashSet<PcMap24Phase>();
            while(g.State.Story?.Map24 is{} n)
            {
                if(seen.Add(n.Phase)){Reject(g,s=>s.Story!.Map24!.Timer=999);Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekFirstFrieza);}
                if(n.Phase==PcMap24Phase.Introduction){Check(g.State.Dialogue?.Script==261,"Source script3B entry narration");Step(g,s=>s.AdvanceDialogue());pages++;}
                else Step(g,s=>s.TickStory());
            }
            Check((g.State.Map,g.State.X,g.State.Y,g.State.Facing,g.State.WorldPlayerGroup)==(24,896,2008,0,1)&&!g.State.Flying,"Original map24 spawn/family/facing returns free field control");
            Check(Json(g.State.Party)==Json(ready)&&active.All(p=>Json(g.State.StoredParty.Single(s=>s.Curve==p.Curve))==Json(p)),"Scene-six stores actual outcomes and restores only ready records without healing/status reset");
            Check(Json(g.State.StoredParty.Where(p=>active.All(a=>a.Curve!=p.Curve)))==protectedStored&&Json(g.State.Hand)==hand&&(g.State.AttackRandom,g.State.DefenseRandom)==rng&&Json(g.State.StoredGravityWins!)==gravity&&g.State.Zeni==zeni,"Stored Goku/Nail/bench,gravity,hand/RNG/Zeni retained");
            Check(Enumerable.Range(0,128).All(id=>g.QuestFlag(id)==(id is 22 or 23))&&Json(g.State.StoryFlags.Where(x=>x.StartsWith("quest:")&&int.TryParse(x[6..],out var id)&&id>=128).Order())==high&&Json(g.State.Inventory)==Json(inventory),"Original common quest reset/map24 flags and field stock attributes");
            File.WriteAllText(PcCapturePaths.State(content,output,$"map24-{fields}-field"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"map24-{fields}-field.rgba"),PcFieldRenderer.Render(g));
            for(var i=0;i<8;i++){g.State.EncounterDelay=59;Step(g,s=>s.Move(1,0));}Check(g.State.Map==24&&g.State.Story is null,"Map24 ordinary movement remains available");
            var battle=PcSession.Restore(content,g.Save());Step(battle,s=>s.BeginBattle(data.Map(24).Regions[0].Groups[0]));Check(battle.State.Battle is not null,"Map24 ordinary battle entry saves independently");fields++;
        }
        return [$"Independent Piccolo/map24: {arrivals} saved bench arrivals plus occupied-Piccolo skip,{fields} map24 field returns,{pages} original dialogue confirmations,{guards} malformed guards and{futures} exact saved futures pass. Arrival retains damaged bench/noXP and the suspended battle;scene-six restores ready survivors without healing.","Inherited victories and explicit damaged-bench/21HP-opponent/high-flag/encounter-suppression components are not earned uninterrupted campaign acceptance. Cinematic2 arrival animation,original global timing/audio,RNG/input,full map24 NPC/guard/chase story,later forms/finale andall53 acceptance remain open. Existing data pack/images and player files are unchanged;runtime usesno ROM/core."];
    }
}
