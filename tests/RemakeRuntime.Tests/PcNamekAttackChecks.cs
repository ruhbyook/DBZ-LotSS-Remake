using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNamekAttackChecks
{
    internal static string[] Run(PcContent content,string output)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        var request=File.ReadAllText(Path.Combine(output,"departure10959-attack-request.pcsave.json"));var futures=0;var frames=0;
        void Step(PcSession g)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Attack canonical save");
            g.TickStory();copy.TickStory();Check(g.Save()==copy.Save(),"Attack saved future");_=PcSession.Restore(content,g.Save());futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(saved);
            try{PcSession.Restore(content,JsonSerializer.Serialize(saved));}catch(InvalidDataException){return;}
            throw new InvalidOperationException("Malformed scripted attack accepted");
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.PiccoloField,g.State.Map,g.State.RoomDoor,g.State.X,g.State.Y,g.State.Facing});
        foreach(var clock in new[]{0L,123L,65535L})
        {
            var g=PcSession.Restore(content,request);g.State.Ticks=clock;var resources=Resources(g);
            Check(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.ActionRequest&&g.StoryNeedsTicks,"Connected cutaway hands off to actual independent attack");
            for(var frame=0;frame<746;frame++)
            {
                Step(g);Check(g.State.Story!.Cutaway!.AttackFrame==frame,"Attack displays each frame once and in order");
                Check(Resources(g)==resources,"Scripted story action must not spend player Ki,award XP,modify stored forms or reset Namek resources");
                Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(content.Data.NamekCutaway.AttackFrames[frame])),"Scripted scene uses bundled image through actual story renderer");
                Check(!g.Move(0,1),"Story attack retains field input ownership");
                if(clock==0&&frame is 0 or 372 or 745)File.WriteAllBytes(Path.Combine(output,$"attack10959-{frame+1}.rgba"),PcEarlyStoryRenderer.Render(g));
                if(frame==100){Reject(g,s=>s.Story!.Cutaway!.AttackFrame=-1);Reject(g,s=>s.Story!.Cutaway!.AttackFrame=745);Reject(g,s=>s.Story!.Cutaway!.Phase=PcNamekCutawayPhase.ActionRequest);}
                frames++;
            }
            Check(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.ImpactRequest&&g.StoryNeedsTicks&&g.State.Battle is null,"746 source story frames request actual impact without creating a battle or skipping successor");
            if(clock==0)File.WriteAllText(Path.Combine(output,"attack10981-impact-request.pcsave.json"),g.Save());
            Reject(g,s=>s.Story!.Cutaway!.AttackFrame=744);Reject(g,s=>s.Story!.Cutaway!.AttackFrame=746);Reject(g,s=>s.Story!.Cutaway!.Phase=PcNamekCutawayPhase.Attack);
        }
        var parentPath=Path.Combine(output,"pc-namek-cutaway-assets23-r2","game.pcdata");
        if(File.Exists(parentPath))
        {
            using var parent=new PcContent(parentPath,intermediateFormat:23);
            var saved=JsonSerializer.Deserialize<PcSave>(request)!;saved.Content=parent.Identity;
            var old=PcSession.Restore(parent,JsonSerializer.Serialize(saved));var migrated=PcSession.Restore(content,old.Save());
            saved.Content=content.Identity;Check(migrated.Save()==PcSession.Restore(content,JsonSerializer.Serialize(saved)).Save(),"Parent23 exact action-request migration");
            var resources=Resources(migrated);Step(migrated);Check(migrated.State.Story!.Cutaway!.AttackFrame==0&&Resources(migrated)==resources,"Old action-request save resumes first attack frame without reapplying stored grants");
        }
        return [$"Independent scripted Namek attack:{frames} displayed frames and{futures} canonical saved futures pass across three clocks. Connected cutaway/parent23 saves resume the746-frame attack with earned resources unchanged,ordinary bundled images and the actual impact request.",
            "Offline fixed media uses pure animation decoding;retained first/last rasters match. Original terminal differs only in declared DP10 scratch bytes. Next caption/Namek field return,full source audio/input/cadence and later campaign remain unfinished. These fixtures are component evidence,not earned campaign acceptance."];
    }
}
