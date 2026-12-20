using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcStoredStoryChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string output,bool baseline)
    {
        using var input=JsonDocument.Parse(File.ReadAllText(inputsPath));var paths=new[]{"Summoning","Goku47","Goku48"}.Select(k=>input.RootElement.GetProperty(k).GetString()!).ToArray();var bytes=paths.Select(File.ReadAllBytes).ToArray();
        var root=PcCapturePaths.Root(content,output);Console.WriteLine("Stored story captures: "+root);var checks=0;var futures=0;var cases=0;var guards=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession s,Action<PcSession> action)
        {var saved=s.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Stored-story canonical input");action(s);action(copy);Check(s.Save()==copy.Save(),"Stored-story exact saved future");_=PcSession.Restore(content,s.Save());futures++;}
        var source=new OriginalEffectData(rom);var code=Convert.FromHexString("221BAC0348EBA900EBC2200A0A0A0A0AAAE220A9C09F00287EA00000B9000B100B22F18A00C0200190F2686B682261E403EEBB014CD7AC");for(var i=0;i<code.Length;i++)Check(source.ReadByte(0x03B4A2+i)==code[i],"Literal opcode2B ready/sign-bit/full-no-copy source");
        PcFighter Construct(int id,int level=28)
        {var f=PcGuruReference.Construct(rom,id,level);return new(){Curve=id,Id=f.Id,Level=f.Level,Hp=f.Hp,Ki=f.Ki,MaxHp=f.MaxHp,MaxKi=f.MaxKi,Bp=f.Bp,Experience=f.Xp,BattleDefense=(byte)f.Defense,BattleFavorite=(byte)f.Favorite};}
        PcDialogueState Last(int id,int? actor=null)
        {var op=content.Data.Messages.Single(m=>m.Id==id).Operations.Select((o,i)=>(o,i)).Last(x=>x.o.Kind=="text"&&x.o.Pages is{Length:>0});return new(){Script=id,Operation=op.i,Page=op.o.Pages!.Length-1,SourceValue=actor,SourceKind=actor is null?null:"actor"};}
        PcSession Fixture(int owner,int count,int free=-1,int flags=0)
        {
            var s=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(bytes[owner]));s.State.TestAssisted=true;s.State.Phase=PcPhase.Field;s.State.Battle=null;s.State.Dialogue=null;s.State.Flying=false;
            var ids=owner==0?new[]{0,1,2,3,4,5,6,7,9}:new[]{1,2,3,4,5,6,7,9,10};s.State.Party=ids.Take(count).Select(c=>Construct(c)).ToList();
            for(var i=0;i<s.State.Party.Count;i++){var p=s.State.Party[i];p.Hp=Math.Min(p.MaxHp,30+i);p.Ki=i;p.Status=(byte)(i+1);p.ActionCursor=(byte)(i%6);p.StatusGate=(byte)(i%2);}
            if(free>=0)s.State.Party[free].BodyFlags=(byte)flags;
            var identity=owner==0?11:0;var stored=owner==0?Construct(11,3):JsonSerializer.Deserialize<PcFighter>(Json(s.State.StoredParty.Single(p=>p.Curve==0)))!;
            stored.Hp=5;stored.Ki=1;stored.BodyFlags=128;stored.Unavailable=true;stored.PowerCard=null;stored.Kaioken=null;stored.Status=0x84;stored.ActionCursor=5;stored.QueuedAction=2;stored.Attack=3;stored.Defense=7;stored.Style=5;stored.StatusGate=1;
            s.State.StoredParty.RemoveAll(p=>p.Curve==identity);s.State.StoredParty.Add(stored);
            if(owner==0){s.State.Story=null;s.State.PendingFieldScript=52;}
            else
            {
                var field=s.State.Story!.GinyuField;var duo=s.State.Story.GinyuDuo;
                s.State.Story=new(){Stage=PcStoryStage.NamekGokuCapsule,GokuCapsule=new(){Script=owner==1?47:48,Phase=PcGokuCapsulePhase.ArrivalDialogue,Frame=content.Data.GokuCapsule.Frames.Length,OriginX=s.State.X,OriginY=s.State.Y,Survivor=46,FieldParent=field,DuoParent=duo}};
                s.State.PendingFieldScript=null;s.State.Dialogue=Last(365);
            }
            return PcSession.Restore(content,s.Save());
        }
        if(baseline)
        {
            var old=0;var d=Fixture(0,9);File.WriteAllText(Path.Combine(root,"old-dende-full-before.pcsave.json"),d.Save());try{d.TickStory();}catch(NotSupportedException e)when(e.Message.Contains("physical roster slot",StringComparison.Ordinal)){old++;}
            foreach(var owner in new[]{1,2}){var g=Fixture(owner,3);File.WriteAllText(Path.Combine(root,$"old-goku-{owner}-before.pcsave.json"),g.Save());g.AdvanceDialogue();var at=g.State.Party.FindIndex(p=>p.Curve==0);if(at>=0&&g.State.Party[at].Hp==5&&!g.PlanningPlayers.Contains(at))old++;}
            Check(old==3,"Three old full-Dende/Goku-readiness defects reproduced");return [$"Old stored-return baseline:{old} expected defects reproduced,not a fix acceptance."];
        }
        PcFighter Persistent(PcFighter p,bool battle)
        {var c=JsonSerializer.Deserialize<PcFighter>(Json(p))!;if(battle){c.BattleDefense=null;c.BattlePowerBackup=null;}return c;}
        void Reject(PcSession s,Action<JsonNode> edit)
        {var n=JsonNode.Parse(s.Save())!;edit(n);try{PcSession.Restore(content,n.ToJsonString());}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid skipped-copy owner accepted");}
        foreach(var owner in new[]{0,1,2})foreach(var variant in new[]{(3,-1,0),(8,-1,0),(9,-1,0),(9,0,0),(9,4,64),(9,8,0),(9,4,128)})
        {
            var(count,free,flags)=variant;var s=Fixture(owner,count,free,flags);var identity=owner==0?11:0;var before=s.State.Party.Select(p=>Persistent(p,owner!=0)).ToArray();var stored=JsonSerializer.Deserialize<PcFighter>(Json(s.State.StoredParty.Single(p=>p.Curve==identity)))!;
            stored.Unavailable=false;stored.BodyFlags=0xC0;stored.PowerCard=null;var otherStored=Json(s.State.StoredParty.Where(p=>p.Curve!=identity));var resources=Json(new{s.State.Inventory,s.State.Hand,s.State.Zeni,s.State.StoredGravityWins});
            var target=Enumerable.Range(0,count).FirstOrDefault(i=>s.State.Party[i].ToRecord(content.Data).SlotFlags<128,-1);if(target<0&&count<9)target=count;var copied=target>=0;
            Step(s,owner==0?x=>x.TickStory():x=>x.AdvanceDialogue());
            Check(s.State.Party.Count==count+(target==count?1:0),"Stored return never overwrites slot0 merely because party is full");
            for(var i=0;i<before.Length;i++)if(i!=target)Check(Json(Persistent(s.State.Party[i],owner!=0))==Json(before[i]),"Stored return preserves every other physical record");
            Check(Json(s.State.StoredParty.Single(p=>p.Curve==identity))==Json(stored)&&Json(s.State.StoredParty.Where(p=>p.Curve!=identity))==otherStored,"Only source banked ready flags change,without healing orother bank writes");
            if(copied)
            {stored.StatusGate=target<before.Length?before[target].StatusGate:(byte)0;Check(Json(Persistent(s.State.Party[target],owner!=0))==Json(Persistent(stored,owner!=0)),"Whole stored record copies butphysical indexed status gate stays at destination");if(owner!=0)Check(s.PlanningPlayers.Contains(target),"Restored living Goku can receive real battle orders");}
            Check(resources==Json(new{s.State.Inventory,s.State.Hand,s.State.Zeni,s.State.StoredGravityWins}),"Stored return doesnot consume resources");
            if(owner==0)
            {
                Check(s.State.Story?.Summoning is not null,"Summoning continues even when stored copy has no slot");
                for(var i=0;s.State.Story!.Summoning!.Phase!=PcSummoningPhase.GuruCutawayRequest;i++){Check(i<160,"Stored Dende branch reaches next story request");if(s.State.Dialogue is not null)Step(s,x=>x.AdvanceDialogue());else Step(s,x=>x.TickStory());}
                Check(s.State.Party.Any(p=>p.Curve==11)==copied,"Full-party formation doesnot invent an active Dende record");
                if(!copied)Reject(s,n=>n["StoredParty"]!.AsArray().First(x=>x!["Curve"]!.GetValue<int>()==11)!["Unavailable"]=true);
            }
            else
            {
                Check(s.State.Battle?.Encounter==(owner==1?77:78),"Both early Goku branches resume their actual encounter");
                if(!copied)
                {
                    var key=owner==1?"GinyuField":"GinyuDuo";Check(JsonNode.Parse(s.Save())!["Story"]![key]!["GokuRestoreSkipped"]!.GetValue<bool>(),"Saved owner records full-party skipped Goku copy");Reject(s,n=>n["Story"]![key]!["GokuRestoreSkipped"]=false);
                    var old=JsonNode.Parse(s.Save())!;old["Story"]![key]!.AsObject().Remove("GokuRestoreSkipped");var bank=old["StoredParty"]!.AsArray().First(x=>x!["Curve"]!.GetValue<int>()==0)!;bank["BodyFlags"]=128;bank["Unavailable"]=true;
                    var repaired=PcSession.Restore(content,old.ToJsonString());Check(repaired.State.Party.All(p=>p.Curve!=0)&&repaired.State.StoredParty.Single(p=>p.Curve==0).Hp==5&&JsonNode.Parse(repaired.Save())!["Story"]![key]!["GokuRestoreSkipped"]!.GetValue<bool>(),"Older full-party arrival repairs bank readiness/skipped marker without inserting orhealing");
                }
                else
                {
                    var raw=JsonNode.Parse(s.Save())!;var p=raw["Party"]!.AsArray().First(x=>x!["Curve"]!.GetValue<int>()==0)!;p["BodyFlags"]=128;var loaded=PcSession.Restore(content,raw.ToJsonString());Check(loaded.PlanningPlayers.Contains(target)&&loaded.State.Party[target].Hp==5&&loaded.State.Party[target].Ki==1,"Affected older early-arrival save repairs only ready flags");
                    p["Hp"]=0;var dead=PcSession.Restore(content,raw.ToJsonString());Check(dead.State.Party[target].Hp==0&&dead.State.Party[target].BodyFlags==128,"Presence repair doesnot resurrect a KO");
                    p["Hp"]=5;p["Unavailable"]=true;var unavailable=PcSession.Restore(content,raw.ToJsonString());Check(unavailable.State.Party[target].Unavailable&&unavailable.State.Party[target].BodyFlags==128,"Presence repair doesnot ready intentionally unavailable active records");
                }
            }
            if(count==9&&free==-1)File.WriteAllText(Path.Combine(root,$"stored-owner-{owner}-full.pcsave.json"),s.Save());cases++;
        }
        // Source native29 has no Goku record to isolate after a full2B failure.
        // The PC correction uses the already-readied real stored Goku,never a
        // zeroed physical buffer or an invented/healed character.
        var solo=Fixture(2,9);var banked=solo.State.StoredParty.Single(p=>p.Curve==0);banked.Unavailable=false;banked.BodyFlags=0xC0;
        solo.State.Story=new(){Stage=PcStoryStage.NamekGokuCapsule,GokuCapsule=new(){Script=50,Phase=PcGokuCapsulePhase.ChallengeDialogue,OriginX=solo.State.X,OriginY=solo.State.Y,Survivor=43,ActorsRelocated=true,RelocatedNpcIds=[81,83]}};
        solo.State.StoryFlags.Add("quest:34");solo.State.StoryFlags.Add("quest:30");solo.State.Dialogue=Last(240,43);solo=PcSession.Restore(content,solo.Save());var waiting=Json(solo.State.Party);var waitingIds=solo.State.Party.Select(p=>p.Curve).ToArray();var prepared=Persistent(banked,true);prepared.StatusGate=solo.State.Party[0].StatusGate;var actual=Json(prepared);
        Step(solo,x=>x.AdvanceDialogue());Check(solo.State.Party.Count==1&&Json(Persistent(solo.State.Party[0],true))==actual&&Json(solo.State.StoredParty.Where(p=>waitingIds.Contains(p.Curve)).OrderBy(p=>Array.FindIndex(waitingIds,c=>c==p.Curve)))==waiting,"Full-party solo correction preserves actual Goku andstores real waiting fighters");
        Step(solo,x=>x.TickStory());Check(solo.State.Battle?.Encounter==81&&solo.State.Party[0].Hp==5&&solo.State.Party[0].Ki==1,"Full-party handoff reaches Ginyu without healing Goku");File.WriteAllText(Path.Combine(root,"stored-full-goku-solo81.pcsave.json"),solo.Save());
        for(var i=0;i<paths.Length;i++)Check(SHA256.HashData(File.ReadAllBytes(paths[i])).SequenceEqual(SHA256.HashData(bytes[i])),"Retained input stays unchanged");
        return [$"Stored story returns:{checks} checks/{futures} saved futures/{cases} controlled owner cases/{guards} malformed refusals. Dende full-party formation,both Goku arrivals,source bank flags/copy/vacancy rules,old-save presence repair andfull-party solo handoff pass.","Assisted roster/flag fixtures are not earned campaign acceptance. Full-party solo Goku uses the actual prepared banked record as an explicit PC correction to the source's zeroed empty-Goku result;HP/Ki/XP/BP are not granted."];
    }
}
