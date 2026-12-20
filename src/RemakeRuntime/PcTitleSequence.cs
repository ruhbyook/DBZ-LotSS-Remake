using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public enum PcTitleSequencePhase { Cold, Flat, Attract, StartRebuild }
public enum PcTitleSequenceAction { None, NewGame }

// Native title control ownership. All intervals/input sample boundaries are
// resolved source data; there is no ROM address reader or source CPU here.
public sealed class PcTitleSequence
{
    private readonly PcTitleSequenceData data;
    private readonly PcTitleParticles particles;
    private bool sampledPrimary;
    private int skipRemaining;
    private bool musicStarted;
    // Source00:9E25 sends program0/score1 after17 cold intervals. Its old
    // PCM asset is named "battle"; it is also the original title soundtrack.
    // Keep it through flat/skip/attract, then source00:A53A stops it at restart.
    public string? MusicCue=>musicStarted?"battle":null;
    public PcTitleSequencePhase Phase {get;private set;}
    public int Frame {get;private set;}
    public long TotalFrames {get;private set;}
    public bool RepeatingCold {get;private set;}
    public PcTitlePresentation Flat {get;private set;}=new();
    public ushort ParticleRng=>particles.Rng;
    public PcTitleSequenceFrame? Current=>Phase==PcTitleSequencePhase.Cold?(RepeatingCold?data.RepeatCold[Frame]:data.Cold[Frame]):Phase==PcTitleSequencePhase.Attract?data.Attract[Frame]:null;
    public PcTitleSequence(PcTitleSequenceData data,ushort seed=0)
    {
        this.data=data??throw new ArgumentNullException(nameof(data));data.Validate();particles=new(data,seed);
    }
    public PcTitleSequenceAction Tick(bool primaryHeld=false)
    {
        TotalFrames++;
        var boundary=Phase==PcTitleSequencePhase.Flat||Current?.InputBoundary==true;
        if(boundary)
        {
            var pressed=primaryHeld&&!sampledPrimary;sampledPrimary=primaryHeld;
            if(pressed&&(Phase==PcTitleSequencePhase.Flat||Current?.PrimaryEnabled==true))
            {
                if(Phase==PcTitleSequencePhase.Flat)return PcTitleSequenceAction.NewGame;
                Phase=PcTitleSequencePhase.StartRebuild;Frame=0;skipRemaining=data.StartRebuildWaits;
                return PcTitleSequenceAction.None;
            }
        }
        if(Phase==PcTitleSequencePhase.StartRebuild)
        {
            if(--skipRemaining==0){Phase=PcTitleSequencePhase.Flat;Flat=new();Frame=0;}
            return PcTitleSequenceAction.None;
        }
        if(Phase==PcTitleSequencePhase.Flat)
        {
            if(Flat.FlatComponentFinished){Phase=PcTitleSequencePhase.Attract;Frame=0;}
            else Flat.Tick();return PcTitleSequenceAction.None;
        }
        var current=Current!;
        particles.ProjectFrame(current.ParticleProjects);
        var length=Phase==PcTitleSequencePhase.Cold?data.Cold.Length:data.Attract.Length;
        if(++Frame<length)
        {
            if(Phase==PcTitleSequencePhase.Cold&&Frame==17)musicStarted=true;
            return PcTitleSequenceAction.None;
        }
        Frame=0;
        if(Phase==PcTitleSequencePhase.Cold){Phase=PcTitleSequencePhase.Flat;Flat=new();}
        else{Phase=PcTitleSequencePhase.Cold;RepeatingCold=true;musicStarted=false;particles.Reset();}
        return PcTitleSequenceAction.None;
    }
    private byte[]? display;
    private EffectVideoMemory? displayVideo;

    // This buffer belongs to the player and is uploaded immediately. Render
    // still returns an independent snapshot for captures and tools.
    public byte[] RenderForDisplay(PcTitleArtwork art)
        => Draw(art, false, display ??= new byte[256*239*4]);

    public byte[] Render(PcTitleArtwork flatArtwork,bool referenceObjects=false)
        => Draw(flatArtwork,referenceObjects,null);

