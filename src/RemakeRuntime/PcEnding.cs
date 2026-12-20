using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;
public enum PcEndingPhase { FirstCredits,EndReveal,EndCard,OptionalBattle,SecondEndingRequest,SecondCredits }
public sealed class PcEndingState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFirstEndingFrame? FirstCredits { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSecondEndingState? Second { get; set; }
    public PcEndingPhase Phase { get; set; }
    public int Mask { get; set; }
    public int Counter { get; set; }
    public int HeroX { get; set; }
    public int PortraitX { get; set; }
    public int NearX { get; set; }
    public int FarX { get; set; }
    public int FrameX { get; set; }
    public PcFighter? OptionalOpponent { get; set; }
}
public static class PcEndingRules
{
    public const int NormalEnd=0x200F,OptionalEnd=0x2BDF,RevealTicks=160;
    public static int Initialize(IReadOnlyList<BattleRecord> party)
    {
        int Find(int id)=>Enumerable.Range(0,party.Count).FirstOrDefault(i=>party[i].SlotFlags>=192&&party[i].OriginalRosterIndex==id,-1);
        var goku=Find(0);if(goku<0||party[goku].CardId!=59){var vegeta=Find(7);if(vegeta>=0)party[vegeta].SlotFlags=128;}
        var mask=0;var bits=new[]{1,2,4,8,32,16,64,128};for(var id=0;id<8;id++)if(Find(id)>=0)mask|=bits[id];return mask;
    }
    public static void Advance(PcEndingState e)
    {
        e.FirstCredits?.Remember(e);
        e.Counter++;
        if(e.Counter>=128&&((e.Mask&128)==0||e.Counter<0x1F40))
        {
            var distance=e.Counter<0x1F40?112-e.HeroX:e.HeroX-112;
            if(e.Counter<0x1F40&&e.HeroX<112||e.Counter>=0x1F40&&e.HeroX<256)e.HeroX+=((Math.Max(0,distance)>>2)+1+(e.Counter&3))>>2;
        }
        if(e.Counter>=512&&e.Counter<3072){var phase=e.Counter&511;if(phase==0)e.PortraitX=0;else if(e.PortraitX<256&&(e.FirstCredits is null||phase>=112||e.PortraitX!=128)){var distance=phase<112?128-e.PortraitX:e.PortraitX-128;e.PortraitX+=((Math.Max(0,distance)>>2)+1+(e.Counter&3))>>2;}}
        if((e.Mask&128)==0||e.Counter<0x1F40){e.NearX+=2;e.FarX++;if(e.Counter>=0x1F00&&(e.FirstCredits is null||e.FirstCredits.Version<2||(e.Mask&128)==0)){e.NearX++;e.FarX++;}}
        else if(e.Counter is >=0x1F80 and <0x1FE0&&(e.Counter&1)==0){e.NearX++;e.FarX++;e.FrameX++;}
    }
}
public sealed partial class PcSession
{
    public PcEndingState? ActiveEnding=>State.Story?.FinalFrieza?.Ending??State.Story?.ThirdFrieza?.Ending;
    private bool EndingNeedsTicks=>State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.EarlySurrogateVictory,Ending:null}||State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.EndingRequest,Ending:null}||ActiveEnding is{Phase:PcEndingPhase.FirstCredits or PcEndingPhase.EndReveal or PcEndingPhase.SecondEndingRequest or PcEndingPhase.SecondCredits};
    private void TickEnding()
    {
        State.Ticks++;
        if(ActiveEnding is null)
        {
            var records=State.Party.Select(p=>p.ToRecord(Data)).ToArray();var mask=PcEndingRules.Initialize(records);
            for(var i=0;i<records.Length;i++)State.Party[i].BodyFlags=records[i].SlotFlags;
            if(State.Story!.FinalFrieza is{} final)final.Ending=new(){Mask=mask,FirstCredits=Data.Ending.FirstCredits is null?null:new(){Version=Data.Ending.FirstCredits.Version}};else State.Story.ThirdFrieza!.Ending=new(){Mask=mask,FirstCredits=Data.Ending.FirstCredits is null?null:new(){Version=Data.Ending.FirstCredits.Version}};State.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekEnding};return;
        }
        var e=ActiveEnding!;
        if(e.Phase==PcEndingPhase.EndReveal){if(++e.Counter==PcEndingRules.RevealTicks)e.Phase=PcEndingPhase.EndCard;return;}
        if(e.Phase is PcEndingPhase.SecondEndingRequest or PcEndingPhase.SecondCredits){TickSecondEnding(e);return;}
        PcEndingRules.Advance(e);
        if((e.Mask&128)==0&&e.Counter==PcEndingRules.NormalEnd){e.Phase=PcEndingPhase.EndReveal;e.Counter=0;State.StoryFlags.Add("campaign:first-ending");return;}
        if((e.Mask&128)!=0&&e.Counter==PcEndingRules.OptionalEnd)
        {
            // 00:96A5 calls03:CF8C: store current records before physically
            // removing ready roster7. Other fighters retain HP/Ki/status/XP.
            StoreActiveParty();var index=State.Party.FindIndex(p=>p.ToRecord(Data).SlotFlags>=192&&(p.RosterIdentity??p.Curve)==7);
            if(index<0)throw new InvalidOperationException("Optional ending lost its ready Vegeta.");
            State.Party.RemoveAt(index);e.Phase=PcEndingPhase.OptionalBattle;State.Story!.Scene=null;BeginBattleCore(111);
        }
    }
    private void CompleteOptionalVegetaVictory()
    {
        var e=ActiveEnding!;var b=State.Battle!;
        if(e.Phase!=PcEndingPhase.OptionalBattle||b.Encounter!=111||!EnemyHasIdentity(b.Enemies.Single(),75)||!EnemyDefeated(b.Enemies.Single()))throw new InvalidOperationException("No optional Vegeta victory.");
        RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        e.OptionalOpponent=CloneFighter(b.Enemies.Single());State.Battle=null;State.Phase=PcPhase.Field;e.Phase=PcEndingPhase.SecondEndingRequest;State.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekEnding};
        // Actor75 rewards0. The original skips item/XP scan, requests scene12.
        // Its next native tick owns the second ending without replaying combat.
    }
    private static void ValidateEnding(PcSave s,PcGameData data)
    {
        var early=s.Story!.ThirdFrieza;var final=s.Story.FinalFrieza;var e=early?.Ending??final?.Ending??throw new InvalidDataException("Missing native ending.");
        if(early is not null)ValidateEarlyEndingOrigin(s,early);
        else
        {
            if(final is null||s.LateFriezaField is null||final.Phase!=PcFinalFriezaPhase.EndingRequest||!final.Rewarded||!EnemyHasIdentity(final.Opponent,56)||!EnemyDefeated(final.Opponent)||s.X!=final.OriginX||s.Y!=final.OriginY)throw new InvalidDataException("Invalid final ending origin.");
            if(final.InitialPartyCount!=s.LateFriezaField.ReadyOrder.Length+1)throw new InvalidDataException("Invalid retained ending battle origin.");
            ValidateFinalGokuFormHistory(s,final,checkLevel:false);
        }
        if(e.FirstCredits is{} first&&(data.Ending.FirstCredits is null||first.Version is not(1 or 2)||first.Version>data.Ending.FirstCredits.Version||first.HeroX is<0 or>270||first.PortraitX is<0 or>270||first.NearX is<0 or>17000||first.FarX is<0 or>9000||first.FrameX is<0 or>48))throw new InvalidDataException("Invalid native first-credit drawing checkpoint.");
        if(!Enum.IsDefined(e.Phase)||e.Mask is <0 or >255||s.Map!=24||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null)throw new InvalidDataException("Invalid native ending owner.");
        var owner=early is null?nameof(PcStoryState.FinalFrieza):nameof(PcStoryState.ThirdFrieza);
        if(s.Story.RemainingTicks!=0||typeof(PcStoryState).GetProperties().Any(p=>p.Name!=owner&&p.Name is not(nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting native ending owner.");
        var battle=e.Phase==PcEndingPhase.OptionalBattle;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:111,Round:>=1} b||b.Enemies.Count!=1||!EnemyHasIdentity(b.Enemies[0],75)||s.Story.Scene is not null):s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekEnding,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid ending battle/scene phase.");
        if(s.Dialogue is not null||e.HeroX is <0 or >270||e.PortraitX is <0 or >270||e.NearX is <0 or >17000||e.FarX is <0 or >9000||e.FrameX is <0 or >48)throw new InvalidDataException("Invalid ending movement/message.");
        if(e.Second is{} second)
        {
            if(second.StarX is null||second.StarY is null||second.StarX.Length!=(second.Counter<0x3F0?0:16)||second.StarY.Length!=second.StarX.Length)throw new InvalidDataException("Invalid second-ending stars.");
            second.Native?.Validate(second,data.Ending.Second.Native);
            // The departure sway reaches 110 on the even counters while it is active.
            var maxScrollY = (second.Counter is >= 0x290 and < 0x2C0) && (second.Counter & 1) == 0 ? 110 : 109;
            if(e.Phase is not(PcEndingPhase.SecondCredits or PcEndingPhase.EndReveal or PcEndingPhase.EndCard)||second.Counter is <128 or >PcSecondEndingRules.End||second.ShipPose is <0 or >8||(second.ShipPose&1)!=0||second.ShipY is <-4 or >98||second.ScrollX < -1536||second.ScrollX > (second.Native is null?0:4)||second.ScrollY < -28||second.ScrollY > maxScrollY||(e.Phase==PcEndingPhase.SecondCredits?second.Counter>=PcSecondEndingRules.End:second.Counter!=PcSecondEndingRules.End))throw new InvalidDataException("Invalid second-ending choreography.");
        }
        else if(e.Phase==PcEndingPhase.SecondCredits)throw new InvalidDataException("Missing second-ending choreography.");
        var optional=(e.Mask&128)!=0;
        if(e.Phase==PcEndingPhase.FirstCredits?e.Counter<0||e.Counter>=(optional?PcEndingRules.OptionalEnd:PcEndingRules.NormalEnd):e.Phase==PcEndingPhase.EndReveal?optional!=(e.Second is not null)||e.Counter is <0 or >=PcEndingRules.RevealTicks:e.Phase==PcEndingPhase.EndCard?optional!=(e.Second is not null)||e.Counter!=PcEndingRules.RevealTicks:!optional||e.Counter!=PcEndingRules.OptionalEnd)throw new InvalidDataException("Invalid ending timer/branch.");
        if(e.Phase is PcEndingPhase.SecondEndingRequest or PcEndingPhase.SecondCredits||e.Second is not null?e.OptionalOpponent is not{Curve:null}||!EnemyHasIdentity(e.OptionalOpponent,75)||!EnemyDefeated(e.OptionalOpponent):e.OptionalOpponent is not null)throw new InvalidDataException("Invalid retained optional ending victory.");
    }
}
