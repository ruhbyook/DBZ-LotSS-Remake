using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeHelperContinuityChecks
{
    internal static object Run(PcContent content,string output)
    {
        Directory.CreateDirectory(output);var cases=new List<object>();
        foreach(var seed in new ushort[]{0,17,65535})
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
            game.State.Party=[PcFighter.Create(content.Data,1,2,20)];
            var actor=game.State.Party[0];actor.Hp=actor.MaxHp=60000;actor.Ki=actor.MaxKi=200;actor.Bp=100;
            game.BeginBattle(18);var foe=game.State.Battle!.Enemies[0];
            foe.Hp=foe.MaxHp=60000;foe.Bp=100;foe.Ki=0;foe.Status=255;foe.Attack=1;foe.Defense=8;
            game.State.Inventory=[new(18,128)];game.State.Hand[0]=new(8,8,0);
            game.State.AttackRandom=seed;game.State.DefenseRandom=1234;game.UseBattleItem(0,0);
            var rows=new List<object>();
            for(var round=0;round<2;round++)
            {
                game.State.Hand[0]=new(8,8,0);game.CommitRound([new(0,0,0,0)]);
                var battle=game.State.Battle!;
                if(round==0)
                {
                    var helperIndex=battle.Events.FindIndex(value=>value.Kind==PcBattleEventKind.YajirobeSupport);
                    var pending=game.Save();
                    foreach(var field in new[]{"SlotFlags","Level","CurrentHp","BaseBattlePower","ActionId"})
                    {
                        var invalid=JsonNode.Parse(pending)!;
                        invalid["Battle"]!["NativeSkills"]![helperIndex.ToString()]!["HelperSupport"]!["Actor"]![field]=99;
                        try{_=PcSession.Restore(content,invalid.ToJsonString());}
                        catch(Exception error)when(error is ArgumentException or InvalidDataException){continue;}
                        throw new InvalidDataException("Invalid pending helper actor was accepted.");
                    }
                }
                while(battle.EventCursor<battle.Events.Count)
                {
                    var index=battle.EventCursor;var value=battle.Events[index];
                    game.BeginBattlePresentation();var first=battle.Presentation!;
                    var owner=first.NativeHeader is not null?"header":first.NativeSkill is not null?"native":"finite";
                    if(value.Kind==PcBattleEventKind.YajirobeSupport && first.NativeSkill is null && first.NativeHeader is null)
                        throw new InvalidDataException("Helper lost its native graphics owner.");
                    if(round==1 && value.Kind==PcBattleEventKind.Damage && first.NativeHeader is null)
                        throw new InvalidDataException("The following round lost native battle graphics.");
                    var saved=game.Save();var restored=PcSession.Restore(content,saved);
                    if(restored.Save()!=saved)throw new InvalidDataException("Noncanonical helper continuity save.");
                    var ticks=0;
                    while(battle.Presentation is not null)
                    {
                        if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
                        _=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                        game.TickMotionAudioRelease();game.TickBattlePresentation();
                        if(++ticks>6000)throw new InvalidDataException("Helper follow-up did not finish.");
                    }
                    if(battle.NativeGraphicsResidencyUnavailable is not null)
                        throw new InvalidDataException(battle.NativeGraphicsResidencyUnavailable);
                    rows.Add(new{Round=round,Event=index,Kind=value.Kind.ToString(),Owner=owner,Ticks=ticks,
                        Unavailable=battle.NativeGraphicsResidencyUnavailable});
                    if(value.Kind==PcBattleEventKind.YajirobeSupport)
                        File.WriteAllText(Path.Combine(output,$"seed{seed}-after-helper.pcsave.json"),game.Save());
                }
            }
            cases.Add(new{Seed=seed,Events=rows});
            Console.WriteLine(JsonSerializer.Serialize(new{Seed=seed,Events=rows}));
        }

        return new {Passed=true,Cases=cases,ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
    }
}
