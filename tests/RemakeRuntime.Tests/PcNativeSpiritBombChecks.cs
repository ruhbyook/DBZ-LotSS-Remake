using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeSpiritBombChecks
{
    internal static object Run(PcContent content,string output)
    {
        Directory.CreateDirectory(output);
        var data=content.Data;var bank=data.BattleArtwork!.Skills!;
        var solo=data.Encounters.Where(row=>row.Slots.Count(id=>id is not null)==1)
            .GroupBy(row=>row.Slots.First(id=>id is not null)!.Value).Select(group=>group.First()).ToArray();
        var missing=solo.First(row=>bank.Find(58,53,false,false,data.BattleArtwork.MapFlags[0],4,0,6,
            row.Slots.First(id=>id is not null)) is null);
        var cases=new List<object>();
        string Sha(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        foreach(var mode in new[]{"gather","small","charged"})
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
            game.State.Party=[PcFighter.Create(data,58,0,20)];
            var actor=game.State.Party[0];actor.Hp=actor.MaxHp=60000;actor.Ki=actor.MaxKi=200;actor.Bp=40;
            actor.Attack=actor.Defense=8;actor.Style=5;game.State.Hand[0]=new(8,8,5);
            game.BeginBattle(missing.Id);
            foreach(var foe in game.State.Battle!.Enemies)
            {foe.Hp=foe.MaxHp=60000;foe.Bp=40;foe.Ki=0;foe.Style=0;foe.Attack=1;foe.Defense=8;foe.Status=255;}
            if(mode!="gather")game.State.Battle.SpiritBomb=new(){Owner=0,Charge=(byte)(mode=="small"?129:133)};
            File.WriteAllText(Path.Combine(output,mode+"-before.pcsave.json"),game.Save());
            game.CommitRound([mode=="gather"?new(0,0,6,0):new(0,-1,PcSession.ThrowSpiritBomb,0)]);
            var battle=game.State.Battle!;var eventIndex=battle.Events.FindIndex(value=>value.Kind is PcBattleEventKind.SpiritCharge or PcBattleEventKind.SpiritThrow);
            if(eventIndex<0)throw new InvalidDataException("Actual Spirit Bomb command did not create a presentation event.");
            var request=battle.NativeSkills?.GetValueOrDefault(eventIndex)
                ??throw new InvalidDataException("Actual Spirit Bomb has no captured native request.");
            _=PcSession.Restore(content,game.Save());
            while(battle.EventCursor<eventIndex)game.AdvanceEvent();
            var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,Enemies=battle.Enemies});
            var ticks=0;var movies=0;var savedPictures=0;var modes=new HashSet<int>();
            while(battle.EventCursor==eventIndex)
            {
                if(battle.Presentation is null)game.BeginBattlePresentation();
                if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
                var p=battle.Presentation!;
                if(p.NativeHeader is null&&p.NativeSkill is null&&p.NativeResult is null)
                    throw new InvalidDataException("Spirit Bomb used a finite fallback: "+game.NativeGraphicsUnavailableReason);
                var frame=p.NativeHeader?.Steps??p.NativeResult?.Steps??p.Frame;
                var stage=p.NativeHeader is not null?"header":p.NativeResult is not null?"result":"movie";
                if(p.NativeSkill is not null)movies++;
                var memory=(p.NativeHeader?.Current??p.NativeGraphics?.Entry??p.NativeResult?.Current)?.Memory;
                if(memory is not null)modes.Add(memory[0xC37]);
                if(frame==0||stage=="movie"&&(frame==p.Frames/2||frame==p.Frames-1))
                {
                    var saved=game.Save();var copy=PcSession.Restore(content,saved);
                    var pixels=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                    if(!pixels.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))))
                        throw new InvalidDataException("Native Spirit Bomb saved picture differs.");
                    game.TickMotionAudioRelease();copy.TickMotionAudioRelease();
                    game.TickBattlePresentation();copy.TickBattlePresentation();
                    if(game.Save()!=copy.Save())throw new InvalidDataException("Native Spirit Bomb saved future differs.");
                    File.WriteAllText(Path.Combine(output,$"{mode}-{stage}-{frame}.pcsave.json"),saved);
                    File.WriteAllBytes(Path.Combine(output,$"{mode}-{stage}-{frame}.rgba"),pixels);
                    savedPictures++;
                }
                else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
                if(++ticks>6000)throw new InvalidDataException("Native Spirit Bomb did not finish.");
            }
            if(movies==0)throw new InvalidDataException("Native Spirit Bomb did not produce a movie.");
            if(resources!=JsonSerializer.Serialize(new{game.State.Party,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,Enemies=battle.Enemies}))
                throw new InvalidDataException("Native Spirit Bomb playback changed gameplay resources.");
            cases.Add(new{Mode=mode,Target=request.Enemies.Single(row=>row.Index==request.Enemy).Record.CardId,
                request.Effect,request.SpiritBombCharge,Ticks=ticks,MovieTicks=movies,SavedPictures=savedPictures,
                ObservedCharge=modes.ToArray(),FinalCharge=battle.NativeGraphicsResidency?.Memory[0xC37],FinalSaveSha256=Sha(game.Save())});
            Console.WriteLine($"Native Spirit Bomb {mode}: ticks{ticks}, movie{movies}, saved{savedPictures}.");
        }
        return new{Passed=true,Cases=cases,ActualPublicCommands=true,
            AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
    }
}
