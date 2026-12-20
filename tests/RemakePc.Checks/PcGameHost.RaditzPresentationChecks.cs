using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyRaditzPresentation(PcContent content,string original,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh Raditz animation evidence.");Directory.CreateDirectory(output);
        var checks=0;var frames=0;var saves=0;var futures=0;var pictures=0;var rounds=0;var helperSeen=false;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var reference=Directory.GetFiles(original,"frame*.wram").Order().Select(File.ReadAllBytes)
            .First(m=>m[0x24]==4&&m[0x25]==4&&m[0x1D8]==1&&m[0xEA3]==5);
        Check(reference[0x1A0]==0&&reference[0x1E7]==0&&reference[0x164B]==0&&reference[0x14FB]==7,
            "Actual original emulator: real Raditz argument0, retained flags0, combat group7.");
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
        var npc=g.VisibleNpcs.Single(n=>n.TriggerScript==1);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.Move(0,-1);
        void Dialogue(){for(var i=0;g.RaditzDialogueActive;i++){Check(i<6000,"Original Raditz dialogue completes.");if(g.RaditzDialogueReady)g.ConfirmRaditzDialogue();g.TickRaditzDialogue();}}
        Dialogue();Check(g.State.Battle?.Encounter==5&&g.CombatBackgroundIndex(0)==7,"Public real Raditz contact uses its source combat background.");
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=500;}
        foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=500;e.Style=0;e.Attack=2;e.Defense=4;}
        string Domain()=>JsonSerializer.Serialize(new{g.State.Party,Enemies=g.State.Battle!.Enemies,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
        void Managed(){host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==g.Save()&&!fallback,"Managed saves retain the corrected scripted scene.");saves++;}
        void Play(string label)
        {
            Dialogue();var b=g.State.Battle!;
            Check(b.Events.Count>0,"Real Raditz orders resolve actual events.");
            if(b.NativeSkills is{} requests)
                Check(requests.Values.All(r=>r.Environment is{Map:0,Flags:0,ArenaIndex:7}),"Every new ordinary/helper capture uses emulator combat group7.");
            File.WriteAllText(Path.Combine(output,label+"-resolved.json"),g.Save());Managed();var domain=Domain();var seen=new HashSet<string>();
            while(b.EventCursor<b.Events.Count)
            {
                Check(frames++<24000,"Full Raditz physical, support and beam playback completes.");
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                if(b.Presentation is{} p)
                {
                    var phase=p.NativeHeader is not null?"header":p.NativeResult is not null?"result":p.NativeSkill is not null?"movie":"other";
                    var key=b.EventCursor+"-"+phase;
                    if(p.Frame>=8&&seen.Add(key))
                    {
                        var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Corrected attack state restores canonically.");
                        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                        var image=PcBattleUiRenderer.Render(g,view);Check(image.SequenceEqual(PcBattleUiRenderer.Render(copy,view)),"Corrected active attack resumes exact pixels.");
                        File.WriteAllBytes(Path.Combine(output,label+"-"+key+".rgba"),image);pictures++;
                        g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Active corrected animation has an exact next saved frame.");futures++;continue;
                    }
                    if(b.Events[b.EventCursor].Kind==PcBattleEventKind.GohanSupport)helperSeen=true;
                }
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
                if(g.BattlePresentationActive)host.TickBattlePresentationFromInput();else g.AdvanceEvent();
            }
            Check(Domain()==domain,"Animation cannot repeat combat damage or spend resources.");rounds++;Managed();
        }
        g.State.Hand[0]=new(2,8,0);g.State.Hand[1]=new(2,8,0);
        File.WriteAllText(Path.Combine(output,"before-first-round.json"),g.Save());g.CommitRound([new(0,0,0,0),new(1,1,0,0)]);Play("physical");
        Check(g.State.Phase==PcPhase.Battle,"The ordinary round returns to planning.");
        g.State.Inventory.Add(new(26,content.Data.Items.Single(i=>i.Id==26).Attributes));var slot=g.State.Inventory.Count-1;
        g.BeginItemActivation(slot);g.ConfirmItemActivation();
        g.State.Hand[0]=new(2,8,0);g.State.Hand[1]=new(2,8,0);g.CommitRound([new(0,0,0,0),new(1,1,0,0)]);Play("gohan");
        Check(helperSeen&&g.State.Battle!.GohanSupportFlags==48&&g.State.Phase==PcPhase.Battle,"Gohan's completed intervention retains its ordinary turn and explicit grab successor.");
        g.CommitRound([new(0,-1,PcSession.GrabSkill,0)]);Play("grab");
        Check(g.State.Battle!.RaditzStage==PcRaditzStage.Held,"Explicit Goku order grabs Raditz after intervention.");
        g.State.Hand[0]=new(8,8,5);var beam=g.AvailableSkills(1,0).Single(s=>s>0&&s<100&&g.Data.ResolveAction(g.State.Party[1].Id,s,8).ActionId==9);
        g.CommitRound([new(1,0,beam,0)]);Play("beam");
        Check(g.State.Phase==PcPhase.Victory,"Source finishing beam completes the real Raditz battle.");
        return new{Passed=true,Checks=checks,FullPlaybackTicks=frames,NativeRounds=rounds,ManagedSaves=saves,ExactSavedFrameFutures=futures,Pictures=pictures,
            ActualOriginalEmulatorGroup=7,OriginalPlanningArgument=0,SourceReferenceSha256=Convert.ToHexString(SHA256.HashData(reference)),
            OriginalReferenceHadDeclaredPositionAssistance=true,AssistedDurability=true,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,FullOriginalFilmParity=false};
    }
}
