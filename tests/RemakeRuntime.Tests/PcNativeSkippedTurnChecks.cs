using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeSkippedTurnChecks
{
internal static object Run(PcContent content,string output)
{
Directory.CreateDirectory(output);var cases=new List<object>();var refusals=0;
void Refuse(string saved,Action<JsonNode> mutate)
{
    var invalid=JsonNode.Parse(saved)!;mutate(invalid);
    try{_=PcSession.Restore(content,invalid.ToJsonString());}
    catch(Exception error)when(error is ArgumentException or InvalidDataException){refusals++;return;}
    throw new InvalidDataException("Malformed skipped-turn checkpoint was accepted.");
}
foreach(var profile in new[]{"player","enemy","both","kaioken"})
{
    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
    game.State.Party=[PcFighter.Create(content.Data,profile=="kaioken"?57:0,0,46)];
    foreach(var player in game.State.Party){player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=200;player.Bp=100;}
    game.BeginBattle(0);var foe=game.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Ki=foe.MaxKi=200;foe.Bp=100;foe.Attack=1;foe.Defense=8;
    game.State.Party[0].Status=profile=="enemy"?(byte)0:(byte)130;
    foe.Status=profile=="player"?(byte)0:(byte)130;
    var events=new List<object>();var pictures=0;
    for(var round=0;round<3;round++)
    {
        foe.Attack=1;foe.Defense=8;foe.Style=0;
        game.State.Hand[0]=new(1,1,5);game.State.Hand[1]=new(1,1,5);
        if(round==0)File.WriteAllText(Path.Combine(output,profile+"-before.pcsave.json"),game.Save());
        var selected=round<2 ? profile=="kaioken" ? game.AvailableSkills(0,0).First(slot=>
            game.Data.ResolveAction(game.State.Party[0].Id,slot,1).ActionId==51) : 1 : 0;
        game.CommitRound([new(0,0,selected,0)]);
        var battle=game.State.Battle!;
        File.WriteAllText(Path.Combine(output,$"{profile}-round{round}-pending.pcsave.json"),game.Save());
        if(battle.Events.Any(e=>e.Kind==PcBattleEventKind.StatusSkipped)!=(round<2))throw new InvalidDataException("Source status duration or recovery differs.");
        if(round==0)
        {
            var pending=game.Save();var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.StatusSkipped);
            JsonNode Request(JsonNode node)=>node["Battle"]!["NativeSkills"]![index.ToString()]!;
            Refuse(pending,node=>Request(node)["StatusSkipped"]=false);
            Refuse(pending,node=>Request(node)["Header"]!["VisualId"]=0);
            Refuse(pending,node=>Request(node)["Result"]!["Flow"]=0);
            Refuse(pending,node=>Request(node)["Result"]!["Hits"]=1);
            Refuse(pending,node=>Request(node)["Effect"]=0x16);
            Refuse(pending,node=>node["Battle"]!["Events"]![index]!["Missed"]=false);
            Refuse(pending,node=>
            {
                var request=Request(node);var enemy=request["EnemyAttacks"]!.GetValue<bool>();
                var slot=request[enemy?"Enemy":"Player"]!.GetValue<int>();
                request[enemy?"Enemies":"Party"]![slot]!["Record"]!["StatusCounter"]=0;
            });
        }
        while(battle.EventCursor<battle.Events.Count)
        {
            var index=battle.EventCursor;var value=battle.Events[index];game.BeginBattlePresentation();
            var native=battle.Presentation!.NativeHeader is not null||battle.Presentation.NativeSkill is not null;
            if(value.Kind==PcBattleEventKind.StatusSkipped&&!native)
                throw new InvalidDataException("Status still uses finite owner: "+game.NativeGraphicsUnavailableReason);
            var ticks=0;
            while(battle.Presentation is {} active)
            {
                if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
                if(ticks==0 || active.NativeSkill is not null&&new[]{0,active.Frames/2,active.Frames-1}.Contains(active.Frame))
                {
                    var saved=game.Save();var restored=PcSession.Restore(content,saved);
                    if(restored.Save()!=saved)throw new InvalidDataException("Noncanonical skipped-turn checkpoint.");
                    var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    if(!PcBattleUiRenderer.Render(game,view).SequenceEqual(PcBattleUiRenderer.Render(restored,view)))throw new InvalidDataException("Skipped-turn saved picture differs.");
                    File.WriteAllText(Path.Combine(output,$"{profile}-r{round}-e{index}-t{ticks}.pcsave.json"),saved);
                    game.TickMotionAudioRelease();restored.TickMotionAudioRelease();game.TickBattlePresentation();restored.TickBattlePresentation();
                    if(game.Save()!=restored.Save())throw new InvalidDataException("Skipped-turn saved future differs.");pictures++;
                }
                else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
                if(++ticks>6000)throw new InvalidDataException("Skipped turn did not finish: "+game.NativeGraphicsUnavailableReason);
            }
            if(battle.NativeGraphicsResidencyUnavailable is not null)throw new InvalidDataException($"{profile} round{round} event{index} {value.Kind}: {battle.NativeGraphicsResidencyUnavailable}");
            events.Add(new{Round=round,Event=index,Kind=value.Kind.ToString(),Native=native,Ticks=ticks});
        }
    }
    cases.Add(new{Profile=profile,SavedPictures=pictures,Events=events});Console.WriteLine(JsonSerializer.Serialize(cases[^1]));
}
return new{Passed=true,Cases=cases,MalformedRefusals=refusals,
    ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
}
}

