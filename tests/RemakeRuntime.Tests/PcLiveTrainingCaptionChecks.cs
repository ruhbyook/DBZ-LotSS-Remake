using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcLiveTrainingCaptionChecks
{
    internal static object Run(PcContent c,string output,bool baseline)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior live training evidence.");Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var futures=0;var overflows=0;var captionTicks=0;var waitingTicks=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var display=typeof(PcSession).GetMethod("TrainingCaptionDisplayMemory",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var glyphs=c.Data.BattleUi!.Glyphs.GroupBy(p=>p.Value).ToDictionary(g=>g.Key,g=>g.First().Key);
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        foreach(var speed in Enumerable.Range(0,5))
        {
            var g=PcSession.Restore(c,File.ReadAllText("generated/qa-piccolo-introduction-20261205/pictures-v3/stage-0-commands.pcsave.json"));g.State.TestAssisted=true;g.State.TextSpeed=(byte)speed;
            Check(g.InPiccoloTraining,"Prepared Piccolo fixture owns public training commands.");g.ChoosePiccoloTrainingCommand(0);g.CommitPiccoloTrainingCard(0);
            var b=g.State.Battle!;var previous=Array.Empty<int>();PcTrainingCaptionPlayback? lastCaption=null;var lastScript=-1;var lastResult=false;var samples=0;var sawAnnouncement=false;var sawTimedHold=false;
            File.WriteAllText(Path.Combine(output,$"speed-{speed}-resolved.pcsave.json"),g.Save());
            for(var tick=0;b.EventCursor<b.Events.Count;tick++)
            {
                Check(tick<3000,"Public Jump and both result captions finish.");
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();var p=b.Presentation!;
                if(p.TrainingCaption is{} cap)
                {
                    if(cap.Steps==0){cap.Memory[0x1D0]=(byte)speed;cap.Memory[0x1D1]=(byte)speed;}
                    var raw=new EffectVmMemory(cap.Memory.ToArray());var shown=(EffectVmMemory)display.Invoke(g,null)!;captionTicks++;
                    if(cap.Script!=lastScript||cap.Result!=lastResult||lastCaption is null){previous=[];samples=0;}lastScript=cap.Script;lastResult=cap.Result;lastCaption=cap;
                    var cells=Enumerable.Range(24*32,5*32).Where(i=>(i/32&1)==0).ToArray();var positions=cells.Where(i=>Letter(shown.ReadWord(0x3000+i*2))).ToArray();
                    var bad=positions.Count(i=>i%32<8||i%32>=25);if(bad>0)overflows++;
                    var phase=raw.ReadByte(0x71B)&15;var held=cap.Script==0xA4&&phase==6;if(held){sawTimedHold=true;waitingTicks++;}if(cap.Script==0xA4)sawAnnouncement=true;
                    if(!baseline){Check(bad==0,"Live Piccolo caption fits while typing,holding and closing.");if(positions.Length>=previous.Length)Check(positions.Take(previous.Length).SequenceEqual(previous),"Revealed live glyphs do not move.");Check(cells.Where(i=>Letter(raw.ReadWord(0x3000+i*2))&&(phase!=0||i%32<25)).Select(i=>raw.ReadWord(0x3000+i*2)).SequenceEqual(positions.Select(i=>shown.ReadWord(0x3000+i*2))),"Every source glyph remains in order.");}previous=positions;
                    if(samples++%8==0||held&&samples%8==2)
                    {
                        var name=$"speed-{speed}-event-{p.Event}-script-{cap.Script}-tick-{tick}";var saved=g.Save();var image=PcBattleUiRenderer.Render(g,view);Check(g.Save()==saved,"Native training rendering is read only.");
                        File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);pictures++;
                        var lines=new List<string>();foreach(var row in new[]{24,26,28}){var line=positions.Where(i=>i/32==row).ToArray();if(line.Length>0)lines.Add(string.Concat(Enumerable.Range(line[0],line[^1]-line[0]+1).Select(i=>glyphs.GetValueOrDefault(shown.ReadWord(0x3000+i*2)&1023," "))));}cases.Add(new{Speed=speed,Event=p.Event,Script=cap.Script,Phase=phase,Lines=lines,OverflowGlyphs=bad,Tick=tick});
                        if(!baseline){var old=Path.Combine("generated/qa-piccolo-jump-caption-20261206/live-baseline-v4",name);Check(saved==File.ReadAllText(old+".pcsave.json"),"Display repair retains all native writer and gameplay state.");var prior=File.ReadAllBytes(old+".rgba");Check(image.AsSpan(0,167*256*4).SequenceEqual(prior.AsSpan(0,167*256*4)),"The complete training arena and Piccolo sprite stay exact.");var copy=PcSession.Restore(c,saved);Check(PcBattleUiRenderer.Render(copy,view).SequenceEqual(image),"A saved live caption resumes exact pixels.");copy.TickBattlePresentation();var sibling=PcSession.Restore(c,saved);sibling.TickBattlePresentation();Check(copy.Save()==sibling.Save(),"Saved live lettering continues identically.");futures++;}
                    }
                }
                else lastCaption=null;
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattlePresentation();
            }
            Check(sawAnnouncement&&sawTimedHold,"Public Piccolo Jump exercises the announcement's full timed hold.");Check(PcSession.Restore(c,g.Save()).Save()==g.Save(),"Completed public Jump remains canonical.");
        }
        var result=new{Passed=true,Checks=checks,Pictures=pictures,SavedFutures=futures,CaptionTicks=captionTicks,TimedHoldTicks=waitingTicks,OverflowTicks=overflows,Cases=cases,Baseline=baseline,AssistedComponentEvidence=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
    private static bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
}
