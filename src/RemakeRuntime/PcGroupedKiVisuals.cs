using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

// Additive Scene18 owner. No clip alias is implied by this context: Find must
// identify an independently qualified track for every complete key.
public static class PcGroupedKiContext
{
    public const int Scene=18;
    public static int Phase(int context)=>context&3;
    public static int Modifier(int context)=>(context>>2)&1;
    public static int Formation(int context)=>(context>>3)&7;
    public static int Count(int context)=>(context>>6)&7;
    public static bool SuperFavorite(int context)=>(context&512)!=0;
    public static int Create(int ordinal,int modifier,int formation,int count,int favorite)
    {
        if(ordinal<0||ordinal>=count||modifier is <0 or >1||formation is <0 or >4||count is <2 or >5)throw new ArgumentException("Invalid source grouped Ki contact.");
        return(ordinal==0?1:2)|(modifier<<2)|(formation<<3)|(count<<6)|(favorite==6?512:0);
    }
    public static bool Valid(int actor,int? recipient,bool enemy,bool air,int flags,int action,int result,int context)
        =>actor==10&&recipient==6&&!enemy&&!air&&flags==0&&action==18&&result is >=0 and <=4&&context>=0&&(context&~1023)==0&&
          Count(context)==5&&!SuperFavorite(context)&&Modifier(context)==(result==0?1:0)&&
          (Phase(context)==1&&Formation(context)==0||Phase(context)==2&&Formation(context) is >=1 and <=4);
    public static (int Frames,PcMotionCue[] Cues) Profile(int phase,int result)
    {
        var first=phase==1;var offset=first?311:0;
        var prefix=first?new PcMotionCue[]{new(45,46),new(106,174),new(106,49),new(166,177),new(190,21)}:[];
        var (frames,suffix)=result switch
        {
            0=>(199,new PcMotionCue[]{new(4,18),new(134,4),new(149,146)}),
            1=>(159,new PcMotionCue[]{new(4,18),new(122,146),new(138,20)}),
            2 or 4=>(342,new PcMotionCue[]{new(4,18),new(122,146),new(134,146),new(134,30)}),
            3=>(185,new PcMotionCue[]{new(4,18),new(134,6),new(149,146)}),
            _=>throw new ArgumentException("Unqualified source grouped Ki result.")
        };
        if(phase is not(1 or 2))throw new ArgumentException("Unqualified source group phase.");
        return(frames+offset,prefix.Concat(suffix.Select(q=>new PcMotionCue(q.Frame+offset,q.Command))).ToArray());
    }
    public static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;var tracks=bank.Tracks.Where(t=>t.Scene==Scene).ToArray();if(tracks.Length==0)return;
        if(data.BattleArtwork.MapFlags[5]!=0||tracks.Length!=25||tracks.Any(t=>!Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context)))throw new InvalidDataException("Invalid/partial source grouped Ki animation family.");
        foreach(var formation in Enumerable.Range(0,5))foreach(var result in Enumerable.Range(0,5))
        {
            var context=Create(formation,result==0?1:0,formation,5,1);var matches=tracks.Where(t=>t.Context==context&&t.Result==result).ToArray();if(matches.Length!=1)throw new InvalidDataException("Missing/duplicate source grouped Ki recipient/result.");
            var clip=bank.Clips[matches[0].Clip];var profile=Profile(Phase(context),result);
            if(clip.Motion.Frames.Length!=profile.Frames||!clip.Motion.Cues.SequenceEqual(profile.Cues)||clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.TerrainMask!=0||f.Overlays.Length!=1||f.Fills is not[{ }]))throw new InvalidDataException("Grouped Ki must own exact complete source arena, clock and cues.");
        }
    }

    // Predicate only: header/caption timing stays with its existing owner until
    // the source selection gate is qualified. This never starts another cast.
    internal static bool HeaderHasQualifiedContacts(PcBattleState battle,int index)
    {
        if((uint)index>=battle.Events.Count||battle.Events[index] is not{Kind:PcBattleEventKind.GroupAttack,EnemyActor:false,Action:18} header||
            index+1>=battle.Events.Count||battle.Events[index+1] is not{Kind:PcBattleEventKind.Damage,EnemyActor:false,Action:18} first||first.Actor!=header.Actor||first.Target!=header.Target||
            battle.SkillVisuals?.TryGetValue(index+1,out var visual)!=true||visual.Scene!=Scene||Phase(visual.Context)!=1)return false;
        var contacts=0;
        for(var at=index+1;at<battle.Events.Count;at++)
        {
            var e=battle.Events[at];if(e.Actor!=header.Actor||e.EnemyActor||e.Action!=18||e.Kind!=PcBattleEventKind.Damage)break;
            if(battle.SkillVisuals.TryGetValue(at,out var next)!=true||next.Scene!=Scene||Count(next.Context)!=Count(visual.Context)||Phase(next.Context)!=(contacts==0?1:2))return false;
            contacts++;
        }
        return contacts>0&&contacts<=Count(visual.Context);
    }
}
public sealed partial class PcSession
{
    // Call only after the actual grouped Damage event was appended. Inputs are
    // actual source-domain result/pre-force-hit modifier/contact iteration,
    // not a representative target or a recast on the GroupAttack header.
    private bool RecordGroupedKiVisual(BattleRecord actor,BattleRecord target,BattleResultState result,bool enemy,int sourceModifier,int ordinal,int groupCount,int targetIndex)
    {
        if(enemy||actor.CardId!=10||actor.ActionId!=18||State.Map!=5||State.Flying||State.Battle is not{Encounter:19} battle||groupCount!=5||
            Data.BattleArtwork is not{Skills:{} bank} art||InKingKaiTraining||InGravityTraining||InPiccoloTraining||
            art.MapFlags[5]!=0||Data.Map(5).TerrainAt(State.X,State.Y)!=0||actor.FavoriteCardStyle!=1||target.CardId!=6||
            battle.Enemies.Count!=5||battle.Enemies.Any(p=>p.Id!=6)||!battle.Enemies.Select(p=>p.FormationSlot).Order().SequenceEqual(Enumerable.Range(0,5))||
            (art.LargeActors[actor.CardId]&128)!=0||(art.LargeActors[target.CardId]&128)!=0||
            (uint)targetIndex>=battle.Enemies.Count)return false;
        var index=battle.Events.Count-1;if(index<0||battle.Events[index] is not{Kind:PcBattleEventKind.Damage,EnemyActor:false,Action:18} e||e.Target!=targetIndex)return false;
        var context=PcGroupedKiContext.Create(ordinal,sourceModifier,battle.Enemies[targetIndex].FormationSlot,groupCount,actor.FavoriteCardStyle);
        var kind=result.HitCount==0?0:1+Math.Min(3,result.Rank);var flags=BattleVisualFlags;
        if(!PcGroupedKiContext.Valid(actor.CardId,target.CardId,false,State.Flying,flags,18,kind,context)||bank.Find(actor.CardId,18,false,State.Flying,flags,kind,context,PcGroupedKiContext.Scene,target.CardId) is null)return false;
        (battle.SkillVisuals??=[]).Add(index,new(18,kind,flags,State.Flying,actor.CardId,target.CardId){Scene=PcGroupedKiContext.Scene,Context=context});return true;
    }
    private static void ValidateGroupedKiVisual(PcGameData data,PcSave state,PcBattleState battle,int index,PcBattleEvent e,PcSkillVisual visual)
    {
        if(state.Map!=5||battle.Encounter!=19||e.Kind!=PcBattleEventKind.Damage||e.EnemyActor||e.Action!=18||
            !PcGroupedKiContext.Valid(visual.PlayerIdentity,visual.EnemyIdentity,false,visual.Air,visual.Flags,visual.Action,visual.Result,visual.Context)||
            e.Actor<0||e.Actor>=state.Party.Count||e.Target<0||e.Target>=battle.Enemies.Count||visual.Air!=state.Flying||!MatchesBattleVisualFlags(data,state,visual.Flags)||
            data.Map(5).TerrainAt(state.X,state.Y)!=0||battle.Enemies.Count!=5||battle.Enemies.Any(p=>p.Id!=6)||
            battle.Enemies[e.Target].Id!=visual.EnemyIdentity||battle.Enemies[e.Target].FormationSlot!=PcGroupedKiContext.Formation(visual.Context))
            throw new InvalidDataException("Invalid source grouped Ki contact display.");
        if(battle.Hud is{} hud)
        {
            if((uint)index>=hud.Frames.Count||hud.Frames[index].Party[e.Actor].Id!=10||hud.Frames[index].Enemies[e.Target].Id!=6)throw new InvalidDataException("Grouped Ki differs from its actual historical caster/recipient.");
        }
        else if(state.Party[e.Actor].Id!=10)throw new InvalidDataException("Grouped Ki has no actual Krillin caster.");
        var header=index-1;for(;header>=0&&battle.Events[header].Kind!=PcBattleEventKind.GroupAttack;header--){ }
        if(header<0||battle.Events[header] is not{EnemyActor:false,Action:18} start||start.Actor!=e.Actor)throw new InvalidDataException("Grouped Ki contact has no preceding actual group owner.");
        var contacts=new List<int>();
        for(var at=header+1;at<battle.Events.Count;at++)
        {var next=battle.Events[at];if(next.Actor!=start.Actor||next.EnemyActor||next.Action!=18||next.Kind!=PcBattleEventKind.Damage)break;contacts.Add(at);}
        var ordinal=contacts.IndexOf(index);
        if(ordinal<0||contacts.Count>PcGroupedKiContext.Count(visual.Context)||PcGroupedKiContext.Phase(visual.Context)!=(ordinal==0?1:2)||
            battle.Events[contacts[0]].Target!=start.Target||!contacts.Select(at=>battle.Enemies[battle.Events[at].Target].FormationSlot).SequenceEqual(contacts.Select(at=>battle.Enemies[battle.Events[at].Target].FormationSlot).Order()))
            throw new InvalidDataException("Grouped Ki contact order/count differs from its actual group.");
    }
}

