using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private PcSession NewSession()
    {
        var speed=session.TextSpeed;var next=PcSession.New(content);next.SetTextSpeed(speed);return next;
    }
}
