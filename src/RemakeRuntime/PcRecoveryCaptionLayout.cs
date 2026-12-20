using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattleGraphicsResidency? recoveryCaptionDisplayOwner;
    private EffectBattleGraphicsResidency? recoveryCaptionDisplay;
    private Dictionary<int,int>? recoveryCaptionPositions;

    // Scene1E's translated137 caption crosses window1D's right edge. Reflow
    // private display copies only: the source writer, timers and saves retain
    // their original values. Also remove the overflow left beside notice65.
    internal EffectBattleGraphicsResidency RecoveryCaptionDisplayGraphics(PcBattleRecovery owner)
    {
        var native=owner.Native??throw new InvalidOperationException("No recovery graphics.");
        if(ReferenceEquals(native,recoveryCaptionDisplayOwner))return recoveryCaptionDisplay!;
        var graphics=native.Graphics();var memory=graphics.CreateMemory();
        recoveryCaptionDisplayOwner=native;recoveryCaptionDisplay=graphics;
        if(memory.ReadByte(0xD66)!=0x1D||memory.ReadWord(0x14E4) is not(0x137 or 0x65))return graphics;
        var data=BattleResultMessageData();var active=memory.ReadWord(0x14E4)==0x137&&memory.ReadByte(0x71B)>=128&&(memory.ReadByte(0x71B)&15)!=0;
        if(active&&recoveryCaptionPositions is null)
        {
            var full=new EffectVmMemory(native.Memory.ToArray());var runner=new EffectBattleMessages(data,full,sound:_=>{});
            for(var tick=0;tick<4096;tick++)
            {
                if((full.ReadByte(0x71B)&15) is 2 or 3 or 6)break;
                if(!runner.Active)return graphics;
                runner.SetInput(0,0);runner.ExecuteTick();full.WriteWord(0x4F,full.ReadWord(0x4F)+1);full.WriteWord(0x51,full.ReadWord(0x51)+1);
                if(tick==4095)throw new InvalidDataException("Recovery caption exceeds its page bound.");
            }
            var tokens=new List<int>();
            for(var row=24;row<=28;row+=2)
            {
                var letters=Enumerable.Range(row*32,32).Where(i=>RecoveryCaptionLetter(full.ReadWord(0x3000+i*2))).ToArray();if(letters.Length==0)continue;
                if(tokens.Count>0)tokens.Add(-1);
                tokens.AddRange(Enumerable.Range(letters[0],letters[^1]-letters[0]+1).Select(i=>RecoveryCaptionLetter(full.ReadWord(0x3000+i*2))?i:-1));
            }
            var positions=new Dictionary<int,int>();var x=0;var line=0;
            for(var at=0;at<tokens.Count;)
            {
                if(tokens[at]<0){if(x>0)x++;at++;continue;}
                var end=at;while(end<tokens.Count&&tokens[end]>=0)end++;
                if(x>0&&x+end-at>17){x=0;line++;}
                for(;at<end;at++){if(x==17){x=0;line++;}positions[tokens[at]]=24*32+8+line*64+x++;}
            }
            if(line>2||positions.Count==0)throw new InvalidDataException("Recovery power-up caption does not fit its native window.");
            recoveryCaptionPositions=positions;
        }
        var words=Enumerable.Range(0,1024).Select(i=>(ushort)memory.ReadWord(0x3000+i*2)).ToArray();
        Fix(words);for(var i=0;i<words.Length;i++)memory.WriteWord(0x3000+i*2,words[i]);
        var vram=native.Vram.ToArray();var screen=(native.Screens[0]&0x7C)<<9;
        words=Enumerable.Range(0,1024).Select(i=>(ushort)(vram[(screen+i*2)&65535]|vram[(screen+i*2+1)&65535]<<8)).ToArray();
        Fix(words);for(var i=0;i<words.Length;i++){vram[(screen+i*2)&65535]=(byte)words[i];vram[(screen+i*2+1)&65535]=(byte)(words[i]>>8);}
        return recoveryCaptionDisplay=new(memory.Bytes.Span,vram,native.Cgram,native.Oam,native.VramControl,native.VramAddress,native.HdmaEnable,native.OamPorts,native.Screens,native.Tiles);

        void Fix(ushort[] original)
        {
            var before=original.ToArray();
            // Old source buffers retain the last letter outside the border
            // even after the next notice redraws its interior.
            for(var row=23;row<=28;row++)for(var column=25;column<32;column++)
            {
                var i=row*32+column;if(RecoveryCaptionLetter(original[i]))original[i]=(ushort)(column==25?0x2836:0x3D40);
            }
            if(!active||recoveryCaptionPositions is null||!recoveryCaptionPositions.Keys.Any(i=>RecoveryCaptionLetter(before[i])))return;
            var scratch=new EffectVmMemory(native.Memory.ToArray());
            for(var i=0;i<original.Length;i++)scratch.WriteWord(0x3000+i*2,original[i]);
            scratch.WriteByte(0x7B4,0);new EffectMessageWindows(data,scratch).Redraw();
            for(var i=0;i<original.Length;i++)original[i]=(ushort)scratch.ReadWord(0x3000+i*2);
            foreach(var (from,to) in recoveryCaptionPositions)
            {
                if(!RecoveryCaptionLetter(before[from]))continue;original[to]=before[from];
                if(from>=32&&RecoveryCaptionLetter(before[from-32]))original[to-32]=before[from-32];
            }
        }
    }
    private static bool RecoveryCaptionLetter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
}
