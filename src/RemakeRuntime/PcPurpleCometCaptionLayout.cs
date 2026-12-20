using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

// Native selection36 has a two-name heading and an overlong translated title.
// This projection moves only already displayed glyphs,including their upper
// halves,and clears the old overflow beside subsequent damage notices.
internal sealed class PcPurpleCometCaptionLayout(IEffectGraphicsData data)
{
    private Dictionary<int,int>? positions;
    internal EffectVmMemory DisplayMemory(EffectVmMemory source)
    {
        var copy=new EffectVmMemory(source.Bytes.ToArray());
        var words=Enumerable.Range(0,1024).Select(i=>(ushort)source.ReadWord(0x3000+i*2)).ToArray();
        var arranged=Arrange(source.Bytes,words);for(var i=0;i<1024;i++)copy.WriteWord(0x3000+i*2,arranged[i]);return copy;
    }
    internal ushort[] Arrange(ReadOnlyMemory<byte> native,ReadOnlyMemory<ushort> tilemap)
    {
        var words=tilemap.ToArray();var before=words.ToArray();var memory=new EffectVmMemory(native.ToArray());
        if(memory.ReadByte(0xD66)!=0x1D)return words;
        for(var row=23;row<=28;row++)for(var column=25;column<32;column++)
        {
            var i=row*32+column;if(Letter(words[i]))words[i]=(ushort)(column==25?0x2836:0x3D40);
        }
        if(memory.ReadWord(0x14E4)!=0x36||(memory.ReadByte(0x71B)&15)==0&&memory.ReadByte(0x71B)>=128)return words;
        if(positions is null)
        {
            var full=new EffectVmMemory(native.ToArray());var runner=new EffectBattleMessages(data,full,sound:_=>{});
            for(var tick=0;runner.Active;tick++)
            {
                if((full.ReadByte(0x71B)&15) is 2 or 3 or 6)break;
                if(tick==4096)throw new InvalidDataException("Comet caption exceeds its page bound.");
                runner.SetInput(0,0);runner.ExecuteTick();full.WriteWord(0x4F,full.ReadWord(0x4F)+1);full.WriteWord(0x51,full.ReadWord(0x51)+1);
            }
            var tokens=new List<int>();var overflow=false;
            for(var row=24;row<=28;row+=2)
            {
                var letters=Enumerable.Range(row*32,32).Where(i=>Letter(full.ReadWord(0x3000+i*2))).ToArray();if(letters.Length==0)continue;
                overflow|=letters.Any(i=>i%32>=25);if(tokens.Count>0)tokens.Add(-1);
                tokens.AddRange(Enumerable.Range(letters[0],letters[^1]-letters[0]+1).Select(i=>Letter(full.ReadWord(0x3000+i*2))?i:-1));
            }
            if(!overflow)return words;
            var map=new Dictionary<int,int>();var x=0;var line=0;
            for(var at=0;at<tokens.Count;)
            {
                if(tokens[at]<0){if(x>0)x++;at++;continue;}
                var end=at;while(end<tokens.Count&&tokens[end]>=0)end++;
                if(x>0&&x+end-at>17){x=0;line++;}
                for(;at<end;at++){if(x==17){x=0;line++;}map[tokens[at]]=24*32+8+line*64+x++;}
            }
            if(line>2||map.Count==0)throw new InvalidDataException("Comet caption does not fit its native window.");positions=map;
        }
        if(!positions.Keys.Any(i=>Letter(before[i])))return words;
        for(var i=0;i<words.Length;i++)memory.WriteWord(0x3000+i*2,words[i]);memory.WriteByte(0x7B4,0);new EffectMessageWindows(data,memory).Redraw();
        for(var i=0;i<words.Length;i++)words[i]=(ushort)memory.ReadWord(0x3000+i*2);
        foreach(var (from,to) in positions)
        {
            if(!Letter(before[from]))continue;words[to]=before[from];
            if(from>=32&&Letter(before[from-32]))words[to-32]=before[from-32];
        }
        return words;
    }
    internal EffectBattleGraphicsResidency ArrangeResidency(EffectBattleGraphicsResidency source)
    {
        var memory=DisplayMemory(source.CreateMemory());var video=source.CreateVideo();var screens=source.CopyScreens();var start=(screens[0]&0x7C)<<9;
        var words=Enumerable.Range(0,1024).Select(i=>(ushort)(video.Vram.Span[(start+i*2)&65535]|video.Vram.Span[(start+i*2+1)&65535]<<8)).ToArray();
        var arranged=Arrange(source.CreateMemory().Bytes,words);var vram=video.Vram.ToArray();for(var i=0;i<1024;i++){vram[(start+i*2)&65535]=(byte)arranged[i];vram[(start+i*2+1)&65535]=(byte)(arranged[i]>>8);}
        return new(memory.Bytes.Span,vram,video.Cgram.Span,video.Oam.Span,video.VramControl,video.VramWordAddress,video.HdmaEnable,video.OamPorts.State,screens,source.CopyTiles());
    }
    private static bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
}

public sealed partial class PcSession
{
    private static void RepairCompletedCometCaption(PcContent content,PcSave state)
    {
        if(state.Battle is not{Presentation:null,NativeGraphicsResidency:{} current,EventCursor:>0} b||b.NativeSkills is null||
            !(b.NativeSkills.GetValueOrDefault(b.EventCursor-1)?.Action==41||b.EventCursor==b.Events.Count&&b.NativeSkills.Values.Any(r=>r.Action==41)))return;
        var data=content.ResolveNativeBattleGraphics(current.ModuleSha256).Data;
        b.NativeGraphicsResidency=PcBattleGraphicsResidency.Capture(current.ModuleSha256,new PcPurpleCometCaptionLayout(data).ArrangeResidency(current.Graphics()));
    }
}
