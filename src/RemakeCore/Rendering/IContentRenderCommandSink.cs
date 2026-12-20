namespace DbzLotss.RemakeCore.Rendering;

public interface IContentRenderCommandSink
{
    void Handle(ContentRenderCommand command);
}
