using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCaveImpact(PcContent content,string sourceChecks,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var futures=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var save=File.ReadAllText(Path.Combine(sourceChecks,"impact.pcsave.json"));var g=PcSession.Restore(content,save);
        var expected=File.ReadAllBytes(Path.Combine(sourceChecks,"source-impact.rgba"));
        var pixels=PcFieldRenderer.Render(g,showNpcs:false);
        Check(g.State.CaveBoulder is{Frozen:true,ImpactVisible:true},"Captured crushed pose is active.");
        Check(pixels.SequenceEqual(expected),"Installed crushed pose differs from the original source sprite raster.");
        File.WriteAllBytes(Path.Combine(output,"installed-impact.rgba"),pixels);
        while(g.NamekCaveBoulderActive)
        {
            Check(futures<2000,"Crushed cave state must release control.");
            var copy=PcSession.Restore(content,g.Save());g.TickNamekCaveBoulder(0,-1);copy.TickNamekCaveBoulder(0,-1);
            Check(g.Save()==copy.Save(),"Installed impact saved future differs.");
            Check(PcFieldRenderer.Render(g).SequenceEqual(PcFieldRenderer.Render(copy)),"Installed impact saved raster future differs.");futures++;
        }
        Check(g.State.CaveBoulder is{Passed:true,Frozen:false,ImpactVisible:false},"Installed player recovers and passes the boulder.");
        return new{Passed=true,Checks=checks,SavedFutures=futures,SourceRasterSha256=Convert.ToHexString(SHA256.HashData(pixels)),NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false};
    }
}
