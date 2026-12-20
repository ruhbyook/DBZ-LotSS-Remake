using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcSpiritBombPresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,string parentPath,string? audioPath=null,bool scenes=true,bool addedOnly=false)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var tracks=bank.Tracks.Where(t=>t.Scene==6).ToArray();
        var firstNewClip=0;var checks=0;var rasters=0;var saves=0;var guards=0;var turns=0;var pcm=0;var clips=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(tracks.Length>0,"Spirit Bomb has native scene owners");
        if(scenes)using(var parent=new PcRetainedContent(parentPath))
        {
            var old=parent.Data.BattleArtwork.Skills!;firstNewClip=old.Clips.Length;
            Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"Previous scene owner indices retained");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Previous native clip retained exactly");
            foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Previous texture/palette/depth retained exactly");
            Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"Earlier native saves remain accepted");
        }
        foreach(var t in tracks)Check(bank.Find(58,t.Action,false,t.Air,t.Flags,t.Result,t.Context,6,t.Target)==t.Clip,"Spirit owner resolves exact recipient/result/affinity/terrain");
        Check(bank.Find(58,53,false,false,0,4,0,6) is null,"Recipient cannot be omitted");
        PcSession Fixture(bool air=false,int target=6,int map=0,int? encounter=null)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.Flying=air;g.State.X=Math.Clamp(g.State.X,0,content.Data.Map(map).Width-1);g.State.Y=Math.Clamp(g.State.Y,0,content.Data.Map(map).Height-1);
            g.State.Party=[PcFighter.Create(content.Data,58,0,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=40;p.Attack=p.Defense=8;p.Style=5;
            g.State.Hand[0]=new(8,8,5);g.BeginBattle(encounter??content.Data.Encounters.First(e=>e.Slots.Count(i=>i is not null)==1&&e.Slots.First(i=>i is not null)==target).Id);
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=40;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=255;}return g;
        }
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var textures=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(h.GetHashAndReset());
            if(textures.Add(id)){var im=content.Image(id);Check(im.Width==size&&im.Height==(depth is null?size:128)&&content.Pixels(id).SequenceEqual(pixels)&&((depth is null&&im.Priority is null)||(depth is not null&&im.Priority is not null&&depth.SequenceEqual(im.Priority))),"Native Spirit texture/depth equals source");}return id;
        }
        // Exercise all effect/result/air/affinity branches in this candidate;
        // broader recipient/terrain coverage is reported separately.
        var rasterGame=Fixture();var rb=rasterGame.State.Battle!;
        var selected=scenes?(addedOnly?tracks.Where(t=>t.Clip>=firstNewClip):tracks.GroupBy(t=>(t.Context,t.Result,t.Air)).Select((g,i)=>g.ElementAt(i%g.Count()))):[];
        foreach(var t in selected.DistinctBy(t=>t.Clip))
        {
            var gather=PcSpiritBombVisualContext.Gathering(t.Context);rb.Presentation=null;rb.PhysicalVisuals=null;
            rb.Events=[new(0,false,0,t.Action,0,!gather&&t.Result==0,false,gather?PcBattleEventKind.SpiritCharge:PcBattleEventKind.SpiritThrow)];rb.EventCursor=0;
            rb.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,58,t.Target!.Value){Scene=6,Context=t.Context}};
            rasterGame.BeginBattlePresentation();Check(rb.Presentation!.SkillClip==t.Clip,"Native Spirit clip selected");
            var outcome=new BattleResultState(t.Result==0?0:1,t.Result==0?0:t.Result-1,0);
            var (actual,_)=PcRaditzSceneReference.BuildSpiritBomb(source,graphics,t.Target.Value,t.Air,t.Flags,(t.Context&4)!=0?6:0,PcSpiritBombVisualContext.Effect(t.Context),gather?129:0,outcome,Texture,
                (frame,m,v,layers)=>{rb.Presentation!.Frame=frame;var fill=bank.Clips[t.Clip].Visuals.Frames[frame].Fills[0] is not null;Check(PcBattleRenderer.Render(rasterGame,includeTerrain:false).SequenceEqual(layers.Reference(m,v,actors:true,fill:fill)),"Native Spirit ordered sprites/layers match source frame");rasters++;},grouped:addedOnly);
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Whole Spirit motion/visibility/cues/layers match source");
            foreach(var frame in new[]{0,rb.Presentation!.Frames/2,rb.Presentation.Frames-1})
            {rb.Presentation.Frame=frame;var saved=rasterGame.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(rasterGame)),"Spirit saved clock and pixels restore exactly");saves++;}
            clips++;Console.WriteLine($"Spirit source clip{clips}: target{t.Target}/context{t.Context}/result{t.Result}/air{t.Air}; {rasters} exact composites.");
        }
        var audio=audioPath is null?null:new PcAudioBank(audioPath);var root=PcCapturePaths.Root(content,output);
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)g.AdvanceEvent();}
        void VerifyTurn(PcSession g,string name,bool gather,int action)
        {
            var b=g.State.Battle!;var index=b.Events.FindIndex(e=>e.Kind==(gather?PcBattleEventKind.SpiritCharge:PcBattleEventKind.SpiritThrow));
            Check(index>=0&&b.SkillVisuals?.TryGetValue(index,out _)==true,"Actual Spirit action records native display owner: "+name);
            var visual=b.SkillVisuals![index];Check(visual.Scene==6&&visual.Action==action&&PcSpiritBombVisualContext.Gathering(visual.Context)==gather,"Actual charge/small/charged context matches gameplay");
            while(b.EventCursor<index)g.AdvanceEvent();g.BeginBattlePresentation();
            for(var tick=0;b.Presentation!.NativeHeader is not null&&tick<4096;tick++)
            {
                if(g.NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page})
                    g.ConfirmNativeSelection();
                g.TickMotionAudioRelease();g.TickBattlePresentation();
            }
            Check(b.Presentation!.NativeHeader is null,"Spirit source header completes before the movie");
            b.Presentation.Frame=b.Presentation.Frames/2;
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(g)),"Actual Spirit mid-scene save restores pixels");saves++;turns++;
            File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);
            Check(PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(
                PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Spirit save retains the full battle drawing");
            if(audio is not null&&b.Presentation.SkillClip is not null)
            {
                var mixer=new PcAudioMixer(audio){Volume=1};var play=new PcBattleAudioPlayback(audio,mixer);play.Synchronize(copy);var key=PcBattleAudioPlayback.Key(bank.Clips[b.Presentation.SkillClip!.Value].Motion);var cursor=b.Presentation.Frame*32000/60;
                if(bank.Clips[b.Presentation.SkillClip.Value].Motion.Cues.Length==0)
                    Check(play.ActiveCue is null&&play.SamplePosition is null,"Source-silent gather does not invent an effect timeline");
                else
                {Check(play.ActiveCue==key&&play.SamplePosition==cursor,"Spirit finite PCM resumes exact saved sample cursor");var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(audio.Clip(key).Samples.AsSpan(cursor*2,512).ToArray()),"Spirit saved PCM samples equal bundled segment");pcm+=2;}
            }
            if(audio is not null&&b.Presentation.NativeSkill is not null)
            {
                var liveMixer=new PcAudioMixer(audio){Volume=1};
                var loadedMixer=new PcAudioMixer(audio){Volume=1};
                new PcBattleAudioPlayback(audio,liveMixer).Synchronize(g);
                new PcBattleAudioPlayback(audio,loadedMixer).Synchronize(copy);
                var expected=new short[512];var actual=new short[512];
                liveMixer.Mix(expected);loadedMixer.Mix(actual);
                Check(expected.SequenceEqual(actual),"Native Spirit sound matches after saved continuation");pcm++;
            }
            void Reject(Action<JsonObject> mutate)
            {var json=JsonNode.Parse(saved)!.AsObject();mutate(json);try{_=PcSession.Restore(content,json.ToJsonString());}catch(Exception ex)when(ex is ArgumentException or InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Spirit saved scene accepted");}
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Context"]=3);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["PlayerIdentity"]=0);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Action"]=9);
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,Enemies=b.Enemies,b.SpiritBomb});
            while(g.BattlePresentationActive){g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Spirit saved presentation preserves exact remaining future");}
            Check(resources==JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,Enemies=b.Enemies,b.SpiritBomb}),"Spirit playback does not charge twice,repeat damage/Ki/hand changes or advance gameplay RNG");Drain(g);
        }
        foreach(var air in new[]{false,true})
        {
            var g=Fixture(air);g.CommitRound([new(0,0,6,0)]);VerifyTurn(g,"spirit-native-start-"+air,true,53);
            g.CommitRound([new(0,-1,PcSession.KeepSpiritBomb,0)]);VerifyTurn(g,"spirit-native-keep-"+air,true,53);
            g.CommitRound([new(0,-1,PcSession.ThrowSpiritBomb,0)]);VerifyTurn(g,"spirit-native-small-"+air,false,53);
            g=Fixture(air);g.State.Battle!.SpiritBomb=new(){Owner=0,Charge=133};g.CommitRound([new(0,-1,PcSession.ThrowSpiritBomb,0)]);VerifyTurn(g,"spirit-native-large-"+air,false,54);
            g=Fixture(air);g.State.Battle!.SpiritBomb=new(){Owner=0,Charge=133};g.CommitRound([new(0,-1,PcSession.KeepSpiritBomb,0)]);VerifyTurn(g,"spirit-native-forced-"+air,false,54);
        }
        if(addedOnly)
        {
            foreach(var air in new[]{false,true})foreach(var map in new[]{9,10})
            {
                var g=Fixture(air,104,map);g.State.Battle!.SpiritBomb=new(){Owner=0,Charge=133};g.CommitRound([new(0,-1,PcSession.ThrowSpiritBomb,0)]);VerifyTurn(g,$"spirit-expanded-104-{map}-{air}",false,54);
            }
            foreach(var charged in new[]{false,true})foreach(var air in new[]{false,true})
            {
                var g=Fixture(air,encounter:19);g.State.Party[0].BodyFlags=208;
                Check(!g.BattleOrderTargets(0,0,6).Contains(PcSession.AllBattleTargets),"Starting Spirit charge never offers manual all-target selection");
                var before=g.Save();var refused=false;try{g.CommitRound([new(0,0,6,PcSession.AllBattleTargets)]);}catch(ArgumentException){refused=true;}Check(refused&&g.Save()==before,"Manual all-target charge refuses atomically");guards++;
                g.State.Battle!.SpiritBomb=new(){Owner=0,Charge=(byte)(charged?133:129)};g.CommitRound([new(0,-1,PcSession.ThrowSpiritBomb,0)]);
                var b=g.State.Battle!;byte state=(byte)(charged?197:193);var contacts=0;
                for(var i=0;i<b.Events.Count;i++)if(!b.Events[i].EnemyActor&&b.Events[i].Kind is PcBattleEventKind.SpiritCharge or PcBattleEventKind.SpiritThrow)
                {
                    var e=b.Events[i];Check(b.SkillVisuals?.TryGetValue(i,out _)==true,"Each forced group Spirit contact owns its native scene");var v=b.SkillVisuals![i];
                    var expected=PcReferenceSpiritBomb.Result(rom,state,e.Action,v.Result==0?0:1,Math.Max(0,v.Result-1),e.Damage);state=(byte)expected.State;contacts++;
                }
                Check(contacts==5&&(b.SpiritBomb?.Charge??0)==state,"Five group contacts retain original per-contact charge/release behavior");
                VerifyTurn(g,$"spirit-forced-group-{charged}-{air}",false,charged?54:53);
            }
        }
        return [$"Native Spirit presentation:{checks} checks/{rasters} exact source composites/{clips} source clips/{turns} actual isolated turns/{saves} saved pixel owners/{guards} malformed scene refusals/{pcm} exact saved PCM checks. Captures:{root}","Retained finite projections and native public-command continuation are separate checks. Whole original battle alignment and earned campaign acceptance remain open. No original CPU/window/audio device/player save writes."];
    }
}
