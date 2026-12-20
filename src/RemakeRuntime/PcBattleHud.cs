using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

// Display-only resolved values. No actions, RNG or rewards are replayed by the HUD.
public sealed record PcBattleHudFighter(int Id,int Hp,int MaxHp,int Ki,int MaxKi,long Bp,bool Kaioken,bool Unavailable)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? CardAttack { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? CardDefense { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? CardStyle { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? Favorite { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte? MenuNameIndex { get; init; }
}
public sealed record PcBattleHudFrame(PcBattleHudFighter[] Party,PcBattleHudFighter[] Enemies);
public sealed class PcBattleHud
{
    // Frame zero precedes the first event; frame n follows event n-1.
    public List<PcBattleHudFrame> Frames {get;set;}=[];
}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleHud? Hud {get;set;}
    internal Action? EventRecorded;
    internal void AppendEvent(PcBattleEvent value)
    {
        Events.Add(value);
        if(EventRecorded is{} record)record();
        else Hud=null; // A new reward/support owner must not inherit a round's HUD.
    }
}
public sealed partial class PcSession
{
    public PcBattleHudFrame BattleHud => State.Battle is{Hud:{} hud} b&&b.EventCursor<b.Events.Count
        ?NativeMoonSupportHud(NativeDefenseBoostPresentationHud(NativeBodySwitchPresentationHud(NativeCopyPresentationHud(CopyPresentationHud(MoonPresentationHud(hud.Frames[b.EventCursor])))))):LiveBattleHud();
    private static PcBattleHudFighter HudFighter(PcFighter p)=>new(p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Kaioken is{Active:true},p.Unavailable);
    private PcBattleHudFrame LiveBattleHud()=>new(State.Party.Select(HudFighter).ToArray(),State.Battle?.Enemies.Select(HudFighter).ToArray()??[]);
    private sealed class BattleHudCapture : IDisposable
    {
        private readonly PcSession session;
        private readonly PcBattleState battle;
        private readonly BattleRecord[] players,enemies;
        private readonly bool powersScaled;
        internal BattleHudCapture(PcSession session,PcBattleState battle,BattleRecord[] players,BattleRecord[] enemies,bool powersScaled)
        {
            this.powersScaled=powersScaled;
            this.session=session;this.battle=battle;this.players=players;this.enemies=enemies;
            battle.Hud=new();battle.Hud.Frames.Add(Capture());
            battle.EventRecorded=()=>battle.Hud.Frames.Add(Capture());
        }
        private PcBattleHudFrame Capture()
        {
            long Power(BattleRecord p,int i,bool enemy)
            {
                // Preparation can divide every BP to leave headroom for a favorite
                // card or a passive. Always display the original units in that case.
                if(!powersScaled)return p.BaseBattlePower;
                return (enemy?battle.Enemies[i]:session.State.Party[i]).Bp;
            }
            PcBattleHudFighter Fighter(BattleRecord p,int i,bool enemy)=>new(p.CardId,p.CurrentHp,p.MaxHp,p.CurrentKi,p.MaxKi,Power(p,i,enemy),
                !enemy&&session.State.Party[i].Kaioken is{Active:true},enemy?battle.EscapedSlots.Contains(i):session.State.Party[i].Unavailable)
                { CardAttack=p.CardAttack,CardDefense=p.CardDefense,CardStyle=p.Mode,Favorite=p.FavoriteCardStyle,
                    MenuNameIndex=enemy?null:p.OriginalRosterIndex };
            return new(players.Select((p,i)=>Fighter(p,i,false)).ToArray(),enemies.Select((p,i)=>Fighter(p,i,true)).ToArray());
        }
        // Ki consumption and body cleanup finish after the last emitted contact.
        internal void CompleteTurn(){if(battle.Hud!.Frames.Count>1)battle.Hud.Frames[^1]=Capture();}
        public void Dispose()
        {
            battle.EventRecorded=null;
            if(battle.Events.Count==0)battle.Hud=null;
            else if(session.State.Battle==battle)battle.Hud!.Frames[^1]=session.LiveBattleHud();
        }
    }
    private static void ValidateBattleHud(PcGameData data,PcSave state)
    {
        if(state.Battle is not{Hud:{} hud} b)return;
        if(hud.Frames is null||b.Events.Count==0||b.EventCursor>=b.Events.Count||hud.Frames.Count!=b.Events.Count+1)
            throw new InvalidDataException("Invalid battle HUD event boundaries.");
        foreach(var frame in hud.Frames)
        {
            if(frame?.Party is null||frame.Enemies is null||frame.Party.Length!=state.Party.Count||frame.Enemies.Length!=b.Enemies.Count)
                throw new InvalidDataException("Invalid battle HUD roster.");
            foreach(var p in frame.Party.Concat(frame.Enemies))
                if(p is null||!data.Actors.Any(a=>a.Id==p.Id)||p.Hp is <0 or >65535||p.MaxHp is <0 or >65535||p.Ki is <0 or >65535||p.MaxKi is <0 or >65535||p.Bp is <0 or >999999999||p.CardStyle is >7||p.Favorite is >7||p.CardAttack.HasValue!=p.CardDefense.HasValue||p.CardAttack.HasValue!=p.CardStyle.HasValue)
                    throw new InvalidDataException("Invalid battle HUD fighter.");
        }
        var last=hud.Frames[^1];
        if(!last.Party.SequenceEqual(state.Party.Select(HudFighter))||!last.Enemies.SequenceEqual(b.Enemies.Select(HudFighter)))
            throw new InvalidDataException("Battle HUD final values disagree with the resolved round.");
    }
}
