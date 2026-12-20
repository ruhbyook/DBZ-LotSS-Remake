namespace DbzLotss.RemakeRuntime;

public sealed class PcDialogueArtwork
{
    public byte[] Font { get; set; } = [];
    public byte[] Symbols { get; set; } = [];
    public Dictionary<string, int> Glyphs { get; set; } = [];
    public PcDialogueWindow[] Windows { get; set; } = [];
    public PcDialoguePortrait[] Portraits { get; set; } = [];

    internal static void Validate(PcDialogueArtwork? art)
    {
        if (art is null) return;
        if (art.Font is not { Length: 128 * 192 * 4 } || art.Symbols is not { Length: 128 * 192 * 4 } ||
            art.Glyphs is null || art.Glyphs.Count == 0 || art.Glyphs.Any(item => item.Key.Length is < 1 or > 2 || item.Value is < 0 or > 255) ||
            !art.Glyphs.ContainsKey("?") || !art.Glyphs.ContainsKey("\u201c") || !art.Glyphs.ContainsKey("\u201d") ||
            art.Windows is null || art.Windows.Any(window => window is null) || !art.Windows.Select(window => window.Family).Order().SequenceEqual(new[] { 2, 3 }) ||
            art.Windows.Any(window => window.Pixels is not { Length: 256 * 239 * 4 } ||
                window.TextX is < 0 or > 248 || window.TextY is < 0 or > 231) ||
            art.Portraits is null || art.Portraits.Any(portrait => portrait is null) || art.Portraits.Select(portrait => portrait.Id).Distinct().Count() != art.Portraits.Length ||
            art.Portraits.Any(portrait => portrait.Id is < 0 or > 151 || portrait.Width is < 1 or > 64 ||
                portrait.Height is < 1 or > 64 || portrait.Pixels is null || portrait.Pixels.Length != portrait.Width * portrait.Height * 4))
            throw new InvalidDataException("Invalid native field dialogue artwork.");
    }
}

public sealed record PcDialogueWindow(int Family, int TextX, int TextY, byte[] Pixels);
public sealed record PcDialoguePortrait(int Id, int X, int Y, int Width, int Height, byte[] Pixels);

public static class PcDialogueRenderer
{
    private static PcDialoguePage? RestingPage(PcSession session)
    {
        if(session.State.Dialogue is not {WaitTicks:>0,Operation:>0} state)return null;
        var ops=session.Data.Messages.Single(message=>message.Id==state.Script).Operations;
        return state.Operation<=ops.Length && ops[state.Operation-1] is {Kind:"event",Value:14}
            ? new(null,"Resting...",Family:3) : null;
    }

    public static bool Available(PcSession session) => (session.State.Phase == PcPhase.Field || session.PiccoloTrainingIntroductionActive || PcZarbonDialoguePresentation.Active(session)) &&
        session.Data.DialogueArtwork is not null && (session.VisibleDialoguePage is not null || session.InlineDialogueChoice is not null || RestingPage(session) is not null) &&
        !session.OpeningActive && !session.OpeningHoldingPage && !session.ShopPresentationActive && !session.HealerServiceActive;

    public static byte[] Compose(PcSession session, byte[] field, int choice = 0, long? displayFrame = null)
    {
        if (!Available(session)) return field;
        if(PcIslandCaptionPresentation.Active(session))return PcIslandCaptionPresentation.Compose(session,field);
        if(PcRepeatEscapePresentation.Active(session))return PcRepeatEscapePresentation.Compose(session,field);
        if(PcGuardEscapePresentation.Active(session))return PcGuardEscapePresentation.Compose(session,field);
        if(PcGuardPreviewPresentation.Active(session))return PcGuardPreviewPresentation.Compose(session,field);
        if(PcFinalFormPresentation.Active(session))return PcFinalFormPresentation.Compose(session,field);
        if(PcFirstFriezaTransformPresentation.Active(session))return PcFirstFriezaTransformPresentation.Compose(session,field);
        if(PcFriezaReinforcementPresentation.Active(session))return PcFriezaReinforcementPresentation.Compose(session,field);
        var inline=session.InlineDialogueChoice;
        var resting=RestingPage(session);
        var page=inline is{Kind:25,Pending:false}?inline.Page with{Text=""}:
            session.VisibleDialoguePage??inline?.Page??resting!;
        var training = session.State.Story?.OptionalTraining;
        bool fee = training?.Phase == PcOptionalTrainingPhase.FeeConfirmation && session.State.Dialogue?.Script == 66;
        var output = ComposePage(session, field, page, choice,
            inline?.Kind==25?session.FrameCounter:displayFrame??(session.State.FieldClockOffset is not null?session.FieldDrawClock:session.NailFusionDrawClock),
            continuation:resting is null,
            revealing: session.DialogueTextRevealing, yesNo: session.State.Dialogue?.Choice == 7,
            inlineKind:fee ? 7 : inline is{Kind:25,Pending:true}?null:inline?.Kind);
        if (training is not null) PcFieldMenuRenderer.DrawTrainingHeader(session, output);
        return output;
    }

