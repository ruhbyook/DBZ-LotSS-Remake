using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeEscapeChecks
{
internal static object Run(PcContent content,string output)
{
Directory.CreateDirectory(output);
var refusals=0;
void Refuse(string saved,Action<JsonNode> mutate)
{
    var invalid=JsonNode.Parse(saved)!;mutate(invalid);
    try{_=PcSession.Restore(content,invalid.ToJsonString());}
    catch(Exception error)when(error is InvalidDataException or ArgumentException){refusals++;return;}
    throw new InvalidDataException("Malformed escape checkpoint was accepted.");
}
var cases=new List<object>();
foreach(var profile in new[]{"support","alone","mixed"})
{
var found=new HashSet<bool>();
for(ushort seed=0;seed<256&&found.Count<(profile=="support"?2:1);seed++)
{
    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
    game.State.Party=[PcFighter.Create(content.Data,0,0,20)];
    var player=game.State.Party[0];player.Hp=player.MaxHp=60000;player.Bp=1;player.Ki=player.MaxKi=50;
    game.State.Hand[0]=new(1,1,5);game.BeginBattle(profile=="mixed"?15:23);
    if(profile=="mixed")
        foreach(var other in game.State.Battle!.Enemies)
        {other.Hp=other.MaxHp=60000;other.Bp=60000;other.Ki=0;other.Style=0;other.Attack=other.Defense=1;other.Status=255;}
    var foe=game.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=24000;
    foe.Ki=0;foe.Attack=foe.Defense=8;foe.Style=0;foe.Status=0;
    if(profile=="support")
    {game.State.Inventory=[new(19,128)];game.UseBattleItem(0,-1);}
    while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)game.AdvanceEvent();
    game.State.AttackRandom=seed;
    var before=game.Save();
    game.CommitRound([new(0,0,0,profile=="mixed"?1:0)]);
    var battle=game.State.Battle!;
    if(battle.Events.Count==0||battle.Events[0].Kind!=PcBattleEventKind.EscapeAttempt)continue;
    var pursued=battle.Events.Any(value=>value.Kind==PcBattleEventKind.Pursuit);
    if(!found.Add(pursued))continue;
    var name=profile+"-"+(pursued?"pursuit":"depart");
    File.WriteAllText(Path.Combine(output,name+"-before.pcsave.json"),before);
    File.WriteAllText(Path.Combine(output,name+"-pending.pcsave.json"),game.Save());
    var pending=game.Save();
    JsonNode Request(JsonNode node,int index=0)=>node["Battle"]!["NativeSkills"]![index.ToString()]!;
    Refuse(pending,node=>Request(node)["EscapeAttempt"]!["Pursued"]=!pursued);
    Refuse(pending,node=>Request(node)["EscapeAttempt"]!["Pursuer"]=99);
    Refuse(pending,node=>Request(node)["Result"]!["Rank"]=1);
    Refuse(pending,node=>Request(node)["Result"]!["Flow"]=0);
    Refuse(pending,node=>Request(node)["Header"]!["VisualId"]=5);
    Refuse(pending,node=>node["Battle"]!["Events"]![1]!["Kind"]=0);
    if(profile=="support")Refuse(pending,node=>Request(node)["EscapeAttempt"]!["Pursuer"]=null);
    if(pursued)
    {
        Refuse(pending,node=>Request(node,1)["Result"]!["Hits"]=0);
        Refuse(pending,node=>Request(node,1)["Result"]!["Rank"]=0);
        Refuse(pending,node=>Request(node,1)["PhysicalEntry"]!["ParentEvent"]=1);
    }
    var restore=PcSession.Restore(content,game.Save());
    if(restore.Save()!=game.Save())throw new InvalidDataException("Escape pending save is not canonical.");
    var events=new List<object>();var samples=0;
    while(battle.EventCursor<battle.Events.Count)
    {
        var index=battle.EventCursor;var value=battle.Events[index];
        game.BeginBattlePresentation();
        var first=battle.Presentation!;
        var owner=first.NativeHeader is not null?"header":first.NativeSkill is not null?"native":"finite";
        if(value.Kind is PcBattleEventKind.EscapeAttempt or PcBattleEventKind.Pursuit && owner=="finite")
            throw new InvalidDataException("Escape uses finite owner: "+game.NativeGraphicsUnavailableReason);
        var ticks=0;
        while(battle.Presentation is {} active)
        {
            if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
            if(active.NativeSkill is not null && new[]{0,active.Frames/2,active.Frames-1}.Contains(active.Frame) ||
                active.NativeHeader is not null && ticks==0 || active.NativeResult is {Steps:0})
            {
                var stage=active.NativeSkill is not null?"movie-"+active.Frame:
                    active.NativeHeader is not null?"header":active.NativeResult!.PursuitIntro?"intro":"result";
                var saved=game.Save();var copy=PcSession.Restore(content,saved);
                if(active.NativeResult is {PursuitIntro:true,Steps:0})
                {
                    Refuse(saved,node=>Request(node,active.Event)["PhysicalEntry"]!["Kind"]=0);
                    Refuse(saved,node=>node["Battle"]!["Presentation"]!["NativeResult"]!["Current"]!["Memory"]="");
                }
                if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical escape scene save.");
                if(!PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(
                    PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))))
                    throw new InvalidDataException("Escape saved pixels differ.");
                File.WriteAllText(Path.Combine(output,$"{name}-{index}-{stage}.pcsave.json"),saved);
                game.TickMotionAudioRelease();copy.TickMotionAudioRelease();
                game.TickBattlePresentation();copy.TickBattlePresentation();
                if(game.Save()!=copy.Save())throw new InvalidDataException("Escape saved future differs.");
                samples++;
            }
            else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
            if(++ticks>6000)throw new InvalidDataException("Escape scene did not finish.");
        }
        if(battle.NativeGraphicsResidencyUnavailable is not null)throw new InvalidDataException(battle.NativeGraphicsResidencyUnavailable);
        events.Add(new{Index=index,Kind=value.Kind.ToString(),Owner=owner,Ticks=ticks,CursorAfter=battle.EventCursor});
    }
    cases.Add(new{Name=name,Seed=seed,SavedPictures=samples,Events=events});
    Console.WriteLine(JsonSerializer.Serialize(cases[^1]));
}
if(found.Count!=(profile=="support"?2:1))throw new InvalidDataException("Missing departure or pursuit command outcome.");
}
return new{Passed=true,Cases=cases,MalformedRefusals=refusals,
    ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
}
}

