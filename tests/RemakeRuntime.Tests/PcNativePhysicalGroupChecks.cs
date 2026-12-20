using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativePhysicalGroupChecks
{
internal static object Run(PcContent content,string output)
{
Directory.CreateDirectory(output);var cases=new List<object>();var refusals=0;var groups=0;
void Refuse(string saved,int index,Action<JsonNode> mutate)
{
    var invalid=JsonNode.Parse(saved)!;mutate(invalid["Battle"]!["NativeSkills"]![index.ToString()]!);
    try{_=PcSession.Restore(content,invalid.ToJsonString());}
    catch(Exception error)when(error is ArgumentException or InvalidDataException){refusals++;return;}
    throw new InvalidDataException("Malformed physical group was accepted.");
}
foreach(var profile in new[]{"recovery","ground","air","sparse","knockout"})
{
    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
    game.State.Party=[PcFighter.Create(content.Data,0,0,46),PcFighter.Create(content.Data,1,1,46)];
    foreach(var player in game.State.Party){player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=200;player.Bp=100;}
    game.BeginBattle(0);var foe=game.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Ki=foe.MaxKi=200;foe.Bp=100;foe.Attack=1;foe.Defense=8;
    game.State.Party[0].Status=profile=="recovery"?(byte)130:(byte)0;
    game.State.Flying=profile=="air";
    if(profile!="recovery")
    {
        game.State.Battle.Enemies=[];
        foreach(var slot in profile=="sparse"?new[]{4,0,2}:new[]{0,1,2})
        {
            var enemy=PcFighter.Create(content.Data,3);enemy.FormationSlot=slot;
            enemy.Hp=enemy.MaxHp=profile=="knockout"?1:60000;enemy.Bp=100;enemy.Ki=0;
            enemy.Attack=1;enemy.Defense=8;enemy.Style=0;
            game.State.Battle.Enemies.Add(enemy);game.State.EnemyCardIdentities[slot]=3;
        }
        game.State.Party[0].Bp=profile=="knockout"?100000:100;
    }
    var events=new List<object>();var pictures=0;
    for(var round=0;round<(profile=="recovery"?3:profile=="knockout"?1:2);round++)
    {

        game.State.Hand[0]=profile=="recovery"?new(1,1,5):new(8,8,7);game.State.Hand[1]=new(1,1,5);
        if(round==0)File.WriteAllText(Path.Combine(output,profile+"-before.pcsave.json"),game.Save());
        var selected=profile=="recovery"&&round<2 ? 1 : 0;
        var target=profile=="recovery"?0:PcSession.AllBattleTargets;
        var orders=new[]{new PcOrder(0,0,selected,target),new PcOrder(1,1,0,0)};
        File.WriteAllText(Path.Combine(output,$"{profile}-round{round}-before.pcsave.json"),game.Save());
        File.WriteAllText(Path.Combine(output,$"{profile}-round{round}-orders.json"),JsonSerializer.Serialize(orders));
        game.CommitRound(orders);
        var battle=game.State.Battle!;
        File.WriteAllText(Path.Combine(output,$"{profile}-round{round}-pending.pcsave.json"),game.Save());
        
        foreach(var (eventIndex,request) in battle.NativeSkills??[])
        {
            if(request is not{Action:0,Group:{} group})continue;
            groups++;
            if(request.Header is null)throw new InvalidDataException("Physical group has no selection header.");
            var pending=game.Save();
            Refuse(pending,eventIndex,node=>node["Header"]=null);
            Refuse(pending,eventIndex,node=>node["Result"]!["Flow"]=0x44);
            Refuse(pending,eventIndex,node=>node["Group"]!["Ordinal"]=group.Count);
            Refuse(pending,eventIndex,node=>node["Group"]!["Count"]=1);
            Refuse(pending,eventIndex,node=>node["Group"]!["HeaderEvent"]=eventIndex);
        }
        if(profile!="recovery"&&!battle.Events.Any(e=>e.Kind==PcBattleEventKind.GroupAttack&&e.Action==0&&!e.EnemyActor))
            throw new InvalidDataException("Public all-target command did not produce a physical group.");
        while(battle.EventCursor<battle.Events.Count)
        {
            var index=battle.EventCursor;var value=battle.Events[index];game.BeginBattlePresentation();
            index=battle.Presentation!.Event;value=battle.Events[index];
            var native=battle.Presentation!.NativeHeader is not null||battle.Presentation.NativeSkill is not null;
            if(value.Kind is PcBattleEventKind.StatusSkipped or PcBattleEventKind.Damage or PcBattleEventKind.FollowUp && !native)
                throw new InvalidDataException("Battle event still uses finite owner: "+game.NativeGraphicsUnavailableReason);
            var ticks=0;var nativeMovie=false;
            while(battle.Presentation is {} active)
            {
                if(active.NativeSkill is {} movie)
                {
                    nativeMovie=true;
                    if(battle.NativeSkills?.GetValueOrDefault(index) is {Action:0,Group:not null} && movie.ComponentAudioRun is null)
                        throw new InvalidDataException("Physical group lost shared sound ownership.");
                }
                if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
                if(ticks==0 || active.NativeSkill is not null&&new[]{0,active.Frames/2,active.Frames-1}.Contains(active.Frame))
                {
                    var saved=game.Save();var restored=PcSession.Restore(content,saved);
                    if(restored.Save()!=saved)throw new InvalidDataException("Noncanonical physical-group checkpoint.");
                    var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    if(!PcBattleUiRenderer.Render(game,view).SequenceEqual(PcBattleUiRenderer.Render(restored,view)))throw new InvalidDataException("Physical-group saved picture differs.");
                    File.WriteAllText(Path.Combine(output,$"{profile}-r{round}-e{index}-t{ticks}.pcsave.json"),saved);
                    game.TickMotionAudioRelease();restored.TickMotionAudioRelease();game.TickBattlePresentation();restored.TickBattlePresentation();
                    if(game.Save()!=restored.Save())throw new InvalidDataException("Physical-group saved future differs.");pictures++;
                }
                else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
                if(++ticks>6000)throw new InvalidDataException("Battle event did not finish: "+game.NativeGraphicsUnavailableReason);
            }
            if(battle.NativeSkills?.GetValueOrDefault(index) is {Action:0,Group:not null} && !nativeMovie)
                throw new InvalidDataException("Physical group replaced its native movie.");
            if(battle.NativeGraphicsResidencyUnavailable is not null)throw new InvalidDataException($"{profile} round{round} event{index} {value.Kind}: {battle.NativeGraphicsResidencyUnavailable}");
            events.Add(new{Round=round,Event=index,Kind=value.Kind.ToString(),Native=native,Ticks=ticks});
        }
    }
    if(game.State.Phase==PcPhase.Defeat)throw new InvalidDataException("Assisted group fixture unexpectedly lost.");
    cases.Add(new{Profile=profile,SavedPictures=pictures,Events=events});Console.WriteLine(JsonSerializer.Serialize(cases[^1]));
}
if(groups<10)throw new InvalidDataException("Physical group coverage missing.");
return new{Passed=true,Cases=cases,PhysicalContacts=groups,MalformedRefusals=refusals,
    ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
}
}
