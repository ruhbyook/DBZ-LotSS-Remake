using System.Globalization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcDialogueReveal
{
    public int Cursor { get; set; }
    public int Pace { get; set; }
    public bool Fast { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte TailTicks { get; set; }
}
public static class PcTextPacing
{
    // Original01:CCE3 draw dispatch;01:CD09 thresholds. Source mode5 is
    // internal immediate service text and is not one of the five user choices.
    public static int Writes(int speed) => speed switch { 0=>3,1=>2,2 or 3 or 4=>1,_=>throw new ArgumentOutOfRangeException(nameof(speed)) };
    public static int Interval(int speed) => speed switch { 0 or 1 or 2=>1,3=>2,4=>4,_=>throw new ArgumentOutOfRangeException(nameof(speed)) };
    public static string Name(int speed) => speed switch { 0=>"Very fast",1=>"Fast",2=>"Normal",3=>"Slow",4=>"Very slow",_=>throw new ArgumentOutOfRangeException(nameof(speed)) };
}
public sealed partial class PcSession
{
    public int TextSpeed => State.TextSpeed ?? 2;
    public void SetTextSpeed(int speed)
    {
        _=PcTextPacing.Writes(speed);
        State.TextSpeed=speed==2?null:(byte)speed;
        if(State.Dialogue?.Reveal is{} reveal){reveal.Pace=0;reveal.Fast=false;}
        if(State.GiftMenu?.Reveal is{} giftReveal){giftReveal.Pace=0;giftReveal.Fast=false;}
        if(State.Story?.Saiyan?.Contact is{Stage:-2} contact){contact.Pace=0;contact.Fast=false;}
        if(State.Story?.Opening?.Caption is{} caption){caption.Pace=0;caption.Fast=false;}
    }
    public bool DialogueTextRevealing => State.Dialogue is{WaitTicks:0,Shop:null,PendingGift:null,UnportedEvent:null,Reveal:{} r}&&CurrentDialoguePage is{} page&&(r.Cursor<page.Text.Length||r.TailTicks>0);
    public PcDialoguePage? VisibleDialoguePage => CurrentDialoguePage is{} p&&State.Dialogue?.Reveal is{} r?p with{Text=p.Text[..VisibleDialogueCursor(p.Text,r.Cursor)]}:CurrentDialoguePage;
    private static bool DialogueGlyphAt(string text,int at)=>at>=0&&at<=text.Length-10&&
        text.AsSpan(at,7).SequenceEqual("[glyph:")&&text[at+9]==']'&&Uri.IsHexDigit(text[at+7])&&Uri.IsHexDigit(text[at+8]);
    private static int DialogueGlyphContaining(string text,int cursor)
    {
        // Legacy saves may point into the ten literal encoding characters.
        // Keep their saved cursor; only presentation hides the unfinished token.
        for(var start=Math.Max(0,cursor-9);start<cursor;start++)
            if(DialogueGlyphAt(text,start)&&cursor<start+10)return start;
        return -1;
    }
    private static int VisibleDialogueCursor(string text,int cursor)
    {var start=DialogueGlyphContaining(text,cursor);return start>=0?start:cursor;}
    private int NextDialogueCursor(string text,int cursor)
    {
        // Source spacing and line controls move the pen without using a glyph write.
        while(cursor<text.Length&&text[cursor]==' ')cursor+=StringInfo.GetNextTextElementLength(text,cursor);
        if(cursor==text.Length)return cursor;
        var start=DialogueGlyphContaining(text,cursor);
        if(start<0&&DialogueGlyphAt(text,cursor))start=cursor;
        // Preserve the existing grapheme boundary if a combining sequence
        // follows the closing bracket; ordinary text retains StringInfo rules.
        cursor=start>=0?start+9+StringInfo.GetNextTextElementLength(text,start+9):
            cursor+(cursor+1<text.Length&&Data.DialogueArtwork?.Glyphs.ContainsKey(text.Substring(cursor,2))==true?2:StringInfo.GetNextTextElementLength(text,cursor));
        while(cursor<text.Length&&text[cursor]==' ')cursor+=StringInfo.GetNextTextElementLength(text,cursor);
        return cursor;
    }
    // Explicit player confirmation, separate from the existing semantic page
    // command used by story continuations/headless service drivers. An early
    // press accelerates this page; it cannot consume the next page or reward.
    public void ConfirmDialogue()
    {
        if(State.Dialogue is{ } d&&(d.WaitTicks>0||d.Shop is not null||d.PendingGift is not null||d.UnportedEvent is not null))
            throw new InvalidOperationException("Finish the current service before confirming text.");
        if(DialogueTextRevealing){var r=State.Dialogue!.Reveal!;r.Fast=true;r.Pace=0;return;}
        AdvanceDialogue();
    }
    public bool DialogueWaitingForConfirmation=>(State.Phase==PcPhase.Field||PcZarbonDialoguePresentation.Active(this))&&!StoryNeedsTicks&&!DialogueTextRevealing&&
        State.Dialogue is{WaitTicks:0,Shop:null,PendingGift:null,UnportedEvent:null}&&InlineDialogueChoice is not{Kind:25}&&
        (CurrentDialoguePage is not null||InlineDialogueChoice is not null);
    public void TickWaitingDialogueClock()
    {
        if(!DialogueWaitingForConfirmation)throw new InvalidOperationException("No waiting field dialogue clock.");
        State.Ticks=checked(State.Ticks+1);
    }
    public void TickDialogueText(bool advanceClock=true)
    {
        if(!DialogueTextRevealing)return;
        var state=State.Dialogue!;var r=state.Reveal!;var text=CurrentDialoguePage!.Text;
        if(advanceClock)State.Ticks++;
        if(r.TailTicks>0){r.TailTicks--;return;}
        var speed=r.Fast?0:TextSpeed;
        if(++r.Pace<PcTextPacing.Interval(speed))return;
        r.Pace=0;
        for(var i=0;i<PcTextPacing.Writes(speed)&&r.Cursor<text.Length;i++)
            r.Cursor=NextDialogueCursor(text,r.Cursor);
        // End control/queued cursor transfer follows the last glyph, independently of text speed.
        if(r.Cursor==text.Length)
            // Message EE's first Bulma page has the shorter native end-control transfer.
            r.TailTicks=State.Story?.Zarbon?.Return is{Phase:PcZarbonReturnPhase.Bulma}&&state.Script==238&&state.Page==0?(byte)4:(byte)6;
    }
    private static void ValidateTextSpeed(PcGameData data,PcSave state)
    {
        if(state.TextSpeed is >4)throw new InvalidDataException("Invalid saved text speed.");
        if(state.Dialogue?.Reveal is not{} r)return;
        var d=state.Dialogue;var page=ResolveDialoguePage(data,d);
        // Display progress is orthogonal to the dialogue's service owner.
        // Food waits and trainer questions can retain a real text page.
        // Existing world/service validators still own their waits/choices.
        if(page is null||state.Story?.Opening is not null||
            r.TailTicks>6||r.TailTicks>0&&r.Cursor!=page.Text.Length||r.Cursor<0||r.Cursor>page.Text.Length||r.Cursor!=page.Text.Length&&!StringInfo.ParseCombiningCharacters(page.Text).Contains(r.Cursor)||
            r.Pace<0||r.Pace>=PcTextPacing.Interval(r.Fast?0:state.TextSpeed??2)||r.Cursor==page.Text.Length&&r.Pace!=0)
            throw new InvalidDataException("Invalid saved dialogue reveal.");
    }
}
