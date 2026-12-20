using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

internal static class PcModMotion
{
    internal static PcSkillClip Build(PcModSheet sheet, PcModAnimation move, ref int total)
    {
        var frames = new List<PcMotionFrame>();
        var effects = new List<PcEffectFrame>();
        var cues = new List<PcMotionCue>();
        var visuals = new List<PcVisualFrame>();
        if(move.Keys is not {Length: >= 1 and <= 128})throw new InvalidDataException("Use 1..128 keys per move.");
        var previous = move.Keys[0];
        bool struck = false;
        foreach (var key in move.Keys)
        {
            if (key == null || key.Frames is < 1 or > 600 || frames.Count + key.Frames > 1800 ||
                key.Shake is < 0 or > 8 || !Point(key.X, key.Y) || (total += key.Frames) > 262144)
                throw new InvalidDataException($"Invalid duration, position, shake or animation budget in {move.Id}.");
            // Stay in the campaign recoil pose until the damage close-up.
            struck |= key.Impact;
            int pose = sheet.Index(key.Pose);
            if (key.Projectile is {} shot)
            {
                sheet.Index(shot.Pose);
                if (shot.Trail is {} trail) sheet.Index(trail);
                if (!Point(shot.X, shot.Y) || !Point(shot.ToX, shot.ToY))
                    throw new InvalidDataException("Projectile outside battle area in " + move.Id);
            }
            if (key.Sound != null)
                cues.Add(new(frames.Count, key.Sound switch
                {
                    "pulse" => 28, "hit" => 29, "click" => 2,
                    _ => throw new InvalidDataException("Use pulse, hit or click in " + move.Id)
                }));
            for (int i = 0; i < key.Frames; i++)
            {
                int dx = (i % 4 < 2 ? 1 : -1) * key.Shake;
                int dy = ((i + 1) % 4 < 2 ? 1 : -1) * key.Shake / 2;
                int Slide(int a, int b) => a + (b - a) * (i + 1) / key.Frames;
                frames.Add(new(60 - dx, 111 - dy, struck ? 3 : 5, 0,
                    Slide(previous.X, key.X) - dx, Slide(previous.Y, key.Y) - dy, pose, 64,
                    0, 0, dx, dy, dx / 2, 344 + dy / 2, 12));
                PcEffectSprite[] front = key.Projectile is {} p
                    ? Projectile(p, frames[^1].RightX, p.Y == p.ToY ? p.Y - dy : frames[^1].RightY,
                        Slide(p.X, p.ToX) - dx, Slide(p.Y, p.ToY) - dy)
                    : [];
                effects.Add(new(front, []) { Shadows = new(true, true, true) });
                visuals.Add(new([null], [null], 255, 255, key.Impact, false, 12));
            }
            previous = key;
        }
        return PcSkillBankCodec.PackMove(new()
        {
            Motion = new() { Frames = frames.ToArray(), Cues = cues.ToArray() },
            Effects = effects.ToArray(), Visuals = new() { Frames = visuals.ToArray() }
        }, sheet.Images);

        static PcEffectSprite[] Projectile(PcModShot shot, int originX, int originY, int x, int y)
        {
            var tip = new PcEffectSprite(shot.Pose, x, y, true, false) { Depth = 12 };
            if (shot.Trail is not {} trail) return [tip];
            // Leave room for the actor. Overlap 32px segments so a moving tip
            // stays joined to the beam even when the camera or attacker shakes.
            int dx = x - originX, dy = y - originY;
            int length = (int)Math.Sqrt(dx * dx + dy * dy);
            var sprites = new List<PcEffectSprite>();
            for (int d = 32; d < length - 10; d += 24)
                sprites.Add(new(trail, originX + dx * d / length, originY + dy * d / length,
                    true, false) { Depth = 12 });
            sprites.Add(tip);
            return sprites.ToArray();
        }

        static bool Point(int x, int y) => x is >= 8 and <= 247 && y is >= 8 and <= 159;
    }
}

public static partial class PcSkillBankCodec
{
    // Use the campaign's delta/hold encoding and materialize only on first use.
    internal static PcSkillClip PackMove(PcSkillClip source, PcImage[] images)
    {
        var bytes = Write([source], images);
        int start = magic.Length + 2 * sizeof(int);
        int[] lengths = [bytes.Length - start];
        var header = bytes[..start];
        var commands = PcSkillCommands.Encode(bytes, start, lengths);
        var asset = new PcSkillBankAsset(Entry, Convert.ToHexString(SHA256.HashData(bytes)), 1,
            [new(source.FrameCount, source.Motion.Cues)]);
        return new(source.FrameCount, () => Read([.. header, .. PcSkillCommands.Decode(commands, lengths)], asset, images)[0]);
    }
}

