using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcNamekFieldReturnChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var cases=0;var flight=PcNamekFieldReturnReference.Flight(rom);var departure=PcNamekFieldReturnReference.Departure(rom);var source=new OriginalEffectData(rom);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Return canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Return saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed return accepted");}
        string Stable(PcSession g)=>JsonSerializer.Serialize(new{g.State.StoredParty,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,Day=g.State.StoryFlags.Where(f=>!f.StartsWith("quest:")||int.Parse(f[6..])>=128).Order().ToArray()});
        var boundary=File.ReadAllText(PcCapturePaths.State(content,output,"next-caption"));
        using(var parent=new PcContent(Path.Combine(output,"pc-namek-impact-assets25/game.pcdata"),intermediateFormat:25))
        {
            var s=JsonSerializer.Deserialize<PcSave>(boundary)!;s.Content=parent.Identity;var old=PcSession.Restore(parent,JsonSerializer.Serialize(s));var migrated=PcSession.Restore(content,old.Save());s.Content=content.Identity;
            Check(migrated.Save()==PcSession.Restore(content,JsonSerializer.Serialize(s)).Save(),"Parent25 actual next-caption request migrates changing only identity");
            var stable=Stable(migrated);Step(migrated,x=>x.TickStory());Check(migrated.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.FadeOut,Timer:1}&&Stable(migrated)==stable,"Migrated request starts once,without repeating the trained-party grant");
        }
        for(var mask=0;mask<32;mask++)
        {
            var g=PcSession.Restore(content,boundary);var n=g.State.Story!.Cutaway!;n.Phase=PcNamekCutawayPhase.NextCaptionRequest;n.ImpactFrame=96;n.ReturnFrame=561;n.Motion.Stage=5;g.State.Ticks=mask%3==0?65535:mask%2;
            foreach(var spec in new[]{(Curve:9,Id:35,Bit:1),(Curve:10,Id:36,Bit:2),(Curve:11,Id:97,Bit:3),(Curve:12,Id:84,Bit:4)})
            {g.State.StoredParty.RemoveAll(p=>p.Curve==spec.Curve);var p=PcFighter.Create(content.Data,9,1,14);p.Id=spec.Id;p.Curve=spec.Curve;p.Hp=5;p.Ki=1;p.Experience+=3;p.Unavailable=(mask&(1<<spec.Bit))==0;g.State.StoredParty.Add(p);}
            var krillin=g.State.StoredParty.Single(p=>p.Curve==3);krillin.Unavailable=(mask&1)==0;n.Trained=n.Trained.Where(c=>c!=3).ToArray();
            n.ReturnOrder=new[]{1,3,4,5,6,11,12}.Where(c=>g.State.StoredParty.Any(p=>p.Curve==c&&!p.Unavailable&&p.Hp>0)).ToArray();g=PcSession.Restore(content,g.Save());var stable=Stable(g);
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==130&&g.State.PiccoloField is not null,"Actual next caption precedes party replacement");
            Reject(g,s=>s.Story!.FieldReturn!.Timer=1);var paused=g.Save();for(var i=0;i<60;i++)Check(!g.Move(0,1),"Caption owns field input");Check(g.Save()==paused,"Caption waits indefinitely");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Map==11&&g.State.Story!.FieldReturn!.Phase==PcNamekFieldReturnPhase.Flight&&g.State.PiccoloField is null,"Actual Namek map/party restoration");
            var expectedOrder=Enumerable.Range(0,8).Select(i=>(int)source.ReadByte(0x03ED8C+i)).TakeWhile(c=>c!=255).Where(c=>g.State.StoredParty.Any(p=>p.Curve==c&&!p.Unavailable&&p.Hp>0));
            Check(g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(expectedOrder),"Source fixed saved order excludes Namek9/10,includes11/12 when available");
            foreach(var p in g.State.Party)Check(JsonSerializer.Serialize(p)==JsonSerializer.Serialize(g.State.StoredParty.Single(s=>s.Curve==p.Curve)),"Exact stored fighter copied without heal or level/stat reset");
            var roster=JsonSerializer.Serialize(g.State.Party);
            for(var frame=0;frame<flight.Length;frame++){Step(g,x=>x.TickStory());Check(g.State.Y==flight[frame],"Every flight-route tick matches pure original player route6");}
            Check(g.State.Story!.FieldReturn!.Phase==PcNamekFieldReturnPhase.Landing,"Flight terminates at actual landing request");
            var landing=PcNamekFieldReturnReference.Landing(rom,g.State.Ticks);
            for(var frame=0;frame<landing.Length;frame++){Step(g,x=>x.TickStory());Check(g.State.Story!.FieldReturn!.VisualOffset==landing[frame].Offset&&g.State.Flying==landing[frame].Flying,"Landing visual offset/flight flags match pure original transition every tick");}
            Check(g.State.Dialogue?.Script==213&&!g.State.Flying&&g.State.Y==2688,"Grounded arrival starts Gohan safe dialogue");
            Reject(g,s=>s.Story!.FieldReturn!.VisualOffset=25);Reject(g,s=>s.NamekField!.ReturnedParty=false);
            Reject(g,s=>s.Flying=true);Reject(g,s=>s.Y--);Reject(g,s=>s.Story!.FieldReturn!.Phase=PcNamekFieldReturnPhase.Final);
            var messages=new List<int>();var pageCount=0;var departureFrame=0;var guard=0;
            while(g.State.Story is not null)
            {
                Check(++guard<1000,"Return conversation/route terminates");var owner=g.State.Story.FieldReturn!;
                if(owner.Phase==PcNamekFieldReturnPhase.Farewell){Reject(g,s=>s.Dialogue!.TargetValue=0);Reject(g,s=>s.Story!.FieldReturn!.Maima=!s.Story.FieldReturn.Maima);}
                if(g.State.Dialogue is not null)
                {
                    var page=g.CurrentDialoguePage!;Check(!page.Text.Contains("{source}")&&!page.Text.Contains("{target}")&&!page.Text.Contains("[source]")&&!page.Text.Contains("[target]"),"Dynamic farewell fragments resolve");
                    if(messages.Count==0||messages[^1]!=g.State.Dialogue.Script)messages.Add(g.State.Dialogue.Script);
                    if(mask==31&&g.State.Dialogue.Script is 214 or 307 or 215)File.WriteAllBytes(Path.Combine(output,$"return11000-message{g.State.Dialogue.Script}.rgba"),PcEarlyStoryRenderer.Render(g));
                    Step(g,x=>x.AdvanceDialogue());pageCount++;
                }
                else
                {
                    var leaving=owner.Phase==PcNamekFieldReturnPhase.Departure;Step(g,x=>x.TickStory());
                    if(leaving){Check(g.State.Story!.FieldReturn!.AllyY==departure[departureFrame++],"Every Namek departure-route7 actor tick matches source countdown");}
                }
                Check(Stable(g)==stable&&JsonSerializer.Serialize(g.State.Party)==roster,"Stored records,party stats,inventory,hand,Zeni,days and RNG retained through return");
            }
            var nameks=(mask&6)!=0;Check(messages.SequenceEqual(new[]{213,(mask&1)!=0?305:308,214}.Concat(nameks?new[]{(mask&2)!=0?(mask&4)!=0?307:216:306}:[]).Append(215)),"Original Krillin and all four Namek farewell branches");
            Check(departureFrame==(nameks?departure.Length:0)&&!g.QuestFlag(0)&&!g.QuestFlag(4)&&g.QuestFlag(31)&&g.QuestFlag(24)==((mask&1)!=0)&&g.QuestFlag(25)==((mask&2)!=0)&&g.QuestFlag(26)==((mask&4)!=0),"Source final quest flags and optional actor departure");
            Check(Stable(g)==stable&&g.State.Map==11&&g.State.X==2696&&g.State.Y==2688&&g.State.Facing==1&&!g.State.Flying,"Ordinary Namek field control retains resources");
            if(mask==31){File.WriteAllText(PcCapturePaths.State(content,output,"returned-field"),g.Save());File.WriteAllBytes(Path.Combine(output,"return11000-field.rgba"),PcFieldRenderer.Render(g));}
            Check(!g.VisibleObjects.Any(o=>o.Id==content.Data.Map(11).Objects[0].Id),"Source cleared ship object stays removed while Bulma is active");
            Check(g.VisibleNpcs.Any(n=>n.Id==74&&n.Image=="story/namek/field-return/bulma/0/0"),"Source reactivated Bulma persists through actual field control/save");
            Check(g.Move(0,1)&&g.State.Y==2689,"Actual field movement resumes after narration");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Ordinary returned field saves");
            if(mask==31){for(var i=0;i<17;i++)if(!g.Move(0,-1))break;g.Talk();Check(g.State.Dialogue is{Script:not 49}||g.State.PendingFieldScript is not null,"Returned Bulma accepts ordinary interaction");_=PcSession.Restore(content,g.Save());}
            cases++;
        }
        return [$"Independent Namek field return:{cases} roster/dialogue branches,{futures} canonical saved futures;source flight{flight.Length} ticks,landing each clock/offset and ally departure{departure.Length} ticks pass. Actual caption130,stored-party copy,Krillin/farewell fragments,final field walking and resource/quest/day preservation pass.","Fade presentation is source-masked ordinary imagery;whole hardware/global input/RNG/audio cadence and uninterrupted campaign remain unproven. Later map11 gameplay/story branches,remaining campaign and PC features are unfinished."];
    }
}
