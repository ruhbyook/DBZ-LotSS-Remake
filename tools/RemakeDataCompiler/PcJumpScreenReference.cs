using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;

public static class PcJumpScreenReference
{
    // Offline full original training-frame observer, never part of the player.
    public static object Run(byte[] rom,PcSession game,int card,string output)
    {
        var data=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory(new byte[65536],new byte[512],new byte[544]);
        m.WriteByte(0x24,4);m.WriteByte(0x25,2);m.WriteByte(0x61,2);m.WriteByte(0x1D6,128);m.WriteByte(0x1E7,2);m.WriteByte(0x1A0,7);m.WriteByte(0xEA3,26);m.WriteByte(0xEA0,1);m.WriteByte(0x1BB,1);m.WriteByte(0x1DB,game.State.KingKaiStage);m.WriteByte(0x1E2,0);
        Write(0xB00,game.State.Party[0],false);Write(0xE00,game.State.Battle!.Enemies[0],true);m.WriteByte(0xB00,192);m.WriteByte(0xE00,64);m.WriteByte(0xB18,128);m.WriteByte(0xB1C,0);m.WriteByte(0xE18,0);m.WriteByte(0xE1C,85);m.WriteByte(0x1648,128);
        var chosen=game.State.Hand[card];m.WriteByte(0xB14,chosen.Attack);m.WriteByte(0xB15,chosen.Defense);m.WriteByte(0xB16,chosen.Style);
        m.WriteWord(0x2F,game.State.AttackRandom);m.WriteWord(0x31,game.State.DefenseRandom);m.WriteWord(0x4F,(ushort)game.State.Ticks);m.WriteWord(0x51,game.FrameCounter);
        var screens=new byte[4];var tiles=new byte[4];var scroll=new ushort[8];byte latch=0,mask=0,objects=0,brightness=15;
        void Observe(OriginalVideoRegisterWrite w){var a=w.Address;var v=w.Value;if(a is >=0x2107 and <=0x210A)screens[a-0x2107]=v;else if(a is 0x210B or 0x210C){var i=(a-0x210B)*2;tiles[i]=(byte)(v&7);tiles[i+1]=(byte)(v>>4&7);}else if(a is >=0x210D and <=0x2114){var i=a-0x210D;scroll[i]=(ushort)((v<<8)|(i%2==0?(latch&~7)|(scroll[i]>>8&7):latch));latch=v;}else if(a==0x212C)mask=v;else if(a==0x2101)objects=v;else if(a==0x2100)brightness=(byte)((v&128)!=0?0:v&15);}
        foreach(var w in new PcJumpSceneEntryReference(data,m,video).Initialize(128))Observe(w);
        var frame=new OriginalRetainedBattleFrame(data,graphics,m,video,new OriginalDivisionRegisters(0));var seen=new HashSet<string>();var notes=new List<object>();
        for(var tick=0;tick<600&&m.ReadByte(0x24)==4;tick++){
            var result=frame.Begin(0,0,_=>true);foreach(var w in result.RegisterWrites)Observe(w);
            if(frame.Stage==OriginalRetainedFrameStage.WaitingForScanline)foreach(var w in frame.ObserveScanline(200).RegisterWrites)Observe(w);
            var key=$"{m.ReadByte(0xB6)}-{m.ReadByte(0xAB)}-{m.ReadByte(0x71B)}-{m.ReadWord(0x14E4)}";
            if(seen.Add(key)||tick is 60 or 120 or 180){
                var display=new OriginalTrainingDisplay(Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],scroll[i*2],scroll[i*2+1])).ToArray(),mask,objects,video.HdmaEnable,brightness,new[]{0xAE,0xAF,0xB3,0xB4,0xB5}.Select(a=>(byte)m.ReadByte(a)).ToArray());
                File.WriteAllBytes(Path.Combine(output,$"source-{tick:D4}.rgba"),OriginalTrainingRenderer.Render(data,video,PcJumpSceneEntryReference.HdmaSetup(),display));
                notes.Add(new{Tick=tick,Key=key,PlanetHp=m.ReadWord(0xE03),PlayerHp=m.ReadWord(0xB03),MainMasks=new[]{m.ReadByte(0xB3),m.ReadByte(0xB4),m.ReadByte(0xB5)}});
            }
        }
        File.WriteAllText(Path.Combine(output,"source-screen-notes.json"),JsonSerializer.Serialize(notes,new JsonSerializerOptions{WriteIndented=true}));return new{Passed=true,Frames=m.ReadWord(0x4F),Snapshots=notes.Count};
        void Write(int at,PcFighter f,bool enemy){var p=f.ToRecord(game.Data);m.WriteByte(at,p.SlotFlags);m.WriteByte(at+1,p.CardId);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.CurrentHp);m.WriteWord(at+5,p.CurrentKi);m.WriteWord(at+7,(int)p.BaseBattlePower);m.WriteByte(at+9,(int)(p.BaseBattlePower>>16));m.WriteWord(at+10,p.MaxHp);m.WriteWord(at+12,p.MaxKi);m.WriteByte(at+19,p.ActionCursor);m.WriteByte(at+20,p.CardAttack);m.WriteByte(at+21,p.CardDefense);m.WriteByte(at+22,p.Mode);m.WriteByte(at+25,p.StatusCounter);m.WriteByte(at+27,p.FavoriteCardStyle);m.WriteByte(at+28,enemy?85:0);}
    }
}
