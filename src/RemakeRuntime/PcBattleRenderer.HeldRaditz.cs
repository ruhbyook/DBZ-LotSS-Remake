namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleRenderer
{
    // A hold-damage receipt is not a new physical face-off. Retain the
    // complete source OAM pose reached by Goku's already-finished grab.
    internal static (int Clip,int Frame)? HeldRaditzFrame(PcSession game)
    {
        var b=game.State.Battle;
        if(b?.Encounter!=5 || b.Presentation is not{} p ||
           (uint)p.Event>=b.Events.Count || b.Events[p.Event].Kind!=PcBattleEventKind.HoldDamage ||
           game.Data.BattleArtwork is not{Skills:{} skills} art)return null;
        var map=game.State.RoomDoor is{} door?game.Data.Rooms.Single(r=>r.Door==door).ExteriorMap:game.State.Map;
        var clip=skills.Find(0,60,false,game.State.Flying,art.MapFlags[map],4,scene:1);
        return clip is{} index ? (index,skills.Clips[index].Motion.Frames.Length-1) : null;
    }
}
