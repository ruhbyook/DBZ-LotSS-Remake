using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcModReward(int? Need, int? Take, int? Give, int Zeni, int Xp, string? Failure);
public sealed record PcModPhase(int Round,string Text,PcModEnemy? Form,PcModEnemy? Reinforcement)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcPhaseCondition? When {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Optional {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcIntervention? Action {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcPhaseEffects? Effects {get;init;}
}
public sealed record PcModBoss(PcModPhase[] Phases,string? Loss,int LoseRound)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGoal? Goal {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcModFormation? Opening {get;init;}
}

public sealed partial class PcModStoryBook
{
    private static void CheckActions(PcGameData data,PcModStoryStep step,HashSet<string> later,string where)
    {
        if (step.Reward is {} r)
        {
            if (r.Zeni is <0 or >999 || r.Xp is <0 or >0xFFFFFF ||
                new[]{r.Need,r.Take,r.Give}.Any(id=>id!=null && (!data.Items.Any(i=>i.Id==id) || !PcModDropRule.CanDrop(id.Value))) ||
                (r.Need!=null || r.Take!=null || r.Give!=null) && (r.Failure==null || !later.Contains(r.Failure)))
                throw new InvalidDataException(where+" needs valid quest cards, amounts and a later step for missing cards or a full bag.");
        }
        if (step.Boss is not {} boss) return;
        if (step.Opponent==null && step.Encounter==null || boss.Phases is not {Length:<=12} ||
            boss.Loss!=null && !later.Contains(boss.Loss) || boss.LoseRound is <0 or >99 ||
            boss.LoseRound>0 && boss.Loss==null)
            throw new InvalidDataException(where+" needs a battle, up to 12 phases and a valid defeat branch.");
        int count=step.Encounter==null ? 1 : data.Encounters.Single(g=>g.Id==step.Encounter).Slots.Count(x=>x!=null);
        if(boss.Opening!=null)count=boss.Opening.Members?.Length??0;
        int last=1;
        foreach (var phase in boss.Phases)
        {
            if (phase==null || phase.Round<=last || phase.Round>99 || boss.LoseRound>0 && phase.Round>=boss.LoseRound ||
                string.IsNullOrWhiteSpace(phase.Text) || phase.Reinforcement!=null && count>=5)
                throw new InvalidDataException(where+" needs ordered phases from round 2 to 99, dialogue, and at most five enemies.");
            if(phase.Effects is {} fx && (fx.Share is <0 or >100 || fx.Protect<0 || fx.Protect>count || fx.Protect>0 && phase.When is {Kind:"Foe down"} down && down.Value==fx.Protect || fx.Donor<0 || fx.Donor>count || fx.Donor==1 ||
                fx.Npc!=null && (fx.Donor!=0 || !PcModFiles.ValidId(fx.Npc)) || fx.Flag!=null && !PcModFiles.ValidId(fx.Flag)))
                throw new InvalidDataException(where+" has an invalid donor or result flag.");
            PcModFiles.FitPage(phase.Text+(phase.Optional?"\nH Yes   J No":""));
            if (phase.When is {} gate && !gate.Valid())
                throw new InvalidDataException(where+" has an invalid phase condition.");
            if(phase.Reinforcement!=null)count++;
            last=phase.Round;
        }
        if(boss.Goal is {Kind:"Defeat target"} goal && goal.Target>=count)
            throw new InvalidDataException(where+" targets an enemy that never appears.");
    }

    internal void ValidatePhases(PcGameData data)
    {
        foreach(var pair in Definitions)
        foreach(var p in pair.Value.SelectMany(s=>s.Boss?.Phases??[]))
            if(p.Effects is {} fx && (fx.Npc!=null && (!Field.ContainsKey(fx.Npc) || fx.Npc==pair.Key) || fx.Film!=null && !Films.ContainsKey(fx.Film)))
                throw new InvalidDataException("A boss phase needs an existing film or an NPC other than the current event.");
        var models=AvailableEncounters(data).ToArray();
        var ids=models.SelectMany(g=>g.Slots.OfType<int>()).ToHashSet();
        foreach(var (id,steps) in Definitions)
            for(int i=0;i<steps.Length;i++)
                if(steps[i].Boss?.Opening is {} opening)
                {
                    CompileFormation(opening,models,ids);
                    Events[id][i].Encounter=Formations[opening].Id;
                }
        foreach (var step in Definitions.Values.SelectMany(s=>s))
        foreach (var phase in step.Boss?.Phases ?? [])
        foreach (var enemy in new[]{phase.Form,phase.Reinforcement,phase.Effects?.NpcStats}.OfType<PcModEnemy>())
            if (enemy.Fighter==null ? enemy.Actor==null || !ids.Contains(enemy.Actor.Value) :
                enemy.Actor!=null || !Cast.TryGetValue(enemy.Fighter,out var levels) || !levels.ContainsKey(enemy.Level))
                throw new InvalidDataException("A boss phase refers to an unknown fighter or level.");
    }
}

public sealed partial class PcSession
{
    private bool ApplyReward(PcModReward r)
    {
        int take=State.Inventory.FindIndex(i=>i.Id==r.Take);
        if (r.Need!=null && !State.Inventory.Any(i=>i.Id==r.Need) || r.Take!=null && take<0 ||
            r.Give!=null && take<0 && State.Inventory.Count>=24) return false;
        if (take>=0) State.Inventory.RemoveAt(take);
        if (r.Give is int id) State.Inventory.Add(new(id,Data.Items.Single(i=>i.Id==id).Attributes));
        State.Zeni=Math.Min(999,State.Zeni+r.Zeni);
        if (r.Xp>0) AwardExperience(r.Xp);
        return true;
    }

