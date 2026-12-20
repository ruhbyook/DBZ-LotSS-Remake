using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyGinyuWaits(PcContent content,string fixture,string manifestPath,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve earlier Ginyu wait checks.");
        Directory.CreateDirectory(output);using var manifest=JsonDocument.Parse(File.ReadAllText(manifestPath));
        var sources=manifest.RootElement.GetProperty("SourceProof").EnumerateArray().ToDictionary(p=>p.GetProperty("Pause").GetInt32(),p=>p.Clone());
        var verifiedFiles=0;
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        foreach(var source in sources.Values)
            foreach(var file in source.GetProperty("SourceFiles").EnumerateObject())
            {if(Hash(file.Name)!=file.Value.GetString())throw new InvalidDataException("Changed actual original cinematic export.");verifiedFiles++;}
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        var inputHash=Hash(fixture);host.session=PcSession.LoadSave(content,File.ReadAllText(fixture));
        if(host.session.State.Story?.TrainingReturn is not{Phase:PcTrainingReturnPhase.TravelRequest})
            throw new InvalidDataException("Ginyu wait check requires the actual native training handoff.");
        var checks=0;var futures=0;var pictures=0;var automatic=0;var pages=0;var guards=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Domain()=>JsonSerializer.Serialize(new{host.session.State.Party,host.session.State.StoredParty,
            host.session.State.Inventory,host.session.State.Hand,host.session.State.AttackRandom,
            host.session.State.DefenseRandom,host.session.State.StoryFlags,host.session.State.Zeni});
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{PcSession.Restore(content,JsonSerializer.Serialize(state));}
            catch(InvalidDataException){guards++;return;}
            throw new InvalidDataException("Invalid waiting scene clock accepted.");
        }
        host.session.TickStory();var domain=Domain();var guard=0;
        while(host.session.State.Story?.GinyuArrival is{} n)
        {
            Check(++guard<1400,"Ginyu introduction completes.");
            if(n.Phase==PcGinyuArrivalPhase.FieldRequest)break;
            if(new[]{404,562,718,875,1056}.Contains(n.Frame))
            {Check(!host.session.NamekStoryConfirmation&&host.session.StoryNeedsTicks,"Individual squad name cards advance with zero input.");automatic++;}
            if(!host.session.NamekStoryConfirmation){host.session.TickStory();continue;}
            Check(sources.TryGetValue(n.Frame,out var source)&&host.session.NamekStoryWaitAnimating,"Only the original four pages wait.");
            var frame=n.Frame;var sceneFrame=host.session.State.Story.Scene!.Frames;var startTicks=host.session.State.Ticks;
            var count=source.GetProperty("ComparedCapturedFrames").GetInt32();
            var first=source.GetProperty("SourcePrefix").GetInt32()+source.GetProperty("StableStart").GetInt32()+1;
            var directory=source.GetProperty("SourceDirectory").GetString()!;
            var originalClock=-1;
            Reject(host.session,s=>s.Story!.GinyuArrival!.WaitTicks=-1);
            Reject(host.session,s=>s.Story!.GinyuArrival!.WaitTicks=s.Ticks+1);
            Reject(host.session,s=>{s.Story!.GinyuArrival!.WaitTicks=1;s.Story.GinyuArrival.Frame=404;});
            for(var i=0;i<count;i++)
            {
                var prefix=Path.Combine(directory,$"frame{first+i:D4}");
                var original=File.ReadAllBytes(prefix+".argb32");var wram=File.ReadAllBytes(prefix+".wram");
                var clock=wram[0x4F]|wram[0x50]<<8;
                if(originalClock>=0)Check(((clock-originalClock)&65535)==1,"True waiting page advances one original clock per video frame.");
                originalClock=clock;var actual=PcEarlyStoryRenderer.Render(host.session);
                Check(actual.Length==256*224*4,"Native movie wait keeps full224-row picture.");
                for(var pixel=0;pixel<256*224;pixel++)
                    for(var channel=0;channel<3;channel++)
                        if((actual[pixel*4+channel]>>3)!=(original[pixel*4+2-channel]>>3))
                            throw new InvalidDataException($"Original Ginyu wait picture differs:page {frame},source {first+i},pixel {pixel}.");
                pictures++;
                Check(n.Frame==frame&&host.session.State.Story.Scene.Frames==sceneFrame&&Domain()==domain,
                    "Waiting changes no page,party,items,stats,flags or random draw.");
                PcSession? copy=null;
                if(i%31==0||i%16==15)
                {
                    var saved=host.session.Save();copy=PcSession.Restore(content,saved);
                    Check(copy.Save()==saved,"Waiting clock saves canonically.");copy.TickNamekStoryWait();
                }
                if(i==0)
                {
                    host.UpdateNamekStoryWaitInput(false,1.0/120,false);
                    Check(n.WaitTicks==0,"Fractional host time does not prematurely advance the page.");
                    host.UpdateNamekStoryWaitInput(false,1.0/120,false);
                }
                else host.UpdateNamekStoryWaitInput(false,1.0/60,false);
                if(copy is not null){Check(host.session.Save()==copy.Save(),"Host waiting tick matches its exact saved future.");futures++;}
            }
            Check(host.session.State.Ticks==startTicks+count&&n.WaitTicks==count,"Elapsed wait is saved separately from the canonical movie frame.");
            File.WriteAllText(Path.Combine(output,$"waiting-{frame}.pcsave.json"),host.session.Save());
            File.WriteAllBytes(Path.Combine(output,$"waiting-{frame}.rgba"),PcEarlyStoryRenderer.Render(host.session));
            var final=host.session.Save();var resumed=PcSession.Restore(content,final);resumed.ContinueNamekStoryPage();
            host.UpdateNamekStoryWaitInput(true,0,false);
            Check(host.session.Save()==resumed.Save()&&n.Frame==frame+1&&n.WaitTicks==0,"One confirmation resumes once and resets only the page wait clock.");futures++;pages++;
        }
        Check(automatic==5&&pages==4,"All five automatic cards and all four real confirmations are connected.");
        host.session.TickStory();
        Check(host.session.State.Story?.GinyuField is not null,"Corrected introduction reaches its normal field story.");
        Check(Hash(fixture)==inputHash,"Native checkpoint remains read-only.");
        File.WriteAllText(Path.Combine(output,"after-introduction.pcsave.json"),host.session.Save());
        return new{Passed=true,Checks=checks,ComparedPictures=pictures,ComparedRgb555Pixels=pictures*256*224,
            AutomaticNameCards=automatic,RealConfirmationPages=pages,SavedFutures=futures,MalformedGuards=guards,
            AuthenticatedSourceFiles=verifiedFiles,FixedSourceCycleAlignment=true,SourceAssistedCounterAncestry=true,
            NativeFixtureReadOnly=true,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true,
            WholeMovieTimingParity=false,CampaignComplete=false};
    }
}
