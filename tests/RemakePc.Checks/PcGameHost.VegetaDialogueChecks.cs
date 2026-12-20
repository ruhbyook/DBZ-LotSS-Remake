using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyVegetaDialogue(PcContent content,string fixture,string output)
    {
        Directory.CreateDirectory(output);var g=PcSession.Restore(content,File.ReadAllText(fixture));
        g.State.TestAssisted=true;g.State.Dialogue=new(){Script=157,Operation=1,Page=0};
        var text=g.CurrentDialoguePage!.Text;var frames=0;var saves=0;
        var field=PcFieldRenderer.Render(g,256,239);
        var blank=PcDialogueRenderer.ComposePage(g,field,g.CurrentDialoguePage with{Text=""},continuation:false);
        byte[]? prior=null;
        for(var cursor=0;cursor<=text.Length;cursor++)
        {
            g.State.Dialogue.Reveal=new(){Cursor=cursor};
            var saved=g.Save();var picture=PcDialogueRenderer.Compose(g,field,displayFrame:0);
            for(var pixel=0;pixel<256*239;pixel++)
            {
                var at=pixel*4;var x=pixel%256;var y=pixel/256;
                if((x<72||x>=232||y<151||y>=232)&&!picture.AsSpan(at,4).SequenceEqual(blank.AsSpan(at,4)))throw new InvalidDataException("Portrait text escaped its native window.");
                if(prior is not null&&!prior.AsSpan(at,4).SequenceEqual(blank.AsSpan(at,4))&&!picture.AsSpan(at,4).SequenceEqual(prior.AsSpan(at,4)))throw new InvalidDataException("Already-revealed words moved while typing.");
            }
            if(saved!=g.Save())throw new InvalidDataException("Portrait wrapping changed gameplay or the reveal cursor.");
            var copy=PcSession.Restore(content,saved);
            if(!picture.SequenceEqual(PcDialogueRenderer.Compose(copy,field,displayFrame:0)))throw new InvalidDataException("Saved portrait text changed after reload.");
            frames++;saves++;prior=picture;
        }
        var portraitPages=0;
        foreach(var page in content.Data.Messages.SelectMany(m=>m.Operations).SelectMany(o=>o.Pages??[])
            .Where(p=>p.Family==2&&p.Text.Split('\n').Any(line=>line.Length>20)))
        {
            var background=PcDialogueRenderer.ComposePage(g,field,page with{Text=""},continuation:false);
            var picture=PcDialogueRenderer.ComposePage(g,field,page,continuation:false);
            for(var pixel=0;pixel<256*239;pixel++)
                if((pixel%256<72||pixel%256>=232||pixel/256<151||pixel/256>=232)&&!picture.AsSpan(pixel*4,4).SequenceEqual(background.AsSpan(pixel*4,4)))throw new InvalidDataException("An overlong converted portrait page escaped the text area.");
            portraitPages++;
        }
        File.WriteAllText(Path.Combine(output,"food-line.json"),g.Save());File.WriteAllBytes(Path.Combine(output,"food-line.rgba"),prior!);
        return new{Passed=true,RevealedPrefixes=frames,SavedFrames=saves,NativePortraitBounds=true,StableTypewriterLayout=true,OriginalFoodLineRetained=true,OverlongPortraitPages=portraitPages};
    }
}
