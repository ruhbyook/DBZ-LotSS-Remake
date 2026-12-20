using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Developer-only projection. PrepareSupport and RemoveItem are copied unchanged
// from OriginalBattleSelection; the PC player does not contain this reference.
public sealed class PcMoonReference(byte[] rom)
{
    private readonly OriginalEffectData data=new(rom);
    private readonly EffectVmMemory memory=new(new byte[0x20000]);
    private int B(int a)=>memory.ReadByte(a);
    private void B(int a,int v)=>memory.WriteByte(a,v);
    private int W(int a)=>memory.ReadWord(a);
    private void W(int a,int v)=>memory.WriteWord(a,v);
    private int Find(int id)=>new OriginalBattleGokuRoster(data,memory).Find(id);
    private void Message(int id)=>new OriginalBattleVisualScript(data,memory).StartSelected(id);
    private void CopyPlayer(int offset){W(0x14C3,offset);for(var i=0;i<32;i++)B(0x1400+i,B(0xB00+offset+i));}
    private void CopyEnemy(int offset){W(0x14C5,offset);for(var i=0;i<32;i++)B(0x1440+i,B(0xE00+offset+i));}
    private void Record(int at,BattleRecord p)
    {
        B(at,p.SlotFlags);B(at+1,p.CardId);B(at+2,p.Level);W(at+3,p.CurrentHp);W(at+5,p.CurrentKi);
        W(at+7,(int)p.BaseBattlePower);B(at+9,(int)(p.BaseBattlePower>>16));W(at+10,p.MaxHp);
        B(at+18,p.ActionId);B(at+24,p.Control);B(at+25,p.StatusCounter);
    }
    public (bool Selected,int Index,int Remaining,bool Pending) Select(IReadOnlyList<BattleRecord> players)
    {
        for(var i=0;i<players.Count;i++)Record(0xB00+32*i,players[i]);
        B(0xC35,8);B(0x1B2,1);B(0x100,20);B(0x101,128);
        var selected=PrepareSupport();return(selected,selected?W(0x14C3)/32:-1,B(0x1B2),(B(0xC35)&8)!=0);
    }
    public (bool Selected,int Flags,int MenuFlags,bool MoonPending,int Remaining,int ActorId,int Action,int Hp,int Ki) Gohan(byte flags,bool moon)
    {
        B(0xC35,flags|(moon?8:0));B(0xC42,0);B(0x1B2,moon?1:0);B(0x100,20);B(0x101,128);
        var selected=PrepareSupport();return(selected,B(0xC35),B(0xC42),(B(0xC35)&8)!=0,B(0x1B2),B(0x1401),B(0x1412),W(0x1403),W(0x1405));
    }
    public (int Identity,int Power,int Hp,int Ki,int Control,int Message,int EnemyHp) Complete(BattleRecord p,byte state,byte latch)
    {
        Record(0xB00,p);Record(0x1400,p);W(0x1443,456);B(0x14EA,state);B(0x2F,latch);
        B(0x1400,p.SlotFlags|2);B(0x1420,p.CardId switch{9=>16,66=>77,_=>p.CardId});B(0xB7,0x5A);
        var message=new OriginalBattleResultApplication(data,memory).Apply();
        var completion=new OriginalBattleCompletion(data,memory);completion.ApplyResourcesAndCopyBack();completion.PreparePostCopyBackProgress();completion.ApplyProgressAndRefresh();
        return(B(0xB01),memory.ReadLong(0xB07),W(0xB03),W(0xB05),B(0xB18),message,W(0xE03));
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
    private bool PrepareSupport()
    {
        int id;
        if ((B(0xC35) & 0x30) == 0x20)
        {
            B(0xC35, 0x30); B(0xC42, B(0xC42) | 0x40);
            for (var i = 31; i >= 0; i--) B(0x1400 + i, data.ReadByte(0x1D9502 + i));
            B(0xB6, 2); id = 0x42;
        }
        else
        {
            if ((B(0xC35) & 8) == 0) return false;
            B(0xC35, B(0xC35) & 0xF7); var actor = Find(9); if (actor == 0xC20) return false;
            CopyPlayer(actor - 0xB00); B(0x11, 0x14); var slot = 32;
            if (B(0x1B2) != 0)
            {
                B(0x10, B(0x1B2)); slot = 0;
                while (B(0x100 + slot) != B(0x11)) { slot += 2; B(0x10, B(0x10) - 1); if (B(0x10) == 0) break; }
            }
            RemoveItem(slot); B(0xB6, 3); id = 0x148; W(0x14E0, id);
        }
        B(0x14C2, 0); Message(id); CopyEnemy(0); return true;
    }
}
