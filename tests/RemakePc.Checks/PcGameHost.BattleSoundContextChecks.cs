using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyLegacyBattleSoundContexts(PcContent content,string audioPath,string fixtures,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh legacy sound evidence.");Directory.CreateDirectory(output);
        var bank=LoadAudioBank(content,audioPath,deferSamples:true);var checks=0;var cases=0;var frames=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        byte[] Read(PcNativeEffectAudioHistory history,int owner)
        {
            var plan=history.Plan();var part=plan.Segments.Single(s=>s.Owner==owner);var player=new PcNativeEffectAudioPlayer(bank,plan,part.StartSample);var pcm=new byte[1280];
            for(var i=0;i<320;i++){player.Read(out var l,out var r);System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i*4),(short)l);System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i*4+2),(short)r);player.Advance(1);frames++;}return pcm;
        }
        foreach(var file in Directory.GetFiles(fixtures,"*-to-*-old.json").Order())
        {
            var label=Path.GetFileName(file).Replace("-old.json","");var score=int.Parse(label.Split('-')[2]);var raw=File.ReadAllText(file);var g=PcSession.Restore(content,raw);
            Check(g.Save()==raw,"Actual previous-runtime sound save remains byte-identical.");
            Check(Read(g.State.NativeEffectAudioHistory!,1).SequenceEqual(File.ReadAllBytes(Path.Combine(fixtures,label+"-old.pcm"))),"Already playing old sounds retain the exact previous-runtime PCM.");
            var earlier=JsonSerializer.Serialize(g.State.NativeEffectAudioHistory!.Runs);g.QueueBattleMenuSound(2);
            var expected=(score==1?content.Data.BattleEffectAudio!:content.Data.BattleEffectAudioByMusic!["music-2-0"+score]).Commands.Single(c=>c.Command==2);
            Check(g.State.NativeEffectAudioHistory.Runs.Count==3&&PcNativeEffectAudioData.Equal(g.State.NativeEffectAudioHistory.Runs[2].Definitions.Single(),expected),"The next request after loading uses the current score's original samples.");
            Check(JsonSerializer.Serialize(g.State.NativeEffectAudioHistory.Runs.Take(2))==earlier,"No previously selected samples are rewritten.");
            var copy=PcSession.Restore(content,g.Save());Check(copy.Save()==g.Save()&&Read(copy.State.NativeEffectAudioHistory!,2).SequenceEqual(Read(g.State.NativeEffectAudioHistory,2)),"Mixed legacy/new instrument histories have exact saved PCM futures.");
            File.WriteAllText(Path.Combine(output,label+"-continued.json"),g.Save());cases++;
        }
        Check(cases==9,"All nine genuine previous-runtime context histories are checked.");
        return new{Passed=true,Checks=checks,ActualLegacySaves=cases,ExactOldPcmWindows=cases,NewCurrentScoreRequests=cases,StereoFrames=frames,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false};
    }

    internal static object VerifyBattleSoundContexts(PcContent content,string audioPath,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh battle sound-context evidence.");Directory.CreateDirectory(output);
        var bank=LoadAudioBank(content,audioPath,deferSamples:true);var checks=0;var samples=0;var saves=0;var futures=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        string Domain(PcSession g){var n=JsonNode.Parse(g.Save())!.AsObject();n.Remove("NativeEffectAudioHistory");return n.ToJsonString();}
        PcSession Scene(int score)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            if(score==6)
            {
                // The actual public final-arrival owner supplies score6.
                g.State.Map=24;g.State.X=2048;g.State.Y=2560;g.State.Party=[PcFighter.Create(content.Data,57,0,48)];
                g.State.StoredParty=[PcFighter.Create(content.Data,9,1,25)];
                g.State.LateFriezaField=new(){Opponent=PcFighter.Create(content.Data,104),Round=4,ReadyOrder=[1]};g.State.StoryFlags.Add("quest:8");
                g.MoveFromFieldInput(0);
                for(var i=0;g.State.Battle is null;i++)
                {Check(i<2000,"Final arrival reaches its score6 battle.");if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}
            }
            else {g.State.Map=score==7?1:0;var map=content.Data.Map(g.State.Map);g.State.X=map.Width/2;g.State.Y=map.Height/2;g.BeginBattle(0);}
            Check(PcAudioCues.ForSession(g)=="music-2-0"+score,"Normal battle owner selects the expected original score.");
            return g;
        }
        PcNativeEffectAudioData Catalogue(int score)=>score==1?content.Data.BattleEffectAudio!:content.Data.BattleEffectAudioByMusic!["music-2-0"+score];
        var scenes=new[]{1,6,7}.ToDictionary(score=>score,Scene);var rows=new List<object>();
        foreach(var from in new[]{1,6,7})foreach(var to in new[]{1,6,7})
        {
            var source=PcSession.Restore(content,scenes[from].Save());Check(source.QueueBattleMenuSound(2),"Public menu acknowledgement selects source samples.");
            var initial=Copy(source.State.NativeEffectAudioHistory!);var expectedOld=Catalogue(from).Commands.Single(c=>c.Command==2);
            Check(PcNativeEffectAudioData.Equal(initial.Runs.Single().Definitions.Single(),expectedOld),"First call uses its actual original score catalogue.");
            var g=PcSession.Restore(content,scenes[to].Save());g.State.NativeEffectAudioHistory=initial;
            // Controlled adjacent-score probe; no earned campaign transition is claimed.
            var label=from+"-to-"+to;File.WriteAllText(Path.Combine(output,label+"-before.json"),g.Save());
            var state=Domain(g);var copy=PcSession.Restore(content,g.Save());g.QueueBattleMenuSound(2);copy.QueueBattleMenuSound(2);
            Check(g.Save()==copy.Save()&&Domain(g)==state,"A new sound changes no battle mechanics and has an exact saved future.");futures++;
            var history=g.State.NativeEffectAudioHistory!;var expected=Catalogue(to).Commands.Single(c=>c.Command==2);
            Check(history.Runs.Count==2&&PcNativeEffectAudioData.Equal(history.Runs[0].Definitions.Single(),expectedOld)&&
                PcNativeEffectAudioData.Equal(history.Runs[1].Definitions.Single(),expected),"New score instruments belong to the new run; the old run stays immutable.");
            var restored=PcSession.Restore(content,g.Save());Check(restored.Save()==g.Save(),"Mixed retained profiles restore canonically.");
            var plan=history.Plan();var target=plan.Segments.Single(s=>s.Owner==1);var previous=plan.Segments.Single(s=>s.Owner==0);
            Check(target.Part==expected.Parts.Single()&&previous.Part==expectedOld.Parts.Single()&&previous.EndSample<=target.StartSample,
                "The shared source voice is interrupted normally while each run keeps its own PCM.");
            var player=new PcNativeEffectAudioPlayer(bank,plan,target.StartSample);var other=new PcNativeEffectAudioPlayer(bank,restored.State.NativeEffectAudioHistory!.Plan(),target.StartSample);
            var clip=bank.Clip(target.Part.Cue);var pcm=clip.Samples;var count=Math.Min(320,clip.Frames);var bytes=new byte[count*4];
            for(var frame=0;frame<count;frame++)
            {
                player.Read(out var left,out var right);other.Read(out var copiedLeft,out var copiedRight);
                Check(left==pcm[frame*2]&&right==pcm[frame*2+1]&&left==copiedLeft&&right==copiedRight,"Actual bank PCM and saved seek match the newly selected original instrument.");
                System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(frame*4),(short)left);
                System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(frame*4+2),(short)right);
                player.Advance(1);other.Advance(1);samples++;
            }
            File.WriteAllBytes(Path.Combine(output,label+".pcm"),bytes);File.WriteAllText(Path.Combine(output,label+"-after.json"),g.Save());
            using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,label+" profile"));host.title=false;host.session=g;
            host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==g.Save()&&!fallback,"Actual managed saves retain both source instrument contexts.");saves++;
            rows.Add(new{From=from,To=to,Changed=from!=to,OldPcm=previous.Part.PcmSha256,NewPcm=target.Part.PcmSha256,Frames=count});
        }
        return new{Passed=true,Checks=checks,Contexts=3,OrderedPairs=9,ChangedPairs=6,ExactSavedFutures=futures,ManagedSaves=saves,StereoFrames=samples,Cases=rows,
            ControlledAdjacentScoreFixtures=true,EarnedTransitionCoverage=false,OriginalConvertedComponentCataloguesUsed=true,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,FullOriginalWaveformParity=false};
    }
}