public static class PcGroupedKiAudio
{
    // Offline14357/14358 exact finite bank2 phrases, including their release.
    // Source scene ends are independent of PCM ends; the shared saved motion
    // release owner carries any remainder without delaying the next contact.
    public static int PcmFrames(string key)=>key switch
    {
        "battle-motion-521ADB82CE0ACA2E88A9AF05A302AEF5D42364279F2F3FEA5430289D80B30748"=>278400,
        "battle-motion-6622FD59F0948080F0E83C12F7CC2916B3E5B301E6FA3BAA29C75F9E2DE95DCC"=>324800,
        "battle-motion-AB83E8042126A0DCA5FCB16C56136CEF09D137E07BF6B2BADC8B13815E6B8348"=>357866,
        "battle-motion-71FBABEB8BF7AF24982B2FA10414156623A3C788CCF6ACED2924258BFD000078"=>270933,
        "battle-motion-73BA1F67E2454352F25670417172C26A727ED13CFEE9F6EEDB5EF55978D1AD24"=>144533,
        "battle-motion-861A943CE893E05BDE4F68C650FBE76A0FF13E272DE68E0C23D3D778E4D6C1E2"=>158400,
        "battle-motion-89F363ECAFBD96CBCD3B6ACED69893B56E4E79CBF8BEF2996012D034608CDF89"=>192000,
        "battle-motion-B6831529314170E1114F33E88E891D77E305B06DB35C61B2D395D25A02A59C4F"=>144533,
        _=>throw new InvalidDataException("Unqualified grouped Ki finite sound phrase.")
    };
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Scene==PcGroupedKiContext.Scene).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;var key=PcBattleAudioPlayback.Key(motion);if(!audio.Contains(key))throw new InvalidDataException("Grouped Ki requires its qualified finite sound phrase.");
            var clip=audio.Clip(key);var scene=motion.Frames.Length*PcAudioBank.SampleRate/60;
            if(clip.Frames!=PcmFrames(key)||clip.LoopStart is not null||!clip.Samples.Any(s=>s!=0)||clip.Frames<scene||clip.Frames-scene>=159*PcAudioBank.SampleRate/60)throw new InvalidDataException("Grouped Ki phrase violates its finite source release clock.");
        }
    }
}
