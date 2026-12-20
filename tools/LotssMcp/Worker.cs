using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Only the supervisor speaks MCP. This private, one-request-at-a-time pipe
// keeps WinForms, Raylib and native stdout away from the protocol stream.
internal static class Worker
{
    internal static readonly BlockingCollection<JsonElement> Requests = new(1);
    internal static readonly string Root = Environment.CurrentDirectory;
    internal static readonly string Mods = Path.Combine(Root, "mods");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal static void Send(object result) => Console.WriteLine("@lotss:" + JsonSerializer.Serialize(result, Json));
    internal static void Fail(Exception error) => Send(new { error = error.GetBaseException().Message });

    [STAThread]
    static int Main(string[] args)
    {
        Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (args.Length != 3 || !File.Exists(Path.Combine(Root, ".lotss-session")))
                throw new InvalidOperationException("Run the MCP supervisor to start a private test session.");
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Directory.CreateDirectory(Mods);
            Task.Run(() =>
            {
                try
                {
                    while (Console.ReadLine() is string line)
                        Requests.Add(JsonSerializer.Deserialize<JsonElement>(line));
                }
                finally { Environment.Exit(0); } // supervisor closed or disconnected
            });
            using var content = Program.LoadGameContent(args[1]);
            if (args[0] == "studio")
            {
                using var studio = new PcModStudio(content, false, true, projectRoot: Mods);
                studio.RunAutomation();
            }
            else if (args[0] == "game")
            {
                string project = args[2];
                if (project.Length > 0) PcModTools.ApplySelected(content, Mods, project);
                using var host = new PcGameHost(content, args[1], saveDirectory:
                    Path.Combine(PcPlayerSaveStore.DefaultDirectory, project.Length == 0 ? "campaign" : "projects", project));
                host.StudioTest = project.Length > 0;
                host.Run();
            }
            else throw new ArgumentException("Expected studio or game.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); Fail(e); return 1; }
    }
}
