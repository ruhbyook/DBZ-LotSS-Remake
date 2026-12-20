namespace DbzLotss.RemakeRuntime;

public static class PcVegetaDepartureRenderer
{
    public static byte[] Render(PcSession session)
    {
        var scene=session.State.Story!.Scene!;var d=scene.Departure!;var data=session.Data.VegetaDeparture;
        var cutaway=scene.Step>=9;
        var setting=data.Setting;var cameraX=cutaway?0:setting.CameraX;var cameraY=cutaway?0:setting.CameraY;
        var result=PcFieldRenderer.RenderMap(session.Content,session.Data.Map(cutaway?7:setting.Map),cameraX,cameraY+1,256,224,session.State.Ticks);
        void Sprite(string id,int x,int y,bool flip=false)
        {
            var i=session.Content.Image(id);var pixels=session.Content.Pixels(id);
            var left=x+(flip?i.OriginX-i.Width:-i.OriginX);var top=y-i.OriginY;
            for(var yy=0;yy<i.Height;yy++)for(var xx=0;xx<i.Width;xx++)
            {
                var dx=left+xx;var dy=top+yy;if((uint)dx>=256||(uint)dy>=224)continue;
                var at=(yy*i.Width+(flip?i.Width-1-xx:xx))*4;
                if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));
            }
        }
        if(cutaway)
        {
            Sprite("story/departure/kai/"+((session.State.Ticks&16)==0?0:1),data.KingKai.X,data.KingKai.Y);
            Sprite("story/departure/cutaway-object",data.CutawayObject.X,data.CutawayObject.Y);
        }
        else
        {
            Sprite("story/departure/goku",setting.PlayerX-cameraX,setting.PlayerY-cameraY);
            if(scene.Step<6)Sprite("story/departure/vegeta/"+(scene.Step<4?0:scene.Step==5?6:(session.State.Ticks&16)==0?6:7),d.VegetaX,data.Vegeta.Y,scene.Step>=4);
            Sprite("story/departure/pod",data.Pod.X-cameraX,d.PodY-cameraY);
        }
        var brightness=scene.Step==7?data.FadeOut[Math.Clamp(scene.Timer-1,0,data.FadeOut.Length-1)]:scene.Step==8?0:scene.Step==11&&scene.ExitFadeTicks>0?data.FadeOut[scene.ExitFadeTicks-1]:15;
        if(brightness<15)for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);
        return result;
    }
}
