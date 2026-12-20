using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcDendeRecoveryChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var checks=0;var futures=0;var recoveries=0;var sourceSteps=0;var refusals=0;var criticalCases=0;
        var data=content.Data;var source=new OriginalEffectData(rom);
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical Dende recovery save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved Dende recovery future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Dende recovery result restores canonically");futures++;
        }
        void Refuse(PcSession g,Action action)
        {
            var save=g.Save();try{action();}catch(Exception e)when(e is InvalidOperationException or ArgumentException)
            {Check(g.Save()==save,"Unavailable Dende command leaves every saved field unchanged");refusals++;return;}
            throw new InvalidOperationException("Unavailable Dende command accepted");
        }
        PcSession Fixture(int identity=2,int level=20)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=24;g.State.X=g.State.Y=128;g.State.WorldPlayerGroup=2;
            var actor=identity switch{0=>0,1=>9,7=>15,_=>1};
            g.State.Party=[PcFighter.Create(data,actor,identity,level),PcFighter.Create(data,data.NamekVillage.Ally,11,3)];
            var p=g.State.Party[0];p.Hp=43;p.MaxHp=150;p.Ki=3;p.MaxKi=31;p.Bp=12345;
            var caster=g.State.Party[1];caster.Hp=caster.MaxHp=80;caster.Ki=0;caster.MaxKi=16;
            g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(19,128)).ToList();g.State.Zeni=321;
            g.BeginBattle(18);return PcSession.Restore(content,g.Save());
        }
        void Finish(PcSession g)
        {
            for(var i=0;g.DendeRecoveryActive;i++)
            {
                Check(i<7000,"Dende reaches full HP/Ki without an item wait");
                var n=g.State.Battle!.DendeRecovery!;var p=g.State.Party[n.Target];
                var expected=PcItemReference.FieldStep(rom,8,p.Hp,p.Ki,n.GoalHp,n.GoalKi);
                var target=n.Target;Step(g,x=>x.TickDendeRecovery());p=g.State.Party[target];
                Check((p.Hp,p.Ki)==expected,"Dende shares the original HP11/Ki4 word-step helpers");sourceSteps++;
                Check(g.DendeRecoveryActive==(p.Hp!=p.MaxHp||p.Ki!=p.MaxKi),"Dende ends immediately at effect phase2");
            }
            Check(g.DendeRecoverySpent&&g.CanOpenBattleItems,"Completed recovery restores commands with its once-per-menu latch");recoveries++;
        }
        string Resources(PcSession g)=>Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,
            g.State.StoryFlags,g.State.StoredParty,Round=g.State.Battle!.Round,CasterKi=g.State.Party[1].Ki});
        var game=Fixture();var original=game.Save();
        Check(!original.Contains("DendeRecovery",StringComparison.Ordinal),"Unchanged older battle saves gain no default metadata");
        Check(game.DendeRecoveryCasters.SequenceEqual(new[]{1})&&game.DendeRecoveryTargets(1).SequenceEqual(new[]{0,1}),"Level3 Dende can restore ally HP/Ki or his own Ki");
        _=game.DendeRecoveryTargets(1);Check(game.Save()==original,"Opening and cancelling target selection spends no fee, turn, Ki or latch");
        Refuse(game,()=>game.BeginDendeRecovery(0,0));Refuse(game,()=>game.BeginDendeRecovery(1,-1));Refuse(game,()=>game.BeginDendeRecovery(1,9));
        var low=Fixture();low.State.Party[1].Level=2;Check(!low.CanOpenDendeRecovery,"Dende level2 has no recovery command");Refuse(low,()=>low.BeginDendeRecovery(1,0));
        foreach(var blocked in new[]{"ko","away","enemy"})
        {
            var g=Fixture();var p=g.State.Party[0];
            if(blocked=="ko")p.Hp=0;if(blocked=="away")p.Unavailable=true;if(blocked=="enemy")p.BodyFlags=64;
            Check(!g.DendeRecoveryTargets(1).Contains(0),"Dende excludes KO, away and non-player target records");Refuse(g,()=>g.BeginDendeRecovery(1,0));
        }
        // The physical healer selector includes full ready fighters. Confirming
        // one spends C38 and returns to the same selector without animation.
        var full=Fixture();full.State.Party[0].Hp=full.State.Party[0].MaxHp;full.State.Party[0].Ki=full.State.Party[0].MaxKi;
        var fullResources=Resources(full);
        Check(full.DendeRecoveryTargets(1).Contains(0),"Dende retains full ready fighters in the original target list");
        Step(full,g=>g.BeginDendeRecovery(1,0));
        Check(!full.DendeRecoveryActive&&full.DendeRecoverySpent&&Resources(full)==fullResources,"A full target spends only the once-per-menu latch");
        foreach(var casterState in new[]{"ko","away"})
        {
            var g=Fixture();if(casterState=="ko")g.State.Party[1].Hp=0;else g.State.Party[1].Unavailable=true;
            Check(g.CanOpenDendeRecovery,"Source roster finder does not add a living/ready-caster gate");
            Step(g,x=>x.BeginDendeRecovery(1,0));Finish(g);
            Check(casterState=="ko"?g.State.Party[1].Hp==0:g.State.Party[1].Unavailable,"Recovery never revives or restores its unavailable caster");
        }
        var resources=Resources(game);var round=game.State.Battle!.Round;
        Step(game,x=>x.BeginDendeRecovery(1,0));
        Check(game.DendeRecoveryActive&&!game.CanOpenBattleItems&&!game.CanAttemptRun&&!game.CanOpenCharacterTools&&!game.CanReorderParty,"Recovery owns the battle menu while HP/Ki is being restored");
        Refuse(game,()=>game.CommitRound([new(0,0,0,0)]));Refuse(game,()=>game.UseBattleItem(0,-1));Refuse(game,()=>game.TryRun());
        Refuse(game,()=>game.AdvanceEvent());Refuse(game,()=>game.BeginDendeRecovery(1,1));Refuse(game,()=>game.ReorderParty([1,0]));
        Finish(game);Check(Resources(game)==resources&&game.State.Party[0].Hp==150&&game.State.Party[0].Ki==31,"A full bag remains full and recovery costs no stock, card, Ki, Zeni, random draw or turn");
        game.State.Party[0].Hp--;Refuse(game,()=>game.BeginDendeRecovery(1,0));
        // Vegeta's arrival increments C40 directly, without the command reset
        // at00:91BD. It must not manufacture a second recovery this menu turn.
        Step(game,x=>x.UseBattleItem(0,-1));
        while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)Step(game,x=>x.AdvanceEvent());
        Check(game.State.Battle!.Round==round+1&&game.DendeRecoverySpent&&!game.CanOpenDendeRecovery,"Support arrival consumes its turn but does not clear native C38");
        foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Bp=10000;p.BattlePowerBackup=10000;p.Status=255;}
        game.State.Party[0].Status=0;game.State.Party[0].Hp=59999;
        foreach(var p in game.State.Battle!.Enemies){p.Hp=p.MaxHp=60000;p.Bp=10000;p.Ki=0;p.Status=255;}
        Step(game,x=>x.CommitRound([new(0,0,0,0)]));
        while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)Step(game,x=>x.AdvanceEvent());
        Check(game.State.Phase==PcPhase.Battle&&!game.DendeRecoverySpent&&game.CanOpenDendeRecovery,"A real surviving ordinary round resets the command-menu latch");
        Check(!game.Save().Contains("DendeRecovery",StringComparison.Ordinal),"Unused latch and completed effect disappear from canonical saves");
        var self=Fixture();Step(self,x=>x.BeginDendeRecovery(1,1));Finish(self);Check(self.State.Party[1].Ki==16,"Dende can freely restore his own Ki");
        // Read the independently extracted next source row, rather than use
        // the completed-item critical helper (whose level/XP grant differs).
        foreach(var identity in new[]{0,1,2,7})foreach(var hp in new[]{5,6})foreach(var boostItem in new[]{0,5,6})
        {
            var g=Fixture(identity);
            if(boostItem!=0){g.State.Inventory[0]=new PcInventoryItem(boostItem,128);Step(g,x=>x.UseBattleItem(0,0));}
            var p=g.State.Party[0];p.Hp=hp;
            var before=(p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.Ki,Backup:p.BattlePowerBackup!.Value,Rage:p.ToRecord(data).PriorityValue);
            var gain=hp==5&&(identity is 0 or 1 or 7)&&boostItem==0;
            var row=(0x020000|source.ReadWord(0x02C13B+identity*2))+p.Level*11;
            var power=gain?(before.Bp+source.ReadWord(row)+(source.ReadByte(row+2)<<16))&0xFFFFFF:before.Bp;
            var maxHp=gain?source.ReadWord(row+6):before.MaxHp;var maxKi=gain?(before.MaxKi+source.ReadWord(row+8))&65535:before.MaxKi;
            Step(g,x=>x.BeginDendeRecovery(1,0));p=g.State.Party[0];
            Check((p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.Ki)==(before.Level,before.Experience,power,maxHp,maxKi,before.Ki),"Critical preparation keeps original level/XP/Ki while applying only eligible source maxima and BP");
            Check(p.BattlePowerBackup==((before.Backup+power-before.Bp)&0xFFFFFF)&&p.ToRecord(data).PriorityValue==(gain?source.ReadByte(row+10):before.Rage),"Critical preparation retains the source backup power and Rage row");
            Finish(g);p=g.State.Party[0];Check(p.Level==before.Level&&p.Experience==before.Experience&&p.Hp==maxHp&&p.Ki==maxKi,"Dende phase2 exit heals fully without the item1E level/XP completion");criticalCases++;
        }
        foreach(var variant in new[]{"cap","giant","kaioken"})
        {
            var id=variant=="giant"?1:0;var g=Fixture(id,variant=="cap"?data.Combat.LevelCaps[id]:20);var p=g.State.Party[0];p.Hp=5;
            if(variant=="giant")p.Id=16;
            if(variant=="kaioken"){p.Id=58;p.Kaioken=new(){BasePower=p.Bp,Active=true,Factor=4};}
            var before=(p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.Ki);
            Step(g,x=>x.BeginDendeRecovery(1,0));p=g.State.Party[0];Check(before==(p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.Ki),"Cap, giant and active Kaio-Ken suppress preparation growth");
            Finish(g);criticalCases++;
        }
        // The new controller action is edge-triggered, never a held heal loop.
        var input=new PcControllerInput();input.Sample(true,PcControllerButton.None,0,0,0);
        input.Sample(true,PcControllerButton.Heal,0,0,.016);Check(input.Pressed==PcControllerButton.Heal,"Fresh L3 exposes the Dende command");
        input.Sample(true,PcControllerButton.Heal,0,0,.1);Check(input.Pressed==PcControllerButton.None,"Held L3 cannot confirm or repeat healing");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,Recoveries=recoveries,SourceRecoverySteps=sourceSteps,CriticalPreparationCases=criticalCases,AtomicRefusals=refusals,
            FreeFullBagRecovery=true,NormalMenuReset=true,SupportTurnDoesNotReset=true,AssistedFixtures=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HardwareAcceptance=false,FullCampaignComplete=false};
    }
}
