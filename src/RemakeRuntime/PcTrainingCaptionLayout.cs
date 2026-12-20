using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcTrainingCaptionPlayback? trainingCaptionDisplayOwner;
    private EffectVmMemory? trainingCaptionDisplay;

    // Display-only layout: the native writer and saved text/input clocks remain
    // unchanged. The translated A4 name insertion can exceed window1D's edge.
    internal EffectVmMemory TrainingCaptionDisplayMemory()
    {
        var owner=State.Battle?.Presentation?.TrainingCaption??throw new InvalidOperationException("No training caption.");
        if(ReferenceEquals(owner,trainingCaptionDisplayOwner))return trainingCaptionDisplay!;
        var current=new EffectVmMemory(owner.Memory.AsSpan().ToArray());
        trainingCaptionDisplayOwner=owner;trainingCaptionDisplay=current;
        if(owner.Script!=0xA4)return current;
        var data=BattleResultMessageData();var full=new EffectVmMemory(owner.Memory.AsSpan().ToArray());
        var runner=new EffectBattleMessages(data,full,sound:_=>{});
        for(var tick=0;tick<4096;tick++)
        {
            // Phase6 holds the completed timed page. Advancing its preview
            // to expiry would discard wrapping while the player still sees it.
            if((full.ReadByte(0x71B)&7) is 2 or 3 or 6)break;
            if(!runner.Active)
            {
                // The native close clears its interior, leaving translated
                // overflow beyond the window. Restore only that expired edge.
                for(var y=23;y<=28;y++)for(var edge=25;edge<32;edge++)
                {
                    var at=0x3000+(y*32+edge)*2;var word=current.ReadWord(at);
                    if((word&0xFC00)==0x2400&&(word&1023)!=0)current.WriteWord(at,Data.BattleUi!.CombatTiles[y*32+edge]);
                }
                return current;
            }
            runner.SetInput(0,0);runner.ExecuteTick();full.WriteWord(0x4F,full.ReadWord(0x4F)+1);full.WriteWord(0x51,full.ReadWord(0x51)+1);
            if(tick==4095)throw new InvalidDataException("Training caption layout exceeded its page bound.");
        }
        bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
        var first=full.ReadWord(0x721)/2;var column=first%32;var row=first/32;var width=25-column;
        var lines=new List<int[]>();var overflow=false;
        for(var y=row;y<28;y+=2)
        {
            var letters=Enumerable.Range(y*32,32).Where(i=>Letter(full.ReadWord(0x3000+i*2))).ToArray();if(letters.Length==0)continue;
            overflow|=letters.Any(i=>i%32<column||i%32>=25);lines.Add(Enumerable.Range(letters[0],letters[^1]-letters[0]+1).ToArray());
        }
        if(!overflow)return current;
        // Resolve full words before their first glyph appears, so lettering
        // never jumps when an inserted name or final word is still revealing.
        var tokens=new List<int>();
        foreach(var line in lines){if(tokens.Count>0)tokens.Add(-1);tokens.AddRange(line.Select(i=>Letter(full.ReadWord(0x3000+i*2))?i:-1));}
        var destinations=new Dictionary<int,int>();var x=0;var lineNumber=0;
        for(var at=0;at<tokens.Count;)
        {
            if(tokens[at]<0){if(x>0)x++;at++;continue;}
            var end=at;while(end<tokens.Count&&tokens[end]>=0)end++;
            if(x>0&&x+end-at>width){x=0;lineNumber++;}
            for(;at<end;at++){if(x==width){x=0;lineNumber++;}destinations[tokens[at]]=first+lineNumber*64+x++;}
        }
        if(row+lineNumber*2>=28)throw new InvalidDataException("Training encouragement exceeds its native window.");
        var original=Enumerable.Range(0,1024).Select(i=>(ushort)current.ReadWord(0x3000+i*2)).ToArray();
        // No lettering precedes the source's opening animation. Leave those
        // border-only pictures exact; rebuild its fully opened border only
        // once a translated glyph could have overwritten the right edge.
        if(!original.Any(w=>Letter(w)))return current;
        new EffectMessageWindows(data,current).Redraw();
        for(var i=0;i<original.Length;i++)
            if(Letter(original[i])||(original[i]&1023) is 0x129 or 0x12A)
                current.WriteWord(0x3000+i*2,Data.BattleUi!.CombatTiles[i]);
        foreach(var (from,to) in destinations)
        {
            if(!Letter(original[from]))continue;current.WriteWord(0x3000+to*2,original[from]);
            if(from>=32&&Letter(original[from-32]))current.WriteWord(0x3000+(to-32)*2,original[from-32]);
        }
        var arrow=original.FirstOrDefault(w=>(w&1023) is 0x129 or 0x12A);
        if(arrow!=0){if(x==width){x=0;lineNumber++;}current.WriteWord(0x3000+(first+lineNumber*64+x)*2,arrow);}
        return current;
    }
}
