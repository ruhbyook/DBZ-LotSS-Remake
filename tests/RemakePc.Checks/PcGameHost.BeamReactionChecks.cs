using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyBeamReactions(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh beam pose evidence.");Directory.CreateDirectory(output);
        var cases=new List<object>();var checks=0;var futures=0;var pictures=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}

        foreach(var identity in new[]{0,1})foreach(var air in new[]{false,true})foreach(var attack in new byte[]{1,8})
        {
            using var host=new PcGameHost(content,"");host.title=false;var game=host.session=PcSession.New(content,skipOpening:true);
            game.State.TestAssisted=true;game.State.Party=[PcFighter.Create(content.Data,identity,identity==0?0:2,1)];
            var recipient=game.State.Party[0];recipient.Ki=0;
            if(air)game.ToggleFlight();game.BeginBattle(0);
            var enemy=PcFighter.Create(content.Data,4);enemy.FormationSlot=0;enemy.Hp=enemy.MaxHp=8000;enemy.Ki=enemy.MaxKi=1000;enemy.Bp=441;enemy.Attack=attack;enemy.Defense=8;enemy.Style=5;
            game.State.Battle!.Enemies=[enemy];game.State.EnemyCardIdentities[0]=4;
            game.State.Hand[0]=new(1,8,0);game.CommitRound([new(0,0,0,0)]);host.ResetOrders();
            var battle=game.State.Battle!;var index=battle.Events.FindIndex(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Damage&&e.Action!=0);
            if(index<0)throw new InvalidDataException("The assisted enemy did not fire a beam.");
            var label=identity+"-"+(air?"air":"ground")+"-"+attack;File.WriteAllText(Path.Combine(output,label+"-resolved.json"),game.Save());
            var request=battle.NativeSkills![index];
            Check(request.Effect==0x21&&request.Result.Rank==(attack==1?2:3),"Normal starting HP reaches both small-beam damage ranks through an actual enemy turn.");
            var expectedPose=attack==1?17:3;
            string Resources()=>JsonSerializer.Serialize(new{game.State.Party,battle.Enemies,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni});
            var resources=Resources();var initial=game.Save();Check(PcSession.Restore(content,initial).Save()==initial,"The resolved beam turn saves canonically.");futures++;
object? final=null;var resultPoses=new List<object>();var seen=new HashSet<string>();var ticks=0;
            while(battle.EventCursor<battle.Events.Count)
            {
                if(++ticks>6000)throw new InvalidDataException("Beam pose round stalled.");
                if(!game.BattlePresentationActive)game.BeginBattlePresentation();
                if(battle.EventCursor==index&&battle.Presentation is{} p)
                {
                    if(p.NativeSkill is{} saved&&seen.Add("movie"))
                    {
                        var module=content.NativeBattleGraphics!;
                        var build=p.NativeGraphics is{} graphics?PcNativeSelectedSkillMovie.PrepareInitialized(module,request,new EffectBattleGraphicsResidency(graphics.Entry.Memory,graphics.Entry.Vram,graphics.Entry.Cgram,graphics.Entry.Oam,graphics.Entry.VramControl,graphics.Entry.VramAddress,graphics.Entry.HdmaEnable,graphics.Entry.OamPorts,graphics.Entry.Screens,graphics.Entry.Tiles),1800,saved.SourceFrameCommit):PcNativeSelectedSkillMovie.Prepare(module,request,saved.EntryClock4F,saved.EntryClock51,1800);
                        if(build.Movie is not{} movie)throw new InvalidDataException(build.UnavailableReason);
                        var memory=movie.FinalGraphicsResidency.CreateMemory();
                        Check(memory.ReadByte(0x1421)==expectedPose&&memory.ReadByte(0x14FD)==0x80,"The ordinary sideways beam retains its source hurt pose, including rank3.");
                        final=new{movie.Frames,Pose=memory.ReadByte(0x1421),Action=memory.ReadByte(0x142C),Cursor=memory.ReadWord(0x1435),Tier=memory.ReadByte(0x1540),Power=memory.ReadByte(0x14FD),B0=memory.ReadByte(0xB0)};
                        foreach(var frame in new[]{movie.Frames/2,Math.Max(0,movie.Frames-20),movie.Frames-1}){File.WriteAllBytes(Path.Combine(output,label+"-movie-"+frame+".rgba"),movie.RenderFull(frame).Pixels);pictures++;}
                    }
                    if(p.NativeResult is{} result&&seen.Add("result-"+Math.Min(result.Steps/16,4)))
                    {
                        var memory=result.Current.Memory;
                        Check(memory[0x1421]==expectedPose,"The damage caption keeps the correct sideways reaction.");
                        var checkpoint=game.Save();var restored=PcSession.Restore(content,checkpoint);
                        Check(restored.Save()==checkpoint,"The hurt-animation continuation restores canonically.");
                        Check(PcBattleUiRenderer.Render(game,host.OriginalBattleSelection()).SequenceEqual(PcBattleUiRenderer.Render(restored,host.OriginalBattleSelection())),"Restoring a hurt-animation continuation reproduces the complete picture.");futures++;
                        resultPoses.Add(new{result.Steps,Pose=memory[0x1421],Action=memory[0x142C],Tier=memory[0x1540],B0=memory[0xB0]});
                        File.WriteAllBytes(Path.Combine(output,label+"-result-"+result.Steps+".rgba"),PcBattleUiRenderer.Render(game,host.OriginalBattleSelection()));
                        File.WriteAllText(Path.Combine(output,label+"-result-"+result.Steps+".json"),game.Save());pictures++;
                    }
                }
                if(game.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
                host.TickBattlePresentationFromInput();
            }
            Check(final is not null&&resultPoses.Count==5,"The movie and full damage acknowledgement finish without dropping the hurt pose.");
            Check(Resources()==resources,"Presentation repeats no HP damage,Ki spend,card consumption or random draw.");
            var completed=game.Save();Check(PcSession.Restore(content,completed).Save()==completed,"The completed beam round retains a canonical saved future.");futures++;
            Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"The reaction checks open no game window or audio device.");
            cases.Add(new{Identity=identity,Hp=recipient.MaxHp,Rank=request.Result.Rank,Air=air,Attack=attack,Event=battle.Events[index],EnemyLevel=request.Enemies[0].Record.Level,Final=final,Result=resultPoses,Ticks=ticks});
        }
        return new{Passed=true,Checks=checks,CaseCount=cases.Count,Pictures=pictures,SavedFutures=futures,Cases=cases,NoGameWindow=true,NoAudioDevice=true,AssistedFixtures=true};
    }
}
