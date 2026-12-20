using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;
public sealed partial class PcFieldMenuArtwork
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcOptionalTrainingArtwork? OptionalTraining { get; set; }
}
public sealed record PcOptionalTrainingArtwork(int[] Grid,int RootCursor)
{
    internal static void Validate(PcFieldMenuArtwork art)
    {
        if(art.OptionalTraining is not{} n)return;
        if(n.Grid is not{Length:9}||n.Grid.Where((p,i)=>p!=0x5CA+i%3*16+i/3*128).Any()||n.RootCursor!=0x5DC||
            !art.Windows.TryGetValue(9,out var lower)||lower!=new PcBattleUiWindow(0x544,28,8,0)||
            !art.Windows.TryGetValue(0x4D,out var header)||header!=new PcBattleUiWindow(0x8C,20,4,0))
            throw new InvalidDataException("Invalid original optional-training menu artwork.");
    }
}
public sealed partial class PcSession
{
    // 03:A3F3/D54F: two root rows. The third old PC choice remains
    // accepted by ChooseOptionalTraining and old saves, but B owns leaving.
    public void UpdateOptionalTrainingMenu(PcFieldMenuInput input)
    {
        var n=State.Story?.OptionalTraining;
        if(!OptionalTrainingMenuActive||n is null||n.Phase is not(PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection))
            throw new InvalidOperationException("No optional-training native menu is active.");
        if(input.Cancel&&!input.Confirm){LeaveOptionalTraining();return;}
        if(n.Phase==PcOptionalTrainingPhase.Root)
        {
            if(n.Selection==2)
            {
                // Preserve old saved Leave intent even for a direct caller.
                if(input.Up)n.Selection=1;else if(input.Down)n.Selection=0;
                if(n.Selection!=2)ResetOptionalTrainingMenuCursor();
                if(input.Confirm)ChooseOptionalTraining(n.Selection);
                return;
            }
            if(input.Up||input.Down){n.Selection^=1;ResetOptionalTrainingMenuCursor();}
            if(input.Confirm)ChooseOptionalTraining(n.Selection);
            return;
        }
        // 03:A526 wraps each physical3x3 coordinate, including vacant cells.
        var column=n.KiSelection%3;var row=n.KiSelection/3;
        if(input.Right)column=(column+1)%3;else if(input.Left)column=(column+2)%3;
        else if(input.Down)row=(row+1)%3;else if(input.Up)row=(row+2)%3;
        var selection=row*3+column;
        if(selection!=n.KiSelection){n.KiSelection=selection;ResetOptionalTrainingMenuCursor();}
        if(input.Confirm&&CanChooseKiActor(n.KiSelection))ChooseKiActor(n.KiSelection);
    }
}
public static partial class PcFieldMenuRenderer
{
    internal static void DrawTrainingHeader(PcSession game, byte[] output)
    {
        if (!OptionalTrainingAvailable(game) || game.State.TrainingAllowance is null) return;
        var words = new ushort[1024];
        TrainingHeader(game, game.Data.FieldMenuArtwork!, output, words);
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!, words, output);
    }

    private static void TrainingHeader(PcSession game, PcFieldMenuArtwork art, byte[] output, ushort[] words)
    {
        DrawPortraits(game,art,output);
        DrawWindow(words,art.Windows[0x4D]);Put(words,0x110,game.Data.BattleUi!.Labels[0x2A]);
        var digits=PcBattleUiNumbers.WordGlyphs(game.State.TrainingAllowance!.Remaining);
        for(var i=0;i<2;i++)
        {
            var at=digits.Length-2+i;words[0x12C/2+i]=(ushort)(0x2400|(at<0?0x80:digits[at]));
        }
    }

    public static bool OptionalTrainingAvailable(PcSession game)=>Available(game)&&game.Data.DialogueArtwork is not null&&game.Data.FieldMenuArtwork!.OptionalTraining is not null&&
        // Old PC saves can retain the third Leave choice. Keep that owner's
        // existing menu until actual input changes or confirms its intent.
        game.State.Story?.OptionalTraining is not{Phase:PcOptionalTrainingPhase.Root,Selection:2};
    public static byte[] ComposeOptionalTraining(PcSession game,byte[] field,long frame)
    {
        var n=game.State.Story?.OptionalTraining;
        if(!OptionalTrainingAvailable(game)||n is null||n.Phase is not(PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection))
            throw new InvalidOperationException("No original training menu is available.");
        var art=game.Data.FieldMenuArtwork!;var source=art.OptionalTraining!;
        var output=n.Phase==PcOptionalTrainingPhase.Root
            ?PcDialogueRenderer.ComposePage(game,field,game.Data.Messages.Single(m=>m.Id==63).Operations.SelectMany(op=>op.Pages??[]).Single(),continuation:false)
            :field.ToArray();
        var words=new ushort[1024];
        TrainingHeader(game, art, output, words);
        // The public frame argument is retained for callers; native cursor
        // residency is the saved D202 paint, never an unsaved wall clock.
        var cursor=n.MenuCursor?.PaintedAt is{} painted?(ushort)((painted&8)==0?0x2927:0x2928):(ushort)0;
        if(n.Phase==PcOptionalTrainingPhase.Root)
        {
            if(cursor!=0)words[(source.RootCursor+n.Selection*0x80)/2]=cursor;
        }
        else
        {
            DrawWindow(words,art.Windows[9]);
            for(var index=0;index<9;index++)
            {
                if(index<game.State.Party.Count&&(game.State.Party[index].ToRecord(game.Data).SlotFlags&64)!=0)
                    Put(words,source.Grid[index]+2,game.Data.BattleUi!.ActorLabels[game.State.Party[index].Id]);
                // 03:A467 writes the original source status marker in every
                // physical cell after drawing eligible labels, including blanks.
                words[source.Grid[index]/2]=0x2532;
            }
            if(cursor!=0)words[(source.Grid[n.KiSelection]-2)/2]=cursor;
        }
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!,words,output);return output;
    }
}
