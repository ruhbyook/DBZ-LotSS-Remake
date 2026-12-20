namespace DbzLotss.RemakeRuntime;

public static class PcNamekJourneyRenderer
{
    public static byte[] Render(PcSession game)
    {
        var scene=game.State.Story!.Scene!;var assets=game.Data.NamekJourney;var field=scene.Kind==PcEarlySceneKind.NamekFieldEntry;
        var result=field?PcFieldRenderer.Render(game):Array.Empty<byte>();
        for(var i=3;i<result.Length;i+=4)result[i]=255;
        void Sprite(string id,int x,int y)
        {
            var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {var dx=x-image.OriginX+xx;var dy=y-image.OriginY+yy;if((uint)dx>=256||(uint)dy>=224)continue;var p=(yy*image.Width+xx)*4;if(pixels[p+3]!=0)pixels.AsSpan(p,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        if(field)
        {foreach(var a in scene.Actors)Sprite(assets.CapsuleImage,a.X-(game.State.X-128),a.Y-(game.State.Y-120));return result;}
        var d=game.State.Story.Namek!.Motion!;var arrival=scene.Kind==PcEarlySceneKind.NamekShipArrival;
        result=RenderFlight(game,d,arrival?assets.ArrivalImage:assets.DepartureImage,arrival);
        if(scene.ExitFadeTicks>0){var brightness=game.Data.VegetaDeparture.FadeOut[scene.ExitFadeTicks-1];for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        return result;
    }
    // Both journeys share background scrolling. Colour-zero ground cells
    // reveal the sky backdrop; the far star plane precedes the near star plane.
    internal static byte[] RenderFlight(PcSession game,PcShipMotionState d,string ground,bool arrival=false,byte[]? shipPixels=null,byte[]? viewportPixels=null,string? spaceNear=null,string? spaceFar=null)
    {
        var result=new byte[256*224*4];var a=game.Data.NamekJourney;var space=game.Data.EarlyStory.SpaceImage;
        var onGround=arrival?d.Landed:d.Stage<4;
        var sky=onGround?game.Content.Pixels(ground):null;
        for(var i=0;i<result.Length;i+=4)
        {
            if(sky is not null)sky.AsSpan(0,3).CopyTo(result.AsSpan(i,3));
            result[i+3]=255;
        }
        var depths=viewportPixels is null?null:new byte[256*224];
        void Layer(string id,int scrollX,int scrollY)
        {
            var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {
                var p=(((y+1+scrollY)%image.Height)*image.Width+(x+scrollX)%image.Width)*4;
                if(pixels[p+3]!=0&&(id!=space||pixels[p]!=0||pixels[p+1]!=0||pixels[p+2]!=0))
                {
                    var at=y*256+x;
                    if(depths is not null&&image.Priority is{} priority)
                    {if(priority[p/4]<depths[at])continue;depths[at]=priority[p/4];}
                    pixels.AsSpan(p,4).CopyTo(result.AsSpan(at*4,4));
                }
            }
        }
        if(onGround)
        {
            if(arrival)Layer(spaceNear??a.SpaceNearImage??space,d.NearX,d.NearY);
            Layer(ground,d.FarX,d.FarY);
        }
        else
        {
            Layer(spaceFar??a.SpaceFarImage??space,d.FarX,d.FarY);
            Layer(spaceNear??a.SpaceNearImage??space,d.NearX,d.NearY);
        }
        // Goku's cinematic uses the source BG3 frame and dark surround. Apply
        // its resolved window mask to the backgrounds before the OBJ layer.
        if(viewportPixels is not null)
        {
            if(viewportPixels.Length!=result.Length)throw new InvalidDataException("Invalid ship viewport.");
            for(var i=0;i<result.Length;i+=4)if(viewportPixels[i+3]!=0)viewportPixels.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
        }
        var objects=shipPixels??RenderShip(game,d);
        for(var i=0;i<objects.Length;i+=4)if(objects[i+3]!=0)objects.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
        return result;
    }

    public static byte[] RenderShip(PcSession game)=>RenderShip(game,game.State.Story!.Namek!.Motion!);
    internal static byte[] RenderShip(PcSession game,PcShipMotionState d)
    {
        var result=new byte[256*224*4];var a=game.Data.NamekJourney;
        void Sprite(string id,int x,int y)
        {
            var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {var dx=x-image.OriginX+xx;var dy=y-image.OriginY+yy;if((uint)dx>=256||(uint)dy>=224)continue;var p=(yy*image.Width+xx)*4;if(pixels[p+3]!=0)pixels.AsSpan(p,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        // 04:BA9C emits OBJ3A at its fixed anchor, then OBJ0 (the shadow)
        // at108-FarY. Earlier source objects retain foreground priority.
        if(d.Window>=24&&a.ShadowImage is{} shadow)Sprite(shadow,0,108-unchecked((short)d.FarY));
        Sprite(a.ShipImage,132,100);return result;
    }

}
