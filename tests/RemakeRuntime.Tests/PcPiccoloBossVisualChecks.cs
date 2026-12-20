using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcPiccoloBossVisualChecks
{
    public static object Run(PcContent content,string retained,string output)
    {
        Directory.CreateDirectory(output);var source=File.ReadAllText(retained);var checks=0;var pictures=0;var futures=0;var movieFrames=0;
        var cases=new List<object>();var enemyMoves=new HashSet<(int Actor,int Action)>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        PcSession Fixture(int seed,bool enemyKi=false)
        {
            var g=PcSession.Restore(content,source);g.State.TestAssisted=true;g.State.AttackRandom=(byte)seed;g.State.DefenseRandom=123;
            var hero=g.State.Party[0];hero.Hp=hero.MaxHp=60000;hero.Ki=hero.MaxKi=1000;hero.Bp=10000;
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=1000;e.Bp=10000;if(enemyKi){e.Attack=8;e.Defense=8;e.Style=5;e.ActionCursor=(byte)(seed/16);}}
            g.State.Hand[0]=new(8,8,5);return g;
        }
        void Capture(PcSession g,string label)
        {
            var before=g.Save();var image=PcBattleUiRenderer.Render(g,view);Check(g.Save()==before,"Boss picture reads state only.");
            File.WriteAllBytes(Path.Combine(output,label+".rgba"),image);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),before);pictures++;
            var copy=PcSession.Restore(content,before);Check(PcBattleUiRenderer.Render(copy,view).SequenceEqual(image),"Boss picture reloads exactly.");
            if(g.NativeSelectionGate is not null){g.ConfirmNativeSelection();copy.ConfirmNativeSelection();}
            if(g.State.Phase==PcPhase.Battle){g.TickBattleClock();copy.TickBattleClock();}
            g.TickMotionAudioRelease();copy.TickMotionAudioRelease();g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Saved boss movie continues identically.");futures++;
        }
        void Drain(PcSession g,string name)
        {
            var b=g.State.Battle!;var eventCount=b.Events.Count;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;var e=b.Events[index];var native=b.NativeSkills?.ContainsKey(index)==true;
                if(!native&&e.Kind is not(PcBattleEventKind.Damage or PcBattleEventKind.Counterattack)){g.AdvanceEvent();continue;}
                g.BeginBattlePresentation();var seen=new HashSet<string>();var ticks=0;
                while(b.EventCursor==index&&b.Presentation is not null)
                {
                    if(++ticks>6000)throw new InvalidDataException("Boss move or caption did not release.");
                    var p=b.Presentation;var phase=p.NativeHeader is not null?"header":p.NativeSkill is not null?"movie":p.NativeResult is not null?"result":p.SyougekihaResultCaption is not null?"caption":"finite";
                    var gate=g.NativeSelectionGate;var key=phase+"-"+(ticks/50)+"-"+gate?.Kind;
                    if(seen.Count<12&&seen.Add(key)){Capture(g,$"{name}-event-{index}-{phase}-tick-{ticks}");}
                    else
                    {
                        if(gate is not null)g.ConfirmNativeSelection();if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();
                    }
                    movieFrames++;
                }
                Check(b.EventCursor==index+1,"Each boss event retires once.");
            }
            cases.Add(new{Name=name,Events=eventCount,FinalPhase=g.State.Phase.ToString()});
        }
        var catalogue=Fixture(0).AvailableSkills(0,0).Where(slot=>slot!=0).ToArray();
        foreach(var target in new[]{0,1})foreach(var slot in catalogue)
        {
            var g=Fixture(0);g.State.Battle!.Enemies[1-target].Ki=0;var action=content.Data.ResolveAction(1,slot,8).ActionId;
            g.CommitRound([new(0,0,slot,target)]);Check(g.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Action==action),"Public Ki order resolves the actual Piccolo move.");Drain(g,$"piccolo-{action}-target-{target}");
        }
        // Assisted valid Ki cards exercise actual enemy AI proposals; render each distinct move once.
        for(var seed=0;seed<96;seed++)
        {
            var g=Fixture(seed,true);g.CommitRound([new(0,0,0,seed&1)]);var found=g.State.Battle!.Events.Where(e=>e.EnemyActor&&e.Action!=0).Select(e=>(g.State.Battle.Enemies[e.Actor].Id,e.Action)).Distinct().ToArray();
            if(found.Length==0||found.All(x=>enemyMoves.Contains(x)))continue;foreach(var x in found)enemyMoves.Add(x);Drain(g,$"ai-seed-{seed}");
        }
        Check(enemyMoves.Any(p=>p.Actor==14)&&enemyMoves.Any(p=>p.Actor==2),"Both Nappa and Raditz perform actual AI Ki moves.");
        // Actual lethal cards preserve the knockout and reward transitions.
        var victory=Fixture(0);victory.State.Party[0].Bp=0xFFFFFF;foreach(var e in victory.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;}
        for(var round=0;round<6&&victory.State.Phase==PcPhase.Battle;round++)
        {victory.State.Hand[0]=new(8,8,0);var target=victory.State.Battle!.Enemies.FindIndex(e=>e.Hp>0);victory.CommitRound([new(0,0,0,target)]);Drain(victory,$"lethal-{round}");}
        Check(victory.State.Phase==PcPhase.Victory,"Actual lethal cards defeat both story enemies.");
        Check(victory.BeginVictoryPresentation(),"The final fight uses the native EXP/level reward screens.");var rewardTicks=0;var rewardPages=new HashSet<string>();
        while(victory.VictoryPresentationActive)
        {
            if(++rewardTicks>4000)throw new InvalidDataException("Boss reward caption stalled.");var page=JsonSerializer.Serialize(victory.State.VictoryPresentation!.Page);
            if(rewardPages.Add(page))
            {
                for(var i=0;i<70&&JsonSerializer.Serialize(victory.State.VictoryPresentation!.Page)==page;i++)victory.TickVictoryPresentation();
                var saved=victory.Save();var image=victory.RenderVictoryPresentation()!;File.WriteAllBytes(Path.Combine(output,$"reward-{rewardPages.Count}.rgba"),image);File.WriteAllText(Path.Combine(output,$"reward-{rewardPages.Count}.pcsave.json"),saved);pictures++;
                var copy=PcSession.Restore(content,saved);Check(copy.RenderVictoryPresentation()!.SequenceEqual(image),"Saved reward page retains exact pixels.");futures++;
            }
            victory.ConfirmVictoryPresentation();victory.TickVictoryPresentation();
        }
        Check(victory.State.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.StoryReturn,"Native rewards return to the correct Piccolo owner.");for(var i=0;i<39;i++)victory.TickStory();
        Check(victory.QuestFlag(1)&&victory.State.Story is null,"Defeating Nappa/Raditz returns normally to King Kai.");
        var fieldSave=victory.Save();var field=PcFieldRenderer.Render(victory);File.WriteAllBytes(Path.Combine(output,"king-kai-after-boss.rgba"),field);File.WriteAllText(Path.Combine(output,"king-kai-after-boss.pcsave.json"),fieldSave);pictures++;
        Check(PcFieldRenderer.Render(PcSession.Restore(content,fieldSave)).SequenceEqual(field),"The post-boss King Kai field and Piccolo reload exactly.");

        return new{Passed=true,Checks=checks,PiccoloKiSlots=catalogue,EnemyKiMoves=enemyMoves.Select(p=>new{p.Actor,p.Action}).ToArray(),Cases=cases,MovieFrames=movieFrames,Pictures=pictures,SavedFutures=futures,RewardPages=rewardPages,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false};
    }
}
