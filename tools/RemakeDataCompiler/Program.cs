using DbzLotss.RemakeDataCompiler;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

if(args.Length==5&&args[0]=="--complete-field-contexts")
{PcCompleteFieldContextsConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--upgrade-late-goku-flight")
{PcLateGokuFlightArtworkConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--upgrade-ssj-dialogue")
{PcSuperSaiyanDialogueConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--upgrade-ssj-upper")
{PcSuperSaiyanUpperConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--upgrade-goku-field")
{PcLateGokuFieldArtworkConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==4&&args[0]=="--repair-stock-stats")
{PcStockStatsRepair.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--repair-stock-battle-power")
{PcStockBattlePowerRepair.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--repair-ginyu-boss-power")
{PcGinyuBossPowerRepair.Run(args[1],args[2],args[3]);return;}

if(args.Length==3&&args[0]=="--repair-nail-departure")
{PcGuruDepartureRepair.Run(args[1],args[2]);return;}

if(args.Length==3&&args[0]=="--repair-guru-dialogue")
{PcGuruDialogueRepair.Run(args[1],args[2]);return;}

if(args.Length==4&&args[0]=="--repair-nail-power")
{PcNailPowerRepair.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--repair-escape-artwork")
{PcEscapeArtworkRepair.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--repair-zarbon-audio")
{PcZarbonCutawayRepair.Audio(args[1],args[2],args[3]);return;}

if(args.Length is 6 or 7&&args[0]=="--repair-zarbon-cutaway")
{PcZarbonCutawayRepair.Run(args[1],args[2],args[3],args[4],args[5],args.Length==7?args[6]:null);return;}

if(args.Length==4&&args[0]=="--upgrade-high-power-impacts")
{PcHighPowerImpactUpgrade.Run(args[1],args[2],args[3]);return;}

if(args.Length==5&&args[0]=="--upgrade-native-second-ending")
{PcSecondEndingVisualConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--upgrade-native-first-credit-branches")
{PcFirstEndingConverter.UpgradeBranches(args[1],args[2],args[3],args[4]);return;}

if(args.Length==5&&args[0]=="--add-native-first-credits")
{PcFirstEndingConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==3&&args[0]=="--enable-native-super-saiyan-scene")
{
    if(File.Exists(args[2])||File.Exists(args[2]+".conversion.json"))throw new IOException("Preserve prior native transformation candidates.");
    using var sceneParentContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    if(sceneParentContent.Data.SuperSaiyan is null||sceneParentContent.Data.NativeBattleGraphics is null)throw new InvalidDataException("Native transformation assets are unavailable.");
    using var sceneParentArchive=ZipFile.OpenRead(args[1]);using var sceneParentStream=sceneParentArchive.GetEntry("game.json")!.Open();var sceneCandidateManifest=System.Text.Json.Nodes.JsonNode.Parse(sceneParentStream)!.AsObject();
    if(sceneCandidateManifest["SuperSaiyan"]!["NativeSceneVersion"] is not null)throw new InvalidDataException("Native transformation owner already enabled.");
    sceneCandidateManifest["SuperSaiyan"]!["NativeSceneVersion"]=1;
    foreach(var list in new[]{sceneCandidateManifest["PreviousContentIdentities"]!.AsArray(),sceneCandidateManifest["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
        if(!list.Any(v=>v!.GetValue<string>()==sceneParentContent.Identity))list.Add(sceneParentContent.Identity);
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.Copy(args[1],args[2]);
    using(var sceneCandidateArchive=ZipFile.Open(args[2],ZipArchiveMode.Update))
    {sceneCandidateArchive.GetEntry("game.json")!.Delete();using var sceneManifestOutput=sceneCandidateArchive.CreateEntry("game.json",CompressionLevel.Optimal).Open();JsonSerializer.Serialize(sceneManifestOutput,sceneCandidateManifest);}
    File.WriteAllText(args[2]+".conversion.json",JsonSerializer.Serialize(new{Parent=sceneParentContent.Identity,NativeSceneVersion=1,ArtworkUnchanged=true,RuntimeSnapshotsImported=false,Experimental=true,SourceVisualTimingQualified=false}));
    Console.WriteLine("Prepared native transformation scene candidate; source comparison is still required.");return;
}

if(args.Length==4&&args[0]=="--add-guard-planning-tail")
{PcPlanningFieldUnderlayConverter.AddGuardTail(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--add-final-planning")
{PcFinalPlanningConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--add-planning-field-underlay")
{PcPlanningFieldUnderlayConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--add-final-approach")
{PcFinalApproachConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-goku-return"){PcGokuReturnConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-dende-blast-film"){PcDendeBlastFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-healer-transform-film"){PcHealerTransformFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--export-guard-movie-layer"){var guardLayerReport=JsonSerializer.Serialize(PcGuardMovieLayerExporter.Run(args[1]));File.WriteAllText(args[2],guardLayerReport);Console.WriteLine(guardLayerReport);return;}
if(args.Length==4&&args[0]=="--upgrade-final-form-film"){PcFinalFormFilmConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-island"){PcNamekIslandConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-repeat-escape"){PcNamekRepeatEscapeConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-guard-escape"){PcNamekGuardEscapeConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-namek-guard-film"){PcNamekGuardFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-namek-guard-return"){PcNamekGuardReturnConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-namek-fusion-film"){PcNamekFusionFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-map24-film"){PcMap24FilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-frieza-reinforcement-film"){PcFriezaReinforcementFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-first-frieza-film"){PcFirstFriezaTransformFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-nail-fusion-film"){PcNailFusionFilmConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-timed-frieza-movie"){PcTimedFriezaMovieConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-porunga-footers"){PcPorungaFooterConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-dende-balls"){PcDendeSummoningBallsConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-nail-messenger"){PcNailMessengerConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==5&&args[0]=="--verify-namek-npcs-animations"&&args[4]=="--npcs-only"){Console.WriteLine(JsonSerializer.Serialize(PcNamekNpcAnimationReference.Run(args[1],args[2],args[3],includeMovies:false)));return;}

if(args.Length==4&&args[0]=="--verify-namek-npcs-animations"){Console.WriteLine(JsonSerializer.Serialize(PcNamekNpcAnimationReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==2&&args[0]=="--upgrade-village-snes-visuals"){Console.WriteLine(JsonSerializer.Serialize(PcVillageVisualReference.Upgrade(args[1])));return;}

if(args.Length==5&&args[0]=="--dump-village-visual-stages"){PcVillageVisualReference.Dump(args[1],args[2],args[3],int.Parse(args[4]));return;}

if(args.Length==4&&args[0]=="--dump-village-visual-stages"){PcVillageVisualReference.Dump(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--verify-namek-alternates"){Console.WriteLine(JsonSerializer.Serialize(PcNamekAlternateReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--verify-frieza-roster"){Console.WriteLine(JsonSerializer.Serialize(PcFriezaRosterReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==3&&args[0]=="--verify-namek-boss-results"){Console.WriteLine(JsonSerializer.Serialize(PcNamekBossResultReference.Run(args[1],args[2])));return;}

if(args.Length==4&&args[0]=="--verify-namek-handoffs"){Console.WriteLine(JsonSerializer.Serialize(PcNamekHandoffReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--verify-namek-logic"){Console.WriteLine(JsonSerializer.Serialize(PcNamekLogicReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==3&&args[0]=="--verify-dodoria-ship"){Console.WriteLine(JsonSerializer.Serialize(PcDodoriaShipReference.Run(args[1],args[2])));return;}

if(args.Length==4&&args[0]=="--upgrade-goku-ship-art"){PcGokuShipArtworkUpgrade.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-dodoria-ship"){PcDodoriaShipUpgrade.Run(args[1],args[2],args[3]);return;}

if(args.Length==3&&args[0]=="--verify-survivor-source"){Console.WriteLine(JsonSerializer.Serialize(PcSurvivorSourceReference.Run(args[1],args[2])));return;}

if(args.Length==3&&args[0]=="--verify-power-count"){Console.WriteLine(JsonSerializer.Serialize(PcPowerItemReference.Run(args[1],args[2])));return;}

if(args.Length==3&&args[0]=="--verify-vegeta-bp"){Console.WriteLine(JsonSerializer.Serialize(PcVegetaBpReference.Run(args[1],args[2])));return;}

if(args.Length==4&&args[0]=="--upgrade-cave-impact"){PcCaveImpactUpgrade.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--verify-cave-impact"){Console.WriteLine(JsonSerializer.Serialize(PcCaveImpactReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==5&&args[0]=="--verify-goku-viewport")
{using var viewportContent=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);var result=PcGokuDepartureReference.VerifyFrames(args[1],viewportContent,args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));return;}

if(args.Length==4&&args[0]=="--upgrade-goku-viewport"){PcGokuDepartureViewportUpgrade.Run(args[1],args[2],args[3]);return;}

if(args.Length==3&&args[0]=="--observe-goku-departure"){PcGokuDepartureReference.Observe(args[1],args[2]);return;}

if(args.Length==4&&args[0]=="--verify-namek-ship"){Console.WriteLine(JsonSerializer.Serialize(PcNamekShipReference.Observe(args[1],args[3],args[2])));return;}
if(args.Length==4&&args[0]=="--upgrade-namek-ship"){PcNamekShipUpgrade.Run(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--observe-namek-ship"){Console.WriteLine(JsonSerializer.Serialize(PcNamekShipReference.Observe(args[1],args[2])));return;}

if(args.Length==4&&args[0]=="--observe-village-audio"){Console.WriteLine(JsonSerializer.Serialize(PcVillageAudioReference.Observe(args[1],args[2],args[3])));return;}
if(args.Length==5&&args[0]=="--verify-namek-dende"){File.WriteAllText(args[4],JsonSerializer.Serialize(PcNamekDendeReference.Run(args[1],args[2],args[3])));return;}

if(args.Length==5&&args[0]=="--add-zarbon-transformation"){PcZarbonTransformationUpgrade.Run(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--convert-saiyan-arrival"){PcSaiyanArrivalConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--observe-saiyan-arrival"){Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(PcSaiyanArrivalSource.Observe(args[1],args[2])));return;}
if(args.Length==4&&args[0]=="--convert-earth-dragon"){PcEarthDragonConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--observe-earth-dragon"){Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(PcEarthDragonSource.Observe(args[1],args[2])));return;}
if(args.Length==4&&args[0]=="--audit-map-data")
{PcEarthReadinessConverter.AuditMaps(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--audit-field-dialogue")
{PcEarthReadinessConverter.AuditDialogue(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--add-earth-readiness-artwork")
{PcEarthReadinessConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--add-raditz-dialogue")
{Console.WriteLine(JsonSerializer.Serialize(PcRaditzDialogueConverter.Upgrade(args[1],args[2],args[3])));return;}

if (args.Length == 5 && args[0] == "--add-field-presentation-artwork")
{
    PcFieldPresentationArtworkConverter.Upgrade(args[1], args[2], args[3], args[4]); return;
}
if (args.Length == 4 && args[0] == "--add-optional-training-artwork")
{
    PcOptionalTrainingArtworkConverter.Upgrade(args[1], args[2], args[3]); return;
}

if (args.Length == 5 && args[0] == "--add-saiyan-contact-artwork")
{
    PcSaiyanContactArtworkConverter.Upgrade(args[1], args[2], args[3], args[4]); return;
}
if (args.Length == 4 && args[0] == "--add-namek-healing-card-artwork")
{
    PcNamekHealingCardArtworkConverter.Upgrade(args[1], args[2], args[3]); return;
}

if (args.Length == 4 && args[0] == "--add-enemy-retreat")
{
    PcPreBattleRetreatConverter.Upgrade(args[1], args[2], args[3]); return;
}

if (args.Length == 4 && args[0] == "--add-raditz-sp")
{
    Console.WriteLine(JsonSerializer.Serialize(PcRaditzSpConverter.Upgrade(args[1], args[2], args[3])));
    return;
}

if (args.Length == 5 && args[0] == "--add-status-detail-artwork")
{
    PcStatusDetailArtworkConverter.Upgrade(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 4 && args[0] == "--add-field-markers")
{
    PcFieldMarkersConverter.Upgrade(args[1], args[2], args[3]); return;
}

if (args.Length == 5 && args[0] == "--check-field-maps")
{
    using var mapContent = new PcContent(args[2], validateImagePixels:false, deferAnimations:true);
    File.WriteAllText(args[4], JsonSerializer.Serialize(PcFieldMapChecks.Run(File.ReadAllBytes(args[1]), mapContent, args[3]))); return;
}

if(args.Length==5&&args[0]=="--check-cave-battle-backgrounds")
{
    if(File.Exists(args[4]))throw new IOException("Preserve earlier cave background comparisons.");
    using var caveContent=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    File.WriteAllText(args[4],JsonSerializer.Serialize(PcCaveBattleReference.Check(File.ReadAllBytes(args[1]),caveContent,args[3])));
    return;
}

if(args.Length==5&&args[0]=="--check-interior-battle-background")
{
    using var interiorContent=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    File.WriteAllText(args[4],JsonSerializer.Serialize(PcInteriorBattleReference.Check(File.ReadAllBytes(args[1]),interiorContent,args[3])));
    return;
}

if (args.Length == 4 && args[0] == "--check-enemy-formations")
{
    using var formationContent = new PcContent(args[2], validateImagePixels:false,deferAnimations:true);
    File.WriteAllText(args[3],JsonSerializer.Serialize(PcFormationReference.Check(File.ReadAllBytes(args[1]),formationContent)));
    return;
}

if (args.Length == 5 && args[0] == "--check-shop-ui")
{
    using var shopContent = new PcContent(args[2], validateImagePixels: false, deferAnimations: true);
    var result = PcShopUiReference.Check(args[1], shopContent, args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 6 && args[0] == "--upgrade-native-battle-audio")
{
    PcNativeEffectAudioPublisher.Upgrade(args[1], args[2], args[3], args[4], args[5], battleContext: true);
    return;
}

if (args.Length == 5 && args[0] == "--add-spirit-upper")
{
    var result = PcFixedSceneUpperConverter.Upgrade(args[1], args[2], args[3], spiritBomb: true);
    File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    return;
}

// Offline bounded upgrade: referenceROM parentPack class0SourceRecords
// class1SourceRecords freshOutputPack freshReport. Existing assets are retained.
if (args.Length == 7 && args[0] == "--add-syougekiha-upper")
{
    if (File.Exists(args[6])) throw new IOException("Choose a fresh Syougekiha upper report.");
    var result = PcSyougekihaUpperConverter.Upgrade(args[1], args[2], args[3], args[4], args[5]);
    File.WriteAllText(args[6], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 5 && args[0] == "--add-fixed-scene-upper")
{
    var result = PcFixedSceneUpperConverter.Upgrade(args[1], args[2], args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 5 && args[0] == "--add-continuation-upper")
{
    var result = PcContinuationUpperConverter.Upgrade(args[1], args[2], args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 5 && args[0] == "--check-followup-framing")
{
    using var content = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
    var result = PcFollowupFramingChecks.Run(content, File.ReadAllBytes(args[2]), args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 6 && args[0] == "--check-battle-transitions")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier transition evidence.");
    try
    {
        using var transitionContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcBattleTransitionChecks.Run(transitionContent, args[2], args[3], args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--add-planning-backgrounds")
{
    PcPlanningBackgroundConverter.Upgrade(args[1], args[2], args[3]);
    return;
}


if (args.Length == 6 && args[0] == "--check-battle-results")
{
    if (File.Exists(args[5])) throw new IOException("Preserve previous battle result evidence.");
    try
    {
        using var resultContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcBattleResultPlaybackChecks.Run(resultContent, args[2], args[3], args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-whole-planning")
{
    if (File.Exists(args[4])) throw new IOException("Preserve previous whole-planning evidence.");
    try
    {
        using var content = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcWholePlanningGoldenChecks.Run(content, File.ReadAllBytes(args[2]), args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--add-gameover-entrance")
{
    Console.WriteLine(JsonSerializer.Serialize(PcGameOverEntranceArtworkConverter.Upgrade(args[1],args[2],args[3])));
    return;
}

if(args.Length==4&&args[0]=="--goku-arrival-avatar-source")
{PcGokuArrivalAvatarReference.Run(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--trace-title-audio")
{
    PcTitleAudioReference.Observe(args[1],args[2],args[3]);return;
}

if(args.Length==5&&args[0]=="--add-native-title-sequence")
{
    PcTitleSequenceConverter.Upgrade(args[1],args[2],args[3],args[4]);
    return;
}

if (args.Length == 4 && args[0] == "--add-native-title-artwork")
{
    PcTitleArtworkConverter.Upgrade(args[1],args[2],args[3]);
    return;
}

if (args.Length == 4 && args[0] == "--add-hand-change")
{
    PcHandChangeArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 5 && args[0] == "--add-encounter-introduction-artwork")
{
    PcEncounterIntroductionConverter.Upgrade(args[1], args[2], args[3], args[4]);
    return;
}

if(args.Length==4&&args[0]=="--upgrade-gravity-portrait"){PcGravityPortraitUpgrade.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-training-hud"){PcTrainingHudArtworkConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--observe-jump-screen")
{
    if(Directory.Exists(args[4]))throw new IOException("Choose a fresh training screen observation.");Directory.CreateDirectory(args[4]);
    try{using var content=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var game=PcSession.LoadSave(content,File.ReadAllText(args[3]));for(var walk=0;walk<40&&(game.State.X!=128||game.State.Y!=95);walk++){if(game.State.X!=128)game.Move(Math.Sign(128-game.State.X),0);else game.Move(0,Math.Sign(95-game.State.Y));}game.Talk();for(var i=0;game.State.Dialogue is not null&&i<30;i++){if(game.State.Dialogue.WaitTicks>0)game.TickDialogue();else game.AdvanceDialogue();}if(!game.InKingKaiTraining)throw new InvalidDataException("The retained field save did not enter King Kai training.");game.ChooseKingKaiCommand(0);File.WriteAllText(Path.Combine(args[4],"native-before.pcsave.json"),game.Save());var proof=PcJumpScreenReference.Run(File.ReadAllBytes(args[2]),game,0,args[4]);File.WriteAllText(Path.Combine(args[4],"report.json"),JsonSerializer.Serialize(proof));}
    catch(Exception e){File.WriteAllText(Path.Combine(args[4],"report.json"),JsonSerializer.Serialize(new{Passed=false,Error=e.ToString()}));throw;}return;
}

if (args.Length == 4 && args[0] == "--convert-battle-results")
{
    PcBattleResultArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 4 && args[0] == "--convert-field-water")
{
    PcFieldWaterConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 5 && args[0] == "--check-field-water")
{
    if (File.Exists(args[4])) throw new IOException("Preserve previous water evidence.");
    try
    {
        using var waterContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcFieldWaterChecks.Run(waterContent, File.ReadAllBytes(args[2]), args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}


if (args.Length == 4 && args[0] == "--convert-battle-item-panels")
{
    PcBattleItemArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length >= 5 && args[0] == "--check-battle-full")
{
    if (File.Exists(args[4])) throw new IOException("Preserve previous full battle checks.");
    try
    {
        using var fullContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var ordersFile = args.Length > 5 && args[5] != "-" && !args[5].StartsWith("--") ? args[5] : null;
        var result = PcBattleFullPlaybackChecks.Run(fullContent, args[2], args[3],
            ordersFile, args.Contains("--require-static"));
        File.WriteAllText(args[4], JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-field-menu-goldens")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier field menu source goldens.");
    try
    {
        using var menuContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcFieldMenuGoldenChecks.Run(menuContent, File.ReadAllBytes(args[2]), args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--check-original-auto")
{
    if (File.Exists(args[5])) throw new IOException("Preserve previous Auto checks.");
    try
    {
        using var autoContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcAutomaticRoundChecks.Run(autoContent, args[2], args[3], args[4]);
        File.WriteAllText(args[5], System.Text.Json.JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], System.Text.Json.JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--scouter-ui")
{
    PcScouterUiConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 4 && args[0] == "--battle-ui")
{
    PcBattleUiConverter.Upgrade(args[1], args[2], args[3]);
    return;
}
if (args.Length == 5 && args[0] == "--add-normal-namek-field-artwork")
{
    PcNormalNamekFieldArtworkConverter.Upgrade(args[1], args[2], args[3], args[4]);
    return;
}
if (args.Length == 4 && args[0] == "--field-card-reveal-art")
{
    PcFieldCardRevealConverter.Upgrade(args[1], args[2], args[3]);
    return;
}
if (args.Length == 4 && args[0] == "--item-refusal-art")
{
    PcItemRefusalArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}
if (args.Length == 4 && args[0] is "--field-menu" or "--repair-field-menu")
{
    PcFieldMenuArtworkConverter.Upgrade(args[1], args[2], args[3], repairNoFlight: args[0] == "--repair-field-menu");
    return;
}
if (args.Length == 6 && args[0] == "--check-battle-ui")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier original battle UI checks.");
    try
    {
        using var uiContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcBattleUiChecks.Run(uiContent, args[2], args[3], args[4]);
        File.WriteAllText(args[5], System.Text.Json.JsonSerializer.Serialize(result));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], System.Text.Json.JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--upgrade-world-flight")
{
    PcWorldFlightConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 4 && args[0] == "--upgrade-field-flight-artwork")
{
    PcFieldFlightArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 4 && args[0] == "--upgrade-field-dialogue")
{
    PcDialogueArtworkConverter.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 6 && args[0] == "--publish-native-effect-audio")
{
    PcNativeEffectAudioPublisher.Upgrade(args[1], args[2], args[3], args[4], args[5]);
    return;
}

if (args.Length == 5 && args[0] == "--publish-native-finite-audio")
{
    PcNativeFiniteAudioPublisher.Upgrade(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 4 && args[0] == "--publish-native-battle-graphics")
{
    PcNativeBattleGraphicsPublisher.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 5 && args[0] == "--expand-native-grouped-save-assets")
{
    if (File.Exists(args[4])) throw new IOException("Choose a fresh grouped graphics module.");
    var previous = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(File.ReadAllBytes(args[2]))
        ?? throw new InvalidDataException("Missing prior native graphics module.");
    using var state = JsonDocument.Parse(File.ReadAllBytes(args[3]));
    var requests = state.RootElement.GetProperty("Battle").GetProperty("NativeSkills")
        .EnumerateObject().Select(row => row.Value.Deserialize<PcNativeSelectedSkillRequest>()
            ?? throw new InvalidDataException("Missing captured native request."))
        .Where(request => request.Group is not null).ToArray();
    if (requests.Length == 0) throw new InvalidDataException("The save has no actual grouped contact.");
    var expanded = EffectGraphicsAssetCompiler.ExpandForGroupedInputs(File.ReadAllBytes(args[1]), previous,
        requests.Select(request => request.Input(request.Environment.Clock4F, request.Environment.Clock51)));
    _ = new PcNativeBattleGraphics(expanded);
    var json = JsonSerializer.SerializeToUtf8Bytes(expanded);
    File.WriteAllBytes(args[4], json);
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        Passed = true, Requests = requests.Length, ResourceSegments = expanded.Resources.Length,
        ResourceBytes = expanded.Resources.Sum(resource => resource.Data.Length),
        ModuleSha256 = Convert.ToHexString(SHA256.HashData(json)), SourceFilmsRerun = 0
    }));
    return;
}

if (args.Length == 4 && args[0] is "--expand-native-graphics-assets" or "--expand-native-shared-zoom-assets" or "--expand-native-helper-assets" or "--expand-native-escape-assets" or "--expand-native-status-assets" or "--expand-native-gohan-assets" or "--expand-native-body-result-assets")
{
    var nativeAssetsDestination = Path.GetFullPath(args[3]);
    var nativeAssetsReport = nativeAssetsDestination + ".evidence.json";
    if (File.Exists(nativeAssetsDestination) || File.Exists(nativeAssetsReport))
        throw new IOException("Choose fresh native graphics assets.");
    var previousNativeAssets = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(File.ReadAllBytes(args[2]))
        ?? throw new InvalidDataException("Missing native graphics asset input.");
    _ = new PcNativeBattleGraphics(previousNativeAssets);
    var expandedNativeAssets = args[0] == "--expand-native-body-result-assets"
        ? EffectGraphicsAssetCompiler.ExpandForBodySwitchResult(File.ReadAllBytes(args[1]),previousNativeAssets)
        : args[0] == "--expand-native-gohan-assets"
        ? EffectGraphicsAssetCompiler.ExpandForGohanReactions(File.ReadAllBytes(args[1]),previousNativeAssets)
        : args[0] == "--expand-native-status-assets"
        ? EffectGraphicsAssetCompiler.ExpandForSkippedTurns(File.ReadAllBytes(args[1]),previousNativeAssets)
        : args[0] == "--expand-native-escape-assets"
        ? EffectGraphicsAssetCompiler.ExpandForEscapes(File.ReadAllBytes(args[1]),previousNativeAssets)
        : args[0] == "--expand-native-helper-assets"
        ? EffectGraphicsAssetCompiler.ExpandForHelpers(File.ReadAllBytes(args[1]),previousNativeAssets)
        : args[0] == "--expand-native-shared-zoom-assets"
        ? EffectGraphicsAssetCompiler.ExpandForSharedZoom(File.ReadAllBytes(args[1]), previousNativeAssets)
        : EffectGraphicsAssetCompiler.ExpandForSetup(File.ReadAllBytes(args[1]), previousNativeAssets);
    _ = new PcNativeBattleGraphics(expandedNativeAssets);
    var nativeAssetsBytes = JsonSerializer.SerializeToUtf8Bytes(expandedNativeAssets);
    Directory.CreateDirectory(Path.GetDirectoryName(nativeAssetsDestination)!);
    File.WriteAllBytes(nativeAssetsDestination, nativeAssetsBytes);
    var nativeAssetsEvidence = JsonSerializer.Serialize(new
    {
        Produced = true, Format = expandedNativeAssets.Format,
        Resources = expandedNativeAssets.Resources.Length,
        ResourceBytes = expandedNativeAssets.Resources.Sum(resource => resource.Data.Length),
        Bytes = nativeAssetsBytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(nativeAssetsBytes)),
        SourceSha256 = expandedNativeAssets.Programs.SourceSha256,
        RuntimeOwnerConnected = false, CompleteGraphicsCoverage = false
    }, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(nativeAssetsReport, nativeAssetsEvidence);
    Console.WriteLine(nativeAssetsEvidence);
    return;
}

if (args.Length == 4 && args[0] == "--export-native-graphics-programs")
{
    var programDestination = Path.GetFullPath(args[3]);
    var evidence = programDestination + ".evidence.json";
    if (File.Exists(programDestination) || File.Exists(evidence)) throw new IOException("Choose fresh native program outputs.");
    var exported = EffectGraphicsProgramExporter.Export(File.ReadAllBytes(args[1]), args[2]);
    Directory.CreateDirectory(Path.GetDirectoryName(programDestination)!);
    var options = new JsonSerializerOptions { WriteIndented = true };
    File.WriteAllText(programDestination, JsonSerializer.Serialize(exported.Data, options));
    File.WriteAllText(evidence, JsonSerializer.Serialize(exported.Evidence, options));
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        ExportCompleted = true, exported.Evidence.DecodedCommandCount,
        exported.Evidence.AllCommandGraphsDecoded, Boundaries = exported.Evidence.Boundaries.Length,
        RuntimeOwnerConnected = false
    }));
    return;
}

if (args.Length == 7 && args[0] == "--probe-psycho-beam-palettes")
{
    PcPsychoBeamPaletteProbe.Run(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if (args.Length == 9 && args[0] == "--publish-psycho-beam-indexed")
{
    PcPsychoBeamIndexedPublisher.Upgrade(args[1], args[2], args[3], args[4], args[5], args[6], args[7], args[8]);
    return;
}

if (args.Length == 7 && args[0] == "--convert-psycho-beam-components")
{
    PcPsychoBeamComponentConverter.Upgrade(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if (args.Length == 7 && args[0] == "--publish-grouped-explosion-indexed")
{
    PcGroupedExplosionIndexedPublisher.Upgrade(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if (args.Length == 7 && args[0] == "--probe-grouped-explosion-palettes")
{
    PcGroupedExplosionPaletteProbe.Run(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if (args.Length == 7 && args[0] == "--upgrade-grouped-explosion-components")
{
    PcGroupedExplosionArchivePublisher.Upgrade(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if (args.Length == 5 && args[0] == "--probe-grouped-explosion-components")
{
    PcGroupedExplosionComponentProbe.Run(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 3 && args[0] == "--pack-skill-palettes")
{
    PcSkillPaletteArchiveConverter.Pack(args[1], args[2]);
    return;
}

if (args.Length == 5 && args[0] == "--upgrade-skill-palettes")
{
    PcSkillPaletteConverter.Upgrade(args[1], args[2], args[3], args[4]);
    return;
}

if (args.Length == 4 && args[0] == "--publish-syougekiha-tracks")
{
    PcSyougekihaTrackPublisher.Upgrade(args[1], args[2], args[3]);
    return;
}

if (args.Length == 7 && args[0] == "--upgrade-syougekiha-components")
{
    PcSyougekihaComponentConverter.Upgrade(args[1], args[2], args[3], args[4], args[5], args[6]);
    return;
}

if(args.Length==5&&args[0]=="--publish-time-freeze-tracks"){PcTimeFreezeTrackPublisher.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==6&&args[0]=="--upgrade-time-freeze-components"){PcTimeFreezeComponentConverter.Upgrade(args[1],args[2],args[3],args[4],args[5]);return;}
if(args.Length==6&&args[0]=="--upgrade-ordinary-barrage-legacy14339"){PcOrdinaryBarrageLegacy14339Converter.Upgrade(args[1],args[2],args[3],args[4],args[5]);return;}
if(args.Length==7&&args[0]=="--publish-ordinary-barrage-aliases"){PcOrdinaryBarrageAliasPublisher.Upgrade(args[1],args[2],args[3],args[4],args[5],args[6]);return;}
if(args.Length==5&&args[0]=="--publish-ordinary-barrage-aliases"){PcOrdinaryBarrageAliasPublisher.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--publish-ordinary-barrage-tracks"){PcOrdinaryBarrageTrackPublisher.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--upgrade-ordinary-barrage-components"){PcOrdinaryBarrageComponentConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==6&&args[0]=="--upgrade-grouped-ki"){PcGroupedKiConverter.Upgrade(args[1],args[2],args[3],args[4],args[5]);return;}
if(args.Length==7&&args[0]=="--upgrade-copy-presentation"){PcCopyPresentationConverter.Upgrade(args[1],args[2],args[3],args[4],args[5],int.Parse(args[6]));return;}
if(args.Length==4&&args[0]=="--probe-copy-presentation"){var copyResult=PcCopyPresentationSourceProbe.Run(args[1],args[2],args[3]);Console.WriteLine(JsonSerializer.Serialize(copyResult,new JsonSerializerOptions{WriteIndented=true}));return;}
if(args.Length==6&&args[0]=="--upgrade-normal-menu-skills"){PcNormalMenuSkillConverter.Upgrade(args[1],args[2],args[3],args[4],args[5]);return;}
if(args.Length==5&&args[0]=="--upgrade-moon-physical"){PcMoonPhysicalConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==6&&args[0]=="--upgrade-moon-transformation"){PcMoonPresentationConverter.Upgrade(args[1],args[2],args[3],args[4],args[5]);return;}
if(args.Length==5&&args[0]=="--upgrade-reverse-giant-physical"){PcGiantPhysicalConverter.UpgradeReverse(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-gravity-training"){PcGravityTrainingConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-giant-party-allies"){PcGiantPartyAlliesConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-giant-story-forms"){PcGiantPhysicalStoryFormsConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-giant-physical-backdrop"){PcGiantPhysicalBackdropConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-jump-training"){PcJumpTrainingConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--probe-solar-flare"){PcSolarFlareConverter.Probe(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-solar-flare"){PcSolarFlareConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==3&&args[0]=="--probe-giant-physical-state"){PcGiantPhysicalDiagnostic.Run(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--upgrade-giant-physical"){PcGiantPhysicalConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==3&&args[0]=="--prepare-training-release-save"){PcTrainingReleaseFixture.Write(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--upgrade-human-training-sounds"){PcHumanTrainingSoundConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--upgrade-human-training"){PcHumanTrainingConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--probe-human-training-hold"){PcHumanTrainingReference.Probe(args[1],args[2],false,int.Parse(args[3]));return;}
if(args.Length==3&&args[0]=="--export-human-training"){PcHumanTrainingReference.Probe(args[1],args[2],true);return;}
if(args.Length==3&&args[0]=="--probe-human-training"){PcHumanTrainingReference.Probe(args[1],args[2]);return;}
if(args.Length==4&&args[0]=="--upgrade-popo-fade"){PcPopoFadeConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-cave-guard"){PcCaveGuardConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-healing-tank"){PcHealingTankConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-giant-discs"){PcGiantDiscConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==6&&args[0]=="--upgrade-giant-discs"){PcGiantDiscConverter.Upgrade(args[1],args[2],args[3],int.Parse(args[4]),int.Parse(args[5]));return;}
if(args.Length==3&&args[0]=="--probe-giant-disc-missed"){PcGiantDiscMissProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-giant-disc-fixed"){PcGiantDiscProbe.Run(args[1],args[2],repairZeroRankWait:true);return;}
if(args.Length==3&&args[0]=="--probe-giant-disc"){PcGiantDiscProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--trace-projectile-entry"){PcProjectileEntryTrace.Run(args[1],args[2]);return;}
if(args.Length==6&&args[0]=="--upgrade-projectile-entries"){PcProjectileEntryConverter.Upgrade(args[1],args[2],args[3],int.Parse(args[4]),int.Parse(args[5]));return;}
if(args.Length==5&&args[0]=="--upgrade-projectile-entries"){PcProjectileEntryConverter.Upgrade(args[1],args[2],args[3],int.Parse(args[4]));return;}
if(args.Length==4&&args[0]=="--upgrade-projectile-entries"){PcProjectileEntryConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--probe-projectile-entry"){PcProjectileEntryProbe.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--qualify-projectile-counts"){PcProjectileCountQualification.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-projectiles"){PcProjectileConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--probe-projectile-motion"){PcProjectileMotionProbe.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-continuation-palettes")
{PcContinuationPaletteConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-continuations")
{PcContinuationConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--probe-followup-motion")
{PcFollowUpMotionProbe.Run(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--qualify-super-saiyan"){PcSuperSaiyanQualification.Run(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-super-saiyan"){PcSuperSaiyanConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--probe-super-saiyan"){PcSuperSaiyanProbe.Run(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--extend-frieza-helper"){PcTransformationHelperUpgrade.Run(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--qualify-frieza-transformations"){PcTransformationQualification.Run(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-frieza-transformations"){PcTransformationConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--probe-frieza-transformation"){PcTransformationProbe.Run(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--upgrade-skill-contexts"){PcSkillAnimationConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-skill-animations"){PcSkillAnimationConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--probe-body-switch-owner"){PcBodySwitchOwnerProbe.Run(args[1],args[2],int.Parse(args[3]),int.Parse(args[4]));return;}
if(args.Length==4&&args[0]=="--upgrade-body-switch-turn-scenes"){PcBodySwitchSceneConverter.Upgrade(args[1],args[2],args[3],true);return;}
if(args.Length==4&&args[0]=="--upgrade-party-rescans"){PcBodyActionRescanConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-body-switch-scenes"){PcBodySwitchSceneConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-yajirobe-support"){PcRaditzSceneConverter.UpgradeYajirobe(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-gohan-support"){PcRaditzSceneConverter.UpgradeSupport(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-raditz-scenes"){PcRaditzSceneConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--probe-support-motion"&&args[3]=="all-targets"){PcSupportMotionProbe.Run(args[1],args[2],true);return;}
if(args.Length==3&&args[0]=="--probe-spirit-record-sharing"){PcSpiritBombSceneRecords.Probe(args[1],args[2]);return;}
if(args.Length==5&&args[0]=="--upgrade-spirit-batch-scenes"){PcSpiritBombSceneConverter.Upgrade(args[1],args[2],args[3],maximumOwners:int.Parse(args[4]));return;}
if(args.Length==4&&args[0]=="--upgrade-spirit-turn-scenes"){PcSpiritBombSceneConverter.Upgrade(args[1],args[2],args[3],true);return;}
if(args.Length==4&&args[0]=="--upgrade-spirit-scenes"){PcSpiritBombSceneConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--probe-spirit-scene-invariants"){PcSpiritBombSceneInvariantProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-spirit-scenes"){PcSpiritBombSceneProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-body-switch-invariants"){PcBodySwitchInvariantProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-body-switch-scenes"){PcBodySwitchSceneProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-body-switch-motion"){PcBodySwitchMotionProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-support-motion"){PcSupportMotionProbe.Run(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--probe-raditz-motion"){PcRaditzMotionProbe.Run(args[1],args[2]);return;}
if(args.Length==4&&args[0]=="--probe-skill-variants"){PcSkillVariantProbe.Run(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--pack-native-masks"){PcImageMaskConverter.Upgrade(args[1],args[2]);return;}
if(args.Length==3&&args[0]=="--pack-native-skills"){PcSkillBankConverter.Upgrade(args[1],args[2]);return;}
if(args.Length is 4 or 5&&args[0]=="--probe-skill-motion"){PcSkillMotionProbe.Run(args[1],args[2],args[3],args.Length==5?args[4].Split(',').Select(int.Parse).ToArray():null);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-visuals"){PcBattleVisualConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--probe-battle-visuals"){PcBattleVisualProbe.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-effects"){PcBattleEffectConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-motion"){PcBattleMotionConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==3&&args[0]=="--probe-battle-motion"){PcPhysicalMotionReference.Probe(args[1],args[2]);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-poses"){PcBattlePoseConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-artwork"){PcBattleArtworkConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-search-effects"){PcSearchEffectConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-search"){PcSearchConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-radar"){PcRadarConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-opening-captions"){PcOpeningCaptionConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-opening"){PcOpeningConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-battle-drops"){PcBattleDropConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-spirit-bomb"){PcSpiritBombConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-second-ending"){PcSecondEndingConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--upgrade-ending"){PcEndingConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-frieza-combat"){PcFriezaCombatConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-first-frieza"){PcFirstFriezaConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--add-dende-menu-artwork"){PcDendeMenuArtworkConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--upgrade-dende"){PcDendeConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==5&&args[0]=="--upgrade-nail"){PcNailConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-summoning"){PcSummoningConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-copy-frieza"){PcCopyFriezaConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-ginyu-victory-waits"){PcGinyuWaitUpgrade.Run(args[1],args[2],args[3],victory:true);return;}
if(args.Length==4&&args[0]=="--upgrade-ginyu-waits"){PcGinyuWaitUpgrade.Run(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-ginyu-victory"){PcGinyuVictoryConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-goku-capsule"){PcGokuCapsuleConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-ginyu-field"){PcGinyuFieldConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-ginyu-arrival"){PcGinyuArrivalConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-zarbon-return"){PcZarbonReturnConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-zarbon"){PcNamekZarbonConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-guru"){PcNamekGuruConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-bobo"){PcNamekBoboConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-fairy"){PcNamekFairyConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-cave-routes"){PcNamekCaveRoutesConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-field-return"){PcNamekFieldReturnConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==5&&args[0]=="--upgrade-namek-impact"){PcNamekImpactConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-attack"){PcNamekAttackConverter.Upgrade(args[1],args[2],args[3]);return;}

if(args.Length==4&&args[0]=="--upgrade-namek-cutaway")
{PcNamekCutawayConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-gravity")
{PcGravityConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-goku-ship")
{PcGokuShipConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-dodoria")
{PcNamekDodoriaConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-cui")
{PcNamekCuiConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-cave")
{PcNamekCaveConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==4&&args[0]=="--upgrade-child")
{PcNamekChildConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--upgrade-pursuit")
{PcPursuitConverter.Upgrade(args[1],args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--upgrade-village-scenes")
{PcVillageSceneConverter.Upgrade(args[1],args[2],args[3]);return;}
if(args.Length==6&&args[0]=="--upgrade-village")
{PcCombatConverter.Upgrade(args[1],args[2],args[3],village:true,villageMedia:args[4],pursuitAssets:args[5]);return;}
if(args.Length==6&&args[0]=="--upgrade-namek")
{PcCombatConverter.Upgrade(args[1],args[2],args[3],namek:true,villageMedia:args[4],pursuitAssets:args[5]);return;}
if(args.Length==6&&args[0]=="--upgrade-departure")
{PcCombatConverter.Upgrade(args[1],args[2],args[3],departure:true,villageMedia:args[4],pursuitAssets:args[5]);return;}
if(args.Length==6&&args[0]=="--upgrade-abilities")
{PcCombatConverter.Upgrade(args[1],args[2],args[3],abilities:true,villageMedia:args[4],pursuitAssets:args[5]);return;}
if(args.Length==6&&args[0]=="--upgrade-vegeta")
{PcCombatConverter.Upgrade(args[1],args[2],args[3],vegeta:true,villageMedia:args[4],pursuitAssets:args[5]);return;}
if (args.Length == 6 && args[0] == "--upgrade-earth-party")
{ PcCombatConverter.Upgrade(args[1],args[2],args[3],earthParty:true,villageMedia:args[4],pursuitAssets:args[5]);return; }
if (args.Length == 6 && args[0] == "--upgrade-earth-return")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3], earthReturn:true,villageMedia:args[4],pursuitAssets:args[5]); return; }
if (args.Length == 6 && args[0] == "--upgrade-king-kai")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3], kingKai:true,villageMedia:args[4],pursuitAssets:args[5]); return; }
if (args.Length == 6 && args[0] == "--upgrade-journey")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3], journey:true,villageMedia:args[4],pursuitAssets:args[5]); return; }
if (args.Length == 6 && args[0] == "--upgrade-training")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3], training:true,villageMedia:args[4],pursuitAssets:args[5]); return; }
if (args.Length == 6 && args[0] == "--upgrade-story")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3], story:true,villageMedia:args[4],pursuitAssets:args[5]); return; }
if (args.Length == 6 && args[0] == "--upgrade-combat")
{ PcCombatConverter.Upgrade(args[1], args[2], args[3],villageMedia:args[4],pursuitAssets:args[5]); return; }
if(args.Length>0&&args[0].StartsWith("--upgrade-",StringComparison.Ordinal))throw new ArgumentException("Developer upgrades require <reference-ROM> <previous.pcdata> <new.pcdata> <village-scenes.zip> <decoded-pursuit-assets>; --upgrade-village-scenes instead takes <previous.pcdata> <village-scenes.zip> <new.pcdata>.");
if (args.Length is < 4 or > 5) throw new ArgumentException("Usage: RemakeDataCompiler <development-ROM> <output.pcdata> [labels.json] <village-scenes.zip> <decoded-pursuit-assets>");
var destination = Path.GetFullPath(args[1]);
if (File.Exists(destination)) throw new IOException("Choose a new content output; earlier assets are preserved.");
Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
var original = OriginalGameData.Load(args[0]);
var report = LotssOriginalRomExtractor.ExtractFromFile(args[0]);
var bytes = File.ReadAllBytes(args[0]);
var effects = new OriginalEffectData(bytes);
var graphics = new OriginalBattleGraphics(bytes);
var encounters = new OriginalFieldEncounterData(effects);
var world = new PcWorldConverter(effects);
var fieldArt = new PcFieldArtConverter(effects);
using var labels = args.Length == 5 ? JsonDocument.Parse(File.ReadAllBytes(args[2])) : null;
string Name(string category, int id, Func<string> fallback)
{
    if (labels is not null && labels.RootElement.TryGetProperty(category, out var table) && table.TryGetProperty(id.ToString(), out var name))
        return name.GetString() ?? fallback();
    return fallback();
}
var data = new PcGameData
{
    Format = "lotss-pc-content-19",
    CardProfiles = original.CardValueProfiles.Select(p => p.ToArray()).ToArray(), CardStyles = original.CardStyles.ToArray(),
    HandProfile = Enumerable.Range(0, 32).Select(i => effects.ReadByte(0x01C28E + i)).ToArray(),
    EnemyBpOffsets = original.EnemyBpOffsets.ToArray(),
    Actors = report.Battlers.Select(a => new PcActor(a.Index, Name("actors", a.Index, () => world.Name(0x02ACE8, a.Index)),
        a.FavoriteCard, a.Level, a.Health, a.Ki, a.BattlePower, a.Defense, a.Rage, a.Experience, original.CardPolicy(a.Index),
        original.ActionOptions(a.Index).Select(s => new PcSkill(s.ListIndex, s.Selector, s.Metadata, s.DamageScale, s.Companion)).ToArray())).ToList(),
    Actions = report.ActionMetadata.Actions.Select(a => new PcAction(a.Index, Name("actions", a.Index, () => world.Name(0x02AEA6, a.Index)), a.KiCost, checked((byte)a.PropertyFlagsRaw))).ToList(),
    Curves = report.LevelCurves.Select(c => new PcCurve(c.Index, c.Id, c.Levels.Select(l => new PcLevel(l.Level, l.Health, l.Ki, l.BattlePower, l.Experience, l.Rage)).ToArray())).ToList(),
    Encounters = report.EncounterGroups.Select(e => new PcEncounter(e.Index, e.RawSlots.Select(i => i == 255 ? (int?)null : i).ToArray())).ToList()
};
var temporary = destination + ".partial";
var rejected = new List<string>();
try
{
    using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
    {
        void Write(string entry, byte[] value) { using var stream = archive.CreateEntry(entry, CompressionLevel.Fastest).Open(); stream.Write(value); }
        void Image(string id, int width, int height, byte[] rgba, int originX = 0, int originY = 0)
        {
            var entry = "images/" + id + ".rgba";
            data.Images.Add(new(id, entry, width, height, originX, originY, Convert.ToHexString(SHA256.HashData(rgba)))); Write(entry, rgba);
        }
        foreach (var id in Enumerable.Range(0, 106).Where(graphics.HasIdentity))
        {
            OriginalActorGraphicsMemory? previous = null;
            for (var pose = 0; pose < graphics.PoseCount(id); pose++)
            {
                try
                {
                    var decoded = graphics.Decode(id, pose, memory: previous); previous = decoded.Memory;
                    Image($"actors/{id}/{pose}", decoded.Width, decoded.Height, decoded.Rgba, decoded.OriginX, decoded.OriginY);
                }
                catch (InvalidDataException ex) { rejected.Add($"actor {id}, pose {pose}: {ex.Message}"); }
            }
        }
        for (byte id = 0; id < 64; id++)
        {
            // Alternate map resources are decoded here into ordinary PC atlases.
            var map = new OriginalFieldMap(effects, id, alternate: id >= 48);
            var columns = map.Width / 8; var rows = map.Height / 8;
            var tiles = new int[columns * rows]; var terrain = new byte[tiles.Length];
            var seen = new Dictionary<ushort, int>(); var tilePixels = new List<byte[]>(); var tilePriority = new List<byte[]>();
            for (var y = 0; y < rows; y++) for (var x = 0; x < columns; x++)
            {
                var sample = map.Sample(x * 8, y * 8)!.Value;
                if (!seen.TryGetValue(sample.Tile, out var index))
                { index = seen.Count; seen.Add(sample.Tile, index); var decoded = map.RenderLayer(x * 8,y * 8,8,8,0); tilePixels.Add(decoded.Pixels); tilePriority.Add(decoded.Priority); }
                tiles[y * columns + x] = index; terrain[y * columns + x] = sample.Terrain;
            }
            const int atlasColumns = 32; var atlasRows = Math.Max(1, (tilePixels.Count + atlasColumns - 1) / atlasColumns);
            var atlas = new byte[atlasColumns * atlasRows * 8 * 8 * 4];
            for (var tile = 0; tile < tilePixels.Count; tile++) for (var row = 0; row < 8; row++)
                tilePixels[tile].AsSpan(row * 32, 32).CopyTo(atlas.AsSpan(((tile / atlasColumns * 8 + row) * atlasColumns * 8 + tile % atlasColumns * 8) * 4));
            var imageId = $"maps/{id}/tiles"; Image(imageId, atlasColumns * 8, atlasRows * 8, atlas);
            var priority = new byte[atlasColumns * atlasRows * 64];
            for (var tile = 0; tile < tilePriority.Count; tile++) for (var row = 0; row < 8; row++)
                tilePriority[tile].AsSpan(row*8,8).CopyTo(priority.AsSpan((tile/atlasColumns*8+row)*atlasColumns*8+tile%atlasColumns*8));
            data.Images[^1] = data.Images[^1] with { Priority = priority };
            var regions = (id < 48 ? encounters.Regions(id) : []).Select(r => new PcRegion(r.MinX, r.MaxX, r.MinY, r.MaxY, r.Region,
                encounters.BaseRate(id, r.Region), r.Region == 0 ? [] : Enumerable.Range(0, 8).Select(f => (int)encounters.Group(id, r.Region, (byte)f)).ToArray())).ToArray();
            data.Maps.Add(new() { Id = id, Width = map.Width, Height = map.Height, Atlas = imageId, Tiles = tiles, Terrain = terrain, Regions = regions, Interior = id >= 48,
                SpawnX = id < 48 ? effects.ReadWord(0x06FCDF + id * 4) : 128, SpawnY = id < 48 ? effects.ReadWord(0x06FCE1 + id * 4) : 168 });
            Console.WriteLine($"Converted map {id}: {map.Width}x{map.Height}, {tilePixels.Count} resolved tiles.");
        }
        world.Populate(data, report);
        fieldArt.Populate(data, Image);
        data.FieldMarkers = PcFieldMarkersConverter.Convert(effects, data);
        PcCombatConverter.Populate(data, effects);
        PcEarlyStoryConverter.Populate(data, effects, Image);
        PcTrainingJourneyConverter.Populate(data, effects, Image);
        PcEarthReturnConverter.Populate(data, effects, Image);
        PcEarthPartyConverter.Populate(data,effects,Image);
        fieldArt.PopulateEarthGohan(data,Image);
        PcVegetaDepartureConverter.Populate(data,effects,Image);
        PcNamekJourneyConverter.Populate(data,effects,Image);
        PcNamekVillageConverter.Populate(data,effects,Image);
        PcVillageSceneConverter.Populate(data,args[^2],Image);
        PcPursuitConverter.Populate(data,effects,args[^1],Image);
        PcNamekChildConverter.Populate(data,effects,Image);
        PcNamekCaveConverter.Populate(data,effects,Image);
        PcNamekCuiConverter.Populate(data,effects,Image);
        Write("game.json", JsonSerializer.SerializeToUtf8Bytes(data));
    }
    // Re-open through the production loader before exposing the completed pack.
    using (var content = new PcContent(temporary,intermediateFormat:19))
        Console.WriteLine($"Validated {content.Data.Actors.Count} actors, {content.Data.Actions.Count} actions, {content.Data.Maps.Count} maps, {content.Data.Images.Count} images.");
    File.Move(temporary, destination);
    File.WriteAllText(destination + ".conversion.json", JsonSerializer.Serialize(new { data.Format, ActorCount = data.Actors.Count,
        ActionCount = data.Actions.Count, MapCount = data.Maps.Count, ImageCount = data.Images.Count,
        SkippedPoseCount = rejected.Count, SkippedPoses = rejected, WorldWarnings = world.Warnings, FieldArtWarnings = fieldArt.Warnings,
        MessageCount = data.Messages.Count, RoomCount = data.Rooms.Count, ExecutesCpu = false, CopiesCartridge = false,
        OutputSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination))) }, new JsonSerializerOptions { WriteIndented = true }));
}
catch { if (File.Exists(temporary)) File.Delete(temporary); throw; }
