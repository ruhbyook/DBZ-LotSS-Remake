using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static class PcGinyuSoloWinChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var root=PcCapturePaths.Root(content,output);
        var paths=new[]{"VictorySave","EarnedSoloDefeat","EarnedParty"}.ToDictionary(k=>k,k=>inputs.RootElement.GetProperty(k).GetString()!);
        var original=paths.ToDictionary(p=>p.Key,p=>File.ReadAllBytes(p.Value));var checks=0;var futures=0;var guards=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        PcSession Load(string name)=>PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original[name]));
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> input)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Solo outcome is canonical before input");input(g);input(copy);Check(copy.Save()==g.Save(),"Solo outcome has an exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed solo outcome accepted");}
        var baseline=Load("VictorySave");Check(baseline.State.Story?.GinyuSolo?.Phase==PcGinyuSoloPhase.VictorySceneRequest,"Retained component actually stops at the solo victory request");
        Check(baseline.StoryNeedsTicks,"Solo victory must have a continuation instead of a frozen field");
        var source=new OriginalEffectData(rom);
        var gate=Convert.FromHexString("AD4816101AADD801C932D013AD71012908D00CADA30EC951D005ADFA1530016B");
        for(var i=0;i<gate.Length;i++)Check(source.ReadByte(0x03FD64+i)==gate[i],"Source03:FD64 tests the negative completion bit, not victory equality");
        Check(source.ReadByte(0x008FB2)==0x22&&source.ReadWord(0x008FB3)==0xFD64&&source.ReadByte(0x008FB5)==3,"Field reconstruction calls the source handoff before resuming script32");
        foreach(var survivor in new[]{43,46})
        {
            var g=Load("VictorySave");var solo=g.State.Story!.GinyuSolo!;solo.Arrival.Survivor=survivor;solo.Arrival.RelocatedNpcIds=[81,survivor==43?83:82];
            var resources=Json(new{g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins});var outcome=Json(g.State.Party.Single());var expected=solo.Arrival.WaitingOrder.Select(c=>g.State.StoredParty.Single(p=>p.Curve==c)).ToArray();
            Step(g,s=>s.TickStory());solo=g.State.Story!.GinyuSolo!;
            Check(solo.Phase==PcGinyuSoloPhase.PartyBattleRequest&&solo.Victory&&Json(solo.SoloOutcome!)==outcome,"Victory retains the actual post-XP Goku outcome without healing or replacing it");
            Check(solo.NextEncounter==(survivor==43?105:104)&&Json(g.State.Party)==Json(expected),"Victory restores the stored waiting order and requests the original unswapped group");
            Check(new[]{11,28,29}.All(f=>g.QuestFlag(f))&&resources==Json(new{g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins}),"Victory handoff sets only the named chapter flags and preserves all resources and stored records");
            Reject(g,s=>s.Story!.GinyuSolo!.NextEncounter=81);Reject(g,s=>s.Story!.GinyuSolo!.SoloOutcome!.Hp=0);Reject(g,s=>s.StoryFlags.Remove("quest:11"));Reject(g,s=>s.Story!.GinyuSolo!.BodyState=2);
            File.WriteAllText(Path.Combine(root,$"solo-win-{survivor}-party-request.pcsave.json"),g.Save());
            Step(g,s=>s.TickStory());Check(g.State.Battle?.Encounter==(survivor==43?105:104)&&g.State.Story?.GinyuParty is not null,"The next tick enters the waiting-party fight");
            var orders=g.PlanningPlayers.Select((player,card)=>new PcOrder(player,card,0,g.BattleOrderTargets(player,card,0).First())).ToArray();
            Step(g,s=>s.CommitRound(orders));while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());
            File.WriteAllText(Path.Combine(root,$"solo-win-{survivor}-first-round.pcsave.json"),g.Save());
        }
        var loss=Load("EarnedSoloDefeat");var lossXp=loss.State.Party[0].Experience;var stored=Json(loss.State.StoredParty);
        Check(loss.State.Phase==PcPhase.Defeat&&loss.State.Story?.GinyuSolo?.BodyState==2,"Retained earned switched-body loss is separate from the controlled victory");
        while(loss.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(loss,s=>s.AdvanceEvent());
        Check(loss.State.Story?.GinyuSolo?.Phase==PcGinyuSoloPhase.DefeatCleanup&&loss.State.Party[0].Hp==1&&loss.State.Party[0].Experience==lossXp,"Actual scripted loss still recovers one HP without XP");
        Step(loss,s=>s.TickStory());Check(loss.State.Story?.GinyuSolo?.NextEncounter==80&&stored==Json(loss.State.StoredParty),"Switched-body loss still requests group80 and preserves prior storage");
        var party=Load("EarnedParty");Check(PcSession.Restore(content,party.Save()).Save()==party.Save(),"Existing earned waiting-party save remains canonical");
        foreach(var p in paths)Check(SHA256.HashData(File.ReadAllBytes(p.Value)).SequenceEqual(SHA256.HashData(original[p.Key])),"Retained inputs remain unchanged");
        return [$"Solo Ginyu outcome continuation:{checks} checks/{futures} exact saved futures/{guards} malformed-owner refusals. Both survivor victory branches enter original104/105;actual earned switched loss still enters80. No resources or prior stored Goku are overwritten.","Victory ancestry is a retained controlled component;the actual earned loss and imported Namek route are separately scoped. No original CPU,player writes,window,audio device ornew full campaign acceptance."];
    }
}