public sealed partial class PcSession
{
    // Keep the campaign frame coordinate for the HUD and existing saves.
    // Custom clips have their own authored durations in 60 Hz ticks.
    // The damage caption can retain the final pose behind its text. That
    // held image is no longer an active animation tick.
    public int? ModAttackFrame => State.Battle?.Presentation is
        { SyougekihaResultCaption: null, TrainingCaption: null } ? ModContact()?.Frame : null;

    internal (PcModOpponent Attacker, PcModMove Move, int Frame)? ModContact()
    {
        if (State.Battle is not { Presentation: { NativeHeader: null, NativeResult: null, Frames: > 0 } p } battle ||
            p.Frame < 0 || p.Frame >= p.Frames ||
            !PhysicalPoseEvent(battle.Events[p.Event])) return null;
        var ev = battle.Events[p.Event];
        var attacker = ev.EnemyActor ? OpponentAt(ev.Actor) : ModHero(ev.Actor);
        if (attacker == null || ev.EnemyActor && p.EnemyIdentity != attacker.Actor.Id) return null;
        // A stock dodge uses the paired campaign movie when the sheet matches.
        if (ev.Missed && ev.EnemyActor && ModHero(ev.Target) == null &&
            (p.MotionClip != null || p.NativeSkill != null)) return null;
        var id = battle.ModMoves?.GetValueOrDefault(p.Event);
        if (!ev.EnemyActor && id == null && ev.Kind == PcBattleEventKind.Damage) return null;
        // Pursuit, counter and follow-up contacts have no paid move of their own.
        // Keep the current form's sheet instead of showing the template actor.
        var move = attacker.Moves.FirstOrDefault(m => m.Source.Id == id)
            ?? attacker.Moves.First(m => m.Source.KiCost == 0);
        return (attacker, move, p.Frame * (move.Clip.FrameCount - 1) / Math.Max(1, p.Frames - 1));
    }

    private int NextAttackFrame(PcBattlePresentation p)
    {
        if (Content.ModStory == null || p.NativeGraphics?.Interactive != null ||
            p.SyougekihaResultCaption != null || p.TrainingCaption != null ||
            ModContact() is not {} contact)
            return p.Frame + 1;

        int count = contact.Move.Clip.FrameCount;
        if (count >= p.Frames) return p.Frame + 1;
        if (contact.Frame == count - 1) return p.Frames;

        // Invert ModContact's floor division. Move directly to the first
        // campaign tick that displays the next sprite, including its sound.
        return ((contact.Frame + 1) * (p.Frames - 1) + count - 2) / (count - 1);
    }

    internal void DrawModContact(byte[] screen, PcModOpponent attacker, PcModMove attack, int index)
    {
        var battle = State.Battle!;
        var p = battle.Presentation!;
        var ev = battle.Events[p.Event];
        RenderMove(Content, screen, attacker.Sheet, ev.EnemyActor ? p.EnemyIdentity : p.PlayerIdentity,
            attack.Clip, index, ev.EnemyActor ? p.PlayerIdentity : p.EnemyIdentity,
            CombatBackgroundIndex(BattleTerrain), ev.Missed, State.Flying, !ev.EnemyActor,
            ev.EnemyActor ? ModHero(ev.Target) : OpponentAt(ev.Target),ProjectBackdrop);
    }

