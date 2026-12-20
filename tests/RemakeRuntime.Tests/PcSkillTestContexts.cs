using DbzLotss.RemakeRuntime;
internal static class PcSkillTestContexts
{
    internal static PcSkillTrack[] SourceTracks(PcSkillAnimationData bank)=>bank.Tracks.Any(t=>t.Scene==0&&t.Context!=0)?bank.Tracks.Where(t=>t.Scene==0&&t.Context!=0).ToArray():bank.Tracks.Where(t=>t.Scene==0).ToArray();
    internal static int Recipient(PcSkillTrack t)=>t.Context==0?(t.Enemy?0:21):(t.Context&2)!=0?0:21;
    internal static int Favorite(PcSkillTrack t)=>(t.Context&4)!=0?6:0;
    internal static bool Matches(PcBattleArtwork art,PcSkillTrack t,int recipient)=>t.Context==0||PcSkillAnimationData.ContextFor(art,recipient,Favorite(t))==t.Context;
}
