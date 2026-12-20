using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyPowerCount(PcContent content,string input,string references,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var futures=0;var frames=0;var acknowledgements=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,File.ReadAllText(input));
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        foreach(var item in new[]{5,6})
        {
            using var reference=JsonDocument.Parse(File.ReadAllText(Path.Combine(references,$"item-{item}.json")));var root=reference.RootElement;
            var values=root.GetProperty("Values").EnumerateArray().Select(n=>n.GetInt64()).ToArray();var goal=root.GetProperty("Goal").GetInt64();
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.Party=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(loaded.State.Party))!;
            g.State.Party[0].Bp=root.GetProperty("Before").GetInt64();g.State.Party[0].PowerCard=null;g.State.Inventory=[new(item,128)];g.BeginBattle(36);host.session=g;
            var before=g.State.Party[0].Bp;var random=(g.State.AttackRandom,g.State.DefenseRandom);var hand=JsonSerializer.Serialize(g.State.Hand);var enemies=JsonSerializer.Serialize(g.State.Battle!.Enemies);
            var menu=new PcBattleItemMenuController(g);menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));
            Check(!menu.Active&&g.BattleRecoveryActive&&g.State.Party[0].Bp==before,"Confirmed power card must start counting at the original BP.");
            File.WriteAllText(Path.Combine(output,$"item-{item}-start.pcsave.json"),g.Save());
            string? priorFrame=null;var changed=0;
            for(var f=0;f<values.Length;f++)
            {
                var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Power count canonical save.");
                g.TickBattleRecovery();copy.TickBattleRecovery();Check(g.Save()==copy.Save(),"Power count saved future.");futures++;
                Check(g.State.Party[0].Bp==values[f],"BP value differs from the actual original count-up frame.");
                Check(g.State.Inventory.Count==1&&g.State.Inventory[0].Id==item,"Power item remains pending until acknowledgement.");
                var pixels=PcFieldMenuRenderer.RenderBattleRecovery(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
                Check(pixels.SequenceEqual(PcFieldMenuRenderer.RenderBattleRecovery(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))),"Saved count-up picture differs.");
                var hash=Convert.ToHexString(SHA256.HashData(pixels));if(hash!=priorFrame)changed++;priorFrame=hash;
                if(f==values.Length/2){File.WriteAllBytes(Path.Combine(output,$"item-{item}-middle.rgba"),pixels);File.WriteAllText(Path.Combine(output,$"item-{item}-middle.pcsave.json"),g.Save());}
                frames++;
            }
            Check(changed>1&&g.BattlePowerItemWaiting&&g.State.Party[0].Bp==goal,"Animated BP reaches the exact source goal and awaits input.");
            for(var i=0;i<12;i++)g.TickBattleRecovery();Check(g.BattlePowerItemWaiting&&g.State.Inventory.Count==1,"Final BP must remain until a fresh button press.");
            var waiting=g.Save();File.WriteAllText(Path.Combine(output,$"item-{item}-waiting.pcsave.json"),waiting);
            foreach(var key in new[]{KeyboardKey.H,KeyboardKey.G,KeyboardKey.T,KeyboardKey.Y})
            {
                var copy=host.session=PcSession.Restore(content,waiting);host.HandleBattleRecoveryKey(key);
                var queued=copy.Save();copy=host.session=PcSession.Restore(content,queued);copy.TickBattleRecovery();
                Check(!copy.BattleRecoveryActive&&copy.State.Inventory.Count==0&&copy.State.Party[0].Bp==goal&&copy.State.Party[0].PowerCard==item,"All four action buttons acknowledge the finished boost once.");
                Check((copy.State.AttackRandom,copy.State.DefenseRandom)==random&&JsonSerializer.Serialize(copy.State.Hand)==hand&&JsonSerializer.Serialize(copy.State.Battle!.Enemies)==enemies,"BP counting changes no combat RNG, hand or opponent state.");
                acknowledgements++;
            }
        }
        var recoveryCases=0;
        foreach(var item in new[]{0,3,8})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(content.Data,9,1,9)];g.State.Party[0].Hp=100;g.State.Party[0].MaxHp=200;g.State.Party[0].Ki=3;g.State.Party[0].MaxKi=20;
            g.State.Inventory=[new(item,128)];g.BeginBattle(36);var direct=PcSession.Restore(content,g.Save());direct.UseBattleItem(0,0);g.BeginBattleRecovery(0,0);
            var ticks=0;while(g.BattleRecoveryActive){Check(++ticks<200,"Ordinary HP/KI recovery must still finish.");g.TickBattleRecovery();}
            Check(JsonSerializer.Serialize(g.State.Party)==JsonSerializer.Serialize(direct.State.Party)&&g.State.Inventory.Count==0,"Ordinary recovery final values changed.");recoveryCases++;
        }
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==digest,"Player save changed.");
        return new{Passed=true,Checks=checks,SourceMatchedFrames=frames,CanonicalSavedFutures=futures,ActionButtonChecks=acknowledgements,RecoveryRegressionCases=recoveryCases,WaitsForInput=true,SourceSaveReadOnly=true,InputSha256=digest,NoPlayerFilesChanged=true,AssistedFixture=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
