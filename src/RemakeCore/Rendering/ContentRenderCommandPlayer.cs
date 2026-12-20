using DbzLotss.RemakeCore.Content;

namespace DbzLotss.RemakeCore.Rendering;

public static class ContentRenderCommandPlayer
{
    public static void Play(
        ContentActionExecutionResult result,
        ContentAssetResolver assets,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(sink);

        foreach (var command in ContentRenderCommandBuilder.FromActionResult(result, assets))
        {
            sink.Handle(command);
        }
    }

    public static void Play(
        ContentBattleRoundResult result,
        ContentAssetResolver assets,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(sink);

        foreach (var command in ContentRenderCommandBuilder.FromRoundResult(result, assets))
        {
            sink.Handle(command);
        }
    }

    public static void Play(
        ContentBattleLoopResult result,
        ContentAssetResolver assets,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(sink);

        foreach (var command in ContentRenderCommandBuilder.FromLoopResult(result, assets))
        {
            sink.Handle(command);
        }
    }
}
