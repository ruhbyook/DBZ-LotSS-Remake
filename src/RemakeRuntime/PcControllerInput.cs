namespace DbzLotss.RemakeRuntime;

[Flags]
public enum PcControllerButton
{
    None=0,Up=1,Down=2,Left=4,Right=8,South=16,East=32,North=64,West=128,
    Start=256,Select=512,LeftShoulder=1024,RightShoulder=2048,LeftTrigger=4096,RightTrigger=8192,Heal=16384
}

// Device-independent input sampling. It owns no game state or device handles;
// menu navigation repeats, while face-button actions require a fresh press.
public sealed class PcControllerInput
{
    private const PcControllerButton Directions=PcControllerButton.Up|PcControllerButton.Down|PcControllerButton.Left|PcControllerButton.Right;
    private PcControllerButton previous,blocked;
    private bool awaitingNeutral=true;
    private int axisX,axisY;
    private double repeatRemaining=.35;
    public bool Connected { get; private set; }
    public PcControllerButton Held { get; private set; }
    public PcControllerButton Pressed { get; private set; }
    public PcControllerButton MenuPressed { get; private set; }

    public void Suspend()
    {awaitingNeutral=true;previous=blocked=Held=Pressed=MenuPressed=PcControllerButton.None;repeatRemaining=.35;}

    public void Sample(bool connected,PcControllerButton buttons,float x,float y,double elapsed,bool focused=true)
    {
        Connected=connected;
        if(!connected){Suspend();axisX=axisY=0;return;}
        static int Axis(float value,int prior)
        {
            if(!float.IsFinite(value))return 0;
            if(value>.35f)return 1;if(value<-.35f)return -1;
            return prior==1&&value>.25f?1:prior==-1&&value<-.25f?-1:0;
        }
        axisX=Axis(x,axisX);axisY=Axis(y,axisY);
        if(axisX>0)buttons|=PcControllerButton.Right;else if(axisX<0)buttons|=PcControllerButton.Left;
        if(axisY>0)buttons|=PcControllerButton.Down;else if(axisY<0)buttons|=PcControllerButton.Up;
        if((buttons&(PcControllerButton.Left|PcControllerButton.Right))==(PcControllerButton.Left|PcControllerButton.Right))buttons&=~(PcControllerButton.Left|PcControllerButton.Right);
        if((buttons&(PcControllerButton.Up|PcControllerButton.Down))==(PcControllerButton.Up|PcControllerButton.Down))buttons&=~(PcControllerButton.Up|PcControllerButton.Down);
        if(!focused){Suspend();return;}
        // A plugged-in or resumed held button must be released before acting.
        // Other controls remain available while that individual button is held.
        if(awaitingNeutral){blocked=buttons;awaitingNeutral=false;}
        blocked&=buttons;Held=buttons&~blocked;Pressed=Held&~previous;MenuPressed=Pressed;
        var directions=Held&Directions;
        if(directions==PcControllerButton.None||directions!=(previous&Directions))repeatRemaining=.35;
        else
        {
            repeatRemaining-=double.IsFinite(elapsed)?Math.Clamp(elapsed,0,.1):0;
            if(repeatRemaining<=0){MenuPressed|=directions;repeatRemaining+=.09;}
        }
        previous=Held;
    }
}
