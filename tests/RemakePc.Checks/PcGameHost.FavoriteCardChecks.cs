using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyFavoriteCardTargets(PcContent content,string output,string? sourcePrompts=null)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh favorite-card evidence.");
        Directory.CreateDirectory(output);var checks=0;var forms=0;var pictures=0;var futures=0;var promptComparisons=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Gameplay(PcSession game)
        {
            var value=JsonNode.Parse(game.Save())!.AsObject();value.Remove("NativeEffectAudioHistory");return value.ToJsonString();
        }
        void PromptPicture(PcGameHost owner,string name,int script)
        {
            var frame=PcBattleUiRenderer.Render(owner.session,owner.OriginalBattleSelection());
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),frame);pictures++;
            if(sourcePrompts is null)return;
            var art=content.Data.BattleUi!;var had=art.MessageTiles.TryGetValue(script,out var previous);
            try
            {
                art.MessageTiles[script]=JsonSerializer.Deserialize<ushort[]>(File.ReadAllText(Path.Combine(sourcePrompts,$"prompt-{script}.tiles.json")))!;
                var reference=PcBattleUiRenderer.ComposeSourceMessage(owner.session,frame,script);
                Check(frame.SequenceEqual(reference),"The full prompt window/text exactly matches its independently projected original caption.");promptComparisons++;
            }
            finally {if(had)art.MessageTiles[script]=previous!;else art.MessageTiles.Remove(script);}
        }
        var matrix=PcSession.New(content,skipOpening:true);matrix.State.TestAssisted=true;matrix.BeginBattle(8);
        var fighter=matrix.State.Party[0];matrix.State.Party=[fighter];
        fighter.Curve=0;fighter.RosterIdentity=0;fighter.BodyFlags=0xC0;
        fighter.Hp=fighter.MaxHp=100;fighter.Ki=fighter.MaxKi=255;
        foreach(var actor in content.Data.Actors)
        {
            fighter.Id=actor.Id;fighter.BattleFavorite=null;
            if(!fighter.CanReceiveOrders||!matrix.SupportedSkills(actor.Id).Contains(0))continue;
            var favorite=fighter.ToRecord(content.Data).FavoriteCardStyle;
            if(favorite!=5)
            {
                matrix.State.Hand[0]=new(8,8,favorite);
                Check(matrix.BattleOrderTargets(0,0,0).SequenceEqual(new[]{PcSession.AllBattleTargets}),"Every selectable form's favorite card forces the whole formation.");forms++;
            }
            matrix.State.Hand[0]=new(8,8,7);
            Check(matrix.BattleOrderTargets(0,0,0).SequenceEqual(new[]{PcSession.AllBattleTargets}),"Z cards force the whole formation for every selectable form.");
            var normal=(byte)Enumerable.Range(0,5).First(style=>style!=favorite);
            matrix.State.Hand[0]=new(8,8,normal);
            Check(matrix.BattleOrderTargets(0,0,0).SequenceEqual(Enumerable.Range(0,4)),"Nonfavorite physical cards retain four individual targets.");
        }
        fighter.Id=1;fighter.BattleFavorite=3;matrix.State.Hand[0]=new(8,8,3);
        Check(matrix.BattleOrderTargets(0,0,0).SequenceEqual(new[]{-1}),"A battle-time favorite override is used instead of the base table.");
        matrix.State.Hand[0]=new(8,8,5);
        Check(matrix.BattleOrderTargets(0,0,1).SequenceEqual(Enumerable.Range(0,4)),"An ordinary Ki skill keeps its individual target selection.");
        fighter.BattleFavorite=null;fighter.Id=58;matrix.State.Hand[0]=new(8,8,5);
        Check(!matrix.BattleOrderTargets(0,0,6).Contains(-1),"Beginning Spirit Bomb retains its separate charging branch.");
        matrix.State.Battle!.SpiritBomb=new(){Owner=0,Charge=128};
        Check(!matrix.BattleOrderTargets(0,-1,PcSession.KeepSpiritBomb).Contains(-1)&&!matrix.BattleOrderTargets(0,-1,PcSession.ThrowSpiritBomb).Contains(-1),"Continuing/releasing Spirit Bomb retains its separate targeting branch.");

        var trainingChecks=0;
        for(var kind=0;kind<3;kind++)
        {
            var path=CreateTrainingMenuFixture(content,kind,output);
            var training=PcSession.LoadSave(content,File.ReadAllText(path));
            training.State.Hand[0]=new(2,8,training.State.Party[0].ToRecord(content.Data).FavoriteCardStyle);
            if(kind==0)training.ChooseKingKaiCommand(0);else if(kind==1)training.ChooseGravityCommand(0);else training.ChoosePiccoloTrainingCommand(0);
            Check(training.BattleOrderTargets(0,0,0).SequenceEqual(new[]{0}),"Each Jump exercise keeps its dedicated single-opponent card handler.");
            if(kind==0)training.CommitKingKaiCard(0);else if(kind==1)training.CommitGravityCard(0);else training.CommitPiccoloTrainingCard(0);
            Check(training.State.Battle!.UsedCards.Contains(0),"A favorite card still commits normally in each training exercise.");
            var saved=training.Save();Check(PcSession.Restore(content,saved).Save()==saved,"The committed training card preserves a canonical saved continuation.");futures++;trainingChecks++;
        }

        PcSession Ambush()
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.EnterRoom(4);
            for(var step=0;game.State.Phase==PcPhase.Field&&step<1000;step++)
                if(game.State.Dialogue is not null)game.AdvanceDialogue();else if(game.StoryNeedsTicks)game.TickStory();else throw new InvalidDataException("Ambush entry lost control.");
            Check(game.State.Battle?.Encounter==8,"The actual Popo story starts the four-enemy ambush.");
            foreach(var player in game.State.Party)player.Hp=player.MaxHp=60000;
            foreach(var enemy in game.State.Battle!.Enemies)enemy.Hp=enemy.MaxHp=60000;
            game.State.Hand[0]=new(8,8,game.State.Party[1].ToRecord(content.Data).FavoriteCardStyle);
            return game;
        }
        using var host=new PcGameHost(content,"");host.title=false;host.session=Ambush();host.ResetOrders();
        var game=host.session;var initial=Gameplay(game);
        void Input(OriginalBattleInput input)=>Check(host.UpdateOriginalBattlePlanning(input),"The actual public battle handler owns this input.");
        Input(new(Confirm:true));Input(new(Confirm:true));Input(new(Direction:1));Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Cards&&host.activePlayer==1,"Piccolo chooses his actual favorite card.");
        Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.AllTargets&&host.activePlayer==1&&host.orders.Count==0,"Piccolo's favorite card opens the all-enemy caption before queuing.");
        PromptPicture(host,"piccolo-favorite-prompt",8);
        Input(new(Fight:true,Items:true,Run:true,Direction:1));
        Check(host.originalBattleMode==PcBattleUiMode.AllTargets&&host.orders.Count==0&&Gameplay(game)==initial,"Idle/directional/fight/item/run shortcuts cannot bypass or spend the pending confirmation.");
        Input(new(Cancel:true));
        Check(host.originalBattleMode==PcBattleUiMode.Cards&&host.selectedCard==0&&Gameplay(game)==initial,"G cancels the group prompt to the unchanged chosen card.");
        Input(new(Confirm:true));Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Fighters&&host.activePlayer==0&&host.orders.SequenceEqual(new[]{new PcOrder(1,0,0,-1)}),"Confirming Piccolo's group prompt queues all enemies and returns to Goku, never an individual target cursor.");
        Check(Gameplay(game)==initial,"Queuing the favorite card spends no card,Ki,HP or RNG.");
        var planned=game.Save();File.WriteAllText(Path.Combine(output,"piccolo-planning.pcsave.json"),planned);
        var ki=game.State.Party[1].Ki;var unspent=game.State.Hand.Skip(1).ToArray();
        Input(new(){FinishSelection=true});
        Check(host.originalBattleMode==PcBattleUiMode.FightConfirmation && Gameplay(game)==initial,
            "Ending selection asks for confirmation before spending Piccolo's card.");
        Input(new(Confirm:true));
        var events=game.State.Battle!.Events;
        Check(events.Count(e=>!e.EnemyActor&&e.Actor==1&&e.Kind==PcBattleEventKind.GroupAttack)==1,"Piccolo produces one actual group attack.");
        Check(events.Where(e=>!e.EnemyActor&&e.Actor==1&&e.Kind==PcBattleEventKind.Damage).Select(e=>e.Target).SequenceEqual(new[]{0,1,2,3}),"Piccolo attacks each of the four Saibai once in physical formation order.");
        Check(!events.Any(e=>!e.EnemyActor&&e.Actor==1&&e.Kind==PcBattleEventKind.FollowUp)&&game.State.Hand.Count==5&&game.State.Hand.Take(4).SequenceEqual(unspent)&&game.State.Party[1].Ki==ki,"The group consumes/refills one card, retains the four unspent cards, spends no physical Ki and creates no extra follow-up.");
        var resolved=game.Save();var copy=PcSession.Restore(content,resolved);
        Check(copy.Save()==resolved,"The resolved favorite-card round is canonically saveable.");futures++;
        var ticks=0;
        while(game.State.Battle.EventCursor<events.Count)
        {
            if(++ticks>8000)throw new InvalidDataException("Favorite-card round did not finish its presentation.");
            if(!game.BattlePresentationActive)game.BeginBattlePresentation();
            if(ticks%120==0)
            {
                var frame=PcBattleUiRenderer.Render(game,host.OriginalBattleSelection());
                File.WriteAllBytes(Path.Combine(output,$"piccolo-{ticks:D5}.rgba"),frame);pictures++;
                var save=game.Save();var restored=PcSession.Restore(content,save);
                Check(restored.Save()==save,"Each sampled favorite-card presentation has a canonical saved future.");futures++;
            }
            if(game.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
            host.TickBattlePresentationFromInput();
        }
        Check(game.State.Phase==PcPhase.Battle,"The full favorite-card round returns to planning.");
        using var normalHost=new PcGameHost(content,"");normalHost.title=false;normalHost.session=Ambush();normalHost.ResetOrders();
        var normalGame=normalHost.session;var normalStyle=(byte)Enumerable.Range(0,5).First(style=>style!=normalGame.State.Party[1].ToRecord(content.Data).FavoriteCardStyle);
        normalGame.State.Hand[0]=new(8,8,normalStyle);
        normalHost.UpdateOriginalBattlePlanning(new(Confirm:true));normalHost.UpdateOriginalBattlePlanning(new(Confirm:true));normalHost.UpdateOriginalBattlePlanning(new(Direction:1));normalHost.UpdateOriginalBattlePlanning(new(Confirm:true));normalHost.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(normalHost.originalBattleMode==PcBattleUiMode.Targets&&normalHost.orders.Count==0,"Piccolo's nonfavorite card still opens the ordinary enemy chooser.");
        // The favorite marker is still required against one survivor, to retain
        // the original no-automatic-target-RNG branch and skip the cursor.
        foreach(var enemy in normalGame.State.Battle!.Enemies.Skip(1))enemy.Hp=0;
        normalGame.State.Hand[0]=new(8,8,normalGame.State.Party[1].ToRecord(content.Data).FavoriteCardStyle);
        normalHost.OpenOriginalTargets();
        Check(normalHost.originalBattleMode==PcBattleUiMode.AllTargets&&normalHost.orders.Count==0,"A favorite card also shows its prompt against one survivor of a larger formation.");
        normalHost.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(normalHost.orders.Single().Target==-1,"Confirming retains the group marker against one survivor.");
        normalHost.ResetOrders();normalHost.activePlayer=1;normalHost.selectedCard=0;
        normalGame.State.Hand[0]=new(8,8,5);normalGame.State.Party[1].Ki=normalGame.State.Party[1].MaxKi=255;
        var forcedFound=false;
        foreach(var form in content.Data.Actors)
        {
            normalGame.State.Party[1].Id=form.Id;
            var forced=normalGame.ManualSkills(1,0).Where(slot=>slot>=0&&!PcSession.IsSpiritContinuation(slot)&&
                PcAttackGroups.Forced(content.Data.ResolveAction(form.Id,slot,8).ActionId)).ToArray();
            if(forced.Length==0)continue;
            normalHost.selectedSkill=forced[0];normalHost.OpenOriginalTargets();forcedFound=true;break;
        }
        Check(forcedFound&&normalHost.originalBattleMode==PcBattleUiMode.Fighters&&normalHost.orders.Single().Target==-1,"Forced group Ki skills retain their source direct assignment instead of gaining a favorite-card prompt.");
        using var single=new PcGameHost(content,"");single.title=false;single.session=PcSession.New(content,skipOpening:true);
        single.session.State.TestAssisted=true;single.session.BeginBattle(content.Data.Encounters.First(e=>e.Slots.Count(id=>id.HasValue)==1).Id);single.ResetOrders();
        for(var step=0;step<4;step++)single.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(single.originalBattleMode==PcBattleUiMode.AllTargets&&single.orders.Count==0,"A one-enemy encounter retains the original Attack everyone caption and confirmation.");
        PromptPicture(single,"single-attack-everyone",48);
        single.UpdateOriginalBattlePlanning(new(Cancel:true));
        Check(single.originalBattleMode==PcBattleUiMode.Cards,"The one-enemy prompt also cancels to its card.");
        Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"No game window or sound device was opened.");
        return new{Passed=true,Checks=checks,FavoriteForms=forms,TrainingExercises=trainingChecks,ActualEnemyTargets=4,WholeRoundTicks=ticks,Pictures=pictures,SavedFutures=futures,OriginalPromptComparisons=promptComparisons,NoGameWindow=true,NoAudioDevice=true,AssistedFixtures=true};
    }
}
