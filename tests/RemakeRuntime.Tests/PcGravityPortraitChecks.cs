using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcGravityPortraitChecks
{
    public static object Run(PcContent content,byte[] rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(rom);
        var checks=0;var pictures=0;var futures=0;var pixels=0;var sides=new HashSet<bool>();
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        // 1D:85AE: source right UI resource override, not a change to the fighter byte.
        var branch=Convert.FromHexString("ADD601100BADE7012902D004A996");
        for(var i=0;i<branch.Length;i++)Check(source.ReadByte(0x1D85AE+i)==branch[i],"Original travel portrait branch is pinned.");
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        foreach(var setting in Enumerable.Range(0,10))
        {
            var expected=Original(setting+86);var visible=0;
            for(var i=3;i<expected.Length;i+=4)if(expected[i]!=0)visible++;
            Check(visible>400,"Original spaceship portrait contains visible source pixels.");
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;
            g.State.X=128;g.State.Y=139;g.State.Facing=1;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(content.Data,57,0,17)];g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=100;
            g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1]};g.State.PendingFieldScript=69;
            Check(g.ContinuePendingStory(),"Public ship-machine setup starts.");
            for(var i=0;i<3;i++)g.AdvanceDialogue();for(var i=0;i<97;i++)g.TickDialogue();g.AdvanceDialogue();
            for(var i=0;i<setting;i++)g.AdjustGravity(1);g.ConfirmGravity();for(var i=0;i<66;i++)g.TickStory();
            Check(g.InGravityTraining&&g.State.Battle!.Enemies[0].Id==86+setting,"Each setting keeps its real exercise identity.");
            g.ChooseGravityCommand(0);g.CommitGravityCard(0);var b=g.State.Battle!;var count=0;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;
                if(b.SkillVisuals?.TryGetValue(index,out var visual)!=true||visual.Flags!=16){g.AdvanceEvent();continue;}
                g.BeginBattlePresentation();PcTrainingHandChecks.FinishCaption(g);var clock=b.Presentation!;
                sides.Add(b.Events[index].EnemyActor);count++;
                Check(clock.PlayerIdentity==57&&clock.EnemyIdentity==86+setting,"UI resource leaves the source movie identities intact.");
                var saved=g.Save();var actual=PcBattleUiRenderer.Render(g,view);Check(g.Save()==saved,"HUD rendering does not mutate training.");
                for(var at=0;at<expected.Length;at+=4)if(expected[at+3]!=0)
                {Check(actual.AsSpan(at,4).SequenceEqual(expected.AsSpan(at,4)),"Complete spaceship portrait matches source OAM/palette pixels.");pixels++;}
                var label=$"gravity-{setting+1}-event-{index}";
                File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);pictures++;
                var copy=PcSession.Restore(content,saved);Check(PcBattleUiRenderer.Render(copy,view).SequenceEqual(actual),"Saved movie retains the complete spaceship portrait.");
                copy.TickBattlePresentation();g.TickBattlePresentation();Check(copy.Save()==g.Save(),"Saved portrait movie future remains identical.");futures++;
                for(var frame=1;frame<clock.Frames;frame++)g.TickBattlePresentation();
                PcTrainingHandChecks.FinishCaption(g);Check(b.EventCursor==index+1,"Portrait does not change movie completion.");
            }
            Check(count==2,"Both public Jump presentations are checked at each gravity setting.");
            g.ChooseGravityCommand(1);g.ConfirmGravityStop(true);for(var i=0;i<44;i++)g.TickStory();
            Check(g.State.Battle is null&&g.State.RoomDoor==158,"Public Stop returns to ship after the corrected HUD.");
        }
        Check(sides.Count==2,"Both attacking sides keep the spaceship portrait.");
        return new{Passed=true,Checks=checks,Settings=10,Pictures=pictures,SavedFutures=futures,SourcePortraitPixels=pixels,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true};

        byte[] Original(int opponent)
        {
            var portrait=PcGravityTrainingReference.Portrait(source,opponent);
            Check(portrait==(0x96,opponent),"Source refresh uses resource96 while retaining the exercise actor.");
            return PcGravityTrainingReference.PortraitRaster(source,opponent);
        }
    }
}
