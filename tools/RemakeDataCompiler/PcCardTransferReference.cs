using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline projection of OriginalBattleEntry.PrepareCardTransfer. The original
// body is retained below with a local adapter for its roster-count dependency.
public sealed class PcCardTransferReference(byte[] rom)
{
    private readonly OriginalEffectData data=new(rom);
    private EffectVmMemory memory=new(new byte[0x20000]);
    private int B(int a)=>memory.ReadByte(a);private void B(int a,int v)=>memory.WriteByte(a,v);
    private int W(int a)=>memory.ReadWord(a);private void W(int a,int v)=>memory.WriteWord(a,v);
    private int Find(int id)=>new OriginalBattleGokuRoster(data,memory).Find(id);
    private int CountEligible()
    {var count=0;for(var at=0xB00;at<0xC20;at+=32)if((B(at)&64)!=0&&B(at+24)>=128)count++;return count;}
    public sealed record Result(byte Mode,byte Persistent,byte[] Controls,byte[] Attack,byte[] Defense,byte[] Styles,int[] CardSlots);
    public Result Prepare(IReadOnlyList<BattleRecord> players,byte clock,byte latch,byte previous)
    {
        memory=new(new byte[0x20000]);B(0x4F,clock);B(0x2F,latch);B(0x14ED,previous);
        for(var i=0;i<players.Count;i++)
        {var p=players[i];var at=0xB00+i*32;B(at,p.SlotFlags);B(at+1,p.CardId);B(at+24,p.Control);B(at+20,p.CardAttack);B(at+21,p.CardDefense);B(at+22,p.Mode);B(at+26,i);B(at+28,p.OriginalRosterIndex);}
        PrepareCardTransfer();
        byte[] Values(int offset)=>Enumerable.Range(0,players.Count).Select(i=>(byte)B(0xB00+i*32+offset)).ToArray();
        return new((byte)B(0x14EB),(byte)B(0x14ED),Values(24),Values(20),Values(21),Values(22),Values(26).Select(v=>(int)v).ToArray());
    }
    public (int State,int Actor) Forced(IReadOnlyList<BattleRecord> players,byte previous)
    {
        if(previous!=129)return(previous,-1);
        for(var i=0;i<players.Count;i++)if((data.ReadByte(0x0D8200+(players[i].CardId&127))&127)==15)return(130,i);
        return(130,-1);
    }
    private void PrepareCardTransfer()
    {
        B(0x14EB, 0); var actor = Find(0x0F);
        if (actor == 0xC20 || B(actor + 1) != 0x50 || B(actor + 0x18) < 128) return;
        W(8, actor - 0xB00); B(0x14EB, data.ReadByte(0x05AD95 + (B(0x4F) & 7)));
        if (B(0x14EB) != 0x80)
        {
            if (B(0x14ED) >= 128) return;
            B(0x14ED, 0x80); if ((B(0x4F) & 3) != 0) B(0x14ED, B(0x14ED) + 1); return;
        }
        W(0, 0xB00); B(2, 0);
        if (CountEligible() >= 2) { B(actor + 0x18, 0); return; }
        var target = 0xB00 + (B(0x2F) & 0x60);
        for (var attempts = 0; attempts < 9; attempts++)
        {
            if (target != actor && (B(target) & 0x40) != 0 && B(target + 0x1C) < 11)
            {
                B(0x14EC, B(target + 1)); B(target + 0x18, 0xF0); W(target + 0x14, W(actor + 0x14));
                B(target + 0x16, B(actor + 0x16)); B(target + 0x1A, B(actor + 0x1A)); B(actor + 0x18, 0); B(0x14EB, 0x83); return;
            }
            target += 32; if (target == 0xC20) target = 0xB00;
        }
        throw new InvalidDataException("Original card transfer has no eligible recipient and would loop indefinitely.");
    }

}
