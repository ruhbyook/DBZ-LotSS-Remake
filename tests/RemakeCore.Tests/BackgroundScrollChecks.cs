using DbzLotss.RemakeCore.Content.Effects;

internal static class BackgroundScrollChecks
{
    public static int Run()
    {
        var checks=0;
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks++;}
        void Reject(Action action){try{action();}catch(ArgumentException){checks++;return;}throw new InvalidOperationException("Invalid background keyframe accepted");}
        var vram=new byte[65536];var palette=new byte[512];
        for(var y=0;y<8;y++){vram[y*2]=255;vram[16+y*2+1]=255;}
        for(var y=0;y<32;y++)for(var x=0;x<32;x++)vram[0x4000+(y*32+x)*2]=(byte)((x+y)&1);
        palette[65*2]=31;palette[66*2]=224;palette[66*2+1]=3;
        var video=new EffectVideoMemory(vram,palette,new byte[544]);
        var original=video.Vram.ToArray();
        var frame=new EffectMode0Frame(Enumerable.Range(0,4).Select(_=>new EffectMode0Layer(0x20,0)).ToArray(),MainScreen:4,OpaqueBackdrop:true);
        var a=42*256+5;var b=43*256+17;var c=45*256+30;
        var animated=frame with{Scrolls=[new(a,2,8,0),new(b,2,16,0),new(b,2,8,8),new(c,2,0,0)]};
        var pixels=EffectMode0Renderer.Render(video,animated);
        for(var y=0;y<224;y++)for(var x=0;x<256;x++){
            var at=y*256+x;var dx=at>=a&&at<c?8:0;var dy=at>=b&&at<c?8:0;
            var green=(((x+dx)/8+(y+1+dy)/8)&1)!=0;var p=at*4;
            if(pixels[p]!=(green?0:255)||pixels[p+1]!=(green?255:0)||pixels[p+2]!=0||pixels[p+3]!=255)
                throw new InvalidOperationException("Resolved background offset crossed the wrong pixel boundary");
        }
        checks++;
        var arena=EffectMode0Renderer.RenderArena(video,animated);
        Check(arena.AsSpan(0,127*256*4).SequenceEqual(pixels.AsSpan(40*256*4,127*256*4)),"Keyframe arena crop differs");
        Check(arena.AsSpan(127*256*4).ToArray().All(x=>x==0),"Keyframe crop filled transparent padding");
        Check(EffectMode0Renderer.Render(video,frame).SequenceEqual(EffectMode0Renderer.Render(video,frame with{Scrolls=[]})),"Empty keyframes changed legacy pixels");
        Check(video.Vram.Span.SequenceEqual(original)&&frame.Backgrounds[2].ScrollX==0,"Drawing keyframes mutated the source snapshot");
        var raster=new EffectBattleRaster(pixels,animated);
        Check(raster.TryArena(frame) is null,"A crop accepted a different keyframe schedule");
        Check(raster.TryArena(animated)!.SequenceEqual(arena),"Equivalent keyframes lost their exact crop");
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=[new(-1,2,0,0)]}));
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=[new(224*256,2,0,0)]}));
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=[new(0,4,0,0)]}));
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=[new(1,2,0,0),new(0,2,0,0)]}));
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=[null!]}));
        Reject(()=>EffectMode0Renderer.Render(video,frame with{Scrolls=Enumerable.Repeat(new EffectBackgroundScroll(0,2,0,0),1025).ToArray()}));
        return checks;
    }
}
