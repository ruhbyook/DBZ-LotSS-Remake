using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private bool dendeMenuOpen;
    private int dendeCaster,dendeTarget;
    private PcDendeRecoveryPage dendePage;
    private bool TryOpenSelectedDendeRecovery(int player)
    {
        var fighter = session.State.Party[player];
        if ((fighter.RosterIdentity ?? fighter.Curve) != 11) return false;
        dendeCaster = player;
        if (fighter.Level < 3 || session.DendeRecoverySpent)
        {
            dendePage = PcDendeRecoveryPage.Rest;
            dendeMenuOpen = true; debt = 0; notice = ""; AudioMenuOpen();
            return true;
        }
        var targets = session.DendeRecoveryTargets(player);
        if (targets.Count == 0)
        {
            notice = session.DendeRecoverySpent ? "Dende has already healed this turn." :
                "Dende has no available recovery target.";
            return true;
        }
        dendeCaster = player;
        dendeTarget = targets[0];
        dendeMenuOpen = true;
        dendePage = PcDendeRecoveryPage.Prompt;
        debt = 0;
        notice = "";
        AudioMenuOpen();
        return true;
    }
    private void OpenDendeRecovery()
    {
        dendeCaster=session.DendeRecoveryCasters.First(c=>session.DendeRecoveryTargets(c).Count>0);
        dendeTarget=session.DendeRecoveryTargets(dendeCaster)[0];dendePage=PcDendeRecoveryPage.Prompt;dendeMenuOpen=true;debt=0;notice="";AudioMenuOpen();
    }
    private void UpdateDendeRecovery()
    {
        if(session.DendeRecoveryActive)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9&&session.DendeRecoveryActive;i++){debt-=1.0/60;TickDendeRecoveryFromInput();}
            return;
        }
        HandleDendeRecoveryKeys(Key);
    }
    private void HandleDendeRecoveryKeys(Func<KeyboardKey,bool> pressed)
    {
        var direction=pressed(KeyboardKey.Up)||pressed(KeyboardKey.Left)||pressed(KeyboardKey.W)||pressed(KeyboardKey.A)?-1:
            pressed(KeyboardKey.Down)||pressed(KeyboardKey.Right)||pressed(KeyboardKey.S)||pressed(KeyboardKey.D)?1:0;
        HandleDendeRecoveryInput(direction, pressed(KeyboardKey.H),
            pressed(KeyboardKey.G), pressed(KeyboardKey.K)||pressed(KeyboardKey.I),
            pressed(KeyboardKey.Q)?-1:pressed(KeyboardKey.E)?1:0);
    }
    private void TickDendeRecoveryFromInput()
    {
        session.TickDendeRecovery();
        if(!session.DendeRecoveryActive)FinishDendeRecoveryInput();
    }
    private void FinishDendeRecoveryInput()
    {
        // Source01:A150/A17C returns to the selected caster's fighter menu.
        // Recovery neither cancels drafted attacks nor returns their cards.
        originalBattleOwner=session.State.Battle;originalBattleRound=session.State.Battle?.Round??0;
        originalBattlePartyMenu=null;debt=0;notice="";
    }
    private void HandleDendeRecoveryInput(int direction, bool confirm, bool cancel, bool close, int healer)
    {
        if(close){dendeMenuOpen=false;notice="";return;}
        if(dendePage==PcDendeRecoveryPage.Rest)
        {if(confirm||cancel)dendeMenuOpen=false;return;}
        if(cancel)
        {
            if(dendePage==PcDendeRecoveryPage.Targets)dendePage=PcDendeRecoveryPage.Prompt;
            else dendeMenuOpen=false;
            notice="";return;
        }
        if(dendePage==PcDendeRecoveryPage.Prompt)
        {if(confirm)dendePage=PcDendeRecoveryPage.Targets;return;}
        var casters=session.DendeRecoveryCasters.Where(c=>session.DendeRecoveryTargets(c).Count>0).ToArray();
        if(casters.Length==0){dendeMenuOpen=false;return;}
        if(!casters.Contains(dendeCaster))dendeCaster=casters[0];
        if(healer!=0)dendeCaster=casters[(Array.IndexOf(casters,dendeCaster)+casters.Length+healer)%casters.Length];
        var targets=session.DendeRecoveryTargets(dendeCaster).ToArray();
        if(!targets.Contains(dendeTarget))dendeTarget=targets[0];
        if(direction!=0)dendeTarget=targets[(Array.IndexOf(targets,dendeTarget)+targets.Length+direction)%targets.Length];
        if(confirm)
        {
            session.BeginDendeRecovery(dendeCaster,dendeTarget);dendeMenuOpen=false;debt=0;
            if(!session.DendeRecoveryActive)FinishDendeRecoveryInput();
        }
    }
    private void DrawDendeRecovery()
    {
        if(PcDendeRecoveryUiRenderer.Available(session))
        {
            var activeRecovery=session.State.Battle?.DendeRecovery;
            DrawGameScreen(PcDendeRecoveryUiRenderer.Render(session,OriginalBattleSelection(),
                activeRecovery?.Caster??dendeCaster,activeRecovery?.Target??dendeTarget,
                activeRecovery is null?dendePage:PcDendeRecoveryPage.Recovering));
            return;
        }
        Raylib.DrawRectangle(180,130,920,530,Back);Raylib.DrawRectangleLines(180,130,920,530,Accent);
        Text("Dende â€” Recovery",215,160,28);
        if(session.State.Battle?.DendeRecovery is{} recovery)
        {
            var p=session.State.Party[recovery.Target];Fighter(p,250,265,24,40);
            Text("Restoring HP and Ki...",250,500,24);Text("Hold Tab to speed up",250,565,18);return;
        }
        if(dendePage==PcDendeRecoveryPage.Rest){Text("He's resting!",215,205,21);return;}
        if(dendePage==PcDendeRecoveryPage.Prompt){Text("Who do you want to heal?",215,205,21);return;}
        Text("Choose a living ally. Free; once per turn.",215,205,21);
        var targets=session.DendeRecoveryTargets(dendeCaster).ToArray();var selected=Array.IndexOf(targets,dendeTarget);
        var start=Math.Max(0,selected-3);for(var row=start;row<Math.Min(targets.Length,start+6);row++)
        {
            var p=session.State.Party[targets[row]];var y=255+(row-start)*44;
            Text($"{(targets[row]==dendeTarget?">":" ")} {FighterName(p)}   HP {p.Hp}/{p.MaxHp}   Ki {p.Ki}/{p.MaxKi}",220,y,22,targets[row]==dendeTarget?Accent:Ink);
        }
        Text("Arrows: choose   H: recover   G/K/I: cancel",215,565,19);
        if(session.DendeRecoveryCasters.Count>1)Text("Q/E: choose healer",215,600,18);
    }
}
