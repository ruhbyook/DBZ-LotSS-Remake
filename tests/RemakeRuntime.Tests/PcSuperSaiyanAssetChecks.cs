using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcSuperSaiyanAssetChecks
{
    internal static string[] Run(PcContent content,string retained,string output)
    {
        var checks=0;var refused=0;var d=content.Data;var scenes=d.SuperSaiyan!;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Reject(Action edit,Action undo)
        {try{edit();try{PcSuperSaiyanData.Validate(d);}catch(InvalidDataException){refused++;return;}throw new InvalidOperationException("Malformed Super Saiyan data accepted.");}finally{undo();}}
        PcSuperSaiyanData.Validate(d);Check(d.Format=="lotss-pc-content-58"&&scenes.Tracks.Length==381,"Complete source-eligible form/KO domain loads");
        var tracks=scenes.Tracks;var first=tracks[0];var players=scenes.Players;
        void Track(PcSuperSaiyanTrack t)=>Reject(()=>tracks[0]=t,()=>tracks[0]=first);
        Reject(()=>d.SuperSaiyan=null,()=>d.SuperSaiyan=scenes);
        Reject(()=>scenes.Tracks=tracks.Skip(1).ToArray(),()=>scenes.Tracks=tracks);
        Reject(()=>scenes.Players=[0,57,98],()=>scenes.Players=players);
        Track(first with{Player=98});Track(first with{KnockoutMask=0});Track(first with{Clip=d.BattleArtwork!.Skills!.Clips.Length});
        Track(first with{Captions=first.Captions.Skip(1).ToArray()});
        Track(first with{Captions=new string?[first.Captions.Length]});
        Track(first with{Gates=[]});Track(first with{Gates=[new(-1,285)]});Track(first with{Gates=[new(0,284)]});Track(first with{Gates=[first.Gates[0],first.Gates[0]]});
        var wrong=first.Captions.ToArray();wrong[0]=d.Images.First(i=>i.Width!=144||i.Height!=48).Id;Track(first with{Captions=wrong});
        var source=File.ReadAllBytes(retained);var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(source));var saved=game.Save();
        Check(PcSession.Restore(content,saved).Save()==saved,"Retained final battle restores canonically through new content identity");
        Check(game.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle,Transformed:false},"Old final-battle owner is retained");
        File.WriteAllText(PcCapturePaths.State(content,output,"super-saiyan-assets-retained-final"),saved);
        Check(source.SequenceEqual(File.ReadAllBytes(retained)),"Retained source remains read-only");
        var clips=scenes.Tracks.Select(t=>t.Clip).Distinct().Count();var gates=scenes.Tracks.Sum(t=>t.Gates.Length);
        return [$"Super Saiyan assets:{checks} checks,{refused} malformed refusals,381 form/KO tracks,{clips} resolved arena variants,{gates} real input gates and canonical older final-battle restore. Connected source/native frame and independent caption proofs are in the converter report.","Assets only. Native movie ownership,live confirmations,PCM and full campaign remain unfinished;request display identity/mask is now saved and source death captions are consumed."];
    }
}
