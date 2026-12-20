namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool HumanTrainingActive=>Data.HumanTraining is not null&&State.Story is{Stage:PcStoryStage.RaditzAftermath,Scene:{Kind:PcEarlySceneKind.HumanTraining,HumanTraining:not null}};
    private PcHumanTrainingPlayback HumanPlayback=>State.Story!.Scene!.HumanTraining!;
    private PcHumanTrainingPhaseData HumanPhase=>Data.HumanTraining!.Phases[HumanPlayback.Phase];
    public bool HumanTrainingTextRevealing=>HumanTrainingActive&&HumanPlayback.Transition is null&&HumanPlayback.Closing is null&&HumanPlayback.Age>=HumanPhase.TextDelay&&HumanPlayback.Text<HumanPhase.Text[HumanPlayback.TextSpeed].Length-1;
    public bool CanAdvanceHumanTraining=>HumanTrainingActive&&HumanPlayback.Transition is null&&HumanPlayback.Closing is null&&HumanPlayback.Age>=HumanPhase.TextDelay&&!HumanTrainingTextRevealing;
    public int HumanTrainingConfirmations=>HumanTrainingActive?HumanPlayback.Confirmations:0;
    private void InitializeHumanTraining()
    {
        if(Data.HumanTraining is null)return;
        State.Story!.Scene!.HumanTraining=new(){TextSpeed=TextSpeed};
        RepairHumanTrainingAudio(Data,State);
    }
    // The original continues the training motion while its message waits.
    // Body, typewriter, input/close, arrow and transition have separate ownership.
    private void TickHumanTraining()
    {
        var n=HumanPlayback;var p=HumanPhase;n.Clock++;n.Age++;
        try
        {
            if(n.Transition is{} transition)
            {
                if(transition+1<p.Transition.Length){n.Transition=transition+1;return;}
                if(n.Phase==3){BeginEarlyScene(PcEarlySceneKind.Caption,4);return;}
                n.Phase++;n.Age=0;n.Motion=0;n.Text=0;n.ReadyFrame=0;n.HudClosed=false;n.TextSettled=false;n.TextSpeed=TextSpeed;n.Fast=false;n.Closing=null;n.Transition=null;n.Arrow=false;n.ArrowPending=false;n.ArrowSet=false;n.ArrowPendingSet=false;return;
            }
            n.Motion=Math.Min(n.Motion+1,p.Motion.Length-1);
            var refresh=n.Age>=p.HudRefresh[n.TextSpeed].Length||p.HudRefresh[n.TextSpeed][checked((int)n.Age)];
            if(refresh){n.Arrow=n.ArrowPending;n.ArrowSet=n.ArrowPendingSet;}
            if(n.Age>p.TextDelay)
            {
                if(n.Closing is{} closing)
                {
                    if(closing<0){n.Confirmations++;n.LastConfirmationClock=n.Clock;RequestHumanTrainingSound(n,2);}
                    n.Closing=Math.Min(closing+1,p.Close.Length);
                    if(closing>=0&&refresh)n.HudClosed=true;
                    n.ReadyFrame=Math.Min(n.ReadyFrame+1,32);
                }
                else
                {
                    ApplyHumanTrainingSpeed();
                    var text=p.Text[n.TextSpeed];
                    if(n.Text<text.Length-1)n.Text++;
                    else {n.ReadyFrame=Math.Min(n.ReadyFrame+1,32);n.TextSettled=true;if((n.Clock&7)==0){n.ArrowPending=(n.Clock&8)!=0;n.ArrowPendingSet=true;}}
                }
            }
            if(n.Motion==p.Motion.Length-1&&n.Closing==p.Close.Length)n.Transition=0;
        }
        finally{if(ReferenceEquals(State.Story?.Scene?.HumanTraining,n))TickHumanTrainingAudio(n);}
    }
    private void ApplyHumanTrainingSpeed()
    {
        var n=HumanPlayback;var desired=n.Fast?0:TextSpeed;if(desired==n.TextSpeed)return;
        var old=HumanPhase.Text[n.TextSpeed];var next=HumanPhase.Text[desired];var progress=old[n.Text].Progress;
        var index=Array.FindIndex(next,f=>f.Progress>=progress);
        n.Text=n.Text==old.Length-1||index<0?next.Length-1:index;
        n.TextSpeed=desired;
    }
    public bool ConfirmHumanTrainingDialogue()
    {
        if(!HumanTrainingActive||HumanPlayback.Transition is not null||HumanPlayback.Closing is not null||HumanPlayback.Age<HumanPhase.TextDelay)return false;
        if(HumanTrainingTextRevealing){HumanPlayback.Fast=true;ApplyHumanTrainingSpeed();return false;}
        HumanPlayback.Closing=-1;return true;
    }
    private static void RepairHumanTraining(PcGameData data,PcSave state)
    {
        if(data.HumanTraining is null||state.Story is not{Stage:PcStoryStage.RaditzAftermath,Scene:{Kind:PcEarlySceneKind.HumanTraining,HumanTraining:null} scene})return;
        // Only the exact former static owner migrates. It has no earned scene
        // progress to discard; unrelated saves retain their canonical shape.
        if(scene.Step!=0||scene.Timer is <0 or >=64||scene.Frames!=scene.Timer||scene.Actors.Count!=0||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0)return;
        scene.Timer=0;scene.Frames=0;scene.HumanTraining=new(){TextSpeed=state.TextSpeed??2};
    }
    internal static void ValidateHumanTrainingData(PcGameData data)
    {
        var d=data.HumanTraining;if(d is null)return;if(d.Phases is not{Length:4})throw new InvalidDataException("Missing human training scene assets.");
        var images=data.Images.ToDictionary(x=>x.Id,StringComparer.Ordinal);
        void Image(string id,int height){if(!images.TryGetValue(id,out var image)||image.Width!=256||image.Height!=height)throw new InvalidDataException("Invalid human training image.");}
        for(var i=0;i<4;i++)
        {
            var p=d.Phases[i];if(p is null||p.Message!=158+i||p.TextDelay is <0 or >128||p.Motion.Length==0||p.LeadHud.Length!=p.TextDelay||p.Text is not{Length:5}||p.ReadyText is not{Length:5}||p.ReadyText.Any(f=>f is not{Length:33})||p.ArrowPixels.Any(px=>px<0||px>=72*256)||p.HudRefresh is not{Length:5}||p.HudRefresh.Any(f=>f is null||f.Length<p.Motion.Length)||p.ReadyHud is not{Length:5}||p.Idle is not{Length:2}||p.Close.Length==0||p.Transition.Length==0)throw new InvalidDataException("Invalid human training phase assets.");
            if(d.NativeImpactSounds&&(p.Impacts.Length==0||p.Impacts.Any(c=>c.Frame<1||c.Frame>=p.Motion.Length||c.Command is not(28 or 29)||c.ClockDependent&&c.Command!=28)||!p.Impacts.Select(c=>c.Frame).SequenceEqual(p.Impacts.Select(c=>c.Frame).Order())))throw new InvalidDataException("Invalid training impact cues.");
            if(d.NativeImpactSounds&&p.TransitionImpacts.Any(c=>c.Frame<0||c.Frame>=p.Transition.Length||c.Command is not(28 or 29)||c.ClockDependent&&c.Command!=28))throw new InvalidDataException("Invalid training transition impact cues.");
            foreach(var id in p.Motion)Image(id,167);foreach(var id in p.LeadHud.Concat(p.ReadyHud).Concat(p.ReadyText.SelectMany(x=>x)).Concat(p.Idle).Concat(p.Close))Image(id,72);foreach(var id in p.Transition)Image(id,239);
            foreach(var text in p.Text){if(text is null||text.Length==0||text.Any(f=>f is null||f.Progress<0))throw new InvalidDataException("Invalid human training text assets.");foreach(var f in text)Image(f.Image,72);}
        }
    }
    private static void ValidateHumanTraining(PcGameData data,PcSave state)
    {
        var scene=state.Story!.Scene!;var n=scene.HumanTraining;
        if(data.HumanTraining is null||n is null)throw new InvalidDataException("Missing human training playback.");
        if(scene.Kind!=PcEarlySceneKind.HumanTraining||scene.Timer!=0||scene.Step!=0||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0||scene.Actors.Count!=0||state.Dialogue is not null||n.Phase is <0 or >3||n.Clock<0||n.Clock!=scene.Frames||n.Age<0||n.Age>n.Clock||n.TextSpeed is <0 or >4)throw new InvalidDataException("Invalid human training owner.");
        ValidateHumanTrainingAudio(data,n);
        var p=data.HumanTraining.Phases[n.Phase];
        if((n.Confirmations==0)!=(n.LastConfirmationClock is null)||n.LastConfirmationClock is{} last&&(last<0||last>n.Clock)||n.ReadyFrame is <0 or >32||n.HudClosed&&n.Closing is null||n.TextSettled&&n.Text!=p.Text[n.TextSpeed].Length-1||n.ArrowSet&&!n.ArrowPendingSet||n.ArrowPendingSet&&!n.TextSettled||n.Closing is not null&&n.Age<p.TextDelay||n.Phase==0&&n.Age!=n.Clock)throw new InvalidDataException("Invalid human training text/arrow ownership.");
        if(n.Motion<0||n.Motion>=p.Motion.Length||n.Motion!=Math.Min(n.Age,p.Motion.Length-1)||n.Text<0||n.Text>=p.Text[n.TextSpeed].Length||n.Closing is{} close&&(close< -1||close>p.Close.Length)||n.Transition is{} transition&&(transition<0||transition>=p.Transition.Length)||n.Closing is not null&&n.Text!=p.Text[n.TextSpeed].Length-1||n.Transition is not null&&(n.Closing!=p.Close.Length||n.Motion!=p.Motion.Length-1)||n.Confirmations!=n.Phase+(n.Closing is>=0?1:0))throw new InvalidDataException("Invalid human training progress.");
    }
    public byte[] RenderHumanTraining()
    {
        if(!HumanTrainingActive)throw new InvalidOperationException("No human training scene is active.");
        var n=HumanPlayback;var p=HumanPhase;
        if(n.Transition is{} transition)return Content.Pixels(p.Transition[transition]).ToArray();
        var pixels=new byte[256*239*4];Content.Pixels(p.Motion[n.Motion]).CopyTo(pixels);
        var text=p.Text[n.TextSpeed];
        var ready=n.Text==text.Length-1;
        var closed=n.Closing is>0&&n.HudClosed;
        var hud=n.Age<p.TextDelay?p.LeadHud[checked((int)n.Age)]:closed?p.Close[Math.Min(n.Closing!.Value,p.Close.Length-1)]:ready?p.ReadyText[n.TextSpeed][n.ReadyFrame]:text[n.Text].Image;
        Content.Pixels(hud).CopyTo(pixels.AsSpan(167*1024));
        if(ready&&!closed&&n.ReadyFrame>0)
        {
            var arrow=Content.Pixels(n.ArrowSet?p.Idle[n.Arrow?1:0]:p.ReadyHud[n.TextSpeed]);
            foreach(var px in p.ArrowPixels)arrow.AsSpan(px*4,4).CopyTo(pixels.AsSpan(167*1024+px*4,4));
        }
        return pixels;
    }
}
