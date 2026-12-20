using DbzLotss.RemakeCore.Content.Effects;
using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void VerifyEncounters(string output,string path,Action<bool,string> check,Action<string> capture)
    {
        int initial = cursor;
        Navigate("Campaign 0");
        var field = Field!;
        var town = PcModMap.Create("town",field,false,1032,1368);
        Commit(story with { Maps = [town] });
        RefreshMaps("Campaign 0");
        encounterButton.PerformClick();
        check(mode.SelectedIndex == EncounterTool && regionIds.Length == 3,"Campaign region picker failed.");
        int ground = 85*Columns+64;
        int region = RegionFor(ground);
        var original = OriginalGroups(region);
        check(region == 2 && original.Sum(g => g.Weight) == 8,"Campaign overlay ignored the camera origin.");
        var copy = new PcModZone(1,"Grasslands",35,original);
        StoreZone(copy,region);
        check(Layer?.At(ground,region) == 1 && Layer.At(ground,1) == null,"Region fill affected another region.");
        zoneScope.SelectedIndex = Array.IndexOf(regionIds,region)+1;
        CenterOn(1032,1368);
        capture("encounter-regions");
        VerifyWheel(check);
        var hero = cast.First(c => c.Levels.Length >= 2);
        var low = hero.Levels[0]; var high = hero.Levels[1];
        var team = new PcModFormation(3,[new(null,hero.Id,low.Level),new(3),new(null,hero.Id,high.Level)]);
        var rare = new PcModFormation(1,[new(4)]);
        var mixed = new PcModZone(2,"Ridge patrol",100,[team,rare]);
        using (var dialog = new PcEncounterDialog(content.CampaignData,cast,root,mixed,false))
        {
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(dialog);
            var title = dialog.Controls.OfType<TextBox>().Single();
            var chance = dialog.Controls.OfType<NumericUpDown>().Single(n => n.Maximum == 100);
            check(!dialog.Controls.OfType<Label>().Any(l => l.Bounds.IntersectsWith(title.Bounds) ||
                l.Bounds.IntersectsWith(chance.Bounds)), "Zone name or battle chance obscured.");
            chance.Value = 45;
            check(dialog.Result.Chance == 45,"Battle chance control did not update.");
            chance.Value = 100;
            using var pic = new Bitmap(dialog.Width,dialog.Height);
            dialog.DrawToBitmap(pic,new(Point.Empty,dialog.Size));
            pic.Save(Path.Combine(output,"encounter-groups.png"));
            var list = dialog.Controls.OfType<ListBox>().Single();
            list.SelectedIndex = 1;
            var weight = dialog.Controls.OfType<NumericUpDown>().Single(n => n.Maximum == 1000);
            weight.Value = 2;
            check(dialog.Result.TotalWeight == 5,"Weight control did not update.");
            weight.Value = 1;
            list.SelectedIndex = 0;
            check(dialog.Result.Groups[0].Members.SequenceEqual(team.Members) && dialog.Result.Pick(2).Weight == 3 &&
                dialog.Result.Pick(3).Weight == 1,"Formation or weights lost.");
            StoreZone(dialog.Result,-1);
        }
        void Brush(int id) => zoneBrush.SelectedIndex = Array.IndexOf(brushIds,id);
        void Paint(int cell, bool erase = false)
        {
            stroke = false;
            PaintZone(cell,MouseButtons.Left,erase);
        }
        Paint(ground);
        PaintZone(ground+1,MouseButtons.Left,false);
        check(Layer!.Tiles.Count == 2,"Brush did not paint.");
        Undo(false);
        check(Layer!.Tiles.Count == 0,"Drag was not a single undo.");
        Undo(true);
        Paint(ground);
        check(draggingZone && !stroke,"Starting on the current color must allow dragging without adding an undo.");
        Paint(ground+1,true);
        check(Layer!.At(ground+1,region) == 1 && Layer.At(ground,region) == 2,"Erase did not expose region.");
        Brush(0); Paint(ground-1);
        check(Layer!.At(ground-1,region) == 0,"Safe tile missing.");
        Navigate("town");
        mode.SelectedIndex = EncounterTool;
        StoreZone(mixed with { Groups = [team] },-1);
        FillArea();
        Brush(0);
        for (int i=0;i<32;i++) { stroke = i != 0; PaintZone(i,MouseButtons.Left,false); }
        Brush(2);
        var form = FindForm()!;
        var size = form.ClientSize;
        form.ClientSize = StudioUi.S(new Size(1440,840));
        CenterOn(128,88);
        capture("encounter-project");
        form.ClientSize = size;
        check(Layer!.At(5,-1) == 0 && Layer.At(65,-1) == 2,"Project zones missing.");
        Brush(EraseZone);
        FillArea();
        check(Layer!.Default == null && Layer.Tiles.Count == 0,"Whole-map restore failed.");
        Undo(false);
        Brush(2);
        RemoveZone();
        check(Layer!.Default == null && Layer.Zones.Length == 0,"Removed zone retained references.");
        Undo(false);
        void Reject(PcModFormation invalid)
        {
            bool refused = false;
            try { StoreZone(mixed with { Groups = [invalid] },-1); }
            catch (InvalidDataException) { refused = true; }
            check(refused,"Invalid formation was accepted.");
        }
        Reject(rare with { Weight=0 });
        Reject(rare with { Members=[] });
        Reject(rare with { Members=[new(null,"missing")] });
        Reject(rare with { Members=[new(99999)] });
        Reject(rare with { Members=[..team.Members,..team.Members] });
        var second = cast.First(c => c.Id != hero.Id);
        var squad = new PcModFormation(1,[new(3),new(null,second.Id,second.Levels[0].Level),new(4),new(5),new(null,hero.Id,low.Level)]);
        StoreZone(new(3,"Full squad",100,[squad]),-1);
        Paint(5*Columns+8);
        VerifyDropEditing(output,hero.Id,check);
        SaveChanges();
        var zip = Path.Combine(output,"zones.zip");
        library.Export(root,zip);
        var imported = new PcModLibrary(Path.Combine(output,"zone-import"),content.CampaignData);
        var installed = imported.DirectoryFor(imported.Install(zip));
        check(imported.Validate(installed).Revision == library.Validate(root).Revision,"Zone export changed the project.");
        using var test = Program.LoadGameContent(path);
        test.ApplyMod(installed,PcModTools.ReadPng);
        var pending = VerifyReceipts(test,check);
        PcSession Start(int x,int y,bool custom=false)
        {
            var game = PcSession.New(test,skipOpening:true);
            var s = game.State;
            s.TestAssisted = true;
            if (custom) s.ModLocation = new("town",new(s.Map,s.X,s.Y,s.Facing));
            s.X = x; s.Y = y; s.EncounterDelay = 0;
            return game;
        }
        var safe = Start(1016,1368);
        for (int i=0;i<260;i++) safe.Move(i%2==0?1:-1,0);
        check(safe.State.Battle == null && safe.State.ModEncounterSeed == 0,"Battle in campaign safe zone.");
        var full = Start(136,88,true);
        full.Move(1,0); full.Move(-1,0);
        check(full.State.Battle?.Enemies is [_,var two,_,_,var five] && two.ZoneEnemy == second.Id &&
            five.ZoneEnemy == hero.Id && two.MaxHp == second.Levels[0].Hp,"Five member group lost an enemy.");
        int fights = 0;
        var sizes = new HashSet<int>();
        for (uint seed=1;seed<25;seed++)
        {
            var grass = Start(1048,1368);
            grass.State.ModEncounterSeed = seed*123456;
            grass.Move(1,0); grass.Move(-1,0);
            if (grass.EncounterIntroductionActive) fights++;
            var fieldGame = Start(1032,1368);
            fieldGame.State.ModEncounterSeed = seed*123456;
            fieldGame.Move(1,0); fieldGame.Move(-1,0);
            check(fieldGame.EncounterIntroductionActive,"Campaign tile did not start an ordinary encounter.");
            sizes.Add(fieldGame.State.Battle!.Enemies.Count);
        }
        check(fights > 0 && fights < 24,"Campaign region ignored its percentage.");
        check(sizes.SetEquals([1,3]),"Weighted groups did not vary.");
        var session = Start(100,24,true);
        for (int i=0;i<260;i++) session.Move(i%2==0?1:-1,0);
        check(session.State.Battle == null && session.State.ModEncounterSeed == 0,"Custom safe zone failed.");
        session.State.Y = 88;
        session.Move(1,0); session.Move(-1,0);
        check(session.EncounterIntroductionActive,"Custom encounter did not start.");
        session = PcSession.Restore(test,session.Save());
        var enemies = session.State.Battle!.Enemies;
        check(enemies.Count == 3 && enemies[0].MaxHp == low.Hp && enemies[2].MaxHp == high.Hp &&
            enemies[1].ZoneEnemy == null && enemies[1].MaxHp == test.Data.Actor(3).Hp &&
            enemies[0].ZoneEnemy == hero.Id && enemies[2].ZoneEnemy == hero.Id,"Shared template corrupted the party.");
        for (int i=0;i<2000 && session.EncounterIntroductionActive;i++)
        {
            session.ConfirmEncounterIntroduction();
            if (session.EncounterIntroductionActive) session.TickEncounterIntroduction();
        }
        check(!session.EncounterIntroductionActive && session.State.Battle != null,"Intro did not reach planning.");
        PcModTools.WritePng(Path.Combine(output,"zone-battle.png"),PcBattleUiRenderer.Render(session,
            new(PcBattleUiMode.Commands,0,0,0,0,0,[])),256,239);
        var start = session.Save();
        bool attack = false;
        for (ushort seed=0; seed<12 && !attack;seed++)
        {
            session = PcSession.Restore(test,start);
            session.State.AttackRandom = (ushort)(seed*3797);
            session.State.DefenseRandom = (ushort)(seed*2347);
            session.CommitAutomaticRound();
            var b = session.State.Battle!;
            if (b.ModMoves == null) continue;
            foreach (var i in b.ModMoves.Keys)
                check(b.Events[i].Actor != 1,"Campaign fighter used a custom move.");
            int contact = b.ModMoves.Keys.FirstOrDefault(i => !b.Events[i].Missed,-1);
            if (contact < 0) continue;
            while (b.EventCursor < contact) session.AdvanceEvent();
            session.BeginBattlePresentation();
            for (int tick=0; tick<3000 && b.Presentation != null; tick++)
            {
                if (session.ModAttackFrame is int frame && frame > 0)
                {
                    var ui = new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                    var pixels = PcBattleUiRenderer.Render(session,ui);
                    var restored = PcSession.Restore(test,session.Save());
                    check(restored.ModAttackFrame == frame && pixels.SequenceEqual(PcBattleUiRenderer.Render(restored,ui)),
                        "Restoring mixed enemy attack changed the frame.");
                    attack = true;
                    break;
                }
                if (session.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                    session.ConfirmNativeSelection();
                session.TickMotionAudioRelease();
                session.TickBattleClock();
                session.TickBattlePresentation();
            }
        }
        check(attack,"No custom attacks in mixed battle.");
        session = PcSession.Restore(test,start);
        int xp = session.State.Party[0].Experience;
        int bag = session.State.Inventory.Count;
        int receipts = 0;
        foreach (var e in session.State.Battle!.Enemies) { e.Hp = 1; e.Bp = 1; }
        for (int i=0;i<24 && session.State.Phase == PcPhase.Battle;i++)
        {
            session.CommitAutomaticRound();
            while (session.State.Battle is {} battle && battle.EventCursor < battle.Events.Count) session.AdvanceEvent();
        }
        check(session.State.Phase == PcPhase.Victory && session.BeginVictoryPresentation(),"Mixed group victory failed.");
        session = PcSession.Restore(test,session.Save());
        for (int i=0;i<4000 && session.VictoryPresentationActive;i++)
        {
            if (session.State.Battle?.RewardReceipt is {} receipt && receipt.Cursor > receipts)
            {
                receipts = receipt.Cursor;
                session = PcSession.Restore(test,session.Save());
            }
            session.ConfirmVictoryPresentation();
            session.TickVictoryPresentation();
        }
        check(session.State.ModLocation?.Id == town.Id && session.State.Phase == PcPhase.Field &&
            session.State.Party[0].Experience-xp == low.Experience+high.Experience+test.Data.Actor(3).Experience,
            "Mixed group XP or return to project map failed.");
        check(receipts == 3 && session.State.Inventory.Skip(bag).Select(i => i.Id).SequenceEqual([8,4,8]),
            "Mixed group cards changed across victory saves.");
        StoreDrops([]);
        SaveChanges();
        using (var edited = Program.LoadGameContent(path))
        {
            edited.ApplyMod(root,PcModTools.ReadPng);
            var prior = PcSession.Restore(edited,pending);
            prior.AdvanceEvent();
            check(prior.State.Inventory.Single().Id==8 && prior.State.ModEvent?.Step==1,
                "Editing drops changed an earned card or blocked the next event.");
        }
        while (cursor > initial) Undo(false);
        SaveChanges();
        Navigate("Campaign 0");
    }
}
