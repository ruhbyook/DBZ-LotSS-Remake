using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static partial class Program
{
    // Studio and gameplay checks. Only the checks build compiles this file.
    private static bool RunChecks(string[] args, string contentPath)
    {
            if (args is ["--verify-trainer", var pack, var folder])
            {
                using var trainingData = LoadGameContent(pack);
                try { PcGameHost.VerifyTrainer(trainingData, folder); }
                catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
                return true;
            }
            if (args is ["--verify-fusion-audio", var game, var audio, var save])
            {
                using var data = LoadGameContent(game);
                PcGameHost.VerifyFusionAudio(data, audio, save);
                return true;
            }
            if(args is ["--studio-chapter",var chapterFolder])
            {
                PcChapterCheck.Run(contentPath,chapterFolder);
                return true;
            }
            if (args is ["--verify-studio",var evidence])
            {
                try { PcStudioVerification.Run(contentPath,evidence); }
                catch(Exception error){Console.Error.WriteLine(error);Environment.ExitCode=1;}
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-managed-saves")
            {
                using var saveContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(PcGameHost.VerifyManagedSaves(saveContent, args[2])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-battle-raster")
            {
                using var rasterContent = LoadGameContent(args[1]);
                if(Directory.Exists(args[2]))throw new IOException("Choose fresh raster evidence.");
                Directory.CreateDirectory(args[2]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyBattleRasterRestores(rasterContent,args[2])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-beam-reactions")
            {
                using var beamContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyBeamReactions(beamContent,args[2])));
                return true;
            }
            if(args.Length==3&&args[0]=="--verify-dende-continuation")
            {
                using var healerContent=LoadGameContent(args[1]);File.WriteAllText(args[2],JsonSerializer.Serialize(PcGameHost.VerifyDendeContinuation(healerContent,args[2]+".files")));return true;
            }
            if(args.Length==4&&args[0] is "--verify-guard-escape-controls" or "--verify-repeat-escape-controls" or "--verify-island-controls" or "--verify-final-form-controls")
            {
                using var escapeContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyGuardEscapeControls(escapeContent,args[2],args[0]=="--verify-repeat-escape-controls",args[0]=="--verify-island-controls",args[0]=="--verify-final-form-controls")));return true;
            }
            if(args.Length==4&&args[0]=="--verify-guard-film-controls")
            {
                using var guardFilmContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyGuardFilmControls(guardFilmContent,args[2])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-guard-controls")
            {
                using var guardControlsContent=LoadGameContent(args[1]);
                var result=PcGameHost.VerifyGuardControls(guardControlsContent,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));return true;
            }
            if(args.Length==4&&args[0]=="--verify-namek-fusion-menu")
            {
                using var fusionMenuContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyNamekFusionMenu(fusionMenuContent,args[2])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-gravity-selector")
            {
                using var gravityContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyGravitySelector(gravityContent,args[2])));return true;
            }
            if(args.Length==4&&args[0] is "--verify-crank-choices" or "--verify-crank-choices-baseline")
            {
                using var crankContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyCrankChoices(crankContent,args[2],args[0].EndsWith("baseline"))));return true;
            }
            if (args.Length == 4 && args[0] == "--verify-cave-choices")
            {
                using var choiceContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyCaveChoices(choiceContent,args[2])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-cave-search")
            {
                using var caveContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyCaveSearch(caveContent,args[2])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-field-entrances")
            {
                using var entranceContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyFieldEntrances(entranceContent,args[2])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-card-hand")
            {
                using var cardContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyCardHand(cardContent,args[2])));
                return true;
            }

            if (args.Length is 4 or 5 && args[0] == "--verify-favorite-card-targets")
            {
                using var favoriteContent = LoadGameContent(args[1]);
                File.WriteAllText(args[^1],JsonSerializer.Serialize(PcGameHost.VerifyFavoriteCardTargets(favoriteContent,args[2],args.Length==5?args[3]:null)));
                return true;
            }

            if (args.Length is 4 or 5 && args[0] == "--verify-mini-boss-visuals")
            {
                using var miniContent = LoadGameContent(args[1]);
                File.WriteAllText(args[^1],JsonSerializer.Serialize(PcGameHost.VerifyMiniBossVisuals(miniContent,args[2],args.Length==5?args[3]:null)));
                return true;
            }

            if (args.Length == 4 && args[0] == "--verify-enemy-formations")
            {
                using var formationContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(PcGameHost.VerifyEnemyFormations(formationContent,args[2])));
                return true;
            }

            if (args.Length == 4 && args[0] == "--verify-shop-ui")
            {
                using var shopContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(PcGameHost.VerifyShopUi(shopContent, args[2])));
                return true;
            }

            if (args.Length == 5 && args[0] == "--verify-beam-results")
            {
                using var beamContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(PcGameHost.VerifyBeamResults(beamContent, args[2], args[3])));
                return true;
            }

            if(args.Length==7&&args[0]=="--verify-saiyan-arrival")
            {using var arrivalContent=LoadGameContent(args[1]);File.WriteAllText(args[6],JsonSerializer.Serialize(PcGameHost.VerifySaiyanArrival(arrivalContent,args[2],args[3],args[4],args[5]),new JsonSerializerOptions{WriteIndented=true}));return true;}
            if(args.Length==6&&args[0]=="--verify-earth-dragon")
            {using var dragonContent=LoadGameContent(args[1]);File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyEarthDragon(dragonContent,args[2],args[3],args[4]),new JsonSerializerOptions{WriteIndented=true}));return true;}
            if(args.Length==5&&args[0]=="--verify-training-rewards")
            {using var rewardContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyTrainingRewards(rewardContent,args[2],args[3]),new JsonSerializerOptions{WriteIndented=true}));return true;}
            if(args.Length==5&&args[0]=="--verify-training-controls")
            {using var trainingContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyTrainingCardControls(trainingContent,args[2],args[3])));return true;}
            if (args.Length == 6 && args[0] == "--verify-battle-sequence")
            {
                using var sequenceContent = LoadGameContent(args[1]);
                File.WriteAllText(args[5], JsonSerializer.Serialize(PcGameHost.VerifyBattleSequence(sequenceContent, args[2], args[3], args[4])));
                return true;
            }

            if (args.Length == 5 && args[0] is "--verify-smashdown" or "--verify-smashdown-recovery")
            {
                using var checkContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifySmashdown(checkContent, args[2], args[3], args[0] == "--verify-smashdown-recovery");
                File.WriteAllText(args[^1], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-flight-turbo")
            {
                using var turboContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyTurboFlight(turboContent, args[2]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-flight-battle-entry")
            {
                using var flightContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyFlightBattleEntry(flightContent, args[2]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-battle-boundary")
            {
                if (File.Exists(args[4])) throw new IOException("Preserve previous battle boundary evidence.");
                using var boundaryContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyBattleBoundary(boundaryContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-battle-boundaries")
            {
                using var boundaryContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(
                    PcGameHost.VerifyBattleBoundaries(boundaryContent, args[2], args[3])));
                return true;
            }
            if(args.Length==4&&args[0]=="--verify-title-audio")
            {
                using var titleContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyTitleAudio(titleContent,args[2])));return true;
            }
            if (args.Length == 4 && args[0] == "--verify-audio-callback")
            {
                using var callbackContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyAudioCallback(callbackContent, args[2]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(result));
                return true;
            }


if (args.Length == 4 && args[0] == "--verify-flight-motion")
{
    using var flightContent = LoadGameContent(args[1]);
    var result = PcGameHost.VerifyPersistentFlight(flightContent, args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(result));
    return true;
}


            if(args.Length==5&&args[0]=="--verify-village-audio")
            {using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyVillageAudio(checkContent,args[2],args[3])));return true;}
            if (args.Length == 5 && args[0] == "--verify-battle-audio-timing")
            {
                using var battleAudioContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(
                    PcGameHost.VerifyBattleAudioTiming(battleAudioContent, args[2], args[3])));
                return true;
            }
            if (args.Length == 7 && args[0] == "--verify-training-menu")
            {
                using var trainingMenuContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyOriginalTrainingMenus(trainingMenuContent,
                    args[2], args[3], args[4], args[5]);
                File.WriteAllText(args[6], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 6 && args[0] == "--verify-legacy-battle-sound-contexts")
            {
                using var legacySoundContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyLegacyBattleSoundContexts(legacySoundContent,args[2],args[3],args[4]);
                File.WriteAllText(args[5],JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 7 && args[0] == "--verify-legacy-shockwave")
            {
                using var legacyShockwaveContent = LoadGameContent(args[1]);
                File.WriteAllText(args[6],JsonSerializer.Serialize(PcGameHost.VerifyLegacyShockwave(legacyShockwaveContent,args[2],args[3],args[4],args[5])));
                return true;
            }
            if (args.Length == 6 && args[0] == "--verify-first-turn")
            {
                using var firstTurnContent = LoadGameContent(args[1]);
                File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyFirstTurn(firstTurnContent,args[2],args[3],args[4])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-scripted-backgrounds")
            {
                using var scriptedContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyScriptedBackgrounds(scriptedContent,args[2],args[3]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(result));
                return true;
            }
            if(args.Length==5&&args[0]=="--verify-namek-visuals")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyNamekVisuals(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-namek-npc-animations")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyNamekNpcAnimations(checkContent,args[2])));return true;
            }
            if(args.Length==6&&args[0]=="--verify-ginyu-victory-waits")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyGinyuVictoryWaits(checkContent,args[2],args[3],args[4])));return true;
            }
            if(args.Length==6&&args[0]=="--verify-ginyu-waits")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyGinyuWaits(checkContent,args[2],args[3],args[4])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-namek-alternates")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyNamekAlternates(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-boss-threshold")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyBossThreshold(checkContent,args[2])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-goku-walk")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyGokuWalk(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-namek-logic")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyNamekLogic(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-dodoria-ship")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyDodoriaShip(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-survivors")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifySurvivors(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==6&&args[0]=="--verify-power-count")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyPowerCount(checkContent,args[2],args[3],args[4])));return true;
            }
            if(args.Length==6&&args[0]=="--verify-vegeta-bp")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[5],JsonSerializer.Serialize(PcGameHost.VerifyVegetaBp(checkContent,args[2],args[3],args[4])));return true;
            }
            if(args.Length==5&&args[0]=="--verify-cave-impact")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyCaveImpact(checkContent,args[2],args[3])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-training-refill")
            {
                using var checkContent=LoadGameContent(args[1]);File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyTrainingRefill(checkContent,args[2])));return true;
            }
            if(args.Length==4&&args[0]=="--verify-battle-dialogue")
            {
                using var checkContent=LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyBattleDialogue(checkContent,args[2])));return true;
            }
            if (args.Length is 5 or 6 && args[0] == "--verify-namek-story")
            {
                using var checkContent=LoadGameContent(args[1]);
                File.WriteAllText(args[^1],JsonSerializer.Serialize(PcGameHost.VerifyNamekStory(checkContent,args[2],args[3],args.Length==6?args[4]:null)));return true;
            }
            if (args.Length == 5 && args[0] == "--verify-vegeta-story")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyVegetaStory(checkContent,args[2],args[3])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-nappa-finale")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyNappaFinale(checkContent,args[2])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-vegeta-dialogue")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyVegetaDialogue(checkContent,args[2],args[3])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-training-window")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyTrainingWindow(checkContent,args[2],args[3])));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-rest-bubble")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(PcGameHost.VerifyRestBubble(checkContent,args[2])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-raditz-continuity")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyRaditzContinuity(checkContent,args[2],args[3])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-early-combat")
            {
                using var checkContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(PcGameHost.VerifyEarlyCombat(checkContent,args[2],args[3])));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-raditz-presentation")
            {
                using var raditzPresentationContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyRaditzPresentation(raditzPresentationContent,args[2],args[3]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-battle-sound-contexts")
            {
                using var contextContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyBattleSoundContexts(contextContent,args[2],args[3]);
                File.WriteAllText(args[4],JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] is "--verify-cave-save-repair" or "--verify-scripted-save-repair")
            {
                using var repairContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyCaveSaveRepair(repairContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-npc-battle-accuracy")
            {
                using var accuracyContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyNpcBattleAccuracy(accuracyContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-campaign-triggers")
            {
                using var triggerContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyCampaignTriggers(triggerContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-raditz-level")
            {
                using var levelContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyRaditzLevel(levelContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-battle-menu")
            {
                using var menuContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyOriginalBattleMenu(menuContent, args[2], args[3]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(result));
                return true;
            }

            if (args.Length == 4 && args[0] == "--verify-battle-item-controls")
            {
                using var itemContent = LoadGameContent(args[1]);
                var result = PcGameHost.VerifyOriginalBattleItemControls(itemContent, args[2]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 4 && args[0] == "--verify-scouter-ui")
            {
                using var scouterContent = LoadGameContent(args[1]);
                File.WriteAllText(args[3], JsonSerializer.Serialize(PcScouterUiChecks.Run(scouterContent, args[2])));
                return true;
            }
            if (args.Length == 3 && args[0] is "--verify-original-field-menu" or "--verify-original-field-recovery")
            {
                using var menuContent = LoadGameContent(args[1]);
                var result = args[0] == "--verify-original-field-menu"
                    ? PcGameHost.VerifyOriginalFieldMenu(menuContent)
                    : PcGameHost.VerifyOriginalFieldRecovery(menuContent);
                File.WriteAllText(args[2], JsonSerializer.Serialize(result));
                return true;
            }
            if (args.Length == 5 && args[0] == "--verify-battle-ui-controls")
            {
                using var uiContent = LoadGameContent(args[1]);
                File.WriteAllText(args[4], JsonSerializer.Serialize(
                    PcGameHost.VerifyOriginalBattleControls(uiContent, args[2], args[3])));
                return true;
            }
            if(args.Length==4&&args[0]=="--verify-host-controls")
            {
                using var controlsContent=new PcContent(contentPath);
                var controlsResult=PcGameHost.VerifyRecoveryControls(controlsContent,args[1],args[2]);
                File.WriteAllText(args[3],JsonSerializer.Serialize(controlsResult));return true;
            }
            if(args.Length==2&&args[0]=="--verify-flight-controls")
            {
                using var flightContent = LoadGameContent(contentPath);
                File.WriteAllText(args[1], JsonSerializer.Serialize(PcGameHost.VerifyFieldFlightControls(flightContent, args[1] + ".frames")));
                return true;
            }
        return false;
    }
}
