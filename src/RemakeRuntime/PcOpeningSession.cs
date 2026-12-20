namespace DbzLotss.RemakeRuntime;

public enum PcOpeningPhase { Zoom, Lead, FirstText, Portraits, SecondText, FinalText, ExitZoom, ExitWait, FadeOut, FieldEntry }
public sealed record PcOpeningView(PcImageTransform Matrix,int CenterX,int CenterY,int ScrollX,int ScrollY,int Backdrop,int Lines,int Heads,int Brightness,bool Objects);
public sealed class PcOpeningState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOpeningCaptionState? Caption { get; set; }
    public PcOpeningPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Scale { get; set; }=1024;
    public int Angle { get; set; }
    public int ZoomStep { get; set; }
    public int CenterX { get; set; }=128;
    public int CenterY { get; set; }=128;
    public int ScrollX { get; set; }
    public int ScrollY { get; set; }
    public int CameraStep { get; set; }
    public bool ScaleUp { get; set; }
    public int Backdrop { get; set; }
    public int Lines { get; set; }=-1;
    public int Heads { get; set; }
    public PcImageTransform NextMatrix { get; set; }=new(1024,0,0,1024);
    public PcOpeningView Display { get; set; }=new(new(1024,0,0,1024),128,128,0,0,0,-1,0,0,true);
    public PcDialogueState? PendingDialogue { get; set; }
}
public static class PcOpeningMotion
{
    public static PcImageTransform Matrix(PcOpeningData data,int angle,int scale)
    {
        int Coefficient(int phase,bool reverse)
        {phase&=255;var value=(phase&127)==64?scale:data.Sine[phase&127]*(scale>>8)+(data.Sine[phase&127]*(scale&255)>>8);return unchecked((short)((phase>=128)!=reverse?-value:value));}
        return new(Coefficient(angle+64,false),Coefficient(angle,false),Coefficient(angle,true),Coefficient(angle+64,false));
    }
    public static bool Zoom(PcOpeningData data,PcOpeningState n)
    {
        var scale=n.Scale;
        if(scale<288){n.CenterY=(n.CenterY+1)&65535;n.CenterX=(n.CenterX+(data.InitialAngle>=128?-1:1))&65535;}
        if(scale==0||scale>=32768){n.Scale=0;return false;}
        var row=n.ZoomStep;if(data.ZoomThresholds[row]>=scale&&row<7)n.ZoomStep++;
        n.Scale=(scale-data.ZoomSteps[row])&65535;
        if(n.Scale>=32768){n.Scale=0;return false;}
        if(n.Scale<320&&n.Angle!=0)n.Angle=(n.Angle+(data.InitialAngle>=128?1:-1))&65535;
        return true;
    }
    public static void Camera(PcOpeningState n,int clock,bool exiting)
    {
        if(!exiting)
        {
            if(!n.ScaleUp){if(n.Scale>=241)n.Scale--;else n.ScaleUp=true;}
            else if(n.Scale<255)n.Scale++;else n.ScaleUp=false;
        }
        void Next()=>n.CameraStep=(n.CameraStep+1)&15;
        switch(n.CameraStep)
        {
            case 0:if((clock&3)!=0)return;if(n.ScrollY<8)n.ScrollY++;else Next();return;
            case 1:if((clock&1)!=0)return;if(n.ScrollY!=0)n.ScrollY--;else Next();return;
            case 2 or 15:if((clock&31)==0)Next();return;
            case 3 or 4 or 7:if((clock&1)==0)n.ScrollX=(n.ScrollX+1)&65535;break;
            case 5 or 6 or 8:if((clock&1)==0)n.ScrollX=(n.ScrollX-1)&65535;break;
            case 9:if(n.Angle<32768||n.Angle>=65520)n.Angle=(n.Angle-1)&65535;else Next();return;
            case 10:if(n.Angle>=32768||n.Angle<5)n.Angle=(n.Angle+1)&65535;else Next();return;
            case 11:if(n.Angle!=0)n.Angle=(n.Angle+(n.Angle>=32768?1:-1))&65535;break;
            case 12:if((clock&1)==0)n.ScrollY=(n.ScrollY-1)&65535;break;
            case 13:if((clock&1)==0)n.ScrollY=(n.ScrollY+1)&65535;break;
        }
        if((clock&7)==0)Next();
    }
    public static int Backdrop(int current,int original,int clock)
    {
        var mode=(clock&12)>>2;
        for(var pass=0;pass<2;pass++)foreach(var (mask,step) in new[]{(31,1),(992,32),(31744,1024)})
        {var target=mode==0?mask:mode==2?0:original&mask;var value=current&mask;if(mode is 0 or 3){if(value<target)current+=step;}else if(value!=0&&value>=target)current-=step;}
        return current&65535;
    }
}
public sealed partial class PcSession
{
    public bool OpeningActive=>State.Story?.Opening is not null;
    public bool OpeningHoldingPage=>State.Story?.Opening?.Phase==PcOpeningPhase.Portraits;
    public bool CanAdvanceOpening=>State.Story?.Opening?.Phase is PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText&&State.Dialogue is not null&&OpeningCaptionReady;
    private void BeginOpening()
    {
        var data=Data.Opening??throw new InvalidOperationException("Opening assets are missing.");var n=new PcOpeningState{Backdrop=data.PaletteZero,NextMatrix=PcOpeningMotion.Matrix(data,data.InitialAngle,1024)};
        n.Display=new(n.NextMatrix,128,128,0,0,n.Backdrop,-1,0,0,true);
        State.Story=new(){Stage=PcStoryStage.Opening,Opening=n,Scene=new(){Kind=PcEarlySceneKind.Opening}};
    }
    private bool TryOpeningDialogue(PcDialogueState dialogue,bool lastPage)
    {
        if(State.Story?.Opening is not{} n||!lastPage)return false;
        if(n.Phase==PcOpeningPhase.FirstText)
        {n.Phase=PcOpeningPhase.Portraits;n.Timer=0;n.PendingDialogue=dialogue;State.Dialogue=null;return true;}
        if(n.Phase==PcOpeningPhase.SecondText){n.Phase=PcOpeningPhase.FinalText;return false;}
        if(n.Phase!=PcOpeningPhase.FinalText)throw new InvalidOperationException("Opening page is not ready.");
        State.Dialogue=null;n.Phase=PcOpeningPhase.ExitZoom;n.Timer=0;return true;
    }
    private void TickOpening()
    {
        var n=State.Story!.Opening!;var scene=State.Story.Scene!;var data=Data.Opening!;var clock=(int)(scene.Frames&65535);var wasPortraits=n.Phase==PcOpeningPhase.Portraits;ConsumeCaptionUpload(n);
        var brightness=n.Phase switch{PcOpeningPhase.FadeOut=>data.FadeOut[Math.Min(n.Timer,data.FadeOut.Length-1)],PcOpeningPhase.FieldEntry=>data.FieldFade[Math.Min(n.Timer,data.FieldFade.Length-1)],_=>data.FadeIn[(int)Math.Min(scene.Frames,data.FadeIn.Length-1)]};
        var objects=n.Phase is not(PcOpeningPhase.ExitZoom or PcOpeningPhase.ExitWait or PcOpeningPhase.FadeOut or PcOpeningPhase.FieldEntry);
        n.Display=new(n.NextMatrix,n.CenterX,n.CenterY,n.ScrollX,n.ScrollY,n.Backdrop,n.Lines,n.Heads,brightness,objects);
        State.Ticks++;scene.Frames++;
        if(n.Phase==PcOpeningPhase.FieldEntry)
        {if(++n.Timer>=data.FieldFade.Length){State.Story=null;State.Dialogue=null;}return;}
        if(n.Phase==PcOpeningPhase.FadeOut)
        {if(++n.Timer>=data.FadeOut.Length){n.Phase=PcOpeningPhase.FieldEntry;n.Timer=0;}return;}
        if(n.Phase==PcOpeningPhase.ExitWait)
        {if(n.Timer<64)n.Timer++;else{n.Phase=PcOpeningPhase.FadeOut;n.Timer=0;}n.Lines=-1;return;}
        if(n.Scale is >=240 and <256)
        {
            if(n.Phase==PcOpeningPhase.Zoom){n.Phase=PcOpeningPhase.Lead;n.Timer=0;}
            if(n.Phase==PcOpeningPhase.Lead)
            {
                n.Backdrop=PcOpeningMotion.Backdrop(n.Backdrop,data.PaletteZero,clock);
                if(++n.Timer==32){n.Phase=PcOpeningPhase.FirstText;n.Timer=0;StartMessage(47);if(data.Caption is not null)n.Caption=new(){Delay=8};}
            }
            else if(n.Phase==PcOpeningPhase.Portraits)
            {
                n.Timer++;n.Heads=n.Timer/32;
                if(n.Timer==96){n.Phase=PcOpeningPhase.SecondText;n.Timer=0;State.Dialogue=n.PendingDialogue;n.PendingDialogue=null;PumpDialogue();}
            }
            else if(n.Phase==PcOpeningPhase.ExitZoom)n.Scale=(n.Scale-4)&65535;
            if(wasPortraits||n.Caption is not{Delay:>0}||n.Phase==PcOpeningPhase.Portraits)PcOpeningMotion.Camera(n,clock,n.Phase==PcOpeningPhase.ExitZoom);
        }
        else if(PcOpeningMotion.Zoom(data,n))n.Backdrop=PcOpeningMotion.Backdrop(n.Backdrop,data.PaletteZero,clock);
        else{n.Phase=PcOpeningPhase.ExitWait;n.Timer=1;n.Lines=-1;return;}
        if(!wasPortraits)TickOpeningCaption(clock);
        n.NextMatrix=PcOpeningMotion.Matrix(data,n.Angle,n.Scale);
        n.Lines=n.Lines<0?1:(n.Lines+1)%12;
    }
    private static void ValidateOpening(PcGameData data,PcSave state)
    {
        ValidateOpeningCaption(data,state);
        var story=state.Story!;var n=story.Opening;var d=data.Opening;
        if(d is null||n is null||!Enum.IsDefined(n.Phase)||story.Scene is not{Kind:PcEarlySceneKind.Opening} scene||scene.Frames<0||scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||scene.Departure is not null||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0||story.RemainingTicks!=0||state.Map!=0||state.RoomDoor is not null||state.Battle is not null||state.Phase!=PcPhase.Field||state.PendingFieldScript is not null||state.Flying||n.CameraStep is <0 or >15||n.ZoomStep is <0 or >7||n.Scale is <0 or >65535||n.Angle is <0 or >65535||n.ScrollX is <0 or >65535||n.ScrollY is <0 or >65535||n.CenterX is <0 or >65535||n.CenterY is <0 or >65535||n.Backdrop is <0 or >65535||n.Lines is <-1 or >11||n.Heads is <0 or >3||n.Display is not{} view||view.Brightness is <0 or >15||view.Lines is <-1 or >11||view.Heads is <0 or >3||view.Backdrop is <0 or >65535||n.Timer<0||n.NextMatrix is null||view.Matrix is null||new[]{view.CenterX,view.CenterY,view.ScrollX,view.ScrollY}.Any(v=>v is <0 or >65535)||new[]{n.NextMatrix.HorizontalScale,n.NextMatrix.HorizontalShear,n.NextMatrix.VerticalShear,n.NextMatrix.VerticalScale,view.Matrix.HorizontalScale,view.Matrix.HorizontalShear,view.Matrix.VerticalShear,view.Matrix.VerticalScale}.Any(v=>v is <short.MinValue or >short.MaxValue))
            throw new InvalidDataException("Invalid native opening owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Opening) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Conflicting opening owner.");
        if(n.Scale>1024||n.Phase is PcOpeningPhase.Lead or PcOpeningPhase.FirstText or PcOpeningPhase.Portraits or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText&&n.Scale is <240 or >255||n.Phase is PcOpeningPhase.ExitWait or PcOpeningPhase.FadeOut or PcOpeningPhase.FieldEntry&&n.Scale!=0)throw new InvalidDataException("Invalid opening scale phase.");
        var dialoguePhase=n.Phase is PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText;
        if(dialoguePhase!=(state.Dialogue is not null)||(n.Phase==PcOpeningPhase.Portraits)!=(n.PendingDialogue is not null))throw new InvalidDataException("Opening dialogue owner disagrees with its scene.");
        var text=state.Dialogue??n.PendingDialogue;
        if(text is not null&&(text.Script!=47||text.Operation!=(n.Phase==PcOpeningPhase.FirstText?0:n.Phase==PcOpeningPhase.FinalText?2:1)||text.Page<0||text.Page>=data.Messages.Single(m=>m.Id==47).Operations[text.Operation].Pages!.Length||text.WaitTicks!=0||text.PendingGift is not null||text.Choice is not null||text.Shop is not null||text.UnportedEvent is not null||text.Npc is not null||text.StopBeforeOperation is not null||text.SourceValue is not null||text.TargetValue is not null||text.SourceKind is not null||text.GiftAttributes is not null||text.Money!=0||text.LastConditionFlag!=0))throw new InvalidDataException("Invalid opening text page.");
        if(n.Phase==PcOpeningPhase.Lead&&n.Timer>=32||n.Phase==PcOpeningPhase.Portraits&&(n.Timer>=96||n.Heads!=n.Timer/32)||n.Phase==PcOpeningPhase.ExitWait&&n.Timer>64||n.Phase==PcOpeningPhase.FadeOut&&n.Timer>=d.FadeOut.Length||n.Phase==PcOpeningPhase.FieldEntry&&n.Timer>=d.FieldFade.Length||n.Phase is PcOpeningPhase.Zoom or PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText or PcOpeningPhase.ExitZoom&&n.Timer!=0)
            throw new InvalidDataException("Invalid opening transition timer.");
    }
}
