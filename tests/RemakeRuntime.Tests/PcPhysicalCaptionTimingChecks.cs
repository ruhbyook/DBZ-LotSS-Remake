using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcPhysicalCaptionTimingChecks
{
    public static object Run(PcContent content,string retained,string output)
    {
        Directory.CreateDirectory(output);var source=File.ReadAllText(retained);
        var checks=0;var pictures=0;var futures=0;var cases=0;var movieTicks=0;var resultTicks=0;
        void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);checks++;}
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        void Tick(PcSession g)
        {
            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
            if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();
        }
        string Domain(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.Inventory,
            g.State.AttackRandom,g.State.DefenseRandom,g.State.Battle!.Enemies,g.State.Battle.Events});
        void Snapshot(PcSession g,string label)
        {
            var pixels=PcBattleUiRenderer.Render(g,view,"EARLY DAMAGE MUST NOT APPEAR");
            File.WriteAllBytes(Path.Combine(output,label+".rgba"),pixels);pictures++;
            File.WriteAllText(Path.Combine(output,label+".pcsave.json"),g.Save());
            var a=PcSession.Restore(content,g.Save());var b=PcSession.Restore(content,g.Save());
            Check(PcBattleUiRenderer.Render(a,view,"EARLY DAMAGE MUST NOT APPEAR").SequenceEqual(pixels),"Saved caption picture changed.");
            for(var i=0;i<8&&a.BattlePresentationActive;i++){Tick(a);Tick(b);}
            Check(a.Save()==b.Save(),"Saved caption future changed.");futures++;
        }
        foreach(var enemy in new[]{false,true})
        foreach(var variant in new[]{"hit","miss","blocked","knockout"})
        foreach(var speed in new byte[]{0,4})
        {
            var g=PcSession.Restore(content,source);var b=g.State.Battle!;var index=enemy?2:7;
            var value=b.Events[index];var result=variant=="miss"?0:variant=="blocked"?2:3;
            b.Events[index]=value with{Damage=variant is "miss" or "blocked"?0:12,Missed=variant=="miss",Ko=variant=="knockout"};
            b.PhysicalVisuals![index]=b.PhysicalVisuals[index] with{Result=result};
            b.EventCursor=index;b.Presentation=null;g.State.TextSpeed=speed;
            g.BeginBattlePresentation();var p=b.Presentation!;
            var name=$"{(enemy?"Dodoria":"Gohan")}-{variant}-speed{speed}";var domain=Domain(g);
            Check(p.MotionClip is not null&&p.NativeSkill is null,"Expected saved physical fallback.");
            for(var frame=0;frame<p.Frames;frame++)
            {
                Check(p.SyougekihaResultCaption is null&&g.NativeBattleCaption() is null,"Result began before the attack ended.");
                if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                {
                    var clean=PcBattleUiRenderer.Render(g,view);
                    Check(PcBattleUiRenderer.Render(g,view,"EARLY DAMAGE MUST NOT APPEAR").SequenceEqual(clean),"Host notice leaked onto the attack.");
                    Snapshot(g,name+"-movie-"+frame);
                }
                Tick(g);movieTicks++;
            }
            Check(p.SyougekihaResultCaption is{Memory:not null}&&p.Frame==p.Frames-1,"Attack did not enter its result phase.");
            var memory=new EffectVmMemory(p.SyougekihaResultCaption!.Memory!);
            var expected=variant=="miss"?4:variant=="blocked"?3:variant=="knockout"?(enemy?2:0x67):1;
            Check(memory.ReadWord(0x14E4)==expected,"Wrong source damage/miss/knockout message.");
            Check(memory.ReadLong(0x14CF)==b.Events[index].Damage,"Result lost the committed damage.");
            Check(memory.ReadByte(0xB6)==(enemy?3:4),"Result selected the wrong target side.");
            Snapshot(g,name+"-result-start");
            var resultStart=g.Save();var ticks=0;
            while(g.BattlePresentationActive)
            {
                Check(Domain(g)==domain,"Presentation reapplied damage or changed cards/Ki/RNG.");
                Check(p.Frame==p.Frames-1,"Result restarted the attack animation.");
                Tick(g);resultTicks++;if(++ticks>2048)throw new InvalidDataException("Result did not finish.");
            }
            Check(Domain(g)==domain,"Result changed committed gameplay state.");
            var midpoint=PcSession.Restore(content,resultStart);
            for(var i=0;i<ticks/2;i++)Tick(midpoint);
            Snapshot(midpoint,name+"-result-text");cases++;
        }
        Check(File.ReadAllText(retained)==source,"Retained source save changed.");
        return new{Passed=true,Checks=checks,Cases=cases,Pictures=pictures,SavedFutures=futures,
            MovieTicks=movieTicks,ResultTicks=resultTicks,SourceSaveReadOnly=true,TestAssisted=true,EarnedCampaignEvidence=false};
    }
}
