using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Developer-only projection: the three methods below have unchanged original
// bodies. No original CPU or old runtime assembly is loaded into the player.
public sealed class PcYajirobeReference(byte[] rom)
{
    private readonly OriginalEffectData data=new(rom);
    private readonly EffectVmMemory memory=new(new byte[0x20000]);
    private int B(int a)=>memory.ReadByte(a);
    private void B(int a,int v)=>memory.WriteByte(a,v);
    private int W(int a)=>memory.ReadWord(a);
    private void W(int a,int v)=>memory.WriteWord(a,v);
    private void Multiply(byte a,byte b){}
    private void Divide(int register,byte value){}
    private void CopyPlayer(int offset){W(0x14C3,offset);for(var i=0;i<32;i++)B(0x1400+i,B(0xB00+offset+i));}
    private void CopyEnemy(int offset){W(0x14C5,offset);for(var i=0;i<32;i++)B(0x1440+i,B(0xE00+offset+i));}
    private void Record(int at,BattleRecord p)
    {
        B(at,p.SlotFlags);B(at+1,p.CardId);B(at+2,p.Level);W(at+3,p.CurrentHp);W(at+5,p.CurrentKi);
        W(at+7,(int)p.BaseBattlePower);B(at+9,(int)(p.BaseBattlePower>>16));W(at+10,p.MaxHp);W(at+12,p.MaxKi);B(at+14,p.PriorityValue);
        B(at+18,p.ActionId);B(at+19,p.ActionCursor);B(at+20,p.CardAttack);B(at+21,p.CardDefense);B(at+22,p.Mode);B(at+23,p.DefenseScale);
        B(at+24,p.Control);B(at+25,p.StatusCounter);B(at+27,p.FavoriteCardStyle);B(at+28,p.OriginalRosterIndex);B(at+29,p.ActionMetadata);B(at+30,p.ActionScale);B(at+32,p.QueuedCardId);
    }
    public (int Attack,int Defense,int Style,int AttackRng,int DefenseRng,int Flags,int Count,int First,int Second) Card(ushort attack,ushort defense,bool moon=false)
    {
        W(0x2F,attack);W(0x31,defense);B(0xC35,64|(moon?8:0));PrepareSupportItems();
        return(B(0x14D8),B(0x14D9),B(0x14DA),W(0x2F),W(0x31),B(0xC35),B(0x1B2),B(0x100),B(0x102));
    }
    public BattleRecord Template(byte attack,byte defense,byte mode)
    {
        for(var i=0;i<32;i++)B(0x1400+i,data.ReadByte(0x1D8BDC+i));
        return new(){SlotFlags=(byte)B(0x1400),CardId=(byte)B(0x1401),QueuedCardId=(byte)B(0x1401),Level=(byte)B(0x1402),CurrentHp=W(0x1403),CurrentKi=W(0x1405),
            BaseBattlePower=memory.ReadLong(0x1407),MaxHp=W(0x140A),MaxKi=W(0x140C),PriorityValue=(byte)B(0x140E),Control=(byte)B(0x1418),
            CardAttack=attack,CardDefense=defense,Mode=mode,FavoriteCardStyle=(byte)B(0x141B),ActionMetadata=(byte)B(0x141D),ActionScale=(byte)B(0x141E)};
    }
    public (bool Helper,int Physical,int PriorityRng,int FinalRng,int Remaining) Select(IReadOnlyList<BattleRecord> players,IReadOnlyList<BattleRecord> enemies,IReadOnlyList<int> formation,byte attack,byte defense,byte mode,int target,ushort seed,bool forced=false)
    {
        for(var i=0;i<players.Count;i++)Record(0xB00+i*32,players[i]);
        for(var i=0;i<enemies.Count;i++)Record(0xE00+formation[i]*32,enemies[i]);
        W(0x2F,seed);B(0x14D8,attack);B(0x14D9,defense);B(0x14DA,mode);B(0x14ED,forced?0x82:0);B(0xC73,target*32);
        B(0x1B2,1);B(0x100,18);B(0x101,128);
        var at=new OriginalBattleSelectionPolicy(data,memory,Divide).SelectPriority();var rng=W(0x2F);
        LoadRecords(at);return(B(0x1401)==83,W(0x14C5)/32,rng,W(0x2F),B(0x1B2));
    }
    public (int Hits,int Rank,int Damage,int Hp,int Flags,int Identity,int Power,bool PlayerCopied,bool PlayerUnchanged) Result(BattleRecord actor,BattleRecord target,int scenario,byte staged,byte latch,byte repeat,int bodyState=0)
    {
        Record(0x1400,actor);Record(0x1440,target);
        var player=new BattleRecord{SlotFlags=192,CardId=1,CurrentHp=456,MaxHp=456,CurrentKi=55,MaxKi=55,ActionId=9,Control=0x83,ActionCursor=3};Record(0xB00,player);
        var before=Enumerable.Range(0,32).Select(i=>B(0xB00+i)).ToArray();
        B(0xB7,0x6B);B(0xEA3,scenario);B(0x14E8,staged);B(0x2F,latch);B(0x14DF,repeat);B(0x15F1,bodyState);
        new OriginalBattleSkillSetup(data,memory).CalculateImmediateResult();var hits=B(0x14CC);var rank=B(0x14CD);var damage=memory.ReadLong(0x14CF);
        // The original graphics program precedes A435. Its effect6B giant
        // branch at1E:B8E7/B976 executes command67 without a hit test.
        // Execute that existing source pose command, rather than pretending
        // the ordinary calculation alone describes the completed effect.
        if ((data.ReadByte(0x0D8200 + target.CardId) & 0x80) != 0)
        {
            var command = Enumerable.Range(0, 3).Select(i => data.ReadByte(0x1EB976+i)).ToArray();
            if (!command.SequenceEqual(new byte[]{0x67,0,0}) ||
                data.ReadByte(0x1EB8E7) != 0x66 || data.ReadByte(0x1EB8E8) != 1 ||
                data.ReadByte(0x1EB8E9) != 0x47)
                throw new InvalidDataException("Unexpected source Yajirobe giant branch.");
            EffectVmPoseCommandExecutor.Execute(command, 0,
                new EffectVmControlState(memory){PortraitRefresh=(_,_)=>{}});
        }
        new OriginalBattleResultApplication(data,memory).Apply();
        var completion=new PcReferenceResourceCompletion(data,memory).ApplyResourcesAndCopyBack();
        return(hits,rank,damage,W(0xE03),B(0xE00),B(0xE01),memory.ReadLong(0xE07),completion.PlayerCopied,before.SequenceEqual(Enumerable.Range(0,32).Select(i=>B(0xB00+i))));
    }
    internal void PrepareSupportItems()
    {
        void Add(int id) { B(0x100 + ((B(0x1B2) * 2) & 255), id); B(0x1B2, B(0x1B2) + 1); }
        if ((B(0xC35) & 8) != 0) Add(0x14);
        B(0x14D8, 0);
        if ((B(0xC35) & 0x40) == 0) return;
        Add(0x12); B(0xC35, B(0xC35) & 0xBF);
        new OriginalBattleCardRefresh(data, memory, Multiply).GenerateCard(0x53);
        W(0x14D8, W(0)); B(0x14DA, B(2));
    }

