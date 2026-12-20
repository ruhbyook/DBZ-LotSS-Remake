using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyTrainingRefill(PcContent content,string output)
    {
        Directory.CreateDirectory(output);var checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var fixture=CreateTrainingMenuFixture(content,1,output);
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        var g=host.session=PcSession.Restore(content,File.ReadAllText(fixture));
        g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=100;
        var enemy=g.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=0;
        PcCard[]? expectedHand=null;ushort expectedAttack=0,expectedDefense=0;string? pending=null;PcCard[]? spentHand=null;ushort attackBefore=0,defenseBefore=0;
        for(var round=0;round<5;round++)
        {
            g.ChooseGravityCommand(0);var card=Enumerable.Range(0,5).First(i=>!g.State.Battle!.UsedCards.Contains(i));g.CommitGravityCard(card);
            var b=g.State.Battle!;Check(g.State.Phase==PcPhase.Battle&&b.EventCursor<b.Events.Count,"Assisted gravity Jump stays active and has actual playback events.");
            while(b.EventCursor+1<b.Events.Count)g.AdvanceEvent();
            if(round==4)
            {
                pending=g.Save();spentHand=g.State.Hand.ToArray();attackBefore=g.State.AttackRandom;defenseBefore=g.State.DefenseRandom;
                Check(b.UsedCards.Count==5&&PcSession.Restore(content,pending).State.Battle!.UsedCards.Count==5,"The fifth card remains spent until its final playback event finishes, including after reload.");
                var old=PcSession.Restore(content,pending);old.State.Battle!.EventCursor=old.State.Battle.Events.Count;old.ChooseGravityCommand(0);
                expectedHand=old.State.Hand.ToArray();expectedAttack=old.State.AttackRandom;expectedDefense=old.State.DefenseRandom;
                File.WriteAllText(Path.Combine(output,"fifth-jump-pending.json"),pending);
            }
            g.AdvanceEvent();
            Check(b.UsedCards.Count==(round==4?0:round+1),"Only the exhausted hand refills on the completed Jump/menu boundary.");
        }
        Check(g.State.Story!.Gravity!.Menu==PcKingKaiMenu.Commands&&g.State.Battle!.UsedCards.Count==0,"The Jump/Stop/Menu screen has all five cards before another input.");
        Check(g.State.Hand.SequenceEqual(expectedHand!)&&g.State.AttackRandom==expectedAttack&&g.State.DefenseRandom==expectedDefense,"Moving the refill preserves the original generated cards and random draws.");
        var ready=g.Save();Check(PcSession.Restore(content,ready).Save()==ready,"Refilled command state saves canonically.");
        var beforeRender=g.Save();var picture=PcBattleUiRenderer.Render(g,host.OriginalBattleSelection());Check(g.Save()==beforeRender,"Rendering the ready hand draws no new cards.");
        File.WriteAllBytes(Path.Combine(output,"refilled-commands.rgba"),picture);File.WriteAllText(Path.Combine(output,"refilled-commands.json"),ready);
        host.UpdateGravityMenu(new(Confirm:true));Check(g.State.Story.Gravity.Menu==PcKingKaiMenu.Cards&&g.State.Hand.SequenceEqual(expectedHand!)&&g.State.AttackRandom==expectedAttack&&g.State.DefenseRandom==expectedDefense,"Actual host Jump opens the already-refilled hand without another draw.");
        host.UpdateGravityMenu(new(Cancel:true));Check(g.State.Story.Gravity.Menu==PcKingKaiMenu.Commands,"Cancel returns to the populated command menu.");
        var legacy=JsonSerializer.Deserialize<PcSave>(ready)!;legacy.Hand=spentHand!.ToList();legacy.Battle!.UsedCards=[0,1,2,3,4];legacy.AttackRandom=attackBefore;legacy.DefenseRandom=defenseBefore;
        var oldJson=JsonSerializer.Serialize(legacy);File.WriteAllText(Path.Combine(output,"legacy-empty-menu.json"),oldJson);
        var migrated=PcSession.Restore(content,oldJson);Check(migrated.Save()==ready,"Older exhausted-menu saves recover the same hand once on load.");
        Check(PcSession.Restore(content,migrated.Save()).Save()==ready,"Repeated reload never draws a second replacement hand.");
        return new{Passed=true,Checks=checks,ActualJumpCycles=5,RefillBeforeJumpInput=true,NoPrematurePlaybackRefill=true,OriginalCardsAndRandomDrawsRetained=true,LegacyEmptyMenuRepaired=true,PlayerFilesChanged=false,AssistedTrainingFixture=true};
    }
}