    private byte[] Draw(PcTitleArtwork flatArtwork,bool referenceObjects,byte[]? target)
    {
        if(Phase==PcTitleSequencePhase.Flat)
            return PcTitleRenderer.RenderInto(flatArtwork, Flat, target ?? new byte[256*239*4]);
        if(Phase==PcTitleSequencePhase.StartRebuild)return Black(target);
        var frame=Current!;
        if(frame.Brightness==0)return Black(target);
        if(frame.Mode==1)
        {
            var transition = data.Mode1Transitions[frame.Mode1Transition];
            if (target == null) return transition.ToArray();
            transition.CopyTo(target, 0);
            return target;
        }
        var objects=frame.NativeParticles&&!referenceObjects?particles.Oam:data.Objects[frame.Objects];
        var video = target == null ? new EffectVideoMemory(data.Vram[frame.Vram], data.Palettes[frame.Palette], objects)
            : displayVideo ??= new EffectVideoMemory();
        if (target != null) video.CopyPlanesFrom(data.Vram[frame.Vram], data.Palettes[frame.Palette], objects);
        if(frame.Mode==7)
        {
            if(frame.ScaleRows is{} rows)return EffectTitleMode7RowsRenderer.Render(video,row=>frame.View with{A=rows[row],D=rows[row]},objects:(frame.Screen&16)!=0,objectSelection:frame.ObjectSelection,background:(frame.Screen&1)!=0,brightness:frame.Brightness,renderHeight:239,destination:target);
            return EffectMode7Renderer.Render(video,frame.View,objects:(frame.Screen&16)!=0,objectSelection:frame.ObjectSelection,background:(frame.Screen&1)!=0,brightness:frame.Brightness,renderHeight:239,destination:target);
        }
        return EffectMode0Renderer.Render(video,new(frame.Layers,frame.Screen,frame.ObjectSelection,true,frame.Brightness){RenderHeight=239,FixedSubtract=frame.FixedSubtract,FixedSubtractLayers=frame.FixedSubtractLayers,FixedAdd=frame.FixedAdd,FixedAddLayers=frame.FixedAddLayers});
    }
    private static byte[] Black(byte[]? target){var p=target??new byte[256*239*4];Array.Clear(p);for(int i=3;i<p.Length;i+=4)p[i]=255;return p;}
}

// Title-specific OAM wrapper around the already qualified shared particle
// arithmetic. Native title selects the source75=0 radial branch explicitly.
internal sealed class PcTitleParticles
{
    private readonly PcTitleSequenceData data;private readonly PcGameOverParticles state;
    public ushort Rng=>state.Random;
    public byte[] Oam {get;}=new byte[544];private int cursor;
    public PcTitleParticles(PcTitleSequenceData data,ushort seed){this.data=data;state=new(){Random=seed};Reset();}
    public void Reset(){state.PrepareRadial();for(int i=0;i<128;i++)Oam[i*4+1]=240;cursor=0;}
    public void ProjectFrame(int[] counters)
    {
        if(counters.Length==0)return;cursor=0;
        foreach(var counter in counters)
        {
            foreach(var instance in state.ProjectRadial(counter,data.Sine,negative75:false))Append(data.ParticleLayouts[instance.Layout],instance.X,instance.Y);
            for(int i=cursor;i<128;i++)Oam[i*4+1]=240;
        }
    }
    private void Append(PcTitleParticleLayout layout,int x,int y)
    {
        foreach(var part in layout.Pieces)
        {
            if(cursor==128)return;var py=y+part.Y;if(py<0||py>=240)continue;
            var px=x+part.X;if(px>=256||px< -256)continue;int at=cursor*4;
            Oam[at]=(byte)px;Oam[at+1]=(byte)py;Oam[at+2]=(byte)part.Tile;Oam[at+3]=part.Attributes;
            var shift=(cursor&3)*2;var index=512+cursor/4;Oam[index]=(byte)((Oam[index]&~(3<<shift))|(((layout.Large?2:0)|(px<0?1:0))<<shift));cursor++;
        }
    }
}
