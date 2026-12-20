using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

// Source-resolved writes from field message00 and optional message0C.
// These are font-tile artwork, not original commands or a machine snapshot.
public sealed record PcEncounterCaptionWrite(int Tile, ushort Word);
public sealed record PcEncounterCaptionStep(PcEncounterCaptionWrite[] Writes, bool StopTick);
// Qualified FD completion: phase3 -> phase6, signed timer decrement,
// then the ordinary eight-tick next-command setup. No button/arrow gate.
public sealed record PcEncounterAutomaticCompletion(byte Flags, ushort Timer)
{
    [JsonIgnore] public int Ticks => 1 + Math.Max(1, (int)Timer) + 8;
}
public sealed class PcEncounterCaptionPage
{
    public int SetupTicks { get; set; }
    public int EnemyRevealTick { get; set; }
    public int ExitTicks { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcEncounterAutomaticCompletion? AutomaticCompletion { get; set; }
    public ushort[] Border { get; set; } = [];
    public PcEncounterCaptionStep[] Steps { get; set; } = [];
    public int Continuation { get; set; }
}
public sealed class PcEncounterIntroductionArtwork
{
    public PcEncounterCaptionPage[] Pages { get; set; } = [];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcEncounterCaptionPage? RetreatPage { get; set; }
    internal static void Validate(PcEncounterIntroductionArtwork? art)
    {
        if(art is null)return;
        if(art.RetreatPage is{} retreat)Validate(new(){Pages=[retreat,retreat,retreat]});
        if(art.Pages is not{Length:3}||art.Pages.Any(p=>p is null||p.SetupTicks is<0 or>64||p.EnemyRevealTick<0||p.EnemyRevealTick>p.SetupTicks||p.ExitTicks is<0 or>64||p.Border is not{Length:1024}||p.Steps is not{Length:>0 and<=256}||
            p.Continuation is<0 or>=2048||(p.Continuation&1)!=0||
            p.AutomaticCompletion is{} automatic&&(automatic.Flags!=0x10||automatic.Timer!=0||p.ExitTicks!=automatic.Ticks)||p.Steps.Any(s=>s is null||s.Writes is null||s.Writes.Length>8||
                s.Writes.Any(w=>w is null||w.Tile is<0 or>=1024))))
            throw new InvalidDataException("Invalid original encounter introduction artwork.");
    }
}
public sealed class PcEncounterIntroduction
{
    public int Page { get; set; }
    public int Delay { get; set; } = 8;
    public int Cursor { get; set; }
    public int Pace { get; set; }
    public bool Fast { get; set; }
    public bool Easy { get; set; }
    public bool Completing { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcPreBattleDecision? Decision { get; set; }
}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcEncounterIntroduction? Introduction { get; set; }
}
public sealed partial class PcSession
{
    public bool EncounterIntroductionActive => State.Battle?.Introduction is not null;
    public bool EncounterIntroductionEnemiesVisible => State.Battle?.Introduction is{} n&&n.Page>0&&
        (n.Completing||IntroductionPage(Data,n.Page).SetupTicks-n.Delay>=IntroductionPage(Data,n.Page).EnemyRevealTick);
    public bool EncounterIntroductionReady => State.Battle?.Introduction is{} n&&!n.Completing&&n.Delay==0&&
        n.Cursor==IntroductionPage(Data,n.Page).Steps.Length&&IntroductionPage(Data,n.Page).AutomaticCompletion is null;

    internal static PcEncounterCaptionPage IntroductionPage(PcGameData data,int page)=>page==3
        ?data.BattleUi!.Introduction!.RetreatPage??throw new InvalidDataException("Missing original retreat page.")
        :data.BattleUi!.Introduction!.Pages[page];

    // Every naturally triggered ordinary group uses this entry; explicit
    // BeginBattle remains the direct battle-setup API used by domain fixtures.
    public void BeginOrdinaryEncounter(int encounter)
    {
        BeginBattle(encounter);
        StartEncounterIntroduction();
    }

    private void BeginFormation(PcEncounter group,PcModEnemy[] members)
    {
        BeginBattleCore(group.Id,advanceScouter:true,formation:group,members:members);
        StartEncounterIntroduction();
    }

