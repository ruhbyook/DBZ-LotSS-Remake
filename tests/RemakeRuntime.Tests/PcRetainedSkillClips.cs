using DbzLotss.RemakeRuntime;
internal static class PcRetainedSkillClips
{
    // Format53 stores one existing caster-specific style instead of N identical
    // copies. Geometry, effects, sound cues, visibility and selected pixels stay exact.
    internal static bool Matches(PcSkillClip a,PcSkillClip b)
    {
        if(!a.Motion.Frames.SequenceEqual(b.Motion.Frames)||!a.Motion.Cues.SequenceEqual(b.Motion.Cues)||a.Effects.Length!=b.Effects.Length||a.Visuals.Frames.Length!=b.Visuals.Frames.Length)return false;
        for(var i=0;i<a.Effects.Length;i++)
        {
            var x=a.Effects[i];var y=b.Effects[i];
            if(x.Shadows!=y.Shadows||!x.Front.SequenceEqual(y.Front)||!x.Back.SequenceEqual(y.Back))return false;
        }
        bool Uniform(PcVisualFrame f)=>f.Overlays.Length>0&&f.Fills.Length>0&&f.Overlays.All(id=>id==f.Overlays[0])&&f.Fills.All(fill=>fill==f.Fills[0]);
        for(var i=0;i<a.Visuals.Frames.Length;i++)
        {
            var x=a.Visuals.Frames[i];var y=b.Visuals.Frames[i];
            if(!Uniform(x)||!Uniform(y)||x.Overlays[0]!=y.Overlays[0]||x.Fills[0]!=y.Fills[0]||x.LeftColumns!=y.LeftColumns||x.RightColumns!=y.RightColumns||x.LeftGuarded!=y.LeftGuarded||x.RightGuarded!=y.RightGuarded||x.TerrainMask!=y.TerrainMask)return false;
        }
        return true;
    }
}
