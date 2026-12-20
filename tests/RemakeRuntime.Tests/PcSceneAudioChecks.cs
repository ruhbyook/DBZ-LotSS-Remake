using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcSceneAudioChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var checks=0;var contexts=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        void Pin(int address,string hex)
        {var bytes=Convert.FromHexString(hex);for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(address+i)==bytes[i],"Original sound program/command instructions");}
        Pin(0x009037,"A9828D0313224A8404AD4816100BADD801C940D004A906800DADE7012902F004A9078002A90122A18504");
        Pin(0x00960B,"A9828D0313224A8404A90522A18504");Pin(0x058E28,"A90222A18504");
        void Cue(PcSession g,string expected)
        {var saved=g.Save();Check(PcAudioCues.ForSession(g)==expected&&g.Save()==saved,"Source scene music selected without changing gameplay");var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcAudioCues.ForSession(copy)==expected,"Canonical save retains special score owner");contexts++;}
        var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"music12138-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        PcSession Load(string name)=>PcSession.Restore(content,File.ReadAllText(Path.Combine(previous,name+".pcsave.json")));
        foreach(var name in new[]{"raditz-support-False-pending","ginyu-duo-battle","ending-optional-battle"})Cue(Load(name),"music-2-01");
        Cue(Load("final-battle"),"music-2-06");Cue(Load("zarbon-goku-ship-field"),"music-0-04");
        var gravity=Load("zarbon-day6-training");gravity.State.TestAssisted=true;Cue(gravity,"music-2-05");
        gravity.State.Battle!.Enemies[0].Hp=0;gravity.State.Phase=PcPhase.Victory;Cue(gravity,"music-2-05");
        gravity.CompleteGravityAttempt();Cue(gravity,"music-0-04");
        // A fresh isolated fixture tests actual gravity choice and program upload boundary.
        var entry=PcSession.New(content,skipOpening:true);entry.State.TestAssisted=true;entry.State.WorldPlayerGroup=0;entry.State.Map=61;entry.State.RoomDoor=158;entry.State.X=128;entry.State.Y=139;entry.State.Facing=1;
        entry.State.Party=[PcFighter.Create(content.Data,57,0,17)];entry.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];entry.State.GokuShipField=new(){NamekOrder=[1]};entry.State.PendingFieldScript=69;
        Check(entry.ContinuePendingStory(),"Actual gravity request begins");
        for(var i=0;entry.State.Dialogue?.Choice!=45&&i<120;i++){if(entry.State.Dialogue!.WaitTicks>0)entry.TickDialogue();else entry.AdvanceDialogue();}
        entry.ConfirmGravity();Cue(entry,"music-0-04");for(var i=0;i<33;i++)entry.TickStory();Cue(entry,"music-0-04");entry.TickStory();Cue(entry,"music-2-05");for(var i=34;i<66;i++)entry.TickStory();Cue(entry,"music-2-05");
        // Gohan's Piccolo fight uses a distinct explicit scene request, not field3's cave theme.
        var gohan=PcSession.New(content,skipOpening:true);gohan.State.TestAssisted=true;gohan.State.Map=3;gohan.State.X=128;gohan.State.Y=51;gohan.State.Facing=1;
        gohan.State.Party=[PcFighter.Create(content.Data,9,1,5)];gohan.State.StoredParty=[PcFighter.Create(content.Data,0,0),PcFighter.Create(content.Data,1,2,4)];gohan.State.StoredParty[0].Hp=0;gohan.State.PendingFieldScript=4;gohan.State.StoryFlags.Add("chapter:gohan-training");
        Check(gohan.ContinuePendingStory(),"Actual Gohan tutorial request begins");for(var i=0;i<16;i++)gohan.TickStory();Cue(gohan,"music-2-07");
        var kai=PcSession.New(content,skipOpening:true);kai.State.TestAssisted=true;kai.State.Map=7;kai.State.X=128;kai.State.Y=95;kai.State.Facing=1;
        kai.State.Party=[PcFighter.Create(content.Data,0,0,8)];kai.State.Party[0].Hp=kai.State.Party[0].MaxHp=1000;kai.State.StoredParty=[PcFighter.Create(content.Data,9,1,9),PcFighter.Create(content.Data,1,2,8)];kai.State.StoryFlags.Add("chapter:king-kai");
        kai.Talk();for(var i=0;kai.State.Dialogue is not null&&i<25;i++)kai.AdvanceDialogue();Check(kai.InKingKaiTraining,"Actual Kai conversation enters training");Cue(kai,"music-2-05");
        kai.ChooseKingKaiCommand(1);kai.ConfirmKingKaiStop(true);Cue(kai,"music-0-09");
        kai.State.KingKaiStage=3;kai.State.StoryFlags.Add("quest:0");kai.Talk();for(var i=0;kai.State.Dialogue is not null&&i<25;i++)kai.AdvanceDialogue();Cue(kai,"music-2-07");
        kai.State.Battle!.Enemies[0].Hp=0;kai.State.Phase=PcPhase.Victory;Cue(kai,"music-2-02");
        // The later Piccolo minigame is a different owner from Gohan's tutorial.
        var piccolo=PcSession.New(content,skipOpening:true);piccolo.State.TestAssisted=true;piccolo.State.WorldPlayerGroup=0;piccolo.State.Map=61;piccolo.State.RoomDoor=158;piccolo.State.X=128;piccolo.State.Y=142;piccolo.State.Facing=1;piccolo.State.KingKaiStage=3;
        piccolo.State.Party=[PcFighter.Create(content.Data,57,0,27)];piccolo.State.StoredParty=[PcFighter.Create(content.Data,9,1,20),PcFighter.Create(content.Data,1,2,6)];piccolo.State.StoredParty[1].Hp=0;piccolo.State.StoredParty[1].Unavailable=true;
        piccolo.State.GokuShipField=new(){NamekOrder=[1]};piccolo.State.StoryFlags.UnionWith(["quest:0","quest:128","quest:130"]);piccolo.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.PiccoloMapRequest,SceneRequested=true,StartDay=4,Won=true}};
        piccolo=PcSession.Restore(content,piccolo.Save());for(var i=0;i<81;i++)piccolo.TickStory();Cue(piccolo,"music-0-09");
        for(var i=0;i<40;i++)piccolo.Move(0,-1);for(var i=0;i<16;i++)piccolo.Move(1,0);for(var i=0;i<10;i++)piccolo.Move(0,-1);piccolo.Move(1,0);piccolo.Talk();for(var i=0;piccolo.State.Dialogue is not null&&i<12;i++)piccolo.AdvanceDialogue();
        for(var i=0;i<33;i++)piccolo.TickStory();Cue(piccolo,"music-0-09");piccolo.TickStory();Cue(piccolo,"music-2-05");for(var i=34;i<66;i++)piccolo.TickStory();Cue(piccolo,"music-2-05");for(var i=0;piccolo.State.Dialogue is not null&&i<12;i++)piccolo.AdvanceDialogue();Cue(piccolo,"music-2-05");
        Check(PcAudioCues.MenuEffect(PcPhase.Battle)=="menu-open-2"&&PcAudioCues.MenuEffect(PcPhase.Field)=="menu-open","Item menu uses current ordinary sound program");
        return [$"Independent scene audio:{checks} checks/{contexts} canonical contexts pass;native program2 battle/finite victory instructions,retained Raditz/Ginyu/final-Frieza/optional Vegeta,ship,gravity results/entry34,Kai training/stop and distinct Gohan/Piccolo training owners. Altered fixtures are component evidence;full scene audio/fades/physical output/campaign acceptance remain open."];
    }
}
