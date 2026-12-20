using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcVillageSceneChecks
{
    internal static int Run(PcSession game,string output)
    {
        var content=game.Content;var futures=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        string Resources()=>JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Hand,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,game.State.Zeni});
        var original=Resources();
        void Step(Action<PcSession> action)
        {
            var save=game.Save();var clone=PcSession.Restore(content,save);Check(clone.Save()==save,"Canonical cinematic save");
            action(game);action(clone);Check(game.Save()==clone.Save(),"Retained cinematic/dialogue future");
            Check(PcNamekVillageRenderer.Render(game).AsSpan().SequenceEqual(PcNamekVillageRenderer.Render(clone)),"Saved cinematic raster future");
            _=PcSession.Restore(content,game.Save());Check(Resources()==original,"Fixed NPC cutscene must not change earned resources");futures++;
        }
        void Reject(Action<PcSave> mutation)
        {var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;mutation(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));throw new InvalidOperationException("Malformed village cinematic accepted");}catch(InvalidDataException){}}
        void Clip(PcVillagePhase phase,string[] frames)
        {
            Check(game.State.Story!.Village!.Phase==phase&&game.StoryNeedsTicks&&game.State.Battle is null,"Fixed cinematic owner");
            Reject(s=>s.Story!.Village!.Timer=frames.Length);Reject(s=>s.Story!.Village!.Timer=-1);
            Reject(s=>s.Dialogue=new(){Script=0x63});
            for(var i=0;i<frames.Length;i++)
            {
                Check(game.State.Story!.Village!.Timer==i,"No skipped or duplicated cinematic frame");
                var rendered=PcNamekVillageRenderer.Render(game);Check(rendered.AsSpan().SequenceEqual(content.Pixels(frames[i])),"Every decoded PC frame follows source movie order");
                if(i==frames.Length/2)File.WriteAllBytes(Path.Combine(output,$"pc-village10717-{phase}.rgba"),rendered);
                Step(g=>g.TickStory());
            }
        }
        Clip(PcVillagePhase.FirstBattle,content.Data.NamekVillage.FirstBattleFrames);
        Check(game.State.Dialogue?.Script==0x64,"First attack continues original village story");
        var postPages=0;
        while(game.State.Dialogue is not null)
        {
            // Different acknowledgement delays exercise retained bob/fade state.
            for(var i=0;i<(postPages%3)*11;i++)Step(g=>g.TickStory());
            Step(g=>g.AdvanceDialogue());postPages++;
        }
        Check(postPages==13&&game.State.Story!.Village!.Phase==PcVillagePhase.RescueFade,"All thirteen pages precede Gohan's intervention");
        for(var i=0;i<33;i++)Step(g=>g.TickStory());
        Clip(PcVillagePhase.SecondBattle,content.Data.NamekVillage.SecondBattleFrames);
        Check(game.State.Dialogue?.Script==0x15A&&!game.StoryNeedsTicks,"Second attack returns to Frieza's chase order");
        var catchPages=0;while(game.State.Dialogue is not null){Step(g=>g.AdvanceDialogue());catchPages++;}
        Check(catchPages==3&&game.State.Story!.Village!.Phase==PcVillagePhase.RescueUpload&&game.StoryNeedsTicks,"Chase order starts the original actor graphics upload");
        Check(!game.State.StoryFlags.Contains("quest:25"),"Do not set later flags before source actor-fade completes");
        var end=game.Save();Check(!game.Move(1,0)&&!game.ContinuePendingStory()&&game.Save()==end,"Rescue effect cannot be skipped by movement");
        Console.WriteLine($"Village fixed scenes:730 raster frames,13+3 dialogue pages,{futures} exact saved futures; no player combat/rewards/resource edits.");
        return futures+PcNamekPursuitChecks.Run(game,output);
    }
}
