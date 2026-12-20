using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyRaditzContinuity(PcContent content,string fixture,string output)
    {
        Directory.CreateDirectory(output);
        var rows=new List<object>();var ticks=0;var movieFrames=0;var savedFutures=0;var results=0;var holdingFrames=0;var grabCaptions=0;
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        void Play(PcSession g,string label,int desired)
        {
            for(var d=0;g.RaditzDialogueActive;d++)
            {if(d>6000)throw new InvalidDataException("Raditz dialogue did not release.");if(g.RaditzDialogueReady)g.ConfirmRaditzDialogue();g.TickRaditzDialogue();}
            File.WriteAllText(Path.Combine(output,label+"-resolved.json"),g.Save());
            var b=g.State.Battle!;var captured=false;var intro=new Dictionary<int,byte[]>();var resultTicks=new Dictionary<int,int>();
            while(b.EventCursor<b.Events.Count)
            {
                if(++ticks>24000)throw new InvalidDataException("Raditz continuity playback did not release.");
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                var p=b.Presentation!;var e=b.Events[p.Event];
                host.session=g;host.DescribeBattleEvent(e,b);
                var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                if(p.NativeResult is not null && !e.EnemyActor && e.Action is 7 or 9 && p.NativeResult.Steps==30)
                {
                    results++;var raw=g.Save();var copy=PcSession.Restore(content,raw);
                    File.WriteAllText(Path.Combine(output,label+"-native-result.json"),raw);
                    File.WriteAllBytes(Path.Combine(output,label+"-result.rgba"),PcBattleUiRenderer.Render(g,view,host.notice));
                    if(g.NativeSelectionGate is not null){g.ConfirmNativeSelection();copy.ConfirmNativeSelection();}
                    g.TickBattlePresentation();copy.TickBattlePresentation();
                    if(g.Save()!=copy.Save())throw new InvalidDataException("Native result next tick changed.");savedFutures++;continue;
                }
                if(!e.EnemyActor && e.Kind==PcBattleEventKind.Damage && e.Action is 7 or 9 && p.NativeHeader is null && p.NativeResult is null)
                {
                    if(p.SyougekihaResultCaption is null)
                    {
                        var caption=g.NativeBattleCaption()??throw new InvalidDataException("Ordinary beam still exposes its premature generic damage text.");
                        if(!intro.TryGetValue(p.Event,out var announced))intro[p.Event]=caption;
                        
                        movieFrames++;
                        if(p.Frame==300)
                        {
                            var picture=PcBattleUiRenderer.Render(g,view,host.notice);
                            if(!picture.SequenceEqual(PcBattleUiRenderer.Render(g,view,"RESULT MUST NOT SHOW")))throw new InvalidDataException("Generic result leaks over the source action caption.");
                            File.WriteAllBytes(Path.Combine(output,label+"-charging.rgba"),picture);
                            var raw=g.Save();var copy=PcSession.Restore(content,raw);
                            File.WriteAllText(Path.Combine(output,label+"-charging.json"),raw);
                            if(!picture.SequenceEqual(PcBattleUiRenderer.Render(copy,view,host.notice)))throw new InvalidDataException("Saved charge caption pixels changed.");savedFutures++;
                        }
                    }
                    else
                    {
                        var count=resultTicks.GetValueOrDefault(p.Event)+1;resultTicks[p.Event]=count;
                        if(count==30)
                        {
                            results++;var raw=g.Save();var copy=PcSession.Restore(content,raw);
                            var picture=PcBattleUiRenderer.Render(g,view,host.notice);
                            File.WriteAllText(Path.Combine(output,label+"-result.json"),raw);
                            File.WriteAllBytes(Path.Combine(output,label+"-result.rgba"),picture);
                            if(!picture.SequenceEqual(PcBattleUiRenderer.Render(copy,view,host.notice)))throw new InvalidDataException("Saved beam result pixels changed.");
                            g.TickBattlePresentation();copy.TickBattlePresentation();
                            if(g.Save()!=copy.Save())throw new InvalidDataException("Saved beam result next tick changed.");savedFutures++;continue;
                        }
                    }
                }
                if(e.Kind==PcBattleEventKind.Grab && p.Frame==20)
                {
                    var empty=PcBattleUiRenderer.Render(g,view,"");var actual=PcBattleUiRenderer.Render(g,view,host.notice);
                    for(var pixel=0;pixel<256*239;pixel++)
                        if((pixel%256<56||pixel%256>=200||pixel/256<168||pixel/256>=224)&&!actual.AsSpan(pixel*4,4).SequenceEqual(empty.AsSpan(pixel*4,4)))throw new InvalidDataException("Grab caption escaped its text box.");
                    File.WriteAllBytes(Path.Combine(output,"grab-caption.rgba"),actual);grabCaptions++;
                }
                if(e.Kind==PcBattleEventKind.HoldDamage)
                {
                    var bank=content.Data.BattleArtwork!.Skills!;
                    var clip=bank.Clips[bank.Find(0,60,false,false,0,4,scene:1)!.Value];
                    var expected=PcTransformationRenderer.RenderArena(content,clip,clip.Motion.Frames.Length-1,7);
                    if(!expected.SequenceEqual(PcBattleRenderer.Render(g)))throw new InvalidDataException("Holding damage lost the source grab pose.");
                    holdingFrames++;
                    if(p.Frame==20)
                    {
                        var empty=PcBattleUiRenderer.Render(g,view,"");var actual=PcBattleUiRenderer.Render(g,view,host.notice);
                        for(var pixel=0;pixel<256*239;pixel++)
                            if((pixel%256<56||pixel%256>=200||pixel/256<168||pixel/256>=224)&&!actual.AsSpan(pixel*4,4).SequenceEqual(empty.AsSpan(pixel*4,4)))throw new InvalidDataException("Holding caption escaped its text box.");
                        var raw=g.Save();var copy=PcSession.Restore(content,raw);
                        if(!actual.SequenceEqual(PcBattleUiRenderer.Render(copy,view,host.notice)))throw new InvalidDataException("Saved holding pose pixels changed.");savedFutures++;
                    }
                }
                if(!captured&&e.Action==desired&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.HoldDamage&&p.Frame==20)
                {
                    captured=true;var caption=g.NativeBattleCaption();
                    File.WriteAllText(Path.Combine(output,label+".json"),g.Save());
                    File.WriteAllBytes(Path.Combine(output,label+".rgba"),PcBattleUiRenderer.Render(g,view,host.notice));
                    rows.Add(new{label,e,NativeCaption=caption is not null,Scene=b.SkillVisuals?.GetValueOrDefault(p.Event)?.Scene,Frames=p.Frames});
                }
                if(g.NativeSelectionGate is not null)g.ConfirmNativeSelection();
                if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();
                g.TickBattlePresentation();
            }
        }
        foreach(var action in new[]{7,9})
        {
            var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixture,"before-first-round.json")));
            var attack=(byte)(action==7?5:8);g.State.Hand[0]=new(attack,8,5);
            var skill=g.AvailableSkills(1,0).Single(s=>s>=0&&s<100&&content.Data.ResolveAction(1,s,attack).ActionId==action);
            g.CommitRound([new(1,0,skill,0)]);Play(g,"free-beam-"+action,action);
        }
        var held=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixture,"grab-resolved.json")));
        Play(held,"grab",60);
        held.State.Hand[0]=new(1,8,1);held.CommitRound([new(1,0,0,0)]);Play(held,"hold-damage",0);
        held.State.Hand[0]=new(8,8,5);held.CommitRound([new(1,0,4,0)]);Play(held,"finishing-beam",9);
        if(held.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Connected grab/hold/beam did not finish Raditz.");
        if(movieFrames!=551+482+525||results!=3||holdingFrames==0||savedFutures<3||grabCaptions!=1)throw new InvalidDataException($"Coverage: movie{movieFrames}, results{results}, hold{holdingFrames}, saved{savedFutures}.");
        return new{Passed=true,Ticks=ticks,OrdinaryBeamFrames=movieFrames,DelayedResults=results,HoldingFrames=holdingFrames,GrabCaptionBounds=grabCaptions,SavedFutures=savedFutures,Rows=rows};
    }
}
