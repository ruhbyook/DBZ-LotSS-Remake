namespace DbzLotss.RemakeRuntime;
public sealed class PcOpeningCaptionState
{
    public int Page { get; set; }
    public int Delay { get; set; }
    public int Cursor { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Pace { get; set; }
    public bool Fast { get; set; }
    public bool ConfirmRequested { get; set; }
    public int DisplayPage { get; set; }=-1;
    public int DisplayCursor { get; set; }
    public int DisplayArrow { get; set; }=-1;
    public int PendingPage { get; set; }=-2;
    public int PendingCursor { get; set; }
    public int PendingArrow { get; set; }=-1;
}
public sealed partial class PcSession
{
    public int OpeningFrameHeight=>Data.Opening?.Caption?.Height??224;
    public bool CanConfirmOpening=>State.Story?.Opening?.Phase is PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText;
    private bool OpeningCaptionReady=>State.Story?.Opening?.Caption is not{} c||c.Delay==0&&c.Cursor==Data.Opening!.Caption!.Pages[c.Page].Steps.Length;
    public void ConfirmOpening()
    {
        if(!CanConfirmOpening)throw new InvalidOperationException("Opening input is not ready.");
        if(State.Story!.Opening!.Caption is{} c)c.ConfirmRequested=true;else AdvanceDialogue();
    }
    private static void ConsumeCaptionUpload(PcOpeningState n)
    {if(n.Caption is{} c&&c.PendingPage>=0){c.DisplayPage=c.PendingPage;c.DisplayCursor=c.PendingCursor;c.DisplayArrow=c.PendingArrow;c.PendingPage=-2;}}
    private static void QueueCaption(PcOpeningCaptionState c,int arrow=-1)
    {c.PendingPage=c.Page;c.PendingCursor=c.Cursor;c.PendingArrow=arrow;}
    private void AdvanceOpeningCaptionPage()
    {
        if(State.Story?.Opening?.Caption is not{} c||c.Page==6)return;
        var old=c.Page;c.Page++;c.Delay=Data.Opening!.Caption!.Pages[c.Page].SetupTicks;c.Cursor=0;c.Fast=false;c.ConfirmRequested=false;
        // End-of-group clears upload. On a page break, SetBase clears the
        // returned opening-upload slot; the next glyph supplies the new page.
        if(old is 2 or 4)QueueCaption(c);
    }
    private void TickOpeningCaption(int clock)
    {
        var n=State.Story!.Opening!;if(!CanConfirmOpening||n.Caption is not{} c)return;var page=Data.Opening!.Caption!.Pages[c.Page];
        if(c.Delay>0){c.ConfirmRequested=false;if(c.Delay==page.SetupTicks)QueueCaption(c);c.Delay--;return;}
        if(c.Cursor==page.Steps.Length)
        {
            if(!c.ConfirmRequested&&(clock&7)==0)QueueCaption(c,(clock&8)==0?0:1);
            if(c.ConfirmRequested){c.ConfirmRequested=false;AdvanceDialogue();}return;
        }
        if(c.ConfirmRequested){c.Fast=true;c.Pace=0;c.ConfirmRequested=false;}
        var speed=c.Fast?0:TextSpeed;
        if(++c.Pace<PcTextPacing.Interval(speed))return;
        c.Pace=0;var count=PcTextPacing.Writes(speed);
        for(var i=0;i<count&&c.Cursor<page.Steps.Length;i++)
        {var step=page.Steps[c.Cursor++];if(i<count-1&&step.StopTick)return;}
        QueueCaption(c);
    }
    private static void MigrateOpeningCaption(PcGameData data,PcSave state)
    {
        if(data.Opening?.Caption is not{} d||state.Story?.Opening is not{Caption:null} n)return;
        if(n.Phase==PcOpeningPhase.Portraits){n.Caption=new(){Page=3,Delay=d.Pages[3].SetupTicks,DisplayPage=3};return;}
        if(n.Phase is not(PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText)||state.Dialogue is not{} text)return;
        var page=(text.Operation==0?0:text.Operation==1?3:5)+text.Page;if((uint)page>=7)return;
        n.Caption=new(){Page=page,Cursor=d.Pages[page].Steps.Length,DisplayPage=page,DisplayCursor=d.Pages[page].Steps.Length};
    }
    private static void ValidateOpeningCaption(PcGameData data,PcSave state)
    {
        var n=state.Story!.Opening!;var d=data.Opening!.Caption!;var text=n.Phase is PcOpeningPhase.FirstText or PcOpeningPhase.SecondText or PcOpeningPhase.FinalText;
        if(n.Caption is not{} c){if(text||n.Phase==PcOpeningPhase.Portraits)throw new InvalidDataException("Missing native opening caption.");return;}
        bool Cursor(int page,int cursor)=>page>=0&&page<7&&cursor>=0&&cursor<=d.Pages[page].Steps.Length;
        if(c.Pace<0||c.Pace>=PcTextPacing.Interval(c.Fast?0:state.TextSpeed??2)||!Cursor(c.Page,c.Cursor)||c.Delay<0||c.Delay>d.Pages[c.Page].SetupTicks||c.Delay>0&&(c.Cursor!=0||c.Fast)||c.DisplayPage is <-1 or >6||c.DisplayPage>c.Page||c.DisplayPage>=0&&!Cursor(c.DisplayPage,c.DisplayCursor)||c.DisplayPage==-1&&c.DisplayCursor!=0||c.DisplayArrow is <-1 or >1||c.PendingPage is <-2 or >6||c.PendingPage==-1||c.PendingPage>=0&&!Cursor(c.PendingPage,c.PendingCursor)||c.PendingArrow is <-1 or >1||n.Phase is PcOpeningPhase.Zoom or PcOpeningPhase.Lead||n.Phase==PcOpeningPhase.Portraits&&(c.Page!=3||c.Cursor!=0||c.Delay!=8)||!text&&c.ConfirmRequested)
            throw new InvalidDataException("Invalid native caption continuation.");
        if(text&&state.Dialogue is{} t&&c.Page!=(t.Operation==0?0:t.Operation==1?3:5)+t.Page)throw new InvalidDataException("Caption and text page disagree.");
    }
}
public static class PcOpeningCaptionRenderer
{
    public static void Draw(PcSession session,byte[] result)
    {
        if(session.State.Story!.Opening!.Caption is not{DisplayPage:>=0} c)return;var d=session.Data.Opening!.Caption!;var page=d.Pages[c.DisplayPage];var canvas=new byte[result.Length];
        void Cell(PcCaptionCell cell)
        {var pixels=session.Content.Pixels(cell.Image);for(var y=0;y<8;y++)for(var x=0;x<8;x++){var dy=cell.Y+y;var dx=cell.X+x;if(dy<d.FirstRow||dy>=d.Height||(uint)dx>=256)continue;pixels.AsSpan((y*8+x)*4,4).CopyTo(canvas.AsSpan((dy*256+dx)*4,4));}}
        foreach(var cell in page.Border)Cell(cell);for(var i=0;i<c.DisplayCursor;i++)foreach(var cell in page.Steps[i].Cells)Cell(cell);if(c.DisplayArrow>=0)Cell(page.Arrows[c.DisplayArrow]);
        for(var i=0;i<canvas.Length;i+=4)if(canvas[i+3]!=0)canvas.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
    }
}
