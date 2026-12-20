namespace DbzLotss.RemakeRuntime;

// A resolved component binder. No game mutation, source commands or source
// memory are available here. Bodies and live terrain remain native assets.
public static class PcResolvedSkillRenderer
{
    public static byte[] Render(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,bool includeTerrain=true)
        =>Render(content,clip,frame,player,enemy,arena,includeTerrain,0,0,0);

    public static byte[] Render(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,bool includeTerrain,byte playerPalettePulse,byte enemyPalettePulse,int initialPalettePhase)
        =>Render(content,clip,frame,player,enemy,arena,includeTerrain,playerPalettePulse,enemyPalettePulse,initialPalettePhase,null);

    public static byte[] Render(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,bool includeTerrain,byte playerPalettePulse,byte enemyPalettePulse,int initialPalettePhase,PcSkillPaletteView? palette)
        =>RenderRows(content,clip,frame,player,enemy,arena,includeTerrain,playerPalettePulse,enemyPalettePulse,initialPalettePhase,palette,40,128,null);

    internal static byte[] RenderUpper(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,byte playerPalettePulse,byte enemyPalettePulse,int initialPalettePhase,PcSkillPaletteView palette,PcSyougekihaUpperLayer layer)
        =>RenderRows(content,clip,frame,player,enemy,arena,true,playerPalettePulse,enemyPalettePulse,initialPalettePhase,palette,0,40,layer);

    private static byte[] RenderRows(PcContent content,PcSkillClip clip,int frame,int player,int enemy,int arena,bool includeTerrain,byte playerPalettePulse,byte enemyPalettePulse,int initialPalettePhase,PcSkillPaletteView? palette,int firstRow,int height,PcSyougekihaUpperLayer? upper)
    {
        if(playerPalettePulse>3||enemyPalettePulse>3)throw new ArgumentOutOfRangeException(nameof(playerPalettePulse));
        var bright=PcActorPalettePulse.IsBright(initialPalettePhase,frame);
        if((uint)frame>=clip.Motion.Frames.Length||(uint)player>=106||(uint)enemy>=106)throw new ArgumentOutOfRangeException(nameof(frame));
        var art=content.Data.BattleArtwork!;var motion=palette?.Motion??clip.Motion.Frames[frame];var effects=clip.Effects[frame];var visual=clip.Visuals.Frames[frame];
        var body=palette?.Frame.Body;
        var leftColumns=body is null?visual.LeftColumns:body.LeftColumns;
        var rightColumns=body is null?visual.RightColumns:body.RightColumns;
        var shadows=body is null?effects.Shadows:body.Shadows;
        var background=palette?.Frame.Background;
        var fill=palette is null?visual.Fills[0]:background!.Fill;
        var overlay=palette is null?visual.Overlays[0]:background!.Image;
        var front=palette is null?effects.Front:palette.Frame.Front;
        var back=palette is null?effects.Back:palette.Frame.Back;
        var width=PcBattleRenderer.Width;
        var result=new byte[width*height*4];var terrainDepth=new byte[width*height];var sprites=new byte[result.Length];var spriteDepth=new byte[terrainDepth.Length];
        // Source palette0 belongs below terrain; Fills in old complete scenes
        // retain their original post-terrain semantics in the old renderer.
        PcBattleRenderer.RenderBackdropRows(content,arena,motion with{Layers=includeTerrain?visual.TerrainMask:0},result,firstRow,terrainDepth,fill);
        if(shadows is not null)PcBattleRenderer.RenderShadowsRows(content,motion,shadows,player,enemy,sprites,spriteDepth,firstRow);
        PcBattleRenderer.RenderEffectsRows(content,back,sprites,spriteDepth,palette,firstRow);
        Project(enemy,motion.RightX,motion.RightY,motion.RightPose,motion.RightFlags,rightColumns,enemyPalettePulse);
        Project(player,motion.LeftX,motion.LeftY,motion.LeftPose,motion.LeftFlags,leftColumns,playerPalettePulse);
        PcBattleRenderer.RenderEffectsRows(content,front,sprites,spriteDepth,palette,firstRow);
        for(var at=0;at<terrainDepth.Length;at++)if(sprites[at*4+3]!=0&&spriteDepth[at]>terrainDepth[at]){sprites.AsSpan(at*4,4).CopyTo(result.AsSpan(at*4,4));terrainDepth[at]=spriteDepth[at];}
        if(upper is not null)
        {
            for(var at=0;at<terrainDepth.Length;at++)
                if(upper.Depth[at]>terrainDepth[at])palette!.CopyColor(upper.Indices[at],result.AsSpan(at*4,4));
        }
        else if(overlay is not null)PcBattleRenderer.RenderImpact(content,overlay,result,terrainDepth,palette);
        if(firstRow==40)result.AsSpan((height-1)*width*4,width*4).Clear();return result;

        void Project(int identity,int x,int y,int pose,int flags,int columns,byte palettePulse)
        {
            if(columns==0)return;var mirror=(flags&64)!=0;var flip=(flags&128)!=0;var delta=art.Poses!.Offset(identity,pose,mirror);x=(x+delta.X)&65535;y=(y+delta.Y)&65535;
            if(!(x>=56&&x<200&&y<192)){x=(x-motion.CameraX)&65535;y=(y-motion.CameraY)&65535;}if(x>=32768)x-=65536;if(y>=32768)y-=65536;
            // Missing normal-body poses are a qualification failure. Do not
            // silently substitute the first image as the old fallback does.
            var image=content.Image($"actors/{identity}/{pose}");var pixels=content.Pixels(image.Id);var origin=mirror?image.OriginX-image.Width:-image.OriginX;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                var source=((flip?image.Height-1-yy:yy)*image.Width+(mirror?image.Width-1-xx:xx))*4;if(pixels[source+3]==0)continue;
                if(image.Columns is{} groups&&(columns&(1<<groups[source/4]))==0)continue;var priority=(byte)(3+(((image.Priority?[source/4]??9)/3-1)^((flags>>4)&3))*3);
                var dx=x+origin+xx;var dy=y+(flip?image.OriginY-image.Height:-image.OriginY)+yy-firstRow;if((uint)dx>=width||(uint)dy>=height)continue;
                var at=dy*width+dx;PcActorPalettePulse.CopyPixel(pixels.AsSpan(source,4),sprites.AsSpan(at*4,4),palettePulse,bright);spriteDepth[at]=priority;
            }
        }
    }
}
