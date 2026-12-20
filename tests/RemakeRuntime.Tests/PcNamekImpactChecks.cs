using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static class PcNamekImpactChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var shown=0;var confirmed=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        var source=new OriginalEffectData(rom);Check(source.ReadWord(0x048ABC+6*2)==0x8C3D&&source.ReadWord(0x05CAFA+0x82*2)==0xCC04,"Original class-six impact and82 dispatch");
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Impact canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Impact/returned dialogue saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(saved);try{PcSession.Restore(content,JsonSerializer.Serialize(saved));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed impact/return accepted");}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.PiccoloField,g.State.Map,g.State.RoomDoor,g.State.X,g.State.Y,g.State.Facing});
        var boundary=File.ReadAllText(Path.Combine(output,"attack10981-impact-request.pcsave.json"));
        foreach(var clock in new[]{0L,1L,65535L})
        {
            var g=PcSession.Restore(content,boundary);g.State.Ticks=clock;var resources=Resources(g);
            for(var frame=0;frame<97;frame++)
            {
                Step(g,x=>x.TickStory());Check(g.State.Story!.Cutaway!.ImpactFrame==frame,"Each impact frame once/in order");
                Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(content.Data.NamekCutaway.ImpactFrames[frame])),"Actual story renderer uses impact media");
                Check(Resources(g)==resources&&!g.Move(0,1),"Impact preserves player resources and field ownership");
                if(clock==0&&frame is 0 or 31 or 56 or 96)File.WriteAllBytes(Path.Combine(output,$"impact10981-{frame+1}.rgba"),PcEarlyStoryRenderer.Render(g));
                if(frame==20){Reject(g,s=>s.Story!.Cutaway!.ImpactFrame=-1);Reject(g,s=>s.Story!.Cutaway!.ImpactFrame=96);Reject(g,s=>s.Story!.Cutaway!.AttackFrame=744);}
                shown++;
            }
            Check(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.ReturnActionRequest&&g.StoryNeedsTicks,"97th impact frame requests actual returned action");
            Step(g,x=>x.TickStory());var frames=1;var pages=0;
            while(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.ReturnedAction)
            {
                var n=g.State.Story.Cutaway;
                Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(content.Data.NamekCutaway.ReturnFrames[n.ReturnFrame])),"Actual returned story renderer");
                Check(Resources(g)==resources&&!g.Move(1,0),"Returned scene preserves resources and input ownership");
                if(g.NamekStoryConfirmation)
                {
                    Check(!g.StoryNeedsTicks,"Interactive page cannot advance automatically");var before=g.Save();
                    for(var delay=0;delay<180;delay++)Check(!g.Move(0,1),"Waiting page owns field input");
                    Check(g.Save()==before&&PcSession.Restore(content,before).Save()==before,"Dialogue remains indefinitely and survives save/resume");
                    try{g.TickStory();throw new Exception("Waiting page advanced");}catch(InvalidOperationException){}
                    if(clock==0)File.WriteAllBytes(Path.Combine(output,$"return10981-page{pages+1}.rgba"),PcEarlyStoryRenderer.Render(g));
                    Step(g,x=>x.ContinueNamekStoryPage());pages++;confirmed++;
                }
                else Step(g,x=>x.TickStory());
                Check(++frames<=562,"Returned action terminates within source frames");shown++;
            }
            Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(content.Data.NamekCutaway.ReturnFrames[561])),"Final returned-action image is displayed at the actual next-caption request");shown++;
            Check(frames==562&&pages==2&&g.State.Story.Cutaway.Phase==PcNamekCutawayPhase.NextCaptionRequest&&g.State.Story.Cutaway.Motion.Stage==5&&g.StoryNeedsTicks&&Resources(g)==resources,"Actual completed story action increments scene stage5 and retains next caption without resetting Namek party");
            if(clock==0)File.WriteAllText(PcCapturePaths.State(content,output,"next-caption"),g.Save());
            Reject(g,s=>s.Story!.Cutaway!.ReturnFrame=560);Reject(g,s=>s.Story!.Cutaway!.ReturnFrame=562);Reject(g,s=>s.Story!.Cutaway!.Motion.Stage=4);Reject(g,s=>s.Story!.Cutaway!.Phase=PcNamekCutawayPhase.ReturnedAction);
        }
        var parentPath=Path.Combine(output,"pc-namek-attack-assets24","game.pcdata");
        if(File.Exists(parentPath))
        {
            using var parent=new PcContent(parentPath,intermediateFormat:24);var saved=JsonSerializer.Deserialize<PcSave>(boundary)!;saved.Content=parent.Identity;
            var old=PcSession.Restore(parent,JsonSerializer.Serialize(saved));var migrated=PcSession.Restore(content,old.Save());saved.Content=content.Identity;
            Check(migrated.Save()==PcSession.Restore(content,JsonSerializer.Serialize(saved)).Save(),"Parent24 impact-request migration changes only content identity");
            var resources=Resources(migrated);Step(migrated,x=>x.TickStory());Check(migrated.State.Story!.Cutaway!.ImpactFrame==0&&Resources(migrated)==resources,"Migrated impact begins once without reapplying party grants");
        }
        return [$"Independent Namek impact/returned action:{shown} displayed frames,{confirmed} actual dialogue confirmations and{futures} canonical saved futures pass across three clocks.97-frame class-six zoom,562-frame returned action,two indefinitely waiting pages,parent24 migration,earned-resource preservation and actual next-caption/stage5 request pass.",
            "The offline impact/return exports match retained corrected first/last rasters and full terminal memory. Earlier source626 diagnostic raster omitted the disabled-background flash;corrected626b is used. Frozen dialogue-pause visuals/global input/RNG/audio cadence,next caption/Namek field return and later campaign remain unfinished;synthetic fixtures are component evidence,not earned campaign acceptance."];
    }
}
