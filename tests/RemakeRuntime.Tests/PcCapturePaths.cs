using DbzLotss.RemakeRuntime;
internal static class PcCapturePaths
{
    private static readonly string run=Guid.NewGuid().ToString("N");
    internal static string Root(PcContent content,string output)
    {
        var path=Path.Combine(output,"independent-test-states",content.Identity,run);Directory.CreateDirectory(path);return path;
    }
    internal static string State(PcContent content,string output,string name)=>Path.Combine(Root(content,output),name+".pcsave.json");
}
