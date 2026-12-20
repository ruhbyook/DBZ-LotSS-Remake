using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static void VerifyTrainer(PcContent content, string folder)
    {
        foreach (var (money,manual,duo) in new[] {(19,false,false), (20,true,false), (20,false,false), (20,true,true), (20,false,true)})
        {
            using var host = new PcGameHost(content, "");
            var g = host.session = PcSession.New(content, skipOpening:true);
            var room = g.Data.Rooms.Single(r => r.Door == 8);
            var npc = room.Npcs.Single(n => n.Id is 15 or 26 or 30);
            g.State.Map = room.ExteriorMap;
            g.State.Zeni = money;
            // Keep the level-one fee while making this test battle deterministic.
            if (money == 20 && !duo)
            {
                g.State.Party.RemoveRange(1, g.State.Party.Count - 1);
                g.State.Party[0].Bp = 5000000;
            }
            g.State.TrainingAllowance = new() { Map = 0, Remaining = 10 };
            g.EnterRoom(8);
            g.State.X = npc.X;
            g.State.Y = npc.Y + 8;
            g.State.Facing = 1;
            g.Talk();
            void ReadPage()
            {
                for (int i = 0; g.DialogueTextRevealing && i < 4096; i++) g.TickDialogueText();
                if (!PcDialogueRenderer.Available(g)) throw new InvalidDataException("Missing training page.");
            }
            void Capture(string name)
            {
                var field = PcFieldRenderer.Render(g,256,239);
                var pixels = g.OptionalTrainingMenuActive
                    ? PcFieldMenuRenderer.ComposeOptionalTraining(g,field,0)
                    : PcDialogueRenderer.Compose(g,field,host.dialogueChoice);
                File.WriteAllBytes(Path.Combine(folder,name+".rgba"),pixels);
            }
            ReadPage();
            Capture("offer");
            if (!host.UpdateInlineDialogueChoice(new(Down:true)) || host.dialogueChoice != 1)
                throw new InvalidDataException("Offer did not handle Down.");
            Capture("no");
            host.UpdateInlineDialogueChoice(new(Up:true));
            host.UpdateInlineDialogueChoice(new(Confirm:true));
            Capture("root");
            if (money == 19)
            {
                var ki = PcSession.Restore(content, g.Save());
                ki.ChooseOptionalTraining(1);
                host.session=ki;
                host.UpdateOptionalTraining(new(Confirm:true));
                if(host.trainerWalk==null)throw new InvalidDataException("Ki walk missing");
                for(int i=0;i<120 && host.trainerWalk!=null;i++)host.TickTrainerWalk(1.0/60);
                host.session=g;
                if(!ki.NativeKiTrainingActive)throw new InvalidDataException("Ki did not start");
                var seen = new HashSet<int>();
                for (int tick = 0; tick < 1200 && ki.NativeKiTrainingActive; tick++)
                {
                    if (ki.NativeKiTrainingGate is {} gate && seen.Add(gate.VisualId))
                    {
                        var frame = ki.RenderKiScreen();
                        if (frame.Length != 256 * 224 * 4) throw new InvalidDataException("Incorrect Ki viewport.");
                        File.WriteAllBytes(Path.Combine(folder,$"gate{gate.VisualId}.rgba"),frame);
                    }
                    ki.TickNativeKiTraining(heldA: tick % 12 == 0);
                }
                if (ki.NativeKiTrainingActive || seen.Count == 0) throw new InvalidDataException("Ki exercise did not finish.");
            }
            host.UpdateOptionalTraining(new(Confirm:true));
            for (int i = 0; i < 3; i++) { ReadPage(); Capture("intro"+i); g.ConfirmDialogue(); }
            ReadPage();
            Capture("fee"+money);
            if (money == 19)
            {
                if (g.State.Story?.OptionalTraining?.Phase != PcOptionalTrainingPhase.ReserveRefusal)
                    throw new InvalidDataException("Missing reserve refusal.");
            }
            else
            {
                if (g.State.Dialogue?.Choice != 7) throw new InvalidDataException("Missing fee prompt.");
                host.ConfirmTrainerDialogue(0);
                for(int i=0;i<120 && host.trainerWalk!=null;i++)
                {
                    if(i%10==0)File.WriteAllBytes(Path.Combine(folder,"walk"+i+".rgba"),PcFieldRenderer.Render(host.trainerWalk,256,239));
                    host.TickTrainerWalk(1.0/60);
                }
                if(host.trainerWalk!=null)throw new InvalidDataException("Walk stalled");
                if (!g.InBountyCourse || g.State.Zeni != 10 || g.State.TrainingAllowance.Remaining != 9)
                    throw new InvalidDataException("Incorrect fee or allowance.");
                for (int round = 0; round < (duo?1:40) && g.State.Phase == PcPhase.Battle; round++)
                {
                    while (g.State.Battle!.EventCursor < g.State.Battle.Events.Count) g.AdvanceEvent();
                    if(round==0)
                        File.WriteAllBytes(Path.Combine(folder,"course.rgba"),PcBattleUiRenderer.Render(g,host.OriginalBattleSelection()));
                    if(round==0)
                    {
                        host.UpdateOriginalBattlePlanning(new(Direction:-1));
                        host.UpdateOriginalBattlePlanning(new(Confirm:true));
                        if(host.originalBattleMode!=PcBattleUiMode.Status)throw new InvalidDataException("Menu failed");
                        host.UpdateOriginalBattlePlanning(new(Cancel:true));
                    }
                    host.UpdateOriginalBattlePlanning(new(Confirm:true));
                    if(round==0)File.WriteAllBytes(Path.Combine(folder,"pick.rgba"),PcBattleUiRenderer.Render(g,host.OriginalBattleSelection()));
                    if(!g.State.Story!.OptionalTraining!.ChoosingCards)throw new InvalidDataException("Atk failed");
                    if(round==0)
                    {
                        if(g.BattleOrderTargets(0,0,0) is not [PcSession.AllBattleTargets])
                            throw new InvalidDataException("Expected group card");
                        host.orders.Add(new(0,0,0,0));
                        if(!host.ValidateBattleDraft() || host.orders[0].Target!=PcSession.AllBattleTargets)
                            throw new InvalidDataException("Group card retained single target");
                        host.orders.Clear();
                        var saved=g.State.Hand[0];
                        g.State.Hand[0]=new(5,5,5);
                        var skill=g.AvailableSkills(0,0).First(s=>s>0);
                        host.orders.Add(new(0,0,skill,g.BattleOrderTargets(0,0,skill)[0]));
                        var ki=g.State.Party[0].Ki;
                        g.State.Party[0].Ki=0;
                        if(manual)host.CommitOriginalOrders();else host.AutoOriginalOrders([0]);
                        if(host.orders.Count!=0 || host.originalBattleMode!=PcBattleUiMode.Fighters)
                            throw new InvalidDataException("Stale skill did not return to selection");
                        g.State.Party[0].Ki=ki;
                        g.State.Hand[0]=duo && manual ? new(5,5,5) : saved;
                        if(duo && g.PlanningPlayers.Count!=2)throw new InvalidDataException("Expected two fighters");
                        host.SelectBattleMode(PcBattleUiMode.Attack);
                    }
                    if(!manual)host.UpdateOriginalBattlePlanning(new(Direction:1));
                    host.UpdateOriginalBattlePlanning(new(Confirm:true));
                    if(manual)
                    {
                        for(int step=0;step<16 && host.originalBattleMode!=PcBattleUiMode.Commands;step++)
                        {
                            Console.WriteLine($"Round {round} {host.originalBattleMode} card {host.selectedCard} skill {host.selectedSkill} target {host.selectedTarget}");
                            host.UpdateOriginalBattlePlanning(new(Confirm:true));
                        }
                    }
                    if(host.originalBattleMode!=PcBattleUiMode.Commands || g.State.Battle!.Events.Count==0)throw new InvalidDataException("Round did not commit");
                    while (g.State.Battle!.EventCursor < g.State.Battle.Events.Count) g.AdvanceEvent();
                }
                if(duo)
                {
                    Console.WriteLine($"Passed two-fighter round, manual={manual}");
                    continue;
                }
                g.CompleteVictory();
                ReadPage();
                Capture("continue");
                if (!host.UpdateInlineDialogueChoice(new(Down:true)) || host.dialogueChoice != 1)
                    throw new InvalidDataException("Continue choice missing.");
                host.UpdateInlineDialogueChoice(new(Confirm:true));
            }
            Console.WriteLine($"Passed trainer with {money} Zeni, manual={manual}");
        }
    }
}
