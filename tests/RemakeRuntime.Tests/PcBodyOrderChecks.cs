using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcBodyOrderChecks
{
    internal static void Run(PcContent content,byte[] rom,string inputPath,string output)
    {
        var inputs=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;
        var checks=0;var futures=0;var sourceCases=0;var ticks=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);
            Check(copy.Save()==saved,"Canonical body-order save");action(game);action(copy);
            Check(game.Save()==copy.Save(),"Body-order exact saved continuation");
            Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Body-order continuation validates");futures++;
        }
        void Drain(PcSession game)
        {
            for(var count=0;game.State.Battle is{} b&&b.EventCursor<b.Events.Count;count++)
            {
                Check(count<10000,"Body-order presentation terminates");
                if(b.Presentation is not null)
                {if(game.SuperSaiyanNeedsConfirmation)Step(game,s=>s.ConfirmSuperSaiyanCaption());else game.TickBattlePresentation();}
                else Step(game,s=>s.AdvanceEvent());
            }
        }
        object Prefix(BattleRecord p)=>new{p.SlotFlags,p.CardId,p.Level,p.CurrentHp,p.CurrentKi,p.BaseBattlePower,p.MaxHp,p.MaxKi,p.FavoriteCardStyle};
        string Prefixes(BattleRecord[] records)=>JsonSerializer.Serialize(records.Select(Prefix));
        var game=PcSession.Restore(content,File.ReadAllText(inputs.GetProperty("Switched").GetString()!));Drain(game);
        var original=game.Save();var bound=game.State.Story!.GinyuParty!.Body.Player;
        Check(bound==1&&game.State.Party[bound].Id==49,"Read-only late checkpoint contains successful Body Change");
        Step(game,s=>s.ReorderParty([1,0]));
        Check(game.State.Story!.GinyuParty!.Body.Player==bound&&game.State.Party[0].Id==49,
            "Party ordering must retain the source physical Body Change slot, rather than move it with Ginyu");

        // Compare the moved-slot KO/repeat rules with the unchanged source
        // projection. These are assisted components, not campaign victories.
        foreach(var selectedPlayer in new[]{0,1})foreach(var selectedEnemy in new[]{0,1})foreach(var ko in new[]{0,1,2})
        {
            var ps=game.State.Party.Select(p=>p.ToRecord(content.Data)).ToArray();
            var es=game.State.Battle!.Enemies.Select(p=>p.ToRecord(content.Data)).ToArray();
            var body=JsonSerializer.Deserialize<PcPartyBodyState>(JsonSerializer.Serialize(game.State.Story!.GinyuParty!.Body))!;
            if(ko is 0 or 2){ps[bound].CurrentHp=0;ps[bound].SlotFlags&=191;}
            if(ko is 1 or 2){es[body.Enemy].CurrentHp=0;es[body.Enemy].SlotFlags&=191;}
            var expected=PcGinyuPartyReference.Complete(rom,ps,es,selectedPlayer,selectedEnemy,bound,body.Enemy,body.SavedEnemyId,body.SavedEnemyFavorite);
            PcPartyBodyRules.Complete(ps,es,selectedPlayer,selectedEnemy,body);
            Check(Prefixes(ps)==Prefixes(expected.Players)&&Prefixes(es)==Prefixes(expected.Enemies)&&body.State==expected.State,
                "Moved lineup retains exact source physical-pair KO and six-HP restoration");sourceCases++;
        }
        foreach(var pi in new[]{0,1})foreach(var ei in new[]{0,1})
        {
            var ps=game.State.Party.Select(p=>p.ToRecord(content.Data)).ToArray();var es=game.State.Battle!.Enemies.Select(p=>p.ToRecord(content.Data)).ToArray();
            var expected=PcGinyuPartyReference.Repeat(rom,ps,es,pi,ei,bound);
            var body=new PcPartyBodyState{State=2,Player=bound};var working=BattleRecordSnapshot.FromRecord(ps[pi]).ToRecord();
            PcPartyBodyRules.Prepare(ps,es[ei],body);PcGinyuBodyRules.CopyBody(working,ps[pi]);PcPartyBodyRules.Stage(ps[pi],es[ei],pi,ei,body);
            Check(Prefixes(ps)==Prefixes(expected.Players)&&Prefixes(es)==Prefixes(expected.Enemies),"Moved lineup preserves source repeat prepass");sourceCases++;
        }

        game.State.TestAssisted=true;
        // Isolate the original retention trick without replaying the campaign.
        // The other opponent is explicitly pre-defeated; the bound opponent is
        // defeated by an actual native attack, not by a forged victory state.
        var battle=game.State.Battle!;battle.Enemies[1].Hp=0;battle.Enemies[1].BodyFlags=(byte)(battle.Enemies[1].BodyFlags!.Value&191);
        battle.Enemies[0].Hp=1;battle.Enemies[0].Bp=1;battle.Enemies[0].Ki=0;battle.Enemies[0].Style=0;battle.Enemies[0].Attack=battle.Enemies[0].Defense=1;
        game.State.Party[0].Hp=game.State.Party[0].MaxHp;game.State.Party[0].Bp=0x700000;game.State.Hand[0]=new(8,8,0);
        Step(game,s=>s.CommitRound([new(0,0,0,0)]));Drain(game);
        Check(game.State.Phase==PcPhase.Victory&&game.State.Party[0].Id==49&&game.State.Story!.GinyuParty!.Body.State==0,
            "Actual bound-enemy KO retains Ginyu in the moved slot");
        Check(game.State.Party[bound].Hp==6,"Source restores the replacement at the original physical slot to six HP");
        Step(game,s=>PcBattleDropChecks.FinishVictory(s));
        for(var budget=0;game.State.Story is not null;budget++)
        {
            Check(budget<1400,"Retained Ginyu reaches field control through the actual receipt/movie");
            if(game.State.Dialogue is not null)Step(game,s=>s.AdvanceDialogue());
            else if(game.NamekStoryConfirmation)Step(game,s=>s.ContinueNamekStoryPage());
            else {Check(game.StoryNeedsTicks,"Retained Ginyu has a live story continuation");Step(game,s=>s.TickStory());ticks++;}
        }
        Check(game.State.Phase==PcPhase.Field&&game.State.Battle is null&&game.State.Map==16&&game.State.Party.Any(p=>p.Id==49),
            "Ginyu remains playable on the native Namek field after the victory movie");
        var captain=game.State.Party.Single(p=>p.Id==49);
        Check(game.State.StoredParty.Any(p=>p.Id==49&&p.Curve==captain.Curve),"Source field storage retains the captured identity");
        Step(game,s=>s.ReorderParty([1,0]));
        Step(game,s=>s.BeginBattle(74));var index=game.State.Party.FindIndex(p=>p.Id==49);
        Check(index>=0&&game.PlanningPlayers.Contains(index),"Retained Ginyu can enter a later ordinary battle");
        game.State.Hand[0]=new(8,8,0);Step(game,s=>s.CommitRound([new(index,0,0,0)]));Drain(game);
        Check(game.State.Party.Any(p=>p.Id==49),"Retained Ginyu performs an ordinary later attack");
        // The preceding attack can defeat its entire formation. Finish that
        // earned native result before testing the skill in the next encounter.
        if(game.State.Phase==PcPhase.Victory){Step(game,s=>PcBattleDropChecks.FinishVictory(s));Step(game,s=>s.BeginBattle(74));}
        var retained=game.State.Party.FindIndex(p=>p.Id==49);var target=game.State.Battle!.Enemies.FindIndex(e=>e.Hp>0&&e.BattlePresent);
        Check(retained>=0&&target>=0,"Retained late route has a living Body Change caster/opponent");
        game.State.Party[retained].Hp=game.State.Party[retained].MaxHp;game.State.Party[retained].Ki=game.State.Party[retained].MaxKi;game.State.Party[retained].Bp=0x700000;game.State.Party[retained].Status=0;
        foreach(var e in game.State.Battle.Enemies){e.Bp=1;e.Ki=0;e.Style=0;e.Attack=e.Defense=1;e.Status=0x81;}
        game.State.Hand[0]=new(8,8,5);Check(game.AvailableSkills(retained,0).Contains(4),"Actually retained Ginyu exposes later Body Change");
        Step(game,s=>s.CommitRound([new(retained,0,4,target)]));Drain(game);
        Check(game.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch&&!e.Missed)&&game.State.Battle.BodyChange is{State:2},"Actual retained Ginyu casts Body Change in the later battle");
        File.WriteAllText(output+".later-body.pcsave.json",game.Save());
        foreach(var pair in inputs.GetProperty("InputSha256").EnumerateObject())
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(inputs.GetProperty(pair.Name).GetString()!))).Equals(pair.Value.GetString(),StringComparison.OrdinalIgnoreCase),"Read-only source fixture preserved");
        var report=new{Passed=true,Checks=checks,OriginalComparisons=sourceCases,SavedFutures=futures,StoryTicks=ticks,
            GinyuRetainedThroughField=true,LaterOrdinaryAttack=true,LaterBodyChangeImplemented=true,
            OriginalCpuExecuted=false,RomRequiredAtRuntime=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,CampaignComplete=false};
        File.WriteAllText(output,JsonSerializer.Serialize(report));Console.WriteLine(JsonSerializer.Serialize(report));
    }
}