    private void RemoveItem(int slot)
    {
        B(0x101 + slot, 0);
        for (var i = 0; i < 48; i += 2)
            if (B(0x101 + i) == 0)
            {
                W(0x100 + i, W(0x102 + i)); W(0x102 + i, 0);
                W(0x2BA0 + i, W(0x2BA2 + i)); W(0x2BA2 + i, 0);
            }
        B(0x1B2, B(0x1B2) - 1); if (B(0x1B2) >= 128) B(0x1B2, 0);
    }

    private void LoadRecords(int selected)
    {
        var support = false;
        if (B(0x14ED) != 0x82 && B(0x14D8) != 0)
        {
            var wins = B(4) == 0;
            if (!wins) { W(0, B(3) == 0 ? 0xB14 : 0xE14); B(2, 0x1D); wins = B(0x14D8) >= B(W(0) + selected); }
            if (wins)
            {
                for (var i = 31; i >= 0; i--) B(0x1400 + i, data.ReadByte(0x1D8BDC + i));
                W(0x1414, W(0x14D8)); B(0x1416, B(0x14DA)); B(0x1418, B(0x1418) | B(0xC73) >> 5);
                RemoveItem(((B(0x1B2) - 1) * 2) & 255); B(0x14D8, 0); B(0x14C2, 0); B(3, 0); selected = 0; support = true;
            }
        }
        var enemy = B(3) != 0;
        if (enemy) { B(0x14C2, 1); CopyEnemy(selected); }
        else if (!support) { B(0x14C2, 0); CopyPlayer(selected); }
        var targetOffset = W(enemy ? 0x14C3 : 0x14C5);
        if ((B(0x14C7) & 4) == 0)
        {
            B(0x11, 0); B(0x12, 0); var actor = enemy ? 0x1440 : 0x1400; var control = B(actor + 0x18) & 15;
            if ((B(actor) & 0x10) == 0 && control < 8)
            {
                B(0x11, control);
                if (enemy || control == 7 || B(actor + 1) != 0x53 && B(0xD81) != 0)
                    new OriginalBattleSelectionPolicy(data, memory, Divide).SelectTarget(B(actor + 1));
            }
            var capacity = enemy ? 9 : 5; var found = false;
            for (var attempts = 0; attempts <= capacity; attempts++)
            {
                targetOffset = W(0x11) * 32 & 65535; var target = (enemy ? 0xB00 : 0xE00) + targetOffset;
                if ((B(target) & 0x40) != 0 && (!enemy || B(target + 0x18) >= 128)) { found = true; break; }
                B(0x11, B(0x11) + 1); if (B(0x11) >= capacity) B(0x11, 0);
            }
            if (!found) throw new InvalidDataException("Original selection has no reachable opposing target.");
        }
        if (enemy) { B(0x1412, 0); CopyPlayer(targetOffset); }
        else { B(0x1452, 0); CopyEnemy(targetOffset); }
    }
}
