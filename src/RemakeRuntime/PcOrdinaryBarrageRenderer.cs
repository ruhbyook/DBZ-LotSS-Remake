namespace DbzLotss.RemakeRuntime;

// Preserve the already qualified public API while resolved normal-body
// skill owners share the same component compositor.
public static class PcOrdinaryBarrageRenderer
{
    public static byte[] Render(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,bool includeTerrain=true)
        =>PcResolvedSkillRenderer.Render(content,clip,frame,player,enemy,arena,includeTerrain);
}
