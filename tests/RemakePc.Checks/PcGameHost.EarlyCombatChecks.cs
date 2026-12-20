using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyEarlyCombat(PcContent content,string beamFixture,string output)
    {
        Directory.CreateDirectory(output);
        var rows=new List<object>();
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"profile"));host.title=false;
        for(var seed=0;seed<128;seed++)
        {
            var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.BeginBattle(10);
            var b=g.State.Battle!;
            b.Enemies[0].Bp=238;b.Enemies[1].Bp=426;
            foreach(var e in b.Enemies){e.Attack=2;e.Defense=2;e.Style=0;}
            for(var i=0;i<2;i++){g.State.Party[i]=PcFighter.Create(content.Data,i,i==0?0:2,2);g.State.Hand[i]=new(1,1,(byte)Enumerable.Range(0,5).First(v=>v!=g.State.Party[i].ToRecord(content.Data).FavoriteCardStyle));}
            g.State.Party[0].Bp=500;g.State.Party[1].Bp=490;g.State.Party[0].Hp=64;g.State.Party[1].Hp=57;
            g.State.AttackRandom=(byte)seed;
            host.ResetOrders();
            void Input(OriginalBattleInput x){if(!host.UpdateOriginalBattlePlanning(x))throw new InvalidDataException("Pick lost input ownership.");}
            Input(new(Confirm:true));Input(new(Confirm:true));
            for(var fighter=0;fighter<2;fighter++)
            {
                if(host.originalBattleMode!=PcBattleUiMode.Fighters)throw new InvalidDataException("Missing fighter picker.");
                Input(new(Confirm:true));Input(new(Confirm:true));
                if(host.originalBattleMode!=PcBattleUiMode.Targets)throw new InvalidDataException($"Missing target picker: {host.originalBattleMode}, player{host.activePlayer}, skill{host.selectedSkill}, target{host.selectedTarget}, round{g.State.Battle!.Round}, orders{host.orders.Count}.");
                if(host.selectedTarget!=1)Input(new(Direction:1));Input(new(Confirm:true));
            }
            b=g.State.Battle!;
            if(!b.Events[0].EnemyActor)throw new InvalidDataException("The regression must exercise enemy-first turn ordering.");
            var ally=b.Events.Where(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).ToArray();
            if(ally.Select(e=>e.Actor).Distinct().Count()!=2||ally.Any(e=>e.Target!=1))throw new InvalidDataException("Both manual attacks must retain the yellow target: "+JsonSerializer.Serialize(new{seed,b.Events,Party=g.State.Party.Select(p=>new{p.Hp,p.Status}),Enemies=b.Enemies.Select(e=>new{e.Hp})}));
            rows.Add(new{seed,Events=b.Events});
            if(seed==0)File.WriteAllText(Path.Combine(output,"resolved.json"),g.Save());
        }
        var playback=PcSession.Restore(content,File.ReadAllText(Path.Combine(output,"resolved.json")));
        var playbackTicks=0;var shown=new HashSet<int>();
        while(playback.State.Battle!.EventCursor<playback.State.Battle.Events.Count)
        {
            var b=playback.State.Battle;
            if(playbackTicks++>16000)throw new InvalidDataException("Manual round playback did not release.");
            if(!playback.BattlePresentationActive)
            {
                var ev=b.Events[b.EventCursor];
                if(!ev.EnemyActor && ev.Kind==PcBattleEventKind.Damage)shown.Add(ev.Actor);
                playback.BeginBattlePresentation();
            }
            if(playback.NativeSelectionGate is not null)playback.ConfirmNativeSelection();
            if(playback.State.Phase==PcPhase.Battle)playback.TickBattleClock();
            playback.TickBattlePresentation();
        }
        if(shown.Count!=2)throw new InvalidDataException("Both manual ally attacks must reach presentation.");
        var beam=PcSession.Restore(content,File.ReadAllText(beamFixture));
        beam.BeginBattlePresentation();
        var movie=beam.State.Battle!.Presentation!;
        var movieTicks=0;
        var intro=beam.NativeBattleCaption() ?? throw new InvalidDataException("Held beam has no native action caption.");
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        var original=beam.Save();
        var first=PcBattleUiRenderer.Render(beam,view,"Piccolo dealt 200 damage.");
        if(!first.SequenceEqual(PcBattleUiRenderer.Render(beam,view,"UNEXPECTED RESULT")))throw new InvalidDataException("Generic premature damage notice leaked over native action caption.");
        if(beam.Save()!=original)throw new InvalidDataException("Caption drawing mutated the battle.");
        File.WriteAllBytes(Path.Combine(output,"beam-charge.rgba"),first);
        var resultSeen=false;var gateSaved=false;var totalBeamTicks=0;
        while(beam.BattlePresentationActive)
        {
            var p=beam.State.Battle.Presentation!;
            if(p.SyougekihaResultCaption is null)
            {
                if(!beam.NativeBattleCaption()!.SequenceEqual(intro))throw new InvalidDataException("Damage caption appeared during the beam movie.");
                movieTicks++;
            }
            else if(!resultSeen)
            {
                resultSeen=true;
                File.WriteAllText(Path.Combine(output,"beam-result.json"),beam.Save());
                var copy=PcSession.Restore(content,beam.Save());
                if(!copy.NativeBattleCaption()!.SequenceEqual(beam.NativeBattleCaption()!))throw new InvalidDataException("Held result caption did not restore.");
            }
            if(++totalBeamTicks>5000)throw new InvalidDataException("Held beam did not finish.");
            if(beam.NativeSelectionGate is not null)
            {
                if(!gateSaved)
                {
                    gateSaved=true;var raw=beam.Save();
                    File.WriteAllText(Path.Combine(output,"beam-confirmation.json"),raw);
                    File.WriteAllBytes(Path.Combine(output,"beam-result.rgba"),PcBattleUiRenderer.Render(beam,view));
                    var copy=PcSession.Restore(content,raw);
                    beam.ConfirmNativeSelection();copy.ConfirmNativeSelection();
                    beam.TickBattlePresentation();copy.TickBattlePresentation();
                    if(beam.Save()!=copy.Save())throw new InvalidDataException("Held beam confirmation did not resume the exact next tick.");
                    continue;
                }
                beam.ConfirmNativeSelection();
            }
            beam.TickBattlePresentation();
        }
        if(movieTicks!=movie.Frames||!resultSeen)throw new InvalidDataException("Held result did not follow all movie frames.");
        return new{Passed=true,ManualRounds=rows.Count,ManualPlaybackTicks=playbackTicks,AllyAnimations=shown.Count,MovieFrames=movieTicks,ResultAfterMovie=resultSeen,ResultConfirmationSaved=gateSaved,Rows=rows};
    }
}
