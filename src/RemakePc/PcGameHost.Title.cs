using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private PcTitlePresentation? titlePresentation;
    private PcTitleSequence? titleSequencePresentation;
    private double titleDebt;
    private bool? titleHasSave;
    private int titleSelection;
    private bool titlePrimaryHeld;
    private bool TitleHasSave => titleHasSave ??= Enumerable.Range(1, PcPlayerSaveStore.SlotCount)
        .Any(number => playerSaves.Slot(number).HasSave);
    private bool TitleMenuVisible => titleSequencePresentation is null
        ? content.Data.Title?.Sequence is null
        : titleSequencePresentation.Phase == PcTitleSequencePhase.Flat;
    private void ChooseTitleAction()
    {
        if (titleSelection == 1 && TitleHasSave) OpenSlots(saving: false);
        else StartFromTitle();
    }
    private void SelectTitleAction(bool previous, bool next)
    {
        if (TitleHasSave && (previous || next)) titleSelection = 1 - titleSelection;
    }
    private void ClearGraphicalTitle(){titlePresentation=null;titleSequencePresentation=null;titleDebt=0;titleHasSave=null;titleSelection=0;titlePrimaryHeld=false;}
    private PcTitlePresentation GraphicalTitle=>titlePresentation??=new();
    private void UpdateGraphicalTitle()
    {
        if (TitleMenuVisible)
        {
            SelectTitleAction(Key(KeyboardKey.Left) || Key(KeyboardKey.Up),
                Key(KeyboardKey.Right) || Key(KeyboardKey.Down));
            var area = GamePicture(224);
            var mouse = Raylib.GetMousePosition();
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && Raylib.CheckCollisionPointRec(mouse, area))
            {
                var x = (mouse.X - area.X) * 256 / area.Width;
                var y = (mouse.Y - area.Y) * 224 / area.Height;
                if (y is >= 184 and < 216)
                {
                    if (x >= 128 && !TitleHasSave) return;
                    titleSelection = x >= 128 ? 1 : 0;
                    ChooseTitleAction();
                    return;
                }
            }
        }
        // Logical A/Start use the configurable keyboard/controller mapping.
        // Fixed F9 load remains in the outer input owner.
        AdvanceGraphicalTitle(Raylib.GetFrameTime(),content.Data.Title?.Sequence is null?Key(KeyboardKey.H)||Key(KeyboardKey.Space):Held(KeyboardKey.H)||Held(KeyboardKey.Space));
    }
    private void AdvanceGraphicalTitle(double elapsed,bool start)
    {
        if(!title)return;
        bool pressed = start && !titlePrimaryHeld;
        titlePrimaryHeld = start;
        if (TitleMenuVisible && TitleHasSave)
        {
            if (pressed) { ChooseTitleAction(); return; }
            titleDebt += Math.Clamp(elapsed, 0, .25);
            var flat = titleSequencePresentation?.Flat ?? GraphicalTitle;
            while (titleDebt >= 1d / 60)
            {
                titleDebt -= 1d / 60;
                if (!flat.FlatComponentFinished) flat.Tick();
            }
            return;
        }
        if(content.Data.Title?.Sequence is not null)
        {
            titleSequencePresentation??=new(content.TitleSequence());titleDebt+=Math.Clamp(elapsed,0,.25);
            while(titleDebt>=1d/60)
            {
                titleDebt-=1d/60;
                if(titleSequencePresentation.Tick(start)!=PcTitleSequenceAction.NewGame)continue;
                ChooseTitleAction();return;
            }
            return;
        }
        if(start)
        {ChooseTitleAction();return;}
        if(content.Data.Title is null)return;
        titleDebt+=Math.Clamp(elapsed,0,.25);
        while(titleDebt>=1d/60){titleDebt-=1d/60;GraphicalTitle.Tick();}
    }
    private void StartFromTitle()
    {
        title=false;session=NewSession();ResetAudio();ResetOrders();ClearGraphicalTitle();controllerInput.Suspend();
    }
    private void DrawGraphicalTitle()
    {
        byte[]? picture = null;
        if(content.Data.Title is{Sequence:not null} sequenceArt)
        {
            titleSequencePresentation??=new(content.TitleSequence());
            picture = titleSequencePresentation.RenderForDisplay(sequenceArt);
        }
        else if(content.Data.Title is{} art) picture = PcTitleRenderer.Render(art,GraphicalTitle);
        else Text("Legend of the Super Saiyan",250,290,36);
        if (picture != null)
        {
            if (TitleMenuVisible)
                picture = PcFieldMenuRenderer.ComposeTitleMenu(picture, titleSelection, TitleHasSave);
            DrawGameScreen(picture);
        }
        if (!PcDisplay.Fullscreen && picture == null) DrawTitleHint();
    }
    private void DrawTitleHint()
    {
        var action = TitleMenuVisible ? titleSelection == 1 ? "Continue" : "New Game" : "Skip intro";
        Text($"{KeyboardButtonName(PcKeyboardButton.A)} / {KeyboardButtonName(PcKeyboardButton.Start)}: {action}   F9: Load   Shift+F9: Open save   F4: Mods and editors",30,735,16);
    }
}
