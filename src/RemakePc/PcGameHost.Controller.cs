using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private readonly PcControllerInput controllerInput=new();
    private int controllerDevice=-1;
    private bool ControllerKiExercise=>session.State.Story?.OptionalTraining?.KiExercise is not null;
    private void SampleController()
    {
        var device=-1;
#if !LOTSS_MCP
        for(var i=0;i<4;i++)if(Raylib.IsGamepadAvailable(i)){device=i;break;}
#endif
        if(device!=controllerDevice){controllerDevice=device;controllerInput.Suspend();}
        var buttons=PcControllerButton.None;float x=0,y=0;
        if(device>=0)
        {
            void Read(GamepadButton physical,PcControllerButton logical){if(Raylib.IsGamepadButtonDown(device,physical))buttons|=logical;}
            Read(GamepadButton.LeftFaceUp,PcControllerButton.Up);Read(GamepadButton.LeftFaceDown,PcControllerButton.Down);
            Read(GamepadButton.LeftFaceLeft,PcControllerButton.Left);Read(GamepadButton.LeftFaceRight,PcControllerButton.Right);
            Read(GamepadButton.RightFaceDown,PcControllerButton.South);Read(GamepadButton.RightFaceRight,PcControllerButton.East);
            Read(GamepadButton.RightFaceUp,PcControllerButton.North);Read(GamepadButton.RightFaceLeft,PcControllerButton.West);
            Read(GamepadButton.LeftThumb,PcControllerButton.Heal);
            Read(GamepadButton.MiddleRight,PcControllerButton.Start);Read(GamepadButton.MiddleLeft,PcControllerButton.Select);
            Read(GamepadButton.LeftTrigger1,PcControllerButton.LeftShoulder);Read(GamepadButton.RightTrigger1,PcControllerButton.RightShoulder);
            Read(GamepadButton.LeftTrigger2,PcControllerButton.LeftTrigger);Read(GamepadButton.RightTrigger2,PcControllerButton.RightTrigger);
            x=Raylib.GetGamepadAxisMovement(device,GamepadAxis.LeftX);y=Raylib.GetGamepadAxisMovement(device,GamepadAxis.LeftY);
        }
        controllerInput.Sample(device>=0,buttons,x,y,Raylib.GetFrameTime(),Raylib.IsWindowFocused());
    }
    private bool ControllerPressed(KeyboardKey key)
    {
        var button=key switch
        {
            KeyboardKey.Up=>PcControllerButton.Up,KeyboardKey.Down=>PcControllerButton.Down,
            KeyboardKey.Left=>PcControllerButton.Left,KeyboardKey.Right=>PcControllerButton.Right,
            KeyboardKey.H=>PcControllerButton.South,KeyboardKey.G=>PcControllerButton.East,
            KeyboardKey.Y=>PcControllerButton.North,
            KeyboardKey.T=>PcControllerButton.West,
            KeyboardKey.D when (fieldItemsOpen||battleItemsOpen)&&!porungaOpen=>PcControllerButton.West,
            KeyboardKey.K=>PcControllerButton.Heal,
            KeyboardKey.Q=>PcControllerButton.LeftShoulder,KeyboardKey.E=>PcControllerButton.RightShoulder,
            KeyboardKey.PageUp=>PcControllerButton.LeftTrigger,KeyboardKey.PageDown=>PcControllerButton.RightTrigger,
            KeyboardKey.Enter when title=>PcControllerButton.Start,
            KeyboardKey.Space when title=>PcControllerButton.Start,
            KeyboardKey.Enter when session.State.Phase==PcPhase.Battle&&OriginalBattleUiAvailable=>PcControllerButton.Select,
            KeyboardKey.Space when session.State.Phase==PcPhase.Battle&&OriginalBattleUiAvailable=>PcControllerButton.Start,
            // PC pause chord keeps Start/Select inert as native battle inputs.
            KeyboardKey.F1 when !title&&session.State.Phase==PcPhase.Battle&&OriginalBattleUiAvailable&&
                (controllerInput.Held&(PcControllerButton.Start|PcControllerButton.Select))==(PcControllerButton.Start|PcControllerButton.Select)
                =>PcControllerButton.Start|PcControllerButton.Select,
            KeyboardKey.F1 when !title&&(session.State.Phase!=PcPhase.Battle||!OriginalBattleUiAvailable)=>PcControllerButton.Start,
            _=>PcControllerButton.None
        };
        var pressed=key is KeyboardKey.Up or KeyboardKey.Down or KeyboardKey.Left or KeyboardKey.Right?controllerInput.MenuPressed:controllerInput.Pressed;
        return button!=PcControllerButton.None&&(pressed&button)!=0;
    }
    private bool Held(KeyboardKey key)
    {
        return KeyboardHeld(key) || ControllerHeld(key);
    }
    private bool ControllerHeld(KeyboardKey key)
    {
        var button=key switch
        {
            KeyboardKey.Up=>PcControllerButton.Up,KeyboardKey.Down=>PcControllerButton.Down,
            KeyboardKey.Left=>PcControllerButton.Left,KeyboardKey.Right=>PcControllerButton.Right,
            KeyboardKey.H=>PcControllerButton.South,KeyboardKey.G=>PcControllerButton.East,
            KeyboardKey.Y=>PcControllerButton.North,
            KeyboardKey.T=>PcControllerButton.West,
            KeyboardKey.Space when title=>PcControllerButton.Start,
            _=>PcControllerButton.None
        };
        return button!=PcControllerButton.None&&(controllerInput.Held&button)!=0;
    }
    private void OpenPartyStatusFromInput(){controllerInput.Suspend();OpenPartyStatus();}
    private void DrawControllerHint()
    {
        if(!controllerInput.Connected||paused||title)return;
        var hint=fieldItemsOpen||battleItemsOpen?"Pad: arrows/stick choose, A (south) use, B (east) back, Y (west) Drop":
            session.State.Phase==PcPhase.Battle?"Pad: A confirm, B back; X enemy BP / finish assigned fighters; L3 Dende, Start+Select pause":
            "Pad: arrows/stick move, A talk/toggle turbo, B menu, X fast flight, Y normal flight, Start pause";
        if(dendeMenuOpen)hint="Pad: arrows/stick choose ally, A (south) recover, B (east) cancel; LB/RB choose healer";
        if(session.State.Dialogue is not null||session.OptionalTrainingMenuActive)hint="Pad: arrows/stick choose, A (south) confirm, B (east) back, Start pause";
        Text(hint,30,725,15);
    }
}