    // Services can retain their own saved cursor while sharing the original
    // dialogue window, portraits and bitmap text with ordinary conversations.
    public static byte[] ComposePage(PcSession session, byte[] field, PcDialoguePage page,
        int choice = 0, long? displayFrame = null, bool revealing = false, bool yesNo = false,
        bool continuation = true, int? inlineKind = null, PcDialogueWindow? windowOverride = null)
    {
        var art = session.Data.DialogueArtwork!;
        var finalConversation=PcFinalFriezaDialogueRenderer.Active(session);
        var zarbonConversation=PcZarbonDialoguePresentation.Active(session);
        var gokuLanding=PcGokuArrivalRenderer.Active(session);
        var combatConversation=PcFinalFormPresentation.BattleLayoutActive(session)||PcIslandCaptionPresentation.BattleLayoutActive(session)||PcRepeatEscapePresentation.BattleLayoutActive(session)||PcGuardEscapePresentation.BattleLayoutActive(session)||PcGuardPreviewPresentation.Active(session)||finalConversation||zarbonConversation||PcFirstFriezaTransformPresentation.Active(session)||PcFriezaReinforcementPresentation.Active(session);
        var window = windowOverride??(zarbonConversation?PcZarbonDialoguePresentation.CaptionWindow(session):gokuLanding?PcGokuArrivalRenderer.CaptionWindow(session):finalConversation ? PcFinalFriezaDialogueRenderer.CaptionWindow(session) :
            art.Windows.Single(item => item.Family == (page.Family == 2 || page.Family is null && page.Portrait is not null ? 2 : 3)));
        var height = Math.Max(239, field.Length / (256 * 4));
        var result = new byte[256 * height * 4];
        field.CopyTo(result, 0);
        Blit(window.Pixels, 256, 239, 0, 0);
        // Arrival native56 explicitly changes the portrait; these patched
        // family1 pages carry no portrait token of their own.
        var requestedPortrait=gokuLanding&&page.Portrait is null?
            session.State.Story!.Scene!.Step==3?9:session.State.Story.Scene.Step==5?0:page.Portrait:page.Portrait;
        if (session.ResolveFieldDialoguePortrait(requestedPortrait) is { } id && art.Portraits.SingleOrDefault(item => item.Id == id) is { } portrait)
            Blit(portrait.Pixels, portrait.Width, portrait.Height,
                gokuLanding?16:combatConversation ? id is>=53 and<=56||zarbonConversation&&id==30?208:16 : portrait.X, gokuLanding?183:combatConversation ? window.TextY-8 : portrait.Y);
        var completeText=session.CurrentDialoguePage is{} complete && complete.Text.StartsWith(page.Text,StringComparison.Ordinal)
            ? complete.Text : page.Text;
        var guruLayout=session.State.Story?.Guru is not null&&session.Data.GuruNameLegacyContentIdentities.Length>0;
        var fullLayout=(window.Family==2||guruLayout||zarbonConversation)&&!finalConversation&&inlineKind is null&&!yesNo ? completeText : null;
        var (x, y) = Text(page.Text, window.TextX, window.TextY,fullLayout,zarbonConversation?200:232);
        // A translated line can fit exactly while leaving no cell for its
        // continue arrow. Use the next available native text row.
        if((guruLayout||zarbonConversation)&&x+8>(zarbonConversation?200:232)){x=window.TextX;y+=16;}
        var arrow = 0x129 + (int)(((displayFrame ?? session.State.Ticks) >> 3) & 1);
        if (!revealing && continuation)
        {
            if (inlineKind is{} kind)
            {
                // 01:DA96 redraws the gravity value in this same window.
                // It is a numeric selector, without a YES/NO or continue cursor.
                if(kind==45)return result;
                if(kind==25)
                {
                    // 01:D54C/25 owns a fixed tile cursor, even when the
                    // patched question has no translated YES/NO labels.
                    var position=(session.Data.FieldMenuArtwork?.NamekHealingCards?.LowerCursor??0x668)+choice*128;
                    Glyph(art.Symbols,0x127+(arrow-0x129),(position/2%32)*8,(position/64)*8-1);
                    return result;
                }
                var options=kind==31?new[]{"Fusion","Dende"}:new[]{"YES","NO"};
                var lines=page.Text.Split('\n');
                var anchor=lines.Select(line=>line.IndexOf(options[0],StringComparison.OrdinalIgnoreCase)).First(column=>column>=0);
                for(var row=0;row<lines.Length;row++)
                {
                    var column=lines[row].IndexOf(options[choice],StringComparison.OrdinalIgnoreCase);
                    if(column<0)continue;
                    // Source options remain in their original vertical text positions.
                    Glyph(art.Symbols,0x127+(arrow-0x129),window.TextX+anchor*8-8,window.TextY+row*16);
                    break;
                }
            }
            else if (yesNo)
            {
                int row = session.State.ModEvent != null ? window.TextY + 32 : 223;
                if(session.Responses is {Length:>0} options)
                {
                    Text($"{choice+1}/{options.Length} {options[choice].Text}",window.TextX+8,row);
                    Glyph(art.Symbols,arrow,window.TextX-2,row);
                }
                else
                {
                    Text("Yes    No", 128, row);
                    Glyph(art.Symbols, arrow, choice == 0 ? 112 : 168, row);
                }
            }
            else Glyph(art.Symbols, arrow, x, y);
        }
        return result;

        int GlyphLength(string text,int at)
        {
            if(text.AsSpan(at).StartsWith("[glyph:")&&at+10<=text.Length&&text[at+9]==']')return 10;
            return at+1<text.Length&&art.Glyphs.ContainsKey(text.Substring(at,2))?2:1;
        }
        bool OverlongLine(string text,int columns)
        {
            var cells=0;
            for(var at=0;at<text.Length;)
            {if(text[at]=='\n'){cells=0;at++;continue;}if(++cells>columns)return true;at+=GlyphLength(text,at);}
            return false;
        }
        (int X, int Y) Text(string text, int startX, int startY,string? completeLayout=null,int right=232)
        {
            var layout=completeLayout??text;
            var wrap=completeLayout is not null&&OverlongLine(layout,(right-startX)/8);
            var at = 0;
            var x = startX;
            var y = startY;
            while (at < text.Length)
            {
                if(wrap&&char.IsWhiteSpace(text[at]))
                {
                    var next=at;while(next<layout.Length&&char.IsWhiteSpace(layout[next]))next++;
                    var cells=0;for(var token=next;token<layout.Length&&!char.IsWhiteSpace(layout[token]);token+=GlyphLength(layout,token))cells++;
                    if(x>startX&&next<layout.Length)
                    {if(x+8+cells*8>right){x=startX;y+=16;}else x+=8;}
                    do{at++;}while(at<text.Length&&char.IsWhiteSpace(text[at]));continue;
                }
                if (text[at] == '\n') { x = startX; y += 16; at++; continue; }
                var length = GlyphLength(layout,at);
                if(at+length>text.Length)break;
                if(wrap&&x+8>right){x=startX;y+=16;}
                var key = text.Substring(at, length);
                var tile = art.Glyphs.GetValueOrDefault(key, art.Glyphs["?"]);
                if (text.AsSpan(at).StartsWith("[glyph:") && at + 10 <= text.Length && text[at + 9] == ']')
                {
                    tile = Convert.ToInt32(text.Substring(at + 7, 2), 16);
                    length = 10;
                }
                if (tile is >= 0xA0 and < 0xE8)
                {
                    Glyph(art.Font, tile < 0xD2 ? 0x40 : 0x41, x, y - 8);
                    tile -= tile < 0xB9 ? 0x97 : tile < 0xD2 ? 0x70 : tile < 0xD7 ? 0xB5 : 0x7A;
                }
                Glyph(art.Font, tile, x, y);
                x += 8;
                at += length;
            }
            if(wrap&&x+8>right){x=startX;y+=16;}
            return (x, y);
        }

        void Glyph(byte[] atlas, int tile, int left, int top)
        {
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
                Pixel(atlas, ((tile / 16 * 8 + y) * 128 + tile % 16 * 8 + x) * 4, left + x, top + y);
        }

        void Blit(byte[] pixels, int width, int rows, int left, int top)
        {
            for (var y = 0; y < rows; y++)
            for (var x = 0; x < width; x++) Pixel(pixels, (y * width + x) * 4, left + x, top + y);
        }

        void Pixel(byte[] pixels, int source, int x, int y)
        {
            if ((uint)x < 256 && (uint)y < height && pixels[source + 3] != 0)
                pixels.AsSpan(source, 4).CopyTo(result.AsSpan((y * 256 + x) * 4, 4));
        }
    }
}
