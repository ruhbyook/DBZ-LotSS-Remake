using System.Security.Cryptography;
using System.Text;
namespace DbzLotss.RemakeRuntime;

// Native PC animation records. Only resolved positions, texture references,
// visibility and sound cues are stored; this is not executable source code.
public static partial class PcSkillBankCodec
{
    public const string Entry="battle/skills.pcanim";
    private static readonly byte[] magic="LOTSSPCSK1"u8.ToArray();
    public static byte[] Write(PcSkillClip[] clips,IReadOnlyList<PcImage> images)
    {
        var ids=images.Select((im,i)=>(im.Id,i)).ToDictionary(p=>p.Id,p=>p.i,StringComparer.Ordinal);
        using var output=new MemoryStream();using var w=new BinaryWriter(output,Encoding.UTF8,true);w.Write(magic);w.Write(clips.Length);w.Write(images.Count);
        void Sprites(PcEffectSprite[] sprites)
        {
            w.Write(sprites.Length);
            foreach(var p in sprites){w.Write(ids[p.Image]);w.Write(p.X);w.Write(p.Y);w.Write((byte)((p.Mirror?1:0)|(p.Flip?2:0)));w.Write(p.Depth??0);}
        }
        foreach(var c in clips)
        {
            w.Write(c.Motion.Frames.Length);w.Write(c.Motion.Cues.Length);foreach(var cue in c.Motion.Cues){w.Write(cue.Frame);w.Write(cue.Command);}
            for(var i=0;i<c.Motion.Frames.Length;i++)
            {
                var f=c.Motion.Frames[i];foreach(var n in new[]{f.LeftX,f.LeftY,f.LeftPose,f.LeftFlags,f.RightX,f.RightY,f.RightPose,f.RightFlags,f.CameraX,f.CameraY,f.NearX,f.NearY,f.FarX,f.FarY,f.Layers})w.Write(n);
                var e=c.Effects[i];Sprites(e.Front);Sprites(e.Back);var s=e.Shadows??throw new InvalidDataException("Missing native skill shadows.");w.Write((byte)((s.Enabled?1:0)|(s.Left?2:0)|(s.Right?4:0)));
                var v=c.Visuals.Frames[i];if(v.Overlays.Length!=1||v.Fills.Length!=1)throw new InvalidDataException("Native skill bank requires one resolved caster style.");
                w.Write(v.Overlays[0] is{} image?ids[image]:-1);w.Write(v.Fills[0] is not null);if(v.Fills[0] is{} fill){w.Write(fill.R);w.Write(fill.G);w.Write(fill.B);}
                w.Write(v.LeftColumns);w.Write(v.RightColumns);w.Write((byte)((v.LeftGuarded?1:0)|(v.RightGuarded?2:0)));w.Write(v.TerrainMask);
            }
        }
        w.Flush();return output.ToArray();
    }
    public static PcSkillClip[] Read(byte[] bytes,PcSkillBankAsset asset,IReadOnlyList<PcImage> images)
    {
        if(asset.Entry!=Entry||asset.ClipCount<1||asset.Audio is null||asset.Audio.Length!=asset.ClipCount||asset.Sha256 is null||!string.Equals(asset.Sha256,Convert.ToHexString(SHA256.HashData(bytes)),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid native skill bank asset.");
        using var stream=new MemoryStream(bytes,false);using var r=new BinaryReader(stream,Encoding.UTF8,true);
        try
        {
            if(!r.ReadBytes(magic.Length).SequenceEqual(magic))throw new InvalidDataException("Unknown native skill bank.");
            int Count(int maximum){var n=r.ReadInt32();if(n<0||n>maximum||n>stream.Length-stream.Position)throw new InvalidDataException("Invalid native animation count.");return n;}
            var count=Count(int.MaxValue);if(count!=asset.ClipCount||r.ReadInt32()!=images.Count)throw new InvalidDataException("Native skill bank catalogue differs.");
            string? Image(bool nullable=false){var index=r.ReadInt32();if(nullable&&index==-1)return null;if(index<0||index>=images.Count)throw new InvalidDataException("Invalid native animation texture.");return images[index].Id;}
            byte Flags(int valid){var n=r.ReadByte();if((n&~valid)!=0)throw new InvalidDataException("Invalid native animation flags.");return n;}
            PcEffectSprite[] Sprites()
            {
                var count=Count(128);if(count==0)return [];var p=new PcEffectSprite[count];for(var i=0;i<p.Length;i++){var id=Image()!;var x=r.ReadInt32();var y=r.ReadInt32();var f=Flags(3);var depth=r.ReadByte();if(x is <-256 or >255||y is <0 or >255||depth is not(3 or 6 or 9 or 12))throw new InvalidDataException("Invalid native animation sprite.");p[i]=new(id,x,y,(f&1)!=0,(f&2)!=0){Depth=depth};}return p;
            }
            var clips=new PcSkillClip[count];
            for(var at=0;at<count;at++)
            {
                var n=Count(1800);if(n==0)throw new InvalidDataException("Empty native animation.");var cues=new PcMotionCue[Count(1800*128)];
                for(var i=0;i<cues.Length;i++){var frame=r.ReadInt32();var command=r.ReadInt32();if(frame<0||frame>=n||command is <0 or >255)throw new InvalidDataException("Invalid native animation sound cue.");cues[i]=new(frame,command);}
                var frames=new PcMotionFrame[n];var effects=new PcEffectFrame[n];var visuals=new PcVisualFrame[n];
                for(var i=0;i<n;i++)
                {
                    frames[i]=new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
                    var pose=frames[i];if(pose.LeftPose is <0 or >127||pose.RightPose is <0 or >127||pose.LeftFlags is <0 or >255||pose.RightFlags is <0 or >255)throw new InvalidDataException("Invalid native animation pose.");
                    var front=Sprites();var back=Sprites();if(front.Length+back.Length>128)throw new InvalidDataException("Too many native animation sprites.");var shadow=Flags(7);effects[i]=new(front,back){Shadows=new((shadow&1)!=0,(shadow&2)!=0,(shadow&4)!=0)};
                    var image=Image(true);var fillFlag=Flags(1);PcBattleBackdrop? fill=fillFlag==0?null:new(r.ReadByte(),r.ReadByte(),r.ReadByte());var left=r.ReadByte();var right=r.ReadByte();var guards=Flags(3);var terrain=r.ReadInt32();if(terrain is not(0 or 4 or 8 or 12))throw new InvalidDataException("Invalid native animation terrain.");
                    visuals[i]=new([image],[fill],left,right,(guards&1)!=0,(guards&2)!=0,terrain);
                }
                var audio=asset.Audio[at];if(audio is null||audio.Frames!=n||audio.Cues is null||!audio.Cues.SequenceEqual(cues))throw new InvalidDataException("Native animation/audio clock differs.");
                clips[at]=new(){Motion=new(){Frames=frames,Cues=cues},Effects=effects,Visuals=new(){Frames=visuals}};
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing native animation data.");return clips;
        }
        catch(EndOfStreamException ex){throw new InvalidDataException("Truncated native animation data.",ex);}
    }
}
public sealed record PcSkillAudioClock(int Frames,PcMotionCue[] Cues);
public sealed record PcSkillBankAsset(string Entry,string Sha256,int ClipCount,PcSkillAudioClock[] Audio);
