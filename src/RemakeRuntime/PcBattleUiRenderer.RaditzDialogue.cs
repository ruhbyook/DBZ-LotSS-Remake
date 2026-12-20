using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;
public static partial class PcBattleUiRenderer
{
    // Native bottom window20 and its actual alternating source portraits. The
    // parent renderer supplies the planning arena without selectable menus.
    public static byte[] ComposeRaditzDialogue(PcSession game,byte[] frame,bool includeText=true)
    {
        if(game.State.Battle?.RaditzDialogue is not{} n)return frame;
        if(frame.Length!=Width*Height*4)throw new ArgumentException("Invalid battle dialogue surface.");
        var art=game.Data.BattleUi!.RaditzDialogue!;var data=new EffectGraphicsData(art.Resources);var memory=RaditzDisplayMemory(data,n);
        var runner=new EffectBattleMessages(data,memory,sound:_=>{});
        if(runner.PendingGate?.Kind is EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation)
        {
            // Idle native4F updates only the displayed arrow. This clone is
            // never written back to the gameplay/save owner.
            memory.WriteWord(0x4F,unchecked((ushort)game.State.Ticks));runner.SetInput(0,0);runner.ExecuteTick();
        }
        var result=(byte[])frame.Clone();var words=Enumerable.Range(0,1024).Select(i=>(ushort)memory.ReadWord(0x3000+i*2)).ToArray();
        ReflowRaditzCaption(data,n,memory,words);
        if(!includeText)for(var i=0;i<words.Length;i++)if((words[i]&0xFC00)==0x2400&&(words[i]&1023)!=0||(words[i]&1023) is 0x129 or 0x12A)words[i]=i%32 is>=7 and<25?(ushort)0x2801:(ushort)0x3D40;
        Rasterize(game.Data.BattleUi!,words,result);
        if(n.LoadedPortrait is{} id&&memory.ReadByte(0xD00)>=128)
        {
            var sprite=art.Portraits[id];var x0=memory.ReadByte(0xD03)+sprite.OriginX;var y0=memory.ReadByte(0xD02)-1+sprite.OriginY;
            for(var y=0;y<sprite.Height;y++)for(var x=0;x<sprite.Width;x++)
            {
                var dx=x0+x;var dy=y0+y;if((uint)dx>=Width||(uint)dy>=Height)continue;
                var at=(y*sprite.Width+x)*4;if(sprite.Pixels[at+3]!=0)sprite.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*Width+dx)*4,4));
            }
        }
        return result;
    }
    private sealed class RaditzDisplayState(IEffectGraphicsData data,PcRaditzDialogueState owner)
    {
        public EffectVmMemory Memory {get;}=PcRaditzDialogueState.Start(data,owner.Script,owner.Speed);
        public int Steps {get;set;}
        public int? Portrait;
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PcRaditzDialogueState,RaditzDisplayState> RaditzDisplays=new();
    private static EffectVmMemory RaditzDisplayMemory(IEffectGraphicsData data,PcRaditzDialogueState owner)
    {
        var display=RaditzDisplays.GetValue(owner,n=>new(data,n));
        while(display.Steps<owner.Timeline.Length)
        {
            var step=owner.Timeline[display.Steps++];var m=display.Memory;
            var gate=new EffectBattleMessages(data,m,sound:_=>{}).PendingGate;
            PcRaditzDialogueState.Execute(data,m,owner.Script,owner.StartTicks+step.Frame,step.Confirm,step.Cancel,ref display.Portrait);
            if(gate?.Kind is not(EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation)||(step.Confirm|step.Cancel)<128)continue;
            // The original clear touches only its declared window. Translated
            // overflow outside it must not survive into the following page.
            var blank=new EffectVmMemory(m.Bytes.Span.ToArray());new EffectMessageWindows(data,blank).PrepareDialogue();new EffectMessageWindows(data,blank).Redraw();
            for(var i=0;i<1024;i++)
            {
                var word=m.ReadWord(0x3000+i*2);
                if((i%32<7||i%32>=25)&&((word&0xFC00)==0x2400&&(word&1023)!=0||(word&1023) is 0x129 or 0x12A))m.WriteWord(0x3000+i*2,blank.ReadWord(0x3000+i*2));
            }
        }
        var result=owner.Memory();for(var i=0;i<2048;i+=2)result.WriteWord(0x3000+i,display.Memory.ReadWord(0x3000+i));return result;
    }
    // Resolve the complete current native page on private scratch so a word's
    // destination is fixed before its first glyph is revealed. Gameplay keeps
    // the original text, message cursor, input gates and saved timing.
    private static void ReflowRaditzCaption(IEffectGraphicsData data,PcRaditzDialogueState owner,EffectVmMemory current,ushort[] words)
    {
        var full=new EffectVmMemory(current.Bytes.Span.ToArray());var portrait=owner.LoadedPortrait;
        for(var tick=0;tick<8192;tick++)
        {
            var gate=new EffectBattleMessages(data,full,sound:_=>{}).PendingGate;
            if(gate?.Kind is EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation)break;
            if(full.ReadByte(0x71B)<128)return;
            PcRaditzDialogueState.Execute(data,full,owner.Script,owner.StartTicks+owner.Frames+tick,0,0,ref portrait);
            if(tick==8191)throw new InvalidDataException("Raditz caption preview exceeded its page bound.");
        }
        bool Letter(ushort word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
        var first=full.ReadWord(0x721)/2/32;var rows=new List<List<int>>();var overflow=false;
        for(var row=first;row<30;row+=2)
        {
            var letters=Enumerable.Range(row*32,32).Where(i=>Letter((ushort)full.ReadWord(0x3000+i*2))).ToArray();
            if(letters.Length==0)continue;
            overflow|=letters.Any(i=>i%32<7||i%32>=25);
            rows.Add(Enumerable.Range(letters[0],letters[^1]-letters[0]+1).ToList());
        }
        if(!overflow)return;
        var tokens=new List<int>();
        foreach(var row in rows){if(tokens.Count>0)tokens.Add(-1);tokens.AddRange(row.Select(i=>Letter((ushort)full.ReadWord(0x3000+i*2))?i:-1));}
        var positions=new Dictionary<int,int>();var x=0;var y=0;
        for(var at=0;at<tokens.Count;)
        {
            if(tokens[at]<0){if(x>0)x++;at++;continue;}
            var end=at;while(end<tokens.Count&&tokens[end]>=0)end++;var length=end-at;
            if(x>0&&x+length>18){x=0;y++;}
            for(;at<end;at++){if(x==18){x=0;y++;}positions[tokens[at]]=(first+y*2)*32+7+x++;}
        }
        var arrowX=x;var arrowY=y;if(arrowX==18){arrowX=0;arrowY++;}
        var extra=Math.Max(0,arrowY-2);var top=22-extra*2;
        if(top<0)return;
        var blank=new EffectVmMemory(current.Bytes.Span.ToArray());new EffectMessageWindows(data,blank).PrepareDialogue();new EffectMessageWindows(data,blank).DrawBorder(0x58C-extra*0x80,20,8+extra*2);
        var original=(ushort[])words.Clone();
        for(var row=top;row<30;row++)for(var col=6;col<26;col++)words[row*32+col]=(ushort)blank.ReadWord(0x3000+(row*32+col)*2);
        for(var i=0;i<words.Length;i++)if(Letter(words[i])||(words[i]&1023) is 0x129 or 0x12A)words[i]=(ushort)blank.ReadWord(0x3000+i*2);
        foreach(var (from,to) in positions)
        {
            if(!Letter(original[from]))continue;var target=to-extra*64;words[target]=original[from];
            if(from>=32&&Letter(original[from-32]))words[target-32]=original[from-32];
        }
        var arrow=original.FirstOrDefault(w=>(w&1023) is 0x129 or 0x12A);
        if(arrow!=0)words[(first+(arrowY-extra)*2)*32+7+arrowX]=arrow;
    }
}
