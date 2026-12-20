using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

public enum PcGinyuPartyPhase { Battle, Receipt, CinematicRequest, MovieFadeOut, Playback, ReturnFadeIn }
public sealed class PcPartyBodyState
{
    public byte State { get; set; }
    public int Player { get; set; }=-1;
    public int Enemy { get; set; }=-1;
    public byte SavedEnemyId { get; set; }
    public byte SavedEnemyFavorite { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte RescanKey {get;set;}
    public byte AdaptiveFlags { get; set; }
    public HashSet<int> RemovedEnemies { get; set; }=[];
}
public sealed class PcGinyuPartyState
{
    public PcGinyuPartyPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Frame { get; set; }
    public PcGinyuSoloState Solo { get; set; }=new();
    public PcPartyBodyState Body { get; set; }=new();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long WaitTicks { get; set; }
}
public static class PcPartyBodyRules
{
    //03:88B7 writes the shared selector only for an expanded38..3E choice.
    public static void RecordSelection(PcPartyBodyState state,ActionListEntry action)
    {
        if(action.SelectorKey is >=0x38 and <=0x3E)state.RescanKey=(byte)(action.SelectorKey|128);
    }
    // 05:A2C5 swaps the previously bound LONG player with the selected working
    // enemy. The selected working player is deliberately not refreshed here.
    public static void Prepare(BattleRecord[] players,BattleRecord workingEnemy,PcPartyBodyState state)
    {
        if(state.State!=0)PcGinyuBodyRules.Exchange(players[state.Player],workingEnemy);
        state.State=0;
    }
    public static void Stage(BattleRecord player,BattleRecord enemy,int pi,int ei,PcPartyBodyState state)
    {
        state.Player=pi;state.Enemy=ei;state.SavedEnemyId=enemy.CardId;state.SavedEnemyFavorite=enemy.FavoriteCardStyle;
        PcGinyuBodyRules.Stage(player,enemy);state.State=2;
    }
    public static void Complete(BattleRecord[] players,BattleRecord[] enemies,int selectedPlayer,int selectedEnemy,PcPartyBodyState state)
    {
        if(state.State!=2)return;
        var p=players[state.Player];var e=enemies[state.Enemy];
        if(selectedPlayer==state.Player&&p.CurrentHp==0)
        {
            p.CardId=e.CardId;p.Level=e.Level;p.CurrentKi=e.CurrentKi;p.BaseBattlePower=p.EffectiveBattlePower=e.BaseBattlePower;
            p.MaxHp=e.MaxHp;p.MaxKi=e.MaxKi;p.FavoriteCardStyle=e.FavoriteCardStyle;
            e.CardId=state.SavedEnemyId;e.FavoriteCardStyle=state.SavedEnemyFavorite;state.State=0;
        }
        if(selectedEnemy!=state.Enemy||e.CurrentHp!=0)return;
        if(state.State==2){PcGinyuBodyRules.Exchange(p,e);state.State=0;}
        e.SlotFlags=0;p.SlotFlags|=0xC0;p.CurrentHp=6;state.RemovedEnemies.Add(state.Enemy);
    }
}
public static class PcGinyuPartyAi
{
    public static bool Supports(int id)=>id is 0 or 1 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17 or 43 or 46 or 49 or 57 or 58 or 59 or 66 or 67 or 71 or 72 or 73 or 74 or 77 or 79 or 80 or 84 or 97 or 98;
    public static ActionListEntry Resolve(PcGameData data,BattleRecord actor,BattleRecord[] players,byte latch,int formation,PcPartyBodyState body,int enemyCount=0)
    {
        var id=actor.CardId;
        if(!Supports(id))
            throw new NotSupportedException("This identity is outside the source party-body resolver set.");
        var skills=data.Actor(id).Skills;var slot=0;
        if(actor.Mode==5&&OriginalActionCursor.HasAffordableSkill(skills.Select(s=>s.Selector).ToArray(),data.Combat.RawSelectorCosts,actor.CurrentKi))
        {
            var profile=data.Combat.SelectorProfiles[id];var choice=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],actor.ActionCursor,skills.Select(s=>s.Selector).ToArray(),data.Combat.RawSelectorCosts,actor.CurrentKi);
            slot=choice.ListIndex;actor.ActionCursor=choice.NextCursor;
        }
        var initial=data.ResolveAction(id,slot,actor.CardAttack);var action=initial;
        if(initial.SelectorKey is >=0x38 and <=0x3E)body.RescanKey=(byte)(initial.SelectorKey|128);
        if(actor.Mode==5)
        {
            if(id is 57 or 58)
            {
                //03:8980 bypasses the resolver and its D84 normalization.
                // The retained expanded selector can rescan beyond this list.
                action=Materialize(0,body.RescanKey);
            }
            else
            {
                var p=formation<players.Length?players[formation]:new BattleRecord();
                var lowHp=(p.MaxHp&65535)/10>=(p.CurrentHp&65535);
                var proposalDelta=0;
                int? proposal=id switch
                {
                    10 when enemyCount>=4=>18,
                    11 or 71 when lowHp=>20,
                    13 or 73 when !lowHp=>27,
                    16 or 17 or 77 or 79=>2,
                    49 or 98 when actor.CurrentHp<=(actor.MaxHp>>1)=>46,
                    15 when players.Any(v=>v.SlotFlags>=0xC0&&(v.SlotFlags&2)!=0)=>19,
                    15 when actor.CurrentKi<50=>30,
                    _=>null
                };
                if(id is 84 or 97)
                {
                    //03:8E53 shares the surrogate's four proposals. These
                    // bodies have a one-entry list, so rescan coefficients
                    // intentionally come from the resolved source spill.
                    var selector=new[]{0x39,48,35,49}[latch&3];
                    if(selector==0x39){var variant=ActionVariantExpander.Expand(0x39,actor.CardAttack);body.RescanKey=0xB9;proposal=variant.ActionId;proposalDelta=variant.SideDataIndexDelta;}
                    else proposal=selector;
                }
                if(id==14)
                {
                    if((latch&1)!=0){var variant=ActionVariantExpander.Expand(0x39,actor.CardAttack);body.RescanKey=0xB9;proposal=variant.ActionId;proposalDelta=variant.SideDataIndexDelta;}
                    else proposal=28;
                }
                if(id is 74 or 80)
                {
                    foreach(var flag in new byte[]{128,64,32,16})
                    {
                        if((body.AdaptiveFlags&flag)!=0)continue;body.AdaptiveFlags|=flag;
                        if(flag switch{128=>(p.MaxKi>>3)>=actor.CurrentKi,64=>(p.MaxKi>>1)>=actor.CurrentKi,32=>((p.MaxHp&255)>>3)>=(p.CurrentHp&255),_=>((p.MaxHp&255)>>1)>=(p.CurrentHp&255)}){proposal=29;break;}
                    }
                }
                if(proposal is{} selected&&data.Actions.Single(a=>a.Id==selected).KiCost>actor.CurrentKi)
                {
                    proposal=null;
                    if(proposalDelta!=0)
                    {
                        var index=(slot+ActionVariantExpander.Expand(initial.SelectorKey,actor.CardAttack).SideDataIndexDelta+proposalDelta)&255;
                        var row=data.Combat.BodyRescans.SingleOrDefault(r=>r.Actor==id);
                        var coefficients=id is 84 or 97?PcBodyAliasCoefficients.ForIndex(id,index):row?.Indexed?[index];
                        if(coefficients is not null)action=new(initial.SelectorKey,initial.ActionId,initial.KiCost,coefficients.Metadata,coefficients.Scale);
                    }
                }
                body.RescanKey=(byte)(body.RescanKey>=128?body.RescanKey&127:proposal??255);
                if(proposal is{} accepted)action=Materialize(accepted,body.RescanKey);
            }
        }
        actor.ActionId=action.ActionId;actor.ActionMetadata=action.Metadata;actor.ActionScale=action.Scale;
        if(action.ActionId is 18 or 28 or 35 or 39)actor.Control|=8;return action;
        ActionListEntry Materialize(int selected,byte key)
        {
            if(id is 84 or 97)
            {
                var resolved=PcBodyAliasCoefficients.ForKey(id,key);
                return new(key,checked((byte)selected),data.Actions.Single(a=>a.Id==selected).KiCost,resolved.Metadata,resolved.Scale);
            }
            var row=data.Combat.BodyRescans.SingleOrDefault(r=>r.Actor==id);
            if(row is not null)
            {
                var coefficients=row.Values[key]??throw new InvalidDataException("Unresolved native party-body selector coefficients.");
                return new(key,checked((byte)selected),data.Actions.Single(a=>a.Id==selected).KiCost,coefficients.Metadata,coefficients.Scale);
            }
            // Old packs retain their earlier side data; new qualified packs
            // provide the complete resolved coefficients, never a ROM reader.
            var side=skills.FirstOrDefault(s=>s.Selector==key);
            if(side is not null)return new(key,checked((byte)selected),data.Actions.Single(a=>a.Id==selected).KiCost,side.Metadata,side.Scale);
            if(id==98&&key==46)return new(key,46,data.Actions.Single(a=>a.Id==46).KiCost,0,14);
            return new(key,checked((byte)selected),data.Actions.Single(a=>a.Id==selected).KiCost,initial.Metadata,initial.Scale);
        }
    }
}
public sealed partial class PcSession
{
    private bool InGinyuParty=>State.Story?.GinyuParty?.Phase==PcGinyuPartyPhase.Battle;
    private bool InGinyuCombat=>InGinyuSolo||InGinyuParty;
    private void BeginGinyuParty()
    {
        var solo=State.Story?.GinyuSolo;
        if(solo?.Phase!=PcGinyuSoloPhase.PartyBattleRequest)throw new InvalidOperationException("No Ginyu waiting-party request.");
        State.Story=new(){Stage=PcStoryStage.NamekGinyuParty,GinyuParty=new(){Solo=solo}};BeginBattleCore(solo.NextEncounter);
        foreach(var p in State.Party.Concat(State.Battle!.Enemies)){var record=p.ToRecord(Data);p.BattleRage=record.PriorityValue;p.BodyFlags=record.SlotFlags;}
    }
    private void ApplyPartyBodySwitch(BattleRecord[] players,BattleRecord[] enemies,int index,bool enemy,int targetIndex,BattleResultState result,
        Action<PcNativeBodySwitchTransition,BattleResultState>? graphics = null)
    {
        var state=PartyBodyOwner??throw new InvalidOperationException("Body Change needs its physical battle owner.");var pi=enemy?targetIndex:index;var ei=enemy?index:targetIndex;
        var player=players[pi];var foe=enemies[ei];
        // Preserve the selected working player while the previous long slot moves.
        var repeated = state.State != 0;
        var working=BattleRecordSnapshot.FromRecord(player).ToRecord();PcPartyBodyRules.Prepare(players,foe,state);
        var prepared = graphics is null ? null : PcNativeBodySwitchBefore.Capture(players, working, foe, repeated);
        PcGinyuBodyRules.CopyBody(working,player);
        var visualPlayer=player.CardId;var visualEnemy=foe.CardId;var visualPlayerFavorite=player.FavoriteCardStyle;var visualEnemyFavorite=foe.FavoriteCardStyle;
        var frog=State.Inventory.FindIndex(i=>i.Id==24);
        if(frog>=0)
        {
            State.Inventory.RemoveAt(frog);state.State=128;
            // An initial frog has no previous source slot,so bind its harmless
            // zero-state prepass position for a later repeated attempt.
            if(state.Player<0){state.Player=0;state.Enemy=ei;}
            var actor=enemy?foe:player;var hp=actor.CurrentHp;PostDamageController.ApplyKoCleanup(actor);
            if (prepared is not null) graphics!(prepared.Complete(128,player,foe),new(0,result.Rank,result.Damage24,result.Companion));
            State.Battle!.AppendEvent(new(index,enemy,enemy?index:pi,46,hp,false,true,PcBattleEventKind.Frog));
            RecordBodySwitchVisual(visualPlayer,visualEnemy,enemy,128,new(0,0,0),visualPlayerFavorite,visualEnemyFavorite);return;
        }
        if(result.HitCount!=0&&result.Rank>=2)
        {
            PcPartyBodyRules.Stage(player,foe,pi,ei,state);State.Party[pi].Kaioken=null;ClearBodyChangeCharges();
            if (prepared is not null) graphics!(prepared.Complete(1,player,foe),result);
            State.Battle!.AppendEvent(new(index,enemy,targetIndex,46,0,false,false,PcBattleEventKind.BodySwitch));
            RecordBodySwitchVisual(visualPlayer,visualEnemy,enemy,1,result,visualPlayerFavorite,visualEnemyFavorite);
        }
        else
        {
            if (prepared is not null) graphics!(prepared.Complete(0,player,foe),result);
            State.Battle!.AppendEvent(new(index,enemy,targetIndex,46,0,true,false,PcBattleEventKind.BodySwitch));
            RecordBodySwitchVisual(visualPlayer,visualEnemy,enemy,0,result,visualPlayerFavorite,visualEnemyFavorite);
        }
    }
    private ActionListEntry ResolvePartyEnemy(BattleRecord actor,BattleRecord[] players,byte latch,int formation)
    {
        if(InGinyuSolo)
        {
            var b=State.Battle!;var resolver=new PcPartyBodyState{AdaptiveFlags=b.EnemyAdaptiveFlags,RescanKey=b.SpiritRescanKey};
            var action=PcGinyuPartyAi.Resolve(Data,actor,players,latch,formation,resolver,b.Enemies.Count(e=>e.Hp>0&&e.BattlePresent));
            b.EnemyAdaptiveFlags=resolver.AdaptiveFlags;b.SpiritRescanKey=resolver.RescanKey;return action;
        }
        return PcGinyuPartyAi.Resolve(Data,actor,players,latch,formation,PartyBodyOwner!,State.Battle!.Enemies.Count(e=>e.Hp>0&&e.BattlePresent));
    }
    private void ReturnFromGinyuPartyVictory()
    {
        var n=State.Story!.GinyuParty!;n.Phase=PcGinyuPartyPhase.Receipt;QuestFlag(12,true);
        State.Dialogue=new(){Script=94,SourceValue=33,SourceKind="item"};PumpDialogue();
    }
    private void ContinueGinyuPartyDialogue()
    {
        var n=State.Story!.GinyuParty!;
        if(n.Phase!=PcGinyuPartyPhase.Receipt)throw new InvalidOperationException("No Ginyu item receipt.");
        n.Phase=PcGinyuPartyPhase.CinematicRequest;
    }
    private static void ValidateGinyuParty(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GinyuParty;var solo=n?.Solo;var a=solo?.Arrival;var body=n?.Body;
        if(n is null||solo is null||a is null||body is null||!Enum.IsDefined(n.Phase)||solo.Phase!=PcGinyuSoloPhase.PartyBattleRequest||a.Survivor is not(43 or 46)||solo.BodyState is not(0 or 2)||solo.NextEncounter!=(solo.BodyState!=0?79:104)+(a.Survivor==43?1:0)||a.Script!=50||a.Phase!=PcGokuCapsulePhase.GinyuBattleRequest||solo.SoloOutcome is not{Hp:>0,Curve:0,Unavailable:false} outcome||(!solo.Victory&&outcome.Hp!=1)||outcome.Hp>outcome.MaxHp||solo.Victory&&solo.BodyState!=0||a.WaitingOrder is null||a.WaitingOrder.Length==0||a.WaitingOrder.Distinct().Count()!=a.WaitingOrder.Length||a.WaitingOrder.Any(c=>c is <1 or >12||!s.StoredParty.Any(p=>p.Curve==c)))throw new InvalidDataException("Invalid retained Ginyu solo handoff.");
        if(s.Map!=16||s.RoomDoor is not null||s.Flying||s.WorldPlayerGroup!=1||s.X!=(n.Phase==PcGinyuPartyPhase.ReturnFadeIn?data.GinyuVictory.ReturnX:a.OriginX)||s.Y!=(n.Phase==PcGinyuPartyPhase.ReturnFadeIn?data.GinyuVictory.ReturnY:a.OriginY)||s.PendingFieldScript is not null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||s.StoredGravityWins is null||story.RemainingTicks!=0||new[]{11,28,29,30,34}.Any(f=>!s.StoryFlags.Contains("quest:"+f)))throw new InvalidDataException("Invalid waiting-party Ginyu owner.");
        if(story.GinyuSolo is not null||story.GokuCapsule is not null||story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Conflicting Ginyu party owner.");
        if(solo.ForcedBodySwitchHandoff&&(solo.BodyState!=2||solo.Victory))throw new InvalidDataException("Invalid retained forced Ginyu exchange.");
        ValidateGinyuVictory(s,data);
        if(body.State is not(0 or 2 or 128)||body.AdaptiveFlags%16!=0||body.RemovedEnemies is null||body.RemovedEnemies.Any(i=>i is <0 or >1)||body.State==2&&((uint)body.Player>=s.Party.Count||(uint)body.Enemy>=2||body.SavedEnemyFavorite>7))throw new InvalidDataException("Invalid physical body-switch pair.");
        if(n.Phase==PcGinyuPartyPhase.Battle)
        {
            if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=solo.NextEncounter||b.Enemies.Count!=2||!b.Enemies.Select(e=>e.FormationSlot).SequenceEqual(new[]{1,2})||!s.Party.Where(p=>p.Id!=74).Select(p=>p.Curve).Order().SequenceEqual(a.WaitingOrder.Select(c=>(int?)c).Order())||s.Party.Count!=a.WaitingOrder.Length+(b.VegetaSupportUsed?1:0)||b.EscapedSlots.Count!=0||s.Dialogue is not null||s.StoryFlags.Contains("quest:12"))throw new InvalidDataException("Invalid Ginyu party battle.");
            var identities=a.WaitingOrder.Select(c=>s.StoredParty.Single(p=>p.Curve==c).Id).Concat(new[]{49,98,43,46,74}).ToHashSet();
            if(b.Enemies.Any(e=>!identities.Contains(e.Id))||s.EnemyCardIdentities[1]!=(solo.BodyState==2?98:49)||s.EnemyCardIdentities[2]!=a.Survivor||body.State==2&&!identities.Contains(body.SavedEnemyId)||body.Player < -1||body.Player>=s.Party.Count||body.Enemy < -1||body.Enemy>=2)throw new InvalidDataException("Invalid Ginyu physical body identity.");
            foreach(var p in s.Party.Concat(b.Enemies).Where(p=>p.Id!=74))if(p.BattleRage is null||p.BodyFlags is null)throw new InvalidDataException("Missing physical Ginyu body flags/Rage.");
            if(body.RemovedEnemies.Any(i=>b.Enemies[i].BodyFlags!=0))throw new InvalidDataException("Invalid removed switched opponent.");
        }
        else
        {
            if(s.Phase!=PcPhase.Field||s.Battle is not null||!s.StoryFlags.Contains("quest:12"))throw new InvalidDataException("Invalid post-Ginyu receipt owner.");
            if(n.Phase==PcGinyuPartyPhase.Receipt?(s.Dialogue is not{Script:94,SourceValue:33,SourceKind:"item"} d||d.Npc is not null||d.WaitTicks!=0||d.Choice is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null||d.PendingGift is not(null or 33)):s.Dialogue is not null)throw new InvalidDataException("Invalid Ginyu item receipt.");
        }
    }
}
