using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyRestBubble(PcContent content,string output)
    {
        Directory.CreateDirectory(output);
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
        g.State.Party=[PcFighter.Create(content.Data,9,1)];g.State.Map=3;
        var map=content.Data.Map(3);
        var point=(from y in Enumerable.Range(1,map.Height/8-1) from x in Enumerable.Range(1,map.Width/8-1)
            where map.TerrainAt(x*8,y*8)==0x40 select(X:x*8,Y:y*8)).First();
        g.State.X=point.X-4;g.State.Y=point.Y-4;g.State.Facing=0;
        foreach(var p in g.State.Party){p.Hp=1;p.Ki=0;}
        g.Search();
        if(g.State.Dialogue?.Script!=95)throw new InvalidDataException("Public cave spring interaction did not start its original message.");
        g.AdvanceDialogue();
        if(g.State.Dialogue?.WaitTicks!=96||g.CurrentDialoguePage is not null||!PcDialogueRenderer.Available(g))throw new InvalidDataException("Timed spring rest has no native dialogue bubble.");
        if(g.State.Party.Any(p=>p.Hp!=p.MaxHp||p.Ki!=p.MaxKi))throw new InvalidDataException("Spring healing changed.");
        var saved=g.Save();var copy=PcSession.Restore(content,saved);var field=PcFieldRenderer.Render(g,256,239);
        var picture=PcDialogueRenderer.Compose(g,field,displayFrame:0);
        if(saved!=g.Save()||picture.SequenceEqual(field)||!picture.SequenceEqual(PcDialogueRenderer.Compose(copy,field,displayFrame:8)))throw new InvalidDataException("Rest bubble must be read-only, saved exactly, and have no continue arrow.");
        File.WriteAllText(Path.Combine(output,"resting.json"),saved);File.WriteAllBytes(Path.Combine(output,"resting.rgba"),picture);
        for(var tick=0;tick<96;tick++)
        {
            if(!PcDialogueRenderer.Available(g))throw new InvalidDataException("Rest bubble disappeared before recovery finished.");
            g.TickDialogue();copy.TickDialogue();
            if(g.Save()!=copy.Save())throw new InvalidDataException("Saved rest continuation changed.");
        }
        if(g.State.Dialogue is not null||PcDialogueRenderer.Available(g))throw new InvalidDataException("Rest bubble did not close with the timed recovery.");
        return new{Passed=true,RestTicks=96,SavedNextTicks=96,NativeBubble=true,NoContinueArrow=true,HealsParty=true,PlayerFilesTouched=false};
    }
}
