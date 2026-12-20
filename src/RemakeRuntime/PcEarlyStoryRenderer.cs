namespace DbzLotss.RemakeRuntime;

public static class PcEarlyStoryRenderer
{
    public static byte[] Render(PcSession session)
    {
        if (session.SceneReplacement() is {} replacementFilm) return replacementFilm;
        if(session.SaiyanArrivalActive)return session.RenderSaiyanArrival();
        if(session.EarthDragonActive)return session.RenderEarthDragon();
        if(session.HumanTrainingActive)return session.RenderHumanTraining();
        if(PcFinalFormPresentation.Active(session))return PcFinalFormPresentation.Render(session);
        if(PcFirstFriezaTransformPresentation.Active(session))return PcFirstFriezaTransformPresentation.Render(session);
        if(session.TransformationActive)return PcTransformationRenderer.Render(session);
        if(session.FriezaReinforcementActive)return session.RenderFriezaReinforcement();
        if(PcFriezaReinforcementPresentation.Active(session))return PcFriezaReinforcementPresentation.Render(session);
        if(session.FriezaCombatDialogueActive)return session.RenderFriezaCombatDialogue();
        if(session.IslandBattlePresentation)return session.RenderIslandBattle();
        if(session.ThirdFriezaIntroductionActive)return session.RenderThirdFriezaIntroduction();
        var scene = session.State.Story?.Scene ?? throw new InvalidOperationException("No early scene.");
        if(scene.Kind==PcEarlySceneKind.Opening)return PcOpeningRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekEnding)return PcEndingRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekFinalFrieza)return session.NativeFinalApproachActive?session.RenderFinalApproach():session.FinalFriezaIntroActive?PcFinalFriezaIntro.Render(session.Content,session.State.Story!.FinalFrieza!.IntroFrame!.Value):PcFinalFriezaDialogueRenderer.Active(session)?PcFinalFriezaDialogueRenderer.Render(session):PcFieldRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekThirdFrieza)return session.LateGokuMovieActive?PcLateGokuRenderer.Render(session):session.Data.LateGoku is not null&&session.State.Story!.ThirdFrieza!.Phase==PcThirdFriezaPhase.ArrivalCaption?PcLateGokuRenderer.Caption():PcFieldRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekChase)return session.RenderIslandLead()??session.RenderRepeatEscape()??PcFieldRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekGuards)return session.RenderGuardCinematic();
        if(scene.Kind==PcEarlySceneKind.NamekFusion)return PcNamekFusionRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekMap24)return PcMap24Renderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekFirstFrieza)return PcFirstFriezaRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekDende)return PcDendeRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekNail)return PcNailRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekGinyuVictory)return session.RenderGinyuVictory();
        if(scene.Kind==PcEarlySceneKind.NamekGokuCapsule)return session.Content.Pixels(session.Data.GokuCapsule.Frames[session.State.Story!.GokuCapsule!.Frame]).ToArray();
        if(scene.Kind==PcEarlySceneKind.NamekGinyuArrival)return session.RenderGinyuArrival();
        if(scene.Kind==PcEarlySceneKind.NamekZarbonSpaceCaption)
        {var caption=new byte[256*224*4];for(var i=3;i<caption.Length;i+=4)caption[i]=255;return caption;}
        if(scene.Kind==PcEarlySceneKind.NamekFieldReturn)return PcNamekFieldReturnRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekVegetaCutaway)return PcNamekCutawayRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekGokuShip)return PcGokuShipRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekDodoria)return PcNamekDodoriaRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.NamekVillage)return PcNamekVillageRenderer.Render(session);
        if(scene.Kind is PcEarlySceneKind.NamekShipDeparture or PcEarlySceneKind.NamekShipArrival or PcEarlySceneKind.NamekFieldEntry)return PcNamekJourneyRenderer.Render(session);
        if(scene.Kind==PcEarlySceneKind.VegetaDeparture)return PcVegetaDepartureRenderer.Render(session);
        var data = session.Data; var result = new byte[256*224*4];
        for (var i=3;i<result.Length;i+=4) result[i]=255;
        void Sprite(string id,int x,int y,bool flip=false)
        {
            var image=data.Images.Single(i=>i.Id==id); var pixels=session.Content.Pixels(id);
            var left=x+(flip?image.OriginX-image.Width:-image.OriginX);var top=y-image.OriginY;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                var dx=left+xx;var dy=top+yy;if((uint)dx>=256||(uint)dy>=224)continue;
                var source=(yy*image.Width+(flip?image.Width-1-xx:xx))*4;
                if(pixels[source+3]!=0)pixels.AsSpan(source,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));
            }
        }
        if(scene.Kind is PcEarlySceneKind.Aftermath or PcEarlySceneKind.Survival)
        {
            var setting=data.EarlyStory.Settings.Single(s=>s.Id==(scene.Kind==PcEarlySceneKind.Aftermath?1:3));
            result=PcFieldRenderer.RenderMap(session.Content,data.Map(setting.Map),setting.CameraX,setting.CameraY+1,256,224,session.State.Ticks);
            foreach(var actor in scene.Actors.AsEnumerable().Reverse().Where(a=>a.Type>=0))
            {
                var pose=actor.Pose&63;if(actor.Pose<128&&(scene.Frames&8)!=0)pose++;
                Sprite($"story/actor/{actor.Type}/{pose}",actor.X,actor.Y);
            }
            var flying=scene.Takeoff>0;var facing=setting.Facing;
            var playerPose=flying?data.FlyingPoses[facing]:scene.Kind==PcEarlySceneKind.Aftermath&&scene.Step==1?
                data.WalkingPoses[facing]+((scene.Frames&8)!=0?1:0):data.StandingPoses[facing];
            Sprite($"story/player/{playerPose}",scene.PlayerX,scene.PlayerY-12,facing==3);
        }
        else if(scene.Kind==PcEarlySceneKind.SaiyanPods)
        {
            var background=session.Content.Pixels(data.EarlyStory.SpaceImage);
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {
                var xx=(x-(int)(scene.Frames/4))&255;var yy=(y+80)&255;
                background.AsSpan((yy*256+xx)*4,4).CopyTo(result.AsSpan((y*256+x)*4,4));
            }
            foreach(var actor in scene.Actors)Sprite($"story/pod/{actor.Type}",actor.X,actor.Y);
        }
        else if(scene.Kind==PcEarlySceneKind.SnakeWay)
        {
            for(var layer=1;layer>=0;layer--)
            {
                var background=session.Content.Pixels(data.TrainingJourney.Backgrounds[layer]);
                for(var y=0;y<224;y++)for(var x=0;x<256;x++)
                {
                    var xx=(x-(int)(scene.Frames*(layer==0?2:1)))&255;var yy=(y-19)&255;var source=(yy*256+xx)*4;
                    if(background[source+3]!=0)background.AsSpan(source,4).CopyTo(result.AsSpan((y*256+x)*4,4));
                }
            }
            var actor=scene.Actors[0];
            Sprite("actors/0/2",actor.X+24,(scene.Frames&0x30)==0?0x49:0x48,true);
            var pose=(actor.Pose&63)+((scene.Frames&16)!=0?1:0);
            Sprite($"story/snake-actor/{actor.Type}/{pose}",actor.X,actor.Y);
            if(scene.Step==4&&scene.ExitFadeTicks>0)
            {var brightness=data.TrainingJourney.ExitBrightness[scene.ExitFadeTicks-1];for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        }
        else if(scene.Kind==PcEarlySceneKind.PlanetArrival)
        {
            var bitmap=session.Content.Pixels(data.TrainingJourney.ArrivalImage);
            var frame=data.TrainingJourney.ArrivalTransforms[Math.Clamp((int)scene.Frames-1,0,data.TrainingJourney.ArrivalTransforms.Length-1)];
            for(var y=0;y<224;y++)
            {
                var sx=((frame.HorizontalScale*-128)&~63)+((frame.HorizontalShear*-128)&~63)+((frame.HorizontalShear*(y+1))&~63)+(128<<8);
                var sy=((frame.VerticalShear*-128)&~63)+((frame.VerticalScale*-128)&~63)+((frame.VerticalScale*(y+1))&~63)+(128<<8);
                for(var x=0;x<256;x++)
                {
                    var xx=((sx+frame.HorizontalScale*x)>>8)&1023;var yy=((sy+frame.VerticalShear*x)>>8)&1023;
                    bitmap.AsSpan((yy*1024+xx)*4,4).CopyTo(result.AsSpan((y*256+x)*4,4));
                }
            }
            var overlay=session.Content.Pixels(data.TrainingJourney.ArrivalOverlays[(int)(scene.Frames%12)]);
            for(var i=0;i<result.Length;i+=4)if(overlay[i+3]!=0)overlay.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
        }
        else if(scene.Kind==PcEarlySceneKind.KingKaiFieldEntry)
        {
            result=PcFieldRenderer.Render(session);var brightness=data.TrainingJourney.FieldEntryBrightness[Math.Max(0,scene.Timer-1)];
            for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);
        }
        else if(scene.Kind is PcEarlySceneKind.GokuArrival or PcEarlySceneKind.GokuFlight)
        {
            if(PcGokuArrivalRenderer.Active(session))return PcGokuArrivalRenderer.Render(session);
            if(scene.Step==1||scene.Kind==PcEarlySceneKind.GokuFlight)
            {
                var flight=scene.Kind==PcEarlySceneKind.GokuFlight?PcSaiyanFlight.Frames[Math.Clamp((int)scene.Frames-1,0,PcSaiyanFlight.Frames.Count-1)]:null;
                var bitmap=session.Content.Pixels(data.EarthParty.ApproachImage);var frame=data.EarthParty.ApproachFrames[Math.Clamp((int)scene.Frames-1,0,data.EarthParty.ApproachFrames.Length-1)];var m=flight is not null?new PcImageTransform(flight.Scale,0,0,flight.Scale):frame.Matrix;
                var cx=flight is not null?128:frame.CenterX;var cy=flight is not null?128:frame.CenterY;
                for(var y=0;y<224;y++)
                {
                    var sx=((m.HorizontalScale*-cx)&~63)+((m.HorizontalShear*-cy)&~63)+((m.HorizontalShear*(y+1))&~63)+(cx<<8);
                    var sy=((m.VerticalShear*-cx)&~63)+((m.VerticalScale*-cy)&~63)+((m.VerticalScale*(y+1))&~63)+(cy<<8);
                    for(var x=0;x<256;x++)bitmap.AsSpan(((((sy+m.VerticalShear*x)>>8)&1023)*1024+(((sx+m.HorizontalScale*x)>>8)&1023))*4,4).CopyTo(result.AsSpan((y*256+x)*4,4));
                }
                if(flight?.ScreenMask==0)for(var i=0;i<result.Length;i+=4){result[i]=255;result[i+1]=255;result[i+2]=255;}
                else if(flight is null||(flight.ScreenMask&16)!=0)
                {
                    var overlay=session.Content.Pixels(data.EarthParty.ApproachOverlays[(int)(scene.Frames%12)]);
                    for(var i=0;i<result.Length;i+=4)if(overlay[i+3]!=0)overlay.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
                }
            }
            else
            {
                result=PcFieldRenderer.Render(session);
                if(scene.Step==7){var brightness=data.TrainingJourney.FieldEntryBrightness[Math.Clamp(scene.Timer-1,0,data.TrainingJourney.FieldEntryBrightness.Length-1)];for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
            }
        }
        else if(scene.Kind==PcEarlySceneKind.VegetaRelocation)
        {
            result=PcFieldRenderer.Render(session,showNpcs:false);
            var map=data.Map(session.State.Map);var cx=Math.Clamp(session.State.X-128,0,Math.Max(0,map.Width-256));var cy=Math.Clamp(session.State.Y-120,0,Math.Max(0,map.Height-224));
            foreach(var actor in scene.Actors)Sprite($"story/arrival-actor/{actor.Type}/{((scene.Frames&8)==0?0:1)}",actor.X-cx,actor.Y-cy);
        }
        else if(scene.Kind==PcEarlySceneKind.Revival)
        {
            Sprite(data.EarthReturn.HouseImage,0,0);
            if(scene.Step>=1)Sprite(scene.Step==1?data.EarthReturn.EmergingImage:data.EarthReturn.DragonImage,0,scene.Step==1?Math.Max(0,96-scene.Timer):0);
            if(scene.Step>=2)Sprite(data.EarthReturn.HeadImages[(scene.Frames&16)==0?0:1],56,80);
        }
        else if(scene.Kind==PcEarlySceneKind.SaiyanArrival)
        {
            var map=data.Map(5);result=PcFieldRenderer.RenderMap(session.Content,map,map.SpawnX-128,map.SpawnY-120,256,224,session.State.Ticks);
            foreach(var a in scene.Actors)Sprite($"story/arrival-actor/{a.Type}/{((scene.Frames&8)==0?0:1)}",a.X,a.Y);
        }
        else if(scene.Kind==PcEarlySceneKind.EarthFieldEntry)
        {
            result=PcFieldRenderer.Render(session);var brightness=data.TrainingJourney.FieldEntryBrightness[Math.Clamp(scene.Timer-1,0,data.TrainingJourney.FieldEntryBrightness.Length-1)];
            for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);
        }
        else if(scene.Kind==PcEarlySceneKind.HumanTraining)
        {
            // Compatibility drawing for older content bundles without the
            // converted scene; current bundles render through the owner above.
            foreach(var (actor,x) in new[]{(11,64),(12,192)})
            {
                var image=data.Images.First(i=>i.Id.StartsWith($"actors/{actor}/",StringComparison.Ordinal));
                Sprite(image.Id,x,150,actor==12);
            }
        }
        return result;
    }
}
