using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcSuperSaiyanPortraitChecks
{
    internal static object Run(PcContent content,string directory)
    {
        var root=Path.GetFullPath(directory);var original=Path.Combine(root,"actual-ssj-full-source");
        var sourceBytes=File.ReadAllBytes(Path.Combine(original,"report.json"));
        if(Convert.ToHexString(SHA256.HashData(sourceBytes))!="BB40FD4AE2CE3915F0A0132A3129E112391C022C77B36176121B0A31F447ABD3")throw new InvalidDataException("Changed original Super Saiyan capture manifest.");
        using var report=JsonDocument.Parse(sourceBytes);
        var source=report.RootElement;
        if(!source.GetProperty("passed").GetBoolean()||source.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||source.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original Super Saiyan authority.");
        var sourceRows=source.GetProperty("rows").EnumerateArray().ToDictionary(v=>v.GetProperty("frame").GetInt32(),v=>v.Clone());
        var inputs=source.GetProperty("inputs").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
        var nativeBytes=File.ReadAllBytes(Path.Combine(root,"ssj-probe-native-3/effect-start.pcsave.json"));
        if(Convert.ToHexString(SHA256.HashData(nativeBytes))!="B245C8988B9E2BC0135E35F8D05365F595C7CBC93A589A1310B67F999899A720")throw new InvalidDataException("Changed retained native transformation fixture.");
        var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(nativeBytes));
        var pictures=0;var exact=0;var wholeDifferent=0;var confirmations=0;
        if(game.State.Battle?.Presentation is not{SuperSaiyanTrack:not null,Frame:0}||game.ActiveSuperSaiyan?.KnockoutMask!=5)throw new InvalidDataException("Use the retained declared transformation picture fixture.");
        for(var f=4138;f<=4681&&game.BattlePresentationActive;f++)
        {
            var expected=File.ReadAllBytes(Path.Combine(original,$"frame{f:0000}.argb32"));
            if(!Convert.ToHexString(SHA256.HashData(expected)).Equals(sourceRows[f].GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original transformation picture.");
            var picture=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));var differences=0;var all=0;
            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
            {
                var at=(y*256+x)*4;var different=(expected[at]>>3)!=(picture[at+2]>>3)||(expected[at+1]>>3)!=(picture[at+1]>>3)||(expected[at+2]>>3)!=(picture[at]>>3);
                if(different){all++;if(x>=208&&y>=167)differences++;}
            }
            pictures++;if(differences==0)exact++;wholeDifferent+=all;
            if(inputs[f]==128&&game.SuperSaiyanNeedsConfirmation){game.ConfirmSuperSaiyanCaption();confirmations++;}
            game.TickBattleClock();game.TickMotionAudioRelease();game.TickBattlePresentation();
        }
        if(pictures!=544||exact!=pictures||confirmations!=5||game.BattlePresentationActive)throw new InvalidDataException($"Super Saiyan portrait regression: {exact}/{pictures}, {confirmations} confirmations.");
        return new{Passed=true,Scope="Original lower-right band through the real transformation and five captions",SourcePictures=pictures,ExactRightBandPictures=exact,RightBandPixels=pictures*48*72,OriginalRgb555=true,Confirmations=confirmations,FullSceneDifferentPixels=wholeDifferent,FullSceneParity=false,SourceGraphicsSnapshotsInjected=false,AssistedNativeFixture=true,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
