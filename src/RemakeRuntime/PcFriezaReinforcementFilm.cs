using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Offline-resolved complete pictures; no original machine executes in the player.
public sealed class PcFriezaReinforcementFilmData
{
    public byte[][] Pictures { get; set; }=[];
    public int[] Frames { get; set; }=[];
    public byte[] Clock { get; set; }=[];
    public byte[] CounterClock { get; set; }=[];
    public void Validate()
    {
        if(Pictures is not{Length:>0 and<=224}||Pictures.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:224}||Frames.Any(i=>i<0||i>=Pictures.Length)||Clock is not{Length:224}||Clock.Any(v=>v is not(0 or 1 or 3))||
            CounterClock is not{Length:224}||CounterClock.Any(v=>v>2))throw new InvalidDataException("Invalid complete Piccolo reinforcement film.");
    }
}

public sealed partial class PcSession
{
    private void TickCompleteFriezaReinforcement()
    {
        var c=State.Story!.Frieza!.Combat!;var film=Data.FriezaReinforcementCinematic!.CompleteFilm!;var f=c.ReinforcementFrame!.Value;
        var draw=State.Ticks+c.DrawingClockOffset;var counter=FrameCounter;State.Ticks++;
        var next=film.Clock[f] switch{0=>draw,1=>draw+1,_=>((draw+2)&~65535L)-2};
        c.DrawingClockOffset=checked((int)(next-State.Ticks));
        var nextCounter=film.CounterClock[f] switch{0=>counter,1=>unchecked((ushort)(counter+1)),_=>(counter&0xFF00)|1};
        State.FrameCounterOffset=unchecked((ushort)(nextCounter-State.Ticks));
        if(f+1<film.Frames.Length){c.ReinforcementFrame=f+1;c.Timer=Math.Clamp(f+1-26,0,96);return;}
        c.ReinforcementFrame=null;c.Timer=0;State.Story.Scene=null;FinishFriezaReinforcementCinematic();
        // The complete film already painted the first page of message272.
        if(State.Dialogue?.Reveal is{} reveal){reveal.Cursor=CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}
    }
}

public static class PcFriezaReinforcementPresentation
{
    public static bool Active(PcSession g)=>g.State.Phase==PcPhase.Field &&
        g.State.Story?.Frieza?.Combat?.Phase is (PcFriezaCombatPhase.CallPiccolo or PcFriezaCombatPhase.ArrivalDialogue) &&
        g.Data.FriezaReinforcementCinematic?.CompleteFilm is not null;
    public static byte[] Render(PcSession g)
    {
        if(!Active(g))throw new InvalidOperationException("No Piccolo intervention conversation.");
        var art=g.Data.BattleUi!;var result=new byte[256*239*4];
        if(art.PlanningBackgrounds?.TryDraw(g,result)!=true)throw new InvalidDataException("Missing Piccolo planning background.");
        var id=g.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.CallPiccolo?54:g.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==2).Id;
        if(art.PlanningGround.TryGetValue(id,out var ground)&&PcPlanningFormation.GroundPosition(art,id,0) is{} groundAt)
        {
            var palette=art.PlanningPalettes[g.State.Map];var pixels=new byte[ground.Indices.Length*4];
            for(var i=0;i<ground.Indices.Length;i++)
            {
                if(ground.Indices[i]==0)continue;var rgb=palette[ground.Indices[i]];
                for(var channel=0;channel<3;channel++){var v=rgb>>(channel*5)&31;pixels[i*4+channel]=(byte)(v<<3|v>>2);}pixels[i*4+3]=255;
            }
            Blit(pixels,ground.Width,8,groundAt.X,groundAt.Y);
        }
        var body=art.PlanningActors[id];var at=PcPlanningFormation.BodyPosition(art,id,0)!.Value;Blit(body.Pixels,body.Width,body.Height,at.X,at.Y);
        Blit(PcFinalFriezaDialogueRenderer.CaptionWindow(g).Pixels,256,239,0,0);return result;
        void Blit(byte[] pixels,int width,int height,int left,int top)
        {for(var y=0;y<height;y++)for(var x=0;x<width;x++){var dx=left+x;var dy=top+y;var a=(y*width+x)*4;if((uint)dx<256&&(uint)dy<239&&pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}}
    }
    public static byte[] Compose(PcSession g,byte[] field)
        =>PcDialogueRenderer.ComposePage(g,field,g.VisibleDialoguePage! with{Family=1},displayFrame:g.State.Ticks+g.State.Story!.Frieza!.Combat!.DrawingClockOffset,
            revealing:g.DialogueTextRevealing,windowOverride:PcFinalFriezaDialogueRenderer.CaptionWindow(g));
}