    private void StartEncounterIntroduction()
    {
        if(Data.BattleUi?.Introduction is null)return; // Older content remains loadable.
        // 01:F871 reads the post-card RNG without drawing another random value.
        // Active source01AE is the existing persistent Scouter counter.
        PcPreBattleDecision? decision=null;
        if(Data.BattleUi.Introduction.RetreatPage is not null)
        {
            decision=PreparePreBattleDecision(State.AttackRandom,ScouterActive);
            State.AttackRandom=decision.AfterRandom;
        }
        State.Battle!.Introduction=new(){Delay=Data.BattleUi.Introduction.Pages[0].SetupTicks,
            Decision=decision,Easy=decision?.Easy??(!ScouterActive&&(State.AttackRandom&31)==31)};
    }
    public void ConfirmEncounterIntroduction()
    {
        if(State.Battle?.Introduction is not{} n)throw new InvalidOperationException("No encounter introduction is active.");
        if(n.Delay>0||n.Completing)return;
        var page=IntroductionPage(Data,n.Page);
        if(n.Cursor==page.Steps.Length&&page.AutomaticCompletion is not null)return;
        if(!EncounterIntroductionReady){n.Fast=true;n.Pace=0;return;}
        // Source event00 exposes the enemy formation; event02 selects0C only
        // after Prepare; retreat11 takes priority over the rareEasy12 branch.
        if(n.Page==0||n.Page==1&&(n.Decision?.Retreat==true||n.Easy))
        {n.Page=n.Page==1&&n.Decision?.Retreat==true?3:n.Page+1;n.Delay=IntroductionPage(Data,n.Page).SetupTicks;n.Cursor=n.Pace=0;n.Fast=false;}
        else
        {
            n.Completing=true;n.Delay=IntroductionPage(Data,n.Page).ExitTicks;
            if(n.Delay==0){if(n.Page==3)FinishPreBattleRetreat();else State.Battle.Introduction=null;}
        }
    }
    public void TickEncounterIntroduction()
    {
        if(State.Battle?.Introduction is not{} n)throw new InvalidOperationException("No encounter introduction is active.");
        TickBattleClock();
        if(n.Completing){TickEncounterIntroductionExit(n);return;}
        if(n.Delay>0){n.Delay--;return;}
        var page=IntroductionPage(Data,n.Page);
        if(n.Cursor==page.Steps.Length)
        {
            if(page.AutomaticCompletion is not null)
            {
                n.Completing=true;n.Delay=page.ExitTicks;
                // This tick is source phase3, included in the qualified no-input tail.
                TickEncounterIntroductionExit(n);
            }
            return;
        }
        var speed=n.Fast?0:TextSpeed;
        if(++n.Pace<PcTextPacing.Interval(speed))return;
        n.Pace=0;
        for(var i=0;i<PcTextPacing.Writes(speed)&&n.Cursor<page.Steps.Length;i++)
        {var step=page.Steps[n.Cursor++];if(i<PcTextPacing.Writes(speed)-1&&step.StopTick)return;}
    }
    private void TickEncounterIntroductionExit(PcEncounterIntroduction n)
    {
        if(--n.Delay!=0)return;
        if(n.Page==3)FinishPreBattleRetreat();else State.Battle!.Introduction=null;
    }
    private static void ValidateEncounterIntroduction(PcGameData data,PcSave s)
    {
        if(s.Battle?.Introduction is not{} n)return;
        var b=s.Battle;var art=data.BattleUi?.Introduction;
        if(art is null||s.Phase!=PcPhase.Battle||s.Story is not null||s.Dialogue is not null||s.PendingFieldScript is not null||
            n.Easy!=(n.Decision?.Easy??(s.Scouter is not{Counter:>=128}&&(s.AttackRandom&31)==31))||s.RunResult is not null||b.RunFailureLatched||b.Round!=1||b.Events.Count!=0||b.EventCursor!=0||b.Presentation is not null||b.Hud is not null||
            n.Page is<0 or>3||n.Page==3&&(n.Decision?.Retreat!=true||art.RetreatPage is null)||n.Page==2&&!n.Easy||n.Delay<0||n.Delay>(n.Completing?IntroductionPage(data,n.Page).ExitTicks:IntroductionPage(data,n.Page).SetupTicks)||n.Cursor<0||n.Cursor>IntroductionPage(data,n.Page).Steps.Length||
            n.Pace<0||n.Pace>=PcTextPacing.Interval(n.Fast?0:s.TextSpeed??2)||!n.Completing&&n.Delay>0&&(n.Cursor!=0||n.Pace!=0||n.Fast)||n.Completing&&(n.Delay==0||n.Cursor!=IntroductionPage(data,n.Page).Steps.Length||n.Page==0||n.Page==1&&(n.Easy||n.Decision?.Retreat==true))||
            n.Cursor==IntroductionPage(data,n.Page).Steps.Length&&n.Pace!=0)
            throw new InvalidDataException("Invalid saved ordinary encounter introduction.");
        if(n.Decision is{} decision)
        {
            var party=s.Party.Select(p=>p.ToRecord(data)).ToArray();
            var enemies=b.Enemies.Select(p=>{var r=p.ToRecord(data);r.SlotFlags|=64;return r;}).ToArray();
            var expected=PcPreBattleRetreatRules.Select(party,enemies,enemies.Length,decision.BeforeRandom,s.Scouter is{Counter:>=128});
            if(art.RetreatPage is null||decision!=expected||s.AttackRandom!=decision.AfterRandom)
                throw new InvalidDataException("Invalid saved pre-battle power/RNG decision.");
        }
    }
}
public static partial class PcBattleUiRenderer
{
    private static void EncounterCaption(PcSession game,ushort[] tiles)
    {
        var n=game.State.Battle!.Introduction!;
        var page=PcSession.IntroductionPage(game.Data,n.Page);
        for(var i=0;i<tiles.Length;i++)if(page.Border[i]!=0)tiles[i]=page.Border[i];
        foreach(var step in page.Steps.Take(n.Completing&&page.AutomaticCompletion is null?0:n.Cursor))foreach(var write in step.Writes)tiles[write.Tile]=write.Word;
        if(game.EncounterIntroductionReady)tiles[page.Continuation/2]=(ushort)((game.State.Ticks&8)==0?0x2929:0x292A);
    }
}
