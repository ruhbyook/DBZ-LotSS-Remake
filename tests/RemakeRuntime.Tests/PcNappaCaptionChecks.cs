using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNappaCaptionChecks
{
    internal static object Run(PcContent content,string fixture,string output)
    {
        var saved=File.ReadAllText(fixture);var cases=new List<object>();
        for(var variant=0;variant<3;variant++)
        {
            var g=PcSession.Restore(content,saved);var shadow=g.State.Battle!.Presentation!.NativeGraphics!;
            var live=shadow.Interactive!;var memory=live.Current.Memory.ToArray();
            if(!g.NappaFinaleActive||(memory[0x14E4]|memory[0x14E5]<<8)!=0x146)
                throw new InvalidDataException("Expected the bad Nappa impact caption fixture.");
            if(variant==1){memory[0x71B]=0x81;memory[0x71D]=8;}
            live=live with{Current=live.Current with{Memory=memory}};
            if(variant==2)live=live with{Confirmations=[..live.Confirmations,new(0x146,0x80,0)]};
            g.State.Battle.Presentation.NativeGraphics=shadow with{Interactive=live};
            var before=g.Save();var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            if(g.Save()!=before)throw new InvalidDataException("Nappa drawing changed a saved scene.");
            // The caption body is cream throughout. Portrait, border and arena
            // are outside this rectangle; no font pixels or arrow may remain.
            var blank=picture.AsSpan((176*256+78)*4,4).ToArray();
            for(var y=176;y<216;y++)for(var x=78;x<204;x++)
                if(!picture.AsSpan((y*256+x)*4,4).SequenceEqual(blank))
                    throw new InvalidDataException($"Nappa impact retained text at {x},{y}.");
            if(g.NativeSelectionGate?.VisualId==0x146||g.BeginVictoryPresentation())
                throw new InvalidDataException("Nappa impact exposed an invalid text/reward gate.");
            if(variant==0)File.WriteAllBytes(output+".rgba",picture);
            var gates=new HashSet<ushort>();var dialogue=new HashSet<ushort>();var ticks=0;var futures=0;
            while(g.BattlePresentationActive&&ticks++<1500)
            {
                var atGate=false;
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page} gate)
                {gates.Add(gate.VisualId);g.ConfirmNativeSelection();atGate=true;}
                if(ticks==1||ticks%60==0||atGate)
                {
                    var copy=PcSession.Restore(content,g.Save());g.TickBattlePresentation();copy.TickBattlePresentation();
                    if(g.Save()!=copy.Save())throw new InvalidDataException("Nappa caption repair changed a saved future.");
                    futures++;
                }
                else g.TickBattlePresentation();
                if(g.NappaFinaleActive)
                {
                    var m=g.State.Battle!.Presentation!.NativeGraphics!.Interactive!.Current.Memory;
                    var visual=(ushort)(m[0x14E4]|m[0x14E5]<<8);
                    if(visual is 0x91 or 0x92&&Enumerable.Range(0,108).Any(i=>
                        (m[0x35CE+i/18*64+i%18*2]|m[0x35CF+i/18*64+i%18*2]<<8)!=1))dialogue.Add(visual);
                    if(visual==0x146&&m[0x71B]!=0)
                        throw new InvalidDataException("Nappa's false points caption restarted.");
                }
            }
            if(g.BattlePresentationActive||!dialogue.Contains(0x91)||!dialogue.Contains(0x92)||
                g.State.Party.Single(p=>p.Id==1).Hp!=0||g.State.Battle!.EventCursor!=g.State.Battle.Events.Count||
                !g.BeginVictoryPresentation())throw new InvalidDataException($"Nappa sacrifice/reward continuation changed: variant{variant}, ticks{ticks}, active{g.BattlePresentationActive}, gates{string.Join(",",gates)}, HP{g.State.Party.Single(p=>p.Id==1).Hp}, cursor{g.State.Battle.EventCursor}/{g.State.Battle.Events.Count}, phase{g.State.Phase}.");
            cases.Add(new{Variant=variant,Ticks=ticks,SavedFutures=futures,Dialogue=dialogue.Order().ToArray(),RewardAfterScene=true});
        }
        var result=new{Passed=true,Cases=cases,AssistedFixture=true,Scope="Removes the patched-ROM points caption only; full movie parity is not asserted."};
        File.WriteAllText(output,JsonSerializer.Serialize(result));return result;
    }
}
