using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyNappaFinale(PcContent content,string output)
    {
        Directory.CreateDirectory(output);var g=PcSession.New(content,seed:0x3471,skipOpening:true);g.State.TestAssisted=true;
        g.State.Map=5;g.State.X=1200;g.State.Y=1200;
        g.State.Party=[PcFighter.Create(content.Data,0,0,1),PcFighter.Create(content.Data,9,1,1),PcFighter.Create(content.Data,1,2,1)];
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=2000000;}
        g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();g.BeginBattle(20);g.State.Battle!.Enemies[0].Hp=1;
        g.CommitRound([new(0,0,0,0)]);var b=g.State.Battle!;
        if(g.State.Phase!=PcPhase.Victory||b.Events.Last().Kind!=PcBattleEventKind.NappaSacrifice||g.State.Party[2].Hp!=0)throw new InvalidDataException("Nappa victory omitted Piccolo's death.");
        File.WriteAllText(Path.Combine(output,"pending.json"),g.Save());
        g=PcSession.Restore(content,g.Save());b=g.State.Battle!;
        while(b.Events[b.EventCursor].Kind!=PcBattleEventKind.NappaSacrifice)
        {
            g.BeginBattlePresentation();var previous=0;
            while(g.BattlePresentationActive&&previous++<3000){if(g.NativeSelectionGate is not null)g.ConfirmNativeSelection();g.TickBattlePresentation();}
            if(g.BattlePresentationActive)throw new InvalidDataException("Preceding Nappa attack stuck.");
        }
        g.BeginBattlePresentation();
        if(!g.NappaFinaleActive)throw new InvalidDataException("Missing original Nappa finale: "+g.NativeGraphicsUnavailableReason+" / "+b.NativeGraphicsResidencyUnavailable);
        var ticks=0;var saves=0;var held=false;
        while(g.BattlePresentationActive&&ticks<2400)
        {
            if(ticks%40==0)
            {
                var s=g.Save();var copy=PcSession.Restore(content,s);if(copy.Save()!=s)throw new InvalidDataException("Noncanonical Nappa finale save.");
                var graphics=b.Presentation!.NativeGraphics!.Interactive!.Current;
                File.WriteAllText(Path.Combine(output,$"state-{ticks}.json"),JsonSerializer.Serialize(new{graphics.Screens,graphics.Tiles,graphics.Oam,graphics.Vram,graphics.Cgram}));
                File.WriteAllBytes(Path.Combine(output,$"state-{ticks}.wram"),graphics.Memory);
                var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));if(!picture.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))))throw new InvalidDataException("Reloaded Nappa finale changed picture.");
                File.WriteAllBytes(Path.Combine(output,$"frame-{ticks}.rgba"),picture);saves++;
            }
            if(!held&&g.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation} gate)
            {
                for(var wait=0;wait<8;wait++)g.TickBattlePresentation();
                if(!g.NappaFinaleActive||g.NativeSelectionGate?.VisualId!=gate.VisualId)throw new InvalidDataException("Nappa dialogue skipped its confirmation.");
                File.WriteAllText(Path.Combine(output,"dialogue-gate.json"),g.Save());held=true;ticks+=8;
            }
            if(g.NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattlePresentation();ticks++;
        }
        if(g.BattlePresentationActive)throw new InvalidDataException("Nappa finale did not finish.");
        File.WriteAllText(Path.Combine(output,"finished.json"),g.Save());
        return new{Passed=true,Ticks=ticks,SavedFrames=saves,PiccoloHp=g.State.Party[2].Hp,Effect=105,ConfirmationWaitPreserved=held,ConnectedStory=VerifyNappaStory(content,output),Assisted=true};
    }
}
