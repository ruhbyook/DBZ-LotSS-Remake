using System.Text.Json;
using System.Reflection;
using DbzLotss.RemakeCore.Battle;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeGohanReactionChecks
{
internal static object Run(PcContent content,string output)
{
Directory.CreateDirectory(output);var cases=new List<object>();var refusals=0;var completionInputs=0;
void Refuse(string saved,int index,Action<JsonNode> mutate)
{
    var invalid=JsonNode.Parse(saved)!;mutate(invalid["Battle"]!["NativeSkills"]![index.ToString()]!);
    try{_=PcSession.Restore(content,invalid.ToJsonString());}
    catch(Exception error)when(error is ArgumentException or InvalidDataException){refusals++;return;}
    throw new InvalidDataException("Malformed native Gohan reaction was accepted.");
}
string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Hand,
    g.State.EnemyCardIdentities,g.State.AttackRandom,g.State.DefenseRandom,g.State.Phase,g.State.StoryFlags,
    g.State.Zeni,g.State.Battle!.Enemies,g.State.Battle.GohanState,g.State.Battle.Round});
void Tick(PcSession g)
{
    if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();
    g.TickMotionAudioRelease();g.TickBattlePresentation();
}
foreach(var mode in new[]{"fear-power","fear-wound","rage-power","rage-wound","rage-group","fear-giant","fear-after-enemy","rage-after-enemy"})
{
    var rage=mode.StartsWith("rage");var wound=mode.EndsWith("wound");var afterEnemy=mode.EndsWith("after-enemy");
    var giant=mode=="fear-giant";var group=mode=="rage-group";
    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
    game.State.Party=[PcFighter.Create(content.Data,giant?16:9,2,rage?11:10)];var actor=game.State.Party[0];
    actor.Hp=actor.MaxHp=60000;actor.Ki=actor.MaxKi=1000;actor.Bp=1000;if(wound)actor.Hp=19;
    game.State.Flying=group;game.BeginBattle(0);var battle=game.State.Battle!;var id=battle.Enemies[0].Id;
    battle.Enemies=[];
    foreach(var formation in new[]{4,0,2})
    {
        var foe=PcFighter.Create(content.Data,id);foe.FormationSlot=formation;foe.Hp=foe.MaxHp=60000;
        foe.Bp=wound?1:10000;foe.Ki=0;foe.Style=0;foe.Attack=(byte)(afterEnemy?8:1);foe.Defense=8;
        battle.Enemies.Add(foe);game.State.EnemyCardIdentities[formation]=id;
    }
    if(group)actor.BodyFlags=0xD0;
    var events=new List<object>();var pictures=0;var reactions=0;var savedReactionPhases=0;
    for(var round=0;round<2&&game.State.Phase==PcPhase.Battle;round++)
    {
        game.State.Hand[0]=new((byte)(afterEnemy?1:8),8,(byte)(round==0?5:0));
        var skill=round==0?game.AvailableSkills(0,0).FirstOrDefault(slot=>slot>0&&game.SkillCost(0,0,slot)>0):0;
        var targets=game.BattleOrderTargets(0,0,skill);var target=group&&targets.Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:0;
        var orders=new[]{new PcOrder(0,0,skill,target)};
        File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-before.pcsave.json"),game.Save());
        File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-orders.json"),JsonSerializer.Serialize(orders));
        var ki=actor.Ki;var cost=game.SkillCost(0,0,skill);
        game.CommitRound(orders);battle=game.State.Battle!;
        var expected=rage?PcBattleEventKind.GohanRage:PcBattleEventKind.GohanFear;
        if(battle.Events.Count(e=>e.Kind==expected)!=(round==0?1:0))throw new InvalidDataException("Gohan reaction latch/duration changed.");
        if(!rage&&round==0)
        {
            var fear=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.GohanFear);
            var completed=battle.NativeActionCompletions!.Values.Single(row=>row.FirstEvent==fear);
            // The source can refresh another action card later in this round.
            // Fear skips this selected action and still pays its chosen cost.
            if(completed.LastEvent!=fear||completed.Party.Single(row=>row.Index==0).Record.CurrentKi!=ki-cost)
                throw new InvalidDataException("Fear changed its chosen action/Ki cost.");
        }
        var pending=game.Save();File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-pending.pcsave.json"),pending);
        foreach(var (index,request) in battle.NativeSkills??[])
        {
            if(request.GohanReaction is not {} reaction)continue;
            // Direct completion component: actual post-action rows can contain
            // a KO; the selection-only EE/EF gate must no longer run here.
            var completed=battle.NativeActionCompletions!.Values.Single(row=>row.FirstEvent<=index&&row.LastEvent>=index);
            var ko=completed.Party.Single(row=>row.Index==request.Player).Record.ToRecord();
            ko.CurrentHp=0;ko.SlotFlags&=0xBF;ko.Control=0xF0;
            var afterRows=completed.Party.Select(row=>row.Index==request.Player?row with {Record=BattleRecordSnapshot.FromRecord(ko)}:row).ToArray();
            var after=(EffectOrdinarySkillInput)typeof(PcNativeActionCompletion).GetMethod("After",BindingFlags.Instance|BindingFlags.NonPublic)!
                .Invoke(completed with {Party=afterRows},[request])!;
            if(after.GohanReaction is not null||after.Party.Single(row=>row.Index==request.Player).Snapshot.CurrentHp!=0)
                throw new InvalidDataException("Gohan completion reused a selection gate or changed the KO row.");
            completionInputs++;
            Refuse(pending,index,node=>node["GohanReaction"]!["State"]=0);
            Refuse(pending,index,node=>node["GohanReaction"]!["Rage"]=!reaction.Rage);
            Refuse(pending,index,node=>node["GohanReaction"]!["Event"]=index+1);
            Refuse(pending,index,node=>node["Header"]!["Party"]=null);
            Refuse(pending,index,node=>node["StatusSkipped"]=true);
            Refuse(pending,index,node=>node["Party"]![0]!["Record"]!["StatusCounter"]=128);
        }
        var resources=Resources(game);
        while(battle.EventCursor<battle.Events.Count)
        {
            game.BeginBattlePresentation();var index=battle.EventCursor;var value=battle.Events[index];var request=battle.NativeSkills?.GetValueOrDefault(index);
            var reaction=request?.GohanReaction;var native=battle.Presentation!.NativeHeader is not null||battle.Presentation.NativeSkill is not null;
            if(value.Kind==PcBattleEventKind.GohanRage||!native)throw new InvalidDataException("Reaction or following attack is still generic: "+game.NativeGraphicsUnavailableReason);
            if(reaction is not null)reactions++;
            var seen=new HashSet<string>();var ticks=0;var movies=0;var gateSeen=false;
            while(battle.Presentation is {} active)
            {
                var gate=game.NativeSelectionGate;
                if(gate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page}){game.ConfirmNativeSelection();gateSeen=true;}
                var stage=active.NativeHeader is not null?"header":active.NativeSkill is not null?"movie":"result";
                var frame=active.NativeHeader?.Steps??active.NativeResult?.Steps??active.Frame;
                if(active.NativeSkill is not null)movies++;
                var reactionWait=reaction is not null&&active.NativeHeader?.Current.Memory[0xAB]==0x12;
                if(reactionWait&&active.NativeHeader!.Current.Memory[0xB7]!=0)
                    throw new InvalidDataException("Gohan message detour invented an effect animation.");
                var sample=frame==0?stage+"-start":reactionWait?(gateSeen?"reaction-gate":"reaction-wait"):
                    active.NativeSkill is not null&&active.Frame==active.Frames/2?"movie-mid":
                    active.NativeSkill is not null&&active.Frame==active.Frames-1?"movie-end":null;
                if(sample is not null&&seen.Add(sample))
                {
                    var saved=game.Save();var restored=PcSession.Restore(content,saved);
                    if(restored.Save()!=saved)throw new InvalidDataException("Noncanonical Gohan saved reaction.");
                    var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    if(!PcBattleUiRenderer.Render(game,view).SequenceEqual(PcBattleUiRenderer.Render(restored,view)))throw new InvalidDataException("Gohan saved picture differs.");
                    File.WriteAllText(Path.Combine(output,$"{mode}-r{round}-e{index}-t{ticks}.pcsave.json"),saved);
                    Tick(game);Tick(restored);if(game.Save()!=restored.Save())throw new InvalidDataException("Gohan saved future differs.");
                    pictures++;if(reactionWait)savedReactionPhases++;
                }
                else Tick(game);
                if(++ticks>6000)throw new InvalidDataException("Gohan reaction/attack did not finish.");
            }
            if(reaction is{Rage:false}&&movies!=0)throw new InvalidDataException("Fear executed an invented attack movie.");
            if(reaction is{Rage:true}&&movies==0)throw new InvalidDataException("Rage did not resume the same selected attack.");
            if(battle.NativeGraphicsResidencyUnavailable is not null)throw new InvalidDataException(battle.NativeGraphicsResidencyUnavailable);
            events.Add(new{Round=round,Event=index,Kind=value.Kind.ToString(),Native=native,Reaction=reaction is not null,Ticks=ticks,MovieTicks=movies});
        }
        if(Resources(game)!=resources)throw new InvalidDataException("Gohan playback changed gameplay resources.");
    }
    if(reactions!=1||savedReactionPhases==0)throw new InvalidDataException("Missing original Gohan reaction/saved phase.");
    cases.Add(new{Mode=mode,Pictures=pictures,Reactions=reactions,SavedReactionPhases=savedReactionPhases,Events=events});Console.WriteLine(JsonSerializer.Serialize(cases[^1]));
}
return new{Passed=true,Cases=cases,MalformedRefusals=refusals,PostActionKoInputs=completionInputs,ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
}
}
