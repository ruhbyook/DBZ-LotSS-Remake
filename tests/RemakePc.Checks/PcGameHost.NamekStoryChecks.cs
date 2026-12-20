using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyNamekStory(PcContent content,string thirdCheckpoint,string output,string? audioPath=null)
    {
        Directory.CreateDirectory(output);var saves=0;var pictures=0;var zarbonFrames=0;var dendeFrames=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        void Save(PcSession g,string tag,bool image=false)
        {
            var json=g.Save();var copy=PcSession.Restore(content,json);Check(copy.Save()==json,"Noncanonical Namek stage: "+tag);saves++;
            File.WriteAllText(Path.Combine(output,tag+".json"),json);
            if(image){var pixels=PcTransformationRenderer.Render(g);Check(pixels.SequenceEqual(PcTransformationRenderer.Render(copy)),"Reload changed Namek scene pixels.");File.WriteAllBytes(Path.Combine(output,tag+".rgba"),pixels);pictures++;}
        }
        void Dialogue(PcSession g){var script=g.State.Dialogue?.Script;for(var i=0;g.State.Dialogue is not null&&g.State.Dialogue.Script==script&&i<100;i++)g.AdvanceDialogue();Check(g.State.Dialogue is null||g.State.Dialogue.Script!=script,"Namek dialogue failed to finish.");}
        void Win(PcSession g)
        {
            for(var round=0;g.State.Phase==PcPhase.Battle&&round<16;round++)
            {
                g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();
                var actor=g.PlanningPlayers.First(i=>g.State.Party[i].Id!=97);
                g.CommitRound([new(actor,0,0,g.BattleOrderTargets(actor,0,0).First())]);
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            }
            Check(g.State.Phase==PcPhase.Victory,"Assisted Namek fight failed to win.");g.CompleteVictory();while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();
        }
        var z=PcSession.New(content,skipOpening:true);z.State.TestAssisted=true;z.State.Map=11;z.State.X=856;z.State.Y=984;z.State.WorldPlayerGroup=1;
        z.State.Party=[PcFighter.Create(content.Data,9,1,25)];var gohan=z.State.Party[0];gohan.Hp=gohan.MaxHp=60000;gohan.Bp=2000000;
        gohan.Experience=content.Data.Curves.Single(c=>c.Id==1).Levels.Single(l=>l.Level==26).Experience-1;
        z.State.StoredParty=[PcFighter.Create(content.Data,57,0,25)];z.State.StoryFlags.Add("quest:2");z.State.PendingFieldScript=46;z.ContinuePendingStory();
        for(var i=0;z.State.Dialogue is null&&i<500;i++)z.TickStory();Check(z.State.Dialogue?.Script==235,"Zarbon arrival lost Vegeta introduction.");Dialogue(z);
        Check(z.State.Story!.Zarbon!.Phase==PcZarbonPhase.FirstIntroduction&&z.State.Dialogue?.Script==236&&z.State.Party.Any(p=>p.Curve==7),"Missing original locked Zarbon/Vegeta opening dialogue.");Save(z,"zarbon-introduction");Dialogue(z);
        var xp=z.State.Party[0].Experience;Win(z);Check(z.State.Dialogue?.Script==65536+314,"Zarbon skipped original transformation threat13A.");Save(z,"zarbon-threat");Dialogue(z);
        Check(z.State.Dialogue?.Script==65536+61&&z.State.Dialogue.SourceValue==30,"Zarbon skipped original transformation announcement3D.");Save(z,"zarbon-announcement");Dialogue(z);
        var zarbonMotion=content.Data.BattleArtwork!.Skills!.Clips[z.ActiveTransformation!.Clip].Motion;
        var audio=audioPath is null?null:new PcAudioBank(audioPath,deferSamples:true);
        var zarbonAudio=z.State.NativeEffectAudioHistory?.Runs.LastOrDefault();
        Check(zarbonAudio is not null&&zarbonAudio.EmitParts&&zarbonAudio.MovieFrames==zarbonMotion.Frames.Length&&zarbonAudio.Cues.SequenceEqual(zarbonMotion.Cues),"Zarbon lost its source native audio schedule.");
        Check(audio is null||zarbonAudio.Definitions.SelectMany(d=>d.Parts).All(p=>audio.Contains(p.Cue)),"Retained bank lacks a Zarbon PCM component.");
        Check(zarbonMotion.Cues.All(c=>c.Command==0||zarbonAudio.Definitions.Any(d=>d.Command==c.Command)),"Missing Zarbon sound command definition.");
        var earned=z.State.Party[0].Experience;Check(earned==xp+content.Data.Actor(30).Experience,"Zarbon first reward incorrect.");
        while(z.TransformationActive&&zarbonFrames<1800){if(zarbonFrames%20==0)Save(z,"zarbon-"+zarbonFrames,true);z.TickMotionAudioRelease();z.TickStory();zarbonFrames++;}
        Check(z.State.Story!.Zarbon!.Phase==PcZarbonPhase.SecondBattle&&z.State.Battle is{Encounter:57}&&z.State.Battle.Enemies[0].Id==31&&z.State.Party[0].Experience==earned,"Zarbon transformation failed to enter second form without extra rewards.");Save(z,"zarbon-second-battle");Win(z);Check(z.State.Dialogue?.Script==237,"Zarbon victory lost its original aftermath.");Save(z,"zarbon-aftermath");
        var f=PcSession.Restore(content,File.ReadAllText(thirdCheckpoint));f.State.TestAssisted=true;f.State.Party.RemoveAll(p=>p.Id==97);
        var healer=PcFighter.Create(content.Data,97,11,3);f.State.Party.Add(healer);
        foreach(var p in f.State.Party.Where(p=>p.Id!=97)){p.Hp=p.MaxHp=60000;p.Bp=2000000;}
        Dialogue(f);Check(f.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ThirdBattle,"Third-form fixture did not enter its original battle.");
        f.State.Battle!.Enemies[0].Hp=51;f.State.Battle.Enemies[0].Attack=1;f.State.Battle.Enemies[0].Status=255;
        Win(f);Check(f.State.Dialogue?.Script==65536+257,"Third Freeza omitted source transformation threat101.");Save(f,"freeza-threat");Dialogue(f);
        Check(f.State.Dialogue?.Script==65536+61&&f.State.Dialogue.SourceValue==55,"Third Freeza omitted source transformation announcement.");Save(f,"freeza-announcement");Dialogue(f);
        var transform=0;while(f.ActiveTransformation is not null&&transform<1800){f.TickStory();transform++;}
        Check(f.DendeDeathActive&&f.State.Party.Single(p=>p.Id==97).Hp>0,"Ready level3 Dende did not enter his source death scene.");Save(f,"dende-pending",true);
        while(f.DendeDeathActive&&dendeFrames<2400){if(dendeFrames%20==0)Save(f,"dende-"+dendeFrames,true);if(f.DendeDeathNeedsConfirmation)f.ConfirmDendeDeath();f.TickMotionAudioRelease();f.TickStory();dendeFrames++;}
        Check(!f.DendeDeathActive&&f.State.Party.Single(p=>p.Id==97) is{Hp:0,BodyFlags:128}&&f.State.Battle is{Encounter:110,Round:2},"Dende did not die before the original actor104 waiting fight.");Save(f,"dende-finished");
        for(var round=0;round<3;round++)
        {
            foreach(var p in f.State.Party.Where(p=>p.Id!=97)){p.Hp=p.MaxHp=60000;p.Bp=100;p.Status=255;}
            var opponent=f.State.Battle!.Enemies[0];opponent.Hp=opponent.MaxHp=60000;opponent.Bp=100;opponent.Attack=1;opponent.Status=255;
            f.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();var player=f.PlanningPlayers.First();
            f.CommitRound([new(player,0,0,f.BattleOrderTargets(player,0,0).First())]);while(f.State.Battle is{} b&&b.EventCursor<b.Events.Count)f.AdvanceEvent();
        }
        Check(f.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ArrivalCaption&&f.State.Story.ThirdFrieza.ReadyOrder.All(i=>i!=11)&&f.State.StoredParty.Single(p=>p.Id==97).Hp==0,"Goku arrival revived Dende or retained him in the ready party.");Save(f,"goku-arrival");
        return new{Passed=true,ZarbonOpening=true,ZarbonTransformationFrames=zarbonFrames,ZarbonRewardsOnce=true,ZarbonAudioAvailable=audio is not null,ThirdTransformationThreat=true,DendeDeathFrames=dendeFrames,DendeHp=0,DendeExcludedFromGokuParty=true,Saves=saves,Pictures=pictures,AssistedSetup=true,NoPlayerSaveWrites=true};
    }
}
