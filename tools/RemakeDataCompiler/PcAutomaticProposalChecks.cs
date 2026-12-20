using System.Reflection;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcAutomaticProposalChecks
{
    // Pure materialization components share identical private working rows and
    // explicit queued slots. They do not claim a new capture/campaign route.
    public static object Verify(PcContent content, OriginalEffectData source)
    {
        var method = typeof(PcSession).GetMethod("MaterializeAutomaticPlayer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var checks = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        var cases = new List<object>();
        foreach (var (identity, slot, attack, ki, seed) in new (int,int,byte,int,ushort)[]
        {
            (2,1,7,200,1), (5,0,5,200,1), (14,4,5,200,1), (14,4,5,200,2),
            (34,1,5,200,1), (47,1,5,200,1), (56,1,5,200,0x1234),
            (75,1,5,10,1), (84,0,5,200,1), (97,0,5,200,1),
            (98,4,5,200,1), (104,4,5,200,1)
        })
        {
            var game = PcSession.New(content, skipOpening:true);
            game.State.TestAssisted = true;
            game.BeginBattle(0);
            game.State.Battle!.AutomaticActionsUsed = true;
            var actor = game.State.Party[0].ToRecord(content.Data);
            actor.CardId = (byte)identity;
            actor.CurrentKi = ki; actor.MaxKi = 200;
            actor.Mode = 5; actor.CardAttack = attack; actor.CardDefense = 4; actor.Control = 128;
            actor.FavoriteCardStyle = (byte)content.Data.Actor(identity).Favorite;
            var other = game.State.Party[1].ToRecord(content.Data);
            var foe = game.State.Battle.Enemies[0].ToRecord(content.Data);
            foe.CurrentHp = 1; foe.MaxHp = 80;
            var players = new[] { actor, other }; var enemies = new[] { foe };
            var initial = content.Data.ResolveAction(identity,slot,attack);
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD81,128); memory.WriteByte(0x1BB,2); memory.WriteByte(0xEA0,1);
            memory.WriteWord(0x2F,seed);
            Write(0xB00,actor); Write(0xB20,other); Write(0xE00,foe);
            memory.WriteByte(0xB12,slot);
            new OriginalBattleCardRefresh(source,memory).Materialize(0,0);
            var random = new OriginalRandomState(seed,0);
            var result = (DbzLotss.RemakeCore.Battle.Actions.ActionListEntry)method.Invoke(game,
                new object[] { actor,players,enemies,0,initial,random,new HashSet<int>() })!;
            Check(result.ActionId == memory.ReadByte(0xB12), $"Source Auto action differs for{identity}.");
            Check(result.Metadata == memory.ReadByte(0xB1D) && result.Scale == memory.ReadByte(0xB1E),
                $"Source Auto rescan coefficients differ for{identity}.");
            Check((actor.Control&8) == (memory.ReadByte(0xB18)&8), $"Source Auto group marker differs for{identity}.");
            Check(random.Attack == memory.ReadWord(0x2F), $"Source Auto attack generator differs for{identity}.");
            Check(game.State.Battle.EnemyOnceFlags == memory.ReadByte(0x10C1), $"Source Auto once flags differ for{identity}.");
            Check(game.State.Battle.EnemyAdaptiveFlags == memory.ReadByte(0x10C3), $"Source Auto adaptive flags differ for{identity}.");
            cases.Add(new { Actor=identity,Slot=slot,Attack=attack,Ki=ki,Seed=seed,
                Action=result.ActionId,Metadata=result.Metadata,Scale=result.Scale,
                NextAttack=random.Attack,SourceEqual=true });

            void Write(int at,BattleRecord record)
            {
                memory.WriteByte(at,record.SlotFlags);memory.WriteByte(at+1,record.CardId);
                memory.WriteByte(at+2,record.Level);memory.WriteWord(at+3,record.CurrentHp);
                memory.WriteWord(at+5,record.CurrentKi);memory.WriteWord(at+7,(int)record.BaseBattlePower);
                memory.WriteByte(at+9,(int)(record.BaseBattlePower>>16));memory.WriteWord(at+10,record.MaxHp);
                memory.WriteWord(at+12,record.MaxKi);memory.WriteByte(at+0x13,record.ActionCursor);
                memory.WriteByte(at+0x14,record.CardAttack);memory.WriteByte(at+0x15,record.CardDefense);
                memory.WriteByte(at+0x16,record.Mode);memory.WriteByte(at+0x18,record.Control);
                memory.WriteByte(at+0x1B,record.FavoriteCardStyle);memory.WriteByte(at+0x1C,record.OriginalRosterIndex);
            }
        }
        return new { Passed=true,Checks=checks,Components=cases,
            DeclaredComponentInputs="Queued slot, captured identity, card, Ki, initial random seed and physical opponent HP are explicit source/native components.",
            SourceCpuExecuted=false,NewCaptureRouteClaimed=false };
    }
}
