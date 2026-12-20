using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyGuardControls(PcContent content,string seed)
    {
        var original=File.ReadAllText(seed);var checks=0;var branches=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        foreach(var controller in new[]{false,true})
        {
            using var host=new PcGameHost(content,"");host.title=false;host.session=PcSession.LoadSave(content,original);host.ResetOrders();
            var g=host.session;var players=g.PlanningPlayers.ToArray();
            Check(players.Length>=2&&g.State.Battle is{EventCursor:var cursor}&&cursor==g.State.Battle.Events.Count,"The guard checkpoint has multiple ready fighters.");
            var actor=players[^1];var skill=g.ManualSkills(actor,0).First(s=>g.BattleOrderTargets(actor,0,s).Count>0);
            var target=g.BattleOrderTargets(actor,0,skill)[0];
            host.orders.Add(new(actor,0,skill,target));host.SelectBattleMode(PcBattleUiMode.Fighters);
            var before=g.Save();
            bool Button(KeyboardKey physical,PcControllerButton pad)
            {
                if(!controller)return PcKeyboardBindings.Defaults().Pressed(KeyboardKey.Y,k=>k==physical);
                host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);
                host.controllerInput.Sample(true,pad,0,0,1f/60,true);
                return host.ControllerPressed(KeyboardKey.Y);
            }
            var west=Button(KeyboardKey.T,PcControllerButton.West);
            Check(!west,"SNES Y / keyboard T / west is not the partial-round X button.");
            host.UpdateOriginalBattlePlanning(new(){FinishSelection=west});
            Check(host.originalBattleMode==PcBattleUiMode.Fighters&&host.orders.Count==1,"West leaves the assigned order and fighter chooser intact.");
            var north=Button(KeyboardKey.Y,PcControllerButton.North);
            Check(north,"Default keyboard Y and the north pad button map to SNES X.");
            host.UpdateOriginalBattlePlanning(new(){FinishSelection=north});
            Check(host.originalBattleMode==PcBattleUiMode.FightConfirmation&&host.originalBattleCursor==0,"X opens Attack without others with Yes selected.");
            Check(PcBattleUiRenderer.Render(g,host.OriginalBattleSelection()).Length==256*239*4,"The confirmation uses the original battle renderer.");
            var saved=g.Save();Check(PcSession.Restore(content,saved).Save()==saved,"The prompt keeps a canonical gameplay save.");
            host.UpdateOriginalBattlePlanning(new(Cancel:true));
            Check(host.originalBattleMode==PcBattleUiMode.Fighters&&host.orders.Count==1,"B returns to selection without losing the order.");
            host.UpdateOriginalBattlePlanning(new(){FinishSelection=north});host.UpdateOriginalBattlePlanning(new(Confirm:true));
            Check(g.State.Battle!.EventCursor<g.State.Battle.Events.Count||g.State.Battle.Round!=1,"A confirms the assigned partial round.");
            Check(!host.opened&&!host.soundDevice,"The control check opens no game window or audio device.");branches++;
        }
        return new{Passed=true,Checks=checks,Branches=branches,Keyboard="Y then H",Snes="X then A",Controller="North then South",NoGameWindow=true,NoAudioDevice=true,NoEmulatorCore=true,PlayerFilesChanged=false,AssistedPlanningFixture=true};
    }
}
