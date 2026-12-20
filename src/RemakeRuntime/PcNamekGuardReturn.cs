namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekGuardReturnFrame
{
    public byte Background {get;set;}
    public byte Brightness {get;set;}=15;
    public byte Mosaic {get;set;}=1;
    public bool Portrait {get;set;}
    public byte Clock {get;set;}=1;
    public byte Counter {get;set;}=1;
}
public sealed class PcNamekGuardReturnData
{
    public PcNamekGuardReturnFrame[] Frames {get;set;}=[];
    public int NextGuardFrame {get;set;}
    public void Validate()
    {
        if(Frames is not{Length:266}||Frames.Any(f=>f is null||f.Background>2||f.Brightness>15||f.Mosaic is <1 or>16||f.Clock>2||f.Counter>2)||NextGuardFrame!=264)
            throw new InvalidDataException("Invalid complete guard field return.");
    }
}
public sealed partial class PcSession
{
    private PcNamekGuardReturnFrame? GuardReturnPicture=>State.Story?.Guards is{ReturnFrame:{} frame}?
        Data.NamekGuardCinematic!.Return!.Frames[frame]:null;
    internal int GuardReturnMosaic=>GuardReturnPicture is{Background:2} frame?frame.Mosaic:1;
    private void RetainGuardExitCaption(PcNativeResultPlayback? caption)
    {
        if(State.Story?.Guards is not{ReturnFrame:not null} n||caption is null)return;
        n.ExitCaption=caption;var memory=caption.Current.Memory;var clock=memory[0x4f]|memory[0x50]<<8;var counter=memory[0x51]|memory[0x52]<<8;
        var prior=FieldDrawClock;var next=(prior&~65535L)|unchecked((ushort)(clock-2));
        if(next-prior>32768)next-=65536;else if(prior-next>32768)next+=65536;
        State.FieldClockOffset=checked((int)(next-State.Ticks));State.FrameCounterOffset=unchecked((ushort)(counter-State.Ticks));
    }
    private bool TickGuardReturn()
    {
        if(GuardReturnPicture is not{} picture)return false;
        if(State.VictoryPresentation is not null)throw new InvalidOperationException("Finish the reward caption before rebuilding the map.");
        var n=State.Story!.Guards!;var prior=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
        var next=picture.Clock switch{0=>prior,1=>prior+1,_=>((prior+2)&~255L)-2};State.FieldClockOffset=checked((int)(next-State.Ticks));
        var nextCounter=picture.Counter switch{0=>counter,1=>unchecked((ushort)(counter+1)),_=>unchecked((ushort)(counter&0xff00))};State.FrameCounterOffset=unchecked((ushort)(nextCounter-State.Ticks));
        n.ReturnFrame++;
        if(n.ReturnFrame==43)State.LastMovedTick=-1;
        if(n.Wave<3&&n.ReturnFrame==Data.NamekGuardCinematic!.Return!.NextGuardFrame)QuestFlag(18+n.Wave,true);
        // The third group resumes dialogue one transfer before a fresh battle
        // would begin (source script62, native12 then wait32/message275).
        if(n.ReturnFrame==(n.Wave==3?265:Data.NamekGuardCinematic!.Return!.Frames.Length))
        {
            if(n.Wave<3)BeginGuardWave();
            else{n.ReturnFrame=null;n.ExitCaption=null;n.Phase=PcNamekGuardPhase.FriezaThreat;StartMessage(275);}
        }
        return true;
    }
    internal byte[]? RenderGuardReturn()
    {
        if(GuardReturnPicture is not{} frame)return null;var n=State.Story!.Guards!;
        byte[] image;
        if(frame.Background==1){image=new byte[256*239*4];for(var at=3;at<image.Length;at+=4)image[at]=255;return image;}
        if(frame.Background==0&&n.ExitCaption is{} caption)
        {
            var memory=(byte[])caption.Current.Memory.Clone();var clock=unchecked((ushort)(FieldDrawClock+2));memory[0x4f]=(byte)clock;memory[0x50]=(byte)(clock>>8);var counter=FrameCounter;memory[0x51]=(byte)counter;memory[0x52]=(byte)(counter>>8);
            image=RenderResultCaption(caption with{Current=caption.Current with{Memory=memory}},frame.Portrait);
        }
        else image=PcFieldRenderer.Render(this,256,239);
        return PcBoboReturnRenderer.Fade(image,frame.Brightness);
    }
    private static void ValidateGuardReturn(PcSave state,PcGameData data)
    {
        var n=state.Story!.Guards!;
        if(n.ReturnFrame is{} frame&&(data.NamekGuardCinematic?.Return is null||n.Phase!=PcNamekGuardPhase.Wait||n.Wave is<1 or>3||n.Timer!=0||frame<0||frame>=(n.Wave==3?265:266)))
            throw new InvalidDataException("Invalid retained guard field return.");
        if(n.ExitCaption is{} caption)
        {if(n.ReturnFrame is null||caption.Steps<0)throw new InvalidDataException("Orphaned guard exit caption.");_=caption.Current.Graphics();}
    }
}
