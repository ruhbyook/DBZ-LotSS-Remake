using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCardHand(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh card-hand evidence.");
        Directory.CreateDirectory(output);var checks=0;var rows=0;var cursors=0;var pictures=0;var fighterCursors=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Gameplay(PcSession game)
        {
            var node=JsonNode.Parse(game.Save())!.AsObject();node.Remove("NativeEffectAudioHistory");return node.ToJsonString();
        }
        var expected=new PcCard[]{new(5,5,1),new(4,2,3),new(8,4,5),new(7,7,6),new(8,8,0)};
        foreach(var skip in new[]{false,true})
        {
            var cold=PcSession.New(content,skipOpening:skip);
            Check(cold.State.Hand.SequenceEqual(expected),"Cold New Game retains the original 01:C236 hand.");
            Check(cold.State.AttackRandom==0x7F27&&cold.State.DefenseRandom==0x33DD,"Cold hand retains both original post-draw random words.");
            var saved=cold.Save();Check(PcSession.Restore(content,saved).Save()==saved,"Cold hand saves canonically without redrawing.");
        }
        var custom=PcSession.New(content,0x1234,skipOpening:true);
        Check(custom.State.Hand.SequenceEqual(new PcCard[]{new(6,1,5),new(5,5,6),new(6,2,0),new(4,4,2),new(5,7,4)})&&custom.State.AttackRandom==0x0E0B&&custom.State.DefenseRandom==0x3B7C,"Explicit nonzero fixture seeds retain their earlier hand and random streams.");
        var old=custom.Save();Check(PcSession.Restore(content,old).Save()==old,"Existing noncanonical-start hands remain untouched on restore.");
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(8);
        Check(game.State.Hand.SequenceEqual(expected),"Battle entry does not replace the opening hand.");
        var before=game.Save();var oracle=PcSession.Restore(content,before);
        bool Same(byte[] a,byte[] b,int y,int height)
        {
            for(var row=y;row<y+height;row++)
                if(!a.AsSpan((row*256+80)*4,176*4).SequenceEqual(b.AsSpan((row*256+80)*4,176*4)))return false;
            return true;
        }
        // Independent read-only oracle: physically remove assigned cards from a
        // clone and render its natural consecutive slots, without any orders.
        for(var mask=1;mask<31;mask++)
        {
            var remaining=Enumerable.Range(0,5).Where(i=>(mask&(1<<i))==0).ToArray();
            var draft=Enumerable.Range(0,5).Where(i=>(mask&(1<<i))!=0).Select(i=>new PcOrder(0,i,0,0)).ToArray();
            oracle.State.Hand=remaining.Select(i=>expected[i]).ToList();
            var actual=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Commands,0,0,0,0,0,draft));
            var reference=PcBattleUiRenderer.Render(oracle,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            Check(Same(actual,reference,184,55),$"Remaining cards close every gap for assigned mask {mask}.");rows++;
            for(var slot=0;slot<remaining.Length;slot++)
            {
                actual=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Cards,0,0,remaining[slot],0,0,draft));
                reference=PcBattleUiRenderer.Render(oracle,new(PcBattleUiMode.Cards,0,0,slot,0,0,[]));
                Check(Same(actual,reference,176,63),$"Cursor follows compact slot {slot} for assigned mask {mask}.");cursors++;
            }
            if(mask is 1 or 2 or 10 or 15)
            {File.WriteAllBytes(Path.Combine(output,$"row-{mask:D2}.rgba"),actual);pictures++;}
        }
        Check(game.Save()==before,"Rendering all hand combinations changes no cards, resources or random state.");
        using var host=new PcGameHost(content,"");host.title=false;host.session=game;host.ResetOrders();
        var gameplay=Gameplay(game);
        void FighterCursor(string name)
        {
            var offset=game.State.FrameCounterOffset;
            try
            {
                foreach(var blink in new[]{0,8})
                {
                    game.State.FrameCounterOffset=unchecked((ushort)((offset??0)+blink));
                    var selection=host.OriginalBattleSelection();
                    var cards=PcBattleUiRenderer.Render(game,selection);
                    var fighters=PcBattleUiRenderer.Render(game,selection with{Mode=PcBattleUiMode.Fighters});
                    var same=true;
                    for(var row=0;row<80;row++)
                        same&=cards.AsSpan(row*256*4,(selection.Mode==PcBattleUiMode.Targets?76:256)*4)
                            .SequenceEqual(fighters.AsSpan(row*256*4,(selection.Mode==PcBattleUiMode.Targets?76:256)*4));
                    Check(same,"Every child chooser retains the active fighter arrow at both cursor phases.");fighterCursors++;
                    if(selection.Mode==PcBattleUiMode.Targets)
                    {
                        var overview=PcBattleUiRenderer.Render(game,selection with{Mode=PcBattleUiMode.Commands});
                        for(var row=0;row<80;row++)
                            Check(cards.AsSpan((row*256+76)*4,180*4).SequenceEqual(overview.AsSpan((row*256+76)*4,180*4)),"Enemy targeting retains the original party overview rather than the selected portrait panel.");
                    }
                    File.WriteAllBytes(Path.Combine(output,$"{name}-fighter-{blink}.rgba"),cards);pictures++;
                }
            }
            finally {game.State.FrameCounterOffset=offset;}
            Check(Gameplay(game)==gameplay,"Drawing the retained fighter/card cursors spends no resources or random state.");
        }
        void Input(OriginalBattleInput input)=>Check(host.UpdateOriginalBattlePlanning(input),"Actual battle handler owns the card input.");
        Input(new(Confirm:true));Input(new(Confirm:true));Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Cards&&host.selectedCard==0,"Goku starts at the first opening card.");
        FighterCursor("goku");
        Input(new(Direction:1));Input(new(Direction:1));Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Skills,"The opening Ki card opens Goku's actual skill chooser.");
        FighterCursor("goku-skills");
        Input(new(Cancel:true));Input(new(Direction:-1));Input(new(Direction:-1));
        Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.AllTargets&&host.orders.Count==0,"The opening favorite card waits at its all-target prompt.");
        FighterCursor("goku-favorite-prompt");
        Input(new(Confirm:true));
        Check(host.orders.SequenceEqual(new[]{new PcOrder(0,0,0,-1)})&&host.activePlayer==1,"The first favorite card queues Goku against all enemies.");
        Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Cards&&host.selectedCard==1,"Piccolo selects logical card1 in compact slot0.");
        FighterCursor("piccolo");
        Input(new(Direction:1));Check(host.selectedCard==2,"Navigation visits the next free logical card.");
        FighterCursor("piccolo-next-card");
        Input(new(Cancel:true));Input(new(Direction:-1));Input(new(Confirm:true));
        Check(host.activePlayer==0&&host.orders.Count==0&&host.selectedCard==0,"Reassigning Goku returns his exact card and full hand.");
        Check(Gameplay(game)==gameplay,"Selection, cancellation and reassignment spend no resources or random values.");
        Input(new(Confirm:true));Input(new(Confirm:true));Input(new(Confirm:true));Input(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Targets&&host.selectedCard==1&&host.selectedTarget==2,"Piccolo starts at the top displayed enemy on the second nonfavorite card.");
        FighterCursor("piccolo-targets");
        Input(new(Cancel:true));
        FighterCursor("piccolo-target-cancel");
        Input(new(Confirm:true));
        FighterCursor("piccolo-target-reopen");
        var direct=PcSession.Restore(content,game.Save());direct.CommitRound([new(0,0,0,-1),new(1,1,0,2)]);
        Input(new(Confirm:true));
        Check(Gameplay(game)==Gameplay(direct),"The compact host row commits exactly the intended original cards and targets.");
        Check(game.State.Hand.Count==5&&game.State.Hand.Take(3).SequenceEqual(expected.Skip(2)),"Atomic commit retains unspent order and refills only two consumed cards.");
        var committed=game.Save();Check(PcSession.Restore(content,committed).Save()==committed,"The committed compact hand saves canonically.");
        File.WriteAllText(Path.Combine(output,"committed.pcsave.json"),committed);
        Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"No game window or sound device was opened.");
        return new{Passed=true,Checks=checks,OriginalStartingHand=expected,PostDrawAttackRandom=0x7F27,PostDrawDefenseRandom=0x33DD,CompactedRows=rows,CursorPositions=cursors,FighterCursorChecks=fighterCursors,Pictures=pictures,ActualHostCommit=true,ExistingSavesPreserved=true,NoGameWindow=true,NoAudioDevice=true,AssistedFixtures=true};
    }
}
