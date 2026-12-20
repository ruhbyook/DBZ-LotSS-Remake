using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcPlayerRunCleanupChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var attempts=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var save=game.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Run cleanup source fixture saves canonically");
            action(game);action(copy);Check(copy.Save()==game.Save(),"Run cleanup public action has an exact saved future");futures++;
        }
        PcSession Recruit(ushort seed)
        {
            var g=PcSession.New(content,seed:seed,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=2432;g.State.Y=588;g.State.Facing=1;
            g.State.Party=[PcFighter.Create(data,9,1,20),PcFighter.Create(data,10,3,20)];g.State.Inventory=[new(0,data.Items.Single(i=>i.Id==0).Attributes)];
            g.State.StoryFlags.UnionWith(["quest:197","quest:28"]);
            Step(g,x=>x.Talk());for(var i=0;g.State.Story is null&&g.State.Dialogue is not null;i++){Check(i<12,"Bounded survivor first conversation");Step(g,x=>x.AdvanceDialogue());}
            Check(g.State.Story?.Stage==PcStoryStage.NamekSurvivors,"Actual survivor Talk starts native recruitment");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==25,"Actual survivor offer appears");Step(g,x=>x.ChooseDialogue(0));Step(g,x=>x.GiveNamekHealingCard(0));
            for(var i=0;g.State.Story is not null;i++)
            {
                Check(i<150,"Bounded actual recruitment and field return");
                if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else if(g.StoryNeedsTicks)Step(g,x=>x.TickStory());else throw new InvalidOperationException("Recruitment lost its native owner.");
            }
            Check(g.State.Party.Where(p=>p.Curve is 9 or 10).Select(p=>p.Id).SequenceEqual(new[]{35,36}),"Actual card offer recruits the two original Namekians");
            return g;
        }
        EffectVmMemory Expected(PcSession game)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,game.State.Map);m.WriteByte(0x1BB,game.State.Party.Count);
            for(var i=0;i<game.State.Party.Count;i++)
            {
                var p=game.State.Party[i];var b=p.ToRecord(data);var at=0xB00+i*32;
                // Successful98BC goes directly to scene zero. Preserve the
                // physical entry flags; E837 itself appliesC7, not victoryC0.
                m.WriteByte(at,b.SlotFlags);m.WriteByte(at+1,b.CardId);m.WriteByte(at+2,b.Level);
                m.WriteWord(at+3,b.CurrentHp);m.WriteWord(at+5,b.CurrentKi);m.WriteWord(at+7,(int)b.BaseBattlePower);m.WriteByte(at+9,(int)(b.BaseBattlePower>>16));
                m.WriteWord(at+10,b.MaxHp);m.WriteWord(at+12,b.MaxKi);m.WriteByte(at+14,b.PriorityValue);
                m.WriteWord(at+15,p.Experience);m.WriteByte(at+17,p.Experience>>16);m.WriteByte(at+18,b.ActionId);m.WriteByte(at+19,b.ActionCursor);
                m.WriteByte(at+20,b.CardAttack);m.WriteByte(at+21,b.CardDefense);m.WriteByte(at+22,b.Mode);m.WriteByte(at+23,b.Defense);m.WriteByte(at+25,b.StatusCounter);m.WriteByte(at+27,b.FavoriteCardStyle);m.WriteByte(at+28,b.OriginalRosterIndex);
            }
            m.WriteByte(0x1B2,game.State.Inventory.Count);for(var i=0;i<game.State.Inventory.Count;i++){m.WriteByte(0x100+i*2,game.State.Inventory[i].Id);m.WriteByte(0x101+i*2,game.State.Inventory[i].Attributes);}
            PcNamekFairyReference.Reload(rom,m);return m;
        }
        foreach(var pin in new[]{(0x0198BC,"6424"),(0x0198DA,"227EFE016B")})
        {
            var bytes=Convert.FromHexString(pin.Item2);Check(bytes.Select((value,i)=>source.ReadByte(pin.Item1+i)==value).All(ok=>ok),"Qualified successful Run reaches scene zero and power restoration without victory's C0 mask");
        }
        PcSession? game=null;EffectVmMemory? expected=null;string? resources=null;PcCard[]? hand=null;string[]? rawFlags=null;var selectedSeed=-1;
        // These are independent seeded component anchors, not campaign retries.
        // Run itself receives no injected RNG or outcome; retain each result.
        for(ushort seed=0;seed<8;seed++)
        {
            var candidate=Recruit(seed);Step(candidate,x=>x.BeginBattle(41));
            var before=JsonSerializer.Serialize(new{Party=candidate.State.Party.Select(p=>new{p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience}),candidate.State.Zeni,StoryFlags=candidate.State.StoryFlags.Order(StringComparer.Ordinal)});
            var cards=candidate.State.Hand.ToArray();var originalFlags=candidate.State.StoryFlags.ToArray();var original=Expected(candidate);var beforeRng=new{candidate.State.AttackRandom,candidate.State.DefenseRandom};var success=false;
            Step(candidate,x=>success=x.TryRun());attempts.Add(new{Seed=seed,Success=success,BeforeRng=beforeRng,AfterAttack=candidate.State.AttackRandom,AfterDefense=candidate.State.DefenseRandom});
            if(!success)continue;game=candidate;expected=original;resources=before;hand=cards;rawFlags=originalFlags;selectedSeed=seed;break;
        }
        Check(game is not null&&expected is not null,"A bounded actual public ordinary Run succeeds");var g=game!;var m=expected!;
        Check(g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.EncounterDelay==59,"Actual Run returns field without a reward owner");
        // Save uses PcFlagSetConverter's ordinal order. Compare flags as a
        // set rather than treating HashSet hole reuse as a game resource.
        var afterResources=JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience}),g.State.Zeni,StoryFlags=g.State.StoryFlags.Order(StringComparer.Ordinal)});
        var resourcesMatch=resources==afterResources;var handMatch=g.State.Hand.SequenceEqual(hand!);
        var resourceWitness=new{ResourcesMatch=resourcesMatch,HandMatch=handMatch,Before=JsonSerializer.Deserialize<JsonElement>(resources!),After=JsonSerializer.Deserialize<JsonElement>(afterResources),BeforeHand=hand,AfterHand=g.State.Hand.ToArray(),BeforeFlagEnumeration=rawFlags,AfterFlagEnumeration=g.State.StoryFlags.ToArray()};
        if(!resourcesMatch||!handMatch)return new{Passed=false,Stage="RunResourcePreservation",SelectedSeed=selectedSeed,Attempts=attempts,Resources=resourceWitness,RuntimeSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)))};
        Check(resourcesMatch&&handMatch,"Successful Run preserves real HP/Ki/BP/XP/levels/money/flags and hand");
        Check(g.State.Inventory.Select(i=>(i.Id,i.Attributes)).SequenceEqual(Enumerable.Range(0,m.ReadByte(0x1B2)).Select(i=>(m.ReadByte(0x100+i*2),checked((byte)m.ReadByte(0x101+i*2))))),"Successful Run applies exact source field inventory usability");
        var rows=g.State.Party.Select((p,i)=>new{p.Id,p.Curve,p.Level,Actual=p.ToRecord(data).PriorityValue,Expected=m.ReadByte(0xB00+i*32+14)}).ToArray();
        var rageMatch=rows.All(row=>row.Actual==row.Expected);
        var saved=g.Save();Check(PcSession.Restore(content,saved).Save()==saved,"Run field result is canonical");
        Step(g,x=>x.BeginBattle(41));var recruit=g.State.Party.Single(p=>p.Curve==9).ToRecord(data);var expectedRage=rows.Single(row=>row.Curve==9).Expected;
        Check(recruit.CardId==35&&expectedRage==3,"The real level15 recruit has source field Rage3");
        // Isolate the exact priority tie relevant to the next ordinary battle.
        // These are detached engine records; no live card or RNG is altered.
        recruit.Control=128;recruit.CardAttack=5;recruit.CardDefense=5;
        BattleRecord Enemy()=>new(){SlotFlags=64,Control=128,CardAttack=5,CardDefense=5,PriorityValue=2};
        var actualRandom=new OriginalRandomState(0,1234);var actual=OriginalTurnPriority.Select([recruit],[Enemy()],actualRandom);
        var expectedRecord=new BattleRecord{SlotFlags=192,Control=128,CardAttack=5,CardDefense=5,PriorityValue=checked((byte)expectedRage)};
        var expectedRandom=new OriginalRandomState(0,1234);var priority=OriginalTurnPriority.Select([expectedRecord],[Enemy()],expectedRandom);
        var priorityMatch=actual.Actor==priority.Actor&&actual.RandomTieBreaks==priority.RandomTieBreaks&&actualRandom.Attack==expectedRandom.Attack;
        return new{Passed=rageMatch&&priorityMatch,Checks=checks,SavedFutures=futures,SelectedSeed=selectedSeed,Attempts=attempts,ActualPublicRecruitments=attempts.Count,ActualSuccessfulRun=true,RageMatch=rageMatch,Rows=rows,
            PriorityMatch=priorityMatch,ActualPriority=new{actual.Actor,actual.RandomTieBreaks,Attack=actualRandom.Attack},ExpectedPriority=new{priority.Actor,priority.RandomTieBreaks,Attack=expectedRandom.Attack},
            RuntimeSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location))),Resources=resourceWitness,ResourcesUnchanged=true,Canonical=true,OriginalCpuExecuted=false,CampaignComplete=false,
            Scope="Public survivor recruitment and ordinary Run from explicitly assisted seeded native anchors; independent source field cleanup and an actual engine turn-priority consequence in the next public battle. No earned campaign or optional training claim."};
    }
}
