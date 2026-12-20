using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcKingKaiChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var savedFutures=0;var scripts=new List<int>();
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Reject(Action action,string name){try{action();}catch(Exception e)when(e is ArgumentException or InvalidOperationException or InvalidDataException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Step(PcSession game,Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical King Kai save");action(game);action(copy);Check(game.Save()==copy.Save(),"Saved King Kai future");savedFutures++;}
        void Pages(PcSession game)
        {
            for(var i=0;game.State.Dialogue is {} dialogue&&game.State.Story?.Stage!=PcStoryStage.EarthReturn&&i<25;i++)
            {
                scripts.Add(dialogue.Script);Check(game.CurrentDialoguePage is not null,"Actual King Kai dialogue page");
                if(dialogue.Script==0x12D) { Check(dialogue.Money==game.KingKaiCardLimit,"Actual stage card limit context"); Check(!game.CurrentDialoguePage!.Text.Contains("{number1}"),"Stage card limit substitution"); }
                Step(game,g=>g.AdvanceDialogue());
            }
            Check(game.State.Dialogue is null||game.State.Story?.Stage==PcStoryStage.EarthReturn,"King Kai dialogue releases next owner");
        }
        PcSession Fixture(int hp=1000,int maxHp=1000,long bp=100000)
        {
            var game=PcSession.New(content,skipOpening:true);game.State.Map=7;game.State.X=128;game.State.Y=95;game.State.Facing=1;
            var goku=PcFighter.Create(data,0,0,8);goku.Hp=hp;goku.MaxHp=maxHp;goku.Bp=bp;
            game.State.Party=[goku];game.State.StoredParty=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];
            game.State.StoryFlags.Add("chapter:king-kai");return game;
        }
        void Start(PcSession game)
        {Step(game,g=>g.Talk());Pages(game);Check(game.InKingKaiTraining&&game.State.Phase==PcPhase.Battle,"Talk enters real training menu");}
        void Events(PcSession game){while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)Step(game,g=>g.AdvanceEvent());}
        void Jump(PcSession game)
        {
            Step(game,g=>g.ChooseKingKaiCommand(0));var card=Enumerable.Range(0,5).First(i=>!game.State.Battle!.UsedCards.Contains(i));
            Step(game,g=>g.CommitKingKaiCard(card));Events(game);
        }
        Check(!PcSession.KingKaiHealthAllows(27,99)&&PcSession.KingKaiHealthAllows(28,99)&&!PcSession.KingKaiHealthAllows(750,2500)&&PcSession.KingKaiHealthAllows(751,2500)&&!PcSession.KingKaiHealthAllows(0,2560)&&PcSession.KingKaiHealthAllows(1,2560),"Strict quotient-low-byte health gate");
        var source=new OriginalEffectData(rom);
        Check(data.KingKaiCardLimits.SequenceEqual(Enumerable.Range(0,3).Select(i=>source.ReadByte(0x03CC5C+i)))&&data.KingKaiCardLimits.SequenceEqual(new byte[]{10,6,3}),"Original stage limits");
        Check(data.KingKaiDuelDrops.SequenceEqual(Enumerable.Range(0,4).Select(i=>source.ReadByte(0x1D93BA+i))),"Original duel drops");
        for(byte attack=1;attack<=8;attack++)
        {
            var expected=PcReferenceCombat.KingKaiAction(rom,attack);var actual=data.ResolveEnemyAction(52,1,attack,5);
            Check(actual.ActionId==expected.Action&&actual.Metadata==expected.Metadata&&actual.Scale==expected.Scale,"Kai forced Kamehameha matches pure source materializer");
        }
        var refusal=Fixture(30,100);Step(refusal,g=>g.Talk());Pages(refusal);
        Check(refusal.State.Story is null&&refusal.State.Phase==PcPhase.Field&&refusal.QuestFlag(1)&&!refusal.QuestFlag(8),"First-visit refusal releases field and preserves visited flag");
        Step(refusal,g=>g.Move(0,1));Check(refusal.State.Y==96,"Field moves after blank original refusal");
        var stop=Fixture();Start(stop);var before=stop.State.Party[0].Experience;var hpBefore=stop.State.Party[0].Hp;var cardsBefore=JsonSerializer.Serialize(stop.State.Hand);
        Step(stop,g=>g.ChooseKingKaiCommand(2));Step(stop,g=>g.BackFromKingKaiMenu());
        Step(stop,g=>g.ChooseKingKaiCommand(1));Step(stop,g=>g.ConfirmKingKaiStop(false));Step(stop,g=>g.ChooseKingKaiCommand(1));Step(stop,g=>g.ConfirmKingKaiStop(true));
        Check(stop.State.Story is null&&stop.State.KingKaiStage==0&&stop.State.KingKaiCardsUsed==0&&stop.State.Party[0].Experience==before&&stop.State.Party[0].Hp==hpBefore&&JsonSerializer.Serialize(stop.State.Hand)==cardsBefore,"Stop/cancel/menu/back preserve resources and stage");
        var interrupted=Fixture(60000,60000,100);Start(interrupted);Jump(interrupted);Jump(interrupted);
        var retained=interrupted.State.Hand.ToArray();var used=interrupted.State.Battle!.UsedCards.ToArray();var partialXp=interrupted.State.Party[0].Experience;
        Step(interrupted,g=>g.ChooseKingKaiCommand(0));var beforeUsed=interrupted.Save();Reject(()=>interrupted.CommitKingKaiCard(used[0]),"already consumed training card");Check(interrupted.Save()==beforeUsed,"Consumed card rejection atomic");
        Step(interrupted,g=>g.BackFromKingKaiMenu());Step(interrupted,g=>g.ChooseKingKaiCommand(1));Step(interrupted,g=>g.ConfirmKingKaiStop(true));
        Check(interrupted.State.Hand.Take(5-used.Length).SequenceEqual(retained.Where((_,i)=>!used.Contains(i)))&&interrupted.State.KingKaiCardsUsed==2&&interrupted.State.Party[0].Experience==partialXp,"Stop preserves compact survivor order before new cards without XP or counter reset");
        var invalid=JsonSerializer.Deserialize<PcSave>(stop.Save())!;invalid.KingKaiMenu=PcKingKaiMenu.Cards;
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(invalid)),"orphaned training panel");
        var wrapping=Fixture();Start(wrapping);wrapping.State.KingKaiCardsUsed=255;Jump(wrapping);Check(wrapping.State.KingKaiCardsUsed==0,"Source byte training counter wraps");
        var timeout=Fixture(60000,60000,100);Start(timeout);
        var expBefore=timeout.State.Party[0].Experience;
        for(var i=0;i<10;i++)
        {
            Check(timeout.State.Phase==PcPhase.Battle,$"Training not timed out early: step{i}, {timeout.State.Phase}, player{timeout.State.Party[0].Hp}, gravity{timeout.State.Battle!.Enemies[0].Hp}");
            Step(timeout,g=>g.ChooseKingKaiCommand(0));var corrupt=timeout.Save();Reject(()=>timeout.CommitKingKaiCard(-1),"invalid Jump card");Check(timeout.Save()==corrupt,"Invalid Jump atomic");
            var card=Enumerable.Range(0,5).First(n=>!timeout.State.Battle!.UsedCards.Contains(n));Step(timeout,g=>g.CommitKingKaiCard(card));Events(timeout);
        }
        Check(timeout.State.Phase==PcPhase.TrainingTimeout&&timeout.State.KingKaiCardsUsed==10,"Original ten-card timeout and counter");
        Step(timeout,g=>g.CompleteKingKaiAttempt());
        Check(timeout.State.Phase==PcPhase.Field&&timeout.State.KingKaiStage==0&&timeout.State.Party[0].Experience==expBefore+32,"Timeout retains partial32XP and stage");
        // Use the actual map7 house/decoded NPC/healer, not a replacement heal.
        timeout.EnterRoom(21);timeout.State.X=128;timeout.State.Y=102;timeout.State.Facing=1;
        timeout.Talk();Check(timeout.State.Dialogue?.Script==40,"Actual King Kai house recovery conversation");
        while(timeout.State.Dialogue is not null)
        {if(timeout.State.Dialogue.WaitTicks>0)Step(timeout,g=>g.TickDialogue());else Step(timeout,g=>g.AdvanceDialogue());}
        Check(timeout.State.Party[0].Hp==timeout.State.Party[0].MaxHp&&timeout.State.KingKaiStage==0,"Free house recovery supports retry");
        timeout.ExitRoom();timeout.State.X=128;timeout.State.Y=95;timeout.State.Facing=1;Start(timeout);
        Check(scripts.Contains(0x11F),"Repeat training introduction");
        var defeat=Fixture(14,40,1);Start(defeat);defeat.State.Battle!.Enemies[0].Bp=1000000;defeat.State.Battle.Enemies[0].Attack=8;defeat.State.Battle.Enemies[0].Defense=8;defeat.State.Battle.Enemies[0].Style=0;
        Jump(defeat);Check(defeat.State.Phase==PcPhase.Defeat,"Training defeat fixture");Step(defeat,g=>g.CompleteKingKaiAttempt());Check(defeat.State.Party[0].Hp==6&&defeat.State.KingKaiStage==0,"Training defeat revives6HP without advancing stage");
        foreach(var full in new[]{false,true})
        {
            var game=Fixture();
            for(var stage=0;stage<3;stage++)
            {
                Start(game);Check(game.KingKaiCardLimit==new[]{10,6,3}[stage],"Stage-specific budget");
                var xp=game.State.Party[0].Experience;var expected=PcReferenceCombat.LevelUp(rom,game.State.Party[0].ToRecord(data),0,xp+750);
                for(var i=0;game.State.Phase==PcPhase.Battle&&i<10;i++)Jump(game);
                Check(game.State.Phase==PcPhase.Victory,"Gravity training victory");Step(game,g=>PcBattleDropChecks.FinishVictory(g));
                var goku=game.State.Party[0];Check(game.State.KingKaiStage==stage+1&&goku.Experience==xp+750&&goku.Level==expected.Level&&goku.Bp==expected.Bp&&goku.MaxHp==expected.MaxHp&&goku.MaxKi==expected.MaxKi,"Stage reward and source XP level progression");
            }
            Check(game.QuestFlag(0),"Third stage sets completed flag");
            Check(game.State.StoredParty.Where(p=>p.Curve is 1 or 2).Select(p=>p.Curve).Count()==2,"Other trained roster retained");
            if(full)for(var i=0;i<24;i++)game.State.Inventory.Add(new(0,data.Items.Single(d=>d.Id==0).Attributes));
            Step(game,g=>g.Talk());Pages(game);Check(game.State.Story?.Stage==PcStoryStage.KingKaiDuel&&game.State.Battle!.Encounter==27,"Stage3 enters Kai duel");
            for(var i=0;game.State.Phase==PcPhase.Battle&&i<20;i++)
            {game.State.Hand[0]=new(8,8,1);Step(game,g=>g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0)[0])]));Events(game);}
            Check(game.State.Phase==PcPhase.Victory,"Actual isolated Kai duel victory");Step(game,g=>PcBattleDropChecks.FinishVictory(g));
            Check(game.QuestFlag(3)&&game.State.Inventory.Count(i=>i.Id==5)==(full?0:1),"Duel completion/drop with full-inventory skip");
            Step(game,g=>g.Talk());Pages(game);Check(game.State.Party[0].Id==0x39&&game.State.Story?.Stage==PcStoryStage.EarthReturn&&game.State.Story.Scene?.Kind==PcEarlySceneKind.Caption&&game.State.Dialogue?.Script==119,"Original Kaio-Ken grant before departure scene");
            var saved=game.Save();Reject(game.CompleteVictory,"duplicate duel reward");Check(game.Save()==saved,"Duplicate duel rejection atomic");
        }
        return [$"Independent King Kai first/repeat/health-gate,Jump/used cards/refill,Stop/cancel,three training stages,timeout/defeat/retry and duel pass {savedFutures} canonical saved futures.",
            "Source10/6/3 limits,eight Kai beam variants,strict wrapped HP gate,750/32XP,level gains,free house recovery,duel drop/full-bag skip and Kaio-Ken grant are connected; actual player files untouched.",
            "Nested training Menu panels,full combat/cinematic/audio fidelity and complete campaign acceptance remain open."];
    }
}
