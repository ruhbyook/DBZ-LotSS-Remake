using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcPartyOrderChecks
{
    internal static string[] Run(PcContent content,string output)
    {
        var checks=0;var futures=0;var refusals=0;var permutations=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        string OtherState(PcSession s){var n=JsonNode.Parse(s.Save())!;n.AsObject().Remove("Party");return n.ToJsonString();}
        void Refuse(PcSession s,Action a)
        {
            var before=s.Save();try{a();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException)
            {Check(s.Save()==before,"Rejected order changed live state");refusals++;return;}
            throw new InvalidOperationException("Invalid order was accepted");
        }
        void Step(PcSession s,Action<PcSession> command)
        {
            var copy=PcSession.Restore(content,s.Save());command(s);command(copy);
            Check(s.Save()==copy.Save(),"Order saved future differs");Check(PcSession.Restore(content,s.Save()).Save()==s.Save(),"Order future is not canonical");futures++;
        }
        IEnumerable<int[]> Orders(int[] prefix,int[] left)
        {
            if(left.Length==0){yield return prefix;yield break;}
            foreach(var i in left)foreach(var order in Orders([..prefix,i],left.Where(x=>x!=i).ToArray()))yield return order;
        }
        var field=PcSession.New(content,skipOpening:true);var initial=field.Save();
        Check(field.CanReorderParty,"Ordinary field order unavailable");
        Check(field.CanOpenPartyStatus&&field.PartyStatus.Count==2&&field.Save()==initial,"Status view must not change game state");
        var before=OtherState(field);var records=field.State.Party.Select(p=>JsonSerializer.Serialize(p)).ToArray();
        Step(field,s=>s.ReorderParty([1,0]));
        Check(field.State.Party.Select(p=>JsonSerializer.Serialize(p)).SequenceEqual(records.AsEnumerable().Reverse()),"Whole records must follow new order");
        Check(OtherState(field)==before&&!field.State.TestAssisted,"Order changed RNG, economy, time or assistance");
        Check(field.PartyStatus.Select(p=>p.Index).SequenceEqual(new[]{0,1})&&field.PartyStatus[0].Name==content.Data.Actor(1).Name,"Status rows must reflect committed order");
        File.WriteAllText(PcCapturePaths.State(content,output,"party-order-field"),field.Save());
        Step(field,s=>s.ReorderParty([0,1]));Check(OtherState(field)==before,"Identity order changed state");
        foreach(var bad in new int[][]{[],[0],[0,0],[-1,1],[0,2],[0,1,2]})Refuse(field,()=>field.ReorderParty(bad));
        Refuse(field,()=>field.ReorderParty(null!));

        // Synthetic formation cases are explicitly assisted, not campaign runs.
        // Distinct HP/Ki/status/XP and a KO detect partial-record swaps or healing.
        var many=PcSession.New(content,skipOpening:true);many.State.TestAssisted=true;
        for(var i=0;i<4;i++)many.State.Party.Add(PcFighter.Create(content.Data,content.Data.EarthReturn.HumanActors[i],i+3,9));
        for(var i=0;i<many.State.Party.Count;i++)
        {var p=many.State.Party[i];p.Hp=i==3?0:p.MaxHp-i;p.Ki=Math.Max(0,p.MaxKi-i);p.Experience+=i;p.Status=(byte)i;}
        many=PcSession.Restore(content,many.Save());var manySave=many.Save();
        records=many.State.Party.Select(p=>JsonSerializer.Serialize(p)).ToArray();before=OtherState(many);
        foreach(var order in Orders([],Enumerable.Range(0,6).ToArray()))
        {
            var g=PcSession.Restore(content,manySave);Step(g,s=>s.ReorderParty(order));
            Check(g.State.Party.Select(p=>JsonSerializer.Serialize(p)).SequenceEqual(order.Select(i=>records[i])),"Formation lost a record's fields");
            Check(OtherState(g)==before,"Formation changed unrelated state");permutations++;
        }
        var last=PcSession.Restore(content,manySave);last.ReorderParty([5,4,3,2,1,0]);
        File.WriteAllText(PcCapturePaths.State(content,output,"party-order-six"),last.Save());
        var opening=PcSession.New(content);Check(!opening.CanReorderParty,"Opening is not an order boundary");Refuse(opening,()=>opening.ReorderParty([1,0]));
        var recovering=PcSession.New(content,skipOpening:true);recovering.State.Party[0].Hp=5;recovering.State.Inventory=[new(0,0)];recovering.BeginFieldRecovery(0,0);
        Check(!recovering.CanReorderParty,"Recovery owns target indices");Refuse(recovering,()=>recovering.ReorderParty([1,0]));
        var pending=PcSession.New(content,skipOpening:true);pending.State.PendingFieldScript=0;
        Check(!pending.CanReorderParty,"Pending script is not an order boundary");Refuse(pending,()=>pending.ReorderParty([1,0]));

        // Real native battle operations after reordering. Test reductions are
        // declared assisted. No original CPU or battle shortcut executes.
        field.State.TestAssisted=true;field.BeginBattle(74);
        Check(field.CanReorderParty&&field.CanOpenPartyStatus,"Stable battle status admits party ordering");
        Step(field,s=>s.ReorderParty([1,0]));Step(field,s=>s.ReorderParty([1,0]));
        var goku=field.State.Party.FindIndex(p=>p.Curve==0);var oldLevel=field.State.Party[goku].Level;
        field.State.Party[goku].Hp=5;field.State.Inventory=[new(0,0)];
        Step(field,s=>s.UseBattleItem(0,goku));
        Check(field.State.Party[goku].Level==oldLevel+1&&field.State.Party[0].Curve==2,"Critical recovery must target reordered Goku, not the old slot");
        foreach(var enemy in field.State.Battle!.Enemies){enemy.Hp=1;enemy.Bp=1;enemy.Ki=0;}
        for(var i=0;i<5;i++)field.State.Hand[i]=new(8,8,0);
        Step(field,s=>s.CommitRound(s.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray()));
        while(field.State.Battle!.EventCursor<field.State.Battle.Events.Count)Step(field,s=>s.AdvanceEvent());
        Check(field.State.Party[0].Curve==2&&field.State.Party[1].Curve==0,"Combat changed committed order");
        File.WriteAllText(PcCapturePaths.State(content,output,"party-order-combat"),field.Save());
        return [$"Native field party order: {checks} assertions, {permutations} six-character permutations, {futures} exact saved futures, {refusals} atomic guards; complete fighter/KO preservation, unchanged RNG/economy/clocks, reordered status and actual assisted critical recovery/combat pass. UI compiles; extended battle/training order is checked separately. Physical dialog remains unqualified. No earned campaign claim."];
    }
}
