using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcPursuitReferenceChecks
{
    public sealed class Route{public string Name{get;set;}="";public ushort InitialAttack{get;set;}public ushort FinalAttack{get;set;}public int[][] Frames{get;set;}=[];}
    public sealed class Root{public Route[] Routes{get;set;}=[];}
    internal static string[] Run(PcContent content,string path)
    {
        var reference=JsonSerializer.Deserialize<Root>(File.ReadAllBytes(path))!;var count=0;
        foreach(var route in reference.Routes)
        {
            var state=new PcNamekPursuitState();var seed=route.InitialAttack;
            foreach(var expected in route.Frames)
            {
                PcNamekPursuit.Step(content.Data.NamekPursuit,state,(ushort)expected[0],ref seed);
                var actual=new[]{state.Counter,state.Hits,state.PlayerX,state.PlayerY,state.EnemyX,state.EnemyY};
                if(!actual.SequenceEqual(expected.Skip(1)))throw new InvalidDataException($"Pursuit source mismatch:{route.Name}/{state.Frames}: actual{string.Join(',',actual)} expected{string.Join(',',expected.Skip(1))}");
                PcNamekPursuit.Validate(state);count++;
            }
            if(!state.Completed||seed!=route.FinalAttack)throw new InvalidDataException($"Pursuit completion/RNG mismatch:{route.Name}/{seed}/{route.FinalAttack}");
        }
        return [$"Independent pursuit matches {count} preserved original frames across neutral,directional and hitless inputs,including exact positions,hits,counter and final RNG; no original CPU executes."];
    }
}
