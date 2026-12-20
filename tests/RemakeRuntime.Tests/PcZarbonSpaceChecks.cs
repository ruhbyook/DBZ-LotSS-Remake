using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static class PcZarbonSpaceChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var guards=0;var source=new OriginalEffectData(rom);
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical post-Zarbon space save");action(g);action(copy);Check(g.Save()==copy.Save(),"Post-Zarbon space saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed post-Zarbon space state accepted");}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        string Records(IEnumerable<PcFighter> records)=>JsonSerializer.Serialize(records.OrderBy(p=>p.Curve));
        Check(source.ReadWord(0x04D937+8*2)==120&&source.ReadByte(0x04D977+8)==6&&source.ReadByte(0x04D997+8)==255&&source.ReadByte(0x04D9B7+8)==20&&source.ReadByte(0x04D9D7+8)==255,"Source tag08 selects message120/map20/scene06 without changing cinematic or script");
        var cleanup=Convert.FromHexString("A52410189C71169C78169C7F169C86169C8D169C69169C48169CD9016B");
        for(var i=0;i<cleanup.Length;i++)Check(source.ReadByte(0x03C1BF+i)==cleanup[i],"Native27 retires all five actors only after scene high bit");
        Check(content.Data.VegetaDeparture.FadeOut.Length==48&&content.Data.TrainingJourney.FieldEntryBrightness.Length==33,"Source fade82 and field-entry durations");
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"namek-five-pod-scene-request")));
        var party=Records(g.State.Party);var stored=Records(g.State.StoredParty);var resources=Resources(g);var inventory=JsonSerializer.Serialize(g.State.Inventory);var zeni=g.State.Zeni;var flags=g.State.StoryFlags.Order().ToArray();var order=g.State.Party.Select(p=>p.Curve!.Value).ToArray();
        var originalGoku=JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0));var day=g.GokuTravelDays;
        Check(day==5&&g.StoryNeedsTicks,"Actual retained day5 and saved scene08 request continue");
        for(var i=0;i<48;i++)
        {
            Step(g,x=>x.TickStory());
            Check(Records(g.State.Party)==party&&Records(g.State.StoredParty)==stored&&Resources(g)==resources&&flags.SequenceEqual(g.State.StoryFlags.Order()),"Arrival fade preserves earned party/resources/flags");
            if(i==0){Reject(g,s=>s.Story!.Zarbon!.Return!.Timer=0);Reject(g,s=>s.Story!.Zarbon!.Return!.Timer=48);}if(i<47)Check(g.State.Map==16&&g.State.Story!.Zarbon!.Return!.PodOffset==192,"Five actors remain through the actual exit fade");
        }
        Check(g.State.Map==20&&g.State.Story!.Zarbon!.Return is{Phase:PcZarbonReturnPhase.CaptionFadeIn,PodOffset:0}&&g.State.Story.Scene?.Kind==PcEarlySceneKind.NamekZarbonSpaceCaption,"Caption loader retires pods once and selects original map14hex");
        Reject(g,s=>s.Map=16);Reject(g,s=>s.Story!.Zarbon!.Return!.PodOffset=192);Reject(g,s=>s.Story!.Scene=null);Reject(g,s=>s.Dialogue=new(){Script=120});
        for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
        Check(g.State.Dialogue?.Script==120&&g.CurrentDialoguePage!.Text.Contains("space",StringComparison.OrdinalIgnoreCase)&&!g.StoryNeedsTicks,"Actual space caption waits for player acknowledgment");
        Check(PcEarlyStoryRenderer.Render(g).Where((_,i)=>(i&3)!=3).All(b=>b==0),"Source caption backdrop contains only text over black");
        File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-space-caption"),g.Save());
        Reject(g,s=>s.Dialogue!.Script=121);Reject(g,s=>s.Story!.Zarbon!.Return!.Timer=1);Reject(g,s=>s.Story!.Scene!.Actors.Add(new(5,0,0,0)));
        for(var guard=0;g.State.Dialogue is not null;guard++){Check(guard<10,"Bounded space caption pages");Step(g,x=>x.AdvanceDialogue());}
        Check(g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.SpaceExit&&g.StoryNeedsTicks,"Caption acknowledgment requests real scene06");
        for(var i=0;i<48;i++)Step(g,x=>x.TickStory());
        Check(g.State.Map==62&&g.State.RoomDoor==159&&g.State.X==76&&g.State.Y==112&&g.State.WorldPlayerGroup==0&&g.State.Story!.GokuShip?.Phase==PcGokuShipPhase.ShipFade,"Scene06 resumes actual native ship owner");
        Check(JsonSerializer.Serialize(g.State.Party.Single())==originalGoku&&g.QuestFlag(1)&&g.GokuTravelDays==day,"Actual stored Goku restored without fabricated healing/level/XP;day5 retained");
        Check(Records(g.State.StoredParty.Where(p=>order.Contains(p.Curve??-1)))==party&&g.State.GokuShipField!.NamekOrder.SequenceEqual(order)&&Resources(g)==resources,"Earned Namek party stored intact and in order;resources unchanged");
        Check(g.State.StoryFlags.Where(f=>f.StartsWith("quest:")&&int.Parse(f.AsSpan(6))<128).SequenceEqual(new[]{"quest:1"})&&flags.Where(f=>!f.StartsWith("quest:")||int.Parse(f.AsSpan(6))>=128).Order().SequenceEqual(g.State.StoryFlags.Where(f=>!f.StartsWith("quest:")||int.Parse(f.AsSpan(6))>=128).Order()),"Only source transient quest bank resets");
        for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==352,"Actual script50 flag01 branch uses message0160");
        while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());Check(g.State.Story is null,"Ship releases ordinary Goku control");
        File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-goku-ship-field"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-goku-ship.rgba"),PcFieldRenderer.Render(g));
        for(var i=0;g.State.Story is null&&i<25;i++)Step(g,x=>x.Move(0,-1));Check(g.State.RoomDoor==158,"Actual walking enters existing gravity room");
        for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
        for(var i=0;i<16;i++)Step(g,x=>x.Move(0,1));for(var i=0;i<48;i++)Step(g,x=>x.Move(1,0));for(var i=0;i<6;i++)Step(g,x=>x.Move(0,-1));
        Check(g.State.PendingFieldScript==69&&g.State.X==128&&g.State.Y==139,"Actual ship walking reaches script45 machine");Step(g,x=>Check(x.ContinuePendingStory(),"Later training acquires existing native setup owner"));
        for(var i=0;i<3;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue!.WaitTicks==97,"Later day5 machine retains original timed choice");
        for(var i=0;i<97;i++)Step(g,x=>x.TickDialogue());Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==45,"Later gravity selection remains interactive");Check(Resources(g)==resources,"Ship walking/setup preserves the existing hand and random streams before training draws");Step(g,x=>x.ConfirmGravity());
        for(var i=0;i<66;i++)Step(g,x=>x.TickStory());Check(g.InGravityTraining&&g.State.Battle?.Encounter==91&&g.State.Story!.Gravity!.StartDay==5&&g.QuestFlag(1),"Connected later day6 training reaches actual native encounter91");
        File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-day6-training"),g.Save());
        Check(JsonSerializer.Serialize(g.State.Inventory)==inventory&&g.State.Zeni==zeni&&Records(g.State.StoredParty.Where(p=>order.Contains(p.Curve??-1)))==party,"Training card draw preserves earned Namek party,inventory and Zeni");
        return [$"Independent post-Zarbon space caption and Goku return:{futures} canonical saved futures and{guards} malformed-owner guards pass. Actual48-tick exit retires pods,tag08/message120 waits,scene06 restores earned Goku/day5 and stores the Namek party. Ordinary ship/room/machine controls reach native day6 gravity training encounter91.","No new assets/ROM/core/runtime reference dependency. Later day10 return/full Ginyu and remaining campaign,global audiovisual/input/RNG/clock fidelity and uninterrupted campaign acceptance remain unfinished."];
    }
}
