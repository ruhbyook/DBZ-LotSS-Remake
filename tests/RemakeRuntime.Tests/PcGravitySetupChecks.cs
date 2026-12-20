using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static class PcGravitySetupChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var futures=0;var routes=0;
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical gravity setup save");action(g);action(copy);Check(g.Save()==copy.Save(),"Gravity setup saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed gravity owner accepted");}
        Check(source.ReadWord(0x01D43B+45*2)==0xDA96&&source.ReadWord(0x01D43B+46*2)==0xDB44,"Actual gravity message handlers");
        var setup=Convert.FromHexString("13A30E5B1A51161B530B0156DE05250116303EDE");
        for(var i=0;i<setup.Length;i++)Check(source.ReadByte(0x06DE29+i)==setup[i],"Source script45 gravity scene request");
        Check(source.ReadByte(0x01DB6A)==0x6B&&source.ReadByte(0x01DB6B)==0xCE&&source.ReadByte(0x01DB6E)==0x10,"Original delay decrements through zero before release");
        foreach(var days in new[]{0,1,4,5,9,10})foreach(var setting in Enumerable.Range(0,10))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=139;g.State.Facing=1;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(content.Data,57,0,17)];g.State.Party[0].Hp=5;g.State.Party[0].Ki=1;
            g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1]};g.State.PendingFieldScript=69;
            for(var bit=0;bit<8;bit++)if((days&(1<<bit))!=0)g.State.StoryFlags.Add($"quest:{128+bit}");
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks});
            Step(g,x=>Check(x.ContinuePendingStory(),"Gravity request acquires PC owner"));
            Check(g.State.Story?.Stage==PcStoryStage.NamekGravitySetup&&g.GokuTravelDays==days,"Original travel byte retained");
            Step(g,x=>x.AdvanceDialogue());Step(g,x=>x.AdvanceDialogue());Check(g.CurrentDialoguePage!.Text.Contains((10-days).ToString()),"Actual remaining travel days substitution");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue!.WaitTicks==97&&g.State.Dialogue.Operation==4,"Event46 source countdown setup");
            Reject(g,s=>s.Story!.Gravity!.Setting=10);Reject(g,s=>s.Story!.Gravity!.SceneRequested=true);Reject(g,s=>s.Dialogue!.WaitTicks=98);Reject(g,s=>s.Dialogue!.Money=999);
            for(var tick=0;tick<97;tick++)Step(g,x=>x.TickDialogue());Check(g.CurrentDialoguePage!.Text.Contains("10x Gravity"),"Initial10x gravity label");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is{Choice:45,Operation:5},"Explicit gravity choice");
            Step(g,x=>x.AdjustGravity(-1));Check(g.SelectedGravity==100,"Left wraps10x to100x");Step(g,x=>x.AdjustGravity(1));Check(g.SelectedGravity==10,"Right wraps100x to10x");
            for(var i=0;i<setting;i++)Step(g,x=>x.AdjustGravity(1));Check(g.GravityEncounter==91+setting&&content.Data.Encounters.Single(e=>e.Id==g.GravityEncounter).Slots[0]==86+setting,"Original encounter/actor per gravity choice");
            Step(g,x=>x.ConfirmGravity());Check(g.GravitySceneRequested&&g.State.Dialogue is null&&!g.Move(0,1),"Scene0F request is retained without silently skipping training");
            var after=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,Ticks=g.State.Ticks-97});
            Check(resources==after,"Gravity setup preserves earned resources and random streams");Reject(g,s=>s.Dialogue=new(){Script=293});routes++;
        }
        return [$"Independent gravity setup:{routes} day/setting routes and {futures} canonical saved futures pass. Source script45,day byte,event46 countdown,10x..100x wrapping and actual encounters91..100 retained without ROM execution.",
            "Gravity battle entry/combat/results/day advancement and subsequent story remain unfinished;these synthetic setup fixtures do not establish full campaign acceptance."];
    }
}
