namespace DbzLotss.RemakeRuntime;
public static class PcDendeRenderer
{
    public static byte[] Render(PcSession s)
    {
        var n=s.State.Story!.Dende!;var d=s.Data.Dende;var clip=d.Clip(s.State);
        byte[] Arrange(int index,byte[] pixels)=>PcPorungaBattleCaptionLayout.Apply(s,clip,index,PcPorungaPanelLayout.Apply(s,clip,index,pixels));
        byte[] MovieFrame(int index)
        {
            var pixels=s.Content.Pixels(clip.Frames[index]);
            if(clip.FooterFrames is not{} footers)return Arrange(index,pixels.ToArray());
            var frame=new byte[256*239*4];pixels.CopyTo(frame);
            d.MovieFooters![footers[index]].CopyTo(frame,256*224*4);
            return Arrange(index,frame);
        }
        if(n.Phase==PcDendePhase.Playback&&clip.Pauses.Any(page=>page.Frame==n.Frame)&&
            d.SettledPages is{} pages&&pages.TryGetValue(clip.Frames[n.Frame],out var complete))return Arrange(n.Frame,complete.ToArray());
        if(n.Phase is PcDendePhase.Playback or PcDendePhase.Gift)return MovieFrame(n.Frame);
        var caption=n.Phase is PcDendePhase.CaptionFadeIn or PcDendePhase.Caption or PcDendePhase.CaptionExit;
        var returning=n.Phase>=PcDendePhase.ReturnFadeIn;var before=n.Phase==PcDendePhase.CaptionFadeOut;
        var map=s.Data.Map(returning?22:before?11:16);var cameraX=returning?1008:before?512:Math.Clamp(s.State.X-128,0,map.Width-256);var cameraY=returning?2360:before?1024:Math.Clamp(s.State.Y-120,0,map.Height-224);
        var result=n.Phase==PcDendePhase.ReturnFadeOut?MovieFrame(clip.Frames.Length-1):caption?new byte[256*239*4]:PcFieldRenderer.RenderMap(s.Content,map,cameraX,cameraY+1,256,239,s.State.Ticks);
        if(n.Phase==PcDendePhase.ReturnFadeOut)return Fade();
        if(caption){for(var i=3;i<result.Length;i+=4)result[i]=255;return Fade();}
        void Sprite(string id,int x,int y)
        {
            var image=s.Content.Image(id);var pixels=s.Content.Pixels(id);var left=x-cameraX-image.OriginX;var top=y-cameraY-image.OriginY;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++){var dx=left+xx;var dy=top+yy;if((uint)dx>=256||(uint)dy>=239)continue;var at=(yy*image.Width+xx)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        foreach(var obj in map.Objects.Where(o=>!string.IsNullOrEmpty(o.Image)))Sprite(obj.Image!,obj.X,obj.Y);
        if(before){var pose=(s.State.Ticks&16)!=0?1:0;Sprite(s.Data.Nail.Art(29,pose),640,1136);Sprite(s.Data.Nail.Art(40,pose),640,1152);return Fade();}
        var group=returning?19:17;var x=s.State.X;var y=s.State.Y;var facing=s.State.Facing;var clock=(int)s.State.Ticks;
        // The return route moves the displayed player from below the fixed
        // camera; the first route moves both player and camera.
        var actors=new List<(string Id,int X,int Y)>();
        if(n.Transition is{} transition){actors.Add((d.Player(group,transition.Pose,facing==3),x,y-transition.Offset-12));actors.Add((d.Player(group,0,facing==3),x,y));}
        else if(s.State.Flying)
        {
            var offset=36-((clock&8)!=0?1:0);actors.Add((d.Player(group,s.Data.FlyingPoses[facing]+((clock&8)!=0?1:0),facing==3),x,y-offset));
            if((clock&1)!=0){actors.Add((d.Streak(group,facing),x,y-offset));var height=d.ShadowHeights[returning?1:0][y/32*(map.Width/32)+x/32];var displacement=height==1?0:(height*4)&255;actors.Add((d.Player(group,0,facing==3),x,y-displacement+8+(height==0?2:0)));}
        }
        else actors.Add((d.Player(group,n.Phase>=PcDendePhase.Spot?5:7,facing==3),x,y-8));
        for(var i=actors.Count-1;i>=0;i--)Sprite(actors[i].Id,actors[i].X,actors[i].Y);
        if(n.Phase is PcDendePhase.FieldFadeIn or PcDendePhase.BeforeTalk or PcDendePhase.Talk)Sprite(d.Actor((clock&16)!=0?1:0),1920,864);
        else if(n.Phase is PcDendePhase.Spot or PcDendePhase.MovieFadeOut)Sprite(d.Actor((clock&16)!=0?1:0),1264,248);
        if(n.Phase is PcDendePhase.Spot or PcDendePhase.MovieFadeOut&&d.SummoningBalls is{} balls)
        {
            var left=1280-cameraX+balls.OriginX;var top=272-cameraY+balls.OriginY;
            for(var yy=0;yy<balls.Height;yy++)for(var xx=0;xx<balls.Width;xx++)
            {var dx=left+xx;var dy=top+yy;var at=(yy*balls.Width+xx)*4;if((uint)dx<256&&(uint)dy<239&&balls.Pixels[at+3]!=0)balls.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        return Fade();
        byte[] Fade()
        {
            var brightness=n.Phase switch{PcDendePhase.CaptionFadeOut or PcDendePhase.CaptionExit or PcDendePhase.MovieFadeOut=>15-s.Data.TrainingJourney.FieldEntryBrightness[n.Timer],PcDendePhase.CaptionFadeIn or PcDendePhase.FieldFadeIn or PcDendePhase.ReturnFadeIn=>s.Data.TrainingJourney.FieldEntryBrightness[n.Timer],PcDendePhase.ReturnFadeOut=>Math.Max(0,15-n.Timer/3),_=>15};
            if(brightness!=15)for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);return result;
        }
    }
}
