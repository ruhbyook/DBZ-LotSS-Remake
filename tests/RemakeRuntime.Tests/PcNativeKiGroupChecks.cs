using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
internal static class PcNativeKiGroupChecks
{
internal static object Run(PcContent content,string output)
{
Directory.CreateDirectory(output);var cases=new List<object>();var refusals=0;var entries=0;
void Refuse(string saved,int index,Action<JsonNode> mutate)
{
    var invalid=JsonNode.Parse(saved)!;mutate(invalid["Battle"]!["NativeSkills"]![index.ToString()]!);
    try{_=PcSession.Restore(content,invalid.ToJsonString());}
    catch(Exception error)when(error is ArgumentException or InvalidDataException){refusals++;return;}
    throw new InvalidDataException("Malformed grouped Ki header was accepted.");
}
foreach(var mode in new[]{"goku","piccolo-air","nappa-large","spirit-gather","spirit-small","spirit-charged"})
{
    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
    var goku=mode=="goku";var spirit=mode.StartsWith("spirit");var nappa=mode=="nappa-large";
    game.State.Party=goku?[PcFighter.Create(content.Data,0,0,46),PcFighter.Create(content.Data,1,1,46)]:nappa?[PcFighter.Create(content.Data,16,2,20),PcFighter.Create(content.Data,1,1,20)]:
        [PcFighter.Create(content.Data,spirit?58:1,spirit?0:1,20)];
    foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=100;p.BattleFavorite=5;}
    game.State.Flying=mode=="piccolo-air";game.BeginBattle(nappa?20:0);var b=game.State.Battle!;
    var foe=b.Enemies[0];
    if(!nappa)
    {
        b.Enemies=[];
        foreach(var slot in new[]{4,0,2})
        {
            var e=PcFighter.Create(content.Data,foe.Id);e.FormationSlot=slot;e.Hp=e.MaxHp=60000;
            e.Ki=0;e.Bp=100;e.Attack=1;e.Defense=8;e.Style=0;e.Status=255;
            b.Enemies.Add(e);game.State.EnemyCardIdentities[slot]=e.Id;
        }
    }
    else{foe.Hp=foe.MaxHp=60000;foe.Ki=foe.MaxKi=1000;foe.Bp=100;foe.Attack=5;foe.Defense=8;foe.Style=5;game.State.AttackRandom=0;}
    if(spirit)game.State.Party[0].BodyFlags=0xD0;
    if(spirit&&mode!="spirit-gather")b.SpiritBomb=new(){Owner=0,Charge=(byte)(mode=="spirit-small"?129:133)};
    var contacts=0;var observations=new List<object>();var pictures=0;
    for(var round=0;goku?round<2:round<(nappa?3:1)&&contacts==0;round++)
    {
        game.State.Hand[0]=new((byte)(spirit?8:5),8,5);game.State.Hand[1]=new(1,8,0);
        var skill=nappa?0:goku?1:spirit?6:game.AvailableSkills(0,0).First(slot=>content.Data.ResolveAction(1,slot,5).ActionId==7);
        PcOrder[] orders=goku?[new(0,0,1,PcSession.AllBattleTargets),new(1,1,0,0)]:nappa?[new(0,0,0,0),new(1,1,0,0)]:mode is "spirit-small" or "spirit-charged"?
            [new(0,-1,PcSession.ThrowSpiritBomb,0)]:[new(0,0,skill,spirit?0:PcSession.AllBattleTargets)];
        File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-before.pcsave.json"),game.Save());
        File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-orders.json"),JsonSerializer.Serialize(orders));
        game.CommitRound(orders);b=game.State.Battle!;
        File.WriteAllText(Path.Combine(output,$"{mode}-round{round}-pending.pcsave.json"),game.Save());
        while(b.EventCursor<b.Events.Count)
        {
            game.BeginBattlePresentation();var index=b.EventCursor;var request=b.NativeSkills?.GetValueOrDefault(index);
            var grouped=request is{Action:>0,Group:not null};var ticks=0;var movie=false;var header=false;var entryChecked=false;var headerTicks=0;
            if(grouped)
            {
                var pending=game.Save();
                Refuse(pending,index,node=>node["Header"]!["Party"]=null);
                Refuse(pending,index,node=>node["Header"]!["SuperSaiyan"]=true);
                Refuse(pending,index,node=>node["Result"]!["Flow"]=4);
                Refuse(pending,index,node=>node["Group"]!["Ordinal"]=node["Group"]!["Count"]!.GetValue<int>());
                Refuse(pending,index,node=>node["Group"]!["HeaderEvent"]=index);
            }
            if(grouped){contacts++;if(request!.Header is null)throw new InvalidDataException("Grouped Ki lacks source header.");}
            while(b.Presentation is{} active)
            {
                header|=active.NativeHeader is not null;movie|=active.NativeSkill is not null;
                if(active.NativeHeader is not null)headerTicks++;
                if(grouped&&!entryChecked&&active.NativeSkill is {} selected)
                {
                    var memory=active.NativeGraphics!.Entry.Memory;
                    if(memory[0xB6]!=(request!.EnemyAttacks?4:3)||memory[0xB0]!=0x10||memory[0xAB]!=5||
                        memory[0x726]!=255||memory[0x727]!=255||memory[0x14C7]!=request.Result.Flow)
                        throw new InvalidDataException("Grouped Ki took ordinary header wait/tier entry.");
                    if(selected.CueKey is not null&&selected.ComponentAudioRun is null)
                        throw new InvalidDataException("Grouped Ki lost its shared sound stream.");
                    entryChecked=true;entries++;
                }
                if(game.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
                var frame=active.NativeHeader?.Steps??active.NativeResult?.Steps??active.Frame;
                if(grouped&&(frame==0||active.NativeSkill is not null&&(active.Frame==active.Frames/2||active.Frame==active.Frames-1)))
                {
                    var saved=game.Save();var copy=PcSession.Restore(content,saved);
                    var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    if(!PcBattleUiRenderer.Render(game,view).SequenceEqual(PcBattleUiRenderer.Render(copy,view)))throw new InvalidDataException("Grouped Ki saved picture differs.");
                    File.WriteAllText(Path.Combine(output,$"{mode}-r{round}-e{index}-t{ticks}.pcsave.json"),saved);
                    game.TickMotionAudioRelease();copy.TickMotionAudioRelease();game.TickBattlePresentation();copy.TickBattlePresentation();
                    if(game.Save()!=copy.Save())throw new InvalidDataException("Grouped Ki saved future differs.");pictures++;
                }
                else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
                if(++ticks>6000)throw new InvalidDataException("Grouped Ki did not complete: "+game.NativeGraphicsUnavailableReason);
            }
            if(grouped&&(!header||!movie||!entryChecked))throw new InvalidDataException("Grouped Ki changed presentation owner.");
            if(b.NativeGraphicsResidencyUnavailable is not null)throw new InvalidDataException(mode+": "+b.NativeGraphicsResidencyUnavailable);
            observations.Add(new{Round=round,Event=index,Grouped=grouped,Header=header,Movie=movie,HeaderTicks=headerTicks,Ticks=ticks});
        }
    }
    if(contacts==0)throw new InvalidDataException("No grouped Ki contacts: "+mode);
    cases.Add(new{Mode=mode,Contacts=contacts,Pictures=pictures,Events=observations});Console.WriteLine(JsonSerializer.Serialize(cases[^1]));
}
return new{Passed=true,Cases=cases,ImmediateEntries=entries,MalformedRefusals=refusals,
    ActualPublicCommands=true,AssistedPrivateFixtures=true,NoWindow=true,NoAudioDevice=true};
}
}
