using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcGravityPlanningChecks
{
    public static object Run(PcContent content,byte[] rom,string output)
    {
        Directory.CreateDirectory(output);var source=new OriginalEffectData(rom);
        var checks=0;var pictures=0;var futures=0;var compared=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        var selector=Convert.FromHexString("ADE7012910F004A906");
        for(var i=0;i<selector.Length;i++)Check(source.ReadByte(0x06EB6A+i)==selector[i],"Source planning flag10 selects profile6.");
        var art=content.Data.BattleUi!;var bg=art.PlanningBackgrounds!.Frames[6];
        var profile=new byte[256*239*4];
        for(var i=0;i<bg.Indices.Length;i++)
        {var rgb=bg.Palette[bg.Indices[i]];for(var c=0;c<3;c++){var n=rgb>>(c*5)&31;profile[i*4+c]=(byte)(n<<3|n>>2);}profile[i*4+3]=255;}
        foreach(var setting in Enumerable.Range(0,10))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;
            g.State.X=128;g.State.Y=139;g.State.Facing=1;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(content.Data,57,0,17)];g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];
            g.State.GokuShipField=new(){NamekOrder=[1]};g.State.PendingFieldScript=69;
            Check(g.ContinuePendingStory(),"Ship machine starts setup.");
            for(var i=0;i<3;i++)g.AdvanceDialogue();for(var i=0;i<97;i++)g.TickDialogue();g.AdvanceDialogue();
            for(var i=0;i<setting;i++)g.AdjustGravity(1);g.ConfirmGravity();for(var i=0;i<66;i++)g.TickStory();
            Check(g.InGravityTraining&&g.State.Battle!.Encounter==91+setting,"Selected setting starts real gravity training.");
            Check(g.CombatBackgroundIndex(0,true)==11,"Gravity combat keeps ship arena11.");
            var trainee=art.PlanningActors[57];var center=PcPlanningFormation.BodyPosition(art,57,0)!.Value;
            foreach(var command in new[]{0,1,2})
            {
                var mode=command==0?PcBattleUiMode.TrainingCommands:command==1?PcBattleUiMode.TrainingStop:PcBattleUiMode.TrainingMenu;
                if(command!=0)g.ChooseGravityCommand(command);
                var view=new PcBattleUiSelection(mode,0,0,0,0,0,[]);var saved=g.Save();var actual=PcBattleUiRenderer.Render(g,view);
                Check(g.Save()==saved,"Training menu rendering is read only.");
                if(command==0)
                {
                // Uncovered scene edges independently retain indexed source profile6.
                for(var y=80;y<168;y++)foreach(var x in new[]{0,8,232,240,248,255})
                {var p=(y*256+x)*4;Check(actual.AsSpan(p,4).SequenceEqual(profile.AsSpan(p,4)),"Ship training shows source gravity-room walls/floor.");compared++;}
                var actorPixels=0;
                for(var y=0;y<trainee.Height;y++)for(var x=0;x<trainee.Width;x++)
                {
                    var at=(y*trainee.Width+x)*4;var dx=center.X+x;var dy=center.Y+y;
                    if(trainee.Pixels[at+3]==0||dy<80||dy>=168)continue;
                    Check(actual.AsSpan((dy*256+dx)*4,4).SequenceEqual(trainee.Pixels.AsSpan(at,4)),"Real Goku planning sprite is visible at source center position.");actorPixels++;
                }
                Check(actorPixels>100,"Goku owns visible nontransparent pixels.");
                }
                var label=$"gravity-{setting+1}-{mode}";File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);
                File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);pictures++;
                var restored=PcSession.Restore(content,saved);Check(PcBattleUiRenderer.Render(restored,view).SequenceEqual(actual),"Saved gravity planning picture matches.");
                if(command!=0){g.BackFromGravityMenu();restored.BackFromGravityMenu();Check(g.Save()==restored.Save(),"Saved gravity menu return matches.");}
                futures++;
            }
            g.ChooseGravityCommand(0);Check(g.State.Story!.Gravity!.Menu==PcKingKaiMenu.Cards,"Jump opens card selection.");
            var cards=new PcBattleUiSelection(PcBattleUiMode.Cards,0,0,0,0,0,[]);
            File.WriteAllBytes(Path.Combine(output,$"gravity-{setting+1}-cards.rgba"),PcBattleUiRenderer.Render(g,cards));pictures++;
            g.BackFromGravityMenu();g.ChooseGravityCommand(1);g.ConfirmGravityStop(true);
            for(var i=0;i<44;i++)g.TickStory();Check(g.State.Story is null&&g.State.Battle is null&&g.State.RoomDoor==158,"Stop returns to the ship.");
        }
        return new{Passed=true,Checks=checks,Settings=10,Pictures=pictures,SavedFutures=futures,
            SourceBackgroundPixels=compared,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true};
    }
}
