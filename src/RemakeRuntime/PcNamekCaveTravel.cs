namespace DbzLotss.RemakeRuntime;
public static class PcNamekCaveTravel
{
    public static bool IsMap(int map)=>map is 8 or 11 or 12 or 13 or 14 or 15 or 19 or >=25 and <=47;
    public static bool Hits(PcWarp warp,int x,int y)
    {
        var flags=warp.Direction;
        // EC99..ECB3 branch into the shared Y-window atECC7.
        // C0 admits playerX>threshold;80 admits playerX<=threshold.
        if((flags&128)!=0)return ((flags&64)!=0?x>warp.X:x<=warp.X)&&unchecked((ushort)(warp.Y-y+8))<16;
        if(flags!=0)return (flags&16)==0?y<=warp.Y&&unchecked((ushort)(warp.X-x+16))<32:warp.Y<y&&unchecked((ushort)(warp.X-x+16))<32;
        return unchecked((ushort)(warp.X-x+8))<16&&unchecked((ushort)(warp.Y-y+8))<16;
    }
}
public sealed partial class PcSession
{
    private int NamekDestinationMap(int map)=>map==12&&QuestFlag(159)?26:map==13&&QuestFlag(158)?27:map==15&&QuestFlag(157)?8:map;
    private void FinishNamekCaveTravel(int previous)
    {
        if(!PcNamekCaveTravel.IsMap(previous))return;
        State.Facing=0;
        // World reconstruction clears the native recent-room scratch.
        // Cave/room travel preserves it;earned quest flags are retained.
        if(State.Map==11){State.CaveProgress=new();State.NamekField=null;TryPostGuruReturn();}
    }
}