    // A native movie stores its enemy as finished pixels. For a custom
    // defender, replay the physical track's positions with the mod sheet.
    // The movie still owns damage, input gates, sound and the event clock.
    internal void DrawModDefense(byte[] screen,PcModOpponent? foe,PcModOpponent? hero,int player,
        PcBattlePresentation p,PcBattleEvent strike,bool waiting)
    {
        var art=Data.BattleArtwork!;
        var battle=State.Battle!;
        int arena=CombatBackgroundIndex(BattleTerrain);
        int enemyId=p.EnemyIdentity;
        int left=60,right=192,y=111;
        bool impact=false;
        var area=screen.AsSpan(0,167*256*4);
        var idle=new PcMotionFrame(left,y,5,0,right,y,5,64,0,0,0,0,0,344,12);
        var frame=idle;
        PcEffectFrame? effects=null;
        if(!waiting)
        {
            var visual=battle.PhysicalVisuals?.GetValueOrDefault(p.Event);
            if(visual!=null && art.Motion is {} bank &&
                bank.FindTrack(visual.Effect,visual.Air,strike.EnemyActor,visual.Flags,visual.Strong,visual.Result) is {} track &&
                bank.Find(visual.Effect,visual.Air,strike.EnemyActor,visual.Flags,visual.Strong,visual.Result) is int clip)
            {
                var frames=bank.Clips[clip].Frames;
                int at=p.Frame*(frames.Length-1)/Math.Max(1,p.Frames-1);
                frame=frames[at];
                if(bank.Effects is {} fx && track.Effects is {} effect) effects=fx[effect].Frames[at];
            }
            else
            {
                double phase=(double)p.Frame/Math.Max(1,p.Frames-1);
                int reach=(int)(102*Math.Min(1,Math.Min(phase,1-phase)*2.5));
                frame=strike.EnemyActor
                    ? idle with { RightX=right-reach, RightPose=reach<102?9:6,
                        LeftY=y-(strike.Missed && reach==102?44:0) }
                    : idle with { LeftX=left+reach,LeftPose=reach<102?9:6,
                    RightY=y-(strike.Missed && reach==102?44:0) };
            }
            impact=!strike.Missed && Math.Abs(frame.RightX-frame.LeftX)<56;
        }
        PcBattleRenderer.RenderBackdropRows(Content,arena,frame,area,0,null,null,ProjectBackdrop);
        if(!State.Flying && art.Motion?.Shadows != null)
            PcBattleRenderer.RenderShadowsRows(Content,frame,effects?.Shadows??new(true,true,true),player,enemyId,area,null,0);
        if (effects != null) PcBattleRenderer.RenderEffectsRows(Content,effects.Back,area,null,null,0);
        void Draw(int actor,int x,int y,int selected,int flags,PcModOpponent? custom)
        {
            bool mirror=(flags&64)!=0;
            if(!waiting && art.Poses != null)
            {
                var delta=art.Poses.Offset(actor,selected,mirror);
                x=(x+delta.X)&65535;y=(y+delta.Y)&65535;
                if(!(x>=56&&x<200&&y<192)){x=(x-frame.CameraX)&65535;y=(y-frame.CameraY)&65535;}
                if(x>=32768)x-=65536;if(y>=32768)y-=65536;
            }
            if(custom is {} fighter)
            {
                int cell=Array.FindIndex(fighter.Sheet.Images,i=>i.Id==(impact?"hurt":"guard"));
                if(cell<0 || waiting)cell=fighter.Sheet.Index("idle");
                DrawSprite(screen,fighter.Sheet.Pixels[cell].Value,fighter.Sheet.Images[cell],x,y,
                    mirror,impact && p.Frame%8<2,(flags&128)!=0);
            }
            else if(Content.BattlePose(actor,selected) is {} image)
                DrawSprite(screen,Content.Pixels(image.Id),image,x,y,mirror,false,(flags&128)!=0);
        }
        Draw(enemyId,frame.RightX,frame.RightY,frame.RightPose,frame.RightFlags,foe);
        Draw(player,frame.LeftX,frame.LeftY,frame.LeftPose,frame.LeftFlags,hero);
        if (effects != null) PcBattleRenderer.RenderEffectsRows(Content,effects.Front,area,null,null,0);
    }

