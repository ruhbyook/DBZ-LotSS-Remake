using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcLegacyFieldImportChecks
{
    internal static string[] Run(PcContent content,string fixtureDirectory)
    {
        var checks=0;var imports=0;var rounds=0;var rejected=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        void Reject(string text)
        {try{PcSession.LoadSave(content,text);}catch(InvalidDataException){rejected++;return;}throw new InvalidOperationException("Invalid or unsupported older save was imported.");}
        string? last=null;
        foreach(var number in new[]{1,4,5,6})
        {
            var path=Path.Combine(fixtureDirectory,number==1?"lotss-campaign.json":$"lotss-campaign{number}.json");var bytes=File.ReadAllBytes(path);var text=File.ReadAllText(path);last=text;
            var source=JsonNode.Parse(text)!;var memory=Convert.FromBase64String(source["game"]!["cartridge"]!["hardware"]!["memory"]!.GetValue<string>());
            int Word(int at)=>BinaryPrimitives.ReadUInt16LittleEndian(memory.AsSpan(at,2));int Long(int at)=>Word(at)|(memory[at+2]<<16);
            var g=PcSession.LoadSave(content,text);var state=g.State;imports++;
            Check(g.FrameCounter==Word(0x51)&&state.Ticks==Word(0x4F),"Both original independent frame clocks survive import exactly");
            Check(state.Map==(number==1?2:number==5?10:9)&&state.Party.Count==(number==1?2:number==4?5:8)&&state.Zeni==(number==1?40:25),"Real retained Earth/Namek saves keep their known location,physical party count and source money");
            Check(state.X==Word(0x1A2)&&state.Y==Word(0x1A4)&&state.Facing==memory[0xD59]&&state.Flying==((memory[0x1BC]&1)!=0),"Exact walking/flying field position and facing retained");
            Check(state.TrainingAllowance!.Remaining==memory[0x1E4]&&state.AttackRandom==Word(0x2F)&&state.DefenseRandom==Word(0x31),"Finite training sessions and both random streams preserved without drawing cards");
            Check(state.EncounterDelay==memory[0xAA]&&state.EncounterRate==memory[0xD8A]&&state.Region==memory[0xD8B]&&state.EncounterAvoidance==memory[0x1BE]&&state.TrainingAllowance.Map==(number==1?0:9),"Encounter timing/region/prevention and the inherited Namek training pool retained");
            for(var i=0;i<state.Party.Count;i++)
            {
                var p=state.Party[i];var at=0xB00+i*32;
                Check((p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience,p.ActionCursor,p.Status)==
                    ((int)memory[at+1],(int?)memory[at+28],(int)memory[at+2],Word(at+3),Word(at+5),(long)Long(at+7),Word(at+10),Word(at+12),Long(at+15),memory[at+19],memory[at+25]),"Actual party gains/resources/status survive conversion");
            }
            foreach(var p in state.StoredParty)
            {var at=0x2800+p.Curve!.Value*32;Check((p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.Experience)==((int)memory[at+1],(int)memory[at+2],Word(at+3),Word(at+5),(long)Long(at+7),Long(at+15)),"Stored Goku,companions and casualties retain actual resources");}
            Check(state.Inventory.Count==memory[0x1B2]&&state.Inventory.Select((item,i)=>item.Id==memory[0x100+i*2]&&item.Attributes==memory[0x101+i*2]).All(x=>x),"Full inventory and exact card attributes preserved");
            Check(state.Hand.Select((c,i)=>(c.Attack,c.Defense,c.Style)==(memory[0x143+i*6],memory[0x144+i*6],memory[0x145+i*6])).All(x=>x),"All five actual hand cards retained");
            for(var flag=0;flag<256;flag++)Check(g.QuestFlag(flag)==((memory[0x170+flag/8]&(1<<(flag%8)))!=0),"Every original quest flag retained");
            Check(state.LegacyImport?.SourceSha256==Hash(text),"Native import records exact source-file provenance");
            var saved=g.Save();Check(PcSession.LoadSave(content,saved).Save()==saved&&PcSession.Restore(content,saved).Save()==saved,"Imported progress becomes an ordinary canonical PC save");
            var clone=PcSession.Restore(content,saved);g.Move(0,0);clone.Move(0,0);Check(g.Save()==clone.Save(),"Imported walking/flying idle control has an exact saved native future");
            Check(PcFieldRenderer.Render(g).Any(b=>b!=0),"Imported native field uses bundled artwork");
            g=PcSession.Restore(content,saved);g.State.TestAssisted=true;g.BeginBattle(18);clone=PcSession.Restore(content,g.Save());
            var orders=g.PlanningPlayers.Take(5).Select((player,card)=>new PcOrder(player,card,0,0)).ToArray();g.CommitRound(orders);clone.CommitRound(orders);rounds++;
            Check(g.Save()==clone.Save()&&g.State.Battle!.Events.Count>0,"Actual imported party enters native combat without a reference ROM or original engine");
            while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count){g.AdvanceEvent();clone.AdvanceEvent();Check(g.Save()==clone.Save(),"Imported battle retains each saved event future");}
            Check(SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(bytes)),"Original player save remains byte-for-byte unchanged");
            Console.WriteLine($"Imported real older field save{number}:map{state.Map},party{state.Party.Count},training{state.TrainingAllowance.Remaining}.");
        }
        void Bad(Action<JsonNode> alter)
        {var root=JsonNode.Parse(last!)!;alter(root);Reject(root.ToJsonString());}
        void BadMemory(Action<byte[]> alter)=>Bad(root=>{var at=root["game"]!["cartridge"]!["hardware"]!;var memory=Convert.FromBase64String(at["memory"]!.GetValue<string>());alter(memory);at["memory"]=Convert.ToBase64String(memory);});
        Bad(r=>r["romIdentity"]=new string('0',64));Bad(r=>r["format"]="different-save");Bad(r=>r["game"]!["cartridge"]!["hardware"]!["memory"]="bad-base64");
        BadMemory(m=>m[0x1A0]=5);BadMemory(m=>m[0x24]=4);BadMemory(m=>m[0x71B]=128);BadMemory(m=>m[0x1D9]=128);BadMemory(m=>m[0x1A1]=128);
        BadMemory(m=>m[0x1BB]=10);BadMemory(m=>m[0x1B2]=25);BadMemory(m=>{m[0xB0A]=0;m[0xB0B]=0;});Reject("{}");
        var native=PcSession.New(content,skipOpening:true).Save();Check(PcSession.LoadSave(content,native).Save()==native,"Existing native-save load stays canonical");
        var stripped=JsonNode.Parse(last!)!;
        var progress=stripped["game"]!["cartridge"]!["hardware"]!["memory"]!.GetValue<string>();
        stripped["game"]=new JsonObject{["cartridge"]=new JsonObject{["hardware"]=new JsonObject{["memory"]=progress}}};
        var withHardware=PcSession.LoadSave(content,last!);var withoutHardware=PcSession.LoadSave(content,stripped.ToJsonString());
        withoutHardware.State.LegacyImport=withHardware.State.LegacyImport;
        Check(withHardware.Save()==withoutHardware.Save()&&!withoutHardware.Save().Contains("\"memory\""),"Processor,PPU,sound andfirmware snapshots are neither needed nor copied into native saves");
        var imported=PcSession.LoadSave(content,last!);var malformed=JsonNode.Parse(imported.Save())!;malformed["LegacyImport"]!["SourceSha256"]="invalid";Reject(malformed.ToJsonString());
        return [$"Older field import:{checks} checks/{imports} actual read-only player files/{rounds} native battle rounds/{rejected} malformed or unsupported refusals. Party/stored stats,cards,flags,money,limited training andRNG retained;native movement/render/save/combat continue. No ROM read,reference processor,sound firmware,window,audio device or player writes. Later chapters,battles,menus andactive cutscenes remain unsupported;no full campaign acceptance."];
    }
}
