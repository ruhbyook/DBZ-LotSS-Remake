using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void UpdateOptionalTraining(PcFieldMenuInput? injected = null)
    {
        bool Pressed(KeyboardKey key)=>injected is not{} value?Key(key):key switch
        {
            KeyboardKey.Up or KeyboardKey.W=>value.Up,
            KeyboardKey.Down or KeyboardKey.S=>value.Down,
            KeyboardKey.Left or KeyboardKey.A=>value.Left,
            KeyboardKey.Right or KeyboardKey.D=>value.Right,
            KeyboardKey.H=>value.Confirm,
            KeyboardKey.G=>value.Cancel,
            _=>false
        };
        var n=session.State.Story!.OptionalTraining!;
        if(n.KiExercise is not null){UpdateKiExercise();return;}
        if(PcFieldMenuRenderer.OptionalTrainingAvailable(session) &&
            n.Phase is PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection)
        {
            if(injected is null)AdvanceOptionalTrainingMenuClock(Raylib.GetFrameTime(),Held(KeyboardKey.Tab));
            var input=injected??new PcFieldMenuInput(
                Up:Pressed(KeyboardKey.Up)||Pressed(KeyboardKey.W),Down:Pressed(KeyboardKey.Down)||Pressed(KeyboardKey.S),
                Left:Pressed(KeyboardKey.Left)||Pressed(KeyboardKey.A),Right:Pressed(KeyboardKey.Right)||Pressed(KeyboardKey.D),
                Confirm:Pressed(KeyboardKey.H),Cancel:Pressed(KeyboardKey.G));
            if(n is {Trainer:null,Phase:PcOptionalTrainingPhase.KiSelection} && input.Confirm && !input.Cancel)
                StartTrainerWalk();
            session.UpdateOptionalTrainingMenu(input);
            if(trainerWalk!=null && !session.CanBeginNativeKiTraining)trainerWalk=null;
            if(session.CanBeginNativeKiTraining)session.BeginNativeKiTraining();
            notice="";return;
        }
        debt=0;
        if(n.Phase==PcOptionalTrainingPhase.KiSelection)
        {
            if(Pressed(KeyboardKey.Up)||Pressed(KeyboardKey.W))n.KiSelection=(n.KiSelection+session.State.Party.Count-1)%session.State.Party.Count;
            if(Pressed(KeyboardKey.Down)||Pressed(KeyboardKey.S))n.KiSelection=(n.KiSelection+1)%session.State.Party.Count;
            if(Pressed(KeyboardKey.G)){session.LeaveOptionalTraining();return;}
            if(Pressed(KeyboardKey.H)||Pressed(KeyboardKey.Enter))
            {if(session.CanChooseKiActor(n.KiSelection))
                {
                    session.ChooseKiActor(n.KiSelection);
                    if(session.CanBeginNativeKiTraining)session.BeginNativeKiTraining();
                }else notice="Choose a living base-roster character.";}
            else notice="Choose a character. H/Enter: train   G: return.";return;
        }
        if(n.Information)
        {notice="Party status — G: return to training controls.";if(Pressed(KeyboardKey.G))session.LeaveOptionalTraining();return;}
        if(Pressed(KeyboardKey.Up)||Pressed(KeyboardKey.W))n.Selection=(n.Selection+2)%3;
        if(Pressed(KeyboardKey.Down)||Pressed(KeyboardKey.S))n.Selection=(n.Selection+1)%3;
        if(Pressed(KeyboardKey.G)){session.LeaveOptionalTraining();ResetOrders();return;}
        if(session.InBountyCourse&&Pressed(KeyboardKey.R)){session.ChooseOptionalTraining(1);ResetOrders();return;}
        if(Pressed(KeyboardKey.H)||Pressed(KeyboardKey.Enter)){session.ChooseOptionalTraining(n.Selection);ResetOrders();}
        notice=session.InBountyCourse?"Training: Atk / Flee / Menu. Flee forfeits another admission fee.":"Trainer: Fight / Raise Ki / Leave.";
    }
    private void AdvanceOptionalTrainingMenuClock(double elapsed,bool turbo=false)
    {
        if(paused||!session.OptionalTrainingMenuActive||!PcFieldMenuRenderer.OptionalTrainingAvailable(session)||
            session.State.Story?.OptionalTraining?.Phase is not(PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection))
        {debt=0;return;}
        debt=Math.Min(debt+Math.Min(Math.Max(0,elapsed),.1)*(turbo?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickOptionalTrainingMenu();}
    }
    private bool kiPendingA,kiPendingB,kiPendingX,kiPendingY;
    private void UpdateKiExercise()
    {
        if(session.NativeKiTrainingActive){UpdateNativeKiExercise();return;}
        var k=session.State.Story!.OptionalTraining!.KiExercise!;
        var a=Held(KeyboardKey.H)||Held(KeyboardKey.Enter);var b=Held(KeyboardKey.G);
        var x=Held(KeyboardKey.Y);var y=Held(KeyboardKey.T);
        if(k.Phase!=PcKiExercisePhase.Charging)
        {
            debt=0;kiPendingA=kiPendingB=kiPendingX=kiPendingY=false;
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Key(KeyboardKey.G)||Key(KeyboardKey.Y)||Key(KeyboardKey.T))session.ConfirmKiTraining(a,b,x,y);
            notice="H/Enter: continue. Esc pauses; F5 saves.";return;
        }
        kiPendingA|=Key(KeyboardKey.H)||Key(KeyboardKey.Enter);kiPendingB|=Key(KeyboardKey.G);kiPendingX|=Key(KeyboardKey.Y);kiPendingY|=Key(KeyboardKey.T);
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Raylib.IsKeyDown(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.KiExerciseNeedsTicks;i++)
        {debt-=1.0/60;session.TickKiTraining(a||kiPendingA,b||kiPendingB,x||kiPendingX,y||kiPendingY);kiPendingA=kiPendingB=kiPendingX=kiPendingY=false;}
        notice="Tap H/G (or Y/T) rapidly. Holding a button does not repeat.";
    }
    private void DrawKiExercise(PcKiExercise k)
    {
        var name=content.Data.Actor(session.State.Party[k.Actor].Id).Name;Text(name,240,310,24);
        switch(k.Phase)
        {
            case PcKiExercisePhase.Refused:
                Text("Not enough Ki to train.",240,365,23);Text($"Need at least {k.InitialMaxKi/2} Ki. No session is spent.",240,410,18);break;
            case PcKiExercisePhase.Instructions:
                var pages=new[]{"Raise your maximum Ki through training.","You have five seconds to build your meter.","Tap H and G rapidly. Y and T also work.","A held button counts only once. Keep tapping.","Stronger results cost more current Ki. Ready?"};
                Text(pages[k.Page],240,365,20);Text($"Instructions {k.Page+1}/5",240,420,18);break;
            case PcKiExercisePhase.Charging:
                Text($"Time left: {(300-k.Ticks)/60.0:0.0}s   Meter: {k.Meter}",240,360,23);
                Raylib.DrawRectangle(240,410,560,30,Back);Raylib.DrawRectangle(240,410,Math.Min(560,k.Meter*560/49),30,Accent);
                Text("Tap H/G (or Y/T) rapidly!",240,475,23);break;
            case PcKiExercisePhase.Reward:
                Text($"Maximum Ki will increase by {PcKiTrainingRules.Gain(k.Meter)}.",240,365,23);break;
            case PcKiExercisePhase.Cost:
                Text($"Training used {PcKiTrainingRules.Cost(k.InitialMaxKi,k.Meter)} Ki.",240,365,23);
                Text("Continue to return to the trainer.",240,415,19);break;
        }
        if(k.Phase!=PcKiExercisePhase.Charging)Text("H/Enter: continue",240,555,18);
    }
    // Animate a detached room so the presentation never moves the saved player.
    private PcSession? trainerWalk;
    private double walkTicks;
    private void ConfirmTrainerDialogue(int choice)
    {
        if(choice==0 && session.State.Dialogue?.Choice==7 &&
            session.State.Story?.OptionalTraining is {Trainer:null,Phase:PcOptionalTrainingPhase.FeeConfirmation})
            StartTrainerWalk();
        session.ChooseDialogue(choice);
    }
    private void StartTrainerWalk()
    {
        trainerWalk=PcSession.Restore(content,session.Save());
        var s=trainerWalk.State;
        s.Story=null;
        s.Dialogue=null;
        s.Facing=0;
        var room=trainerWalk.Data.Rooms.Single(r=>r.Door==s.RoomDoor);
        s.Y=Math.Max(s.Y,room.SpawnY-56);
        walkTicks=0;
    }
    private void TickTrainerWalk(double seconds)
    {
        var scene=trainerWalk!;
        var s=scene.State;
        var room=scene.Data.Rooms.Single(r=>r.Door==s.RoomDoor);
        walkTicks+=60*Math.Min(seconds,.1);
        while(walkTicks>=1)
        {
            walkTicks--;
            if(s.X!=room.SpawnX)
            {
                s.Facing=s.X<room.SpawnX?3:2;
                s.X+=Math.Sign(room.SpawnX-s.X);
            }
            else if(s.Y<room.SpawnY){s.Facing=0;s.Y++;}
            else {trainerWalk=null;return;}
            s.Ticks++;
            s.LastMovedTick=scene.FieldDrawClock;
        }
    }

    private void DrawOptionalTrainingPanel()
    {
        if(!session.OptionalTrainingMenuActive || session.InBountyCourse && OriginalBattleUiAvailable)return;
        var n=session.State.Story!.OptionalTraining!;
        if(session.NativeKiTrainingActive)return;
        if(PcFieldMenuRenderer.OptionalTrainingAvailable(session) &&
            n.Phase is PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection)
        {
            DrawGameScreen(PcFieldMenuRenderer.ComposeOptionalTraining(session,
                PcFieldRenderer.RenderMenu(session),session.FrameCounter));return;
        }
        Raylib.DrawRectangle(210,200,650,420,Panel);
        Text(n.Phase==PcOptionalTrainingPhase.Root?"Training house":session.InBountyCourse?$"Bounty course — battle {n.Wave}/10":"Raise Ki",240,225,25);
        Text($"Sessions remaining: {session.State.TrainingAllowance!.Remaining}   Zeni: {session.State.Zeni}",240,265,18);
        if(n.KiExercise is{} exercise){DrawKiExercise(exercise);return;}
        if(n.Information||n.Phase==PcOptionalTrainingPhase.KiSelection)
        {
            for(var i=0;i<session.State.Party.Count;i++)
            {
                var p=session.State.Party[i];
                if(n.Phase==PcOptionalTrainingPhase.KiSelection&&i==n.KiSelection)Raylib.DrawRectangle(235,305+i*27,590,27,Accent);
                Text($"{content.Data.Actor(p.Id).Name}   HP {p.Hp}/{p.MaxHp}   Ki {p.Ki}/{p.MaxKi}   Lv {p.Level}",240,310+i*27,16,n.Phase==PcOptionalTrainingPhase.KiSelection&&i==n.KiSelection?Back:Ink);
            }
            Text("G: return",240,580,18);return;
        }
        var labels=n.Phase==PcOptionalTrainingPhase.Root?new[]{"Fight","Raise Ki","Leave"}:new[]{"Atk","Flee","Menu"};
        for(var i=0;i<labels.Length;i++)
        {
            if(i==n.Selection)Raylib.DrawRectangle(235,310+i*65,590,52,Accent);
            Text(labels[i],255,325+i*65,23,i==n.Selection?Back:Ink);
        }
        Text("Up/Down: select   H/Enter: confirm   G: back",240,555,18);
    }
}
