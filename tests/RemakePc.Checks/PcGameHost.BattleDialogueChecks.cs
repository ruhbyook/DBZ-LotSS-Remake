using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyBattleDialogue(PcContent content,string output)
    {
        Directory.CreateDirectory(output);var frames=0;var gates=0;var saves=0;
        foreach(var script in new[]{0x60,0xA8,0x61,0x62})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            var npc=g.VisibleNpcs.Single(n=>n.TriggerScript==1);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.Move(0,-1);
            var b=g.State.Battle!;var round=script==0x62?2:1;b.Round=round;b.RaditzDialogue=null;
            if(script is 0x61 or 0x62)b.RaditzPendingRound=new(round,false,[new(0,0,0,g.BattleOrderTargets(0,0,0).First())],[]);
            var data=new EffectGraphicsData(content.Data.BattleUi!.RaditzDialogue!.Resources);
            b.RaditzDialogue=new(){Script=script,Round=round,Speed=2,StartTicks=g.State.Ticks,Snapshot=PcRaditzDialogueState.Capture(PcRaditzDialogueState.Start(data,script,2))};
            for(var tick=0;g.RaditzDialogueActive;tick++)
            {
                if(tick>6000)throw new InvalidDataException("Battle dialogue did not finish.");
                var saved=g.Save();var copy=PcSession.Restore(content,saved);var field=new byte[256*239*4];
                var picture=PcBattleUiRenderer.ComposeRaditzDialogue(g,field);
                if(saved!=g.Save()||!picture.SequenceEqual(PcBattleUiRenderer.ComposeRaditzDialogue(copy,field)))throw new InvalidDataException("Battle text changed on render/reload.");saves++;
                var background=PcBattleUiRenderer.ComposeRaditzDialogue(copy,field,includeText:false);
                for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                    if((x<56||x>=200||y<127||y>=231)&&!picture.AsSpan((y*256+x)*4,4).SequenceEqual(background.AsSpan((y*256+x)*4,4))){File.WriteAllText(Path.Combine(output,"failed.json"),saved);File.WriteAllBytes(Path.Combine(output,"failed.rgba"),picture);throw new InvalidDataException($"Battle text escaped window: script{script:X}/tick{tick},pixel{x},{y}.");}
                if(g.RaditzDialogueReady)
                {
                    File.WriteAllBytes(Path.Combine(output,$"dialogue-{script:X}-{gates}.rgba"),picture);
                    File.WriteAllText(Path.Combine(output,$"dialogue-{script:X}-{gates}.json"),saved);gates++;g.ConfirmRaditzDialogue();
                }
                g.TickRaditzDialogue();frames++;
            }
        }
        return new{Passed=true,Scripts=4,Frames=frames,Pages=gates,SavedFrames=saves,TextInsideNativeWindow=true,NoPlayerSaveWrites=true,AssistedSceneFixtures=true};
    }
}
