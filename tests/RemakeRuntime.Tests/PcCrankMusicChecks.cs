using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcCrankMusicChecks
{
    internal static object Run(PcContent content,string returnedFieldFixture,string audioPath,string report)
    {
        var input=File.ReadAllBytes(returnedFieldFixture);var fixtureHash=Convert.ToHexString(SHA256.HashData(input));
        var runtimeHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        var bank=new PcAudioBank(audioPath);const string expected="music-0-07";var clip=bank.Clip(expected);
        var checks=0;var futures=0;var pcmFrames=0;var polls=0;var activations=0;var pages=0;var declines=0;var solved=0;
        var root=report+".checkpoints";Directory.CreateDirectory(root);var checkpoints=new List<string>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.TrainingAllowance});
        void Save(PcSession g,string name)
        {var path=Path.Combine(root,name+".pcsave.json");if(File.Exists(path))throw new IOException("Choose fresh crank music output.");File.WriteAllText(path,g.Save());checkpoints.Add(path);}
        void Step(PcSession g,Action<PcSession> action)
        {var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Crank music boundary is canonical");action(g);action(copy);Check(g.Save()==copy.Save(),"Public crank action has exact saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Crank music result remains canonical");futures++;}
        void Cue(PcSession g,PcAudioMixer mixer)
        {
            var save=g.Save();Check(PcAudioCues.ForSession(g)==expected,"Crank prompt, activation and return retain the actual cave score");
            var copy=PcSession.Restore(content,save);Check(copy.Save()==save&&PcAudioCues.ForSession(copy)==expected,"Saved crank context selects the same field score");
            var before=mixer.MusicPosition;var continuing=mixer.Music==expected;mixer.SetMusic(PcAudioCues.ForSession(g));
            if(continuing)Check(mixer.MusicPosition==before,"Entering or leaving crank dialogue does not restart the music voice");
            before=mixer.MusicPosition;for(var i=0;i<3;i++){mixer.SetMusic(PcAudioCues.ForSession(g));polls++;}
            Check(mixer.Music==expected&&mixer.MusicPosition==before,"Repeated score polling retains the live sample position");
            var output=new short[128];Check(before*2+output.Length<=clip.Samples.Length,"Bounded mixer interval is inside the qualified existing PCM");mixer.Mix(output);
            Check(output.SequenceEqual(clip.Samples.AsSpan(before*2,output.Length).ToArray()),"Crank playback produces the unchanged cave PCM at its continuing position");
            Check(mixer.MusicPosition==before+output.Length/2&&mixer.EffectVoices==0,"Score-only routing advances without a new score or an invented effect voice");
            Check(g.Save()==save,"Cue polling and mixing do not mutate gameplay or saves");pcmFrames+=output.Length/2;
        }
        foreach(var room in Enumerable.Range(35,7))foreach(var used in new[]{false,true})
        {
            // Existing declared assisted field fixture. Search, Yes, result pages,
            // native history/flag updates and return use only public game APIs.
            var g=PcCrankPromptChecks.Field(content,returnedFieldFixture,room);if(used)g.State.StoryFlags.Add("quest:"+room);
            g=PcSession.Restore(content,g.Save());var resources=Resources(g);var mixer=new PcAudioMixer(bank){Volume=1};Cue(g,mixer);
            Step(g,x=>x.Search());Check(g.State.Story?.Search is{CrankPrompt:true}&&g.State.Dialogue?.Script==227,"Real Search opens the original unfinished crank prompt");Cue(g,mixer);
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==28,"Prompt reaches its actual Yes/No choice");Cue(g,mixer);
            Step(g,x=>x.ChooseDialogue(0));Check(g.State.Story?.CaveQuest?.Script==room-2&&g.State.Dialogue?.Script==(room==39?226:room is 35 or 37 or 40?225:224),"Yes starts the actual matching cave activation script");
            if(PcAudioCues.ForSession(g)!=expected)
            {
                Save(g,"baseline-missing-crank-score");Check(Resources(g)==resources,"Baseline reaches the real activation without unrelated resource changes");
                Check(File.ReadAllBytes(returnedFieldFixture).AsSpan().SequenceEqual(input),"Baseline preserves its source fixture");
                var negative=new{Passed=false,Stage="CrankMusicRetention",Map=g.State.Map,Script=g.State.Story!.CaveQuest!.Script,Dialogue=g.State.Dialogue!.Script,ExpectedCue=expected,ActualCue=PcAudioCues.ForSession(g),ResourcesUnchanged=true,RuntimeSha256=runtimeHash,SourceSha256=fixtureHash,Checks=checks,SavedFutures=futures,Checkpoints=checkpoints,AssistedFixture=true,OriginalCpuExecuted=false,RomRead=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,WholeCampaignAccepted=false};
                File.WriteAllText(report,JsonSerializer.Serialize(negative,new JsonSerializerOptions{WriteIndented=true}));return negative;
            }
            Cue(g,mixer);Save(g,$"room{room}-{(used?"repeat":"first")}-activation");var count=0;
            while(g.State.Dialogue is not null){Check(++count<=8,"Actual crank result text terminates");Step(g,x=>x.AdvanceDialogue());Cue(g,mixer);pages++;}
            Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&g.QuestFlag(room)&&g.State.CaveProgress!.Recent==room,"Crank history and room flag complete before ordinary field return");
            Check(Resources(g)==resources,"Crank music preserves party, stock, hand, money, RNG and allowance");Cue(g,mixer);activations++;
        }
        foreach(var done in new[]{false,true})
        {
            var g=PcCrankPromptChecks.Field(content,returnedFieldFixture,35,done);var before=g.Save();var mixer=new PcAudioMixer(bank){Volume=1};Cue(g,mixer);
            Step(g,x=>x.Search());Cue(g,mixer);Step(g,x=>x.AdvanceDialogue());Cue(g,mixer);Step(g,x=>x.ChooseDialogue(1));Cue(g,mixer);
            while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());Cue(g,mixer);}
            Check(g.Save()==before,"No and solved-crank replies retain their existing no-op gameplay result");if(done)solved++;else declines++;
        }
        var neutral=PcSession.New(content,skipOpening:true);Check(PcAudioCues.ForSession(neutral)=="music-0-03","Unrelated original Earth field cue is unchanged");
        neutral.EnterRoom(0);Check(PcAudioCues.ForSession(neutral)=="music-0-04","Ordinary interior score selection is unchanged");
        Check(PcAudioCues.ForPhase(PcPhase.Battle)=="music-2-01"&&PcAudioCues.ForPhase(PcPhase.Victory)=="music-2-02"&&PcAudioCues.ForPhase(PcPhase.Defeat)=="defeat","Existing battle/outcome cue selection is unchanged");
        Check(File.ReadAllBytes(returnedFieldFixture).AsSpan().SequenceEqual(input),"Read-only field input remains unchanged");
        var result=new{Passed=true,Checks=checks,ConfirmedActivations=activations,ResultPages=pages,Declines=declines,SolvedReplies=solved,SavedFutures=futures,MixedStereoFrames=pcmFrames,UnchangedCuePolls=polls,RuntimeSha256=runtimeHash,SourceSha256=fixtureHash,Checkpoints=checkpoints,
            Scope="Cave score continuity only; finite crank sound12/92 playback remains separate",AssistedFixture=true,OriginalCpuExecuted=false,RomRead=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,WholeCampaignAccepted=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
