using System.Reflection;
using DbzLotss.RemakeRuntime;
internal static class PcBattleDataChecks
{
    internal static string[] Run(PcContent content)
    {
        var art=content.Data.BattleArtwork!;if(art.Skills is null)return ["No skill data: no shared-layer validation acceptance claimed."];
        var validate=typeof(PcBattleArtwork).GetMethod("Validate",BindingFlags.Static|BindingFlags.NonPublic)!;var checks=0;
        validate.Invoke(null,[content.Data]);
        void Corrupt(string id,byte bad)
        {
            var image=content.Image(id);var index=content.Data.Images.IndexOf(image);var priorities=image.Priority!.ToArray();var at=Array.FindIndex(priorities,p=>p!=0);if(at<0)throw new InvalidOperationException("Nonempty overlay required");priorities[at]=bad;
            try
            {
                content.Data.Images[index]=image with {Priority=priorities};
                try{validate.Invoke(null,[content.Data]);}catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException){checks++;return;}
                throw new InvalidOperationException("Later shared overlay bypassed priority validation");
            }
            finally{content.Data.Images[index]=image;}
        }
        var normal=art.Motion!.Visuals!.Clips.SelectMany(c=>c.Frames).SelectMany(f=>f.Overlays).OfType<string>().Distinct().Last();
        var skill=art.Skills.Clips.SelectMany(c=>c.Visuals.Frames).SelectMany(f=>f.Overlays).OfType<string>().Distinct().Last();
        Corrupt(normal,1);Corrupt(skill,3);validate.Invoke(null,[content.Data]);
        return [$"Shared native layer validation:{checks} later-asset corruption guards pass; normal andskill priority policies remain strict while each unique overlay is scanned once per validation. No window/audio/player writes."];
    }
}
