using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcEarlyFirstFriezaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var path=inputs.RootElement.GetProperty("Origin").GetString()!;
        var original=File.ReadAllBytes(path);var origin=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));var root=PcCapturePaths.Root(content,output);
        Console.WriteLine("Early Frieza captures: "+root);var checks=0;var futures=0;var guards=0;var trials=0;var victories=0;var rendered=0;var following=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> input)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Early Frieza state is canonical");input(g);input(copy);Check(copy.Save()==g.Save(),"Early Frieza input has exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed early Frieza owner accepted");}
        PcSession Fixture(bool lethal,int seed,bool full)
        {
            var g=PcSession.Restore(content,origin.Save());g.State.TestAssisted=true;g.State.Phase=PcPhase.Battle;g.State.AttackRandom=(ushort)seed;
            var p=g.State.Party[0];p.Hp=p.MaxHp;p.Unavailable=false;p.BodyFlags=192;p.Bp=lethal?0x700000:10000;p.BattlePowerBackup=p.Bp;
            var b=g.State.Battle!;b.Round=1;b.Events.Clear();b.EventCursor=0;b.Enemies[0].Hp=lethal?500:301;b.Enemies[0].Bp=lethal?1:10000;b.Enemies[0].Attack=1;b.Enemies[0].Defense=8;b.Enemies[0].Style=0;b.Enemies[0].Status=255;
            g.State.Hand[0]=new(8,8,0);if(full)while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(1,200));return g;
        }
        PcSession Won(bool lethal,bool full)
        {
            for(var seed=0;seed<4096;seed++)
            {
                var g=Fixture(lethal,seed,full);g.CommitRound([new(0,0,0,0)]);trials++;
                if(g.State.Phase!=PcPhase.Victory||g.State.Battle!.Enemies[0].Hp!=(lethal?0:300))continue;
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,s=>s.AdvanceEvent());return g;
            }
            throw new InvalidOperationException("Controlled early-victory component needs a source drop/outcome seed");
        }
        foreach(var (lethal,full) in new[]{(false,false),(false,true),(true,false),(true,true)})
        {
            var g=Won(lethal,full);var suffix=$"{(lethal?"ko":"threshold")}-{(full?"full":"room")}";var xp=g.State.Party[0].Experience;var stock=g.State.Inventory.ToList();
            var resources=Json(new{g.State.StoredParty,g.State.StoredGravityWins,g.State.Zeni});
            Step(g,s=>s.CompleteVictory());File.WriteAllText(Path.Combine(root,"early-first-win-"+suffix+".pcsave.json"),g.Save());
            Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.EarlyVictoryRequest,"Actual first-form outcome reaches the retained early request");
            Check(g.StoryNeedsTicks,"Early first-form victory must resume rewards and Piccolo story");
            var messages=new List<int>();var limit=0;
            while(g.State.Story!.Frieza!.Phase!=PcFirstFriezaPhase.CaptionFadeOut)
            {
                Check(++limit<1800,"Early reward/transformation continuation reaches the original cutaway");
                if(g.State.Dialogue is{} d)
                {
                    var saved=g.Save();Check(!g.CurrentDialoguePage!.Text.Contains("[source]"),"Early battle-family text resolves its actor fragment");
                    Check(PcEarlyStoryRenderer.Render(g).Length==256*224*4&&g.Save()==saved,"Early victory screen renders without changing the saved owner");rendered++;
                    messages.Add(d.Script);Step(g,s=>s.AdvanceDialogue());
                }
                else{Check(g.StoryNeedsTicks,"Early victory has a ticking native owner");Step(g,s=>s.TickStory());}
            }
            Check(g.State.Party[0].Experience==xp+8000,"Original first form grants8000XP once before the cutaway");
            var expected=stock.ToArray();
            Check(Json(g.State.Inventory)==Json(expected),"Original strict empty drop row leaves both ordinary and full inventory unchanged");
            Check(messages.Contains(65536+248)&&messages.Contains(65536+61)&&!messages.Contains(65536+100),"Original transformation texts retain the battle family without inventing an item receipt");
            Check(resources==Json(new{g.State.StoredParty,g.State.StoredGravityWins,g.State.Zeni}),"Rewards and transformation preserve earlier stored fighters,gravity history and money");
            Check(g.State.FirstFriezaField!.Opponent is{Id:54,Hp:520,Ki:360},"Transformation initializes fresh second-form stats before the field callback takes control");
            Reject(g,s=>s.FirstFriezaField!.Opponent!.Id=53);Reject(g,s=>s.Story!.Frieza!.Timer=999);
            var waiting=g.State.Party.Select(p=>new{p.Curve,p.Hp,p.Ki,p.Experience,p.Level,p.Bp}).ToArray();var oldGoku=Json(g.State.StoredParty.Single(p=>p.Curve==0));
            for(var i=0;g.State.Story is not null;i++)
            {
                Check(i<200,"Early-victory cutaway returns playable Piccolo control");
                if(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());else Step(g,s=>s.TickStory());
            }
            Check(g.State.FirstFriezaField!.Arrived&&g.State is{Map:22,X:2240,Y:1256,WorldPlayerGroup:2,Phase:PcPhase.Field},"Early victory uses the normal Piccolo arrival field");
            var returned=g.State.StoredParty.Where(p=>waiting.Any(w=>w.Curve==p.Curve)).OrderBy(p=>p.Curve).Select(p=>new{p.Curve,p.Hp,p.Ki,p.Experience,p.Level,p.Bp});
            Check(Json(returned)==Json(waiting.OrderBy(p=>p.Curve)),"Cutaway stores the actual post-reward waiting party without healing it");
            Check(g.State.Party[0].Curve==2&&g.State.Party.All(p=>p.Hp==p.MaxHp&&p.Ki==p.MaxKi)&&oldGoku==Json(g.State.StoredParty.Single(p=>p.Curve==0)),"Only the original selected Piccolo/revival roster is healed;stored Goku remains intact");
            File.WriteAllText(Path.Combine(root,"early-piccolo-field-"+suffix+".pcsave.json"),g.Save());victories++;
            if(!lethal&&!full)
            {
                // Isolate the next owner with the original queued meeting
                // request. This is an explicit component,not earned travel.
                var next=PcSession.Restore(content,g.Save());next.State.PendingFieldScript=57;
                Step(next,s=>Check(s.ContinuePendingStory(),"Queued original unfused meeting has its native owner"));
                for(var tick=0;next.State.Battle is null;tick++)
                {
                    Check(tick<64,"Early-victory history permits the following Frieza encounter");
                    if(next.State.Dialogue is not null)Step(next,s=>s.AdvanceDialogue());else Step(next,s=>s.TickStory());
                }
                Check(next.State.Story?.Frieza?.Combat is not null&&next.State.Battle is{Encounter:83,Round:1}&&next.State.Battle.Enemies.Single() is{Id:53,Hp:500,Ki:360},"The later meeting starts the original fresh first-form fight without reusing the retained second form");
                File.WriteAllText(Path.Combine(root,"early-piccolo-next-frieza.pcsave.json"),next.Save());following++;
            }
        }
        var stoppedPath=inputs.RootElement.GetProperty("EarlierStopped").GetString()!;var stoppedBytes=File.ReadAllBytes(stoppedPath);var resumed=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(stoppedBytes));var oldXp=resumed.State.Party[0].Experience;
        Check(resumed.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.EarlyVictoryRequest&&resumed.StoryNeedsTicks,"The exact earlier stopped save now has its continuation");
        Step(resumed,s=>s.TickStory());Check(resumed.State.Party[0].Experience==oldXp+8000,"Loading an earlier stopped save grants the pending XP exactly once");
        Check(SHA256.HashData(File.ReadAllBytes(stoppedPath)).SequenceEqual(SHA256.HashData(stoppedBytes)),"Earlier stopped input remains unchanged");
        // Original source guards pin the control path,not just the PC expectation.
        var source=new OriginalEffectData(rom);Check(source.ReadWord(0x1D949A)==0&&source.ReadWord(0x1D949C)==0&&content.Data.BattleDropChoices[83].All(row=>row.Length==0),"Source first-form drop row is strictly empty at every latch,including zero");var callback=Convert.FromHexString("AD400CF012A524297FC90DF00AA9088524A98422A185046B");
        for(var i=0;i<callback.Length;i++)Check(source.ReadByte(0x03FD25+i)==callback[i],"Source first-Frieza callback requests scene8 after a planning return except Game Over");
        var transform=Convert.FromHexString("A92A208FC9A91685ABA90485B664AC6B");for(var i=0;i<transform.Length;i++)Check(source.ReadByte(0x059065+i)==transform[i],"Original reward finish requests effect2A and transformation owner16");
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0xC40,1);new OriginalBattleMenuRestoration(memory).Restore();Check(memory.ReadByte(0xC40)==2&&(memory.ReadByte(0x24)&127)==2,"Transformed battle reentry retains the positive planning count inspected by03:FD25");
        var normal=Fixture(false,1,false);normal.State.Party[0].Bp=1;normal.State.Party[0].BattlePowerBackup=1;normal.State.Battle!.Enemies[0].Hp=500;var before=normal.State.Party[0].Experience;
        Step(normal,s=>s.CommitRound([new(0,0,0,0)]));while(normal.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count)Step(normal,s=>s.AdvanceEvent());
        Check(normal.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut&&normal.State.FirstFriezaField!.Opponent!.Id==53&&normal.State.Party[0].Experience==before,"Ordinary living first-round interruption remains separate and grants no XP");
        Check(!origin.StoryNeedsTicks&&origin.State.Phase==PcPhase.Defeat,"The retained required-Gohan defeat still cannot start Piccolo's arrival");
        Check(SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(original)),"Earlier native input remains unchanged");
        return [$"Early first-Frieza victory:{checks} checks/{futures} exact saved futures/{guards} malformed refusals/{victories} controlled victory continuations/{rendered} unchanged-state renders/{following} subsequent native encounter/{trials} isolated seed proposals. Source rewards,threshold/lethal outcomes,strict no-drop/full-bag paths,transformation andnormal Piccolo field return pass.","These altered-stat/seed components are not earned campaign play. Ordinary no-XP first-round interruption and Gohan defeat remain separate;no ROM/core inplayer,original CPU,player writes,window,audio device orhuman Ki use."];
    }
}
