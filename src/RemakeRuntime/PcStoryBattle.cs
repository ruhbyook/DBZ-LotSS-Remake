using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcPhaseEffects(int Donor,string? Npc,int Share,string? Film,string? Flag,PcModEnemy? NpcStats=null,int Protect=0);

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? FatalContact {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ItemTrigger {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcFilmCursor? Interlude {get;set;}
}

public sealed partial class PcSession
{
    private void BeginStoryBattle(int encounter)
    {
        if(CurrentModStep?.Boss?.Opening is {} opening)
            BeginBattleCore(encounter,true,Content.ModStory!.Formations[opening],opening.Members);
        else BeginBattle(encounter);
    }

    private bool HoldFatal(PcBattleState fight,int index)
    {
        if(State.ModEvent is not {} progress || CurrentModStep?.Boss is not {} boss)return false;
        // Hold the protected enemy even during earlier phases. Only the active
        // gate receives the contact, so a later form cannot trigger prematurely.
        for(int i=progress.Phase;i<boss.Phases.Length;i++)
        {
            var phase=boss.Phases[i];
            if(!DonorReady(phase,fight))continue;
            bool lethal=phase.When is {Kind:"Fatal hit"} gate && gate.Value==index+1;
            if(!lethal && phase.Effects?.Protect!=index+1)continue;
            if(lethal && i==progress.Phase && fight.Round+1>=phase.Round)fight.FatalContact=index+1;
            return true;
        }
        return false;
    }

    private bool DonorReady(PcModPhase phase,PcBattleState fight) =>
        phase.Effects is not {} fx || (fx.Donor==0 || fight.Enemies.ElementAtOrDefault(fx.Donor-1)?.Hp>0) &&
            (fx.Npc==null || !State.StoryFlags.Contains("consumed:"+fx.Npc) && !EventDone(fx.Npc));

    private PcFighter? Donor(PcModPhase phase,List<PcFighter> foes)
    {
        if(phase.Effects is not {} fx)return null;
        if(fx.Npc!=null)
        {
            State.StoryFlags.Add("consumed:"+fx.Npc);
            State.StoryFlags.Add("mod-event:"+fx.Npc);
            if(fx.NpcStats is not {} stats)return null;
            var custom=stats.Fighter==null?null:Content.ModStory!.Cast[stats.Fighter][stats.Level];
            return PcFighter.Create(custom?.View.Value??Data,custom?.Actor.Id??stats.Actor!.Value);
        }
        if(fx.Donor<2)return null;
        var donor=foes[fx.Donor-1];
        donor.Hp=0;
        return donor;
    }
}
