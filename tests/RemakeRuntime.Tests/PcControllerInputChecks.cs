using DbzLotss.RemakeRuntime;

internal static class PcControllerInputChecks
{
    internal static object Run()
    {
        var checks=0;var samples=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        var pad=new PcControllerInput();
        void Sample(PcControllerButton buttons=PcControllerButton.None,float x=0,float y=0,double elapsed=1.0/60,bool connected=true,bool focused=true)
        {pad.Sample(connected,buttons,x,y,elapsed,focused);samples++;}
        bool Pressed(PcControllerButton b)=>(pad.Pressed&b)!=0;
        bool Held(PcControllerButton b)=>(pad.Held&b)!=0;
        bool Menu(PcControllerButton b)=>(pad.MenuPressed&b)!=0;
        Sample();Check(pad.Connected&&pad.Held==PcControllerButton.None,"Neutral controller connects without a game action");
        // Small stick drift does not move the player or alter a menu choice.
        Sample(x:.34f,y:-.34f);Check(pad.Held==PcControllerButton.None,"Stick drift stays inside the established deadzone");
        Sample(x:.8f);Check(Held(PcControllerButton.Right)&&Menu(PcControllerButton.Right),"Pushing the stick right starts movement and one menu step");
        Sample(x:.30f);Check(Held(PcControllerButton.Right)&&!Menu(PcControllerButton.Right),"Small threshold jitter neither stops movement nor repeats a menu edge");
        Sample(x:.24f);Check(!Held(PcControllerButton.Right),"Returning the stick to neutral releases movement");
        Sample(x:float.NaN,y:float.PositiveInfinity);Check(pad.Held==PcControllerButton.None,"Invalid device axes cannot request movement");
        Sample(PcControllerButton.Left,x:1);Check(pad.Held==PcControllerButton.None,"Opposite stick and D-pad directions cancel instead of picking an arbitrary direction");
        Sample(PcControllerButton.Up|PcControllerButton.Down);Check(pad.Held==PcControllerButton.None,"Opposite D-pad directions are neutral");
        Sample(PcControllerButton.Down);Check(Menu(PcControllerButton.Down),"A fresh D-pad press moves a menu once");
        for(var i=0;i<3;i++){Sample(PcControllerButton.Down,elapsed:.1);Check(!Menu(PcControllerButton.Down),"Held menu direction waits before repeating");}
        Sample(PcControllerButton.Down,elapsed:.06);Check(Menu(PcControllerButton.Down)&&!Pressed(PcControllerButton.Down),"Held navigation repeats after its initial delay");
        Sample(PcControllerButton.Down,elapsed:.02);Check(!Menu(PcControllerButton.Down),"Menu repeat has a separate repeat interval");
        Sample(PcControllerButton.Down,elapsed:.08);Check(Menu(PcControllerButton.Down),"Held navigation continues repeating at a bounded interval");
        Sample();Sample(PcControllerButton.South);Check(Pressed(PcControllerButton.South),"South produces a fresh confirm edge");
        for(var i=0;i<60;i++)
        {Sample(PcControllerButton.South,elapsed:.1);Check(Held(PcControllerButton.South)&&!Menu(PcControllerButton.South),"Holding confirm never repeatedly accepts dialogue or a Drop prompt");}
        Sample();Sample(PcControllerButton.South);Check(Pressed(PcControllerButton.South),"Confirm works again after a real release");
        // All four SNES face lanes stay separate for held/edge consumers such
        // as training. These samples do not start or spend any training session.
        Sample();var faces=PcControllerButton.South|PcControllerButton.East|PcControllerButton.North|PcControllerButton.West;
        Sample(faces);Check((pad.Held&faces)==faces&&(pad.Pressed&faces)==faces,"Four face-button lanes can be read simultaneously");
        Sample(faces);Check((pad.Held&faces)==faces&&(pad.Pressed&faces)==0,"Held face-button state remains distinct from fresh taps");
        Sample(connected:false);Check(!pad.Connected&&pad.Held==PcControllerButton.None&&pad.MenuPressed==PcControllerButton.None,"Disconnect immediately releases movement and actions");
        Sample(PcControllerButton.South,x:1);Check(pad.Connected&&pad.Held==PcControllerButton.None,"Reconnecting with confirm and stick held cannot act on the current game menu");
        Sample(PcControllerButton.South|PcControllerButton.East,x:1);Check(Pressed(PcControllerButton.East)&&!Held(PcControllerButton.South)&&!Held(PcControllerButton.Right),"A newly pressed Back remains available while reconnect-held controls wait for release");
        Sample();Sample(PcControllerButton.South,x:1);Check(Pressed(PcControllerButton.South)&&Held(PcControllerButton.Right),"Released reconnect controls recover normally");
        Sample(PcControllerButton.South,x:1,focused:false);Check(pad.Held==PcControllerButton.None,"Focus loss releases gameplay input");
        Sample(PcControllerButton.South,x:1);Check(pad.Held==PcControllerButton.None,"Refocus cannot accept a dialog or move with an already-held control");
        Sample();Sample(PcControllerButton.Start);Check(Pressed(PcControllerButton.Start),"Fresh Start can pause the game");
        pad.Suspend();Sample(PcControllerButton.Start|PcControllerButton.South);Check(pad.Held==PcControllerButton.None,"Pause/modal return blocks held Start and confirm together");
        Sample();Sample(PcControllerButton.Start);Check(Pressed(PcControllerButton.Start),"Released Start can resume the game");
        Sample();Sample(PcControllerButton.West);Check(Pressed(PcControllerButton.West),"West can open the visible Drop action");
        Sample(PcControllerButton.West,elapsed:60);Check(!Menu(PcControllerButton.West),"A long frame cannot repeat a destructive action");
        Sample();Sample(PcControllerButton.Right);Sample(PcControllerButton.Right|PcControllerButton.South);
        Check(Pressed(PcControllerButton.South)&&!Pressed(PcControllerButton.Right),"Selecting Yes and then confirming produces one deliberate confirmation edge");
        Sample();Sample(PcControllerButton.East);Check(Pressed(PcControllerButton.East),"Back has its own fresh cancel edge");
        Sample();Sample(PcControllerButton.LeftShoulder|PcControllerButton.RightTrigger);
        Check(Pressed(PcControllerButton.LeftShoulder)&&Pressed(PcControllerButton.RightTrigger),"Skill and fighter controls retain separate button lanes");
        return new{Passed=true,Checks=checks,InputSamples=samples,AxisDeadzone=true,NavigationRepeat=true,FreshActionEdges=true,ReconnectAndFocusGuards=true,HumanKiSessionsUsed=0,GameWindowOpened=false,AudioDeviceOpened=false,InputDeviceOpened=false,PlayerFilesTouched=false,PhysicalControllerAcceptance=false};
    }
}