    // Only interrupt after the last animation, before the next command menu.
    public bool ModLoss => State.ModEvent!=null && State.Battle is {} fight && CurrentModStep?.Boss is {Loss:not null} boss &&
        fight.EventCursor==fight.Events.Count && fight.Presentation==null && fight.RewardReceipt==null &&
        (State.Phase==PcPhase.Defeat || State.Phase==PcPhase.Battle && boss.LoseRound>0 && fight.Round>=boss.LoseRound);

    private PcModPhase? PendingPhase => State.ModEvent is {} progress && State.Phase==PcPhase.Battle &&
        State.Battle is {} fight && fight.EventCursor==fight.Events.Count && fight.Presentation==null && fight.ScouterScan==null &&
        CurrentModStep?.Boss?.Phases.ElementAtOrDefault(progress.Phase) is {} phase && fight.Round>=phase.Round && DonorReady(phase,fight) && PhaseReady(phase.When,fight) ? phase : null;

    private bool ObjectiveWon => State.Battle is {MissionComplete:true} b && b.Events.Count==b.EventCursor && b.Presentation==null && State.Phase==PcPhase.Battle;
    public PcDialoguePage? ModBattlePage => ObjectiveWon ? new(null,"Objective complete!",Family:3) : ModLoss ? new(null,"The fight is over.",Family:3) :
        PendingPhase is {} phase ? new(null,PcModFiles.FitPage(phase.Text+(phase.Optional?"\nH Yes   J No":"")),Family:3) : null;

    public bool CanSkipPhase=>!ModLoss && !ObjectiveWon && PendingPhase?.Optional==true;
    public void SkipPhase()
    {
        if(!CanSkipPhase)throw new InvalidOperationException("No optional phase.");
        State.ModEvent!.Phase++;
        State.Battle!.FatalContact=null;
        State.Battle.ItemTrigger=null;
    }

    public void AdvanceModBattle()
    {
        if (ModLoss || ObjectiveWon)
        {
            bool won=ObjectiveWon;
            var progress=State.ModEvent!;
            RestoreBattlePower();
            RemoveVegetaSupport(State.Battle!);
            foreach (var member in State.Party.Where(p=>!p.Unavailable && p.Curve!=null))
            {
                member.StatusGate=0;
                if (!won && member.Hp==0) { member.Hp=1; member.BodyFlags=null; }
            }
            CleanupFieldBattleReturn(highFlagsOnly:false);
            State.Battle=null; State.Phase=PcPhase.Field; State.EncounterDelay=59;
            NextModStep(progress,won ? null : CurrentModStep!.Boss!.Loss);
            return;
        }
        var phase=PendingPhase ?? throw new InvalidOperationException("No boss phase is pending.");
        var fight=State.Battle!;
        if (phase.Form!=null || phase.Reinforcement!=null || phase.Action!=null || phase.Effects is {Donor:>0} or {Npc:not null})
        {
            // Previous events and their graphic requests belong to the old roster.
            // Retain party damage, hand, enemy slots and the underlying encounter.
            var foes=fight.Enemies;
            if (ModOpponent is {} existing)
            {
                foes[0].ZoneEnemy=CurrentModStep!.Opponent;
                foes[0].Level=existing.Actor.Level;
            }
            State.ModEvent!.ChangedRoster=true;
            var donor=Donor(phase,foes);
            if (phase.Form!=null) foes[0]=PhaseEnemy(phase.Form,foes[0].FormationSlot);
            if(donor!=null)Inherit(foes[0],donor,phase.Effects!.Share);
            if (phase.Reinforcement!=null)
            {
                int slot=Enumerable.Range(0,5).First(i=>foes.All(e=>e.FormationSlot!=i));
                foes.Add(PhaseEnemy(phase.Reinforcement,slot));
            }
            State.Battle=new() { Encounter=fight.Encounter,Enemies=foes,Round=fight.Round,PlanningFieldOrigin=fight.PlanningFieldOrigin };
            DrawEnemyCards();
        }
        Intervene(phase.Action);
        State.Battle!.FatalContact=null;
        State.Battle.ItemTrigger=null;
        if(phase.Effects?.Flag is {} flag)State.StoryFlags.Add("mod-flag:"+flag);
        if(phase.Effects?.Film is {} film)State.Battle.Interlude=new(film,0,0);
        State.ModEvent!.Phase++;
    }

    private PcFighter PhaseEnemy(PcModEnemy enemy,int slot)
    {
        var custom=enemy.Fighter==null ? null : Content.ModStory!.Cast[enemy.Fighter][enemy.Level];
        var fighter=PcFighter.Create(custom?.View.Value ?? Data,custom?.Actor.Id ?? enemy.Actor!.Value);
        fighter.ZoneEnemy=enemy.Fighter;
        if (custom!=null) fighter.BattleFavorite=(byte)custom.Actor.Favorite;
        fighter.FormationSlot=slot;
        State.EnemyCardIdentities[slot]=fighter.Id;
        return fighter;
    }
}
