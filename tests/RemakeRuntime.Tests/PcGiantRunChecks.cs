using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcGiantRunChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var rounds=0;var runAttempts=0;var vectors=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var loaded=PcSession.Restore(content,save);Check(loaded.Save()==save,"Giant Run canonical predecessor");action(g);action(loaded);
            Check(g.Save()==loaded.Save(),"Giant Run exact saved public future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Giant Run canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Pin(int at,string hex){var b=Convert.FromHexString(hex);Check(b.Select((v,i)=>source.ReadByte(at+i)==v).All(x=>x),$"Giant Run primary pin {at:X6}");}
        Pin(0x0198BC,"6424A98422A18504A9038525A9A18D16079C600DA9868D8C0DA9818DFA15227EFE016B");
        Pin(0x058DDA,"227EFE0122C4B505");Pin(0x05B5C4,"5AA00000B9010B20AAB599010BB9000B29FD99000B20E296C0200190E77A6B");
        Pin(0x05B5AA,"DAA20900C910F00FA20F00C911F008A24200C94DF001AA8AFA60");
        Pin(0x039255,"A00000A90099001022078B00C0C00090F26B");Pin(0x06E86B,"A9009D190B9D120B9D130BBD010BC93AD005A9399D010B");
        void Write(EffectVmMemory m,int at,BattleRecord r,int experience=0)
        {
            m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteWord(at+12,r.MaxKi);m.WriteByte(at+14,r.PriorityValue);
            m.WriteWord(at+15,experience);m.WriteByte(at+17,experience>>16);m.WriteByte(at+18,r.ActionId);m.WriteByte(at+19,r.ActionCursor);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+21,r.CardDefense);m.WriteByte(at+22,r.Mode);m.WriteByte(at+23,r.DefenseScale);m.WriteByte(at+25,r.StatusCounter);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+28,r.OriginalRosterIndex);
        }
        // Existing translated field cleanup, not an instruction interpreter.
        // Explicit physical40 models Copy's retained flags; C2 models actual giant form.
        foreach(var giant in new[]{16,17,77})foreach(var flags in new byte[]{0x40,0xC2})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1BB,1);m.WriteByte(0x1A0,17);
            var row=new BattleRecord{CardId=(byte)giant,SlotFlags=flags,Level=20,CurrentHp=300,MaxHp=500,CurrentKi=10,MaxKi=20,BaseBattlePower=12345,OriginalRosterIndex=1};Write(m,0xB00,row);
            PcNamekFairyReference.Reload(rom,m);Check(m.ReadByte(0xB01)==giant&&m.ReadByte(0xB00)==flags&&m.ReadLong(0xB07)==12345,"Source scene-zero field cleanup preserves giant identity and actualbit2 state");
            var reward=new EffectVmMemory(new byte[0x20000]);Write(reward,0xB00,row);reward.WriteByte(0x1BB,1);reward.WriteByte(0xAB,0x13);reward.WriteByte(0x15FA,0x80);reward.WriteByte(0xEA3,18);
            new OriginalBattleStateDispatch(source,reward).ExecuteTick();Check(reward.ReadByte(0xB01)==PcGiantForms.NormalIdentity(giant)&&(reward.ReadByte(0xB00)&2)==0,"Source rewards separately normalizes every giant identity and clearsbit2 even when Copy's flag was absent");
            vectors.Add(new{Giant=giant,Flags=flags,FieldId=m.ReadByte(0xB01),FieldFlags=m.ReadByte(0xB00),RewardId=reward.ReadByte(0xB01),RewardFlags=reward.ReadByte(0xB00)});
        }
        var kaio=new EffectVmMemory(new byte[0x20000]);kaio.WriteByte(0x1BB,1);Write(kaio,0xB00,new BattleRecord{CardId=58,SlotFlags=0xC0,Level=20,CurrentHp=300,MaxHp=500,OriginalRosterIndex=0});PcNamekFairyReference.Reload(rom,kaio);Check(kaio.ReadByte(0xB01)==57,"Source field re-entry still normalizes Kaio3A to39 independently of giant rewards");
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=17;game.State.WorldPlayerGroup=1;game.State.X=game.State.Y=128;
        game.State.Party=[PcFighter.Create(data,9,1,20),PcFighter.Create(data,1,2,20)];foreach(var p in game.State.Party){p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=100;p.Bp=100;p.Status=129;}
        game.BeginBattle(18);foreach(var e in game.State.Battle!.Enemies){e.Hp=50000;e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=129;}
        game.State.Inventory=[new(20,data.Items.Single(i=>i.Id==20).Attributes)];game.State.Hand[0]=new(8,8,0);
        Step(game,g=>g.UseBattleItem(0,-1));Step(game,g=>g.CommitRound([new(1,0,0,0)]));rounds++;Drain(game);
        var transformed=game.State.Party[0];Check(transformed.Id==16&&(transformed.ToRecord(data).SlotFlags&2)!=0&&transformed.Bp==1000&&game.State.Inventory.Count==0,"Actual public Moon transforms Gohan once without a training session");
        var beforeIdentity=transformed.Id;var beforeFlags=transformed.ToRecord(data).SlotFlags;var beforePower=transformed.Bp;
        var moonSave=game.Save();var before=JsonSerializer.Serialize(new{Party=game.State.Party.Select(p=>new{p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Level,p.Experience,p.Curve}),game.State.Inventory,game.State.Zeni,Flags=game.State.StoryFlags.Order(StringComparer.Ordinal)});var hand=game.State.Hand.ToArray();
        var expected=new EffectVmMemory(new byte[0x20000]);expected.WriteByte(0x1BB,game.State.Party.Count);expected.WriteByte(0x1A0,game.State.Map);
        for(var i=0;i<game.State.Party.Count;i++)
        {
            var p=game.State.Party[i];var row=p.ToRecord(data);
            // Exact01:FE7E C0 guard runs on success before scene-zero cleanup.
            if((row.SlotFlags&0xC0)==0xC0&&p.BattlePowerBackup is{} backup)row.BaseBattlePower=backup;
            Write(expected,0xB00+i*32,row,p.Experience);
        }
        PcNamekFairyReference.Reload(rom,expected);game.State.AttackRandom=0;var succeeded=false;Step(game,g=>succeeded=g.TryRun());runAttempts++;
        Check(succeeded&&game.State.Phase==PcPhase.Field&&game.State.Battle is null,"Bounded public Run succeeds with source roll17 and no reward owner");
        var actual=game.State.Party[0].ToRecord(data);var correct=actual.CardId==expected.ReadByte(0xB01)&&actual.SlotFlags==expected.ReadByte(0xB00)&&actual.BaseBattlePower==expected.ReadLong(0xB07);
        var witness=new{Before=new{Identity=beforeIdentity,Flags=beforeFlags,Power=beforePower},Expected=new{Id=expected.ReadByte(0xB01),Flags=expected.ReadByte(0xB00),Power=expected.ReadLong(0xB07)},Actual=new{Id=actual.CardId,Flags=actual.SlotFlags,Power=actual.BaseBattlePower},Canonical=PcSession.Restore(content,game.Save()).Save()==game.Save()};
        var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!correct)return new{Passed=false,Stage="PublicMoonRunNormalizesGiant",Witness=witness,SourceVectors=vectors,Checks=checks,SavedFutures=futures,ActualRounds=rounds,ActualRunAttempts=runAttempts,RuntimeSha256=hash};
        Check(before==JsonSerializer.Serialize(new{Party=game.State.Party.Select(p=>new{p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Level,p.Experience,p.Curve}),game.State.Inventory,game.State.Zeni,Flags=game.State.StoryFlags.Order(StringComparer.Ordinal)})&&game.State.Hand.SequenceEqual(hand),"Successful Run changes no HP/Ki/levels/XP/economy or hand while restoring source BP and field flags");
        var won=PcSession.Restore(content,moonSave);foreach(var e in won.State.Battle!.Enemies){e.Hp=1;e.Status=129;e.Bp=1;}won.State.Party[1].Status=0;won.State.Party[1].Bp=0x700000;won.State.Hand[0]=new(9,9,0);
        Step(won,g=>g.CommitRound([new(1,0,0,0)]));rounds++;Drain(won);Check(won.State.Phase==PcPhase.Victory,"Separate assisted weak-foe control earns victory through a public attack");
        Step(won,g=>g.CompleteVictory());Drain(won);Check(won.State.Phase==PcPhase.Field&&won.State.Party[0].Id==9&&(won.State.Party[0].ToRecord(data).SlotFlags&2)==0,"Public ordinary victory retains reward giant normalization andbit2 clearing");
        return new{Passed=true,Checks=checks,SavedFutures=futures,ActualRounds=rounds,ActualRunAttempts=runAttempts,Witness=witness,SourceVectors=vectors,VictoryNormalizes=true,KaioFieldSourceNormalizes=true,RuntimeSha256=hash,SourceCpuExecuted=false,Scope="Declared assisted native Moon component plus actual public Run and a separate public weak-foe victory control; exact translated source field/reward distinction for giant16/17/77 and physical40/C2, no reward-policy/Kaio/C0-BP-guard changes, no earned campaign or actual copied-giant acquisition claim."};
    }
}
