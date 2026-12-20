namespace DbzLotss.RemakeRuntime;

public static class PcTransformationRenderer
{
    public static byte[] Render(PcSession session)
    {
        if(session.DendeDeathActive)return session.RenderDendeDeath();
        var scene=session.ActiveTransformation??throw new InvalidOperationException("No transformation is playing.");
        if(scene.FullFrame is{} full)
        {
            if(scene.From==55)
            {
                var film=session.Data.Transformations!.FinalFormFilm!;
                return full==0?PcFinalFormPresentation.LastThreat(session):scene.Healer?film.Healer!.Pictures[film.Healer.Frames[full]].ToArray():film.Pictures[film.Frames[full]].ToArray();
            }
            var art=session.Data.FirstFrieza.TransformationFilm!;
            return art.Pictures[art.Frames[full]].ToArray();
        }
        var arena=RenderArena(session.Content,session.Data.BattleArtwork!.Skills!.Clips[scene.Clip],scene.Frame,includeTerrain:false);
        var result=new byte[256*224*4];for(var i=3;i<result.Length;i+=4)result[i]=255;
        arena.CopyTo(result,256*PcBattleRenderer.FirstRow*4);return result;
    }
    public static byte[] RenderArena(PcContent content,PcSkillClip clip,int frame,int arena=0,bool includeTerrain=true)
    {
        if((uint)frame>=clip.Motion.Frames.Length)throw new ArgumentOutOfRangeException(nameof(frame));
        var f=clip.Motion.Frames[frame];var v=clip.Visuals.Frames[frame];var e=clip.Effects[frame];
        var result=new byte[256*128*4];var terrainDepth=new byte[256*128];var sprites=new byte[result.Length];var spriteDepth=new byte[256*128];
        if(includeTerrain)PcBattleRenderer.RenderBackdrop(content,arena,f with{Layers=v.TerrainMask},result,terrainDepth);
        if(v.Fills[0] is{} fill)for(var at=0;at<result.Length;at+=4){result[at]=fill.R;result[at+1]=fill.G;result[at+2]=fill.B;result[at+3]=255;}
        // Resolved clips include every source actor, auxiliary sprite and shadow.
        PcBattleRenderer.RenderEffects(content,e.Back,sprites,spriteDepth);PcBattleRenderer.RenderEffects(content,e.Front,sprites,spriteDepth);
        for(var at=0;at<terrainDepth.Length;at++)if(sprites[at*4+3]!=0&&spriteDepth[at]>terrainDepth[at]){sprites.AsSpan(at*4,4).CopyTo(result.AsSpan(at*4,4));terrainDepth[at]=spriteDepth[at];}
        if(v.Overlays[0] is{} image)PcBattleRenderer.RenderImpact(content,image,result,terrainDepth);
        return result;
    }
}
