using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcGinyuVictoryChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var pages=0;var rasters=0;var routes=0;var roster=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Ginyu victory canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Ginyu victory exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(content,Json(save));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ginyu victory accepted");}
        var source=new OriginalEffectData(rom);var native=Convert.FromHexString("22D1E4032219E4036B");for(var i=0;i<native.Length;i++)Check(source.ReadByte(0x03C229+i)==native[i],"Original native2A roster/order store,not a heal or Goku join");
        Check(data.Format is "lotss-pc-content-51" or "lotss-pc-content-52" or "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58"&&data.Images.Count>=8551&&data.GinyuVictory.Frames.Length==822,"Complete independent movie content");
        foreach(var name in new[]{"ginyu-party-burter-swapped-victory-request","ginyu-party-jeice-swapped-victory-request","ginyu-party-burter-plain-victory-request","ginyu-party-jeice-plain-victory-request","ginyu-party-no-frog-victory-request","ginyu-party-full-bag-victory-request"})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,name)));var start=g.Save();var stored=Json(g.State.StoredParty);var party=g.State.Party.Select(p=>new{p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience}).ToArray();
            var goku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var items=g.State.Inventory.Select(i=>i.Id).ToArray();var zeni=g.State.Zeni;var hand=Json(g.State.Hand);var random=(g.State.AttackRandom,g.State.DefenseRandom);var gravity=Json(g.State.StoredGravityWins!);var oldFlags=g.State.StoryFlags.Order().ToArray();var solo=Json(g.State.Story!.GinyuParty!.Solo);
            Check(g.StoryNeedsTicks&&!g.NamekStoryConfirmation,"Completed item receipt automatically starts its cinematic");
            var guarded=new HashSet<PcGinyuPartyPhase>();var seen=new List<int>();var moved=false;var ticks=0;
            for(;g.State.Story is not null;ticks++)
            {
                Check(ticks<1200,"Ginyu victory reaches ordinary field control");var n=g.State.Story!.GinyuParty!;
                if(name=="ginyu-party-burter-swapped-victory-request"&&guarded.Add(n.Phase))
                {
                    if(n.Phase==PcGinyuPartyPhase.CinematicRequest){Reject(g,z=>z.Story!.GinyuParty!.Timer=1);Reject(g,z=>z.Story!.GinyuParty!.Frame=1);Reject(g,z=>z.Story!.Scene=new());}
                    if(n.Phase==PcGinyuPartyPhase.MovieFadeOut){Reject(g,z=>z.Story!.GinyuParty!.Timer=33);Reject(g,z=>z.Story!.GinyuParty!.Frame=1);}
                    if(n.Phase==PcGinyuPartyPhase.Playback)Reject(g,z=>z.Story!.GinyuParty!.Frame=822);
                    if(n.Phase==PcGinyuPartyPhase.ReturnFadeIn){Reject(g,z=>z.Story!.GinyuParty!.Timer=33);Reject(g,z=>z.Story!.GinyuParty!.Frame=821);Reject(g,z=>z.X=0);Reject(g,z=>z.StoryFlags.Remove("quest:12"));}
                }
                Check(Json(n.Solo)==solo,"Cinematic preserves retained solo outcome,waiting order and original arrival data");
                Check(Json(g.State.StoredParty.Single(p=>p.Curve==0))==goku,"Cinematic/native2A never overwrites stored trained Goku");
                if(n.Phase!=PcGinyuPartyPhase.ReturnFadeIn)Check(stored==Json(g.State.StoredParty),"Waiting records remain until actual native2A store");
                if(n.Phase==PcGinyuPartyPhase.Playback&&(n.Frame is 0 or 350 or 800||g.NamekStoryConfirmation))
                {Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(data.GinyuVictory.Frames[n.Frame])),"Independent victory draws ordinary bundled frame");rasters++;}
                if(g.NamekStoryConfirmation)
                {
                    Check(!g.StoryNeedsTicks,"Completed original page waits for confirmation");seen.Add(n.Frame);pages++;
                    if(name=="ginyu-party-burter-swapped-victory-request"&&seen.Count==1)
                    {Reject(g,s=>s.Story!.GinyuParty!.Frame=-1);Reject(g,s=>s.Story!.Scene!.Frames++);Reject(g,s=>s.Story!.GinyuParty!.Timer=1);Reject(g,s=>s.Story!.Scene!.Kind=PcEarlySceneKind.NamekGokuCapsule);}
                    Step(g,x=>x.ContinueNamekStoryPage());
                }
                else
                {
                    if(n.Phase==PcGinyuPartyPhase.ReturnFadeIn)
                    {Check(g.State.X==1976&&g.State.Y==856&&!g.State.Flying&&g.State.RoomDoor is null,"Source return anchor applies only after movie");moved=true;}
                    Step(g,x=>x.TickStory());
                }
            }
            Check(seen.SequenceEqual(new[]{86,133,519,537,659,682,713})&&moved,"All seven original message-page waits and actual field return");
            Check(g.State.Phase==PcPhase.Field&&g.State.Map==16&&!g.QuestFlag(10)&&g.QuestFlag(12)&&g.State.EncounterDelay==59&&g.State.Dialogue is null&&g.State.Battle is null,"Script32 ends after native2A andflag10 clear;free field resumes");
            Check(Json(g.State.Party.Select(p=>new{p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience}))==Json(party),"Earned party stats/resources are not healed or retrained by cinematic");
            foreach(var p in g.State.Party)Check(Json(p)==Json(g.State.StoredParty.Single(s=>s.Curve==p.Curve)),"Native2A stores actual post-fight ready party records");
            Check(items.SequenceEqual(g.State.Inventory.Select(i=>i.Id))&&zeni==g.State.Zeni&&hand==Json(g.State.Hand)&&random==(g.State.AttackRandom,g.State.DefenseRandom)&&gravity==Json(g.State.StoredGravityWins!),"No repeated gift/XP,card draw,RNG/gravity reset or resource edit");
            Check(g.State.StoryFlags.Order().SequenceEqual(oldFlags.Where(f=>f!="quest:10").Order()),"Only source flag10 clears at final script end");
            File.WriteAllText(PcCapturePaths.State(content,output,name.Replace("victory-request","field")),g.Save());
            // Real field controls continue;random encounters are explicitly
            // suppressed in this assisted movement component,not replayed.
            g.State.EncounterDelay=59;Step(g,x=>x.ToggleFlight());for(var i=0;i<32;i++)Step(g,x=>x.Move(1,0,true));Check(g.State.Story is null&&g.State.Flying&&g.State.X>1976,"Ordinary fast flight works after Ginyu victory");routes++;
        }
        // Isolated source field-storage components enter only the final movie
        // frame. Positive-HP80 markers and inactive40 records are not ordinary
        // current-play victories;these explicitly test physical roster semantics.
        foreach(var flags in new byte[][]{[0xC0,0xC0],[0xC0,0x80],[0x80,0xC0],[0xC0,0x40],[0x40,0xC0],[0xE0,0xC0]})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-party-burter-swapped-victory-request")));var n=g.State.Story!.GinyuParty!;n.Phase=PcGinyuPartyPhase.Playback;n.Frame=821;g.State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGinyuVictory,Frames=821};
            var curves=g.State.Party.Select(p=>p.Curve!.Value).ToArray();var hp=g.State.Party.Select(p=>p.Hp).ToArray();for(var i=0;i<2;i++)g.State.Party[i].BodyFlags=flags[i];
            var expected=PcGinyuVictoryReference.Roster(flags,curves);Step(g,x=>x.TickStory());for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
            Check(g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(expected.Ready),"Source03:EF29 compaction andnative2A ready-order semantics,including inactive physical records");
            foreach(var c in expected.Removed){var p=g.State.StoredParty.Single(p=>p.Curve==c);Check(p.Unavailable&&p.Hp==hp[Array.IndexOf(curves,c)],"Positive-HP80 marker is stored andremoved without a fake KO or heal");}
            roster++;
        }
        return [$"Independent Ginyu victory:{routes} saved outcome routes,822 bundled frames,{pages} complete-page confirmations,{rasters} frame checks,{roster} source roster components,{guards} malformed guards and{futures} canonical saved futures pass. Native2A stores earned records,clears10 andreturns ordinary map16 control without healing Goku or repeating XP/item33.","Source-fixed media is exported offline;the player executes no ROM/raw scripts/CPU/SPC/APU/reference assembly/machine snapshots. Assisted fight ancestors and encounter-suppressed movement are component evidence,not earned uninterrupted campaign acceptance. Later Namek/Frieza/finale,script31,other rosters/skills,full global presentation/audio/input/RNG/clock andcomplete PC acceptance remain unfinished."];
    }
}
