namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleRenderer
{
    public const int Width=256,Height=128,FirstRow=40;
    private sealed class VisualSurface(int height = Height)
    {
        public readonly byte[] Sprites=new byte[Width*height*4],SpriteDepth=new byte[Width*height],TerrainDepth=new byte[Width*height];
    }
    [ThreadStatic] private static VisualSurface? visualSurface;

    public static void RenderBackdrop(PcContent content,int arena,PcMotionFrame f,Span<byte> result,byte[]? depth=null)
        =>RenderBackdrop(content,arena,f,result,depth,null);
    // Optional resolved backdrop belongs below the live planes, unlike an
    // opaque complete-scene fill. Preserve the old public overload/semantics.
    public static void RenderBackdrop(PcContent content,int arena,PcMotionFrame f,Span<byte> result,byte[]? depth,PcBattleBackdrop? backdrop,byte[]? custom=null)
    {
        if(result.Length!=Width*Height*4)throw new ArgumentException("Wrong battle surface size.",nameof(result));
        RenderBackdropRows(content, arena, f, result, FirstRow, depth, backdrop,custom);
    }

    internal static void RenderBackdropRows(PcContent content, int arena, PcMotionFrame f,
        Span<byte> result, int firstRow, byte[]? depth, PcBattleBackdrop? backdrop,byte[]? custom=null)
    {
        var height = result.Length / (Width * 4);
        if(depth is not null){if(depth.Length!=Width*height)throw new ArgumentException("Wrong battle depth surface.");Array.Clear(depth);}
        if(custom!=null && (f.Layers&12)!=0 && firstRow+height<=168)
        {
            custom.AsSpan(firstRow*1024,result.Length).CopyTo(result);return;
        }
        var bank=content.Data.BattleArtwork!.Motion!;var planes=bank.Planes[arena];var color=backdrop??bank.Backdrops[arena];
        for(var at=0;at<result.Length;at+=4){result[at]=color.R;result[at+1]=color.G;result[at+2]=color.B;result[at+3]=255;}
        for(var layer=0;layer<4;layer++)
        {
            var near=(layer&1)!=0;if((f.Layers&(near?4:8))==0)continue;
            var pixels=content.Pixels(planes[layer]);var sx=near?f.NearX:f.FarX;var sy=near?f.NearY:f.FarY;
            for(var y=0;y<height;y++)for(var x=0;x<Width;x++)
            {var source=(((y+firstRow+1+sy)&511)*512+((x+sx)&511))*4;if(pixels[source+3]==0)continue;var target=(y*Width+x)*4;pixels.AsSpan(source,4).CopyTo(result.Slice(target,4));if(depth is not null)depth[y*Width+x]=(byte)(layer switch{0=>1,1=>2,2=>4,_=>5});}
        }
    }
    public static byte[]? RenderContinuationUpper(PcSession game)
    {
        if (RenderTrainingUpper(game) is { } training) return training;
        if (RenderSyougekihaUpper(game) is { } shockwave) return shockwave;
        if (RenderFixedSceneUpper(game) is { } fixedScene) return fixedScene;
        var battle = game.State.Battle;
        // A physical clip can start without a full-screen graphics snapshot
        // after another action. Its terrain uses the same scroll on both sides
        // of the 40-row boundary, including camera shake and flash frames.
        if (battle?.Presentation is { MotionClip: {} motionIndex } physical &&
            game.Data.BattleArtwork?.Motion is {} bank)
        {
            var f = bank.Clips[motionIndex].Frames[physical.Frame];
            PcBattleBackdrop? fill = null;
            if (battle.PhysicalVisuals?.GetValueOrDefault(physical.Event) is {} visual &&
                bank.FindTrack(visual.Effect,visual.Air,physical.EnemyAttacks,visual.Flags,visual.Strong,visual.Result)?.Visuals is {} indexOfVisual &&
                bank.Visuals is {} shade)
            {
                var current = shade.Clips[indexOfVisual].Frames[physical.Frame];
                int style = shade.PaletteStyles[physical.EnemyAttacks ? physical.EnemyIdentity : physical.PlayerIdentity];
                fill = current.Fills[style];
                if (fill != null || current.TerrainMask >= 0)
                    f = f with { Layers = fill != null ? 0 : current.TerrainMask };
            }
            var top = new byte[Width*FirstRow*4];
            var ground = game.BattleTerrain;
            RenderBackdropRows(game.Content, game.CombatBackgroundIndex(ground), f, top, 0, null, fill,game.ProjectBackdrop);
            return top;
        }
        if (battle?.Presentation is not { SkillClip: { } index } presentation ||
            battle.SkillVisuals?.GetValueOrDefault(presentation.Event)?.Scene != 7 ||
            game.Data.BattleArtwork?.Skills?.ContinuationPalettes is not { UpperBackgrounds: { } bands } colors)
            return null;
        var art = game.Data.BattleArtwork;
        var clip = art.Skills.Clips[index];
        var frame = presentation.Frame;
        var actor = presentation.EnemyAttacks ? presentation.EnemyIdentity : presentation.PlayerIdentity;
        var color = colors.Frame(index, actor, frame);
        var motion = clip.Motion.Frames[frame] with { Layers = clip.Visuals.Frames[frame].TerrainMask };
        var terrain = game.BattleTerrain;
        var arena = game.CombatBackgroundIndex(terrain);
        var pixels = new byte[256 * 40 * 4];
        RenderBackdropRows(game.Content, arena, motion, pixels, 0, null, color.Fill,game.ProjectBackdrop);
        if (color.UpperBackground is { } key)
        {
            var overlay = bands[key];
            for (var at = 0; at < pixels.Length; at += 4)
                if (overlay[at + 3] != 0) overlay.AsSpan(at, 4).CopyTo(pixels.AsSpan(at, 4));
        }
        return pixels;
    }

    public static void RenderShadows(PcContent content,PcMotionFrame f,PcShadowState state,int player,int enemy,Span<byte> result,byte[]? depth=null)
    {
        if(result.Length!=Width*Height*4)throw new ArgumentException("Wrong battle surface size.",nameof(result));
        if(!state.Enabled||content.Data.BattleArtwork?.Motion?.Shadows is not{} bank)return;
        RenderShadowsRows(content,f,state,player,enemy,result,depth,FirstRow);
    }
    internal static void RenderShadowsRows(PcContent content,PcMotionFrame f,PcShadowState state,int player,int enemy,Span<byte> result,byte[]? depth,int firstRow)
    {
        if(!state.Enabled||content.Data.BattleArtwork?.Motion?.Shadows is not{} bank)return;
        var surfaceHeight=result.Length/(Width*4);
        var near=(f.Layers&4)!=0;var baseline=near?112:456;var scroll=near?f.NearY:f.FarY;
        for(var side=1;side>=0;side--)
        {
            if(side==0?!state.Left:!state.Right)continue;var id=side==0?player:enemy;var x=side==0?f.LeftX:f.RightX;var y=side==0?f.LeftY:f.RightY;
            if((uint)id>=106)continue;var style=bank.Styles[id];var height=(y+scroll)&65535;var distance=(baseline-height)&65535;var size=style.Wide?12:10;
            if(height>baseline){if(distance<65532)continue;}else{size=distance>=32?14:size-distance/8*2;if(size<6)size=14;}
            var t=bank.Textures[(size-6)/2];var pixels=content.Pixels(t.Image);x=(x+style.OffsetX-f.CameraX)&65535;y=(baseline+style.OffsetY-scroll)&65535;if(x>=32768)x-=65536;
            for(var yy=0;yy<t.Height;yy++)for(var xx=0;xx<t.Width;xx++)
            {
                var at=(yy*t.Width+xx)*4;if(pixels[at+3]==0)continue;var dx=x-t.OriginX+xx;var dy=y-t.OriginY+yy-firstRow;
                if((uint)dx>=Width||(uint)dy>=surfaceHeight)continue;pixels.AsSpan(at,4).CopyTo(result.Slice((dy*Width+dx)*4,4));if(depth is not null)depth[dy*Width+dx]=6;
            }
        }
    }
    public static void RenderEffects(PcContent content,PcEffectSprite[] sprites,Span<byte> result,byte[]? depth=null)
        =>RenderEffects(content,sprites,result,depth,null);

    public static void RenderEffects(PcContent content,PcEffectSprite[] sprites,Span<byte> result,byte[]? depth,PcSkillPaletteView? palette)
    {
        if(result.Length!=Width*Height*4)throw new ArgumentException("Wrong battle surface size.",nameof(result));
        RenderEffectsRows(content, sprites, result, depth, palette, FirstRow);
    }

    internal static void RenderEffectsRows(PcContent content, PcEffectSprite[] sprites,
        Span<byte> result, byte[]? depth, PcSkillPaletteView? palette, int firstRow)
    {
        var height = result.Length / (Width * 4);
        // Earlier original placements are in front of later placements.
        for(var i=sprites.Length-1;i>=0;i--)
        {
            var s=sprites[i];var pixels=palette is null?content.Pixels(s.Image):palette.Pixels(content,s.Image);var size=pixels.Length==256?8:16;
            for(var y=0;y<size;y++)for(var x=0;x<size;x++)
            {
                var at=((s.Flip?size-1-y:y)*size+(s.Mirror?size-1-x:x))*4;if(pixels[at+3]==0)continue;
                var xx=s.X+x;var yy=((s.Y+y)&255)-firstRow;if((uint)xx>=Width||(uint)yy>=height)continue;
                pixels.AsSpan(at,4).CopyTo(result.Slice((yy*Width+xx)*4,4));if(depth is not null)depth[yy*Width+xx]=s.Depth??6;
            }
        }
    }
    public static void RenderImpact(PcContent content,string image,Span<byte> result,byte[] depth)
        =>RenderImpact(content,image,result,depth,null);

    public static void RenderImpact(PcContent content,string image,Span<byte> result,byte[] depth,PcSkillPaletteView? palette)
    {
        var metadata=content.Image(image);var pixels=palette is null?content.Pixels(image):palette.Pixels(content,image);var priorities=metadata.Priority!;
        for(var at=0;at<Width*Height;at++)if(pixels[at*4+3]!=0&&priorities[at]>depth[at]){pixels.AsSpan(at*4,4).CopyTo(result.Slice(at*4,4));depth[at]=priorities[at];}
    }
    public static byte[] Render(PcSession game,int selectedPlayer=0,int selectedEnemy=0,byte[]? buffer=null,bool includeTerrain=true)
    {
        var battle=game.State.Battle??throw new InvalidOperationException("No battle scene.");
        return RenderCore(game,battle,selectedPlayer,selectedEnemy,buffer,includeTerrain,null);
    }
    internal static byte[] RenderSuspended(PcSession game,PcBattleState battle,PcBattleHudFrame hud)=>RenderCore(game,battle,0,0,null,true,hud);
    private static byte[] RenderCore(PcSession game,PcBattleState b,int selectedPlayer,int selectedEnemy,byte[]? buffer,bool includeTerrain,PcBattleHudFrame? hudOverride)
    {
        var state=game.State;
        var a=game.Data.BattleArtwork??throw new InvalidOperationException("Battle artwork is not installed.");
        var terrain=game.BattleTerrain;
        var result=buffer??new byte[Width*Height*4];
        if(result.Length!=Width*Height*4)throw new ArgumentException("Wrong battle surface size.",nameof(buffer));
        var drawSurface=result;byte[]? drawDepth=null;
        var p=hudOverride is null?b.Presentation:null;var e=p is null?null:b.Events[p.Event];
        if(game.NappaFinaleActive){game.RenderNativeBattleFull()!.Pixels.AsSpan(40*256*4,128*256*4).CopyTo(result);return result;}
        if(p?.NativeHeader is not null)
        {
            var header=game.RenderNativeSelection()??throw new InvalidDataException("Missing native selection drawing.");
            header.CopyTo(result,0);return result;
        }
        if(game.ActiveSuperSaiyan is{} super)
        {
            var pixels=PcTransformationRenderer.RenderArena(game.Content,a.Skills!.Clips[super.Clip],p!.Frame,(game.CombatBackgroundIndex(terrain)),includeTerrain);
            pixels.CopyTo(result,0);return result;
        }
        if(p?.NativeSkill is not null)
        {
            var native=game.ActiveNativeSelectedSkill()??throw new InvalidDataException("Missing native selected-skill player.");
            native.Render(p.Frame).CopyTo(result,0);return result;
        }
        if(hudOverride is null&&game.RenderFiniteBodyAppearance() is{} bodyAppearance)
        {bodyAppearance.CopyTo(result,0);return result;}
        var hud=hudOverride??game.BattleHud;
        var player=p?.PlayerIdentity??hud.Party[Math.Clamp(selectedPlayer,0,hud.Party.Length-1)].Id;
        var enemy=p?.EnemyIdentity??hud.Enemies[Math.Clamp(selectedEnemy,0,hud.Enemies.Length-1)].Id;
        if(p?.SkillClip is{} commonClip&&b.SkillVisuals?.GetValueOrDefault(p.Event)?.Scene is PcOrdinaryBarrageContext.Scene or PcTimeFreezeContext.Scene or PcSyougekihaContext.Scene or PcGroupedExplosionContext.Scene)
        {
            var arena=game.CombatBackgroundIndex(terrain);
            var pulse=b.SkillVisuals![p.Event];
            var palette=p.EffectPalettePhase is{} phase?a.Skills!.PaletteAnimations!.Frame(commonClip,phase,p.Frame,p.PalettePhase??0):null;
            PcResolvedSkillRenderer.Render(game.Content,a.Skills!.Clips[commonClip],p.Frame,player,enemy,arena,includeTerrain,pulse.PlayerPalettePulse,pulse.EnemyPalettePulse,p.PalettePhase??0,palette).CopyTo(result,0);return result;
        }
        if(p is not null && HeldRaditzFrame(game) is{} holding)
        {
            PcTransformationRenderer.RenderArena(game.Content,a.Skills!.Clips[holding.Clip],holding.Frame,
                game.CombatBackgroundIndex(terrain),includeTerrain).CopyTo(result,0);
            return result;
        }
        if(p is not null&&(p.MotionClip is not null||p.SkillClip is not null)&&a.Motion is{} bank)
        {
            var skill=p.SkillClip is{} sc?a.Skills!.Clips[sc]:null;
            var f=(skill?.Motion??bank.Clips[p.MotionClip!.Value]).Frames[p.Frame];
            PcEffectFrame? effects=null;PcVisualFrame? visualFrame=null;var style=0;
            if(b.PhysicalVisuals is{} visuals&&visuals.TryGetValue(p.Event,out var visual)&&bank.FindTrack(visual.Effect,visual.Air,e!.EnemyActor,visual.Flags,visual.Strong,visual.Result) is{} track)
            {
                if(bank.Effects is{} fx&&track.Effects is{} fxIndex)effects=fx[fxIndex].Frames[p.Frame];
                if(bank.Visuals is{} shade&&track.Visuals is{} visualIndex){visualFrame=shade.Clips[visualIndex].Frames[p.Frame];style=shade.PaletteStyles[p.EnemyAttacks?enemy:player];}
            }
            if(skill is not null){effects=skill.Effects[p.Frame];visualFrame=skill.Visuals.Frames[p.Frame];style=0;}
            // Scene12 retains the live field on its first drawing boundary.
            // Subsequent source uploads own the repurposed BG3/4 planes.
            if(skill is not null&&p.Frame==0&&b.SkillVisuals?.TryGetValue(p.Event,out var giantEntry)==true&&giantEntry.Scene==PcGiantPhysicalContext.Scene)
                visualFrame=visualFrame! with{TerrainMask=f.Layers&12};
            if(skill is not null&&b.SkillVisuals?.TryGetValue(p.Event,out var scene)==true&&scene.Scene==7&&a.Skills!.ContinuationPalettes is{} palettes)
            {
                var color=palettes.Frame(p.SkillClip!.Value,p.EnemyAttacks?enemy:player,p.Frame);
                visualFrame=visualFrame! with{Overlays=[color.Image],Fills=[color.Fill]};
            }
            var surface=visualFrame is null?null:visualSurface??=new();
            if(surface is not null){Array.Clear(surface.Sprites);Array.Clear(surface.SpriteDepth);drawSurface=surface.Sprites;drawDepth=surface.SpriteDepth;}
            if(includeTerrain)RenderBackdrop(game.Content,(game.CombatBackgroundIndex(terrain)),visualFrame is{TerrainMask:>=0}?f with {Layers=visualFrame.TerrainMask}:f,result,surface?.TerrainDepth,null,game.ProjectBackdrop);else{Array.Clear(result);if(surface is not null)Array.Clear(surface.TerrainDepth);}
            if(visualFrame?.Fills[style] is{} fill)for(var at=0;at<result.Length;at+=4){result[at]=fill.R;result[at+1]=fill.G;result[at+2]=fill.B;result[at+3]=255;}
            var guarded=a.Poses!.Families[enemy] is 19 or 20;
            if(effects?.Shadows is{} shadows)
            {
                if(guarded&&visualFrame is not null)shadows=shadows with {Left=shadows.Left||visualFrame.LeftGuarded,Right=shadows.Right||visualFrame.RightGuarded};
                RenderShadows(game.Content,f,shadows,player,enemy,drawSurface,drawDepth);
            }
            if(effects is not null)RenderEffects(game.Content,effects.Back,drawSurface,drawDepth);
            if(visualFrame is null){Project(player,f.LeftX,f.LeftY,f.LeftPose,f.LeftFlags,255);Project(enemy,f.RightX,f.RightY,f.RightPose,f.RightFlags,255);}
            else{Project(enemy,f.RightX,f.RightY,f.RightPose,f.RightFlags,guarded&&visualFrame.RightGuarded?(byte)255:visualFrame.RightColumns);Project(player,f.LeftX,f.LeftY,f.LeftPose,f.LeftFlags,guarded&&visualFrame.LeftGuarded?(byte)255:visualFrame.LeftColumns);}
            if(effects is not null)RenderEffects(game.Content,effects.Front,drawSurface,drawDepth);
            if(surface is not null)
            {
                for(var at=0;at<Width*Height;at++)if(surface.Sprites[at*4+3]!=0&&surface.SpriteDepth[at]>surface.TerrainDepth[at]){surface.Sprites.AsSpan(at*4,4).CopyTo(result.AsSpan(at*4,4));surface.TerrainDepth[at]=surface.SpriteDepth[at];}
                if(visualFrame!.Overlays[style] is{} image)RenderImpact(game.Content,image,result,surface.TerrainDepth);
            }
            // Source1D8045/8052 selects HUD atphysicalscanline167. This
            // complete scene owners retain127arena rows; the PC host owns the HUD.
            if(skill is not null&&b.SkillVisuals?.TryGetValue(p.Event,out var viewport)==true&&(viewport.Scene is PcGiantPhysicalContext.Scene or PcJumpTrainingContext.Scene or PcMoonPresentationContext.Scene or PcMoonPhysicalContext.Scene or PcNormalMenuSkillContext.Scene or PcGroupedKiContext.Scene or PcCopyPresentationContext.Scene||viewport.Action==4))result.AsSpan((Height-1)*Width*4,Width*4).Clear();
            return result;
            void Project(int id,int x,int y,int pose,int flags,byte columns)
            {
                if(columns==0)return; // Resolved complete-OAM scenes own these bodies, including giant layouts without column metadata.
                var mirror=(flags&64)!=0;var flip=(flags&128)!=0;
                var delta=a.Poses!.Offset(id,pose,mirror);x=(x+delta.X)&65535;y=(y+delta.Y)&65535;
                if(!(x>=56&&x<200&&y<192)){x=(x-f.CameraX)&65535;y=(y-f.CameraY)&65535;}
                if(x>=32768)x-=65536;if(y>=32768)y-=65536;
                // Offsets are already projected; do not apply them twice.
                Actor(id,x,y,mirror,false,pose,flip,true,columns,(flags>>4)&3);
            }
        }
        game.Content.Pixels(a.Backgrounds[(game.CombatBackgroundIndex(terrain,game.InKingKaiTraining||game.InGravityTraining||game.InPiccoloTraining))]).AsSpan(FirstRow*Width*4,Width*Height*4).CopyTo(result);
        var left=64;var right=192;var flash=false;var playerPose=-1;var enemyPose=-1;
        if(p is not null)
        {
            // Saved, deterministic PC staging. All source sprites and arena
            // artwork are retained; special-move source tracks are not claimed.
            var move=e!.Action==0&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit;
            var t=p.Frame;var offset=move?(t<12?t*5:t<24?(24-t)*5:0):0;
            if(p.PoseTimeline&&a.Poses is{} sequence)
            {
                var end=12+Math.Max(sequence.Action(true,0).Poses.Length,e.Missed?0:sequence.Action(false,0).Poses.Length);
                offset=t<12?t*5:t<end?60:Math.Max(0,60-(t-end)*5);
            }
            if(p.EnemyAttacks)right-=offset;else left+=offset;
            if(p.PoseTimeline&&a.Poses is{} poses&&(a.LargeActors[player]&128)==0&&(a.LargeActors[enemy]&128)==0)
            {
                var attack=t<12?9:poses.Action(true,0).PoseAt(t-12);
                var reaction=t<12||e.Missed?5:poses.Action(false,0).PoseAt(t-12);
                playerPose=p.EnemyAttacks?reaction:attack;enemyPose=p.EnemyAttacks?attack:reaction;
            }
            flash=!PcSolarFlareContext.ReceiptOnly(b,p.Event)&&!e.Missed&&(e.Damage>0||e.Kind is PcBattleEventKind.SolarFlare or PcBattleEventKind.Paralysis or PcBattleEventKind.PsychoBeam or PcBattleEventKind.TimeFreeze)&&t is >=12 and <24&&(t&2)==0;
            if(e.Kind is PcBattleEventKind.Transformation or PcBattleEventKind.SuperSaiyan or PcBattleEventKind.PowerBoost or PcBattleEventKind.SpiritCharge)
                for(var y=8;y<Height-8;y++)for(var x=8;x<Width-8;x++)if(((x+y+p.Frame)&15)==0)Mark(x,y,255,218,80);
        }
        if(p is null&&a.Motion?.Shadows is not null)
        {
            var idle=new PcMotionFrame(left,112,5,2,right,112,5,69,0,0,0,0,0,344,28);
            RenderShadows(game.Content,idle,new(true,(a.LargeActors[player]&128)==0,(a.LargeActors[enemy]&128)==0),player,enemy,result);
        }
        Actor(player,left,112,false,flash&&p!.EnemyAttacks,playerPose);
        Actor(enemy,right,112,true,flash&&!p!.EnemyAttacks,enemyPose);
        return result;

        void Mark(int x,int y,byte red,byte green,byte blue,byte depth=9)
        {if((uint)x>=Width||(uint)y>=Height)return;var at=(y*Width+x)*4;drawSurface[at]=red;drawSurface[at+1]=green;drawSurface[at+2]=blue;drawSurface[at+3]=255;if(drawDepth is not null)drawDepth[y*Width+x]=depth;}
        void Actor(int id,int x,int y,bool mirror,bool hit,int selectedPose,bool flip=false,bool projected=false,byte columns=255,int depthXor=0)
        {
            var pose=selectedPose>=0?selectedPose:(a.LargeActors[id]&128)!=0?0:5;
            if(!projected&&a.Poses is{} poses){var delta=poses.Offset(id,pose,mirror);x+=delta.X;y+=delta.Y;}
            if(id is 40 or 41 or 42&&pose==2&&p is not null&&b.PhysicalVisuals?.GetValueOrDefault(p.Event)?.Effect==9)pose=1;
            PcImage? image;
            byte[] pixels;
            if (game.OpponentAt(selectedEnemy) is { Independent:true, CampaignReactions:false } foe && id == foe.Actor.Id)
            {
                var sheet = foe.Sheet;
                int cell = Array.FindIndex(sheet.Images, i => i.Id == (hit ? "hurt" : pose switch
                {
                    9 => "dash", 6 => "strike", 5 => "guard", _ => "idle"
                }));
                if (cell < 0) cell=sheet.Index("idle");
                image = sheet.Images[cell]; pixels=sheet.Pixels[cell].Value;
            }
            else
            {
                image = game.Content.BattlePose(id, pose);
                if (image is null) return;
                pixels=game.Content.Pixels(image.Id);
            }
            var origin=mirror?image.OriginX-image.Width:-image.OriginX;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                var at=((flip?image.Height-1-yy:yy)*image.Width+(mirror?image.Width-1-xx:xx))*4;if(pixels[at+3]==0)continue;
                if(image.Columns is{} groups&&(columns&(1<<groups[at/4]))==0)continue;var priority=(byte)(3+(((image.Priority?[at/4]??9)/3-1)^depthXor)*3);
                Mark(x+origin+xx,y+(flip?image.OriginY-image.Height:-image.OriginY)+yy-FirstRow,hit?(byte)255:pixels[at],hit?(byte)255:pixels[at+1],hit?(byte)255:pixels[at+2],priority);
            }
        }
    }
}
