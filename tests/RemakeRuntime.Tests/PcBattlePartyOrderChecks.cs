using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
internal static class PcBattlePartyOrderChecks
{
    internal static void Run(PcContent content,string inputPath,string output)
    {
        var inputs=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;
        var checks=0;var futures=0;var guards=0;var rounds=0;var reorders=0;
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        PcSession Fixture(string key)=>PcSession.Restore(content,File.ReadAllText(inputs.GetProperty(key).GetString()!));
        string Other(PcSession s)
        {
            var n=JsonNode.Parse(s.Save())!;n.AsObject().Remove("Party");
            if(n["Battle"] is JsonObject b)foreach(var k in new[]{"Events","EventCursor","PhysicalVisuals","SkillVisuals","SuperSaiyanVisuals","Hud","Holder","AcidTargets","SpiritBomb"})b.Remove(k);
            n["Story"]?["GinyuParty"]?["Body"]?.AsObject().Remove("Player");return n.ToJsonString();
        }
        void Step(PcSession s,Action<PcSession> action)
        {
            var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical lineup save");action(s);action(copy);
            Check(s.Save()==copy.Save(),"Identical saved lineup future");Check(PcSession.Restore(content,s.Save()).Save()==s.Save(),"Lineup future validates");futures++;
        }
        void Drain(PcSession s)
        {
            while(s.State.Battle is{} b&&b.EventCursor<b.Events.Count)
            {
                if(b.Presentation is not null)
                {if(s.SuperSaiyanNeedsConfirmation)Step(s,x=>x.ConfirmSuperSaiyanCaption());else s.TickBattlePresentation();}
                else Step(s,x=>x.AdvanceEvent());
            }
        }
        void Refuse(PcSession s,Action action)
        {
            var before=s.Save();try{action();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException)
            {Check(s.Save()==before,"Invalid lineup is atomic");guards++;return;}throw new Exception("Invalid lineup accepted");
        }
        void Order(PcSession s,int[] order)
        {
            Check(s.CanReorderParty,"Stable status boundary admits lineup");var before=Other(s);var records=s.State.Party.Select(p=>JsonSerializer.Serialize(p)).ToArray();
            Step(s,x=>x.ReorderParty(order));
            Check(s.State.Party.Select(p=>JsonSerializer.Serialize(p)).SequenceEqual(order.Select(i=>records[i])),"Every complete fighter record follows its selected row");
            Check(Other(s)==before,"Lineup preserves clocks,RNG,stored records,story,hand,inventory and economy");
            Check(s.State.Battle is null||s.State.Battle.Events.Count==0&&s.State.Battle.EventCursor==0&&s.State.Battle.Hud is null,"No consumed event retains old row indices");reorders++;
        }
        var field=PcSession.New(content,skipOpening:true);Order(field,[1,0]);
        var normal=PcSession.New(content,skipOpening:true);normal.State.TestAssisted=true;normal.State.Party[1].Hp=0;normal.BeginBattle(18);
        normal.State.Battle!.AcidTargets.Add(0);normal.State.Battle.RepeatedSide=1;normal.State.Battle.RepeatedTarget=0;normal.State.Battle.RepeatedCount=2;
        Order(normal,[1,0]);Check(normal.State.Party[0].Hp==0&&normal.State.Battle.AcidTargets.SetEquals([0]),"KO follows its fighter while source acid history stays on its physical slot");
        Check(normal.State.Battle.RepeatedTarget==0&&normal.State.Battle.RepeatedCount==2,"Source physical-slot repeated target memory is retained");
        Refuse(normal,()=>normal.ReorderParty([0,0]));Refuse(normal,()=>normal.ReorderParty([0]));Refuse(normal,()=>normal.ReorderParty([-1,0]));Refuse(normal,()=>normal.ReorderParty(null!));
        normal.State.Hand[0]=new(8,8,0);Step(normal,x=>x.CommitRound([new(1,0,0,0)]));rounds++;
        Check(!normal.CanReorderParty,"Pending action blocks lineup");Refuse(normal,()=>normal.ReorderParty([1,0]));

        var final=Fixture("Final");var reverse=Enumerable.Range(0,final.State.Party.Count).Reverse().ToArray();Order(final,reverse);
        var gi=final.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);final.State.Hand[0]=new(8,8,0);
        Step(final,x=>x.CommitRound([new(gi,0,0,0)]));rounds++;Drain(final);
        Check(final.State.Story?.FinalFrieza is not null,"Reordered actual final owner continues its next round");