    internal static void RenderMove(PcContent content, byte[] screen, PcModSheet sheet, int actorId, PcSkillClip move,
        int index, int player, int arena, bool missed, bool flying, bool fromLeft = false, PcModOpponent? defender = null,byte[]? backdrop=null)
    {
        var f = move.Motion.Frames[index];
        var area = screen.AsSpan(0, 167 * 256 * 4);
        PcBattleRenderer.RenderBackdropRows(content, arena, f, area, 0, null, null,backdrop);
        // Author one trajectory. Only the actors and projectiles change
        // sides, so the background, text and camera keep their orientation.
        int X(int x) => fromLeft ? 255 - x : x;
        if (!flying && content.Data.BattleArtwork!.Motion?.Shadows != null)
        {
            var shadows = fromLeft ? f with { LeftX = X(f.RightX), LeftY = f.RightY,
                RightX = X(f.LeftX), RightY = f.LeftY } : f;
            PcBattleRenderer.RenderShadowsRows(content, shadows, move.Effects[index].Shadows!,
                fromLeft ? actorId : player, fromLeft ? player : actorId, area, null, 0);
        }
        bool hit = !missed && move.Visuals.Frames[index].LeftGuarded;
        int dodge = missed ? (int)(44 * Math.Sin(Math.PI * index / Math.Max(1, move.FrameCount - 1))) : 0;
        int dx = X(f.LeftX - (hit ? 5 : 0)), dy = f.LeftY - dodge;
        if (defender is {} other)
        {
            int cell = Array.FindIndex(other.Sheet.Images, i => i.Id == (hit ? "hurt" : "guard"));
            if (cell < 0) cell = other.Sheet.Index("idle");
            DrawSprite(screen, other.Sheet.Pixels[cell].Value, other.Sheet.Images[cell], dx, dy, fromLeft, hit && index % 4 < 2);
        }
        else if (content.BattlePose(player, missed ? 5 : f.LeftPose) is {} target)
            DrawSprite(screen, content.Pixels(target.Id), target, dx, dy, fromLeft, hit && index % 4 < 2);
        DrawPose(f.RightPose, f.RightX, f.RightY);
        foreach (var shot in move.Effects[index].Front) DrawPose(sheet.Index(shot.Image), shot.X, shot.Y);

        void DrawPose(int i, int x, int y) => DrawSprite(screen,sheet.Pixels[i].Value, sheet.Images[i], X(x), y, !fromLeft, false);
    }

    private static void DrawSprite(byte[] screen,byte[] pixels,PcImage image,int x,int y,bool mirror,bool flash,bool flip=false)
    {
        for (int row = 0; row < image.Height; row++)
        for (int col = 0; col < image.Width; col++)
        {
            int u = x + col - (mirror ? image.Width-image.OriginX : image.OriginX);
            int v = y + row - (flip ? image.Height-image.OriginY : image.OriginY);
            if ((uint)u >= 256 || (uint)v >= 167) continue;
            int src = ((flip ? image.Height-1-row : row)*image.Width + (mirror ? image.Width-1-col : col))*4;
            if (pixels[src+3] == 0) continue;
            var pixel = screen.AsSpan((v*256+u)*4,4);
            if (flash) pixel.Fill(255);
            else pixels.AsSpan(src,4).CopyTo(pixel);
        }
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private PcBattlePresentation? modOwner;
    private int modFrame = -1;

    private bool PlayModContact(PcSession game)
    {
        if (game.ModContact() is not {} contact)
        {
            modOwner = null;
            return false;
        }
        var p = game.State.Battle!.Presentation!;
        if (p != modOwner)
        {
            modOwner = p;
            modFrame = contact.Frame - 1;
            owner = p;
            ActiveCue = null;
            nativeEffectActiveStart = null;
            NativeAudioStatus = null;
        }
        foreach (var cue in contact.Move.Clip.Motion.Cues)
        {
            if (cue.Frame <= modFrame || cue.Frame > contact.Frame) continue;
            if (cue.Command == 29 && game.State.Battle.Events[p.Event].Missed) continue;
            var id = PcHumanTrainingAudio.Cue(cue.Command);
            if (bank.Contains(id) && mixer.PlayEffect(id)) ActiveCue = id;
        }
        modFrame = contact.Frame;
        return true;
    }
}

public sealed partial class PcBattleState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ModTurn { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,string>? ModMoves { get; set; }
}

// The preview runs exactly the movement and impact renderer used by battle.
public sealed class PcModPreview
{
    private readonly PcModSheet sheet;
    private PcSkillClip clip;
    private readonly bool fromLeft;
    public bool FromLeft=>fromLeft;
    public int Frames => clip.FrameCount;
    public PcModPreview(string root, PcModCharacter actor, PcModAnimation move, Func<string,int,int,byte[]> load, bool fromLeft = false)
    {
        this.fromLeft = fromLeft;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sheet = PcModAuthoring.ReadSheet(actor, root, load, hash);
        int total = 0;
        clip = PcModMotion.Build(sheet, move, ref total);
    }
    public void Refresh(PcModAnimation move)
    {
        int total=0;
        clip=PcModMotion.Build(sheet,move,ref total);
    }
    public byte[] Render(PcContent content, int index)
    {
        var result = new byte[256 * 167 * 4];
        PcSession.RenderMove(content, result, sheet, fromLeft ? 0 : 3, clip, index, fromLeft ? 3 : 0,
            content.Data.BattleArtwork!.BackgroundIndex(0,0,false), false, false, fromLeft);
        return result;
    }
}
