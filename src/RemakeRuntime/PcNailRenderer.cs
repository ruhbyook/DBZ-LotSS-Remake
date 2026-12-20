namespace DbzLotss.RemakeRuntime;
public static class PcNailRenderer
{
    public static byte[] Render(PcSession s)
    {
        var n=s.State.Story!.Nail!;var d=s.Data;var phase=n.Phase;
        if(phase==PcNailPhase.Flight)
        {
            // Retained media keeps its original 224 rows. The live SNES
            // viewport also includes the lower caption border and backdrop.
            var frame=new byte[256*239*4];s.Content.Pixels(d.Nail.FlightFrames[n.Frame]).CopyTo(frame);
            for(var i=3;i<frame.Length;i+=4)frame[i]=255;
            PcBattleUiRenderer.Rasterize(d.BattleUi!,d.BattleUi!.CombatTiles,frame,8,0,223,mode0:true);
            return frame;
        }
        var caption=phase<=PcNailPhase.Caption;var guru=phase is >=PcNailPhase.GuruFadeIn and <=PcNailPhase.GuruDialogue;
        var cameraX=guru?0:phase<=PcNailPhase.FriezaDialogue?768:512;var cameraY=guru?0:phase<=PcNailPhase.FriezaDialogue?424:1024;
        if(phase==PcNailPhase.BurstShake&&n.Timer>0)cameraX|=(s.State.Ticks&2)!=0?1:0;
        var outgoing=phase==PcNailPhase.CaptionFadeOut;if(outgoing){cameraX=1792;cameraY=768;}
        var result=outgoing?PcFieldRenderer.RenderMap(s.Content,d.Map(16),cameraX,cameraY+1,256,239,s.State.Ticks):caption?new byte[256*239*4]:PcFieldRenderer.RenderMap(s.Content,d.Map(guru?52:11),cameraX,cameraY+1,256,239,s.State.Ticks);
        if(caption){for(var i=3;i<result.Length;i+=4)result[i]=255;}
        void Sprite(string id,int x,int y)
        {
            var image=s.Content.Image(id);var pixels=s.Content.Pixels(id);var left=x-cameraX-image.OriginX;var top=y-cameraY-image.OriginY;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {var dx=left+xx;var dy=top+yy;if((uint)dx>=256||(uint)dy>=239)continue;var at=(yy*image.Width+xx)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        var pose=(s.State.Ticks&16)!=0?1:0;
        if(outgoing)
        {
            foreach(var actor in n.Prelude.Actors)Sprite(d.Summoning.Art(actor.Type,actor.Pose+pose),actor.X,actor.Y);
            Sprite("field/player/1/12/6",1920,880);
        }
        else if(guru){Sprite($"field/npc/1/16/38/{2+pose}",128,72);Sprite($"field/npc/1/16/39/{pose}",88,100);}
        else if(!caption)
        {
            foreach(var obj in s.VisibleObjects.Where(o=>!string.IsNullOrEmpty(o.Image)))
                Sprite(!obj.CustomExterior && PcNormalNamekFieldArtwork.Active(s)?$"field/object/{s.State.WorldPlayerGroup??s.Data.Map(11).PlayerGroup}/16/{obj.Type}":obj.Image!,obj.X,obj.Y);
            var post=phase>PcNailPhase.Battle;
            Sprite(d.Nail.Art(29,pose),post?640:phase<=PcNailPhase.FriezaDialogue?888:656,post?1136:phase<=PcNailPhase.FriezaDialogue?552:1104);
            Sprite(d.Nail.Art(post?40:39,pose),post?640:phase<=PcNailPhase.FriezaDialogue?904:624,post?1152:phase<=PcNailPhase.FriezaDialogue?552:1136);
            if(n.MessengerPresent&&phase is PcNailPhase.MessengerArrival or PcNailPhase.CaveOutcomeDialogue or PcNailPhase.BurstShake)
            {
                var messenger=d.Nail.Messenger![pose];var pixels=messenger.Pixels;
                var left=656-cameraX+messenger.OriginX;
                var anchorY=(phase==PcNailPhase.MessengerArrival?1008+Math.Clamp(n.Timer-2,0,136):1144)-cameraY;
                var top=anchorY+messenger.OriginY;
                for(var yy=0;yy<messenger.Height;yy++)for(var xx=0;xx<messenger.Width;xx++)
                {var dx=left+xx;var dy=top+yy;var at=(yy*messenger.Width+xx)*4;if((uint)(656-cameraX)<255&&(uint)anchorY<255&&(uint)dx<256&&(uint)dy<239&&pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
            }
            if(phase==PcNailPhase.BurstOrbs&&n.Timer>0)
            {
                var t=Math.Clamp(n.Timer-1,0,16);
                for(var i=0;i<4;i++){var x=i%2==0?648:656;var y=i<2?1144:1152;const int speed=4;Sprite(d.Nail.Art(7,i+2),x+(i%2==0?-1:1)*t*speed,y+(i<2?-1:1)*t*speed);}
            }
        }
        var brightness=phase switch{PcNailPhase.CaptionFadeOut=>15-d.TrainingJourney.FieldEntryBrightness[n.Timer],PcNailPhase.CaptionFadeIn or PcNailPhase.GuruFadeIn or PcNailPhase.ExteriorFade or PcNailPhase.LandingFade or PcNailPhase.ReturnFade=>d.TrainingJourney.FieldEntryBrightness[n.Timer],_=>15};
        if(brightness!=15)for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);
        return result;
    }
}
