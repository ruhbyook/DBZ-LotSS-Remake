namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldRenderer
{
    public static byte[] Render(PcSession session, int width = 256, int height = 224, bool showNpcs = true, long? displayClock = null)
        => RenderCore(session, width, height, showNpcs, dimMenuBackground: false,displayClock);

    public static byte[] RenderMenu(PcSession session)
        => RenderCore(session, 256, 239, showNpcs: true, dimMenuBackground: true);

    internal static PcFieldLayers CaptureLayers(PcSession session)
    {
        var layers=new PcFieldLayers();RenderCore(session,256,239,true,false,capture:layers);return layers;
    }

    public static (int X,int Y) Camera(PcSession session)
    {
        if(session.State.ModLocation != null)return session.ModCamera(256,239);
        if(session.IslandCamera is{} island)return island;
        var map=session.Data.Map(session.State.Map);
        // 06:EDB3/EE42 follows the player at logical128/120 and stops at
        // the final256-pixel map block. The239-row drawable surface does not
        // redefine that camera. Entry/follow transients remain separate.
        var x = Math.Clamp(session.State.X - 128, 0, Math.Max(0, map.Width - 256));
        var y = map.Interior ? 0 : Math.Clamp(session.State.Y - 120, 0, Math.Max(0, map.Height - 256));
        // Scripted route04 moves Gohan out of the shot; it does not follow him.
        if(session.State.Story?.GokuShip is{Phase:<=PcGokuShipPhase.PlayerExit} ship)
        {x=Math.Clamp(ship.OriginX-128,0,Math.Max(0,map.Width-256));y=Math.Clamp(ship.OriginY-120,0,Math.Max(0,map.Height-256));}
        if(session.State.Story?.Zarbon?.Return is{Phase:>=PcZarbonReturnPhase.FieldFade}){x=1792;y=768;}
        // 03:FD64 restores the waiting roster with its camera centered at
        // 1976/856. Keep it through receipt/movie entry; the post-movie field
        // reconstruction has its own ordinary camera again.
        if(session.State.Story?.GinyuSolo?.Phase==PcGinyuSoloPhase.PartyBattleRequest||session.State.Story?.GinyuParty is{Phase:not PcGinyuPartyPhase.ReturnFadeIn}){x=1848;y=736;}
        return (x,y);
    }

    private static byte[] RenderCore(PcSession session, int width, int height, bool showNpcs, bool dimMenuBackground,long? displayClock=null,PcFieldLayers? capture=null)
    {
        var clock=displayClock??session.FieldDrawClock;
        if (width < 1 || height < 1 || width > 4096 || height > 4096) throw new ArgumentOutOfRangeException(nameof(width));
        if(session.State.ModLocation != null)return session.RenderModMap(width,height,showNpcs,dimMenuBackground,capture);
        if(session.CopyFriezaBattleReveal)return PcCopyFriezaRenderer.Render(session,width,height);
        var map = session.Data.Map(session.State.Map); var atlas = session.Content.Image(map.Atlas); var pixels = session.Content.Pixels(map.Atlas);
        var (x,y)=Camera(session);
        var guruFlash=session.State.RoomDoor==50&&session.State.Story?.Guru is{Phase:PcGuruPhase.Flash,Timer:>=8} flash&&(flash.Timer&4)==0;
        var ginyu=session.State.Story?.GinyuField;
        var chased=session.State.Story?.GinyuDuo??session.State.Story?.GokuCapsule?.DuoParent;
        var chasePlaced=chased?.Chase is not null&&chased.Phase!=PcGinyuDuoPhase.ChaseLanding;
        var ginyuAtlas=ginyu?.Phase==PcGinyuFieldPhase.Frozen?session.Data.GinyuField.FrozenAtlas:ginyu?.Phase>=PcGinyuFieldPhase.SkillsDialogue&&ginyu.Phase!=PcGinyuFieldPhase.EarlyGokuRequest?session.Data.GinyuField.RestoredAtlas:null;
        var result = RenderMap(session.Content, map, x, y + 1, width, height, clock+session.IslandMapClockOffset, ginyuAtlas??(guruFlash?session.Data.Guru.FlashAtlas:null),session.IslandRows);
        if(session.NamekFusionMapWhite)for(var at=0;at<result.Length;at+=4)result[at]=result[at+1]=result[at+2]=255;
        if(session.IslandMosaic>1)PcBoboReturnRenderer.Mosaic(result,width,height,session.IslandMosaic);
        if(session.GuardPreviewMosaic>1)PcBoboReturnRenderer.Mosaic(result,width,height,session.GuardPreviewMosaic);
        if(Math.Max(session.GuardEscapeMosaic,session.RepeatEscapeMosaic)>1)PcBoboReturnRenderer.Mosaic(result,width,height,Math.Max(session.GuardEscapeMosaic,session.RepeatEscapeMosaic));
        if(session.GuardReturnMosaic>1)PcBoboReturnRenderer.Mosaic(result,width,height,session.GuardReturnMosaic);
        if(session.NamekFusionMapMosaic>1)PcBoboReturnRenderer.Mosaic(result,width,height,session.NamekFusionMapMosaic);
        if(session.NailFusionReturnMosaic>1)PcBoboReturnRenderer.Mosaic(result,width,height,session.NailFusionReturnMosaic);
        var trainerRoom = session.State.Story?.OptionalTraining is { Trainer: null };
        if (dimMenuBackground || trainerRoom || PcFieldPresentation.DimBackground(session))
        {
            // Source field menu subtracts RGB555 fixed colour12 from BG2.
            // Apply it before source field objects/player sprites are composed.
            // The first native34 colour-math write becomes visible after
            // scanline22; subsequent frames retain it for the complete map.
            var first=session.State.Story?.Frieza is{FusionCadence:1,Phase:PcFirstFriezaPhase.Blink,Timer:1}?22*width*4:0;
            for (var at = first; at < result.Length; at += 4)
            {
                // In the training room only the interior is dimmed. The corner
                // pixel supplies the backdrop colour for this map palette.
                if (trainerRoom && result.AsSpan(at, 3).SequenceEqual(result.AsSpan(0, 3))) continue;
                for (var channel = 0; channel < 3; channel++)
                {
                    var value = Math.Max(0, (result[at + channel] >> 3) - 12);
                    result[at + channel] = (byte)(value << 3 | value >> 2);
                }
            }
        }
        HealerMosaic(session,result,width,height);
        PcBoboReturnRenderer.Mosaic(session,result,width,height);
        if(session.State.Story?.CopyFrieza is{RevealCadence:1,Phase:PcCopyFriezaPhase.Reload,Timer:>=148 and <163} incomingCave)
            PcBoboReturnRenderer.Mosaic(result,width,height,16-(incomingCave.Timer-148));
        if(session.CopyFriezaReturnFrame is >=182 and <197 and{} copyEntry)
            PcBoboReturnRenderer.Mosaic(result,width,height,16-(copyEntry-182));
        var sprites = new List<(string Id, int X, int Y, bool Flip)>();
        // 03:9166/94F9 cull the world anchor before decoding its OBJ layout.
        // Clipping the flattened image alone draws pieces of offscreen buildings.
        // Scripted-flight OAM retains the preceding camera transfer.
        var spriteCameraX=session.IslandSpriteCamera?.X??x;var spriteCameraY=session.IslandSpriteCamera?.Y??y;
        var (flightDx,flightDy)=ZarbonFlightStep(session);
        spriteCameraX-=flightDx;spriteCameraY-=flightDy;
        bool FieldAnchorVisible(int wx,int wy)=>unchecked((ushort)(wx-spriteCameraX))<255&&unchecked((ushort)(wy-spriteCameraY))<255;
        var normalNamek=PcNormalNamekFieldArtwork.Active(session);
        var lateGoku=PcLateGokuFieldArtwork.Active(session);
        var normalNamekFamily=session.State.WorldPlayerGroup??map.PlayerGroup;
        var zarbonActors = new List<(string Id, int X, int Y, bool Flip)>();
        if(session.State.Story?.Zarbon is{} z&&z.Phase is not(PcZarbonPhase.BeforeArrival or PcZarbonPhase.ArrivalSetup)&&z.Return?.Phase is not(>=PcZarbonReturnPhase.FieldFade))
        {
            string Art(int type,int pose,int bank)=>session.Data.Zarbon.Image(type,pose,bank);
            if(z.Phase is PcZarbonPhase.ArrivalFlight or PcZarbonPhase.ArrivalWait or PcZarbonPhase.ArrivalLanding)
            {
                var pose=z.Phase==PcZarbonPhase.ArrivalFlight?2+((clock&16)!=0?1:0):z.Phase==PcZarbonPhase.ArrivalWait||z.ActorY==948?0:1;
                if(FieldAnchorVisible(z.ActorX,z.ActorY))zarbonActors.Add((Art(52,pose,1),z.ActorX,z.ActorY,false));
                if(z.BlinkVisible&&(z.Phase!=PcZarbonPhase.ArrivalLanding||z.ActorY==948))
                {
                    if(FieldAnchorVisible(z.ActorX+256,984))zarbonActors.Add((Art(3,2,0),z.ActorX+256,984,false));
                    if(FieldAnchorVisible(z.ActorX,948))zarbonActors.Add((Art(52,z.Phase==PcZarbonPhase.ArrivalFlight?4:5,0),z.ActorX,948,false));
                }
            }
            else if(FieldAnchorVisible(872,984))zarbonActors.Add((Art(19,4,1),872,984,false));
        }
        if(session.State.Story?.Zarbon?.Return is{Phase:PcZarbonReturnPhase.PodFlight or PcZarbonReturnPhase.ArrivalSceneRequest or PcZarbonReturnPhase.CaptionFadeOut} pods)
            for(var i=0;i<5;i++)sprites.Add((session.Data.Zarbon.Return.Pod,1856+i*32,(i==2?704:i is 1 or 3?688:672)+pods.PodOffset,false));
        if(session.State.Story?.Fairy is{} fairy&&!(fairy.Phase==PcNamekFairyPhase.Appearance&&fairy.Timer==0))
        {
            var fading=fairy.Phase is PcNamekFairyPhase.Appearance or PcNamekFairyPhase.Vanishing;
            var direction=fairy.Phase==PcNamekFairyPhase.Vanishing?"out":"in";
            var frame=fading?Math.Max(0,fairy.Timer-1):14;
            sprites.Add(($"story/namek/fairy/{direction}/{frame}/{((clock&16)!=0?1:0)}",fairy.Healing?1920:384,908,false));
        }
        if(session.State.Story?.GokuShip is {Phase:PcGokuShipPhase.BulmaApproach or PcGokuShipPhase.BulmaDialogue or PcGokuShipPhase.Pause or PcGokuShipPhase.PlayerExit} ship)
            sprites.Add(($"field/npc/1/11/14/{((clock&8)!=0?1:0)}",360,736+Math.Clamp(ship.BulmaPixels,0,112),false));
        if(session.State.Story?.Dodoria is{} dodoria&&dodoria.Phase!=PcNamekDodoriaPhase.AftermathBoundary)
            sprites.Add((session.Data.NamekDodoria.FieldActor,368,896,false));
        if(session.State.Story?.Dodoria is{Phase:PcNamekDodoriaPhase.Explosions} blast)
        {
            var points=new[]{(344,884),(344,904),(328,890),(324,902)};
            for(var n=0;n<points.Length;n++)
            {
                var frame=((n is 0 or 3?clock:blast.Timer)>>1)&3;
                var id=$"field/dodoria-explosion/{frame}";
                if(session.Data.Images.Any(i=>i.Id==id))sprites.Add((id,points[n].Item1,points[n].Item2,false));
            }
        }
        if(ginyu?.Phase==PcGinyuFieldPhase.Frozen)sprites.Add((session.Data.GinyuField.FixedActor,900,1968,false));
        foreach (var house in session.LocalHouses)
            if (FieldAnchorVisible(house.X,house.Y)) sprites.Add((house.Image,house.X,house.Y,false));
        foreach (var obj in session.VisibleObjects.Where(o => !string.IsNullOrEmpty(o.Image)&&FieldAnchorVisible(o.X,o.Y))) sprites.Add((obj.CustomExterior ? obj.Image! : lateGoku?$"field/object/0/22/{obj.Type}":normalNamek?$"field/object/{normalNamekFamily}/16/{obj.Type}":obj.Image!,obj.X,obj.Y,false));
        if(session.State.Story?.Summoning is{Phase:>=PcSummoningPhase.FormationFade} summoning)
            foreach(var actor in summoning.Actors)sprites.Add((session.Data.Summoning.Art(actor.Type,actor.Pose+((clock&16)!=0?1:0)),actor.X,actor.Y,false));
        // Original scene entry replaces the field NPC buffer with this formation.
        var fieldNpcs=session.State.Story?.Summoning is{Phase:>=PcSummoningPhase.FormationFade}?Enumerable.Empty<PcNpcPlacement>():session.VisibleNpcs.AsEnumerable();
        if(session.IslandRetainsNpcList)fieldNpcs=fieldNpcs.Where(n=>n.HiddenFlag is not(22 or 23));
        // A newly set guard quest bit affects the next NPC rebuild. The outgoing
        // physical field list remains visible until the next fight owns the screen.
        if(session.State.Story?.Guards is{ReturnFrame:not null} guardReturn)
            fieldNpcs=fieldNpcs.Concat(map.Npcs.Where(p=>p.HiddenFlag==18+guardReturn.Wave&&!session.VisibleNpcs.Any(v=>v.Id==p.Id)))
                .OrderBy(n=>map.Npcs.ToList().FindIndex(p=>p.Id==n.Id));
        if(session.State.Story?.Guards is{Phase:PcNamekGuardPhase.PreviewEntry})
            fieldNpcs=fieldNpcs.Concat(map.Npcs.Where(p=>p.Id==100&&!session.VisibleNpcs.Any(v=>v.Id==p.Id)))
                .OrderBy(n=>map.Npcs.ToList().FindIndex(p=>p.Id==n.Id));
        if(session.HoldNailBeforeFusionScene)fieldNpcs=fieldNpcs.Concat(map.Npcs.Where(p=>p.Id==92&&!session.VisibleNpcs.Any(v=>v.Id==p.Id)));
        var capsuleActors=session.State.Story?.GokuCapsule??session.State.Story?.GinyuSolo?.Arrival??(session.State.Story?.GinyuParty is{Phase:not PcGinyuPartyPhase.ReturnFadeIn} partyArrival?partyArrival.Solo.Arrival:null);
        // Quest bits affect the next NPC reconstruction. FD64 retains the
        // existing physical arrival actors while the following fights run.
        if(capsuleActors is{ActorsRelocated:true})fieldNpcs=fieldNpcs.Concat(map.Npcs.Where(p=>capsuleActors.RelocatedNpcIds.Contains(p.Id)&&!session.VisibleNpcs.Any(v=>v.Id==p.Id)));
        foreach (var npc in fieldNpcs.Where(n => n.Edit?.Removed != true && showNpcs&& !string.IsNullOrEmpty(n.Image)))
        {
            if(session.NamekFusionHideNamekians&&npc.Type==39)continue;
            if(npc.Id==119&&session.State.Map==22&&(session.State.Story?.Frieza?.Combat?.Phase is PcFriezaCombatPhase.BeforePartyDialogue or PcFriezaCombatPhase.PartyDialogue or PcFriezaCombatPhase.SceneRequest||session.State.Story?.Map24?.Phase==PcMap24Phase.FadeOut))continue;
            if(ginyu?.Phase>=PcGinyuFieldPhase.AfterRemoval&&npc.Id==81||ginyu?.Phase>=PcGinyuFieldPhase.AfterRemoval&&npc.Type==54)continue;
            var id=npc.Id>=20000?npc.Image!:lateGoku?$"field/npc/0/22/{npc.Type}/0":normalNamek?$"field/npc/{normalNamekFamily}/16/{npc.Type}/0":npc.Image!;
            if(npc.Id==84&&session.State.Map==17&&session.State.Story?.CopyFrieza is{} copy)
            {
                var cy=npc.Y-copy.RisePixels;
                if(FieldAnchorVisible(npc.X,cy))sprites.Add((CopyFriezaNpcImage(session,copy),npc.X,cy,false));
                continue;
            }
            var npcClock=ginyu?.Phase==PcGinyuFieldPhase.Frozen&&map.Npcs.Take(6).Any(n=>n.Id==npc.Id)?ginyu.FreezeClock:clock;
            // The held window-transfer frame keeps the already prepared OBJ pose.
            if(session.State.Story?.Zarbon?.Return is{BulmaOpeningTicks:10})npcClock++;
            if(session.PopoFadeImage(npc) is{} popoFade)id=popoFade;
            else if(session.State.RoomDoor==50&&npc.Type is 38 or 39)
                id=$"field/npc/1/16/{npc.Type}/{(npc.Type==38&&(session.State.GuruRoom?.GuruTurned==true||session.State.StoryFlags.Contains("quest:2"))?2:0)+((clock&16)!=0?1:0)}";
            // The auxiliary rebuild selects its OBJ pose on the current transfer clock,
            // ahead of the ordinary field picture clock by one tick.
            else if(session.State.Map==15&&npc.Id==76&&session.BoboFadeFrame is{} boboFade)id=$"story/namek/bobo/out/{boboFade}/{(((clock+1)&16)!=0?1:0)}";
            else if(session.State.Map==11&&npc.Id==74&&session.State.NamekField?.BulmaReturned==true)id=$"story/namek/field-return/bulma/0/{((clock&16)!=0?1:0)}";
            // 03:94E8 selects the next layout with (frameClock >> 3) & 2:16 ticks per pose.
            else if (!id.StartsWith("field/earth-ready/",StringComparison.Ordinal) && (npcClock & 16) !=0 && (session.Data.Images.Any(i=>i.Id==id[..^1]+"1")||session.Data.LateGoku?.FieldArtwork?.Images.ContainsKey(id[..^1]+"1")==true)) id=id[..^1]+"1";
            if (npc.Edit?.Image is { } replacement) id = replacement;
            var capsule=capsuleActors;
            var nx=npc.X;var ny=npc.Y;if(capsule is{ActorsRelocated:true}&&capsule.RelocatedNpcIds.Contains(npc.Id)){nx=capsule.OriginX+(capsule.RelocatedNpcIds[0]==npc.Id?-8:8);ny=capsule.OriginY-24;}
            if(chasePlaced&&npc.Id is 79 or 80){nx=chased!.OriginX+(npc.Id==79?-8:8);ny=chased.OriginY-24;}
            if(FieldAnchorVisible(nx,ny))sprites.Add((id,nx,ny,false));
        }
        if(session.State.Story?.Child is { Phase: PcNamekChildPhase.Appearance or PcNamekChildPhase.AfterAppearance or PcNamekChildPhase.RescuedDialogue } child)
        {
            var frame=child.Phase==PcNamekChildPhase.Appearance?child.Ticks:14;
            sprites.Add(($"field/hidden-child/{frame}",session.State.Facing==1?104:116,session.State.Facing==1?88:100,false));
        }
        if(session.State.Story?.Cui is{} cui && cui.Phase!=PcNamekCuiPhase.Battle)
        {
            var frame=cui.Phase is PcNamekCuiPhase.Appearance or PcNamekCuiPhase.Vanishing?cui.Timer:14;
            var direction=cui.Phase==PcNamekCuiPhase.Vanishing?"out":"in";
            var contact=cui.Contact?session.Data.Map(9).Npcs.Single(n=>n.Id==67):null;
            sprites.Insert(0,($"field/cui/{direction}/{frame}",contact?.X??588,contact?.Y??2212,false));
        }
        if(session.State.Story?.FieldReturn is {} returned)
        {
            if(returned.Phase>=PcNamekFieldReturnPhase.BulmaFade)
                sprites.Add(($"story/namek/field-return/bulma/{(returned.Phase==PcNamekFieldReturnPhase.BulmaFade?14-returned.Timer:0)}/{((clock&16)!=0?1:0)}",2696,2664,false));
            if(returned.Phase is PcNamekFieldReturnPhase.AllyFade or PcNamekFieldReturnPhase.Farewell or PcNamekFieldReturnPhase.BeforeDeparture or PcNamekFieldReturnPhase.Departure&&(returned.Tsumuri||returned.Maima))
                sprites.Add(($"story/namek/field-return/ally/{(returned.Phase==PcNamekFieldReturnPhase.AllyFade?14-returned.Timer:0)}/{((clock&16)!=0?1:0)}",2680,returned.AllyY,false));
        }
        if(showNpcs&&session.CaveGuardImage is{} guardImage)sprites.Add((guardImage,640,292,false));
        var parent=session.State.RoomDoor is {} door ? session.Data.Rooms.Single(r=>r.Door==door) : null;
        var family=session.State.WorldPlayerGroup ?? (parent is null ? map.PlayerGroup : session.Data.Map(parent.ExteriorMap).PlayerGroup);
        var group=parent?.ObjectGroup??(normalNamek?16:map.ObjectGroup);
        // Native5C (03:D003) selects pending group1D2=0 without changing
        // displayed family1E2 or reloading its graphics. Retain Gohan through
        // the cinematic10 request and outgoing fade; Goku appears on return.
        if(family==0&&(session.State.Story?.GinyuField?.Phase==PcGinyuFieldPhase.EarlyGokuRequest||
            session.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.EarlyGokuRequest||
            session.State.Story?.GokuCapsule?.Phase==PcGokuCapsulePhase.MovieFadeOut))family=1;
        // User-requested consistency: map24's original fixed family1 can
        // show Gohan while Piccolo leads and speaks. Use the existing Piccolo
        // field set, preserving the saved source group and every story flag.
        if (map.Id == 24 && family is 1 or 2 &&
            session.State.Party.FirstOrDefault() is { Id: 1 or 61 or 62 or 63 } leader &&
            (leader.RosterIdentity ?? leader.Curve) == 2)
        { family = 2; group = 19; }
        if(map.Id==55&&parent is not null&&session.Data.HealingTankArt is{} tankArt)
        {
            // Original interior list32:coverE0 precedes fixed control panelE3.
            sprites.Add((tankArt.Images[family][0],128,session.HealingTankLidY,false));
            sprites.Add((tankArt.Images[family][1],128,84,false));
        }
        // Header19 retains object group16hex with final Frieza/Gohan sprites.
        // Older content keeps its existing bounded player-only fallback.
        if(family==0&&(session.State.LateFriezaField is not null||session.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ArrivalCaption)&&(map.Id==24||parent?.ExteriorMap==24))group=lateGoku?22:17;
        // 01:8292 suppresses the walking player while the cave impact actor owns its pose.
        var customLeader=session.State.Story==null ? session.SagaSprite : null;
        if (customLeader==null && !session.NailFusionReturnHidesPlayer&&!session.IslandHidesPlayer&&session.State.CaveBoulder is not{Frozen:true}&&!session.HealingTankHidesPlayer&&session.State.Story?.Frieza is not{Phase:PcFirstFriezaPhase.Blink,BlinkHidden:true}&&!AppendZarbonFlight(session,sprites)&&!AppendEscapePlayer(session,sprites,family,group,clock)&&!AppendWorldFlight(session,sprites,family,group)&&session.Data.StandingPoses.Length==4)
        {
            var facing=session.State.Facing;var moving=session.State.LastMovedTick==clock;
            var visualFlight=session.State.Flying;
            var pose=visualFlight ? session.Data.FlyingPoses[facing]+((clock&8)!=0?1:0)
                // Neutral input retains the last source1E3 pose. Its animation
                // bit comes from the last successful step, not the idle clock.
                : moving?session.Data.WalkingPoses[facing]+((clock&8)!=0?1:0)
                : session.State.LastMovedTick>=0?session.Data.WalkingPoses[facing]+((session.State.LastMovedTick&8)!=0?1:0):session.Data.StandingPoses[facing];
            if(session.IslandWalkingPose is{} islandPose)pose=islandPose;
            if(session.State.Story?.GokuShip is{Phase:PcGokuShipPhase.PlayerExit,Timer:>=3})
                pose=(byte)(6|(((session.State.LastMovedTick+(session.State.FrameCounterOffset??0)-1)>>2)&1));
            if(session.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.Landing,LandingStage:>0} landingPose)pose=landingPose.LandingStage<=2?(byte)(session.Data.StandingPoses[facing]+2):session.Data.WalkingPoses[facing];
            if(session.State.Story?.Summoning is{Phase:>=PcSummoningPhase.FormationFade})pose=6;
            if(session.State.Story?.GokuCapsule is{} capsulePose)pose=capsulePose.Landing?.Pose??7;
            if(chased?.Chase is{} chasePose)pose=chasePose.Landing?.Pose??7;
            if(ginyu?.Phase>=PcGinyuFieldPhase.Battle||session.State.Story?.GinyuDuo?.Phase is PcGinyuDuoPhase.Battle or PcGinyuDuoPhase.ReturnRequest)pose=7;
            if(session.State.FieldFlight is{} ordinaryFlight)pose=ordinaryFlight.Transition.Pose;
            var escapePixels=0;
            if(session.State.FieldFlight is{} ordinaryOffset)
                escapePixels+=ordinaryOffset.Transition.Offset+12-(session.State.Flying?36:family==1?8:12);
            var id=$"field/player/{family}/{group}/{pose}";
            if (session.FieldFlightActive && !PcFieldFlightArtwork.Available(session.Data, id))
                throw new InvalidDataException("Missing ordinary flight player artwork " + id);
            if (PcFieldFlightArtwork.Available(session.Data, id)) sprites.Insert(0,(id,session.State.X,(session.State.Story?.Guru is{Phase:PcGuruPhase.Lift} lift?lift.LiftY:session.State.Y)-(chased?.Chase?.Landing is{} chaseLanding?chaseLanding.Offset+12:session.State.Story?.GokuCapsule?.Landing is{} capsuleLanding?capsuleLanding.Offset+12:session.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.Landing} landing?landing.VisualOffset+8:session.State.Flying?36:family==1?8:12)-escapePixels,facing==3));
        }
        // Native21 (03:BF62) raises the body while its pose0 shadow
        // remains at the lower-room floor anchor.
        if(session.State.RoomDoor==63&&session.State.Story?.Guru?.Phase==PcGuruPhase.Lift)
            sprites.Add(("field/player/1/16/0",session.State.X,session.State.Y,false));
        if(session.State.CaveBoulder is{} b)
        {
            // 03:B588 clips event-actor anchors before drawing. Rock B8 precedes impact B9.
            bool CaveActorVisible(int wx,int wy)=>unchecked((ushort)(wx-x))<255&&unchecked((ushort)(wy-y))<255;
            if(b.RockVisible&&CaveActorVisible(b.RockX,b.RockY))sprites.Add(($"field/cave-boulder/{b.RockPose&3}",b.RockX,b.RockY,false));
            if(b.ImpactVisible&&CaveActorVisible(b.ImpactX,b.ImpactY))
            {
                var impact=(clock&16)!=0&&session.Data.Images.Any(i=>i.Id=="field/cave-impact/1")?"field/cave-impact/1":"field/cave-impact";
                sprites.Add((impact,b.ImpactX,b.ImpactY,false));
            }
        }
        if(session.State.Story?.Search is{Effect:{Phase:PcSearchEffectPhase.Explosion} effect} search)
        {
            var obj=map.Objects.Single(o=>o.Id==search.Object);var positions=PcSearchTrapRules.Positions(obj.X,obj.Y);var searchFamily=map.PlayerGroup==0?0:1;
            for(var i=0;i<4;i++){var pose=(int)(((i is 0 or 3?clock:effect.Timer)>>1)&3);sprites.Insert(0,(session.Data.Search!.ExplosionImages![searchFamily*4+pose],positions[i].X,positions[i].Y,false));}
        }
        // 03:994C appends cave mouths after field actors, retaining their source
        // origin, palette, priority and lower sprite precedence.
        if (session.Data.FieldMarkers?.Maps.TryGetValue(map.Id, out var markers) == true)
            foreach (var marker in markers)
                if (unchecked((ushort)(marker.X - spriteCameraX)) < 255 && unchecked((ushort)(marker.Y - spriteCameraY)) < 255)
                    sprites.Add((marker.Image, marker.X, marker.Y, false));
        // Scripted actors follow the ordinary player, map objects and cave markers
        // in source OAM. Native25 offsets its shadow256 pixels to the right.
        sprites.AddRange(zarbonActors);
        var spritePixels=new byte[result.Length];var spritePriority=new byte[width*height];
        foreach (var sprite in sprites.AsEnumerable().Reverse())
        {
            var extra = session.Data.LateGoku?.FieldArtwork?.Images.GetValueOrDefault(sprite.Id)
                ?? session.Data.EarthReadinessArtwork?.Images.GetValueOrDefault(sprite.Id)
                ?? session.Data.FieldMarkers?.Images.GetValueOrDefault(sprite.Id)
                ?? session.Data.FieldFlightArtwork?.Images.GetValueOrDefault(sprite.Id);
            if (extra is not null && session.Data.Images.Any(image => image.Id == sprite.Id)) extra = null;
            var image = extra?.Image ?? session.Content.Image(sprite.Id);
            var source = extra?.Pixels ?? session.Content.Pixels(sprite.Id);
            var left=sprite.X-spriteCameraX+(sprite.Flip?image.OriginX-image.Width:-image.OriginX);var top=sprite.Y-spriteCameraY-image.OriginY;
            var risingCopyPuff=session.State.Story?.CopyFrieza is{RevealCadence:1,Phase:PcCopyFriezaPhase.Rise}&&sprite.Id.StartsWith("story/namek/copy-frieza/puff/",StringComparison.Ordinal);
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                // The puff is four small OBJ pieces. The source omits the upper
                // pieces when their Y becomes negative, retaining the lower pair.
                // Static field objects use complete8-pixel OBJ rows too. A row
                // whose encoded Y is negative does not wrap into the top edge.
                if((risingCopyPuff||sprite.Id.StartsWith("field/object/",StringComparison.Ordinal)||
                    session.State.Story?.Escape is not null&&sprite.Id.StartsWith("field/player/",StringComparison.Ordinal))&&
                    (top+(yy&~7)<0||top+(yy&~7)>=240))continue;
                var dx=left+xx;var dy=top+yy;if((uint)dx>=width||(uint)dy>=height)continue;
                if(chased is{Phase:PcGinyuDuoPhase.ChaseArrival,Chase:not null} arrival&&sprite.Y==arrival.OriginY-24&&(sprite.X==arrival.OriginX-8||sprite.X==arrival.OriginX+8)&&sprite.Id.StartsWith("field/npc/1/17/",StringComparison.Ordinal)&&!PcGinyuChaseRules.ColumnVisible(arrival.Chase.ArrivalFrame,sprite.Flip?image.Width-1-xx:xx,yy,sprite.Id.Contains("/36/",StringComparison.Ordinal)?36:37))continue;
                if(session.State.Map==34&&session.NailDoubleFadeFrame is{} nailFade&&sprite.Id.StartsWith("field/npc/",StringComparison.Ordinal)&&sprite.Id.Contains("/39/",StringComparison.Ordinal)&&
                    !PcNailDoubleRules.ColumnVisible(nailFade,sprite.Flip?image.Width-1-xx:xx))continue;
                var sourcePixel=(yy*image.Width+(sprite.Flip?image.Width-1-xx:xx))*4;
                if(source[sourcePixel+3]!=0)
                { source.AsSpan(sourcePixel,4).CopyTo(spritePixels.AsSpan((dy*width+dx)*4,4));spritePriority[dy*width+dx]=image.Priority?[sourcePixel/4]??9; }
            }
        }
        if(customLeader!=null)session.DrawLeader(customLeader,spritePixels,width,height,spriteCameraX,spriteCameraY,spritePriority);
        if(capture is not null){capture.Background=result.ToArray();capture.Sprites=new byte[result.Length];}
        for(var yy=0;yy<height;yy++)for(var xx=0;xx<width;xx++)
        {
            var wx=x+xx;var wy=y+yy+1;var at=yy*width+xx;
            if((uint)wx>=map.Width||(uint)wy>=map.Height||spritePixels[at*4+3]==0)continue;
            var tile=map.Tiles[(wy/8)*(map.Width/8)+wx/8];
            var atlasAt=(tile/(atlas.Width/8)*8+wy%8)*atlas.Width+tile%(atlas.Width/8)*8+wx%8;
            if(spritePriority[at]>(atlas.Priority?[atlasAt]??0))
            {
                spritePixels.AsSpan(at*4,4).CopyTo(result.AsSpan(at*4,4));
                if(capture is not null)spritePixels.AsSpan(at*4,4).CopyTo(capture.Sprites.AsSpan(at*4,4));
            }
        }
        if(width==256&&height==239&&session.IslandFieldOverlay is{} islandOverlay)
            for(var at=0;at<result.Length;at+=4)if(islandOverlay[at+3]!=0)
            {islandOverlay.AsSpan(at,4).CopyTo(result.AsSpan(at,4));if(capture is not null)islandOverlay.AsSpan(at,4).CopyTo(capture.Sprites.AsSpan(at,4));}
        if(session.State.Story?.Guru is{Phase:PcGuruPhase.LowerFade or PcGuruPhase.UpperFade or PcGuruPhase.LowerReturnFade or PcGuruPhase.WorldReturnFade} faded)
        {var brightness=session.Data.TrainingJourney.FieldEntryBrightness[faded.Timer];for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        if(session.State.Story?.Zarbon?.Return is{Phase:PcZarbonReturnPhase.RelocationFade or PcZarbonReturnPhase.FieldFade} relocated)
        {var returnBrightness=session.Data.TrainingJourney.FieldEntryBrightness[relocated.Timer];if(relocated.Phase==PcZarbonReturnPhase.RelocationFade)returnBrightness=(byte)(15-returnBrightness);for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*returnBrightness/15);}
        if(session.State.Story?.Zarbon?.Return is{Phase:PcZarbonReturnPhase.CaptionFadeOut} caption)
        {var brightness=session.Data.VegetaDeparture.FadeOut[caption.Timer-1];for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        if(session.State.Story?.TrainingReturn is{} trainingReturn)
        {var brightness=trainingReturn.Phase==PcTrainingReturnPhase.TravelRequest?0:trainingReturn.Phase==PcTrainingReturnPhase.FadeOut?session.Data.VegetaDeparture.FadeOut[trainingReturn.Timer]:15;for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        if(ginyu?.Phase==PcGinyuFieldPhase.FadeIn)
        {
            var brightness=session.Data.TrainingJourney.FieldEntryBrightness[ginyu.Timer];
            for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);
        }
        if(session.State.Story?.Summoning is{Phase:PcSummoningPhase.FormationFade} summonFade)
        {var brightness=session.Data.TrainingJourney.FieldEntryBrightness[summonFade.Timer];for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);}
        if(session.State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.Reload} caveFade)
        {result=PcBoboReturnRenderer.Fade(result,session.CopyFriezaReloadBrightness(caveFade));}
        if(session.State.Story?.GinyuParty is{} victoryFade)
        {
            var brightness=victoryFade.Phase switch{PcGinyuPartyPhase.MovieFadeOut=>15-session.Data.TrainingJourney.FieldEntryBrightness[victoryFade.Timer],PcGinyuPartyPhase.ReturnFadeIn=>session.Data.TrainingJourney.FieldEntryBrightness[victoryFade.Timer],_=>15};
            for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);
        }
        if(session.State.Story?.GokuCapsule is{} capsuleFade)
        {
            var brightness=capsuleFade.Phase switch
            {
                PcGokuCapsulePhase.PrepareFadeOut or PcGokuCapsulePhase.MovieFadeOut=>15-session.Data.TrainingJourney.FieldEntryBrightness[capsuleFade.Timer],
                PcGokuCapsulePhase.PrepareFadeIn or PcGokuCapsulePhase.ReturnFadeIn=>session.Data.TrainingJourney.FieldEntryBrightness[capsuleFade.Timer],_=>15
            };
            for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);
        }
        PcFieldMenuRenderer.OverlayRetainedFieldLayers(session,result,width,height);
        if(session.State.Story?.Escape is{Phase:PcFieldEscapePhase.FadeOut or PcFieldEscapePhase.FadeIn} escaped)
        {var brightness=session.Data.TrainingJourney.FieldEntryBrightness[escaped.Timer];if(escaped.Phase==PcFieldEscapePhase.FadeOut)brightness=(byte)(15-brightness);for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);}
        if(session.HealingTankBrightness is <16 and >=0)
            for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*session.HealingTankBrightness/16);
        HealerBrightness(session,result);
        PcRadarRenderer.Overlay(session,result,width,height);
        if(width==256&&height==239&&(session.State.Story?.Zarbon?.Phase==PcZarbonPhase.IntroductionWindow||session.State.Story?.Zarbon?.Return is{BulmaOpeningTicks:>=3}))
        {
            result=PcDialogueRenderer.ComposePage(session,result,new PcDialoguePage(null,"",Family:2),continuation:false);
            // The initial empty tilemap has cream behind the not-yet-loaded portrait.
            var cream=result.AsSpan((151*256+24)*4,4).ToArray();
            for(var py=159;py<191;py++)for(var px=32;px<64;px++)cream.CopyTo(result.AsSpan((py*256+px)*4,4));
        }
        result=ComposeCopyFriezaReturn(session,result,width,height);
        session.DrawModCue(result,width,height);
        return PcBoboReturnRenderer.Compose(session,PcNailDoubleRenderer.ComposeClosing(session,result,width,height),width,height);
    }
    private static (int X,int Y) ZarbonFlightStep(PcSession session)
    {
        if(session.State.Story?.Zarbon?.Return is{Route:{Stage:2} path} r)
        {
            var step=session.Data.Zarbon.Return.Routes[r.Phase==PcZarbonReturnPhase.FirstFlight?0:1][path.Segment-1];
            if(path.Remaining<step.Duration)
                return step.Direction switch{0=>(0,step.Speed),1=>(0,-step.Speed),2=>(-step.Speed,0),_=>(step.Speed,0)};
        }
        return (0,0);
    }
    private static bool AppendZarbonFlight(PcSession s,List<(string Id,int X,int Y,bool Flip)> sprites)
    {
        var r=s.State.Story?.Zarbon?.Return;if(r is null||r.Transition is null&&!s.State.Flying)return false;
        var d=s.Data.Zarbon.Return;var x=s.State.X;var y=s.State.Y;var facing=s.State.Facing;var flip=facing==3;var clock=(int)s.State.Ticks;
        var player=new List<(string,int,int,bool)>();
        if(r.Transition is{} transition&&!(transition.Landing&&transition.Stage==0)){player.Add((d.Player(transition.Pose,flip),x,y-transition.Offset-12,false));player.Add((d.Player(0,flip),x,y,false));}
        else
        {
            var offset=36-((clock&8)!=0?1:0);var pose=s.Data.FlyingPoses[facing]+((clock&8)!=0?1:0);player.Add((d.Player(pose,flip),x,y-offset,false));
            if((clock&1)!=0)
            {
                player.Add((d.Streak(facing),x,y-offset,false));var height=d.ShadowHeights[(y/32)*d.ShadowColumns+x/32];var displacement=height==1?0:(height*4)&255;
                player.Add((d.Player(0,flip),x,y-displacement+8+(height==0?2:0),false));
            }
        }
        sprites.InsertRange(0,player);return true;
    }
    public static byte[] RenderMap(PcContent content, PcMap map, int x, int y, int width, int height,string? atlasOverride=null)
        => RenderMap(content, map, x, y, width, height, 0, atlasOverride);

    public static byte[] RenderMap(PcContent content, PcMap map, int x, int y, int width, int height,
        long frameClock, string? atlasOverride = null,(int Top,int Bottom)? retainedRows=null)
    {
        var atlasId = atlasOverride ?? map.Atlas;
        var atlas = content.Image(atlasId); var pixels = content.Pixels(atlasId);
        var water = content.Data.FieldWater?.Maps.GetValueOrDefault(map.Id);
        var subtraction = 0;
        if (map.Interior || water is not null && !water.AtlasSubtractions.TryGetValue(atlasId, out subtraction)) water = null;
        var image = new byte[checked(width * height * 4)];
        for (var row = 0; row < height; row++) for (var col = 0; col < width; col++)
        {
            var xx = x + col; var yy = y + row;
            if(retainedRows is{} cache){if(yy<cache.Top)yy+=256;else if(yy>=cache.Bottom+8)yy-=256;}
            if ((uint)xx >= map.Width || (uint)yy >= map.Height) continue;
            var tile = map.Tiles[(yy / 8) * (map.Width / 8) + xx / 8];
            var source = ((tile / (atlas.Width / 8) * 8 + yy % 8) * atlas.Width + tile % (atlas.Width / 8) * 8 + xx % 8) * 4;
            var target = image.AsSpan((row * width + col) * 4, 4);
            pixels.AsSpan(source, 4).CopyTo(target);
            water?.CopyColor(source / 4, frameClock, subtraction, target);
        }
        return image;
    }
}
