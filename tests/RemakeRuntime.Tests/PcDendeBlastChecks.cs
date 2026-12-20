using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcDendeBlastChecks
{
    internal static object Controls(PcContent content,string transformationSeed,string output)
    {
        var checks=0;var futures=0;var guards=0;var branches=0;
        void Check(bool value,string name){if(!value)throw new InvalidDataException(name);checks++;}
        var initial=File.ReadAllText(transformationSeed);
        var sample=PcSession.Restore(content,initial);sample.SetTextSpeed(2);sample.TickStory();
        Check(sample.DendeDeathActive&&sample.State.Story!.ThirdFrieza!.DendeDeath!.FilmFrame==0,"New native blast entry");
        void Reject(Action<PcSave> edit)
        {
            var bad=JsonSerializer.Deserialize<PcSave>(sample.Save())!;edit(bad);
            try{PcSession.Restore(content,JsonSerializer.Serialize(bad));}catch(InvalidDataException){guards++;return;}
            throw new InvalidDataException("Invalid blast state was accepted.");
        }
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{FilmFrame=413});
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{FilmFrame=376});
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{ReturnFrame=0});
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{Confirm=1});
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{Cancel=1});
        Reject(s=>s.Story!.ThirdFrieza!.DendeDeath=s.Story.ThirdFrieza.DendeDeath! with{PortraitUploadPaused=true});
        foreach(var speed in Enumerable.Range(0,5))foreach(var cancel in new[]{false,true})
        {
            var game=PcSession.Restore(content,initial);game.SetTextSpeed(speed);game.TickStory();
            string Resources(PcSession g)=>JsonSerializer.Serialize(g.State.Party.Where(p=>p.Id!=97).Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience}));
            var party=Resources(game);
            var hand=JsonSerializer.Serialize(game.State.Hand);var items=JsonSerializer.Serialize(game.State.Inventory);var money=game.State.Zeni;
            var confirms=0;var ticks=0;var pageCancel=false;var returnTicks=0;var waited=false;
            while(game.DendeDeathActive)
            {
                Check(++ticks<2400,"Bounded active animation");var owner=game.State.Story!.ThirdFrieza!.DendeDeath!;
                if(game.DendeDeathNeedsConfirmation&&!waited)
                {
                    var original=game.Save();var held=PcSession.Restore(content,original);
                    held.State.Story!.ThirdFrieza!.DendeDeath=owner with{Steps=2400};held=PcSession.Restore(content,held.Save());
                    for(var wait=0;wait<16;wait++)held.TickStory();
                    Check(held.DendeDeathNeedsConfirmation&&held.State.Story!.ThirdFrieza!.DendeDeath!.Steps==2400,"A long caption wait does not time out");waited=true;
                }
                void Advance(PcSession g)
                {
                    if(g.DendeDeathNeedsConfirmation)
                    {
                        if(cancel&&g.State.Story!.ThirdFrieza!.DendeDeath!.Current.Memory[0x71B]==0x83)g.CancelDendeDeath();
                        else if(cancel&&g.State.Story!.ThirdFrieza!.DendeDeath!.Current.Memory[0x71B]==0x82&&!pageCancel)g.CancelDendeDeath();
                        else g.ConfirmDendeDeath();
                    }
                    g.TickMotionAudioRelease();g.TickStory();
                }
                var pending=game.DendeDeathNeedsConfirmation;var middle=pending&&owner.Current.Memory[0x71B]==0x82;
                var canonical=ticks%32==0||pending||owner.ReturnFrame is 0 or 15 or 33;
                var copy=canonical?PcSession.Restore(content,game.Save()):null;
                if(copy is not null)Advance(copy);Advance(game);
                if(copy is not null){Check(copy.Save()==game.Save(),"Exact saved blast future");futures++;}
                if(pending)
                {
                    if(cancel&&middle&&!pageCancel){Check(game.DendeDeathNeedsConfirmation,"B cannot consume an A-only page");pageCancel=true;}
                    else confirms++;
                }
                if(owner.ReturnFrame is not null)
                {
                    returnTicks++;
                    if(game.DendeDeathActive)Check(game.State.Party.Any(p=>p.Id==97&&p.Hp==0),"KO remains in the active roster until the fade finishes");
                }
                if(game.State.Story?.ThirdFrieza?.DendeDeath is{Stage:2})Check(game.State.Party.Single(p=>p.Id==97).Hp==0,"Dende is KO when the action finishes");
            }
            Check(confirms==3&&returnTicks==34,"Three original gates and a34-frame return");
            Check(game.State.Battle is{Encounter:110,Round:2}&&game.State.Party.All(p=>p.Id!=97)&&game.State.StoredParty.Single(p=>p.Id==97).Hp==0,"One native KO storage and fresh110");
            Check(Resources(game)==party&&JsonSerializer.Serialize(game.State.Hand)==hand&&JsonSerializer.Serialize(game.State.Inventory)==items&&game.State.Zeni==money,"No party, card, item or money rewrite");branches++;
            if(speed==2&&!cancel)File.WriteAllText(output,game.Save());
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,MalformedGuards=guards,SpeedAndButtonBranches=branches,PlayerFilesReadOnly=true,AssistedEntryFixture=true};
    }
}
