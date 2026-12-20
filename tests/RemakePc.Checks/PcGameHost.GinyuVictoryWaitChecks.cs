using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyGinyuVictoryWaits(PcContent content,string fixture,string manifestPath,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve previous healing-pod wait checks.");
        Directory.CreateDirectory(output);using var manifest=JsonDocument.Parse(File.ReadAllText(manifestPath));
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var root=manifest.RootElement;
        if(Hash(root.GetProperty("SourceReport").GetString()!)!=root.GetProperty("SourceReportSha256").GetString()!.ToUpperInvariant())
            throw new InvalidDataException("Changed original healing-pod capture report.");
        var sources=root.GetProperty("SourceProof").EnumerateArray().ToDictionary(p=>p.GetProperty("Pause").GetInt32(),p=>p.Clone());
        var authenticated=0;
        foreach(var source in sources.Values)
            foreach(var file in source.GetProperty("SourceFiles").EnumerateObject())
            {if(Hash(file.Name)!=file.Value.GetString()!.ToUpperInvariant())throw new InvalidDataException("Changed original waiting capture.");authenticated++;}
        var inputHash=Hash(fixture);using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        host.session=PcSession.LoadSave(content,File.ReadAllText(fixture));
        if(host.session.State.Story?.GinyuParty is not{Phase:PcGinyuPartyPhase.CinematicRequest})
            throw new InvalidDataException("The healing-pod check needs its connected cinematic request.");
        var checks=0;var pictures=0;var futures=0;var pages=0;var guards=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Domain()=>JsonSerializer.Serialize(new{host.session.State.Party,host.session.State.StoredParty,host.session.State.Inventory,
            host.session.State.Hand,host.session.State.AttackRandom,host.session.State.DefenseRandom,host.session.State.StoryFlags,host.session.State.Zeni});
        void Reject(Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(host.session.Save())!;edit(state);
            try{PcSession.Restore(content,JsonSerializer.Serialize(state));}
            catch(InvalidDataException){guards++;return;}
            throw new InvalidDataException("Invalid healing-pod waiting clock was accepted.");
        }
        var domain=Domain();var guard=0;
        while(host.session.State.Story?.GinyuParty is{} n)
        {
            Check(++guard<1100,"The full healing-pod scene reaches its normal field return.");
            if(!host.session.NamekStoryConfirmation){host.session.TickStory();continue;}
            Check(n.Phase==PcGinyuPartyPhase.Playback&&sources.ContainsKey(n.Frame)&&host.session.NamekStoryWaitAnimating,
                "Only an original healing-pod page owns an animated wait.");
            var source=sources[n.Frame];var first=source.GetProperty("StableStart").GetInt32()+1;
            var count=source.GetProperty("ComparedCapturedFrames").GetInt32();var directory=source.GetProperty("SourceDirectory").GetString()!;
            var frame=n.Frame;var sceneFrame=host.session.State.Story.Scene!.Frames;var startTicks=host.session.State.Ticks;
            Reject(s=>s.Story!.GinyuParty!.WaitTicks=-1);Reject(s=>s.Story!.GinyuParty!.WaitTicks=s.Ticks+1);
            Reject(s=>{s.Story!.GinyuParty!.WaitTicks=1;s.Story.GinyuParty.Frame--;s.Story.Scene!.Frames--;});
            for(var i=0;i<count;i++)
            {
                var original=File.ReadAllBytes(Path.Combine(directory,$"frame{first+i:D4}.argb32"));var actual=PcEarlyStoryRenderer.Render(host.session);
                Check(actual.Length==256*224*4,"Waiting retains the complete authored picture.");
                for(var pixel=0;pixel<256*224;pixel++)for(var channel=0;channel<3;channel++)
                    if((actual[pixel*4+channel]>>3)!=(original[pixel*4+2-channel]>>3))
                        throw new InvalidDataException($"Original healing-pod wait differs:page {frame},source {first+i},pixel {pixel}.");
                pictures++;
                Check(n.Frame==frame&&host.session.State.Story.Scene.Frames==sceneFrame&&Domain()==domain,
                    "Waiting advances no page,party,items,stats,flags or random draw.");
                PcSession? copy=null;
                if(i%8==0||i==count-1)
                {
                    var saved=host.session.Save();copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Waiting saves canonically.");
                    Check(PcEarlyStoryRenderer.Render(copy).SequenceEqual(actual),"Saved cursor resumes at the same picture.");copy.TickNamekStoryWait();
                }
                if(i==0){host.UpdateNamekStoryWaitInput(false,1.0/120,false);Check(n.WaitTicks==0,"Fractional host time does not advance early.");host.UpdateNamekStoryWaitInput(false,1.0/120,false);}
                else host.UpdateNamekStoryWaitInput(false,1.0/60,false);
                if(copy is not null){Check(host.session.Save()==copy.Save(),"The host tick matches the exact saved future.");futures++;}
            }
            Check(n.WaitTicks==count&&host.session.State.Ticks==startTicks+count,"Saved waiting time stays separate from the canonical movie frame.");
            File.WriteAllText(Path.Combine(output,$"waiting-{frame}.pcsave.json"),host.session.Save());
            var resumed=PcSession.Restore(content,host.session.Save());resumed.ContinueNamekStoryPage();host.UpdateNamekStoryWaitInput(true,0,false);
            Check(host.session.Save()==resumed.Save()&&n.Frame==frame+1&&n.WaitTicks==0,"One confirmation resumes once and resets the wait clock.");futures++;pages++;
        }
        Check(pages==7&&host.session.State.Phase==PcPhase.Field&&host.session.State.Map==16&&host.session.State.X==1976&&host.session.State.Y==856,
            "All seven pages return to the original map position.");
        Check(Hash(fixture)==inputHash,"The connected input save stays read-only.");
        File.WriteAllText(Path.Combine(output,"after-healing-pod.pcsave.json"),host.session.Save());
        return new{Passed=true,Checks=checks,ComparedPictures=pictures,ComparedRgb555Pixels=pictures*256*224,RealConfirmationPages=pages,
            SavedFutures=futures,MalformedGuards=guards,AuthenticatedSourceFiles=authenticated,FixedSequentialSourceAlignment=true,
            SourceControlledBattleFinish=true,NativeFixtureReadOnly=true,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true,
            WholeMovieTimingParity=false,CampaignComplete=false};
    }
}
