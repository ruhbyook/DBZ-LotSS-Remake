using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcNamekRoundRosterChecks
{
    internal static object Run(PcContent content,string romPath,string root,string reportPath)
    {
        if(File.Exists(reportPath)||Directory.Exists(reportPath+".files"))throw new IOException("Preserve prior roster checks.");
        Directory.CreateDirectory(reportPath+".files");var rom=File.ReadAllBytes(romPath);if(Convert.ToHexString(SHA256.HashData(rom))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Changed original roster authority.");var data=new OriginalEffectData(rom);var sourceCases=0;var chapterCases=0;var futures=0;
        foreach(var identities in new[]{new[]{59,66,77,80},new[]{57,9,1,7}})
        foreach(var reverse in new[]{false,true})
        for(var code=0;code<625;code++)
        {
            var rows=Enumerable.Range(0,9).Select(_=>new BattleRecord()).ToArray();var admitted=new bool[9];var memory=new EffectVmMemory(new byte[131072]);memory.WriteByte(0x1A0,24);memory.WriteByte(0xEA3,86);var cursor=0;
            for(var i=0;i<4;i++)
            {
                var index=new[]{0,2,5,8}[reverse?3-i:i];var status=code/(int)Math.Pow(5,i)%5;var row=rows[index];row.CardId=(byte)identities[i];row.SlotFlags=(byte)(status==0?0:status==1?192:128);row.CurrentHp=status is 1 or 4?100:0;row.Control=128;
                admitted[index]=status is 1 or 3 or 4;
            }
            // Old KOs have already left the original bank; new KOs still
            // occupy their current-round records. The PC retains party slots.
            for(var i=0;i<9;i++)if(admitted[i]){memory.WriteByte(0xB00+cursor*32,rows[i].SlotFlags);memory.WriteByte(0xB01+cursor*32,rows[i].CardId);memory.WriteByte(0xB18+cursor*32,128);cursor++;}
            var expected=new OriginalBattleRoster(data,memory).CheckPlayerDefeat();var actual=PcNamekGuardRules.Defeated(rows,admitted);
            if(actual==expected.Zero)throw new InvalidDataException($"Physical Namek loss predicate differs: {code}/{reverse}.");sourceCases++;
        }
        foreach(var map in new[]{5,8,9,10,11,12,13,15,16,17,20,21,22,23,24,25,26,27})
        for(var present=0;present<16;present++)for(var ready=0;ready<16;ready++)
        {
            var memory=new EffectVmMemory(new byte[131072]);memory.WriteByte(0x1A0,map);memory.WriteByte(0xEA3,1);var rows=new BattleRecord[4];
            for(var i=0;i<4;i++){var alive=(present&(1<<i))!=0&&(ready&(1<<i))!=0;var flags=(byte)((present&(1<<i))==0?0:alive?192:128);rows[i]=new(){CardId=(byte)new[]{0,1,9,10}[i],SlotFlags=flags,CurrentHp=alive?100:0,Control=128};memory.WriteByte(0xB00+i*32,flags);memory.WriteByte(0xB01+i*32,rows[i].CardId);memory.WriteByte(0xB18+i*32,128);}
            if(PcOptionalTrainingRules.Defeated(map,rows)==new OriginalBattleRoster(data,memory).CheckPlayerDefeat().Zero)throw new InvalidDataException("Existing chapter loss predicate changed.");chapterCases++;
        }
        var entry=File.ReadAllText(Path.Combine(root,"native-goku-out-entry.pcsave.json"));var g=PcSession.LoadSave(content,entry);
        var copy=PcSession.Restore(content,g.Save());var before=g.Save();
        g.CommitAutomaticRound();copy.CommitAutomaticRound();if(g.State.Phase!=PcPhase.Battle||g.State.Battle!.Events.Count==0||g.Save()!=copy.Save())throw new InvalidDataException("Piccolo cannot continue after Goku left the active party.");futures++;
        while(g.State.Battle.EventCursor<g.State.Battle.Events.Count){g.AdvanceEvent();copy.AdvanceEvent();if(g.Save()!=copy.Save())throw new InvalidDataException("Retained loss-branch action future differs.");futures++;}
        if(g.GameOverLossReady||!g.PlanningPlayers.SequenceEqual(new[]{3}))throw new InvalidDataException("A living Piccolo still causes GameOver.");
        _=PcSession.Restore(content,g.Save());File.WriteAllText(reportPath+".files/piccolo-continues.pcsave.json",g.Save());
        var retained=g.State.Party.Where(p=>p.Hp==0).Select(p=>new{p.Id,p.BodyFlags}).ToArray();if(retained.Length!=3||retained.Any(p=>p.BodyFlags!=128))throw new InvalidDataException("Past KO party records were destroyed.");
        // A recovered fighter becomes admitted again on the next hand. This
        // is an explicit roster-state component, not a claim of item revival.
        var revived=PcSession.Restore(content,g.Save());var goku=revived.State.Party[0];goku.Hp=goku.MaxHp;goku.BodyFlags=192;
        var restored=PcSession.Restore(content,revived.Save());revived.CommitAutomaticRound();restored.CommitAutomaticRound();if(revived.Save()!=restored.Save()||revived.State.Phase!=PcPhase.Battle)throw new InvalidDataException("Recovered Goku cannot rejoin the physical roster.");futures++;
        var lost=PcSession.Restore(content,g.Save());foreach(var fighter in lost.State.Party){fighter.Hp=0;fighter.BodyFlags=128;}
        var stock=JsonSerializer.Serialize(lost.State.Inventory);var money=lost.State.Zeni;lost.CommitAutomaticRound();if(lost.State.Phase!=PcPhase.Defeat||lost.State.Battle!.Events.Count!=0||stock!=JsonSerializer.Serialize(lost.State.Inventory)||money!=lost.State.Zeni)throw new InvalidDataException("An exhausted party did not lose without rewards/spending.");
        File.WriteAllText(reportPath+".files/all-down.pcsave.json",lost.Save());_=PcSession.Restore(content,lost.Save());
        var result=new{Passed=true,PhysicalRosterSourceCases=sourceCases,RetainedChapterSourceCases=chapterCases,SavedFutures=futures,OldKnockoutsRetained=retained,PiccoloContinues=true,RecoveredFighterRejoins=true,ExhaustedPartyDefeated=true,NativeEvents=g.State.Battle.Events.Count,SourceControllerRecording="goku-low-hp-source/report.json",AssistedRosterComponents=true,PhysicalVisualsQualified=false,CampaignComplete=false};File.WriteAllText(reportPath,JsonSerializer.Serialize(result));return result;
    }
}
