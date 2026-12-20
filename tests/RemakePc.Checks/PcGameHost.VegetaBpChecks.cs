using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyVegetaBp(PcContent content,string input,string sourceFolder,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var menuCases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var original=File.ReadAllText(input);var inputHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,original);
        var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;
        g.State.Party=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(loaded.State.Party))!;
        g.State.Inventory=[new(19,128),new(0,0)];g.BeginBattle(36);var planning=g.PlanningPlayers.ToArray();
        var menu=new PcBattleItemMenuController(g);menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));
        Check(!menu.Active&&g.State.Battle!.VegetaSupportUsed,"Vegeta card summons through the real item controller.");
        while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
        var helper=g.State.Party.FindIndex(p=>p.Id==74);Check(helper>=0&&g.State.Party[helper].Bp==24000,"Summoned Vegeta has source24000 BP.");
        Check(g.PlanningPlayers.SequenceEqual(planning)&&!g.PlanningPlayers.Contains(helper),"Autonomous helper remains outside manual orders.");
        menu=new PcBattleItemMenuController(g);menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));
        Check(menu.Page==PcBattleItemMenuPage.Target&&menu.View.Targets.Contains(helper),"Item target roster includes summoned Vegeta.");
        while(menu.View.Target!=helper)menu.Update(new(Down:true));
        File.WriteAllText(Path.Combine(output,"support-planning.pcsave.json"),g.Save());
        foreach(var bp in new[]{0,9999,10000,24000,27000,65535,65536,100000,1000000,6500000,0xFFFFFF})
        {
            g.State.Party[helper].Bp=bp;g.State.Party[helper].BattlePowerBackup=bp;
            var frame=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,planning[0],0,0,0,[]));
            var actual=PcFieldMenuRenderer.ComposeBattleItems(g,frame,menu.View);
            var words=JsonSerializer.Deserialize<ushort[]>(File.ReadAllText(Path.Combine(sourceFolder,$"bp-{bp}.json")))!;
            var tiles=new ushort[1024];for(var i=0;i<words.Length;i++)tiles[0x32C/2+i]=words[i];
            var expected=new byte[256*239*4];PcBattleUiRenderer.Rasterize(content.Data.BattleUi!,tiles,expected);
            for(var i=0;i<words.Length;i++)if(words[i]!=0)
            for(var y=95;y<103;y++)for(var x=176+i*8;x<184+i*8;x++)
            {var at=(y*256+x)*4;if(expected[at+3]!=0)Check(actual.AsSpan(at,4).SequenceEqual(expected.AsSpan(at,4)),"Installed item BP pixels differ from original CPU output.");}
            var restored=PcSession.Restore(content,g.Save());Check(restored.State.Party[helper].Bp==bp,"BP menu check survives reload.");
            if(bp==24000)File.WriteAllBytes(Path.Combine(output,"vegeta-item-24000.rgba"),actual);menuCases++;
        }
        g.State.Party[helper].Bp=24000;g.State.Party[helper].BattlePowerBackup=24000;
        var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=60000;foe.Ki=0;foe.Style=0;foe.Attack=1;foe.Defense=8;foe.Status=255;
        g.CommitRound([new(planning[0],0,0,0)]);var autonomous=g.State.Battle.Events.Count(e=>!e.EnemyActor&&e.Actor==helper&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp);
        Check(autonomous>0,"Summoned Vegeta attacks without a manually assigned card.");Check(g.State.Party[helper].Bp==24000,"Menu rendering cannot change battle power.");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==inputHash,"Player save was changed.");
        return new{Passed=true,Checks=checks,MenuCases=menuCases,ManualFighters=planning.Length,PhysicalFighters=helper+1,AutonomousAttacks=autonomous,SupportBp=24000,InputSha256=inputHash,SourceSaveReadOnly=true,NoPlayerFilesChanged=true,AssistedFixture=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
