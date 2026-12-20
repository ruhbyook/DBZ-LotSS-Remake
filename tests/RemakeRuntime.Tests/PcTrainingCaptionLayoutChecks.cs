using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcTrainingCaptionLayoutChecks
{
    public static object Run(PcContent content,string output,bool requireFit)
    {
        Directory.CreateDirectory(output);var checks=0;var pictures=0;var futures=0;var overflows=0;var rows=new List<object>();var previousPositions=new Dictionary<PcSession,int[]>();var retainedArenaPixels=0;var preservedGlyphs=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var paths=new[]{"generated/training-menu15132/king-kai-prepared-commands.pcsave.json","generated/qa-piccolo-introduction-20261205/pictures-v3/stage-0-commands.pcsave.json","generated/training-menu15132/gravity-prepared-commands.pcsave.json"};
        var begin=typeof(PcSession).GetMethod("BeginTrainingCaption",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var display=typeof(PcSession).GetMethod("TrainingCaptionDisplayMemory",BindingFlags.Instance|BindingFlags.NonPublic);
        var glyphs=content.Data.BattleUi!.Glyphs.GroupBy(p=>p.Value).ToDictionary(g=>g.Key,g=>g.First().Key);
        bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
        foreach(var path in paths)
        {
            var baseSave=File.ReadAllText(path);
            var variants=(from enemy in new[]{false,true} from entry in new[]{-1,0,1,2,4,5} where entry!=5||enemy select(enemy,entry,speed:0)).ToList();
            if(path.Contains("piccolo-introduction",StringComparison.Ordinal))variants.AddRange([(false,-1,1),(false,-1,4)]);
            foreach(var (enemy,entry,speed) in variants)
            {
                var g=PcSession.Restore(content,baseSave);g.State.TestAssisted=true;var b=g.State.Battle!;var id=g.State.Party[0].Id;var target=b.Enemies[0].Id;var flags=g.InGravityTraining?16:2;var effect=enemy?0x71:0x70;var rank=Math.Max(0,entry==5?4:entry);var result=entry<1?0:Math.Min(4,rank+1);
                var e=new PcBattleEvent(0,enemy,0,0,entry>=2?5:0,result==0,entry==5);b.Events.Clear();b.Events.Add(e);b.EventCursor=0;b.NativeSkills=null;b.PhysicalVisuals=null;b.Hud=null;b.NativeGraphicsResidency=null;
                if(entry==5){g.State.Party[0].Hp=0;g.State.Phase=PcPhase.Defeat;}
                b.SkillVisuals=new(){[0]=new(0,result,flags,false,id,target){Scene=PcJumpTrainingContext.Scene,Context=effect,TrainingRank=(byte)rank}};
                var clip=content.Data.BattleArtwork!.Skills!.Find(enemy?target:id,0,enemy,false,flags,result,effect,PcJumpTrainingContext.Scene,enemy?id:target)??throw new InvalidDataException("Missing training layout clip.");
                var p=new PcBattlePresentation{Event=0,SkillClip=clip,Frames=content.Data.BattleArtwork.Skills.Clips[clip].Motion.Frames.Length,PlayerIdentity=id,EnemyIdentity=target,EnemyAttacks=enemy};p.Frame=entry<0?0:p.Frames-1;b.Presentation=p;
                Check((bool)begin.Invoke(g,[b,p,entry>=0])!,"Original training caption starts.");
                if(speed>0){p.TrainingCaption!.Memory[0x1D0]=(byte)speed;p.TrainingCaption.Memory[0x1D1]=(byte)speed;}
                var label=$"actor-{id}-side-{enemy}-entry-{entry}"+(speed>0?$"-speed-{speed}":"");var sample=0;
                for(var tick=0;p.TrainingCaption is not null;tick++)
                {
                    Check(tick<1000,"Training text reaches its original input gate.");
                    if(tick is 0 or 8 or 24 or 80 or 120 || (p.TrainingCaption!.Memory[0x71B]&7) is 2 or 3)Capture(g,label+"-"+sample++);
                    if((p.TrainingCaption!.Memory[0x71B]&7) is 2 or 3)break;
                    g.TickBattlePresentation();
                }
                Check(p.TrainingCaption is not null,"Each training page remains at its native text completion boundary.");
                var m=new EffectVmMemory(p.TrainingCaption!.Memory);var shown=display is null?m:(EffectVmMemory)display.Invoke(g,null)!;var first=m.ReadWord(0x721)/2/32;var text=new List<string>();var bad=0;
                for(var row=first;row<30;row+=2)
                {
                    var cells=Enumerable.Range(row*32,32).Where(i=>Letter(shown.ReadWord(0x3000+i*2))).ToArray();if(cells.Length==0)continue;
                    text.Add(string.Concat(Enumerable.Range(cells[0],cells[^1]-cells[0]+1).Select(i=>glyphs.GetValueOrDefault(shown.ReadWord(0x3000+i*2)&1023," "))));bad+=cells.Count(i=>i%32<7||i%32>=25);
                }
                if(bad>0)overflows++;rows.Add(new{Actor=id,Enemy=enemy,Entry=entry,Pacing=speed,Script=p.TrainingCaption.Script,FirstColumn=m.ReadWord(0x721)/2%32,Lines=text,OverflowGlyphs=bad});
                if(requireFit)Check(bad==0,"Training caption glyphs remain inside the native window.");
            }
        }
        return new{Passed=true,Checks=checks,Cases=rows,Pictures=pictures,SavedFutures=futures,PreservedGlyphs=preservedGlyphs,RetainedArenaPixels=retainedArenaPixels,OverflowCases=overflows,RequireFit=requireFit,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false};
        void Capture(PcSession g,string label)
        {
            var saved=g.Save();var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));Check(g.Save()==saved,"Training caption rendering is read only.");
            if(requireFit)
            {
                var raw=new EffectVmMemory(g.State.Battle!.Presentation!.TrainingCaption!.Memory);var shown=(EffectVmMemory)display!.Invoke(g,null)!;var first=raw.ReadWord(0x721)/2/32;
                var cells=Enumerable.Range(0,30*32).Where(i=>i/32>=first&&((i/32-first)&1)==0).ToArray();
                var originalLetters=cells.Where(i=>Letter(raw.ReadWord(0x3000+i*2))).Select(i=>raw.ReadWord(0x3000+i*2)).ToArray();
                var positions=cells.Where(i=>Letter(shown.ReadWord(0x3000+i*2))).ToArray();var actualLetters=positions.Select(i=>shown.ReadWord(0x3000+i*2)).ToArray();
                Check(actualLetters.SequenceEqual(originalLetters),"Wrapping retains every revealed glyph in its original order.");preservedGlyphs+=actualLetters.Length;
                if(previousPositions.TryGetValue(g,out var earlier))Check(positions.Take(earlier.Length).SequenceEqual(earlier),"Revealed words keep their positions as further letters appear.");previousPositions[g]=positions;
                var old=Path.Combine("generated/qa-training-caption-wrap-20261205/baseline-v2",label+".rgba");
                if(File.Exists(old)){var prior=File.ReadAllBytes(old);Check(picture.AsSpan(0,167*256*4).SequenceEqual(prior.AsSpan(0,167*256*4)),"Wrapping leaves the entire training arena unchanged.");retainedArenaPixels+=167*256;}
            }

            File.WriteAllBytes(Path.Combine(output,label+".rgba"),picture);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);pictures++;
            if(!requireFit)return;var copy=PcSession.Restore(content,saved);Check(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(picture),"Partly revealed caption reloads exact pixels.");
            var sibling=PcSession.Restore(content,saved);sibling.TickBattlePresentation();copy.TickBattlePresentation();Check(sibling.Save()==copy.Save(),"Saved caption lettering continues identically.");Check(g.Save()==saved,"Saved-future checks leave the observed caption unchanged.");futures++;
        }
    }
}
