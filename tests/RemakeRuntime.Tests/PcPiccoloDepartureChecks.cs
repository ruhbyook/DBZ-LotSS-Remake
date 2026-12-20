using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcPiccoloDepartureChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var routes=0;var compared=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Departure canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Departure saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed departure accepted");}
        PcSession Fixture(int mask,int level)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=1;g.State.X=117;g.State.Y=78;g.State.Facing=3;g.State.WorldPlayerGroup=2;g.State.KingKaiStage=3;g.State.Party=[PcFighter.Create(data,1,2,37)];
            g.State.StoredParty=[PcFighter.Create(data,57,0,27),PcFighter.Create(data,9,1,28),PcFighter.Create(data,1,2,16)];
            foreach(var c in Enumerable.Range(3,4)){var p=PcFighter.Create(data,new[]{3,4,5,7}[c-3],c,level);p.Hp=5;p.Ki=1;p.Experience+=7;p.Status=2;p.ActionCursor=3;if((mask&(1<<(c-3)))!=0){p.Hp=0;p.Unavailable=true;}g.State.StoredParty.Add(p);}
            g.State.PiccoloField=new(){TrainingStage=3,Ship=new(){NamekOrder=[1,3,4,5,6]}};g.State.PiccoloField.Ship.GravityWins[0]=5;g.State.StoryFlags.UnionWith(["quest:0","quest:1","quest:2","quest:128","quest:130","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekPiccoloInterlude,Piccolo=new(){Phase=PcNamekPiccoloPhase.PartyPreparationRequest}};return PcSession.Restore(content,g.Save());
        }
        Check(source.ReadWord(0x03B776)==0xD1BF&&source.ReadByte(0x03D1C7)==0xA9&&source.ReadByte(0x03D1C8)==0x3D,"Native67 source dispatch/form");
        Check(data.NamekCutaway.Caption==source.ReadWord(0x04D937+17*2)&&data.NamekCutaway.Setting.Map==11&&data.NamekCutaway.Actors.Length==2,"Decoded source caption/setting/actors");
        foreach(var mask in Enumerable.Range(0,16))foreach(var level in new[]{9,36,37,47,48})
        {
            var g=Fixture(mask,level);var expected=PcPiccoloDepartureReference.Prepare(rom,data,g.State);var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.PiccoloField});
            Step(g,x=>x.TickStory());Check(g.State.Story?.Cutaway is{Phase:PcNamekCutawayPhase.Lead,Timer:1},"Saved native67 request continues into PC cutaway");
            var actual=g.State.StoredParty.OrderBy(p=>p.Curve).Select(p=>PcPiccoloDepartureReference.Values(data,p)).ToArray();Check(actual.SequenceEqual(expected),$"Exact visible native67 stored roster mask{mask}/level{level}: actual={JsonSerializer.Serialize(actual)} expected={JsonSerializer.Serialize(expected)}");
            Check(resources==JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.PiccoloField}),"Preparation preserves frozen field/player resources and random streams");
            Check(g.State.Story!.Cutaway!.Trained.Length==Enumerable.Range(0,4).Count(bit=>(mask&(1<<bit))!=0)&&g.State.Story.Cutaway.ReturnOrder[0]==1,"Only inactive Earth identities train;no revival or Namek-party loss");routes++;
        }
        var parentPath=Path.Combine(output,"pc-gravity-assets22","game.pcdata");
        if(File.Exists(parentPath))
        {
            using var parent=new PcContent(parentPath,intermediateFormat:22);
            var old=Fixture(5,9);old.State.Content=parent.Identity;
            var parentSave=PcSession.Restore(parent,old.Save()).Save();
            var migrated=PcSession.Restore(content,parentSave);
            old.State.Content=content.Identity;Check(migrated.Save()==old.Save(),"Parent22 farewell migration changes only content identity");
            Step(migrated,x=>x.TickStory());var stored=JsonSerializer.Serialize(migrated.State.StoredParty);
            Step(migrated,x=>x.TickStory());Check(stored==JsonSerializer.Serialize(migrated.State.StoredParty),"Stored training grant is applied once across migration/save/resume");
        }
        foreach(var clock in new[]{0,1,255,65535})foreach(var captionPause in new[]{0,73})
        {
            var g=Fixture(5,9);g.State.Ticks=clock;
            for(var i=0;i<68;i++)Step(g,x=>x.TickStory());Check(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.Caption&&g.State.Dialogue?.Script==129,"Source Namek caption request");
            var before=g.Save();for(var i=0;i<captionPause;i++)Check(!g.Move(0,1),"Caption owns input");Check(g.Save()==before,"Waiting does not skip caption or mutate state");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
            var m=new EffectVmMemory(new byte[0x20000]);var a=g.State.Story!.Cutaway!.Motion;
            m.WriteByte(0x1220,a.Stage);m.WriteByte(0x1221,a.Counter);m.WriteByte(0x1671,a.ActorType|128);m.WriteWord(0x1673,a.ActorX);m.WriteWord(0x1675,a.ActorY);m.WriteByte(0x1677,a.ActorPose);m.WriteWord(0x167C,a.OtherY);m.WriteByte(0x167E,a.OtherPose);m.WriteWord(0x1A2,a.PlayerX);
            var frames=0;while(g.State.Story.Cutaway.Phase==PcNamekCutawayPhase.Motion)
            {
                Check(++frames<600,"Source cutaway motion terminates");var dialogue=PcPiccoloDepartureReference.Motion(m,(int)g.State.Ticks);Step(g,x=>x.TickStory());a=g.State.Story!.Cutaway!.Motion;
                Check((a.Stage,a.Counter,a.ActorX,a.ActorY,a.ActorType,a.ActorPose,a.OtherY,a.OtherPose,a.PlayerX)==(m.ReadByte(0x1220),m.ReadByte(0x1221),m.ReadWord(0x1673),m.ReadWord(0x1675),m.ReadByte(0x1671)&127,m.ReadByte(0x1677),m.ReadWord(0x167C),m.ReadByte(0x167E),m.ReadWord(0x1A2)),"Every named motion write matches pure source control");compared++;
                if(clock==0&&captionPause==0&&frames is 1 or 16 or 32 or 80 or 230)
                {
                    var expectedPixels=PcFieldRenderer.RenderMap(content,data.Map(11),512,1024,256,224);var actors=PcPiccoloDepartureReference.ActorPixels(rom,data.NamekCutaway,a,g.State.Ticks);
                    for(var pixel=0;pixel<actors.Length;pixel+=4)if(actors[pixel+3]!=0)actors.AsSpan(pixel,4).CopyTo(expectedPixels.AsSpan(pixel,4));
                    Check(expectedPixels.SequenceEqual(PcNamekCutawayRenderer.Render(g)),"Cutaway actor pixels match source resource uploads,palette override,pose animation and OAM layering");
                }
                if(clock==0&&captionPause==0&&frames is 80 or 230)File.WriteAllBytes(Path.Combine(output,$"departure10933-{frames}.rgba"),PcEarlyStoryRenderer.Render(g));
                Check(dialogue==(g.State.Dialogue is not null),"Source CD dialogue starts only at the actual timer branch");
            }
            Check(g.State.Dialogue?.Script==205&&g.State.Story.Cutaway.Motion.Stage==3,"Actual Vegeta/Zarbon conversation");
            var pages=0;while(g.State.Dialogue is not null){Step(g,x=>x.TickStory());Step(g,x=>x.AdvanceDialogue());pages++;}Check(pages==6,"All six original conversation pages");
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Story!.Cutaway!.Phase==PcNamekCutawayPhase.ActionRequest&&g.StoryNeedsTicks&&!g.Move(0,1),"Actual cinematic13 action request retained without skipping fight");
            if(clock==0&&captionPause==0)File.WriteAllText(Path.Combine(output,"departure10959-attack-request.pcsave.json"),g.Save());
            Reject(g,s=>s.Story!.Cutaway!.Motion.Stage=1);Reject(g,s=>s.Story!.Cutaway!.ReturnOrder=[0]);Reject(g,s=>s.StoredParty.Single(p=>p.Curve==2).Id=1);Reject(g,s=>s.Story!.Piccolo=new());Reject(g,s=>s.Flying=true);Reject(g,s=>s.StoryFlags.Remove("quest:1"));
        }
        return [$"Independent Piccolo departure:{routes} pure-source stored-party cases,{compared} exact source motion frames and{futures} canonical saved futures pass. Native67 forms/grants/caps,unavailable flags,Namek return order,caption waiting,six Vegeta/Zarbon pages and actual next action request pass.",
            "Source temporary roster/register alias timing is abstracted as PC stored-record preparation. Second caption/map11 return,full source presentation/audio/input/RNG/cadence and later campaign remain unfinished;these synthetic component fixtures are not earned campaign acceptance."];
    }
}
