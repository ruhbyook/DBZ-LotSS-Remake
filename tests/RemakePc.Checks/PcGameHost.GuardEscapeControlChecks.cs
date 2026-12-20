using DbzLotss.RemakeRuntime;
using System.Text.Json;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyGuardEscapeControls(PcContent content,string directory,bool repeated=false,bool island=false,bool finalForm=false)
    {
        var checks=0;var futures=0;var branches=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var names=finalForm?new[]{"native-final-form-threat-first","native-final-form-threat-last"}:island?new[]{"native-island-ground-lead-first","native-island-ground-lead-last","native-island-ground-next-first","native-island-ground-next-last","native-island-flying-lead-first","native-island-flying-lead-last","native-island-flying-next-first","native-island-flying-next-last"}:repeated?new[]{"native-repeat-ground-caption","native-repeat-flying-caption"}:new[]{"native-escape-first-page","native-escape-last-page","native-escape-gohan"};
        for(var page=0;page<names.Length;page++)foreach(var controller in new[]{false,true})
        {
            var path=Path.Combine(directory,names[page]+".pcsave.json");var seed=File.ReadAllText(path);
            using var host=new PcGameHost(content,"");host.title=false;host.session=PcSession.LoadSave(content,seed);var g=host.session;
            string Domain()=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            var domain=Domain();Check(g.DialogueWaitingForConfirmation,"The actual escape page waits for a real acknowledgement.");
            var saved=g.Save();host.AdvanceWaitingDialogueClock(1.0/120,false);Check(g.Save()==saved,"Fractional host time does not advance early.");
            var copy=PcSession.Restore(content,saved);copy.TickWaitingDialogueClock();host.AdvanceWaitingDialogueClock(1.0/120,false);Check(g.Save()==copy.Save(),"Two half ticks match the saved field-dialogue future.");futures++;
            for(var tick=0;tick<67;tick++){copy=PcSession.Restore(content,g.Save());copy.TickWaitingDialogueClock();host.AdvanceWaitingDialogueClock(1.0/60,false);Check(g.Save()==copy.Save()&&Domain()==domain,"Waiting preserves exact resources and source clock.");futures++;}
            bool Button(KeyboardKey key,PcControllerButton pad)
            {
                if(!controller)return PcKeyboardBindings.Defaults().Pressed(key,k=>k==key);
                host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);host.controllerInput.Sample(true,pad,0,0,1f/60,true);return host.ControllerPressed(key);
            }
            var acceptsB=finalForm?page==1:island?page%4 is 1 or 3:repeated||page>0;
            var gate=g.Save();var resumed=PcSession.Restore(content,gate);resumed.ConfirmDialogue();
            Check((g.FinalFormCancelCanConfirm||g.IslandCancelCanConfirm||g.GuardEscapeCancelCanConfirm||g.RepeatEscapeCancelCanConfirm)==acceptsB,"Source phase2 is A-only and phase3 accepts B.");
            Check(host.TryGuardEscapeDialogueInput(false,Button(KeyboardKey.G,PcControllerButton.East)),"Actual field-dialogue handler owns the source page.");
            Check(g.Save()==(acceptsB?resumed.Save():gate),"G/east acknowledges only the real phase3 page.");
            g=host.session=PcSession.Restore(content,gate);host.TryGuardEscapeDialogueInput(Button(KeyboardKey.H,PcControllerButton.South),false);
            Check(g.Save()==resumed.Save(),"H/south acknowledges exactly once.");futures++;
            Check(!host.opened&&!host.soundDevice&&File.ReadAllText(path)==seed,"Checks open no devices and preserve the saved input.");branches++;
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,PageControlBranches=branches,Keyboard="H=A,G=B",Controller="South=A,East=B",NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
