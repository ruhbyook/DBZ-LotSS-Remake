using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Random;
internal static class PcVegetaSupportChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var vectors=0;var futures=0;var attacks=0;var victories=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Support canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Support saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,Action<PcSession> action)
        {var before=g.Save();try{action(g);}catch(ArgumentException){Check(g.Save()==before,"Support refusal atomic");return;}throw new InvalidOperationException("Invalid support order accepted");}
        foreach(var seed in Enumerable.Range(0,32))foreach(var refresh in new[]{false,true})foreach(var ki in new[]{0,5,58})foreach(var cursor in new[]{0,5})
        {
            var rng=new OriginalRandomState((ushort)seed,(ushort)(seed^0xA537));var record=data.CreateActor(74,7,17);record.CurrentKi=ki;record.ActionCursor=(byte)cursor;record.Control=0xC0;
            var action=refresh?PcVegetaSupport.Refresh(data,record,rng):PcVegetaSupport.Begin(data,record,rng,123);
            var expected=PcSupportReference.Draw(rom,(ushort)seed,(ushort)(seed^0xA537),123,ki,cursor,refresh);
            Check((record.CardAttack,record.CardDefense,record.Mode,record.Control,action.ActionId,action.Metadata,action.Scale,record.ActionCursor,(int)rng.Attack,(int)rng.Defense)==
                (expected.Attack,expected.Defense,expected.Mode,expected.Control,expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.AttackRandom,expected.DefenseRandom),"Source support compact/policy card,action,cursor,control and RNG");vectors++;
        }
        PcSession Cui(int count=1,bool child=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.X=560;g.State.Y=2216;g.State.WorldPlayerGroup=1;
            g.State.Party=[];for(var i=0;i<count;i++){var p=PcFighter.Create(data,9,1,9);p.MaxHp=p.Hp=60000;p.MaxKi=100;p.Ki=5;p.Bp=10000;g.State.Party.Add(p);}
            if(child){g.State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=3,MaxHp=51,Ki=1,MaxKi=6,Bp=0});g.State.StoryFlags.Add("quest:3");}
            g.State.Inventory=[new(19,128),new(19,128)];g.State.StoryFlags.UnionWith(["quest:0","quest:30","quest:197"]);
            g.Move(0,0);for(var i=0;i<39;i++)g.TickStory();while(g.State.Dialogue is not null)g.AdvanceDialogue();
            Check(g.State.Battle?.Encounter==36,"Actual Cui story enters support fixture");return g;
        }
        foreach(var count in new[]{1,3,8})
        {
            var g=Cui(count,true);var start=g.Save();var before=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Hand),JsonSerializer.Serialize(g.State.Battle!.Enemies));var round=g.State.Battle.Round;
            Step(g,x=>x.UseBattleItem(0,-1));var helper=g.State.Party.Single(p=>p.Id==74);var index=g.State.Party.IndexOf(helper);
            Check(helper is{Level:17,Hp:250,MaxHp:250,Ki:58,MaxKi:58,Bp:24000,Experience:0,Curve:7,RosterIdentity:7,BattleDefense:30,BattleFavorite:3}&&!helper.CanReceiveOrders,"Exact temporary helper constructor,not fixed actor32000BP");
            Check(g.State.Party.Count==Math.Min(9,count+2)&&!g.PlanningPlayers.Contains(index)&&g.State.Battle!.Round==round+1&&g.State.Battle.VegetaSupportUsed,"Support uses physical slot,does not take a hand card and advances source round");
            Check(before==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Hand),JsonSerializer.Serialize(g.State.Battle.Enemies))&&g.State.Inventory.Count==1,"Summon consumes exactly one item without redrawing enemy cards or RNG");
            Check(!g.CanOpenBattleItems&&g.State.Battle.Events.Single().Kind==PcBattleEventKind.SupportArrival,"Typed arrival must finish before planning");Drain(g);Check(!g.CanUseVegetaSupport(0),"Support card stays unavailable after use");Reject(g,x=>x.UseBattleItem(0,-1));Reject(g,x=>x.CommitRound([new(index,0,0,0)]));
            var foe=g.State.Battle.Enemies[0];foe.MaxHp=foe.Hp=60000;foe.Bp=60000;foe.Ki=0;foe.Style=0;foe.Attack=1;foe.Defense=8;foe.Status=255;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));
            var events=g.State.Battle.Events.Where(e=>!e.EnemyActor&&e.Actor==index&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp).ToArray();
            Check(events.Count(e=>e.Kind==PcBattleEventKind.Damage)==2&&events[0].Action==0,"Temporary Vegeta turn events: "+JsonSerializer.Serialize(g.State.Battle.Events));attacks+=events.Length;Drain(g);
            var h=g.State.Party[index];Check(h.Experience==0,"No helper experience during rounds");
            g.State.Party[0].Bp=0xFFFFFF;g.State.Battle.Enemies[0].Hp=1;var guard=0;
            while(g.State.Phase==PcPhase.Battle){Check(++guard<20,"Assisted supported victory terminates");Step(g,x=>x.CommitRound([new(0,0,0,0)]));Drain(g);}
            Check(g.State.Phase==PcPhase.Victory,"Supported fight reaches actual victory");var rewardHelper=g.State.Party.Single(p=>p.Id==74);Step(g,x=>PcBattleDropChecks.FinishVictory(x));Check(rewardHelper.Experience==0,"Support excluded from original victory XP");
            Check(g.State.Party.All(p=>p.Id!=74)&&g.State.StoredParty.All(p=>p.Id!=74),"Temporary helper does not persist or become stored Vegeta");
            Check(g.State.Party.Count==count+1&&g.State.Party.Last().Curve==12,"Ordinary child survives;overwritten ninth child is restored");
            if(count==8)Check(g.State.Party.Last() is{Hp:51,Ki:6,Experience:0},"Source special ninth guest restored after reward");
            for(var i=0;i<15;i++)Step(g,x=>x.TickStory());Check(g.State.Story is null&&g.QuestFlag(29),"Supported Cui releases field once");victories++;
        }
        var defeat=Cui();Step(defeat,g=>g.UseBattleItem(0,-1));Drain(defeat);defeat.State.Party[0].Hp=0;Step(defeat,g=>g.CommitRound([]));Check(defeat.State.Phase==PcPhase.Defeat&&!defeat.QuestFlag(29),"Temporary support cannot prevent regular-party defeat");
        var malformed=Cui();malformed.UseBattleItem(0,-1);var save=JsonSerializer.Deserialize<PcSave>(malformed.Save())!;save.Battle!.VegetaSupportUsed=false;var bad=false;try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){bad=true;}Check(bad,"Malformed retained support ownership rejected");
        return [$"Independent Vegeta support: {vectors} source card/cursor/control/RNG vectors,{attacks} autonomous attacks,{victories} assisted Cui victories,{futures} canonical saved futures pass.",
            "Temporary fixed24000BP helper,one-use card,round/enemy-card preservation,no assigned card/order,no XP,ordinary defeat,field removal and ninth-child restoration are connected.",
            "Original arrival/escape/pursuit choreography/audio,aliased escape scratch,other Vegeta identities,source counter/raw-byte/clock limits and complete campaign remain unfinished;altered-stat fixtures and assisted finishes are component evidence."];
    }
}
