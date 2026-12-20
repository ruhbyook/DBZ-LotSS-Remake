using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyRaditzLevel(PcContent content, string reference, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh Raditz level evidence.");
        Directory.CreateDirectory(output);
        var checks = 0; var saves = 0; var pages = 0;
        void Check(bool ok, string why) { checks++; if (!ok) throw new InvalidDataException(why); }
        var rom = File.ReadAllBytes(reference); var header = rom.Length % 0x8000;
        void Pin(int address, byte[] expected) => Check(rom.AsSpan(header + ((address >> 16) & 127) * 0x8000 + (address & 0x7FFF), expected.Length).SequenceEqual(expected), "Source pin " + address.ToString("X6"));
        Pin(0x03F212, [0xA9,11,0x22,0xAC,0xAE,3,0xBD,0x70,1,0x25,0x11,0xD0,0x26,0xAD,0x70,1,0x29,8,0xF0,0x1F,0xA9,0,0x22,0x21,0xF0,3,0xB9,2,11,0xC9,5,0xB0,13,0xA9,2,0x22,0x21,0xF0,3,0xB9,2,11,0xC9,4,0x90,5,0xA9,2,0x4C,0xDE,0xF7,0x6B]);
        Pin(0x06D1D4, [12,11,45,5,0xA7,0,19,0xA3,14,5,26,0x4B,22,33,2,27,14,40,15,27,1,19,0x65,22,128,27,13,1]);
        Pin(0x03B969, [0xAD,0xDC,1,0x18,0x69,12,0x8D,0xDC,1,0xA9,1,0x8D,0xD8,1,0xA9,2,0x85,0x25,0xC2,0x20,0xA9,0x78,2,0x8D,0xAA,1,0x38,0xE9,128,0,0x8D,0xA6,1,0xA9,0x88,2]);
        using var host = new PcGameHost(content, "", saveDirectory: Path.Combine(output, "isolated profile"));
        host.title = false;
        PcSession Fixture(int goku = 4, int piccolo = 3)
        {
            host.session = PcSession.New(content, skipOpening: true);
            var game = host.session; game.State.TestAssisted = true;
            game.State.Party = [PcFighter.Create(content.Data,0,0,goku), PcFighter.Create(content.Data,1,2,piccolo)];
            game.State.StoryFlags.Add("quest:3"); return game;
        }
        bool Tick() => host.TickFieldMovementFromInput(0,0,false,false);
        void Saved()
        {
            var saved = host.session.Save(); host.Save(); saves++;
            var restored = host.playerSaves.Read(content, out var previous);
            Check(!previous && restored.Save() == saved, "Managed save preserves the exact event owner.");
            host.session = restored;
        }
        void FinishReadiness()
        {
            for (var page=0; page<2; page++)
            {
                var game=host.session;
                Check(game.State.Story?.Stage==PcStoryStage.RaditzReady && game.State.Dialogue?.Script==0xA7, "Two original readiness pages precede automatic travel.");
                Check(PcDialogueRenderer.Available(game), "Readiness uses the game dialogue window.");
                var frame=PcDialogueRenderer.Compose(game,PcFieldRenderer.Render(game,256,239));
                File.WriteAllBytes(Path.Combine(output,"ready-"+page+".rgba"),frame);
                Saved(); var copy=PcSession.Restore(content,host.session.Save());
                host.session.AdvanceDialogue(); copy.AdvanceDialogue(); pages++;
                Check(host.session.Save()==copy.Save(), "Readiness page has an exact saved successor.");
            }
            var s=host.session.State;
            Check(s.Phase==PcPhase.Battle && s.Battle is{Encounter:5,RaditzStoryDialogue:true,RaditzDialogue.Script:0xA8} && s.X==0x278 && s.Y==0x288 && s.Facing==1, "Automatic route relocates to Raditz and selects source openingA8.");
            Saved();
            for(var tick=0;host.session.RaditzDialogueActive && tick<6000;tick++)
                host.UpdateRaditzDialogue(new(Confirm:host.session.RaditzDialogueReady));
            Check(!host.session.RaditzDialogueActive && host.session.State.Battle!.Round==1 && host.session.State.Battle.Events.Count==0, "Original automatic opening reaches planning without taking a turn.");
            Saved();
        }
        foreach(var goku in new[]{4,5,6}) foreach(var piccolo in new[]{3,4,5})
        {
            var game=Fixture(goku,piccolo); var before=game.State.Ticks;
            Tick(); Check((game.State.Story?.Stage==PcStoryStage.RaditzReady)==(goku>=5||piccolo>=4), "Exact Goku5/Piccolo4 level boundary.");
            Check(game.State.Ticks==before+1, "Normal idle field polling owns the event.");
        }
        foreach(var guard in new[]{"popo","once","cave","interior","flight","dead","unavailable","absent","identity"})
        {
            var game=Fixture(5,3);
            switch(guard)
            {
                case "popo": game.State.StoryFlags.Remove("quest:3");break;
                case "once": game.State.StoryFlags.Add("quest:11");break;
                case "cave": game.State.Map=2;break;
                case "interior": game.State.Map=56;game.State.RoomDoor=0;break;
                case "flight": game.State.Flying=true;break;
                case "dead": game.State.Party[0].Hp=0;break;
                case "unavailable": game.State.Party[0].Unavailable=true;break;
                case "absent": game.State.Party[0].BodyFlags=0x80;break;
                case "identity": game.State.Party[0].RosterIdentity=3;break;
            }
            Tick();Check(game.State.Story?.Stage!=PcStoryStage.RaditzReady, "Source guard: "+guard);
        }
        var reordered=Fixture(4,4);reordered.State.Party.Reverse();
        var inventory=System.Text.Json.JsonSerializer.Serialize(reordered.State.Inventory);
        var hand=reordered.State.Hand.ToArray();var attack=reordered.State.AttackRandom;var defense=reordered.State.DefenseRandom;
        Tick();Check(reordered.State.Story?.Stage==PcStoryStage.RaditzReady, "Piccolo threshold works in a reordered party.");
        Check(reordered.State.Hand.SequenceEqual(hand)&&inventory==System.Text.Json.JsonSerializer.Serialize(reordered.State.Inventory)&&attack==reordered.State.AttackRandom&&defense==reordered.State.DefenseRandom, "Readiness spends no cards, items or combat randomness.");
        FinishReadiness();
        var cave=Fixture(5,3);cave.State.Map=2;Tick();Check(cave.State.Story is null,"Cave level-up waits for overworld.");
        cave.State.Map=0;Tick();Check(cave.State.Story?.Stage==PcStoryStage.RaditzReady,"Returning outside catches up automatically.");
        var flying=Fixture(5,3);flying.State.Flying=true;Tick();flying.State.Flying=false;flying.State.FlightMotion=null;
        Tick();Check(flying.State.Story?.Stage==PcStoryStage.RaditzReady,"Landing catches up automatically.");
        var level=Fixture(4,3);level.State.Party[0].Experience=content.Data.Curves.Single(c=>c.Id==0).Levels.Single(l=>l.Level==5).Experience-1;
        level.BeginBattle(0);foreach(var enemy in level.State.Battle!.Enemies)enemy.Hp=0;
        level.State.Phase=PcPhase.Victory;
        Check(!Tick()&&level.State.Story is null,"Victory rewards cannot be interrupted by the field event.");
        for(var i=0;level.State.Battle is not null&&i<30;i++)
        {if(level.State.Battle.EventCursor<level.State.Battle.Events.Count)level.AdvanceEvent();else level.CompleteVictory();}
        Check(level.State.Phase==PcPhase.Field&&level.State.Party[0].Level>=5&&level.State.Story is null,"Normal XP reward reaches threshold before the event.");
        Saved();Tick();Check(host.session.State.Story?.Stage==PcStoryStage.RaditzReady,"Loaded post-victory save starts the missing event on its next field tick.");
        FinishReadiness();
        var manual=Fixture(4,3);var npc=manual.VisibleNpcs.Single(n=>n.TriggerScript==1);
        manual.State.X=npc.X;manual.State.Y=npc.Y+npc.HalfHeight+7;manual.Move(0,-1);
        Check(manual.State.Battle?.RaditzDialogue?.Script==0x60,"Under-level manual contact keeps the full original opening.");
        return new {Passed=true,Checks=checks,ManagedSaves=saves,ReadinessPages=pages,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),CpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false};
    }
}