        var held=Fixture("Held");Check(!held.CanReorderParty,"Saved in-flight grab blocks lineup until it finishes");Refuse(held,()=>held.ReorderParty([1,0]));Drain(held);Check(held.State.Battle is{RaditzStage:PcRaditzStage.Held,Holder:not null},"Retained held-Raditz boundary");
        var holder=held.State.Battle!.Holder!.Value;Order(held,[1,0]);Check(held.State.Battle.Holder==1-holder,"Grab remains attached to Goku after lineup");
        var piccolo=held.State.Party.FindIndex(p=>p.Curve==2);held.State.Hand[0]=new(8,8,5);
        Step(held,x=>x.CommitRound([new(piccolo,0,4,0)]));rounds++;
        Check(held.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Actor==piccolo&&e.Action==9),"Reordered Piccolo executes the real held cannon");Drain(held);

        var charge=PcSession.New(content,skipOpening:true);charge.State.TestAssisted=true;
        charge.State.Party=[PcFighter.Create(content.Data,58,0,20),PcFighter.Create(content.Data,1,2,20)];
        foreach(var p in charge.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=40;}
        charge.State.Hand[0]=new(8,8,5);charge.BeginBattle(18);foreach(var e in charge.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=40;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=255;}
        Step(charge,x=>x.CommitRound([new(0,0,6,0)]));rounds++;Drain(charge);Check(charge.IsChargingSpiritBomb(0),"Actual charged Spirit Bomb retained");
        var amount=charge.State.Battle!.SpiritBomb!.Charge;Order(charge,[1,0]);Check(charge.IsChargingSpiritBomb(1)&&!charge.IsChargingSpiritBomb(0)&&charge.State.Battle.SpiritBomb!.Charge==amount,"Charge and its command follow Goku without reset");
        Step(charge,x=>x.CommitRound([new(1,-1,PcSession.KeepSpiritBomb,0)]));rounds++;Drain(charge);
        Check(charge.IsChargingSpiritBomb(1),"Reordered Goku continues charging with the real Ki cost");

        var switched=Fixture("Switched");Drain(switched);var oldPlayer=switched.State.Story!.GinyuParty!.Body.Player;
        Check(oldPlayer==1&&switched.State.Party[oldPlayer].Id==49,"Retained actual successful Body Switch");Order(switched,[1,0]);
        Check(switched.State.Story!.GinyuParty!.Body.Player==oldPlayer&&switched.State.Party[0].Id==49,"Switched fighter moves while the source long-record binding stays on its old physical row");
        switched.State.Hand[0]=new(8,8,5);foreach(var enemy in switched.State.Battle!.Enemies){enemy.Style=0;enemy.Attack=enemy.Defense=1;enemy.Status=0x81;}
        Step(switched,x=>x.CommitRound([new(0,0,4,1)]));rounds++;Check(switched.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch&&!e.EnemyActor&&e.Actor==0),"Reordered switched fighter executes its real return switch");Drain(switched);

        var solo=Fixture("Solo");solo.State.TestAssisted=true;solo.State.Inventory.Add(new(19,128));Step(solo,x=>x.UseBattleItem(x.State.Inventory.Count-1,-1));Drain(solo);
        Check(solo.State.Party.Count==2&&solo.State.Party[1].Id==74&&!solo.CanSwapPartyOrderRows(0,1),"Automatic support is not a manual lineup row");
        Refuse(solo,()=>solo.ReorderParty([1,0]));var soloBefore=solo.Save();Step(solo,x=>x.ReorderParty([0,1]));Check(solo.Save()==soloBefore,"Identity order does not affect solo Ginyu/support");
        Step(solo,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(solo);

        var training=PcSession.New(content,skipOpening:true);training.State.TestAssisted=true;training.State.Map=7;training.State.X=128;training.State.Y=95;training.State.Facing=1;
        training.State.Party=[PcFighter.Create(content.Data,0,0,8)];training.State.StoredParty=[PcFighter.Create(content.Data,9,1,9),PcFighter.Create(content.Data,1,2,8)];training.State.StoryFlags.Add("chapter:king-kai");
        Step(training,x=>x.Talk());for(var i=0;training.State.Dialogue is not null&&i<25;i++)Step(training,x=>x.AdvanceDialogue());
        Check(training.InKingKaiTraining&&!training.CanReorderParty,"Training command owner must open its general menu first");Refuse(training,()=>training.ReorderParty([0]));
        Step(training,x=>x.ChooseKingKaiCommand(2));var ts=training.Save();Step(training,x=>x.ReorderParty([0]));Check(training.Save()==ts&&training.State.KingKaiMenu==PcKingKaiMenu.GeneralMenu,"One-character training lineup preserves menu and resources");
        Step(training,x=>x.BackFromKingKaiMenu());Check(training.State.KingKaiMenu==PcKingKaiMenu.Commands,"Training returns to commands normally");
        var opening=PcSession.New(content);Check(!opening.CanReorderParty,"Opening scene blocks lineup");Refuse(opening,()=>opening.ReorderParty([1,0]));
        foreach(var pair in inputs.GetProperty("InputSha256").EnumerateObject())
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(inputs.GetProperty(pair.Name).GetString()!))).Equals(pair.Value.GetString(),StringComparison.OrdinalIgnoreCase),"Retained player/source fixture unchanged");
        var report=new{Passed=true,Checks=checks,Reorders=reorders,ActualRounds=rounds,SavedFutures=futures,AtomicRefusals=guards,
            HeldCannon=true,SpiritBombContinuation=true,BodySwitchContinuation=true,TrainingMenuReturn=true,AutomaticVegetaSlotFixed=true,
            OriginalCpuExecuted=false,RomRequired=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,HumanKiSessionsUsed=0,CampaignComplete=false};
        File.WriteAllText(output,JsonSerializer.Serialize(report));Console.WriteLine("PASS native battle lineup: "+JsonSerializer.Serialize(report));
    }
}
