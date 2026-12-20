using System.IO.Compression;
using System.Text;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Battle.Turns;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Content.Presentation;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Rendering;

var tests = new (string Name, Action Body)[]
{
    ("split attacks restore complete actor OBJ banks and preserve byte backups", EffectVmStagedBankChecks.Run),
    ("giant sprite fades preserve shared battle panels and valid bitmap fades", EffectGiantHudFadeChecks.Run),
    ("resolved background keyframes preserve pixel boundaries, crops and snapshot purity", () => { _ = BackgroundScrollChecks.Run(); }),
    ("camera raster profiles require qualified contexts and complete destinations", () => { _ = CameraRasterProfileChecks.Run(); }),
    ("selected graphics input owns captured records and shared entry rules", () =>
        { _ = PcEffectOrdinarySkillInputChecks.Run(); }),
    ("camera request masking retains source operand scratch", () =>
        { _ = DbzLotss.RemakeCore.Tests.EffectVmCameraPrefetchChecks.Run(); }),
    ("native graphics resources preserve aliases, ownership and bounds", () => { _ = PcEffectGraphicsDataChecks.Run(); }),
    ("native graphics programs preserve typed branches and guarded execution", () =>
        { _ = DbzLotss.RemakeCore.Tests.EffectGraphicsProgramProviderChecks.Run(); }),
    ("object commands 77 and 78 preserve source timers and movement", () =>
        { _ = DbzLotss.RemakeCore.Tests.EffectVmObjectCommand7778Checks.Run(); }),
    ("object position gate preserves source actor timer and signed word wrap", ObjectPositionGateTests.Run),
    ("recipient animation gates and active display hide follow IDA bytes", RecipientAnimationGateTests.Run),
    ("Body Switch exchanges live body fields and preserves record tails", BodySwitchRecordRegression.ExchangeBoundaries),
    ("Body Switch copy-back waits for the selected KO and retains live stats", BodySwitchRecordRegression.CopyBackGates),
    ("Body Switch opposing KO restores bodies, removes the opponent and recovers 6 HP", BodySwitchRecordRegression.OpposingKnockoutCopyBack),
    ("Body Switch stages fixed player/opponent lanes for either initiator", BodySwitchRecordRegression.StagePhysicalLanes),
    ("round menu reset preserves combat state and honors carried command gates", RoundResetRegression.Reset),
    ("Demon Wave staged result preserves high damage byte and untouched states", DemonWaveRegression.StagedResult),
    ("original attack-scale setup preserves latch buckets and flagged/staged gates", AttackScaleSetupRegression.BucketsAndGates),
    ("natural original physical hit and follow-up damage", NaturalBattleRegression.PhysicalHitAndFollowUp),
    ("natural original Kamehameha damage", NaturalBattleRegression.KamehamehaDamage),
    ("natural original Solar Flare and BP comparison boundaries", NaturalBattleRegression.SolarFlareStatus),
    ("action-completion KI debit preserves cost/scale distinction", NaturalBattleRegression.KiDebit),
    ("selected-action result accumulator follows card/BP/accuracy gates", NaturalBattleRegression.ResultAccumulator),
    ("enemy BP setup preserves decimal scratch and carry behavior", NaturalBattleRegression.EnemyBpSetup),
    ("attack scale preserves chained byte carry and ASL wrap", NaturalBattleRegression.ByteScaleCarry),
    ("physical follow-up gate preserves normal-form predicate and byte arithmetic", FollowUpRegression.Gate),
    ("repeated-target counter follows side/target identity and byte wrap", FollowUpRegression.RepeatTarget),
    ("original combined priority compares both sides against shared tuple", OriginalPriorityRegression.CombinedScan),
    ("original priority exact ties advance only the attack RNG", OriginalPriorityRegression.ExactTies),
    ("turn-progress profiles preserve class/status/flow overrides", TurnProgressRegression.ProfilesAndGates),
    ("original action cursor follows schedules and bounded retries", ActionCursorRegression.ScheduleAndRetries),
    ("original affordability precheck uses raw costs and interior slots", ActionCursorRegression.AffordabilityWindow),
    ("original target fallback wraps and respects participation flags", TargetFallbackRegression.SlotsAndParticipation),
    ("original automatic target policies preserve packed stats and RNG", AutomaticTargetRegression.PoliciesAndRng),
    ("original class and Body Switch target branches preserve early exits", AutomaticTargetRegression.ClassAndBodySwitch),
    ("failed target policy does not consume RNG", AutomaticTargetRegression.FailureDoesNotConsumeRandom),
    ("player priority ranks by +$14, +$15, +$0E", PlayerPriorityRanksByTuple),
    ("player priority skips staged $F0 marker", PlayerPrioritySkipsF0),
    ("opponent priority skips terminal $70 control", OpponentPrioritySkipsTerminal70),
    ("exact tuple tie follows RNG bit $2F bit6", TieBreakUsesRandomBit6),
    ("special action prepass marks +$18 bit $08", SpecialActionPrepassMarksBit08),
    ("status skip keeps $80 sticky and decrements higher negative values", StatusSkipConsumption),
    ("+$18 control add preserves outside bits and clamps $70", TurnControlSaturates70),
    ("+$18 action setup and staged markers preserve documented subfields", TurnControlActionSetupAndStagedMarkers),
    ("automatic action selection skips invalid and unaffordable entries", ActionSelectionSkipsInvalidAndUnaffordable),
    ("automatic action selection falls back after bounded scan", ActionSelectionFallsBackAfterBoundedScan),
    ("action selection reset and invalidation clear action state", ActionSelectionResetAndInvalidation),
    ("action list display iterator skips sentinels and keeps local count", ActionListDisplayIteratorSkipsSentinelsAndKeepsLocalCount),
    ("action refresh gate activates and refreshes player skill action", ActionRefreshGateActivatesAndRefreshesPlayerSkillAction),
    ("BP ratio override selector follows ordinary nonzero gate", BpRatioOverrideSelectorFollowsOrdinaryNonzeroGate),
    ("normal physical effect selector follows documented table", NormalPhysicalEffectSelectorFollowsDocumentedTable),
    ("normal physical effect selector handles direct and negative routes", NormalPhysicalEffectSelectorHandlesDirectAndNegativeRoutes),
    ("normal physical effect profiles classify presentation-only streams", NormalPhysicalEffectProfilesClassifyPresentationOnlyStreams),
    ("action resolver state context save restores observed bytes", ActionResolverStateContextSaveRestoresObservedBytes),
    ("battle record lifecycle resets long-record transient state", BattleRecordLifecycleResetsLongRecordTransientState),
    ("battle record lifecycle sync preserves long-record action id", BattleRecordLifecycleSyncPreservesLongRecordActionId),
    ("battle record flags apply documented bit lifecycle", BattleRecordFlagsApplyDocumentedBitLifecycle),
    ("battle record flags select eligible copy source", BattleRecordFlagsSelectEligibleCopySource),
    ("action variant expander follows extracted thresholds", ActionVariantExpanderFollowsExtractedThresholds),
    ("extracted action resolver applies fixed leaves and KI gate", ExtractedActionResolverAppliesFixedLeavesAndKiGate),
    ("automatic action selection can use extracted resolver output", ActionSelectionUsesExtractedResolverOutput),
    ("extracted action resolver gates once-only BP power up", ExtractedActionResolverGatesOnceOnlyPowerUp),
    ("extracted action resolver mutates Kaioken state", ExtractedActionResolverMutatesKaiokenState),
    ("extracted action resolver stages Galick Gun from low-byte HP", ExtractedActionResolverStagesGalickGunFromLowByteHp),
    ("extracted action resolver handles stateful fallback branches", ExtractedActionResolverHandlesStatefulFallbackBranches),
    ("extracted action resolver preserves spirit bomb charge rules", ExtractedActionResolverPreservesSpiritBombChargeRules),
    ("extracted action resolver covers every dispatch card id", ExtractedActionResolverCoversEveryDispatchCardId),
    ("damage formula normalizes card value 8 and applies attack-scale modifier", DamageFormulaNormalizesAndScales),
    ("battle mode flags resolve attack source overrides", BattleModeFlagsResolveAttackSourceOverrides),
    ("battle turn runner uses battle mode formula sources", BattleTurnRunnerUsesBattleModeFormulaSources),
    ("damage formula entry shift changes denominator", DamageFormulaEntryShiftChangesDenominator),
    ("damage rank thresholds match positive damage path", DamageRankThresholds),
    ("action property flags adjust result state", ActionPropertyFlagsAdjustResultState),
    ("favorite card effective BP bonus follows extracted rule", FavoriteCardEffectiveBpBonus),
    ("card setup generator follows extracted profile and mode policy", CardSetupGeneratorFollowsExtractedPolicy),
    ("compact card tuple generator follows documented RNG", CompactCardTupleGeneratorFollowsDocumentedRng),
    ("compact card compaction follows refill mode latch", CompactCardCompactionFollowsRefillModeLatch),
    ("compact card refill message gates follow lifecycle", CompactCardRefillMessageGatesFollowLifecycle),
    ("compact card record copy follows documented fields", CompactCardRecordCopyFollowsDocumentedFields),
    ("compact card chooser follows documented priority chain", CompactCardChooserFollowsDocumentedPriorityChain),
    ("post-damage controller gates HP subtraction and handles KO", PostDamageControllerGatesAndKo),
    ("post-damage controller honors side-skip and one-HP exception", PostDamageControllerSpecialCases),
    ("battle result state exposes damage bytes", BattleResultStateExposesDamageBytes),
    ("effect result branch selector maps result-state branches", EffectResultBranchSelectorMapsResultStateBranches),
    ("effect command decoder validates coverage range and control widths", EffectCommandDecoderValidatesCoverageRangeAndControlWidths),
    ("effect VM actor movement scales vectors and carries subpixel state", EffectVmActorMovementScalesVectorsAndCarriesSubpixelState),
    ("effect VM movement executor runs timed vector commands", EffectVmMovementExecutorRunsTimedVectorCommands),
    ("effect VM movement executor runs Y-settle commands", EffectVmMovementExecutorRunsYSettleCommands),
    ("effect VM movement executor runs shared vector commands", EffectVmMovementExecutorRunsSharedVectorCommands),
    ("effect VM movement executor runs operand-selected vector commands", EffectVmMovementExecutorRunsOperandSelectedVectorCommands),
    ("effect VM movement executor runs guarded and clamped movement commands", EffectVmMovementExecutorRunsGuardedAndClampedMovementCommands),
    ("effect VM movement executor runs extended vector aliases", EffectVmMovementExecutorRunsExtendedVectorAliases),
    ("effect VM movement executor runs wobble waits", EffectVmMovementExecutorRunsWobbleWaits),
    ("effect VM impact executor runs shared object commands", EffectVmImpactExecutorRunsSharedObjectCommands),
    ("effect VM impact executor runs clear and backup commands", EffectVmImpactExecutorRunsClearAndBackupCommands),
    ("effect VM impact executor publishes auxiliary request command", EffectVmImpactExecutorPublishesAuxiliaryRequestCommand),
    ("effect VM impact executor routes strong result command", EffectVmImpactExecutorRoutesStrongResultCommand),
    ("effect VM impact executor seeds display timers", EffectVmImpactExecutorSeedsDisplayTimers),
    ("effect VM impact executor spawns hit marker command", EffectVmImpactExecutorSpawnsHitMarkerCommand),
    ("effect VM impact executor publishes marker profile command", EffectVmImpactExecutorPublishesMarkerProfileCommand),
    ("effect VM impact executor runs sound/effect latch command", EffectVmImpactExecutorRunsSoundEffectLatchCommand),
    ("effect VM impact executor records and displays impact tiers", EffectVmImpactExecutorRecordsAndDisplaysImpactTiers),
    ("effect VM impact executor gates and derives impact tier starts", EffectVmImpactExecutorGatesAndDerivesImpactTierStarts),
    ("effect VM impact executor runs immediate staged display commands", EffectVmImpactExecutorRunsImmediateStagedDisplayCommands),
    ("effect VM impact executor runs staged display gate commands", EffectVmImpactExecutorRunsStagedDisplayGateCommands),
    ("effect VM impact executor runs staged display sync slide command", EffectVmImpactExecutorRunsStagedDisplaySyncSlideCommand),
    ("effect VM impact executor initializes primary staged display lanes", EffectVmImpactExecutorInitializesPrimaryStagedDisplayLanes),
    ("effect VM impact executor runs movement-coupled staged display commands", EffectVmImpactExecutorRunsMovementCoupledStagedDisplayCommands),
    ("effect VM battle-slot executor stages display records", EffectVmBattleSlotExecutorStagesDisplayRecords),
    ("effect VM battle-slot executor runs copy and body switch commands", EffectVmBattleSlotExecutorRunsCopyAndBodySwitchCommands),
    ("Body Switch returns before the next drawing command and retains saved timing", EffectVmBodySwitchDrawingBoundary),
    ("Body Change retains Goku appearance only before the staged exchange", BodySwitchAppearanceChecks.Run),
    ("effect VM impact executor runs staged pulse command", EffectVmImpactExecutorRunsStagedPulseCommand),
    ("effect VM scheduler executes same-tick traces and waits", EffectVmSchedulerExecutesSameTickTracesAndWaits),
    ("effect VM original pose/action timing and bank-relative jumps", EffectVmPresentationTests.Run),
    ("effect VM original position and camera command behavior", EffectVmPositionCameraTests.Run),
    ("profile-forced projectile lane retains side bank and root setup", () => { _ = ImpactProfileLaneChecks.Run(); }),
    ("effect VM shared byte state and graphics transfer aliases", EffectVmSharedStateTests.Run),
    ("effect VM scheduler routes branches returns and battle-slot commands", EffectVmSchedulerRoutesBranchesReturnsAndBattleSlotCommands),
    ("effect VM scheduler resolves pointer tables and special streams", EffectVmSchedulerResolvesPointerTablesAndSpecialStreams),
    ("effect VM control executor runs sync and branch cursor rules", EffectVmControlExecutorRunsSyncAndBranchCursorRules),
    ("effect VM control executor runs wait cursor rules", EffectVmControlExecutorRunsWaitCursorRules),
    ("active effect context maps documented id roles", ActiveEffectContextMapsDocumentedIdRoles),
    ("local selector state wraps and clears documented presentation bytes", LocalSelectorStateWrapsAndClearsDocumentedPresentationBytes),
    ("deferred transfer flag gates standard descriptor emission", DeferredTransferFlagGatesStandardDescriptorEmission),
    ("asset selector request decodes slots and emits transfer descriptors", AssetSelectorRequestDecodesSlotsAndEmitsTransferDescriptors),
    ("post-damage controller consumes battle result state bytes", PostDamageControllerConsumesBattleResultStateBytes),
    ("damage side-skip decodes raw $1700 mask bits", DamageSideSkipDecodesRaw1700MaskBits),
    ("post-damage controller applies raw side-skip exchange slots", PostDamageControllerAppliesRawSideSkipExchangeSlots),
    ("KO side markers follow slot and refresh rules", KoSideMarkersFollowSlotAndRefreshRules),
    ("defeated party queue maps and consumes actor bits", DefeatedPartyQueueMapsAndConsumesActorBits),
    ("defeated party scenario transition gate follows documented rules", DefeatedPartyScenarioTransitionGateFollowsDocumentedRules),
    ("post-damage controller publishes KO state to battle state", PostDamageControllerPublishesKoStateToBattleState),
    ("battle turn runner selects action and applies damage", BattleTurnRunnerSelectsActionAndAppliesDamage),
    ("battle turn runner emits event trace", BattleTurnRunnerEmitsEventTrace),
    ("battle turn runner can apply action property flags", BattleTurnRunnerCanApplyActionPropertyFlags),
    ("battle turn runner emits status skip event", BattleTurnRunnerEmitsStatusSkipEvent),
    ("battle turn runner covers representative selector damage routes", BattleTurnRunnerCoversRepresentativeSelectorDamageRoutes),
    ("content pack loader validates ids and round trips", ContentPackLoaderRoundTrips),
    ("content pack loader rejects dangling references", ContentPackLoaderRejectsDanglingReferences),
    ("content pack loader rejects invalid id syntax", ContentPackLoaderRejectsInvalidIdSyntax),
    ("content pack loader rejects invalid enum values", ContentPackLoaderRejectsInvalidEnumValues),
    ("content pack loader rejects invalid operation ranges", ContentPackLoaderRejectsInvalidOperationRanges),
    ("content pack loader validates asset metadata", ContentPackLoaderValidatesAssetMetadata),
    ("content pack loader rejects dangling map references", ContentPackLoaderRejectsDanglingMapReferences),
    ("content pack loader validates encounter rewards", ContentPackLoaderValidatesEncounterRewards),
    ("content pack loader validates metadata dependencies", ContentPackLoaderValidatesMetadataDependencies),
    ("content pack loader validates campaign systems", ContentPackLoaderValidatesCampaignSystems),
    ("content pack dependency checker matches exact and wildcard versions", ContentPackDependencyCheckerMatchesVersions),
    ("content pack linter accepts example pack", ContentPackLinterAcceptsExamplePack),
    ("content pack linter reports authoring warnings", ContentPackLinterReportsAuthoringWarnings),
    ("content pack linter reports unreachable map progression", ContentPackLinterReportsUnreachableMapProgression),
    ("content pack readiness checker accepts ready pack", ContentPackReadinessCheckerAcceptsReadyPack),
    ("content pack readiness checker reports round limit", ContentPackReadinessCheckerReportsRoundLimit),
    ("content pack templates create lint-clean packs", ContentPackTemplatesCreateLintCleanPacks),
    ("content pack template readme lists assets and commands", ContentPackTemplateReadmeListsAssetsAndCommands),
    ("content pack bundle reader validates complete bundle", ContentPackBundleReaderValidatesCompleteBundle),
    ("content pack bundle reader reports missing entries", ContentPackBundleReaderReportsMissingEntries),
    ("content pack bundle installer extracts complete bundle", ContentPackBundleInstallerExtractsCompleteBundle),
    ("content pack bundle installer rejects missing assets by default", ContentPackBundleInstallerRejectsMissingAssetsByDefault),
    ("content pack bundle installer installs with skipped assets", ContentPackBundleInstallerInstallsWithSkippedAssets),
    ("content pack bundle reader reports document entries", ContentPackBundleReaderReportsDocumentEntries),
    ("content pack bundle installer checks required dependencies", ContentPackBundleInstallerChecksRequiredDependencies),
    ("content pack bundle installer rejects unsafe entries", ContentPackBundleInstallerRejectsUnsafeEntries),
    ("content pack install scanner rejects manifest-only installed pack with asset checks", ContentPackInstallScannerRejectsManifestOnlyInstalledPackWithAssets),
    ("content pack install scanner discovers manifest-only installed pack with skipped assets", ContentPackInstallScannerDiscoversManifestOnlyInstalledPackWithoutAssets),
    ("content pack install scanner discovers installed packs", ContentPackInstallScannerDiscoversInstalledPacks),
    ("installed content pack creates runtime and asset resolver", InstalledContentPackCreatesRuntimeAndAssetResolver),
    ("content pack install scanner reports broken installs", ContentPackInstallScannerReportsBrokenInstalls),
    ("content pack install scanner reports missing dependencies", ContentPackInstallScannerReportsMissingDependencies),
    ("content pack runtime builder creates action catalog", ContentPackRuntimeBuilderCreatesActionCatalog),
    ("content pack catalog builder creates launcher summary", ContentPackCatalogBuilderCreatesLauncherSummary),
    ("content pack runtime catalog resolves encounters", ContentPackRuntimeCatalogResolvesEncounters),
    ("content pack runtime catalog resolves maps", ContentPackRuntimeCatalogResolvesMaps),
    ("content encounter reward resolver exposes rewards", ContentEncounterRewardResolverExposesRewards),
    ("content progression state applies encounter rewards once", ContentProgressionStateAppliesEncounterRewardsOnce),
    ("content progression state grants per-character experience", ContentProgressionStateGrantsPerCharacterExperience),
    ("content character progression resolves level snapshot", ContentCharacterProgressionResolvesLevelSnapshot),
    ("content inventory and shop service buys and sells", ContentInventoryAndShopServiceBuysAndSells),
    ("content level curves and encounter tables resolve", ContentLevelCurvesAndEncounterTablesResolve),
    ("original ROM extractor decodes mechanics tables", OriginalRomExtractorDecodesMechanicsTables),
    ("content campaign session executes authored flow", ContentCampaignSessionExecutesAuthoredFlow),
    ("content story session executes authored script", ContentStorySessionExecutesAuthoredScript),
    ("content story session branches and jumps on flags", ContentStorySessionBranchesAndJumpsOnFlags),
    ("content pack loader rejects malformed story scripts", ContentPackLoaderRejectsMalformedStoryScripts),
    ("content game save store round trips progression and map state", ContentGameSaveStoreRoundTripsProgressionAndMapState),
    ("content game save store round trips battle state", ContentGameSaveStoreRoundTripsBattleState),
    ("content game save store round trips inventory state", ContentGameSaveStoreRoundTripsInventoryState),
    ("content game save store reports validation issues", ContentGameSaveStoreReportsValidationIssues),
    ("content game session runs map battle and saves", ContentGameSessionRunsMapBattleAndSaves),
    ("content game session exposes menu action flow", ContentGameSessionExposesMenuActionFlow),
    ("content game session runs requested battle round", ContentGameSessionRunsRequestedBattleRound),
    ("content game session builds render commands", ContentGameSessionBuildsRenderCommands),
    ("content game session builds round render commands", ContentGameSessionBuildsRoundRenderCommands),
    ("content game session builds loop render commands", ContentGameSessionBuildsLoopRenderCommands),
    ("content game session resolves map presentation assets", ContentGameSessionResolvesMapPresentationAssets),
    ("content game session loads installed pack assets", ContentGameSessionLoadsInstalledPackAssets),
    ("content game session loads installed pack assets without asset checks", ContentGameSessionLoadsInstalledPackAssetsAssetFree),
    ("content game session loads install-root save file without asset checks", ContentGameSessionLoadsInstallRootSaveFileAssetFree),
    ("content game session round trips active battle", ContentGameSessionRoundTripsActiveBattle),
    ("content map session can apply rewards to progression state", ContentMapSessionAppliesRewardsToProgressionState),
    ("content map session moves and starts encounter", ContentMapSessionMovesAndStartsEncounter),
    ("content map session applies route flags", ContentMapSessionAppliesRouteFlags),
    ("content map session restores save state", ContentMapSessionRestoresSaveState),
    ("content map session completes encounter and unlocks route", ContentMapSessionCompletesEncounterAndUnlocksRoute),
    ("content pack runtime catalog resolves assets", ContentPackRuntimeCatalogResolvesAssets),
    ("content asset auditor reports missing and present files", ContentAssetAuditorReportsMissingAndPresentFiles),
    ("content asset resolver maps presentation events", ContentAssetResolverMapsPresentationEvents),
    ("content render command builder maps action events", ContentRenderCommandBuilderMapsActionEvents),
    ("content render command player sends commands in order", ContentRenderCommandPlayerSendsCommandsInOrder),
    ("content battle factory creates state from pack characters", ContentBattleFactoryCreatesStateFromPackCharacters),
    ("content effect executor applies authored action operations", ContentEffectExecutorAppliesAuthoredActionOperations),
    ("content effect executor applies status flags and stats", ContentEffectExecutorAppliesStatusFlagsAndStats),
    ("content effect executor preserves original status counter lifecycle", ContentEffectExecutorPreservesOriginalStatusCounterLifecycle),
    ("content effect executor sets control bits on all records", ContentEffectExecutorSetsControlBitsOnAllRecords),
    ("content effect executor applies half plus quarter stat transform", ContentEffectExecutorAppliesHalfPlusQuarterStatTransform),
    ("content effect executor applies original status counter helper", ContentEffectExecutorAppliesOriginalStatusCounterHelper),
    ("content effect executor applies shared original status precheck", ContentEffectExecutorAppliesSharedOriginalStatusPrecheck),
    ("content effect executor transfers original hp quarter", ContentEffectExecutorTransfersOriginalHpQuarter),
    ("content effect executor knocks out with standard cleanup", ContentEffectExecutorKnocksOutWithStandardCleanup),
    ("content effect executor copies queued card and multiplies bp", ContentEffectExecutorCopiesQueuedCardAndMultipliesBattlePower),
    ("content effect executor restores queued card and divides bp", ContentEffectExecutorRestoresQueuedCardAndDividesBattlePower),
    ("content effect executor copies strongest eligible player record", ContentEffectExecutorCopiesStrongestEligiblePlayerRecord),
    ("content effect executor boosts random active opponent defense", ContentEffectExecutorBoostsRandomActiveOpponentDefense),
    ("content effect executor drains ki by original divisor table", ContentEffectExecutorDrainsKiByOriginalDivisorTable),
    ("content effect executor boosts battle power half or quarter once", ContentEffectExecutorBoostsBattlePowerHalfOrQuarterOnce),
    ("content effect executor sets kaioken state", ContentEffectExecutorSetsKaiokenState),
    ("content effect executor runs attack-scale and card-9 state mechanics", ContentEffectExecutorRunsAttackScaleAndCard9StateMechanics),
    ("content effect executor runs support recovery mechanics", ContentEffectExecutorRunsSupportRecoveryMechanics),
    ("content effect executor runs support item script mechanics", ContentEffectExecutorRunsSupportItemScriptMechanics),
    ("content effect executor runs spirit bomb charge mechanics", ContentEffectExecutorRunsSpiritBombChargeMechanics),
    ("content effect executor runs body switch prepass and executor", ContentEffectExecutorRunsBodySwitchPrepassAndExecutor),
    ("content effect executor runs defeated-party scenario transition", ContentEffectExecutorRunsDefeatedPartyScenarioTransition),
    ("content effect executor sets and clears global flag", ContentEffectExecutorSetsAndClearsGlobalFlag),
    ("content effect executor sets global flag when active card matches", ContentEffectExecutorSetsGlobalFlagIfActiveCardEquals),
    ("content effect executor sets global counter when active card matches", ContentEffectExecutorSetsGlobalCounterIfActiveCardEquals),
    ("content effect executor increments global counter", ContentEffectExecutorIncrementsGlobalCounter),
    ("content action executor lists manual choices", ContentActionExecutorListsManualChoices),
    ("content action executor lists manual targets", ContentActionExecutorListsManualTargets),
    ("content action executor defaults self target", ContentActionExecutorDefaultsSelfTarget),
    ("content action executor executes manual choice", ContentActionExecutorExecutesManualChoice),
    ("content action executor selects and executes pack action", ContentActionExecutorSelectsAndExecutesPackAction),
    ("content action executor suppresses unaffordable action", ContentActionExecutorSuppressesUnaffordableAction),
    ("original raw action fixtures execute attack-scale mechanics", OriginalRawActionFixturesExecuteAttackScaleMechanics),
    ("original raw action fixtures execute support/heal mechanics", OriginalRawActionFixturesExecuteSupportHealMechanics),
    ("original raw action fixtures execute status drain power and copy mechanics", OriginalRawActionFixturesExecuteStatusDrainPowerAndCopyMechanics),
    ("original raw action fixtures execute drain resource edge mechanics", OriginalRawActionFixturesExecuteDrainResourceEdgeMechanics),
    ("original raw action fixtures execute follow-up state mechanics", OriginalRawActionFixturesExecuteFollowUpStateMechanics),
    ("original raw action fixtures execute body switch mechanics", OriginalRawActionFixturesExecuteBodySwitchMechanics),
    ("original raw action fixtures execute source ko and bp x10 mechanics", OriginalRawActionFixturesExecuteSourceKoAndBpX10Mechanics),
    ("original raw action fixtures execute transform phase mechanics", OriginalRawActionFixturesExecuteTransformPhaseMechanics),
    ("original raw action fixtures execute split form variant bridges", OriginalRawActionFixturesExecuteSplitFormVariantBridges),
    ("original raw action fixtures execute scripted route bridges", OriginalRawActionFixturesExecuteScriptedRouteBridges),
    ("content battle session starts from encounter definition", ContentBattleSessionStartsFromEncounterDefinition),
    ("content battle session seeds stats from progression level curve", ContentBattleSessionSeedsStatsFromProgressionLevelCurve),
    ("content battle session ai picks actions per behavior rules", ContentBattleSessionAiPicksActionsPerBehaviorRules),
    ("content pack loader rejects character with unknown behavior ref", ContentPackLoaderRejectsCharacterWithUnknownBehaviorRef),
    ("content equipment overlays battle stats from inventory", ContentEquipmentOverlaysBattleStatsFromInventory),
    ("content equipment service rejects wrong-kind item", ContentEquipmentServiceRejectsWrongKindItem),
    ("content inventory equipment round trips through save state", ContentInventoryEquipmentRoundTripsThroughSaveState),
    ("content battle session restores save state", ContentBattleSessionRestoresSaveState),
    ("content battle session lists actor refs", ContentBattleSessionListsActorRefs),
    ("content battle snapshot uses body switch presentation identity", ContentBattleSnapshotUsesBodySwitchPresentationIdentity),
    ("content battle save store validates battle state", ContentBattleSaveStoreValidatesBattleState),
    ("content battle session submits actions and snapshots state", ContentBattleSessionSubmitsActionsAndSnapshotsState),
    ("content battle session reports completion", ContentBattleSessionReportsCompletion),
    ("content battle round runner executes both sides", ContentBattleRoundRunnerExecutesBothSides),
    ("content battle round runner stops after completion", ContentBattleRoundRunnerStopsAfterCompletion),
    ("content battle loop runner completes battle", ContentBattleLoopRunnerCompletesBattle),
    ("content battle loop runner reports round limit", ContentBattleLoopRunnerReportsRoundLimit),
    ("example content pack loads", ExampleContentPackLoads),
    ("advanced example content pack is playable", AdvancedExampleContentPackIsPlayable)
};

var passed = 0;
foreach (var test in tests)
{
    try
    {
        test.Body();
        Console.WriteLine($"PASS {test.Name}");
        passed++;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL {test.Name}");
        Console.Error.WriteLine(ex);
        Environment.ExitCode = 1;
    }
}

if (Environment.ExitCode == 0)
{
    Console.WriteLine($"All {passed} RemakeCore tests passed.");
}

static void PlayerPriorityRanksByTuple()
{
    var records = new[]
    {
        PlayerRecord(cardAttack: 4, cardDefense: 9, priorityValue: 9),
        PlayerRecord(cardAttack: 7, cardDefense: 1, priorityValue: 1),
        PlayerRecord(cardAttack: 7, cardDefense: 3, priorityValue: 1),
        PlayerRecord(cardAttack: 7, cardDefense: 3, priorityValue: 5)
    };

    var selection = TurnPrioritySelector.Select(
        BattleSide.Player,
        records,
        Array.Empty<BattleRecord>(),
        new SequenceRandomSource(0x00));

    AssertEqual(3, selection.RecordIndex);
    AssertTrue(selection.FoundRecord);
}

static void PlayerPrioritySkipsF0()
{
    var records = new[]
    {
        PlayerRecord(cardAttack: 9, control: 0xF0),
        PlayerRecord(cardAttack: 2, control: 0x80)
    };

    var selection = TurnPrioritySelector.Select(
        BattleSide.Player,
        records,
        Array.Empty<BattleRecord>(),
        new SequenceRandomSource(0x40));

    AssertEqual(1, selection.RecordIndex);
    AssertEqual(2, selection.CandidateCount);
}

static void OpponentPrioritySkipsTerminal70()
{
    var records = new[]
    {
        OpponentRecord(cardAttack: 9, control: 0x70),
        OpponentRecord(cardAttack: 2, control: 0x00)
    };

    var selection = TurnPrioritySelector.Select(
        BattleSide.Opponent,
        Array.Empty<BattleRecord>(),
        records,
        new SequenceRandomSource(0x40));

    AssertEqual(1, selection.RecordIndex);
}

static void TieBreakUsesRandomBit6()
{
    var records = new[]
    {
        PlayerRecord(cardAttack: 5, cardDefense: 5, priorityValue: 5),
        PlayerRecord(cardAttack: 5, cardDefense: 5, priorityValue: 5)
    };

    var keepFirst = TurnPrioritySelector.Select(
        BattleSide.Player,
        records,
        Array.Empty<BattleRecord>(),
        new SequenceRandomSource(0x00));
    AssertEqual(0, keepFirst.RecordIndex);
    AssertTrue(keepFirst.UsedRandomTieBreak);

    var replaceWithSecond = TurnPrioritySelector.Select(
        BattleSide.Player,
        records,
        Array.Empty<BattleRecord>(),
        new SequenceRandomSource(0x40));
    AssertEqual(1, replaceWithSecond.RecordIndex);
}

static void SpecialActionPrepassMarksBit08()
{
    var player = PlayerRecord(actionId: 0x12, control: 0x80);
    var opponentSpecialCase = OpponentRecord(actionId: 0x1A, cardId: 0x27, control: 0x80);
    var opponentNoMatch = OpponentRecord(actionId: 0x1A, cardId: 0x26, control: 0x80);

    TurnPrioritySelector.MarkSpecialActionRecords(
        new[] { player },
        new[] { opponentSpecialCase, opponentNoMatch });

    AssertEqual(0x88, player.Control);
    AssertEqual(0x88, opponentSpecialCase.Control);
    AssertEqual(0x80, opponentNoMatch.Control);
}

static void StatusSkipConsumption()
{
    var sticky = PlayerRecord();
    sticky.StatusCounter = 0x80;
    var stickyResult = TurnControl.ConsumeStatusTurn(sticky);
    AssertTrue(stickyResult.SkippedAction);
    AssertEqual(0x55, stickyResult.VisualId!.Value);
    AssertEqual(0x80, sticky.StatusCounter);

    var decremented = PlayerRecord();
    decremented.StatusCounter = 0x82;
    var decrementedResult = TurnControl.ConsumeStatusTurn(decremented);
    AssertTrue(decrementedResult.SkippedAction);
    AssertEqual(0x81, decremented.StatusCounter);
}

static void TurnControlSaturates70()
{
    AssertEqual(0x93, TurnControl.AddSaturating70(0x83, 0x10));
    AssertEqual(0xF3, TurnControl.AddSaturating70(0xB3, 0x70));
    AssertTrue(TurnControl.IsTerminal70(0xF3));
}

static void TurnControlActionSetupAndStagedMarkers()
{
    AssertEqual((byte)0xF3, TurnControl.MarkTerminal70(0x83));
    AssertEqual((byte)0x70, TurnControl.MarkTerminal70(0x00));

    AssertEqual((byte)0xF7, TurnControl.RefreshActionSetupBits(0xF2));
    AssertEqual((byte)0x8F, TurnControl.RefreshActionSetupBits(0x83, TurnControl.OptionalSetupBit));
    AssertEqual((byte)0x77, TurnControl.RefreshActionSetupBits(0x7A, 0xF0));

    AssertTrue(TurnControl.IsHighMarker(0x80));
    AssertTrue(TurnControl.IsHighMarker(0xF0));
    AssertFalse(TurnControl.IsHighMarker(0x70));
    AssertTrue(TurnControl.IsTerminal70(0xF0));

    AssertEqual((byte)0xF0, TurnControl.MarkStagedTransferDestination());
    AssertTrue(TurnControl.IsStagedTransferMarker(0xF0));
    AssertFalse(TurnControl.IsStagedTransferMarker(0xF7));
    AssertEqual((byte)0x00, TurnControl.ClearStagedTransferSource());
}

static void ActionSelectionSkipsInvalidAndUnaffordable()
{
    var record = PlayerRecord(cardId: 0x22);
    record.CurrentKi = 5;
    record.ActionCursor = 1;

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x22,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x10, kiCost: 1, metadata: 0xA1, scale: 0xB1),
                new ActionListEntry(selectorKey: 0xFF, actionId: 0x00, isValid: false),
                new ActionListEntry(selectorKey: 0x02, actionId: 0x11, kiCost: 9, metadata: 0xA2, scale: 0xB2),
                new ActionListEntry(selectorKey: 0x03, actionId: 0x12, kiCost: 5, metadata: 0xA3, scale: 0xB3)
            })
    });

    var result = ActionSelector.SelectAutomaticAction(BattleSide.Player, record, catalog);

    AssertEqual(0x12, result.ActionId);
    AssertEqual(3, result.SelectedIndex);
    AssertEqual(3, result.Trials);
    AssertEqual(0x12, record.ActionId);
    AssertEqual(0, record.ActionCursor);
    AssertEqual(0xA3, record.ActionMetadata);
    AssertEqual(0xB3, record.ActionScale);
}

static void ActionSelectionFallsBackAfterBoundedScan()
{
    var record = OpponentRecord(cardId: 0x33);
    record.CurrentKi = 2;

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x33,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x20, kiCost: 3),
                new ActionListEntry(selectorKey: 0x02, actionId: 0x21, kiCost: 4)
            })
    });

    var result = ActionSelector.SelectAutomaticAction(BattleSide.Opponent, record, catalog);

    AssertTrue(result.UsedFallback);
    AssertEqual(16, result.Trials);
    AssertEqual(0, record.ActionId);
    AssertEqual(0, record.ActionMetadata);
    AssertEqual(0, record.ActionScale);
}

static void ActionSelectionResetAndInvalidation()
{
    var record = PlayerRecord(actionId: 0x12);
    record.ActionCursor = 7;
    record.StatusCounter = 0x82;

    ActionSelector.InvalidateSelectedAction(record);
    AssertEqual(0, record.ActionId);
    AssertEqual(7, record.ActionCursor);
    AssertEqual(0x82, record.StatusCounter);

    record.ActionId = 0x12;
    ActionSelector.ResetActionState(record);
    AssertEqual(0, record.ActionId);
    AssertEqual(0, record.ActionCursor);
    AssertEqual(0, record.StatusCounter);

    var selectorState = new ActionResolverState
    {
        PowerUpOnceMask = 0x81,
        GalickGunOnceMask = 0x42,
        StagedGalickGunMask = 0xF0,
        KaiokenState = 0x80,
        SpiritBombState = 0xC0
    };

    selectorState.ClearVolatilePowerState();
    AssertEqual((byte)0x81, selectorState.PowerUpOnceMask);
    AssertEqual((byte)0x42, selectorState.GalickGunOnceMask);
    AssertEqual((byte)0xF0, selectorState.StagedGalickGunMask);
    AssertEqual((byte)0x00, selectorState.KaiokenState);
    AssertEqual((byte)0x00, selectorState.SpiritBombState);

    selectorState.KaiokenState = 0x80;
    selectorState.SpiritBombState = 0xC0;
    selectorState.ResetBattleScopedState();
    AssertEqual((byte)0x00, selectorState.PowerUpOnceMask);
    AssertEqual((byte)0x00, selectorState.GalickGunOnceMask);
    AssertEqual((byte)0xF0, selectorState.StagedGalickGunMask);
    AssertEqual((byte)0x00, selectorState.KaiokenState);
    AssertEqual((byte)0x00, selectorState.SpiritBombState);
}

static void ActionListDisplayIteratorSkipsSentinelsAndKeepsLocalCount()
{
    var list = new ActionOptionList(
        cardId: 0x42,
        new[]
        {
            new ActionListEntry(selectorKey: 0x01, actionId: 0x10),
            new ActionListEntry(selectorKey: 0xFF, actionId: 0x00, isValid: false),
            new ActionListEntry(selectorKey: 0x02, actionId: 0x11),
            new ActionListEntry(selectorKey: 0xFF, actionId: 0x12)
        });

    var result = ActionListDisplayIterator.Collect(list, outputBase: 0x200);

    AssertEqual(2, result.ValidOptionCount);
    AssertEqual(2, result.Entries.Count);
    AssertEqual(0, result.Entries[0].EntryIndex);
    AssertEqual(2, result.Entries[0].SourceOffset);
    AssertEqual(0x200, result.Entries[0].OutputOffset);
    AssertEqual(2, result.Entries[1].EntryIndex);
    AssertEqual(4, result.Entries[1].SourceOffset);
    AssertEqual(0x280, result.Entries[1].OutputOffset);

    var empty = ActionListDisplayIterator.Collect(
        new ActionOptionList(
            cardId: 0x43,
            new[]
            {
                new ActionListEntry(selectorKey: 0xFF, actionId: 0x00, isValid: false),
                new ActionListEntry(selectorKey: 0xFF, actionId: 0x12)
            }));
    AssertEqual(0, empty.ValidOptionCount);
    AssertEqual(0, empty.Entries.Count);

    var rerun = ActionListDisplayIterator.Collect(list, outputBase: 0x100);
    AssertEqual(0x100, rerun.Entries[0].OutputOffset);
}

static void ActionRefreshGateActivatesAndRefreshesPlayerSkillAction()
{
    AssertEqual((byte)0x00, ActionRefreshGate.Clear());
    AssertTrue(ActionRefreshGate.IsSignedActive(0x80));
    AssertFalse(ActionRefreshGate.IsSignedActive(0x7F));
    AssertTrue(ActionRefreshGate.IsNonZero(0x80));
    AssertFalse(ActionRefreshGate.IsNonZero(0x00));

    var activated = ActionRefreshGate.EvaluateResumePath(dp47: 0x80, localSelector: 0x02);
    AssertTrue(activated.Activated);
    AssertEqual((byte)0x80, activated.GateValue);
    AssertEqual((byte)0x00, activated.LocalSelector);
    AssertTrue(activated.QueuedMessageId is null);

    var missingSelector = ActionRefreshGate.EvaluateResumePath(dp47: 0x80, localSelector: 0x00);
    AssertFalse(missingSelector.Activated);
    AssertEqual((byte)0x00, missingSelector.GateValue);
    AssertEqual((byte)0x17, missingSelector.QueuedMessageId!.Value);

    var inactivePath = ActionRefreshGate.EvaluateResumePath(dp47: 0x7F, localSelector: 0x02);
    AssertFalse(inactivePath.Activated);
    AssertEqual((byte)0x00, inactivePath.GateValue);
    AssertEqual((byte)0x02, inactivePath.LocalSelector);

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            cardId: 0x42,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 4, metadata: 0xA1, scale: 0xB1)
            })
    });

    var notGated = PlayerRecord(cardId: 0x42);
    notGated.Mode = ActionRefreshGate.RequiredPlayerSkillMode;
    notGated.CurrentKi = 10;
    notGated.ActionId = 0x20;
    var skipped = ActionRefreshGate.TryRefreshPlayerSkillAction(0x00, notGated, catalog);
    AssertFalse(skipped.Refreshed);
    AssertTrue(skipped.Selection is null);
    AssertEqual((byte)0x20, notGated.ActionId);

    var wrongMode = PlayerRecord(cardId: 0x42);
    wrongMode.Mode = 4;
    wrongMode.CurrentKi = 10;
    var skippedMode = ActionRefreshGate.TryRefreshPlayerSkillAction(0x80, wrongMode, catalog);
    AssertFalse(skippedMode.Refreshed);
    AssertTrue(skippedMode.Selection is null);
    AssertEqual((byte)0x00, wrongMode.ActionId);

    var refreshed = PlayerRecord(cardId: 0x42);
    refreshed.Mode = ActionRefreshGate.RequiredPlayerSkillMode;
    refreshed.CurrentKi = 10;
    var refresh = ActionRefreshGate.TryRefreshPlayerSkillAction(0x80, refreshed, catalog);

    AssertTrue(refresh.Refreshed);
    AssertTrue(refresh.Selection is not null);
    AssertEqual((byte)0x12, refreshed.ActionId);
    AssertEqual((byte)0xA1, refreshed.ActionMetadata);
    AssertEqual((byte)0xB1, refreshed.ActionScale);
    AssertEqual((byte)0x12, refresh.Selection!.ActionId);
}

static void BpRatioOverrideSelectorFollowsOrdinaryNonzeroGate()
{
    var active = PlayerRecord();
    active.EffectiveBattlePower = 2000;
    var opposing = OpponentRecord();
    opposing.EffectiveBattlePower = 1000;

    AssertTrue(BpRatioOverrideSelector.CanSelectOrdinaryNonzero(active, opposing, rngByte: 0x00));
    AssertTrue(BpRatioOverrideSelector.CanSelectOrdinaryNonzero(active, opposing, rngByte: 0x04));
    AssertFalse(BpRatioOverrideSelector.CanSelectOrdinaryNonzero(active, opposing, rngByte: 0x01));

    active.EffectiveBattlePower = 1999;
    AssertFalse(BpRatioOverrideSelector.CanSelectOrdinaryNonzero(active, opposing, rngByte: 0x00));

    active.EffectiveBattlePower = 2000;
    opposing.EffectiveBattlePower = 0;
    AssertFalse(BpRatioOverrideSelector.CanSelectOrdinaryNonzero(active, opposing, rngByte: 0x00));

    opposing.EffectiveBattlePower = 1000;
    AssertEqual((byte)0x13, BpRatioOverrideSelector.TrySelectOrdinaryNonzero(active, opposing, new SequenceRandomSource(0x00), sideState17D2: 1)!.Value);
    AssertEqual((byte)0x14, BpRatioOverrideSelector.TrySelectOrdinaryNonzero(active, opposing, new SequenceRandomSource(0x00), sideState17D2: 0)!.Value);
    AssertTrue(BpRatioOverrideSelector.TrySelectOrdinaryNonzero(active, opposing, new SequenceRandomSource(0x03), sideState17D2: 1) is null);
}

static void NormalPhysicalEffectSelectorFollowsDocumentedTable()
{
    AssertEqual((byte)0x0C, NormalPhysicalEffectSelector.SelectTableEffect(0, 0, 0, 0, 0));
    AssertEqual((byte)0x06, NormalPhysicalEffectSelector.SelectTableEffect(1, 8, 0, 0, 0));
    AssertEqual(
        (byte)0x07,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 1,
            cardAttackValue: 0,
            rng2F: 0x00,
            state01E7: 0,
            sideState17D2: 0));

    AssertEqual(
        (byte)0x03,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 1,
            cardAttackValue: 0,
            rng2F: 0x00,
            state01E7: 0,
            sideState17D2: 1));

    AssertEqual(
        (byte)0x0C,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 99,
            cardAttackValue: 7,
            rng2F: 0x00,
            state01E7: 0,
            sideState17D2: 0));

    AssertEqual(
        (byte)0x0B,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 31,
            cardAttackValue: 0,
            rng2F: 0x00,
            state01E7: 0x04,
            sideState17D2: 0));

    AssertEqual(
        (byte)0x04,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0x00,
            state01E7: 0x80,
            sideState17D2: 0));

    AssertEqual(
        (byte)0x07,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0x00,
            state01E7: 0x82,
            sideState17D2: 0));

    AssertEqual(
        (byte)0x00,
        NormalPhysicalEffectSelector.SelectTableEffect(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0x03,
            state01E7: 0x82,
            sideState17D2: 0));
}

static void NormalPhysicalEffectSelectorHandlesDirectAndNegativeRoutes()
{
    var negative = NormalPhysicalEffectSelector.Select(
        level: 40,
        cardAttackValue: 7,
        rng2F: 0x02,
        state01D6: 0x80,
        battleModeFlags14C2: 1,
        state17EA: 3,
        isCharacter53: true);

    AssertEqual((byte)0x7B, negative.EffectId);
    AssertEqual(NormalPhysicalEffectSelectionKind.NegativeSpecial, negative.Kind);
    AssertTrue(negative.ForcesBattlePhase2);

    AssertEqual(
        (byte)0x70,
        NormalPhysicalEffectSelector.SelectNegativeSpecialEffect(
            battleModeFlags14C2: 0,
            rng2F: 0x00,
            state17EA: 7));

    AssertEqual(
        (byte)0x76,
        NormalPhysicalEffectSelector.SelectNegativeSpecialEffect(
            battleModeFlags14C2: 0,
            rng2F: 0x02,
            state17EA: 6));

    AssertEqual(
        (byte)0x79,
        NormalPhysicalEffectSelector.SelectNegativeSpecialEffect(
            battleModeFlags14C2: 1,
            rng2F: 0x00,
            state17EA: 3));

    var character = NormalPhysicalEffectSelector.Select(
        level: 1,
        cardAttackValue: 1,
        rng2F: 0,
        isCharacter53: true);

    AssertEqual((byte)0x6B, character.EffectId);
    AssertEqual(NormalPhysicalEffectSelectionKind.Character53, character.Kind);

    var bpX10 = NormalPhysicalEffectSelector.Select(
        level: 1,
        cardAttackValue: 1,
        rng2F: 0,
        isBpX10Phase: true);

    AssertEqual((byte)0x5A, bpX10.EffectId);
    AssertEqual(NormalPhysicalEffectSelectionKind.BpX10Phase, bpX10.Kind);

    AssertEqual(
        (byte)0x6D,
        NormalPhysicalEffectSelector.Select(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0,
            activeCardHighFlag: true).EffectId);

    AssertEqual(
        (byte)0x6E,
        NormalPhysicalEffectSelector.Select(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0,
            opposingCardHighFlag: true).EffectId);

    AssertEqual(
        (byte)0x6F,
        NormalPhysicalEffectSelector.Select(
            level: 1,
            cardAttackValue: 1,
            rng2F: 0,
            activeCardHighFlag: true,
            opposingCardHighFlag: true).EffectId);
}

static void NormalPhysicalEffectProfilesClassifyPresentationOnlyStreams()
{
    AssertEqual(16, NormalPhysicalEffectSelector.LowPhysicalProfiles.Count);
    AssertEqual(256, NormalPhysicalEffectSelector.LowPhysicalProfiles.Sum(profile => profile.SelectorWeight));

    var effect00 = NormalPhysicalEffectSelector.GetLowPhysicalProfile(0x00);
    AssertEqual("physical-family-00", effect00.StreamFamily);
    AssertEqual((byte)0x04, effect00.SharedWithEffectId!.Value);
    AssertTrue(effect00.IsPresentationOnly);

    var effect04 = NormalPhysicalEffectSelector.GetLowPhysicalProfile(0x04);
    AssertEqual("physical-family-00", effect04.StreamFamily);
    AssertEqual(PhysicalStrongResultGroup.A, effect04.StrongResultGroup);

    var effect03 = NormalPhysicalEffectSelector.GetLowPhysicalProfile(0x03);
    AssertEqual(PhysicalStrongResultGroup.B, effect03.StrongResultGroup);

    AssertTrue(NormalPhysicalEffectSelector.GetLowPhysicalProfile(0x05).NegativeRetryFilterTarget);
    AssertTrue(NormalPhysicalEffectSelector.GetLowPhysicalProfile(0x08).NegativeRetryFilterTarget);
    AssertFalse(NormalPhysicalEffectSelector.TryGetLowPhysicalProfile(0x10, out _));

    AssertEqual(12, NormalPhysicalEffectSelector.NegativeSpecialProfiles.Count);
    foreach (var profile in NormalPhysicalEffectSelector.NegativeSpecialProfiles)
    {
        AssertTrue(profile.ActiveOpposingStreamsMirrored);
        AssertFalse(profile.HasObjectCommands);
        AssertFalse(profile.HasImpactCommands);
        AssertTrue(profile.IsPresentationOnly);
    }

    var effect72 = NormalPhysicalEffectSelector.GetNegativeSpecialProfile(0x72);
    AssertEqual("negative-physical-family-01", effect72.StreamFamily);
    AssertEqual((byte)0x72, effect72.PairBaseEffectId);
    AssertTrue(effect72.HasFixedAnchor);

    var effect79 = NormalPhysicalEffectSelector.GetNegativeSpecialProfile(0x79);
    AssertEqual("negative-physical-family-04", effect79.StreamFamily);
    AssertEqual((byte)0x78, effect79.PairBaseEffectId);
    AssertTrue(effect79.HasFixedAnchor);

    AssertFalse(NormalPhysicalEffectSelector.TryGetNegativeSpecialProfile(0x6F, out _));
}

static void ActionResolverStateContextSaveRestoresObservedBytes()
{
    var selectorState = new ActionResolverState
    {
        PowerUpOnceMask = 0x81,
        GalickGunOnceMask = 0x42,
        StagedGalickGunMask = 0xF0,
        KaiokenState = 0x80,
        SpiritBombState = 0xC0
    };

    var savedContext = selectorState.SaveContextState();
    selectorState.PowerUpOnceMask = 0x01;
    selectorState.GalickGunOnceMask = 0x02;
    selectorState.StagedGalickGunMask = 0x20;
    selectorState.KaiokenState = 0;
    selectorState.SpiritBombState = 0;

    selectorState.RestoreContextState(savedContext);

    AssertEqual((byte)0x81, selectorState.PowerUpOnceMask);
    AssertEqual((byte)0x02, selectorState.GalickGunOnceMask);
    AssertEqual((byte)0x20, selectorState.StagedGalickGunMask);
    AssertEqual((byte)0x80, selectorState.KaiokenState);
    AssertEqual((byte)0xC0, selectorState.SpiritBombState);
}

static void BattleRecordLifecycleResetsLongRecordTransientState()
{
    var player = PlayerRecord(actionId: 0x2A, cardId: 0x3A);
    player.SlotFlags = 0xFF;
    player.ActionCursor = 0x13;
    player.StatusCounter = 0x85;

    BattleRecordLifecycle.ResetPlayerLongRecord(player);
    AssertEqual((byte)0xC7, player.SlotFlags);
    AssertEqual((byte)0x39, player.CardId);
    AssertEqual(0, player.ActionId);
    AssertEqual(0, player.ActionCursor);
    AssertEqual(0, player.StatusCounter);

    var cleanup = PlayerRecord(cardId: 0x4A);
    cleanup.SlotFlags = 0xFF;
    BattleRecordLifecycle.ResetPlayerLongRecord(cleanup);
    AssertEqual(0, cleanup.SlotFlags);

    var opponent = OpponentRecord(actionId: 0x12, cardId: 0x3A);
    opponent.SlotFlags = 0x78;
    opponent.ActionCursor = 0x44;
    opponent.StatusCounter = 0x83;

    BattleRecordLifecycle.ResetOpponentLongRecord(opponent);
    AssertEqual((byte)0x78, opponent.SlotFlags);
    AssertEqual((byte)0x3A, opponent.CardId);
    AssertEqual(0, opponent.ActionId);
    AssertEqual(0, opponent.ActionCursor);
    AssertEqual(0, opponent.StatusCounter);
}

static void BattleRecordLifecycleSyncPreservesLongRecordActionId()
{
    var longRecord = PlayerRecord(actionId: 0x2A, cardId: 0x11);
    longRecord.StatusCounter = 0x83;
    longRecord.CurrentHp = 123;
    longRecord.Statuses["old.status"] = 1;
    longRecord.Flags.Add("old.flag");

    var exchangeSlot = new BattleRecord();
    BattleRecordLifecycle.CopyIn(longRecord, exchangeSlot);
    AssertEqual((byte)0x2A, exchangeSlot.ActionId);
    AssertEqual((byte)0x83, exchangeSlot.StatusCounter);
    AssertEqual((byte)0x11, exchangeSlot.CardId);

    exchangeSlot.SlotFlags = 0x40;
    exchangeSlot.CardId = 0x21;
    exchangeSlot.QueuedCardId = 0x34;
    exchangeSlot.CurrentHp = 77;
    exchangeSlot.ActionId = 0;
    exchangeSlot.ActionCursor = 0x03;
    exchangeSlot.StatusCounter = 0x81;
    exchangeSlot.Statuses.Clear();
    exchangeSlot.Statuses["original.status.freeze"] = 2;
    exchangeSlot.Flags.Clear();
    exchangeSlot.Flags.Add("exchange.flag");

    BattleRecordLifecycle.CopyBackPreservingActionId(exchangeSlot, longRecord);
    AssertEqual((byte)0x2A, longRecord.ActionId);
    AssertEqual((byte)0x03, longRecord.ActionCursor);
    AssertEqual((byte)0x81, longRecord.StatusCounter);
    AssertEqual((byte)0x21, longRecord.CardId);
    AssertEqual((byte)0x34, longRecord.QueuedCardId);
    AssertEqual(77, longRecord.CurrentHp);
    AssertTrue(longRecord.Statuses.ContainsKey("original.status.freeze"));
    AssertFalse(longRecord.Statuses.ContainsKey("old.status"));
    AssertTrue(longRecord.Flags.Contains("exchange.flag"));
    AssertFalse(longRecord.Flags.Contains("old.flag"));
}

static void BattleRecordFlagsApplyDocumentedBitLifecycle()
{
    AssertTrue(BattleRecordFlags.HasPresent(0x40));
    AssertFalse(BattleRecordFlags.HasPresent(0x80));
    AssertTrue(BattleRecordFlags.HasHighMarker(0x80));
    AssertFalse(BattleRecordFlags.HasPlayerPriorityPresence(0x40));
    AssertTrue(BattleRecordFlags.HasPlayerPriorityPresence(0xC0));

    AssertEqual((byte)0xC7, BattleRecordFlags.ClearResetTransientBits(0xFF));
    AssertEqual((byte)0xEF, BattleRecordFlags.ClearActionSetupTransientBit(0xFF));
    AssertEqual((byte)0xC0, BattleRecordFlags.KeepHighFlagsOnly(0xFF));
    AssertEqual((byte)0xC2, BattleRecordFlags.MarkStagedPresent(0x02));
    AssertEqual((byte)0xBF, BattleRecordFlags.ClearPresent(0xFF));

    var removed = PlayerRecord();
    removed.SlotFlags = 0xFF;
    removed.CurrentHp = 123;

    BattleRecordFlags.RemoveRecord(removed);
    AssertEqual((byte)0xBF, removed.SlotFlags);
    AssertEqual(0, removed.CurrentHp);

    var living = PlayerRecord();
    living.SlotFlags = 0x40;
    living.CurrentHp = 1;
    AssertTrue(BattleRecordFlags.IsLivingPresent(living));

    living.CurrentHp = 0;
    AssertFalse(BattleRecordFlags.IsLivingPresent(living));
}

static void BattleRecordFlagsSelectEligibleCopySource()
{
    var inactiveHighHp = PlayerRecord(cardId: 0x01);
    inactiveHighHp.SlotFlags = 0;
    inactiveHighHp.CurrentHp = 999;

    var excluded54 = PlayerRecord(cardId: 0x54);
    excluded54.SlotFlags = 0x40;
    excluded54.CurrentHp = 900;

    var excluded61 = PlayerRecord(cardId: 0x61);
    excluded61.SlotFlags = 0x40;
    excluded61.CurrentHp = 800;

    var eligibleLow = PlayerRecord(cardId: 0x22);
    eligibleLow.SlotFlags = 0x40;
    eligibleLow.CurrentHp = 200;

    var eligibleHigh = PlayerRecord(cardId: 0x23);
    eligibleHigh.SlotFlags = 0x40;
    eligibleHigh.CurrentHp = 300;

    AssertFalse(BattleRecordFlags.IsCopySourceEligible(inactiveHighHp));
    AssertFalse(BattleRecordFlags.IsCopySourceEligible(excluded54));
    AssertFalse(BattleRecordFlags.IsCopySourceEligible(excluded61));
    AssertTrue(BattleRecordFlags.IsCopySourceEligible(eligibleLow));

    var selected = BattleRecordFlags.SelectStrongestCopySource(new[]
    {
        inactiveHighHp,
        excluded54,
        excluded61,
        eligibleLow,
        eligibleHigh
    });

    AssertTrue(ReferenceEquals(eligibleHigh, selected));
    AssertTrue(BattleRecordFlags.SelectStrongestCopySource(new[] { inactiveHighHp, excluded54, excluded61 }) is null);

    var tiedLater = PlayerRecord(cardId: 0x24);
    tiedLater.SlotFlags = 0x40;
    tiedLater.CurrentHp = eligibleHigh.CurrentHp;
    AssertTrue(ReferenceEquals(tiedLater, BattleRecordFlags.SelectStrongestCopySource(
        new[] { eligibleHigh, tiedLater, excluded54, inactiveHighHp })));
    AssertTrue(ReferenceEquals(eligibleHigh, BattleRecordFlags.SelectStrongestCopySource(
        new[] { tiedLater, eligibleHigh, excluded61 })));
    eligibleHigh.CurrentHp = tiedLater.CurrentHp = 0;
    AssertTrue(ReferenceEquals(tiedLater, BattleRecordFlags.SelectStrongestCopySource(new[] { eligibleHigh, tiedLater })));
}

static void ActionVariantExpanderFollowsExtractedThresholds()
{
    var lowBeam = ActionVariantExpander.Expand(0x38, 5);
    AssertEqual((byte)0x02, lowBeam.ActionId);
    AssertEqual((byte)0xB8, lowBeam.SelectorKey);
    AssertEqual(0, lowBeam.SideDataIndexDelta);

    var highBeam = ActionVariantExpander.Expand(0x38, 6);
    AssertEqual((byte)0x03, highBeam.ActionId);
    AssertEqual(1, highBeam.SideDataIndexDelta);

    var makoho = ActionVariantExpander.Expand(0x39, 7);
    AssertEqual(1, ActionVariantExpander.Expand(0x39, 4).SideDataIndexDelta);
    AssertEqual(1, ActionVariantExpander.Expand(0x3A, 6).SideDataIndexDelta);
    AssertEqual((byte)0x0A, makoho.ActionId);
    AssertEqual((byte)0xB9, makoho.SelectorKey);
    AssertEqual(2, makoho.SideDataIndexDelta);

    var chargedSpiritBomb = ActionVariantExpander.Expand(0x35, 1, spiritBombState: 0x85);
    AssertEqual((byte)0x36, chargedSpiritBomb.ActionId);
    AssertEqual(1, chargedSpiritBomb.SideDataIndexDelta);
}

static void ExtractedActionResolverAppliesFixedLeavesAndKiGate()
{
    var record = OpponentRecord(cardId: 0x04);
    record.CurrentKi = 4;

    var resolver = new ExtractedActionResolver(new ActionResolverContext(
        new SequenceRandomSource(0x00),
        getActionKiCost: actionId => actionId == 0x02 ? 5 : 0));

    var entry = new ActionListEntry(selectorKey: 0x04, actionId: 0);
    AssertEqual(ExtractedActionResolver.NoAction, resolver.ResolveAction(BattleSide.Opponent, record, entry));

    record.CurrentKi = 5;
    AssertEqual((byte)0x02, resolver.ResolveAction(BattleSide.Opponent, record, entry));

    var fixedLeaves = new (byte CardId, byte ExpectedAction)[]
    {
        (0x05, 0x40),
        (0x14, 0x1C),
        (0x16, 0x1F),
        (0x17, 0x03),
        (0x1A, 0x1A),
        (0x2A, 0x0A),
        (0x2C, 0x03),
        (0x2D, 0x2A)
    };
    foreach (var (cardId, expectedAction) in fixedLeaves)
    {
        AssertEqual(expectedAction, ResolveSimple(cardId));
    }

    AssertEqual((byte)0x02, ResolveSimple(0x12, cardAttack: 5));
    AssertEqual((byte)0x03, ResolveSimple(0x12, cardAttack: 6));
    AssertEqual((byte)0x0E, ResolveSimple(0x13, cardAttack: 5));
    AssertEqual((byte)0x0F, ResolveSimple(0x13, cardAttack: 6));
    AssertEqual((byte)0x02, ResolveSimple(0x02, cardAttack: 3));
    AssertEqual((byte)0x03, ResolveSimple(0x02, cardAttack: 5));
    AssertEqual((byte)0x0A, ResolveSimple(0x02, cardAttack: 7));

    AssertEqual((byte)0x0E, ResolveSimple(0x08, cardAttack: 5, rng: 0x00));
    AssertEqual((byte)0x10, ResolveSimple(0x08, rng: 0x01));
    AssertEqual((byte)0x1C, ResolveSimple(0x0E, rng: 0x00));
    AssertEqual((byte)0x0A, ResolveSimple(0x0E, cardAttack: 7, rng: 0x01));
    AssertEqual((byte)0x1F, ResolveSimple(0x21, rng: 0x00));
    AssertEqual((byte)0x3F, ResolveSimple(0x21, rng: 0x01));
    AssertEqual((byte)0x24, ResolveSimple(0x26, rng: 0x00));
    AssertEqual((byte)0x23, ResolveSimple(0x26, rng: 0x01));
    AssertEqual((byte)0x25, ResolveSimple(0x27, rng: 0x00));
    AssertEqual((byte)0x1A, ResolveSimple(0x27, rng: 0x01));
    AssertEqual((byte)0x1C, ResolveSimple(0x29, rng: 0x00));
    AssertEqual((byte)0x02, ResolveSimple(0x29, rng: 0x01));
    AssertEqual((byte)0x30, ResolveSimple(0x52, rng: 0x01));

    AssertEqual((byte)0x0D, ResolveAgainstOneTarget(0x06, targetHp: 0x13, targetMaxHp: 100));
    AssertEqual(ExtractedActionResolver.NoAction, ResolveAgainstOneTarget(0x06, targetHp: 0x14, targetMaxHp: 100));
    AssertEqual((byte)0x0D, ResolveAgainstOneTarget(0x07, targetHp: 0x31, targetMaxHp: 100));
    AssertEqual(ExtractedActionResolver.NoAction, ResolveAgainstOneTarget(0x07, targetHp: 0x32, targetMaxHp: 100));
    AssertEqual((byte)0x14, ResolveActorHpGate(0x0B, currentHp: 10, maxHp: 100));
    AssertEqual(ExtractedActionResolver.NoAction, ResolveActorHpGate(0x0B, currentHp: 11, maxHp: 100));
    AssertEqual(ExtractedActionResolver.NoAction, ResolveActorHpGate(0x0D, currentHp: 10, maxHp: 100));
    AssertEqual((byte)0x1B, ResolveActorHpGate(0x0D, currentHp: 11, maxHp: 100));
    AssertEqual((byte)0x12, ResolveRosterGate(rosterCount: 4));
    AssertEqual(ExtractedActionResolver.NoAction, ResolveRosterGate(rosterCount: 3));

    static byte ResolveSimple(byte cardId, byte cardAttack = 1, byte rng = 0)
    {
        var actor = OpponentRecord(cardId: cardId, cardAttack: cardAttack);
        actor.CurrentKi = 99;
        var simpleResolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(rng),
            getActionKiCost: _ => 0));

        return simpleResolver.ResolveAction(
            BattleSide.Opponent,
            actor,
            new ActionListEntry(selectorKey: cardId, actionId: 0));
    }

    static byte ResolveAgainstOneTarget(byte cardId, int targetHp, int targetMaxHp)
    {
        var actor = OpponentRecord(cardId: cardId);
        actor.CurrentKi = 99;
        var target = PlayerRecord();
        target.CurrentHp = targetHp;
        target.MaxHp = targetMaxHp;
        var state = new BattleState();
        state.OpponentRecords.Add(actor);
        state.PlayerRecords.Add(target);
        var stateResolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(0x00),
            state,
            getActionKiCost: _ => 0));

        return stateResolver.ResolveAction(
            BattleSide.Opponent,
            actor,
            new ActionListEntry(selectorKey: cardId, actionId: 0));
    }

    static byte ResolveActorHpGate(byte cardId, int currentHp, int maxHp)
    {
        var actor = OpponentRecord(cardId: cardId);
        actor.CurrentKi = 99;
        actor.CurrentHp = currentHp;
        actor.MaxHp = maxHp;
        var actorResolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(0x00),
            getActionKiCost: _ => 0));

        return actorResolver.ResolveAction(
            BattleSide.Opponent,
            actor,
            new ActionListEntry(selectorKey: cardId, actionId: 0));
    }

    static byte ResolveRosterGate(int rosterCount)
    {
        var actor = OpponentRecord(cardId: 0x0A);
        actor.CurrentKi = 99;
        var state = new BattleState();
        state.OpponentRecords.Add(actor);
        for (var index = 0; index < rosterCount; index++)
        {
            state.PlayerRecords.Add(PlayerRecord());
        }

        var rosterResolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(0x00),
            state,
            getActionKiCost: _ => 0));

        return rosterResolver.ResolveAction(
            BattleSide.Opponent,
            actor,
            new ActionListEntry(selectorKey: 0x0A, actionId: 0));
    }
}

static void ActionSelectionUsesExtractedResolverOutput()
{
    var record = OpponentRecord(cardId: 0x04);
    record.CurrentKi = 10;

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x04,
            new[]
            {
                new ActionListEntry(selectorKey: 0x04, actionId: 0, metadata: 0xA0, scale: 0x0C)
            })
    });

    var resolver = new ExtractedActionResolver(new ActionResolverContext(
        new SequenceRandomSource(0x00),
        getActionKiCost: actionId => actionId == 0x02 ? 5 : 0));

    var result = ActionSelector.SelectAutomaticAction(BattleSide.Opponent, record, catalog, resolver);

    AssertEqual((byte)0x02, result.ActionId);
    AssertEqual((byte)0x02, record.ActionId);
    AssertEqual((byte)0xA0, record.ActionMetadata);
    AssertEqual((byte)0x0C, record.ActionScale);
}

static void ExtractedActionResolverGatesOnceOnlyPowerUp()
{
    var actor = OpponentRecord(cardId: 0x2F);
    actor.CurrentKi = 20;
    var target = PlayerRecord();
    target.CurrentHp = 40;
    target.MaxHp = 100;

    var battleState = new BattleState();
    battleState.OpponentRecords.Add(actor);
    battleState.PlayerRecords.Add(target);

    var selectorState = new ActionResolverState();
    var resolver = new ExtractedActionResolver(new ActionResolverContext(
        new SequenceRandomSource(0x00),
        battleState,
        selectorState,
        actionId => actionId == 0x2C ? 10 : 0));

    var entry = new ActionListEntry(selectorKey: 0x2F, actionId: 0);
    AssertEqual((byte)0x2C, resolver.ResolveAction(BattleSide.Opponent, actor, entry));
    AssertEqual((byte)0x01, selectorState.PowerUpOnceMask);
    AssertEqual(ExtractedActionResolver.NoAction, resolver.ResolveAction(BattleSide.Opponent, actor, entry));
}

static void ExtractedActionResolverMutatesKaiokenState()
{
    var actor = PlayerRecord(cardId: 0x39);
    actor.CurrentKi = 30;
    actor.EffectiveBattlePower = 100;
    var target = OpponentRecord();
    target.CurrentHp = 100;
    target.EffectiveBattlePower = 200;

    var battleState = new BattleState();
    battleState.PlayerRecords.Add(actor);
    battleState.OpponentRecords.Add(target);

    var selectorState = new ActionResolverState();
    var resolver = new ExtractedActionResolver(new ActionResolverContext(
        new SequenceRandomSource(0x00),
        battleState,
        selectorState,
        actionId => actionId == 0x33 ? 10 : 0));

    var entry = new ActionListEntry(selectorKey: 0x39, actionId: 0);
    AssertEqual((byte)0x33, resolver.ResolveAction(BattleSide.Player, actor, entry));
    AssertEqual((byte)0x80, selectorState.KaiokenState);
    AssertEqual((byte)0x3A, actor.CardId);
}

static void ExtractedActionResolverStagesGalickGunFromLowByteHp()
{
    var record = OpponentRecord(cardId: 0x4A);
    record.CurrentKi = 80;
    record.MaxKi = 100;
    record.CurrentHp = 0x0110;
    record.MaxHp = 0x00A0;

    var selectorState = new ActionResolverState();
    var resolver = new ExtractedActionResolver(new ActionResolverContext(
        new SequenceRandomSource(0x00),
        selectorState: selectorState,
        getActionKiCost: actionId => actionId == 0x1D ? 8 : 0));

    var entry = new ActionListEntry(selectorKey: 0x4A, actionId: 0);
    AssertEqual((byte)0x1D, resolver.ResolveAction(BattleSide.Opponent, record, entry));
    AssertEqual((byte)0x20, selectorState.StagedGalickGunMask);
}

static void ExtractedActionResolverHandlesStatefulFallbackBranches()
{
    var kienzanActor = OpponentRecord(cardId: 0x0F);
    kienzanActor.CurrentKi = 99;
    kienzanActor.SlotFlags |= 0x02;
    AssertEqual((byte)0x13, ResolveWithState(kienzanActor).Action);

    var ooazaruActor = OpponentRecord(cardId: 0x0F);
    ooazaruActor.CurrentKi = 0x31;
    AssertEqual((byte)0x1E, ResolveWithState(ooazaruActor).Action);

    ooazaruActor.CurrentKi = 0x32;
    AssertEqual(ExtractedActionResolver.NoAction, ResolveWithState(ooazaruActor).Action);

    AssertEqual((byte)0x2E, ResolveWithTarget(cardId: 0x31, targetHp: 50, targetMaxHp: 100).Action);
    AssertEqual(ExtractedActionResolver.NoAction, ResolveWithTarget(cardId: 0x31, targetHp: 51, targetMaxHp: 100).Action);
    AssertEqual((byte)0x2F, ResolveWithTarget(cardId: 0x32, targetHp: 50, targetMaxHp: 100).Action);

    var galickActor = OpponentRecord(cardId: 0x3C);
    galickActor.CurrentKi = 0x3B;
    var galickState = new ActionResolverState();
    AssertEqual((byte)0x1D, ResolveWithState(galickActor, galickState).Action);
    AssertEqual((byte)0x01, galickState.GalickGunOnceMask);
    AssertEqual(ExtractedActionResolver.NoAction, ResolveWithState(galickActor, galickState).Action);

    var galickKienzanActor = OpponentRecord(cardId: 0x40);
    galickKienzanActor.CurrentKi = 0x60;
    galickKienzanActor.SlotFlags |= 0x02;
    AssertEqual((byte)0x13, ResolveWithState(galickKienzanActor).Action);

    var doubleKienzanActor = OpponentRecord(cardId: 0x38);
    doubleKienzanActor.CurrentKi = 99;
    doubleKienzanActor.SlotFlags |= 0x02;
    AssertEqual((byte)0x32, ResolveWithState(doubleKienzanActor).Action);

    var powerFallbackActor = OpponentRecord(cardId: 0x38);
    powerFallbackActor.CurrentKi = 99;
    powerFallbackActor.Mode = 7;
    var powerFallbackState = new ActionResolverState();
    AssertEqual((byte)0x2C, ResolveWithState(powerFallbackActor, powerFallbackState).Action);
    AssertEqual((byte)0x80, powerFallbackState.PowerUpOnceMask);

    var randomFallbackActor = OpponentRecord(cardId: 0x38);
    randomFallbackActor.CurrentKi = 99;
    randomFallbackActor.Mode = 0;
    randomFallbackActor.FavoriteCardStyle = 1;
    var randomFallbackState = new ActionResolverState { PowerUpOnceMask = 0x80 };
    AssertEqual((byte)0x30, ResolveWithState(randomFallbackActor, randomFallbackState, rng: 0x01).Action);

    AssertEqual(
        ExtractedActionResolver.NoAction,
        ResolveWithTarget(cardId: 0x3A, actorBp: 300, targetBp: 200).Action);

    var spiritInitialState = new ActionResolverState();
    var spiritInitial = ResolveWithTarget(
        cardId: 0x3A,
        actorBp: 100,
        targetBp: 200,
        selectorState: spiritInitialState,
        getCost: actionId => actionId == 0x35 ? 20 : 0);
    AssertEqual((byte)0x35, spiritInitial.Action);
    AssertEqual((byte)0x80, spiritInitialState.SpiritBombState);

    var spiritProgressState = new ActionResolverState { SpiritBombState = 0x80 };
    var spiritProgress = ResolveWithTarget(
        cardId: 0x3A,
        actorKi: 30,
        selectorState: spiritProgressState,
        getCost: actionId => actionId == 0x35 ? 20 : 0);
    AssertEqual((byte)0x35, spiritProgress.Action);
    AssertEqual((byte)0xC0, spiritProgressState.SpiritBombState);

    var spiritInsufficientState = new ActionResolverState { SpiritBombState = 0x85 };
    var spiritInsufficient = ResolveWithTarget(
        cardId: 0x3A,
        actorKi: 29,
        selectorState: spiritInsufficientState,
        getCost: actionId => actionId is 0x35 or 0x36 ? 20 : 0);
    AssertEqual(ExtractedActionResolver.NoAction, spiritInsufficient.Action);
    AssertEqual((byte)0x00, spiritInsufficientState.SpiritBombState);

    var spiritReleaseState = new ActionResolverState { SpiritBombState = 0x85 };
    var spiritRelease = ResolveWithTarget(
        cardId: 0x3A,
        actorKi: 30,
        selectorState: spiritReleaseState,
        getCost: actionId => actionId is 0x35 or 0x36 ? 20 : 0,
        rng: 1);
    AssertEqual((byte)0x36, spiritRelease.Action);
    AssertEqual((byte)0xC5, spiritReleaseState.SpiritBombState);

    static (byte Action, BattleState BattleState) ResolveWithState(
        BattleRecord actor,
        ActionResolverState? selectorState = null,
        byte rng = 0,
        Func<byte, int>? getCost = null)
    {
        var state = new BattleState();
        state.OpponentRecords.Add(actor);
        state.PlayerRecords.Add(PlayerRecord());
        var resolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(rng),
            state,
            selectorState ?? new ActionResolverState(),
            getCost ?? (_ => 0)));

        return (
            resolver.ResolveAction(
                BattleSide.Opponent,
                actor,
                new ActionListEntry(selectorKey: actor.CardId, actionId: 0)),
            state);
    }

    static (byte Action, BattleState BattleState) ResolveWithTarget(
        byte cardId,
        int targetHp = 100,
        int targetMaxHp = 100,
        int actorKi = 99,
        long actorBp = 100,
        long targetBp = 200,
        ActionResolverState? selectorState = null,
        Func<byte, int>? getCost = null,
        byte rng = 0)
    {
        var actor = OpponentRecord(cardId: cardId);
        actor.CurrentKi = actorKi;
        actor.BaseBattlePower = actorBp;
        actor.EffectiveBattlePower = actorBp;
        var target = PlayerRecord();
        target.CurrentHp = targetHp;
        target.MaxHp = targetMaxHp;
        target.BaseBattlePower = targetBp;
        target.EffectiveBattlePower = targetBp;
        var state = new BattleState();
        state.OpponentRecords.Add(actor);
        state.PlayerRecords.Add(target);
        var resolver = new ExtractedActionResolver(new ActionResolverContext(
            new SequenceRandomSource(rng),
            state,
            selectorState ?? new ActionResolverState(),
            getCost ?? (_ => 0)));

        return (
            resolver.ResolveAction(
                BattleSide.Opponent,
                actor,
                new ActionListEntry(selectorKey: cardId, actionId: 0)),
            state);
    }
}

static void ExtractedActionResolverPreservesSpiritBombChargeRules()
{
    Check(0, 0, 19, 1001, 1001, 1002, 100, 0xC0, 0, 0xFF, 0);
    Check(0, 0, 20, 1001, 9999, 1002, 100, 0xC0, 0, 0x35, 0x80);
    Check(0, 0, 20, 1001, 1001, 1002, 0, 0, 4, 0x35, 0x80);
    Check(0, 0, 20, 1001, 1001, 1002, 100, 0xC0, 5, 0xFF, 0);
    Check(0x7F, 0, 20, 0x10000, 1, 0xFFFF, 100, 0xC0, 0, 0xFF, 0x7F);
    Check(0, 0, 20, 0xFFFF, 999999, 0x10000, 100, 0xC0, 0, 0x35, 0x80);
    Check(0x84, 1, 30, 1001, 1001, 0, 0, 0, 0, 0x35, 0x84);
    Check(0x84, 0, 30, 1001, 1001, 0, 0, 0, 0, 0x35, 0xC4);
    Check(0x85, 1, 30, 1001, 1001, 0, 0, 0, 0, 0x36, 0xC5);
    Check(0x85, 0, 30, 1001, 1001, 0, 0, 0, 0, 0x35, 0xC5);
    Check(0xC4, 1, 30, 1001, 1001, 0, 0, 0, 0, 0x35, 0xC4);
    Check(0xC5, 0, 256, 1001, 1001, 0, 0, 0, 0, 0xFF, 0);
    Check(0xC5, 1, 285, 1001, 1001, 0, 0, 0, 0, 0xFF, 0);
    Check(0xC5, 1, 286, 1001, 1001, 0, 0, 0, 0, 0x36, 0xC5);

    static void Check(byte charge, byte latch, int ki, long baseBp, long effectiveBp,
        long enemyBp, int enemyHp, byte enemyFlags, int enemySlot, byte expectedAction, byte expectedState)
    {
        var actor = new BattleRecord { CardId = 0x3A, CurrentKi = ki, BaseBattlePower = baseBp, EffectiveBattlePower = effectiveBp };
        var battle = new BattleState(); battle.PlayerRecords.Add(actor);
        for (var i = 0; i < 6; i++) battle.OpponentRecords.Add(new BattleRecord());
        var enemy = battle.OpponentRecords[enemySlot]; enemy.BaseBattlePower = enemyBp;
        enemy.EffectiveBattlePower = enemyBp; enemy.CurrentHp = enemyHp; enemy.SlotFlags = enemyFlags;
        var state = new ActionResolverState { SpiritBombState = charge };
        var random = new SequenceRandomSource(latch, 0xA5);
        var resolver = new ExtractedActionResolver(new(random, battle, state, id => id is 0x35 or 0x36 ? 20 : 0));
        AssertEqual(expectedAction, resolver.ResolveAction(BattleSide.Player, actor, new(0x35, 0x35)));
        AssertEqual(expectedState, state.SpiritBombState);
        AssertEqual(ki, actor.CurrentKi);
        AssertEqual((charge & 0x80) != 0 ? (byte)0xA5 : latch, random.NextByte());
    }
}

static void ExtractedActionResolverCoversEveryDispatchCardId()
{
    var covered = new bool[0x69];

    ExpectGroup(ExtractedActionResolver.NoAction, new byte[]
    {
        0x00, 0x01, 0x03, 0x09, 0x0C, 0x1B, 0x1D, 0x1E,
        0x25, 0x28, 0x2B, 0x2E, 0x30, 0x3B, 0x3D, 0x3E,
        0x3F, 0x42, 0x43, 0x45, 0x48, 0x4E, 0x51, 0x53,
        0x55, 0x56, 0x57, 0x58, 0x59, 0x5A, 0x5B, 0x5C,
        0x5D, 0x5E, 0x5F, 0x60, 0x64, 0x65, 0x66
    });
    ExpectGroup(0x0A, new byte[] { 0x02, 0x18, 0x1F, 0x22, 0x23, 0x24, 0x63, 0x67 });
    ExpectGroup(0x02, new byte[] { 0x04, 0x10, 0x11, 0x4C, 0x4D, 0x4F });
    ExpectGroup(0x40, new byte[] { 0x05 });
    ExpectGroup(0x0D, new byte[] { 0x06 }, configure: (_, state, _) => state.PlayerRecords[0].CurrentHp = 0x13);
    ExpectGroup(0x0D, new byte[] { 0x07 }, configure: (_, state, _) => state.PlayerRecords[0].CurrentHp = 0x31);
    ExpectGroup(0x0F, new byte[] { 0x08 }, rng: 0x00);
    ExpectGroup(0x12, new byte[] { 0x0A, 0x41 }, configure: (_, state, _) =>
    {
        while (state.PlayerRecords.Count < 4)
        {
            var extra = PlayerRecord();
            extra.CurrentHp = 1;
            state.PlayerRecords.Add(extra);
        }
    });
    ExpectGroup(0x14, new byte[] { 0x0B, 0x44, 0x47 }, configure: (actor, _, _) => actor.CurrentHp = 10);
    ExpectGroup(0x1B, new byte[] { 0x0D, 0x46, 0x49 }, configure: (actor, _, _) => actor.CurrentHp = 11);
    ExpectGroup(0x0A, new byte[] { 0x0E });
    ExpectGroup(0x13, new byte[] { 0x0F }, configure: (actor, _, _) => actor.SlotFlags |= 0x02);
    ExpectGroup(0x03, new byte[] { 0x12, 0x15, 0x19, 0x1C, 0x20, 0x34 });
    ExpectGroup(0x0F, new byte[] { 0x13 });
    ExpectGroup(0x1C, new byte[] { 0x14 });
    ExpectGroup(0x1F, new byte[] { 0x16 });
    ExpectGroup(0x03, new byte[] { 0x17 });
    ExpectGroup(0x1A, new byte[] { 0x1A });
    ExpectGroup(0x3F, new byte[] { 0x21 });
    ExpectGroup(0x23, new byte[] { 0x26 });
    ExpectGroup(0x1A, new byte[] { 0x27 });
    ExpectGroup(0x02, new byte[] { 0x29 });
    ExpectGroup(0x0A, new byte[] { 0x2A });
    ExpectGroup(0x03, new byte[] { 0x2C });
    ExpectGroup(0x2A, new byte[] { 0x2D });
    ExpectGroup(0x2C, new byte[] { 0x2F, 0x33 }, configure: (_, state, _) => state.PlayerRecords[0].CurrentHp = 50);
    ExpectGroup(0x2E, new byte[] { 0x31, 0x62 }, configure: (_, state, _) => state.PlayerRecords[0].CurrentHp = 50);
    ExpectGroup(0x2F, new byte[] { 0x32 }, configure: (_, state, _) => state.PlayerRecords[0].CurrentHp = 50);
    ExpectGroup(ExtractedActionResolver.NoAction, new byte[] { 0x35, 0x36, 0x37 });
    ExpectGroup(0x32, new byte[] { 0x38 }, configure: (actor, _, _) => actor.SlotFlags |= 0x02);
    ExpectGroup(0x33, new byte[] { 0x39 });
    ExpectGroup(0x35, new byte[] { 0x3A }, configure: (actor, state, _) =>
    {
        actor.BaseBattlePower = 100;
        state.PlayerRecords[0].BaseBattlePower = 200;
    });
    ExpectGroup(0x13, new byte[] { 0x3C, 0x40 }, configure: (actor, _, _) => actor.SlotFlags |= 0x02);
    ExpectGroup(0x1D, new byte[] { 0x4A, 0x4B, 0x50 }, configure: (actor, _, _) =>
    {
        actor.CurrentKi = 10;
        actor.MaxKi = 100;
    });
    ExpectGroup(0x30, new byte[] { 0x52, 0x54, 0x61, 0x68 });

    for (var cardId = 0; cardId <= 0x68; cardId++)
    {
        if (!covered[cardId])
        {
            throw new InvalidOperationException($"Dispatch card ${cardId:X2} was not covered.");
        }
    }

    void ExpectGroup(
        byte expectedAction,
        byte[] cardIds,
        Action<BattleRecord, BattleState, ActionResolverState>? configure = null,
        byte rng = 0x01)
    {
        foreach (var cardId in cardIds)
        {
            if (covered[cardId])
            {
                throw new InvalidOperationException($"Dispatch card ${cardId:X2} was covered more than once.");
            }

            covered[cardId] = true;
            var actor = OpponentRecord(cardId: cardId, cardAttack: 7);
            actor.CurrentHp = 100;
            actor.MaxHp = 100;
            actor.CurrentKi = 99;
            actor.MaxKi = 100;
            actor.EffectiveBattlePower = 100;
            actor.FavoriteCardStyle = 1;
            var target = PlayerRecord();
            target.CurrentHp = 100;
            target.MaxHp = 100;
            target.EffectiveBattlePower = 200;
            var state = new BattleState();
            state.OpponentRecords.Add(actor);
            state.PlayerRecords.Add(target);
            var selectorState = new ActionResolverState();
            configure?.Invoke(actor, state, selectorState);

            var resolver = new ExtractedActionResolver(new ActionResolverContext(
                new SequenceRandomSource(rng),
                state,
                selectorState,
                _ => 0));
            var actual = resolver.ResolveAction(
                BattleSide.Opponent,
                actor,
                new ActionListEntry(selectorKey: cardId, actionId: 0));
            AssertEqual(expectedAction, actual);
        }
    }
}

static void DamageFormulaNormalizesAndScales()
{
    AssertEqual(10, DamageFormula.NormalizeCardValue(8));
    AssertEqual(7, DamageFormula.NormalizeCardValue(7));
    AssertEqual(12, DamageFormula.ResolveAttackScale(baseScale: 6, attackScaleModifier: 3, doubleAttackScale: false));
    AssertEqual(24, DamageFormula.ResolveAttackScale(baseScale: 6, attackScaleModifier: 3, doubleAttackScale: true));

    var result = DamageFormula.Calculate(new DamageFormulaInput
    {
        AttackerEffectiveBattlePower = 1000,
        DefenderEffectiveBattlePower = 900,
        AttackCardValue = 8,
        DefenseCardValue = 5,
        AttackScale = 6,
        AttackScaleModifier = 3,
        DefenseScale = 10,
        TargetMaxHp = 200,
        Entry = DamageFormulaEntry.ShiftBy4
    });

    AssertEqual(12, result.ResolvedAttackScale);
    AssertTrue(result.Damage > 0);
}

static void BattleModeFlagsResolveAttackSourceOverrides()
{
    var record = PlayerRecord(cardAttack: 4, cardDefense: 8);
    record.ActionScale = 6;
    record.CardLinkedActionScale = 11;

    AssertEqual((byte)4, BattleModeFlags.ResolveAttackCardValue(record, flags: 0));
    AssertEqual((byte)8, BattleModeFlags.ResolveAttackCardValue(record, BattleModeFlags.AlternateFormulaSource));
    AssertEqual(6, BattleModeFlags.ResolveAttackScaleSource(record, flags: 0));
    AssertEqual(11, BattleModeFlags.ResolveAttackScaleSource(record, BattleModeFlags.AlternateFormulaSource));
    AssertEqual(11, BattleModeFlags.ResolveAttackScaleSource(record, BattleModeFlags.PointerBackedAttackScale));

    AssertEqual(1, BattleModeFlags.NormalizeAfterSideFlipRequest(BattleModeFlags.AlternateFormulaSource));
    AssertEqual(0, BattleModeFlags.NormalizeAfterSideFlipRequest(BattleModeFlags.ActiveSideSelector | BattleModeFlags.AlternateFormulaSource));
    AssertEqual(3, BattleModeFlags.ToggleResponseSideAndSource(0));
    AssertEqual(0, BattleModeFlags.ToggleResponseSideAndSource(3));
    AssertEqual(0x1400, BattleModeFlags.SelectActiveExchangeSlotPointer(flags: 0));
    AssertEqual(0x1440, BattleModeFlags.SelectOpposingExchangeSlotPointer(flags: 0));
    AssertEqual(0x1440, BattleModeFlags.SelectActiveExchangeSlotPointer(BattleModeFlags.ActiveSideSelector));
    AssertEqual(0x1400, BattleModeFlags.SelectOpposingExchangeSlotPointer(BattleModeFlags.ActiveSideSelector));
    AssertTrue(BattleModeFlags.IsActiveExchangeSlotPointer(0x1400, flags: 0));
    AssertFalse(BattleModeFlags.IsActiveExchangeSlotPointer(0x1440, flags: 0));
    AssertTrue(BattleModeFlags.IsActiveExchangeSlotPointer(0x1440, BattleModeFlags.ActiveSideSelector));
    AssertFalse(BattleModeFlags.IsActiveExchangeSlotPointer(0x1400, BattleModeFlags.ActiveSideSelector));
    AssertEqual(8, BattleModeFlags.MarkPointerBackedAttackScale(0));
    AssertEqual(0xBF, BattleModeFlags.ClearSpecialDefenseScaleFlowFlag(0xFF));
}

static void BattleTurnRunnerUsesBattleModeFormulaSources()
{
    var source = PlayerRecord(cardAttack: 1, cardDefense: 8);
    source.CurrentHp = 100;
    source.CurrentKi = 20;
    source.EffectiveBattlePower = 1000;
    source.ActionScale = 2;
    source.CardLinkedActionScale = 7;

    var target = OpponentRecord(cardDefense: 1);
    target.CurrentHp = 100;
    target.MaxHp = 100;
    target.EffectiveBattlePower = 1000;
    target.DefenseScale = 10;

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            source.CardId,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 0, scale: source.ActionScale)
            })
    });

    var defaultTurn = Run(0);
    AssertEqual(2, defaultTurn.Damage!.ResolvedAttackScale);
    AssertEqual(10000L, defaultTurn.Damage.Numerator);

    var pointerBackedTurn = Run(BattleModeFlags.PointerBackedAttackScale);
    AssertEqual(7, pointerBackedTurn.Damage!.ResolvedAttackScale);
    AssertEqual(35000L, pointerBackedTurn.Damage.Numerator);

    var alternateSourceTurn = Run(BattleModeFlags.AlternateFormulaSource);
    AssertEqual(7, alternateSourceTurn.Damage!.ResolvedAttackScale);
    AssertEqual(98000L, alternateSourceTurn.Damage.Numerator);

    BattleTurnResult Run(int battleModeFlags)
    {
        var state = new BattleState
        {
            ActiveSide = BattleSide.Player,
            BattleModeFlags = battleModeFlags
        };
        state.PlayerRecords.Add(BattleRecordSnapshot.FromRecord(source).ToRecord());
        state.OpponentRecords.Add(BattleRecordSnapshot.FromRecord(target).ToRecord());

        var runner = new BattleTurnRunner(catalog, new SequenceRandomSource(0));
        return runner.Run(state);
    }
}

static void DamageFormulaEntryShiftChangesDenominator()
{
    var common = new DamageFormulaInput
    {
        AttackerEffectiveBattlePower = 1000,
        DefenderEffectiveBattlePower = 1000,
        AttackCardValue = 5,
        DefenseCardValue = 5,
        AttackScale = 10,
        DefenseScale = 10,
        TargetMaxHp = 200
    };

    common.Entry = DamageFormulaEntry.ShiftBy4;
    var shift4 = DamageFormula.Calculate(common);

    common.Entry = DamageFormulaEntry.ShiftBy3;
    var shift3 = DamageFormula.Calculate(common);

    AssertEqual(625, shift4.Denominator);
    AssertEqual(1250, shift3.Denominator);
    AssertTrue(shift4.Damage > shift3.Damage);
}

static void DamageRankThresholds()
{
    AssertEqual(4, DamageFormula.RankPositiveDamage(150, 200));
    AssertEqual(3, DamageFormula.RankPositiveDamage(25, 200));
    AssertEqual(2, DamageFormula.RankPositiveDamage(24, 200));
    AssertEqual(0, DamageFormula.RankPositiveDamage(0, 200));
    AssertEqual(3, DamageFormula.RankPositiveDamage(5, 7));
    AssertEqual(4, DamageFormula.RankPositiveDamage(6, 7));
    AssertEqual(1, DamageFormula.RankFallback(19));
    AssertEqual(0, DamageFormula.RankFallback(20));
}

static void ActionPropertyFlagsAdjustResultState()
{
    var forceRank = ActionPropertyFlagConsumer.Apply(0x40, hitCount: 0, rank: 0);
    AssertEqual(0, forceRank.HitCount);
    AssertEqual(1, forceRank.Rank);
    AssertFalse(forceRank.ForcedHitCount);
    AssertTrue(forceRank.ForcedRankFloor);

    var forceHitAndRank = ActionPropertyFlagConsumer.Apply(0x04, hitCount: 0, rank: 0);
    AssertEqual(1, forceHitAndRank.HitCount);
    AssertEqual(1, forceHitAndRank.Rank);
    AssertTrue(forceHitAndRank.ForcedHitCount);
    AssertTrue(forceHitAndRank.ForcedRankFloor);

    var forceHitPreserveZeroRank = ActionPropertyFlagConsumer.Apply(0x24, hitCount: 3, rank: 0);
    AssertEqual(1, forceHitPreserveZeroRank.HitCount);
    AssertEqual(0, forceHitPreserveZeroRank.Rank);
    AssertTrue(forceHitPreserveZeroRank.ForcedHitCount);
    AssertFalse(forceHitPreserveZeroRank.ForcedRankFloor);

    var preserveBoth = ActionPropertyFlagConsumer.Apply(0x60, hitCount: 0, rank: 0);
    AssertEqual(0, preserveBoth.HitCount);
    AssertEqual(0, preserveBoth.Rank);
    AssertFalse(preserveBoth.ForcedHitCount);
    AssertFalse(preserveBoth.ForcedRankFloor);

    var nonzeroRank = ActionPropertyFlagConsumer.Apply(0x40, hitCount: 1, rank: 3);
    AssertEqual(1, nonzeroRank.HitCount);
    AssertEqual(3, nonzeroRank.Rank);
    AssertFalse(nonzeroRank.ForcedRankFloor);
}

static void FavoriteCardEffectiveBpBonus()
{
    AssertEqual(
        1250L,
        CardBattlePower.ApplyFavoriteStyleBonus(
            baseBattlePower: 1000,
            cardId: 0x02,
            currentCardStyle: 3,
            favoriteCardStyle: 3));

    AssertEqual(
        1250L,
        CardBattlePower.ApplyFavoriteStyleBonus(
            baseBattlePower: 1000,
            cardId: 0x02,
            currentCardStyle: 7,
            favoriteCardStyle: 1));

    AssertEqual(
        1000L,
        CardBattlePower.ApplyFavoriteStyleBonus(
            baseBattlePower: 1000,
            cardId: 0x82,
            currentCardStyle: 3,
            favoriteCardStyle: 3,
            isSpecialCard: cardId => cardId == 0x02));

    AssertEqual((byte)0x02, CardBattlePower.NormalizeCardId(0x82));
    AssertEqual((byte)0x89, CardBattlePower.GetOriginalCardAttribute(0x10));
    AssertEqual((byte)0x09, CardBattlePower.GetOriginalCardClass(0x10));
    AssertEqual((byte)0x01, CardBattlePower.GetOriginalCardClass(0xBD));
    AssertTrue(CardBattlePower.IsSpecialCardAttribute(0x89));
    AssertEqual((byte)0x0A, CardBattlePower.ExtractPackedCardStyle(0xAB, 0x02));
    AssertEqual((byte)0x0B, CardBattlePower.ExtractPackedCardStyle(0xAB, 0x03));
}

static void CardSetupGeneratorFollowsExtractedPolicy()
{
    var profiles = new List<IReadOnlyList<byte>>
    {
        new byte[]
        {
            1, 1, 1, 2, 2, 2, 2, 3,
            3, 3, 3, 3, 4, 4, 4, 4,
            4, 4, 5, 5, 5, 5, 5, 6,
            6, 6, 6, 7, 7, 7, 8, 8
        },
        Enumerable.Repeat((byte)2, 32).ToArray()
    };
    var styles = new byte[] { 0, 1, 2, 3, 4, 5, 6, 0, 1, 2, 3, 4, 5, 6, 1, 3 };
    var randomPolicy = new CardSetupActorPolicy(0, 0, 0, 0, 3, 0x0010, UsesPackedProfileNibbles: false);
    var random = CardSetupGenerator.Generate(randomPolicy, profiles, styles, attackRng: 0, defenseRng: 0);

    AssertEqual((byte)4, random.Attack);
    AssertEqual((byte)4, random.Defense);
    AssertEqual((byte)6, random.Mode);
    AssertEqual((ushort)0x0011, random.AttackRng);
    AssertEqual((ushort)0x0066, random.DefenseRng);

    var forceModePolicy = new CardSetupActorPolicy(1, 0, 0, 2, 3, 0x0002, UsesPackedProfileNibbles: true);
    var forced = CardSetupGenerator.Generate(forceModePolicy, profiles, styles, attackRng: 0, defenseRng: 0);
    AssertEqual((byte)5, forced.Mode);

    var defaultPolicy = new CardSetupActorPolicy(2, 0, 0, 5, 4, 0x0005, UsesPackedProfileNibbles: true);
    var defaulted = CardSetupGenerator.Generate(defaultPolicy, profiles, styles, attackRng: 0x0017, defenseRng: 0);
    AssertEqual((byte)4, defaulted.Mode);
}

static void CompactCardTupleGeneratorFollowsDocumentedRng()
{
    var profile = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
    var generated = CompactCardManager.GenerateEntry(profile, attackRng: 0, defenseRng: 1);

    AssertEqual((byte)18, generated.Entry.Attack);
    AssertEqual((byte)23, generated.Entry.Defense);
    AssertEqual((byte)1, generated.Entry.Mode);
    AssertEqual((ushort)0x0066, generated.AttackRng);
    AssertEqual((ushort)0x0016, generated.DefenseRng);

    var retry = CompactCardManager.GenerateEntry(profile, 0, 1, styleSeed: 6);
    AssertEqual((byte)6, retry.Entry.Mode);
    AssertEqual((ushort)0x020F, retry.AttackRng);
    AssertEqual((ushort)0x0016, retry.DefenseRng);

    // First attack draw gives $3333; the next RNG multiply leaves $FFFF, so +17 carries.
    var carry = CompactCardManager.GenerateEntry(profile, 0x0A3A, 1);
    AssertEqual((byte)20, carry.Entry.Attack);
    AssertEqual((byte)0, carry.Entry.Mode);
    AssertEqual((ushort)0x0010, carry.AttackRng);
    AssertEqual((ushort)0x0016, carry.DefenseRng);

    // Original frame 6779: two depleted hand slots, $51=$29.
    var captured = CompactCardManager.GenerateEntry(CompactCardManager.DefaultCompactValueProfile, 0x5DF2, 0xFACD, 0x29);
    AssertEqual((byte)4, captured.Entry.Attack);
    AssertEqual((byte)5, captured.Entry.Defense);
    AssertEqual((byte)0, captured.Entry.Mode);
    AssertEqual((ushort)0x2D08, captured.AttackRng);
    AssertEqual((ushort)0xE612, captured.DefenseRng);
    var capturedNext = CompactCardManager.GenerateEntry(CompactCardManager.DefaultCompactValueProfile,
        captured.AttackRng, captured.DefenseRng, 0x29);
    AssertEqual((byte)7, capturedNext.Entry.Attack);
    AssertEqual((byte)4, capturedNext.Entry.Defense);
    AssertEqual((byte)2, capturedNext.Entry.Mode);
    AssertEqual((ushort)0x662E, capturedNext.AttackRng);
    AssertEqual((ushort)0x7E6B, capturedNext.DefenseRng);

    AssertDistribution(
        CompactCardManager.DefaultCompactValueProfile
            .GroupBy(value => (int)value)
            .ToDictionary(group => group.Key, group => group.Count()),
        (1, 3),
        (2, 4),
        (3, 4),
        (4, 5),
        (5, 5),
        (6, 4),
        (7, 4),
        (8, 3));

    var entries = Enumerable.Range(0, CompactCardManager.EntryCount)
        .Select(_ => new CompactCardEntry())
        .ToArray();
    var refill = CompactCardManager.RefillAll(entries, profile, attackRng: 0, defenseRng: 0);

    AssertEqual(CompactCardManager.EntryCount, entries.Length);
    AssertEqual((byte)18, entries[0].Attack);
    AssertEqual((byte)18, entries[0].Defense);
    AssertEqual((byte)1, entries[0].Mode);
    AssertTrue(refill.AttackRng != 0);
    AssertTrue(refill.DefenseRng != 0);
}

static void CompactCardCompactionFollowsRefillModeLatch()
{
    var profile = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
    var shifted = new[]
    {
        CompactEntry(1, 2, 3),
        CompactEntry(2, 3, 4),
        CompactEntry(3, 4, 5),
        CompactEntry(4, 5, 6),
        CompactEntry(5, 6, 0)
    };

    var shiftResult = CompactCardManager.CompactConsumedEntry(
        shifted,
        consumedIndex: 1,
        refillMode: CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual((byte)1, shifted[0].Attack);
    AssertEqual((byte)3, shifted[1].Attack);
    AssertEqual((byte)4, shifted[2].Attack);
    AssertEqual((byte)5, shifted[3].Attack);
    AssertEqual((byte)0x80, shifted[4].Flags);
    AssertEqual((byte)0, shifted[4].Attack);
    AssertEqual((ushort)0, shiftResult.AttackRng);
    AssertEqual((ushort)0, shiftResult.DefenseRng);

    var regenerated = new[]
    {
        CompactEntry(1, 2, 3),
        CompactEntry(2, 3, 4),
        CompactEntry(3, 4, 5),
        CompactEntry(4, 5, 6),
        CompactEntry(5, 6, 0)
    };

    var regenerateResult = CompactCardManager.CompactConsumedEntry(
        regenerated,
        consumedIndex: 2,
        refillMode: CompactCardManager.RefillModeRegenerate,
        profile,
        attackRng: 0,
        defenseRng: 1);

    AssertEqual((byte)0x20, regenerated[2].Flags);
    AssertEqual((ushort)0x05F8, regenerated[2].CompanionWord);
    AssertEqual((byte)18, regenerated[2].Attack);
    AssertEqual((byte)23, regenerated[2].Defense);
    AssertEqual((byte)1, regenerated[2].Mode);
    AssertEqual((ushort)0x0066, regenerateResult.AttackRng);
    AssertEqual((ushort)0x0016, regenerateResult.DefenseRng);
    AssertEqual((byte)0x16, CompactCardManager.ApplyNegativeRefillMessageGate(0x80, 0x11));
    AssertEqual((byte)0x11, CompactCardManager.ApplyNegativeRefillMessageGate(0x00, 0x11));
}

static void CompactCardRefillMessageGatesFollowLifecycle()
{
    var activeFirst = new[]
    {
        CompactEntry(1, 1, 1),
        CompactEntry(2, 2, 2),
        CompactEntry(3, 3, 3),
        CompactEntry(4, 4, 4),
        CompactEntry(5, 5, 5)
    };
    var inactiveGate = CompactCardManager.ApplyFirstEntryDepletionGate(
        activeFirst,
        refillMode: 0x22,
        messageState: 0x33);

    AssertFalse(inactiveGate.Changed);
    AssertEqual((byte)0x22, inactiveGate.RefillMode);
    AssertEqual((byte)0x33, inactiveGate.MessageState);

    activeFirst[0].Flags = 0x80;
    var activeGate = CompactCardManager.ApplyFirstEntryDepletionGate(
        activeFirst,
        refillMode: 0x00,
        messageState: 0x11);

    AssertTrue(activeGate.Changed);
    AssertEqual((byte)0x80, activeGate.RefillMode);
    AssertEqual((byte)0x16, activeGate.MessageState);

    var nonnegative = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x00,
        state01D6: 0xFF,
        state0C42: 0x40,
        currentMessage: 0x44);

    AssertFalse(nonnegative.Changed);
    AssertEqual((byte)0x00, nonnegative.RefillMode);
    AssertEqual((byte)0x44, nonnegative.MessageState);

    var negativeStory = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x80,
        state0C42: 0x40,
        currentMessage: 0x44);

    AssertTrue(negativeStory.Changed);
    AssertEqual((byte)0x00, negativeStory.RefillMode);
    AssertEqual((byte)0x19, negativeStory.MessageState);

    var storyBit6 = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x40,
        state0C42: 0x40,
        currentMessage: 0x44);

    AssertEqual((byte)0x1D, storyBit6.MessageState);

    var scripted = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x00,
        state0C42: 0x40,
        currentMessage: 0x44);

    AssertEqual((byte)0x17, scripted.MessageState);

    var scriptedLowBit = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x00,
        state0C42: 0x01,
        currentMessage: 0x44);

    AssertEqual((byte)0x17, scriptedLowBit.MessageState);

    var defaultFromZero = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x00,
        state0C42: 0x00,
        currentMessage: 0x44);

    AssertEqual((byte)0x11, defaultFromZero.MessageState);

    var defaultFromCombinedState = CompactCardManager.ClearNegativeRefillModeAndSelectMessage(
        refillMode: 0x80,
        state01D6: 0x00,
        state0C42: 0x60,
        currentMessage: 0x44);

    AssertEqual((byte)0x11, defaultFromCombinedState.MessageState);
}

static void CompactCardRecordCopyFollowsDocumentedFields()
{
    var active = PlayerRecord();
    active.ActionId = 0x24;
    active.Control = 0x02;

    var compact = CompactEntry(7, 8, 5, companionWord: 0x1234);
    compact.Flags = 0x20;
    CompactCardManager.InstallCompactEntryIntoActiveRecord(compact, active);

    AssertEqual((byte)7, active.CardAttack);
    AssertEqual((byte)8, active.CardDefense);
    AssertEqual((byte)5, active.Mode);
    AssertEqual((byte)0, active.ActionId);
    AssertEqual((byte)0x80, active.Control);
    AssertEqual((byte)0x80, compact.Flags);

    var copied = new CompactCardEntry { Flags = 0x80, Attack = 1, Defense = 2, Mode = 3 };
    var source = PlayerRecord();
    source.CardAttack = 4;
    source.CardDefense = 5;
    source.Mode = 6;

    CompactCardManager.CopyLongRecordToCompactEntry(source, copied, companionWord: 0x00B4);

    AssertEqual((byte)0, copied.Flags);
    AssertEqual((ushort)0x00B4, copied.CompanionWord);
    AssertEqual((byte)4, copied.Attack);
    AssertEqual((byte)5, copied.Defense);
    AssertEqual((byte)6, copied.Mode);
}

static void CompactCardChooserFollowsDocumentedPriorityChain()
{
    var profile = Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();
    var modeFiveEntries = new[]
    {
        CompactEntry(3, 1, 1),
        CompactEntry(7, 2, 5),
        CompactEntry(7, 3, 5),
        CompactEntry(6, 4, 2),
        CompactEntry(5, 5, 3)
    };
    var modeFiveRecord = PlayerRecord();
    modeFiveRecord.ActionId = 0x44;
    modeFiveRecord.CardDefense = 0xAA;

    var modeFive = CompactCardManager.ChooseForLongRecord(
        modeFiveEntries,
        modeFiveRecord,
        CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual(CompactCardSelectionKind.ModeFive, modeFive.Kind);
    AssertEqual(2, modeFive.SelectedIndex);
    AssertEqual(12, modeFive.SelectedOffset);
    AssertEqual((byte)7, modeFiveRecord.CardAttack);
    AssertEqual((byte)3, modeFiveRecord.CardDefense);
    AssertEqual((byte)5, modeFiveRecord.Mode);
    AssertEqual((byte)0x44, modeFiveRecord.ActionId);
    AssertEqual((byte)0x80, modeFiveRecord.Control);
    AssertEqual((byte)6, modeFiveEntries[2].Attack);
    AssertEqual((byte)0x80, modeFiveEntries[4].Flags);

    var favoriteEntries = new[]
    {
        CompactEntry(8, 1, 1),
        CompactEntry(5, 2, 3),
        CompactEntry(9, 3, 3),
        CompactEntry(7, 4, 2),
        CompactEntry(10, 5, 3, flags: 0x80)
    };
    var favoriteRecord = PlayerRecord();
    favoriteRecord.FavoriteCardStyle = 3;

    var favorite = CompactCardManager.ChooseForLongRecord(
        favoriteEntries,
        favoriteRecord,
        CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual(CompactCardSelectionKind.FavoriteStyle, favorite.Kind);
    AssertEqual(2, favorite.SelectedIndex);
    AssertEqual((byte)9, favoriteRecord.CardAttack);
    AssertEqual((byte)3, favoriteRecord.Mode);
    AssertEqual((byte)0, favoriteRecord.ActionId);
    AssertEqual((byte)0x88, favoriteRecord.Control);

    var genericAttackEntries = new[]
    {
        CompactEntry(5, 1, 1),
        CompactEntry(4, 9, 2),
        CompactEntry(3, 8, 3),
        CompactEntry(2, 7, 4),
        CompactEntry(1, 6, 0)
    };
    var genericAttackRecord = PlayerRecord();
    genericAttackRecord.ActionId = 0x55;
    genericAttackRecord.FavoriteCardStyle = 9;

    var genericAttack = CompactCardManager.ChooseForLongRecord(
        genericAttackEntries,
        genericAttackRecord,
        CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual(CompactCardSelectionKind.GenericAttack, genericAttack.Kind);
    AssertEqual(0, genericAttack.SelectedIndex);
    AssertEqual((byte)5, genericAttackRecord.CardAttack);
    AssertEqual((byte)1, genericAttackRecord.Mode);
    AssertEqual((byte)0, genericAttackRecord.ActionId);

    var genericDefenseEntries = new[]
    {
        CompactEntry(3, 2, 1),
        CompactEntry(2, 6, 2),
        CompactEntry(3, 5, 3),
        CompactEntry(1, 1, 4),
        CompactEntry(2, 2, 0)
    };
    var genericDefenseRecord = PlayerRecord();
    genericDefenseRecord.FavoriteCardStyle = 9;

    var genericDefense = CompactCardManager.ChooseForLongRecord(
        genericDefenseEntries,
        genericDefenseRecord,
        CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual(CompactCardSelectionKind.GenericDefense, genericDefense.Kind);
    AssertEqual(1, genericDefense.SelectedIndex);
    AssertEqual((byte)2, genericDefenseRecord.CardAttack);
    AssertEqual((byte)2, genericDefenseRecord.Mode);

    var genericFallbackEntries = new[]
    {
        CompactEntry(1, 1, 1),
        CompactEntry(2, 2, 2),
        CompactEntry(3, 3, 3),
        CompactEntry(3, 2, 4),
        CompactEntry(2, 1, 0)
    };
    var genericFallbackRecord = PlayerRecord();
    genericFallbackRecord.FavoriteCardStyle = 9;

    var genericFallback = CompactCardManager.ChooseForLongRecord(
        genericFallbackEntries,
        genericFallbackRecord,
        CompactCardManager.RefillModeClear,
        profile,
        attackRng: 0,
        defenseRng: 0);

    AssertEqual(CompactCardSelectionKind.GenericAttackFallback, genericFallback.Kind);
    AssertEqual(3, genericFallback.SelectedIndex);
    AssertEqual((byte)3, genericFallbackRecord.CardAttack);
    AssertEqual((byte)4, genericFallbackRecord.Mode);

    AssertTrue(CompactCardManager.HasAvailableNonModeFive(genericAttackEntries));
    AssertFalse(CompactCardManager.HasAvailableNonModeFive(new[]
    {
        CompactEntry(1, 1, 5),
        CompactEntry(1, 1, 5, flags: 0x80),
        CompactEntry(1, 1, 5),
        CompactEntry(1, 1, 5),
        CompactEntry(1, 1, 3, flags: 0x80)
    }));
}

static void PostDamageControllerGatesAndKo()
{
    var noHitTarget = OpponentRecord();
    noHitTarget.CurrentHp = 100;
    var noHit = PostDamageController.Apply(
        noHitTarget,
        new PostDamageInput { HitCount = 0, Rank = 4, Damage = 100, TargetSide = BattleSide.Opponent });
    AssertEqual(0x04, noHit.PresentationId);
    AssertEqual(100, noHitTarget.CurrentHp);

    var rankZeroTarget = OpponentRecord();
    rankZeroTarget.CurrentHp = 100;
    var rankZero = PostDamageController.Apply(
        rankZeroTarget,
        new PostDamageInput { HitCount = 1, Rank = 0, Damage = 100, TargetSide = BattleSide.Opponent });
    AssertEqual(0x07, rankZero.PresentationId);
    AssertEqual(100, rankZeroTarget.CurrentHp);

    var defeatedTarget = OpponentRecord();
    defeatedTarget.CurrentHp = 30;
    defeatedTarget.SlotFlags = 0x40;
    var defeated = PostDamageController.Apply(
        defeatedTarget,
        new PostDamageInput { HitCount = 1, Rank = 4, Damage = 30, TargetSide = BattleSide.Opponent });
    AssertTrue(defeated.Defeated);
    AssertEqual(0x02, defeated.PresentationId);
    AssertEqual(0, defeatedTarget.CurrentHp);
    AssertEqual(0, defeatedTarget.SlotFlags);
    AssertEqual(0x1E, defeatedTarget.CurrentEffectId);
}

static void PostDamageControllerSpecialCases()
{
    var protectedTarget = OpponentRecord();
    protectedTarget.CurrentHp = 100;
    var sideSkipped = PostDamageController.Apply(
        protectedTarget,
        new PostDamageInput
        {
            HitCount = 1,
            Rank = 4,
            Damage = 80,
            TargetSide = BattleSide.Opponent,
            SideSkipMode = DamageSideSkipMode.ProtectOpponentTarget
        });
    AssertTrue(sideSkipped.SideSkipProtected);
    AssertEqual(0x01, sideSkipped.PresentationId);
    AssertEqual(100, protectedTarget.CurrentHp);

    var ginyuTarget = OpponentRecord();
    ginyuTarget.CurrentHp = 20;
    ginyuTarget.SlotFlags = 0x40;
    var exception = PostDamageController.Apply(
        ginyuTarget,
        new PostDamageInput
        {
            HitCount = 1,
            Rank = 4,
            Damage = 999,
            TargetSide = BattleSide.Opponent,
            ScenarioId = 0x51,
            BodySwitchState = 1
        });
    AssertTrue(exception.OneHpExceptionApplied);
    AssertEqual(0x01, exception.PresentationId);
    AssertEqual(1, ginyuTarget.CurrentHp);
    AssertEqual(0x40, ginyuTarget.SlotFlags);
}

static void BattleResultStateExposesDamageBytes()
{
    var state = new BattleResultState(hitCount: 1, rank: 3, damage24: 0x123456, companion: 0x1AB);
    AssertEqual(1, state.HitCount);
    AssertEqual(3, state.Rank);
    AssertEqual((byte)0xAB, state.Companion);
    AssertEqual(0x123456, state.Damage24);
    AssertEqual((byte)0x56, state.DamageLow);
    AssertEqual((byte)0x34, state.DamageMid);
    AssertEqual((byte)0x12, state.DamageHigh);
    AssertEqual(0x3456, state.DamageLowWord);
    AssertTrue(state.HasDamage);

    var saturated = BattleResultState.FromDamage(0x1FFFFFF, hitCount: 1, rank: 4);
    AssertEqual(0xFFFFFF, saturated.Damage24);

    var negative = BattleResultState.FromDamage(-10, hitCount: -1, rank: -2);
    AssertEqual(0, negative.HitCount);
    AssertEqual(0, negative.Rank);
    AssertEqual(0, negative.Damage24);
    AssertFalse(negative.HasDamage);
}

static void EffectResultBranchSelectorMapsResultStateBranches()
{
    AssertEqual(0, EffectResultBranchSelector.SelectCommand08(new BattleResultState(hitCount: 0, rank: 4, damage24: 1)));
    AssertEqual(1, EffectResultBranchSelector.SelectCommand08(new BattleResultState(hitCount: 1, rank: 0, damage24: 1)));
    AssertEqual(1, EffectResultBranchSelector.SelectCommand08(new BattleResultState(hitCount: 1, rank: 1, damage24: 1)));
    AssertEqual(2, EffectResultBranchSelector.SelectCommand08(new BattleResultState(hitCount: 1, rank: 2, damage24: 1)));
    AssertEqual(3, EffectResultBranchSelector.SelectCommand08(new BattleResultState(hitCount: 1, rank: 3, damage24: 1)));

    AssertEqual(0, EffectResultBranchSelector.SelectCommand2E(new BattleResultState(hitCount: 0, rank: 4, damage24: 1)));
    AssertEqual(4, EffectResultBranchSelector.SelectCommand2E(new BattleResultState(hitCount: 1, rank: 0, damage24: 1)));
    AssertEqual(1, EffectResultBranchSelector.SelectCommand2E(new BattleResultState(hitCount: 1, rank: 1, damage24: 1)));
    AssertEqual(2, EffectResultBranchSelector.SelectCommand2E(new BattleResultState(hitCount: 1, rank: 2, damage24: 1)));
    AssertEqual(3, EffectResultBranchSelector.SelectCommand2E(new BattleResultState(hitCount: 1, rank: 3, damage24: 1)));
    AssertEqual(3, EffectResultBranchSelector.Select(0x2E, new BattleResultState(hitCount: 1, rank: 4, damage24: 1)));

    AssertTrue(EffectResultBranchSelector.IsFollowUpSuccessGateSkipped(0x48));
    AssertTrue(EffectResultBranchSelector.IsFollowUpSuccessGateSkipped(0x5F));
    AssertFalse(EffectResultBranchSelector.IsFollowUpSuccessGateSkipped(0x36));
}

static void EffectCommandDecoderValidatesCoverageRangeAndControlWidths()
{
    AssertTrue(EffectCommandDecoder.IsValidCommand(0x00));
    AssertTrue(EffectCommandDecoder.IsValidCommand(0x84));
    AssertFalse(EffectCommandDecoder.IsValidCommand(0x85));

    var command08 = EffectCommandDecoder.Decode(new byte[] { 0x08, 0x00, 0x04, 0x08, 0x0C });
    AssertEqual((byte)0x08, command08.CommandId);
    AssertEqual(EffectCommandCategory.Branch, command08.Category);
    AssertEqual(EffectCommandShape.FourWayInlineTable, command08.Shape);
    AssertEqual(5, command08.EncodedLength!.Value);
    AssertEqual(4, command08.OperandBytes.Count);

    var command11 = EffectCommandDecoder.Decode(new byte[] { 0x11, 0x02, 0x04, 0x06, 0x08 });
    AssertEqual(EffectCommandShape.FourWayInlineTable, command11.Shape);
    AssertEqual(5, command11.EncodedLength!.Value);

    var command2E = EffectCommandDecoder.Decode(new byte[] { 0x2E, 0x00, 0x02, 0x04, 0x06, 0x08 });
    AssertEqual(EffectCommandShape.FiveWayInlineTable, command2E.Shape);
    AssertEqual(6, command2E.EncodedLength!.Value);
    AssertEqual(5, command2E.OperandBytes.Count);

    var relative = EffectCommandDecoder.Decode(new byte[] { 0x37, 0x10 });
    AssertEqual(EffectCommandShape.RelativeSkipByte, relative.Shape);
    AssertEqual(2, relative.EncodedLength!.Value);

    var conditionalRelative = EffectCommandDecoder.Decode(new byte[] { 0x39, 0x03, 0x10 });
    AssertEqual(EffectCommandShape.ConditionalRelativeSkipByte, conditionalRelative.Shape);
    AssertEqual(3, conditionalRelative.EncodedLength!.Value);

    var absolute = EffectCommandDecoder.Decode(new byte[] { 0x84, 0x34, 0x12 });
    AssertEqual(EffectCommandShape.AbsoluteWord, absolute.Shape);
    AssertEqual(3, absolute.EncodedLength!.Value);

    var syncBranch = EffectCommandDecoder.Decode(new byte[] { 0x4C, 0x09, 0x34, 0x12 });
    AssertEqual(EffectCommandShape.SyncTokenAbsoluteWord, syncBranch.Shape);
    AssertEqual(4, syncBranch.EncodedLength!.Value);

    foreach (var commandId in new byte[] { 0x1B, 0x21, 0x23, 0x29, 0x2A, 0x40, 0x50, 0x51, 0x54, 0x56, 0x57, 0x58, 0x6E, 0x6F, 0x7A })
    {
        var impact = EffectCommandDecoder.Decode(new[] { commandId });
        AssertEqual(EffectCommandCategory.Impact, impact.Category);
        AssertEqual(EffectCommandShape.NoOperand, impact.Shape);
        AssertEqual(1, impact.EncodedLength!.Value);
    }

    foreach (var commandId in new byte[] { 0x3D, 0x47, 0x59, 0x63 })
    {
        var battleSlot = EffectCommandDecoder.Decode(new[] { commandId });
        AssertEqual(EffectCommandCategory.BattleSlot, battleSlot.Category);
        AssertEqual(EffectCommandShape.NoOperand, battleSlot.Shape);
        AssertEqual(1, battleSlot.EncodedLength!.Value);
    }

    foreach (var commandId in new byte[] { 0x27, 0x34, 0x52, 0x55, 0x5A, 0x5B })
    {
        var impact = EffectCommandDecoder.Decode(new[] { commandId, (byte)0x04, (byte)0x02 });
        AssertEqual(EffectCommandCategory.Impact, impact.Category);
        AssertEqual(EffectCommandShape.TwoByteOperand, impact.Shape);
        AssertEqual(3, impact.EncodedLength!.Value);
    }

    foreach (var commandId in new byte[] { 0x1C, 0x22, 0x28, 0x35, 0x3E })
    {
        var impact = EffectCommandDecoder.Decode(new[] { commandId, (byte)0x04 });
        AssertEqual(EffectCommandCategory.Impact, impact.Category);
        AssertEqual(EffectCommandShape.OneByteOperand, impact.Shape);
        AssertEqual(2, impact.EncodedLength!.Value);
    }

    foreach (var commandId in new byte[] { 0x02, 0x07, 0x7E, 0x7F, 0x80, 0x81 })
    {
        var movement = EffectCommandDecoder.Decode(new[] { commandId, (byte)0x40, (byte)0x30 });
        AssertEqual(EffectCommandCategory.Movement, movement.Category);
        AssertEqual(EffectCommandShape.TwoByteOperand, movement.Shape);
        AssertEqual(3, movement.EncodedLength!.Value);
    }

    foreach (var commandId in new byte[] { 0x2F, 0x30 })
    {
        var movement = EffectCommandDecoder.Decode(new[] { commandId, (byte)0x04 });
        AssertEqual(EffectCommandCategory.Movement, movement.Category);
        AssertEqual(EffectCommandShape.OneByteOperand, movement.Shape);
        AssertEqual(2, movement.EncodedLength!.Value);
    }

    var sharedAnimationMask = EffectCommandDecoder.Decode(new byte[] { 0x82, 0xA5 });
    AssertEqual(EffectCommandCategory.Video, sharedAnimationMask.Category);
    AssertEqual(EffectCommandShape.OneByteOperand, sharedAnimationMask.Shape);
    AssertEqual(2, sharedAnimationMask.EncodedLength!.Value);
    AssertThrows<ArgumentException>(() => EffectCommandDecoder.Decode(new byte[] { 0x82 }));

    AssertThrows<ArgumentOutOfRangeException>(() => EffectCommandDecoder.Decode(new byte[] { 0x85 }));
    AssertThrows<ArgumentException>(() => EffectCommandDecoder.Decode(new byte[] { 0x2E, 0x01, 0x02 }));
}

static void EffectVmActorMovementScalesVectorsAndCarriesSubpixelState()
{
    var state = new EffectVmControlState
    {
        MovementScale14C8 = 0x03,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorSubpixelX2E = 0xF0
    };

    EffectVmActorMovement.ScaleRawVector(0x0100, state);
    AssertEqual(0x30, state.ScaledVectorDelta14C9);
    AssertEqual(0, state.ScaledVectorDelta14CA);
    AssertEqual(0, state.ScaledVectorDelta14CB);
    AssertEqual(0x0030, state.ScaledVectorDeltaWord14C9);
    AssertEqual(0, state.ScaledVectorDeltaWord14CA);

    EffectVmActorMovement.AddXDelta(state);
    AssertEqual(0x20, state.CurrentActorSubpixelX2E);
    AssertEqual(0x0101, state.CurrentActorPositionX24);

    EffectVmActorMovement.SubtractXDelta(state);
    AssertEqual(0xF0, state.CurrentActorSubpixelX2E);
    AssertEqual(0x0100, state.CurrentActorPositionX24);

    state.MovementScale14C8 = 0x10;
    EffectVmActorMovement.ScaleRawVector(0x0400, state);
    AssertEqual(0, state.ScaledVectorDelta14C9);
    AssertEqual(0x04, state.ScaledVectorDelta14CA);
    AssertEqual(0, state.ScaledVectorDelta14CB);
    AssertFalse(EffectVmActorMovement.MultiplyThresholdReached(state.ScaledVectorDeltaWord14C9, 0x0B, 0x30));
    AssertTrue(EffectVmActorMovement.MultiplyThresholdReached(state.ScaledVectorDeltaWord14C9, 0x0C, 0x30));
}

static void EffectVmMovementExecutorRunsTimedVectorCommands()
{
    var state = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0040,
        CurrentActorFlags32 = 0
    };

    var wait = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x02, 0x40, 0x30 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, wait.Outcome);
    AssertFalse(wait.ContinuesSameTick);
    AssertEqual(0, wait.NextCursor!.Value);
    AssertEqual(3, wait.EncodedLength);
    AssertEqual(1, state.ActorCommandTimer2B);
    AssertEqual(0x0104, state.CurrentActorPositionX24);
    AssertEqual(0x0040, state.CurrentActorPositionY26);
    AssertEqual(0, state.CurrentActorSubpixelX2E);
    AssertEqual(0, state.CurrentActorSubpixelY2F);
    AssertEqual(0, state.ScaledVectorDelta14C9);
    AssertEqual(0x04, state.ScaledVectorDelta14CA);
    AssertEqual(0, state.ScaledVectorDelta14CB);

    state.ActorCommandTimer2B = 0x0B;
    var complete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x02, 0x40, 0x30 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, complete.Outcome);
    AssertEqual(3, complete.NextCursor!.Value);
    AssertEqual(3, complete.EncodedLength);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(0x0108, state.CurrentActorPositionX24);

    var mirroredState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorFlags32 = 0
    };

    var mirroredWait = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x07, 0x40, 0xA0 }, 0, mirroredState);
    AssertEqual(EffectVmCommandOutcome.Waiting, mirroredWait.Outcome);
    AssertEqual(0, mirroredWait.NextCursor!.Value);
    AssertEqual(1, mirroredState.ActorCommandTimer2B);
    AssertEqual(0x00FC, mirroredState.CurrentActorPositionX24);
}

static void EffectVmMovementExecutorRunsYSettleCommands()
{
    var settleState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050
    };

    var settleWait = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x09, 0x40, 0x30 }, 0, settleState);
    AssertEqual(EffectVmCommandOutcome.Waiting, settleWait.Outcome);
    AssertEqual(0, settleWait.NextCursor!.Value);
    AssertEqual(1, settleState.ActorCommandTimer2B);
    AssertEqual(0x0100, settleState.CurrentActorPositionX24);
    AssertEqual(0x004C, settleState.CurrentActorPositionY26);
    AssertEqual(0, settleState.CurrentActorSubpixelY2F);
    AssertEqual(0, settleState.ScaledVectorDelta14C9);
    AssertEqual(0x04, settleState.ScaledVectorDelta14CA);
    AssertEqual(0, settleState.ScaledVectorDelta14CB);

    settleState.ActorCommandTimer2B = 0x0B;
    var settleComplete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x09, 0x40, 0x30 }, 0, settleState);
    AssertEqual(EffectVmCommandOutcome.Advanced, settleComplete.Outcome);
    AssertEqual(3, settleComplete.NextCursor!.Value);
    AssertEqual(0, settleState.ActorCommandTimer2B);
    AssertEqual(0x0100, settleState.CurrentActorPositionX24);
    AssertEqual(0x0048, settleState.CurrentActorPositionY26);

    var stagedState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0200,
        CurrentActorPositionY26 = 0x0050,
        StagedDisplay1486Y = 0xAAAA
    };

    var stagedWait = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x60, 0x30, 0x80 }, 0, stagedState);
    AssertEqual(EffectVmCommandOutcome.Waiting, stagedWait.Outcome);
    AssertEqual(1, stagedState.ActorCommandTimer2B);
    AssertEqual(0x0200, stagedState.CurrentActorPositionX24);
    AssertEqual(0x004D, stagedState.CurrentActorPositionY26);
    AssertEqual(0x0055, stagedState.StagedDisplay1486Y);

    stagedState.ActorCommandTimer2B = 0x2A;
    stagedState.StagedDisplay1486Y = 0xBBBB;
    var stagedComplete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x60, 0x30, 0x80 }, 0, stagedState);
    AssertEqual(EffectVmCommandOutcome.Advanced, stagedComplete.Outcome);
    AssertEqual(3, stagedComplete.NextCursor!.Value);
    AssertEqual(0, stagedState.ActorCommandTimer2B);
    AssertEqual(0x004A, stagedState.CurrentActorPositionY26);
    AssertEqual(0x0052, stagedState.StagedDisplay1486Y);
}

static void EffectVmMovementExecutorRunsSharedVectorCommands()
{
    var currentFlagState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0x40
    };

    var command16 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x16, 0x40, 0x30 }, 0, currentFlagState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command16.Outcome);
    AssertEqual(0, command16.NextCursor!.Value);
    AssertEqual(1, currentFlagState.ActorCommandTimer2B);
    AssertEqual(0x00FC, currentFlagState.CurrentActorPositionX24);
    AssertEqual(0x004F, currentFlagState.CurrentActorPositionY26);

    currentFlagState.ActorCommandTimer2B = 0x0B;
    var command16Complete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x16, 0x40, 0x30 }, 0, currentFlagState);
    AssertEqual(EffectVmCommandOutcome.Advanced, command16Complete.Outcome);
    AssertEqual(3, command16Complete.NextCursor!.Value);
    AssertEqual(0, currentFlagState.ActorCommandTimer2B);
    AssertEqual(0x00F8, currentFlagState.CurrentActorPositionX24);
    AssertEqual(0x004E, currentFlagState.CurrentActorPositionY26);

    var mirroredState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command17 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x17, 0x40, 0xA0 }, 0, mirroredState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command17.Outcome);
    AssertEqual(1, mirroredState.ActorCommandTimer2B);
    AssertEqual(0x00FC, mirroredState.CurrentActorPositionX24);
    AssertEqual(0x004F, mirroredState.CurrentActorPositionY26);

    var command5DState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0x40
    };

    var command5D = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x5D, 0x20, 0xA0 }, 0, command5DState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command5D.Outcome);
    AssertEqual(1, command5DState.ActorCommandTimer2B);
    AssertEqual(0x00FE, command5DState.CurrentActorPositionX24);
    AssertEqual(0x0051, command5DState.CurrentActorPositionY26);

    var command5EState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command5E = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x5E, 0x20, 0xA0 }, 0, command5EState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command5E.Outcome);
    AssertEqual(1, command5EState.ActorCommandTimer2B);
    AssertEqual(0x00FE, command5EState.CurrentActorPositionX24);
    AssertEqual(0x0051, command5EState.CurrentActorPositionY26);
}

static void EffectVmMovementExecutorRunsOperandSelectedVectorCommands()
{
    var subtractPrestepState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command25 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x25, 0x20, 0xA0 }, 0, subtractPrestepState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command25.Outcome);
    AssertEqual(1, subtractPrestepState.ActorCommandTimer2B);
    AssertEqual(0x00FE, subtractPrestepState.CurrentActorPositionX24);
    AssertEqual(0x004E, subtractPrestepState.CurrentActorPositionY26);

    var addClampState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x006F,
        CurrentActorFlags32 = 0
    };

    var command26 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x26, 0x20, 0xA0 }, 0, addClampState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command26.Outcome);
    AssertEqual(1, addClampState.ActorCommandTimer2B);
    AssertEqual(0x00FE, addClampState.CurrentActorPositionX24);
    AssertEqual(0x0070, addClampState.CurrentActorPositionY26);

    var shiftedAddState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command41 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x41, 0x20, 0xA0 }, 0, shiftedAddState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command41.Outcome);
    AssertEqual(1, shiftedAddState.ActorCommandTimer2B);
    AssertEqual(0x00FE, shiftedAddState.CurrentActorPositionX24);
    AssertEqual(0x0051, shiftedAddState.CurrentActorPositionY26);
}

static void EffectVmMovementExecutorRunsGuardedAndClampedMovementCommands()
{
    var lowEffectWaitingState = new EffectVmControlState
    {
        CurrentEffectIdB7 = 0x20,
        RangeValue17E5 = 0x0128,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050
    };

    var command19Wait = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x19, 0x20, 0xA0 }, 0, lowEffectWaitingState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command19Wait.Outcome);
    AssertEqual(1, lowEffectWaitingState.ActorCommandTimer2B);
    AssertEqual(0x0100, lowEffectWaitingState.CurrentActorPositionX24);
    AssertEqual(0x0052, lowEffectWaitingState.CurrentActorPositionY26);

    var lowEffectClampState = new EffectVmControlState
    {
        CurrentEffectIdB7 = 0x01,
        RangeValue17E5 = 0x0128,
        ActorCommandTimer2B = 0x44,
        CurrentActorPositionY26 = 0x006F
    };

    var command19Clamp = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x19, 0x20, 0xA0 }, 0, lowEffectClampState);
    AssertEqual(EffectVmCommandOutcome.Advanced, command19Clamp.Outcome);
    AssertEqual(3, command19Clamp.NextCursor!.Value);
    AssertEqual(0, lowEffectClampState.ActorCommandTimer2B);
    AssertEqual(0x0070, lowEffectClampState.CurrentActorPositionY26);

    var guardedCurrentAddClamp = new EffectVmControlState
    {
        SideState17D2 = 0,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0070,
        CurrentActorFlags32 = 0x40
    };

    var command1DAdd = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x1D, 0x20, 0xA0 }, 0, guardedCurrentAddClamp);
    AssertEqual(EffectVmCommandOutcome.Waiting, command1DAdd.Outcome);
    AssertEqual(1, guardedCurrentAddClamp.ActorCommandTimer2B);
    AssertEqual(0x00FE, guardedCurrentAddClamp.CurrentActorPositionX24);
    AssertEqual(0x0070, guardedCurrentAddClamp.CurrentActorPositionY26);

    var guardedCurrentSubtract = new EffectVmControlState
    {
        SideState17D2 = 1,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command1DSubtract = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x1D, 0x20, 0xA0 }, 0, guardedCurrentSubtract);
    AssertEqual(EffectVmCommandOutcome.Waiting, command1DSubtract.Outcome);
    AssertEqual(1, guardedCurrentSubtract.ActorCommandTimer2B);
    AssertEqual(0x0102, guardedCurrentSubtract.CurrentActorPositionX24);
    AssertEqual(0x004F, guardedCurrentSubtract.CurrentActorPositionY26);

    var guardedMirroredAdd = new EffectVmControlState
    {
        SideState17D2 = 0,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command1EAdd = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x1E, 0x20, 0xA0 }, 0, guardedMirroredAdd);
    AssertEqual(EffectVmCommandOutcome.Waiting, command1EAdd.Outcome);
    AssertEqual(1, guardedMirroredAdd.ActorCommandTimer2B);
    AssertEqual(0x00FE, guardedMirroredAdd.CurrentActorPositionX24);
    AssertEqual(0x0051, guardedMirroredAdd.CurrentActorPositionY26);

    var guardedMirroredSubtract = new EffectVmControlState
    {
        SideState17D2 = 1,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0
    };

    var command1ESubtract = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x1E, 0x20, 0xA0 }, 0, guardedMirroredSubtract);
    AssertEqual(EffectVmCommandOutcome.Waiting, command1ESubtract.Outcome);
    AssertEqual(1, guardedMirroredSubtract.ActorCommandTimer2B);
    AssertEqual(0x00FE, guardedMirroredSubtract.CurrentActorPositionX24);
    AssertEqual(0x004F, guardedMirroredSubtract.CurrentActorPositionY26);
}

static void EffectVmMovementExecutorRunsExtendedVectorAliases()
{
    var alias45 = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0x40
    };

    var command45 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x45, 0x20, 0xA0 }, 0, alias45);
    AssertEqual(EffectVmCommandOutcome.Waiting, command45.Outcome);
    AssertEqual(0, command45.NextCursor!.Value);
    AssertEqual(1, alias45.ActorCommandTimer2B);
    AssertEqual(0x0102, alias45.CurrentActorPositionX24);
    AssertEqual(0x004F, alias45.CurrentActorPositionY26);
    AssertEqual(0, alias45.CurrentActorSubpixelX2E);
    AssertEqual(0, alias45.CurrentActorSubpixelY2F);

    var alias80 = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0x40
    };

    var command80 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x80, 0x20, 0xA0 }, 0, alias80);
    AssertEqual(EffectVmCommandOutcome.Waiting, command80.Outcome);
    AssertEqual(alias45.ActorCommandTimer2B, alias80.ActorCommandTimer2B);
    AssertEqual(alias45.CurrentActorPositionX24, alias80.CurrentActorPositionX24);
    AssertEqual(alias45.CurrentActorPositionY26, alias80.CurrentActorPositionY26);
    AssertEqual(alias45.CurrentActorSubpixelX2E, alias80.CurrentActorSubpixelX2E);
    AssertEqual(alias45.CurrentActorSubpixelY2F, alias80.CurrentActorSubpixelY2F);

    var command7CState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0200,
        CurrentActorPositionY26 = 0x0060,
        CurrentActorFlags32 = 0x40
    };

    var command7C = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x7C, 0x20, 0xE0 }, 0, command7CState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command7C.Outcome);
    AssertEqual(1, command7CState.ActorCommandTimer2B);
    AssertEqual(0x0202, command7CState.CurrentActorPositionX24);
    AssertEqual(0x005F, command7CState.CurrentActorPositionY26);

    var command7DState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0200,
        CurrentActorPositionY26 = 0x0060
    };

    var command7D = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x7D, 0x20, 0xE0 }, 0, command7DState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command7D.Outcome);
    AssertEqual(1, command7DState.ActorCommandTimer2B);
    AssertEqual(0x01FE, command7DState.CurrentActorPositionX24);
    AssertEqual(0x005F, command7DState.CurrentActorPositionY26);

    var command7EState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050
    };

    var command7E = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x7E, 0x20, 0xA0 }, 0, command7EState);
    AssertEqual(EffectVmCommandOutcome.Waiting, command7E.Outcome);
    AssertEqual(1, command7EState.ActorCommandTimer2B);
    AssertEqual(0x00FE, command7EState.CurrentActorPositionX24);
    AssertEqual(0x0051, command7EState.CurrentActorPositionY26);

    var command7FState = new EffectVmControlState
    {
        ActorCommandTimer2B = 0x1B,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorFlags32 = 0x40
    };

    var command7F = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x7F, 0x80, 0xE0 }, 0, command7FState);
    AssertEqual(EffectVmCommandOutcome.Advanced, command7F.Outcome);
    AssertEqual(3, command7F.NextCursor!.Value);
    AssertEqual(0, command7FState.ActorCommandTimer2B);
    AssertEqual(0x0108, command7FState.CurrentActorPositionX24);

    var command81State = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100,
        CurrentActorFlags32 = 0x40
    };

    var command81 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x81, 0x30, 0x80 }, 0, command81State);
    AssertEqual(EffectVmCommandOutcome.Waiting, command81.Outcome);
    AssertEqual(1, command81State.ActorCommandTimer2B);
    AssertEqual(0x0103, command81State.CurrentActorPositionX24);
}

static void EffectVmMovementExecutorRunsWobbleWaits()
{
    var horizontalState = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0100
    };

    var horizontal1 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x2F, 0x05 }, 0, horizontalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, horizontal1.Outcome);
    AssertEqual(0, horizontal1.NextCursor!.Value);
    AssertEqual(2, horizontal1.EncodedLength);
    AssertEqual(1, horizontalState.ActorCommandTimer2B);
    AssertEqual(0x0102, horizontalState.CurrentActorPositionX24);

    var horizontal2 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x2F, 0x05 }, 0, horizontalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, horizontal2.Outcome);
    AssertEqual(2, horizontalState.ActorCommandTimer2B);
    AssertEqual(0x0102, horizontalState.CurrentActorPositionX24);

    var horizontal3 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x2F, 0x05 }, 0, horizontalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, horizontal3.Outcome);
    AssertEqual(3, horizontalState.ActorCommandTimer2B);
    AssertEqual(0x0100, horizontalState.CurrentActorPositionX24);

    horizontalState.ActorCommandTimer2B = 4;
    var horizontalComplete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x2F, 0x05 }, 0, horizontalState);
    AssertEqual(EffectVmCommandOutcome.Advanced, horizontalComplete.Outcome);
    AssertEqual(2, horizontalComplete.NextCursor!.Value);
    AssertEqual(0, horizontalState.ActorCommandTimer2B);
    AssertEqual(0x0100, horizontalState.CurrentActorPositionX24);

    var verticalState = new EffectVmControlState
    {
        CurrentActorPositionY26 = 0x0050
    };

    var vertical1 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x06 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, vertical1.Outcome);
    AssertEqual(1, verticalState.ActorCommandTimer2B);
    AssertEqual(0x0050, verticalState.CurrentActorPositionY26);

    var vertical2 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x06 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, vertical2.Outcome);
    AssertEqual(2, verticalState.ActorCommandTimer2B);
    AssertEqual(0x004F, verticalState.CurrentActorPositionY26);

    var vertical3 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x06 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, vertical3.Outcome);
    AssertEqual(3, verticalState.ActorCommandTimer2B);
    AssertEqual(0x004E, verticalState.CurrentActorPositionY26);

    var vertical4 = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x06 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, vertical4.Outcome);
    AssertEqual(4, verticalState.ActorCommandTimer2B);
    AssertEqual(0x004E, verticalState.CurrentActorPositionY26);

    verticalState.ActorCommandTimer2B = 5;
    var verticalNegative = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x08 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Waiting, verticalNegative.Outcome);
    AssertEqual(6, verticalState.ActorCommandTimer2B);
    AssertEqual(0x004F, verticalState.CurrentActorPositionY26);

    verticalState.ActorCommandTimer2B = 5;
    var verticalComplete = EffectVmMovementCommandExecutor.Execute(new byte[] { 0x30, 0x06 }, 0, verticalState);
    AssertEqual(EffectVmCommandOutcome.Advanced, verticalComplete.Outcome);
    AssertEqual(2, verticalComplete.NextCursor!.Value);
    AssertEqual(0, verticalState.ActorCommandTimer2B);
    AssertEqual(0x004F, verticalState.CurrentActorPositionY26);
}

static void EffectVmImpactExecutorRunsSharedObjectCommands()
{
    var state = new EffectVmControlState
    {
        State01E7 = 0,
        SharedImpactObjectPhase1547 = 0x55,
        LastPresentationHelperId = 0x99
    };

    var start = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x23 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, start.Outcome);
    AssertEqual(1, start.NextCursor!.Value);
    AssertEqual(1, start.EncodedLength);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SharedImpactObjectPhase1547);
    AssertEqual(0x1F, state.LastPresentationHelperId);

    var wait = EffectVmControlCommandExecutor.Execute(new byte[] { 0x24 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, wait.Outcome);

    state.State01E7 = 0x04;
    state.SharedImpactObjectPhase1547 = 0x44;
    var alternateStart = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x23 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, alternateStart.Outcome);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SharedImpactObjectPhase1547);
    AssertEqual(0x20, state.LastPresentationHelperId);

    state.SharedImpactObjectSubstate1548 = 0x77;
    var startImpact = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x40 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, startImpact.Outcome);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SharedImpactObjectSubstate1548);

    state.SharedImpactObjectState1546 = 0x01;
    var releasedWait = EffectVmControlCommandExecutor.Execute(new byte[] { 0x24 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, releasedWait.Outcome);
    AssertEqual(1, releasedWait.NextCursor!.Value);
}

static void EffectVmImpactExecutorRunsClearAndBackupCommands()
{
    var state = new EffectVmControlState
    {
        EffectPhaseB0 = 0xFF,
        SharedImpactObjectState1546 = 0x80,
        SharedImpactObjectPhase1547 = 0x12,
        SharedImpactObjectSubstate1548 = 0x34,
        SideLaneDisplayLatch1551 = 0x56,
        SideLaneGroupRoot1558 = 0x80,
        SideLaneGroupRoot1560 = 0x81,
        MirroredDisplayGroupRoot1568 = 0x82,
        DisplayTimerRoot1570 = 0x83
    };

    var clear = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x29 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, clear.Outcome);
    AssertEqual(1, clear.NextCursor!.Value);
    AssertEqual(0xFD, state.EffectPhaseB0);
    AssertEqual(0, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SideLaneGroupRoot1558);
    AssertEqual(0, state.SideLaneGroupRoot1560);
    AssertEqual(0, state.MirroredDisplayGroupRoot1568);
    AssertEqual(0x12, state.SharedImpactObjectPhase1547);
    AssertEqual(0x34, state.SharedImpactObjectSubstate1548);
    AssertEqual(0x56, state.SideLaneDisplayLatch1551);
    AssertEqual(0x83, state.DisplayTimerRoot1570);

    state.EffectPhaseB0 = 0x02;
    state.SharedImpactObjectState1546 = 0x80;
    state.SideLaneGroupRoot1558 = 1;
    state.SideLaneGroupRoot1560 = 2;
    state.MirroredDisplayGroupRoot1568 = 3;
    EffectVmImpactCommandExecutor.ClearSharedImpactRoots(state);
    AssertEqual(0x02, state.EffectPhaseB0);
    AssertEqual(0, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SideLaneGroupRoot1558);
    AssertEqual(0, state.SideLaneGroupRoot1560);
    AssertEqual(0, state.MirroredDisplayGroupRoot1568);

    state.ImpactTier1540 = 0x2A;
    state.ImpactLane1541 = 0x03;
    state.SharedImpactObjectState1546 = 0x80;
    state.SharedImpactObjectSubstate1548 = 0x44;
    state.SideLaneDisplayLatch1551 = 0x55;
    state.SideLaneGroupRoot1558 = 0x66;
    state.DisplayTimerRoot1570 = 0x77;
    state.LastImpactTier1502 = 0x11;
    state.LastImpactTier1503 = 0x22;
    state.LastImpactTier1504 = 0x33;
    state.LastImpactTier1505 = 0x44;

    var save = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x6E }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, save.Outcome);
    AssertEqual(0x2A, state.ImpactBackupTier1542);
    AssertEqual(0x03, state.ImpactBackupLane1543);
    AssertEqual(0x80, state.ImpactBackupSharedObject1544);
    AssertEqual(0x11, state.ImpactBackupLastTier1502_1545);

    state.ImpactTier1540 = 0x01;
    state.ImpactLane1541 = 0x02;
    state.SharedImpactObjectState1546 = 0x03;
    state.LastImpactTier1502 = 0x04;
    state.LastImpactTier1503 = 0xAA;
    state.LastImpactTier1504 = 0xBB;
    state.LastImpactTier1505 = 0xCC;
    state.SharedImpactObjectSubstate1548 = 0x99;
    state.SideLaneDisplayLatch1551 = 0x98;
    state.SideLaneGroupRoot1558 = 0x97;
    state.DisplayTimerRoot1570 = 0x96;

    var restore = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x6F }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, restore.Outcome);
    AssertEqual(0x2A, state.ImpactTier1540);
    AssertEqual(0x03, state.ImpactLane1541);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x11, state.LastImpactTier1502);
    AssertEqual(0xAA, state.LastImpactTier1503);
    AssertEqual(0xBB, state.LastImpactTier1504);
    AssertEqual(0xCC, state.LastImpactTier1505);
    AssertEqual(0x99, state.SharedImpactObjectSubstate1548);
    AssertEqual(0x98, state.SideLaneDisplayLatch1551);
    AssertEqual(0x97, state.SideLaneGroupRoot1558);
    AssertEqual(0x96, state.DisplayTimerRoot1570);

    state.ImpactTier1540 = 0x55;
    state.ImpactLane1541 = 0x66;
    state.SharedImpactObjectState1546 = 0x00;
    state.LastImpactTier1502 = 0x77;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x6E }, 0, state);
    state.ImpactTier1540 = 0;
    state.ImpactLane1541 = 0;
    state.SharedImpactObjectState1546 = 0x80;
    state.LastImpactTier1502 = 0;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x6F }, 0, state);
    AssertEqual(0x55, state.ImpactTier1540);
    AssertEqual(0x66, state.ImpactLane1541);
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x77, state.LastImpactTier1502);
}

static void EffectVmImpactExecutorPublishesAuxiliaryRequestCommand()
{
    var state = new EffectVmControlState
    {
        AuxiliaryRequestActorState20 = 0x23,
        AuxiliaryRequestId121B = 0xAA,
        AuxiliaryRequestClass121C = 0xBB,
        AuxiliaryRequestCompanion121E = 0xCC,
        AuxiliaryRequestStage15E8 = 0xDD,
        AuxiliaryRequestBankContext24 = 0xEE,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    AssertEqual(128, EffectVmImpactCommandExecutor.AuxiliaryRequestIdsByActorState20.Length);

    var request = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1B }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, request.Outcome);
    AssertFalse(request.ContinuesSameTick);
    AssertEqual(1, request.NextCursor!.Value);
    AssertEqual(1, request.EncodedLength);
    AssertEqual(0x03, state.AuxiliaryRequestId121B);
    AssertEqual(0x82, state.AuxiliaryRequestClass121C);
    AssertEqual(0x04, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x02, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x8C, state.AuxiliaryRequestBankContext24);

    state.AuxiliaryRequestActorState20 = 0xA3;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1B }, 0, state);
    AssertEqual(0x03, state.AuxiliaryRequestId121B);

    state.AuxiliaryRequestActorState20 = 0x04;
    state.AuxiliaryRequestId121B = 0x31;
    state.AuxiliaryRequestClass121C = 0x32;
    state.AuxiliaryRequestCompanion121E = 0x33;
    state.AuxiliaryRequestStage15E8 = 0x34;
    state.AuxiliaryRequestBankContext24 = 0x35;

    var skipped = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1B }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, skipped.Outcome);
    AssertEqual(0x31, state.AuxiliaryRequestId121B);
    AssertEqual(0x32, state.AuxiliaryRequestClass121C);
    AssertEqual(0x33, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x02, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x35, state.AuxiliaryRequestBankContext24);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorRoutesStrongResultCommand()
{
    var state = new EffectVmControlState
    {
        StrongResultRank14CD = 0x03,
        State01E7 = 0,
        CurrentEffectIdB7 = 0x01,
        AuxiliaryRequestId121B = 0x11,
        AuxiliaryRequestClass121C = 0x22,
        AuxiliaryRequestCompanion121E = 0x33,
        AuxiliaryRequestStage15E8 = 0x44,
        AuxiliaryRequestBankContext24 = 0x55,
        StrongResultPhase1425 = 0x66,
        StrongResultPhase1465 = 0x77,
        CurrentActorStreamSubstate33 = 0x88,
        CurrentActorStreamCursor3536 = 0x9999,
        ActorCommandTimer2B = 0xAA
    };

    AssertEqual(8, EffectVmImpactCommandExecutor.Command1CGroupAEffectIds.Length);
    AssertEqual(2, EffectVmImpactCommandExecutor.Command1CGroupBEffectIds.Length);
    AssertEqual(8, EffectVmImpactCommandExecutor.Command1CGroupBRequestIdsByFlags01E7.Length);

    var nonRank4 = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x01 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, nonRank4.Outcome);
    AssertEqual(2, nonRank4.NextCursor!.Value);
    AssertEqual(2, nonRank4.EncodedLength);
    AssertEqual(0x11, state.AuxiliaryRequestId121B);
    AssertEqual(0x22, state.AuxiliaryRequestClass121C);
    AssertEqual(0x33, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x44, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x55, state.AuxiliaryRequestBankContext24);
    AssertEqual(0x66, state.StrongResultPhase1425);
    AssertEqual(0x77, state.StrongResultPhase1465);
    AssertEqual(0x88, state.CurrentActorStreamSubstate33);
    AssertEqual(0x9999, state.CurrentActorStreamCursor3536);
    AssertEqual(0xAA, state.ActorCommandTimer2B);

    state.StrongResultRank14CD = 0x04;
    state.State01E7 = 0x80;
    var bypass = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x00 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, bypass.Outcome);
    AssertTrue(!bypass.ContinuesSameTick);
    AssertEqual(0, bypass.NextCursor!.Value);
    AssertEqual(0x11, state.AuxiliaryRequestId121B);
    AssertEqual(0x22, state.AuxiliaryRequestClass121C);
    AssertEqual(0x33, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x44, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x55, state.AuxiliaryRequestBankContext24);
    AssertEqual(0x02, state.StrongResultPhase1425);
    AssertEqual(0x02, state.StrongResultPhase1465);
    AssertEqual(0x02, state.CurrentActorStreamSubstate33);
    AssertEqual(0, state.CurrentActorStreamCursor3536);
    AssertEqual(0, state.ActorCommandTimer2B);

    state.State01E7 = 0x01;
    state.CurrentEffectIdB7 = 0x01;
    state.ActorCommandTimer2B = 0x99;
    var groupASet = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x01 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, groupASet.Outcome);
    AssertEqual(0, groupASet.NextCursor!.Value);
    AssertEqual(0x85, state.AuxiliaryRequestId121B);
    AssertEqual(0x04, state.AuxiliaryRequestClass121C);
    AssertEqual(0x04, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x02, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x8C, state.AuxiliaryRequestBankContext24);
    AssertEqual(0x03, state.CurrentActorStreamSubstate33);
    AssertEqual(0, state.ActorCommandTimer2B);

    state.State01E7 = 0x00;
    state.CurrentEffectIdB7 = 0x04;
    var groupAClear = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x02 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, groupAClear.Outcome);
    AssertEqual(2, groupAClear.NextCursor!.Value);
    AssertEqual(0x86, state.AuxiliaryRequestId121B);
    AssertEqual(0x04, state.AuxiliaryRequestClass121C);

    state.State01E7 = 0x05;
    state.CurrentEffectIdB7 = 0x03;
    state.StrongResultSelector2F = 0x01;
    var groupB = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x0C }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, groupB.Outcome);
    AssertEqual(0x0C, groupB.NextCursor!.Value);
    AssertEqual(0x82, state.AuxiliaryRequestId121B);
    AssertEqual(0x06, state.AuxiliaryRequestClass121C);
    AssertEqual(0x04, state.AuxiliaryRequestCompanion121E);
    AssertEqual(0x02, state.AuxiliaryRequestStage15E8);
    AssertEqual(0x8C, state.AuxiliaryRequestBankContext24);
    AssertEqual(0x02, state.StrongResultPhase1425);
    AssertEqual(0x02, state.StrongResultPhase1465);

    state.State01E7 = 0x07;
    state.CurrentEffectIdB7 = 0x08;
    state.StrongResultSelector2F = 0x00;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x02 }, 0, state);
    AssertEqual(0x80, state.AuxiliaryRequestId121B);
    AssertEqual(0x05, state.AuxiliaryRequestClass121C);

    state.State01E7 = 0x00;
    state.CurrentEffectIdB7 = 0x09;
    state.AuxiliaryRequestId121B = 0x41;
    state.AuxiliaryRequestClass121C = 0x42;
    state.StrongResultPhase1425 = 0x43;
    state.StrongResultPhase1465 = 0x44;
    state.CurrentActorStreamSubstate33 = 0x45;
    var unsupported = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x1C, 0x01 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, unsupported.Outcome);
    AssertEqual(2, unsupported.NextCursor!.Value);
    AssertEqual(0x41, state.AuxiliaryRequestId121B);
    AssertEqual(0x42, state.AuxiliaryRequestClass121C);
    AssertEqual(0x43, state.StrongResultPhase1425);
    AssertEqual(0x44, state.StrongResultPhase1465);
    AssertEqual(0x45, state.CurrentActorStreamSubstate33);
}

static void EffectVmImpactExecutorSeedsDisplayTimers()
{
    var state = new EffectVmControlState
    {
        DisplayTimerRoot1570 = 0x80,
        ImpactTier1540 = 0x44,
        ImpactLane1541 = 0x03,
        SharedImpactObjectState1546 = 0x80,
        SharedImpactObjectSubstate1548 = 0x55,
        LastImpactTier1502 = 0x11,
        LastImpactTier1503 = 0x22,
        LastImpactTier1504 = 0x33,
        LastImpactTier1505 = 0x44
    };

    for (var index = 0; index < EffectVmControlState.DisplayTimerRecordCount; index++)
    {
        state.DisplayTimerRecordTimers1571[index] = 0xEE;
        state.DisplayTimerRecordPositionA1572[index] = 0x1000 + index;
        state.DisplayTimerRecordPositionB1574[index] = 0x2000 + index;
    }

    var seed = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x2A }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, seed.Outcome);
    AssertTrue(seed.ContinuesSameTick);
    AssertEqual(1, seed.NextCursor!.Value);
    AssertEqual(1, seed.EncodedLength);

    var expected = EffectVmImpactCommandExecutor.Command2ADisplayTimerProfile.ToArray();
    AssertEqual(EffectVmControlState.DisplayTimerRecordCount, expected.Length);
    for (var index = 0; index < expected.Length; index++)
    {
        AssertEqual((int)expected[index], state.DisplayTimerRecordTimers1571[index]);
        AssertEqual(0x1000 + index, state.DisplayTimerRecordPositionA1572[index]);
        AssertEqual(0x2000 + index, state.DisplayTimerRecordPositionB1574[index]);
    }

    AssertDistribution(
        state.DisplayTimerRecordTimers1571.GroupBy(value => value).ToDictionary(group => group.Key, group => group.Count()),
        (0x04, 5),
        (0x06, 6),
        (0x0C, 10));
    AssertEqual(0x80, state.DisplayTimerRoot1570);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x03, state.ImpactLane1541);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x55, state.SharedImpactObjectSubstate1548);
    AssertEqual(0x11, state.LastImpactTier1502);
    AssertEqual(0x22, state.LastImpactTier1503);
    AssertEqual(0x33, state.LastImpactTier1504);
    AssertEqual(0x44, state.LastImpactTier1505);
}

static void EffectVmImpactExecutorSpawnsHitMarkerCommand()
{
    var state = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0120,
        CurrentActorPositionY26 = 0x0050,
        CurrentActorFlags32 = 0,
        HitMarkerCompanion1555 = 0x55,
        HitMarkerCompanion1557 = 0x77,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    var marker = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x21 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, marker.Outcome);
    AssertTrue(marker.ContinuesSameTick);
    AssertEqual(1, marker.NextCursor!.Value);
    AssertEqual(1, marker.EncodedLength);
    AssertEqual(0x82, state.HitMarkerType1552);
    AssertEqual(0x10, state.HitMarkerTimer1553);
    AssertEqual(0x0130, state.HitMarkerX1554);
    AssertEqual(0x0030, state.HitMarkerY1556);
    AssertEqual(0x55, state.HitMarkerCompanion1555);
    AssertEqual(0x77, state.HitMarkerCompanion1557);

    state.CurrentActorFlags32 = 0x40;
    state.CurrentActorPositionY26 = 0x0010;
    var flippedMarker = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x21 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, flippedMarker.Outcome);
    AssertEqual(0x0110, state.HitMarkerX1554);
    AssertEqual(0xFFF0, state.HitMarkerY1556);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorPublishesMarkerProfileCommand()
{
    var state = new EffectVmControlState
    {
        PresentationSide14C2 = 1,
        MarkerProfileSlot1400X24 = 0x0040,
        MarkerProfileSlot1400Y26 = 0x0050,
        MarkerProfileSlot1400State34 = 0,
        HitMarkerCompanion1555 = 0x55,
        HitMarkerCompanion1557 = 0x77,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    AssertEqual(33, EffectVmImpactCommandExecutor.MarkerProfileFamiliesByTargetState34.Length);
    AssertEqual(160, EffectVmImpactCommandExecutor.MarkerProfileOffsetPairs.Length);

    var marker = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x22, 0x07 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, marker.Outcome);
    AssertTrue(marker.ContinuesSameTick);
    AssertEqual(2, marker.NextCursor!.Value);
    AssertEqual(2, marker.EncodedLength);
    AssertEqual(0x80, state.HitMarkerType1552);
    AssertEqual(0x08, state.HitMarkerTimer1553);
    AssertEqual(0x49, state.HitMarkerX1554);
    AssertEqual(0x49, state.HitMarkerY1556);
    AssertEqual(0, state.HitMarkerCompanion1555);
    AssertEqual(0, state.HitMarkerCompanion1557);

    state.PresentationSide14C2 = 0;
    state.MarkerProfileSlot1440X24 = 0x0060;
    state.MarkerProfileSlot1440Y26 = 0x0050;
    state.MarkerProfileSlot1440State34 = 19;
    state.HitMarkerCompanion1555 = 0x44;
    state.HitMarkerCompanion1557 = 0x66;

    var mirroredMarker = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x22, 0x06 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, mirroredMarker.Outcome);
    AssertEqual(0x80, state.HitMarkerType1552);
    AssertEqual(0x08, state.HitMarkerTimer1553);
    AssertEqual(0x4A, state.HitMarkerX1554);
    AssertEqual(0x53, state.HitMarkerY1556);
    AssertEqual(0, state.HitMarkerCompanion1555);
    AssertEqual(0, state.HitMarkerCompanion1557);

    state.PresentationSide14C2 = 1;
    state.MarkerProfileSlot1400X24 = 0x00F8;
    state.MarkerProfileSlot1400Y26 = 0x0050;
    state.MarkerProfileSlot1400State34 = 19;
    state.HitMarkerType1552 = 0x12;
    state.HitMarkerTimer1553 = 0x34;
    state.HitMarkerX1554 = 0x56;
    state.HitMarkerY1556 = 0x78;
    state.HitMarkerCompanion1555 = 0x9A;
    state.HitMarkerCompanion1557 = 0xBC;

    var offscreenMarker = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x22, 0x05 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, offscreenMarker.Outcome);
    AssertEqual(0x12, state.HitMarkerType1552);
    AssertEqual(0x34, state.HitMarkerTimer1553);
    AssertEqual(0x56, state.HitMarkerX1554);
    AssertEqual(0x49, state.HitMarkerY1556);
    AssertEqual(0x9A, state.HitMarkerCompanion1555);
    AssertEqual(0xBC, state.HitMarkerCompanion1557);

    state.MarkerProfileSlot1400X24 = 0x0040;
    state.MarkerProfileSlot1400State34 = 0x21;
    var guardedState = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x22, 0x07 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, guardedState.Outcome);
    AssertEqual(0x12, state.HitMarkerType1552);
    AssertEqual(0x34, state.HitMarkerTimer1553);
    AssertEqual(0x56, state.HitMarkerX1554);
    AssertEqual(0x49, state.HitMarkerY1556);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorRunsSoundEffectLatchCommand()
{
    var state = new EffectVmControlState
    {
        SoundEffectHelperLatch15DA = 0x22,
        LastSoundEffectHelperId = 0x99,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    AssertTrue(EffectVmImpactCommandExecutor.IsProtectedSoundEffectHelperId(0x0B));
    AssertFalse(EffectVmImpactCommandExecutor.IsProtectedSoundEffectHelperId(0x04));

    var protectedStart = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x35, 0x0B }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, protectedStart.Outcome);
    AssertTrue(protectedStart.ContinuesSameTick);
    AssertEqual(2, protectedStart.NextCursor!.Value);
    AssertEqual(2, protectedStart.EncodedLength);
    AssertEqual(0x0B, state.SoundEffectHelperLatch15DA);
    AssertEqual(0x0B, state.LastSoundEffectHelperId);
    AssertEqual(1, state.SoundEffectHelperDispatchCount);

    var direct = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x35, 0x04 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, direct.Outcome);
    AssertEqual(0x0B, state.SoundEffectHelperLatch15DA);
    AssertEqual(0x04, state.LastSoundEffectHelperId);
    AssertEqual(2, state.SoundEffectHelperDispatchCount);

    var paired = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x35, 0xFF }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, paired.Outcome);
    AssertEqual(0x0B, state.SoundEffectHelperLatch15DA);
    AssertEqual(0x8B, state.LastSoundEffectHelperId);
    AssertEqual(3, state.SoundEffectHelperDispatchCount);

    state.SoundEffectHelperLatch15DA = 0x04;
    var ignoredPair = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x35, 0xFF }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, ignoredPair.Outcome);
    AssertEqual(0x04, state.SoundEffectHelperLatch15DA);
    AssertEqual(0x8B, state.LastSoundEffectHelperId);
    AssertEqual(3, state.SoundEffectHelperDispatchCount);

    state.SoundEffectHelperLatch15DA = 0x0E;
    var highBitDirect = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x35, 0x8E }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, highBitDirect.Outcome);
    AssertEqual(0x0E, state.SoundEffectHelperLatch15DA);
    AssertEqual(0x8E, state.LastSoundEffectHelperId);
    AssertEqual(4, state.SoundEffectHelperDispatchCount);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorRecordsAndDisplaysImpactTiers()
{
    var state = new EffectVmControlState
    {
        State01E7 = 0x00,
        CameraMotionFlags14FF = 0xFF,
        SharedImpactObjectState1546 = 0x80,
        MotionAccumulator17DB = 0x1111,
        ImpactSweep17DD = 0x2222,
        SecondaryMotion17DF = 0x3333,
        DirectVertical17E1 = 0x4444,
        DepthMotion17E3 = 0x5555,
        RangeValue17E5 = 0x6666
    };

    var record = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x34, 0x00, 0x02 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, record.Outcome);
    AssertTrue(record.ContinuesSameTick);
    AssertEqual(3, record.NextCursor!.Value);
    AssertEqual(0x01, state.ImpactTier1540);
    AssertEqual(0x02, state.ImpactLane1541);
    AssertEqual(0xFF, state.CameraMotionFlags14FF); // 05:DB99/F85E retains the camera request.
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x00, state.MotionAccumulator17DB);
    AssertEqual(0x00, state.ImpactSweep17DD);
    AssertEqual(0x3333, state.SecondaryMotion17DF);
    AssertEqual(0x4444, state.DirectVertical17E1);
    AssertEqual(0x5555, state.DepthMotion17E3);
    AssertEqual(0x6666, state.RangeValue17E5);
    AssertEqual(0x01, state.LastImpactTier1503);

    state.State01E7 = 0x00;
    state.PresentationMarker14FE = 0x44;
    state.SecondaryMotion17DF = 0x7777;
    state.DirectVertical17E1 = 0x8888;
    var display = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x27, 0x02, 0x03 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Returned, display.Outcome);
    AssertFalse(display.ContinuesSameTick);
    AssertEqual(3, display.NextCursor!.Value);
    AssertEqual(0x03, state.ImpactTier1540);
    AssertEqual(0x03, state.ImpactLane1541);
    AssertEqual(0x01, state.ImpactDisplayInitialized0800);
    AssertEqual(0x03, state.ImpactDisplayTier0800);
    AssertEqual(0x03, state.ImpactDisplayLane0801);
    AssertEqual(0x00, state.PresentationMarker14FE);
    AssertEqual(0x03, state.LastImpactTier1504);
    AssertEqual(0x7777, state.SecondaryMotion17DF);
    AssertEqual(0x8888, state.DirectVertical17E1);

    state.State01E7 = 0x84;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x34, 0x02, 0x04 }, 0, state);
    AssertEqual(0x02, state.ImpactTier1540);
    AssertEqual(0x02, state.LastImpactTier1505);

    state.ImpactProfileActorId20 = 0x02;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x34, 0xE0, 0x02 }, 0, state);
    AssertEqual(0x12, state.ImpactTier1540);
    AssertEqual(0x02, state.ImpactLane1541);
    AssertEqual(0x12, state.LastImpactTier1503);

    state.ImpactProfileActorId20 = 0x08;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x34, 0xE0, 0x02 }, 0, state);
    AssertEqual(0x20, state.ImpactTier1540);
    AssertEqual(0x10, state.ImpactLane1541);
    AssertEqual(0x20, state.LastImpactTier1502);

    state.ImpactProfileActorId20 = 0xBD;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x34, 0xE1, 0x02 }, 0, state);
    AssertEqual(0x11, state.ImpactTier1540);
    AssertEqual(0x02, state.ImpactLane1541);
    AssertEqual(0x11, state.LastImpactTier1503);
}

static void EffectVmImpactExecutorGatesAndDerivesImpactTierStarts()
{
    var state = new EffectVmControlState
    {
        ImpactTier1540 = 4,
        SharedImpactObjectState1546 = 0,
        SharedImpactObjectSubstate1548 = 0x55
    };

    var mismatch = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x28, 0x03 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Returned, mismatch.Outcome);
    AssertFalse(mismatch.ContinuesSameTick);
    AssertEqual(2, mismatch.NextCursor!.Value);
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x55, state.SharedImpactObjectSubstate1548);

    var match = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x28, 0x04 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Returned, match.Outcome);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x00, state.SharedImpactObjectSubstate1548);

    state.ImpactTier1540 = 5;
    state.SharedImpactObjectState1546 = 0;
    state.SharedImpactObjectSubstate1548 = 0x66;
    state.ActiveBattlePowerForTierGuard = 9999;
    state.OpposingBattlePowerForTierGuard = 10000;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x28, 0x05 }, 0, state);
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x66, state.SharedImpactObjectSubstate1548);

    state.ActiveBattlePowerForTierGuard = 10000;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x28, 0x05 }, 0, state);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x00, state.SharedImpactObjectSubstate1548);

    state.SharedImpactObjectState1546 = 0;
    state.SideLaneDisplayLatch1551 = 0;
    state.PresentationSide14C2 = 1;
    var sideLane = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x28, 0x96 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Returned, sideLane.Outcome);
    AssertEqual(0x80, state.SideLaneDisplayLatch1551);
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x00, state.ImpactLane1541);
    AssertEqual(8, state.SideLaneSetupGroupOffset);
    AssertEqual(0, state.SideLaneSetupFlags155E);
    AssertEqual(0, state.SideLaneSetupDelay1559);
    AssertEqual(0, state.SideLaneSetupSubstate155F);

    state = new EffectVmControlState
    {
        PowerState01EF = 0x10,
        ActiveBattlePowerForTierGuard = 10000,
        OpposingBattlePowerForTierGuard = 9999,
        CameraMotionFlags14FF = 0xAA,
        MotionAccumulator17DB = 0x1111,
        ImpactSweep17DD = 0x2222,
        SharedImpactObjectState1546 = 0x80,
        SharedImpactObjectSubstate1548 = 0x77
    };

    var derivedBlocked = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x3E, 0x02 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Returned, derivedBlocked.Outcome);
    AssertFalse(derivedBlocked.ContinuesSameTick);
    AssertEqual(2, derivedBlocked.NextCursor!.Value);
    AssertEqual(0x05, state.ImpactTier1540);
    AssertEqual(0x02, state.ImpactLane1541);
    AssertEqual(0xAA, state.CameraMotionFlags14FF);
    AssertEqual(0x00, state.MotionAccumulator17DB);
    AssertEqual(0x00, state.ImpactSweep17DD);
    AssertEqual(0x00, state.SharedImpactObjectState1546);
    AssertEqual(0x77, state.SharedImpactObjectSubstate1548);
    AssertEqual(0x05, state.LastImpactTier1503);

    state.OpposingBattlePowerForTierGuard = 10000;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x3E, 0x02 }, 0, state);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x00, state.SharedImpactObjectSubstate1548);
}

static void EffectVmImpactExecutorRunsImmediateStagedDisplayCommands()
{
    var state = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x1234,
        CurrentActorPositionY26 = 0x0042,
        StagedDisplay1481Pose = 0x11,
        StagedDisplay14A0State20 = 0x22,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    var position = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x51 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, position.Outcome);
    AssertTrue(position.ContinuesSameTick);
    AssertEqual(1, position.NextCursor!.Value);
    AssertEqual(1, position.EncodedLength);
    AssertEqual(0x1234, state.StagedDisplay1484X);
    AssertEqual(0x0002, state.StagedDisplay1486Y);
    AssertEqual(0x85, state.StagedDisplay1481Pose);
    AssertEqual(0x80, state.StagedDisplay14A0State20);

    state.CurrentActorPositionY26 = 0x0020;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x51 }, 0, state);
    AssertEqual(0xFFE0, state.StagedDisplay1486Y);

    state.StagedDisplay1480State20 = 0x12;
    state.StagedDisplay1481Pose = 0x34;
    state.StagedDisplay1482 = 0x56;
    state.StagedDisplay1483 = 0x78;
    state.StagedDisplay1484X = 0x1111;
    state.StagedDisplay1486Y = 0x2222;
    state.StagedDisplay1489Marker = 0x9A;
    state.StagedDisplay14A0State20 = 0;
    state.StagedDisplay14A1Pose = 0;
    state.StagedDisplay14A2 = 0;
    state.StagedDisplay14A3 = 0;
    state.StagedDisplay14A4X = 0;
    state.StagedDisplay14A6Y = 0;
    state.StagedDisplay14A9Marker = 0;

    var pairedSeed = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x54 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, pairedSeed.Outcome);
    AssertEqual(1, pairedSeed.NextCursor!.Value);
    AssertEqual(0x12, state.StagedDisplay14A0State20);
    AssertEqual(0x56, state.StagedDisplay14A2);
    AssertEqual(0x78, state.StagedDisplay14A3);
    AssertEqual(0x9A, state.StagedDisplay14A9Marker);
    AssertEqual(0x80, state.StagedDisplay1481Pose);
    AssertEqual(0x80, state.StagedDisplay14A1Pose);
    AssertEqual(0x0080, state.StagedDisplay1484X);
    AssertEqual(0x0080, state.StagedDisplay14A4X);
    AssertEqual(0x0028, state.StagedDisplay1486Y);
    AssertEqual(0x0090, state.StagedDisplay14A6Y);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorRunsStagedDisplayGateCommands()
{
    var state = new EffectVmControlState
    {
        CurrentActorState20 = 0x12,
        CurrentActorPose21 = 0x03,
        CurrentActorByte22 = 0x45,
        CurrentActorByte23 = 0x67,
        CurrentActorPositionX24 = 0x1234,
        CurrentActorPositionY26 = 0x5678,
        CurrentActorMarker29 = 0x22,
        StagedDisplay1480State20 = 0x80,
        StagedDisplay1489Marker = 0x11,
        StagedDisplay14A9Marker = 0x33,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    var init = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x50 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, init.Outcome);
    AssertFalse(init.ContinuesSameTick);
    AssertEqual(0, init.NextCursor!.Value);
    AssertEqual(1, init.EncodedLength);
    AssertEqual(0x12, state.StagedDisplay1480State20);
    AssertEqual(0x83, state.StagedDisplay1481Pose);
    AssertEqual(0x45, state.StagedDisplay1482);
    AssertEqual(0x67, state.StagedDisplay1483);
    AssertEqual(0x007E, state.StagedDisplay1484X);
    AssertEqual(0x005F, state.StagedDisplay1486Y);
    AssertEqual(0x12, state.StagedDisplay14A0State20);
    AssertEqual(0x83, state.StagedDisplay14A1Pose);
    AssertEqual(0x45, state.StagedDisplay14A2);
    AssertEqual(0x67, state.StagedDisplay14A3);
    AssertEqual(0x0082, state.StagedDisplay14A4X);
    AssertEqual(0x005F, state.StagedDisplay14A6Y);
    AssertEqual(0x22, state.CurrentActorMarker29);
    AssertEqual(0x11, state.StagedDisplay1489Marker);
    AssertEqual(0x33, state.StagedDisplay14A9Marker);

    state.StagedDisplay1480State20 = 0x12;
    state.StagedDisplay1484X = 0x0054;
    state.StagedDisplay14A4X = 0x0090;
    var slide = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x50 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, slide.Outcome);
    AssertFalse(slide.ContinuesSameTick);
    AssertEqual(0, slide.NextCursor!.Value);
    AssertEqual(0x0052, state.StagedDisplay1484X);
    AssertEqual(0x0092, state.StagedDisplay14A4X);
    AssertEqual(0x22, state.CurrentActorMarker29);
    AssertEqual(0x11, state.StagedDisplay1489Marker);
    AssertEqual(0x33, state.StagedDisplay14A9Marker);

    state.StagedDisplay1484X = 0x0050;
    var release = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x50 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, release.Outcome);
    AssertTrue(release.ContinuesSameTick);
    AssertEqual(1, release.NextCursor!.Value);
    AssertEqual(0x8F, state.CurrentActorMarker29);
    AssertEqual(0x8F, state.StagedDisplay1489Marker);
    AssertEqual(0x8F, state.StagedDisplay14A9Marker);

    state = new EffectVmControlState
    {
        PrimaryDisplayLane1426Y = 0x0044,
        StagedDisplay1484X = 0x0100,
        StagedDisplay14A4X = 0x00C4,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    var wait = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x57 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, wait.Outcome);
    AssertFalse(wait.ContinuesSameTick);
    AssertEqual(0, wait.NextCursor!.Value);
    AssertEqual(0x0044, state.StagedDisplay1486Y);
    AssertEqual(0x0044, state.StagedDisplay14A6Y);
    AssertEqual(0x00FE, state.StagedDisplay1484X);
    AssertEqual(0x00C6, state.StagedDisplay14A4X);

    state.PrimaryDisplayLane1426Y = 0x0055;
    var finished = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x57 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, finished.Outcome);
    AssertTrue(finished.ContinuesSameTick);
    AssertEqual(1, finished.NextCursor!.Value);
    AssertEqual(0x0055, state.StagedDisplay1486Y);
    AssertEqual(0x0055, state.StagedDisplay14A6Y);
    AssertEqual(0x00FC, state.StagedDisplay1484X);
    AssertEqual(0x00C8, state.StagedDisplay14A4X);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
}

static void EffectVmImpactExecutorRunsStagedDisplaySyncSlideCommand()
{
    var state = new EffectVmControlState
    {
        CurrentActorState20 = 0x22,
        CurrentActorPose21 = 0x34,
        CurrentActorByte22 = 0x56,
        CurrentActorByte23 = 0x78,
        CurrentActorPositionX24 = 0x1111,
        CurrentActorPositionY26 = 0x2222,
        StagedDisplay14A0State20 = 0x99,
        StagedDisplay1481Pose = 0xAA,
        StagedDisplay14A1Pose = 0xBB,
        ActorCommandTimer2B = 0x77
    };

    var mismatch = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x56 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, mismatch.Outcome);
    AssertFalse(mismatch.ContinuesSameTick);
    AssertEqual(0, mismatch.NextCursor!.Value);
    AssertEqual(1, mismatch.EncodedLength);
    AssertEqual(0x22, state.PrimaryDisplayLane1420State20);
    AssertEqual(0x34, state.PrimaryDisplayLane1421Pose);
    AssertEqual(0x56, state.PrimaryDisplayLane1422);
    AssertEqual(0x78, state.PrimaryDisplayLane1423);
    AssertEqual(0x1111, state.PrimaryDisplayLane1424X);
    AssertEqual(0x2222, state.PrimaryDisplayLane1426Y);
    AssertEqual(0x22, state.SecondaryDisplayLane1460State20);
    AssertEqual(0x34, state.SecondaryDisplayLane1461Pose);
    AssertEqual(0x56, state.SecondaryDisplayLane1462);
    AssertEqual(0x78, state.SecondaryDisplayLane1463);
    AssertEqual(0x1111, state.SecondaryDisplayLane1464X);
    AssertEqual(0x2222, state.SecondaryDisplayLane1466Y);
    AssertEqual(0x22, state.StagedDisplay1480State20);
    AssertEqual(0x00, state.StagedDisplay1481Pose);
    AssertEqual(0x56, state.StagedDisplay1482);
    AssertEqual(0x78, state.StagedDisplay1483);
    AssertEqual(0x1111, state.StagedDisplay1484X);
    AssertEqual(0x0100, state.StagedDisplay1486Y);
    AssertEqual(0x22, state.StagedDisplay14A0State20);
    AssertEqual(0x00, state.StagedDisplay14A1Pose);
    AssertEqual(0x56, state.StagedDisplay14A2);
    AssertEqual(0x78, state.StagedDisplay14A3);
    AssertEqual(0x1111, state.StagedDisplay14A4X);
    AssertEqual(0x0100, state.StagedDisplay14A6Y);
    AssertEqual(0x77, state.ActorCommandTimer2B);

    state = new EffectVmControlState
    {
        CurrentActorState20 = 0x44,
        StagedDisplay14A0State20 = 0x44,
        PrimaryDisplayLane1420State20 = 0x12,
        PrimaryDisplayLane1421Pose = 0x05,
        PrimaryDisplayLane1422 = 0x34,
        PrimaryDisplayLane1423 = 0x56,
        PrimaryDisplayLane1424X = 0x0060,
        PrimaryDisplayLane1426Y = 0xAAAA,
        SecondaryDisplayLane1464X = 0x0094,
        StagedDisplay1486Y = 0x3333,
        ActorCommandTimer2B = 0x66
    };

    var wait = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x56 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, wait.Outcome);
    AssertFalse(wait.ContinuesSameTick);
    AssertEqual(0, wait.NextCursor!.Value);
    AssertEqual(0x005E, state.PrimaryDisplayLane1424X);
    AssertEqual(0x0096, state.SecondaryDisplayLane1464X);
    AssertEqual(0x12, state.StagedDisplay1480State20);
    AssertEqual(0x85, state.StagedDisplay1481Pose);
    AssertEqual(0x34, state.StagedDisplay1482);
    AssertEqual(0x56, state.StagedDisplay1483);
    AssertEqual(0x005E, state.StagedDisplay1484X);
    AssertEqual(0x3333, state.StagedDisplay1486Y);
    AssertEqual(0x66, state.ActorCommandTimer2B);

    state = new EffectVmControlState
    {
        CurrentActorState20 = 0x22,
        StagedDisplay14A0State20 = 0x22,
        PrimaryDisplayLane1424X = 0x0040,
        SecondaryDisplayLane1460State20 = 0x9A,
        SecondaryDisplayLane1461Pose = 0x06,
        SecondaryDisplayLane1462 = 0xBC,
        SecondaryDisplayLane1463 = 0xDE,
        SecondaryDisplayLane1464X = 0x0096,
        SecondaryDisplayLane1466Y = 0xBBBB,
        StagedDisplay14A6Y = 0x4444,
        ActorCommandTimer2B = 0x55
    };

    var release = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x56 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, release.Outcome);
    AssertTrue(release.ContinuesSameTick);
    AssertEqual(1, release.NextCursor!.Value);
    AssertEqual(0x003E, state.PrimaryDisplayLane1424X);
    AssertEqual(0x0098, state.SecondaryDisplayLane1464X);
    AssertEqual(0x9A, state.StagedDisplay14A0State20);
    AssertEqual(0x86, state.StagedDisplay14A1Pose);
    AssertEqual(0xBC, state.StagedDisplay14A2);
    AssertEqual(0xDE, state.StagedDisplay14A3);
    AssertEqual(0x0098, state.StagedDisplay14A4X);
    AssertEqual(0x4444, state.StagedDisplay14A6Y);
    AssertEqual(0x55, state.ActorCommandTimer2B);
}

static void EffectVmImpactExecutorInitializesPrimaryStagedDisplayLanes()
{
    var state = new EffectVmControlState
    {
        PrimaryLaneInitState1401 = 0x12,
        PrimaryLaneInitEffect44Override14D5 = 0x34,
        SecondaryLaneInitState1441 = 0x56,
        CurrentEffectIdB7 = 0x43,
        PrimaryDisplayLane1420State20 = 0xAA,
        SecondaryDisplayLane1460State20 = 0xBB,
        StagedDisplay1480State20 = 0xCC,
        StagedDisplay14A0State20 = 0xDD,
        ImpactTier1540 = 0x44,
        SharedImpactObjectState1546 = 0x80
    };

    var init = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x58 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, init.Outcome);
    AssertTrue(init.ContinuesSameTick);
    AssertEqual(1, init.NextCursor!.Value);
    AssertEqual(1, init.EncodedLength);
    AssertEqual(0x12, state.PrimaryDisplayLane1420State20);
    AssertEqual(0x0002, state.PrimaryDisplayLane1422);
    AssertEqual(0x0002, state.PrimaryDisplayLane1432);
    AssertEqual(0x0040, state.PrimaryDisplayLane1424X);
    AssertEqual(0x56, state.SecondaryDisplayLane1460State20);
    AssertEqual(0x45, state.SecondaryDisplayLane1462);
    AssertEqual(1, state.SecondaryDisplayLane1463);
    AssertEqual(0x45, state.SecondaryDisplayLane1472);
    AssertEqual(0x00C0, state.SecondaryDisplayLane1464X);
    AssertEqual(0x80, state.StagedDisplay1480State20);
    AssertEqual(0x80, state.StagedDisplay14A0State20);
    AssertEqual(0x44, state.ImpactTier1540);
    AssertEqual(0x80, state.SharedImpactObjectState1546);

    state.PrimaryLaneInitState1401 = 0x12;
    state.PrimaryLaneInitEffect44Override14D5 = 0x9A;
    state.CurrentEffectIdB7 = 0x44;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x58 }, 0, state);
    AssertEqual(0x9A, state.PrimaryDisplayLane1420State20);
}

static void EffectVmImpactExecutorRunsMovementCoupledStagedDisplayCommands()
{
    var state = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0120,
        CurrentActorPositionY26 = 0x0030
    };

    var mirroredWait = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x52, 0x40, 0x30 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, mirroredWait.Outcome);
    AssertFalse(mirroredWait.ContinuesSameTick);
    AssertEqual(0, mirroredWait.NextCursor!.Value);
    AssertEqual(3, mirroredWait.EncodedLength);
    AssertEqual(1, state.ActorCommandTimer2B);
    AssertEqual(0x0124, state.CurrentActorPositionX24);
    AssertEqual(0x002F, state.CurrentActorPositionY26);
    AssertEqual(0x0124, state.StagedDisplay1484X);
    AssertEqual(0x008F, state.StagedDisplay1486Y);
    AssertEqual(0, state.CurrentActorSubpixelX2E);
    AssertEqual(0, state.CurrentActorSubpixelY2F);
    AssertEqual(0, state.ScaledVectorDelta14C9);
    AssertEqual(0x04, state.ScaledVectorDelta14CA);
    AssertEqual(0, state.ScaledVectorDelta14CB);

    state.ActorCommandTimer2B = 0x0B;
    state.StagedDisplay1484X = 0xAAAA;
    state.StagedDisplay1486Y = 0xBBBB;
    var mirroredComplete = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x52, 0x40, 0x30 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, mirroredComplete.Outcome);
    AssertTrue(mirroredComplete.ContinuesSameTick);
    AssertEqual(3, mirroredComplete.NextCursor!.Value);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(0x0128, state.CurrentActorPositionX24);
    AssertEqual(0x002E, state.CurrentActorPositionY26);
    AssertEqual(0xAAAA, state.StagedDisplay1484X);
    AssertEqual(0xBBBB, state.StagedDisplay1486Y);

    state = new EffectVmControlState
    {
        CurrentActorPositionX24 = 0x0040,
        CurrentActorPositionY26 = 0x9999,
        StagedDisplay1486Y = 0x0020
    };

    var copybackWait = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x55, 0x60, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, copybackWait.Outcome);
    AssertEqual(1, state.ActorCommandTimer2B);
    AssertEqual(0x003A, state.CurrentActorPositionX24);
    AssertEqual(0x003A, state.StagedDisplay1484X);
    AssertEqual(0x001F, state.StagedDisplay1486Y);
    AssertEqual(0x009F, state.CurrentActorPositionY26);

    state.ActorCommandTimer2B = 0x1A;
    state.CurrentActorPositionY26 = 0x7777;
    state.StagedDisplay1484X = 0xAAAA;
    state.StagedDisplay1486Y = 0x0030;
    var copybackComplete = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x55, 0x60, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, copybackComplete.Outcome);
    AssertEqual(3, copybackComplete.NextCursor!.Value);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(0x0034, state.CurrentActorPositionX24);
    AssertEqual(0x002F, state.CurrentActorPositionY26);
    AssertEqual(0xAAAA, state.StagedDisplay1484X);

    state = new EffectVmControlState
    {
        PresentationCounter14E8 = 0x01,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        StagedDisplay1484X = 0x2222,
        StagedDisplay1486Y = 0x3333
    };

    var gatedOut = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x5A, 0x40, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, gatedOut.Outcome);
    AssertEqual(1, state.ActorCommandTimer2B);
    AssertEqual(0x0104, state.CurrentActorPositionX24);
    AssertEqual(0x2222, state.StagedDisplay1484X);
    AssertEqual(0x3333, state.StagedDisplay1486Y);

    state.ActorCommandTimer2B = 0;
    state.CurrentActorPositionX24 = 0x0100;
    state.CurrentActorPositionY26 = 0x0050;
    state.PresentationCounter14E8 = 0x02;
    state.CurrentEffectIdB7 = 0x20;
    state.CurrentActorPose21 = 0x00;
    var plusOffset = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x5A, 0x40, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, plusOffset.Outcome);
    AssertEqual(0x0104, state.CurrentActorPositionX24);
    AssertEqual(0x0110, state.StagedDisplay1484X);
    AssertEqual(0x0050, state.StagedDisplay1486Y);

    state.ActorCommandTimer2B = 0;
    state.CurrentActorPositionX24 = 0x0100;
    state.CurrentActorPositionY26 = 0x0050;
    state.CurrentEffectIdB7 = 0x60;
    var negativeOffset = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x5A, 0x40, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, negativeOffset.Outcome);
    AssertEqual(0x00EC, state.StagedDisplay1484X);
    AssertEqual(0x0050, state.StagedDisplay1486Y);

    state.ActorCommandTimer2B = 0;
    state.CurrentActorPositionX24 = 0x0100;
    state.CurrentActorPositionY26 = 0x0050;
    state.CurrentActorPose21 = 0x83;
    var poseOffset = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x5A, 0x40, 0xA0 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, poseOffset.Outcome);
    AssertEqual(0x0104, state.StagedDisplay1484X);
    AssertEqual(0x005C, state.StagedDisplay1486Y);

    state.ActorCommandTimer2B = 0x07;
    state.StagedDisplay1484X = 0x4444;
    state.StagedDisplay1486Y = 0x5555;
    var pairedComplete = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x5B, 0x60, 0x30 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, pairedComplete.Outcome);
    AssertEqual(false, pairedComplete.ContinuesSameTick);
    AssertEqual(3, pairedComplete.NextCursor!.Value);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(state.CurrentActorPositionX24, state.StagedDisplay1484X);
    AssertEqual((state.CurrentActorPositionY26 + 12) & 65535, state.StagedDisplay1486Y);
}

static void EffectVmBattleSlotExecutorStagesDisplayRecords()
{
    var state = new EffectVmControlState
    {
        PresentationCounter14E8 = 0x01,
        StagedDisplay1480State20 = 0xAA,
        StagedDisplay1481Pose = 0xBB,
        StagedDisplay1482 = 0xCC,
        StagedDisplay1483 = 0xDD,
        StagedDisplay1484X = 0x1111,
        StagedDisplay1486Y = 0x2222,
        StagedDisplay1489Marker = 0xEE
    };

    var skipped = EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x59 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, skipped.Outcome);
    AssertTrue(skipped.ContinuesSameTick);
    AssertEqual(1, skipped.NextCursor!.Value);
    AssertEqual(1, skipped.EncodedLength);
    AssertEqual(0xAA, state.StagedDisplay1480State20);
    AssertEqual(0xBB, state.StagedDisplay1481Pose);
    AssertEqual(0xCC, state.StagedDisplay1482);
    AssertEqual(0xDD, state.StagedDisplay1483);
    AssertEqual(0x1111, state.StagedDisplay1484X);
    AssertEqual(0x2222, state.StagedDisplay1486Y);
    AssertEqual(0xEE, state.StagedDisplay1489Marker);
    AssertEqual(-1, state.LastPresentationRefreshLane);
    AssertEqual(0, state.PresentationDirtyCounter0715);

    state = new EffectVmControlState
    {
        PresentationCounter14E8 = 0x02,
        CurrentEffectIdB7 = 0x60,
        CurrentActorPose21 = 0x00,
        CurrentActorPositionX24 = 0x0100,
        CurrentActorPositionY26 = 0x0050,
        PrimaryDisplayLane1421Pose = 0x11,
        PrimaryDisplayLane1422 = 0x22,
        PrimaryDisplayLane1423 = 0x33,
        PrimaryDisplayLane1424X = 0x4444,
        PrimaryDisplayLane1426Y = 0x5555,
        SecondaryDisplayLane1461Pose = 0x66,
        SecondaryDisplayLane1462 = 0x77,
        SecondaryDisplayLane1463 = 0x88,
        SecondaryDisplayLane1464X = 0x9999,
        SecondaryDisplayLane1466Y = 0xAAAA,
        StagedDisplay1489Marker = 0xEF
    };

    var effect60 = EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x59 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, effect60.Outcome);
    AssertEqual(1, effect60.NextCursor!.Value);
    AssertEqual(0x23, state.StagedDisplay1480State20);
    AssertEqual(0x11, state.StagedDisplay1481Pose);
    AssertEqual(0x2A, state.StagedDisplay1482);
    AssertEqual(0x34, state.StagedDisplay1483);
    AssertEqual(0x00E8, state.StagedDisplay1484X);
    AssertEqual(0x0050, state.StagedDisplay1486Y);
    AssertEqual(0xEF, state.StagedDisplay1489Marker);
    AssertEqual(0x1460, state.LastPresentationRefreshLane);
    AssertEqual(1, state.PresentationDirtyCounter0715);

    state = new EffectVmControlState
    {
        PresentationCounter14E8 = 0x02,
        CurrentEffectIdB7 = 0x22,
        CurrentActorPose21 = 0x00,
        CurrentActorPositionX24 = 0x0200,
        CurrentActorPositionY26 = 0x0070,
        PrimaryDisplayLane1421Pose = 0x10,
        PrimaryDisplayLane1422 = 0x20,
        PrimaryDisplayLane1423 = 0x30,
        SecondaryDisplayLane1461Pose = 0x44,
        SecondaryDisplayLane1462 = 0x55,
        SecondaryDisplayLane1463 = 0x66,
        SecondaryDisplayLane1464X = 0x7777,
        SecondaryDisplayLane1466Y = 0x8888
    };

    var non60 = EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x59 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, non60.Outcome);
    AssertEqual(0x00, state.StagedDisplay1480State20);
    AssertEqual(0x44, state.StagedDisplay1481Pose);
    AssertEqual(0x5D, state.StagedDisplay1482);
    AssertEqual(0x66, state.StagedDisplay1483);
    AssertEqual(0x020C, state.StagedDisplay1484X);
    AssertEqual(0x0070, state.StagedDisplay1486Y);
    AssertEqual(0x1460, state.LastPresentationRefreshLane);
    AssertEqual(1, state.PresentationDirtyCounter0715);

    state = new EffectVmControlState
    {
        PresentationCounter14E8 = 0x00,
        CurrentEffectIdB7 = 0x69,
        CurrentActorPose21 = 0x83,
        CurrentActorPositionX24 = 0x0120,
        CurrentActorPositionY26 = 0x0030,
        PrimaryDisplayLane1421Pose = 0x71,
        PrimaryDisplayLane1422 = 0x72,
        PrimaryDisplayLane1423 = 0x73,
        PrimaryDisplayLane1424X = 0x7474,
        PrimaryDisplayLane1426Y = 0x7676
    };

    var command63 = EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x63 }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, command63.Outcome);
    AssertEqual(1, command63.NextCursor!.Value);
    AssertEqual(0x09, state.StagedDisplay1480State20);
    AssertEqual(0x71, state.StagedDisplay1481Pose);
    AssertEqual(0x7A, state.StagedDisplay1482);
    AssertEqual(0x74, state.StagedDisplay1483);
    AssertEqual(0x0120, state.StagedDisplay1484X);
    AssertEqual(0x003C, state.StagedDisplay1486Y);
    AssertEqual(0x1460, state.LastPresentationRefreshLane);
    AssertEqual(1, state.PresentationDirtyCounter0715);
}

static void EffectVmBodySwitchDrawingBoundary()
{
    foreach (var legacy in new[] { false, true })
    {
        var calls = 0;
        var state = new EffectVmControlState
        { BodySwitchStaging = () => calls++, ActorCommandTimer2B = 37,
          LegacyBodySwitchTiming = legacy };
        byte[] stream = [0x47, 0x01, 3, 0x00];
        var first = EffectVmScheduler.ExecuteTick(stream, state);
        if (calls != 1 || first.Trace.Count != (legacy ? 2 : 1) ||
            state.CurrentActorStreamCursor3536 != 1 ||
            state.ActorCommandTimer2B != (legacy ? 1 : 0))
            throw new InvalidOperationException("Body Change skipped its source drawing boundary.");
        var second = EffectVmScheduler.ExecuteTick(stream, state);
        if (calls != 1 || second.Trace[0].CommandId != 0x01)
            throw new InvalidOperationException("The following wait did not start on the next drawing update.");
    }
}

static void EffectVmBattleSlotExecutorRunsCopyAndBodySwitchCommands()
{
    var inactiveHighHp = PlayerRecord(cardId: 0x20);
    inactiveHighHp.SlotFlags = 0x00;
    inactiveHighHp.CurrentHp = 200;
    inactiveHighHp.MaxHp = 250;
    inactiveHighHp.EffectiveBattlePower = 9999;

    var excluded54 = PlayerRecord(cardId: 0x54);
    excluded54.CurrentHp = 220;
    excluded54.MaxHp = 260;
    excluded54.EffectiveBattlePower = 9999;

    var eligibleLow = PlayerRecord(cardId: 0x21);
    eligibleLow.CurrentHp = 50;
    eligibleLow.MaxHp = 90;
    eligibleLow.EffectiveBattlePower = 1000;

    var eligibleBest = PlayerRecord(cardId: 0x22);
    eligibleBest.CurrentHp = 80;
    eligibleBest.MaxHp = 120;
    eligibleBest.EffectiveBattlePower = 4000;

    var copyTarget = OpponentRecord(cardId: 0x44);
    copyTarget.QueuedCardId = 0x99;
    copyTarget.CurrentHp = 10;
    copyTarget.MaxHp = 50;
    copyTarget.BaseBattlePower = 300;
    copyTarget.EffectiveBattlePower = 600;
    copyTarget.ActorPoseState = 0x01;

    var copyState = new BattleState();
    copyState.PlayerRecords.Add(inactiveHighHp);
    copyState.PlayerRecords.Add(excluded54);
    copyState.PlayerRecords.Add(eligibleLow);
    copyState.PlayerRecords.Add(eligibleBest);
    copyState.OpponentRecords.Add(copyTarget);

    var copy = EffectVmBattleSlotCommandExecutor.Execute(
        new byte[] { 0x3D },
        0,
        copyState,
        new BattleActorRef(BattleSide.Opponent, 0));
    AssertEqual(EffectVmCommandOutcome.Advanced, copy.Outcome);
    AssertTrue(copy.ContinuesSameTick);
    AssertEqual(1, copy.NextCursor!.Value);
    AssertEqual((byte)0x44, copyTarget.PreviousCardId);
    AssertEqual((byte)0x22, copyTarget.CardId);
    AssertEqual((byte)0x22, copyTarget.QueuedCardId);
    AssertEqual(80, copyTarget.CurrentHp);
    AssertEqual(120, copyTarget.MaxHp);
    AssertEqual(3000L, copyTarget.BaseBattlePower);
    AssertEqual(3000L, copyTarget.EffectiveBattlePower);
    AssertEqual((byte)0x81, copyTarget.ActorPoseState);
    AssertTrue(copyTarget.Flags.Contains("original.flag.copy_transformed"));

    var active = PlayerRecord(cardId: 0x10, control: 0x05);
    active.CurrentHp = 80;
    active.FavoriteCardStyle = 0x03;
    active.ActorPoseState = 0x21;
    active.Flags.Add("original.flag.kaioken_active");
    var opposing = OpponentRecord(cardId: 0x22);
    opposing.CurrentHp = 100;
    opposing.FavoriteCardStyle = 0x05;
    opposing.ActorPoseState = 0x31;
    var bodySwitchState = BattleStateWith(active, opposing);
    bodySwitchState.BodySwitchState = 1;
    bodySwitchState.GlobalCounters["original.global_counter.spirit_bomb_0c37"] = 0x40;
    bodySwitchState.GlobalFlags.Add("original.global_flag.body_switch_support_01ee");

    var stage = EffectVmBattleSlotCommandExecutor.Execute(
        new byte[] { 0x47 },
        0,
        bodySwitchState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));
    AssertEqual(EffectVmCommandOutcome.Advanced, stage.Outcome);
    AssertEqual(1, stage.NextCursor!.Value);
    AssertEqual(2, bodySwitchState.BodySwitchState);
    AssertEqual(BattleSide.Player, bodySwitchState.BodySwitchSourceSide!.Value);
    AssertEqual(0, bodySwitchState.BodySwitchSourceIndex);
    AssertEqual(BattleSide.Opponent, bodySwitchState.BodySwitchTargetSide!.Value);
    AssertEqual(0, bodySwitchState.BodySwitchTargetIndex);
    AssertTrue(bodySwitchState.BodySwitchSourceSnapshot is not null);
    AssertTrue(bodySwitchState.BodySwitchTargetSnapshot is not null);
    AssertEqual((byte)0x10, bodySwitchState.BodySwitchSourceSnapshot!.CardId);
    AssertEqual((byte)0x22, bodySwitchState.BodySwitchTargetSnapshot!.CardId);
    AssertEqual((byte)0x31, active.CardId);
    AssertEqual((byte)0x04, active.FavoriteCardStyle);
    AssertEqual(10, active.CurrentHp);
    AssertEqual((byte)0x75, active.Control);
    AssertEqual((byte)0xC0, active.SlotFlags);
    AssertEqual((byte)0x10, opposing.CardId);
    AssertEqual((byte)0x03, opposing.FavoriteCardStyle);
    AssertEqual(80, opposing.CurrentHp);
    AssertEqual((byte)0x40, opposing.SlotFlags);
    AssertTrue(!bodySwitchState.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
    AssertTrue(!bodySwitchState.GlobalFlags.Contains("original.global_flag.body_switch_support_01ee"));
    AssertTrue(!active.Flags.Contains("original.flag.kaioken_active"));
}

static void EffectVmImpactExecutorRunsStagedPulseCommand()
{
    var state = new EffectVmControlState
    {
        StagedPulseThresholdCounter14CC = 8,
        StagedPulseWaitCounter14CDCE = 0,
        ImpactLane1541 = 2,
        SharedImpactObjectState1546 = 0x80,
        SharedImpactObjectSubstate1548 = 0x55,
        DisplayTimerRoot1570 = 0x66,
        MotionAccumulator17DB = 0x1111,
        ImpactSweep17DD = 0x2222,
        SecondaryMotion17DF = 0x3333,
        DirectVertical17E1 = 0x4444,
        DepthMotion17E3 = 0x5555,
        RangeValue17E5 = 0x6666
    };

    var noGate = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, noGate.Outcome);
    AssertFalse(noGate.ContinuesSameTick);
    AssertEqual(0, noGate.NextCursor!.Value);
    AssertEqual(0x82, state.StagedPulseMarker153B);
    AssertEqual(8, state.StagedPulseThresholdCounter14CC);
    AssertEqual(1, state.StagedPulseWaitCounter14CDCE);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0x55, state.SharedImpactObjectSubstate1548);
    AssertEqual(0x66, state.DisplayTimerRoot1570);

    state.StagedPulseGate48 = 0x40;
    var threshold = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, threshold.Outcome);
    AssertEqual(0x82, state.StagedPulseMarker153B);
    AssertEqual(9, state.StagedPulseThresholdCounter14CC);
    AssertEqual(2, state.StagedPulseWaitCounter14CDCE);
    AssertEqual(0x28, state.ImpactTier1540);
    AssertEqual(0x28, state.LastImpactTier1503);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SharedImpactObjectSubstate1548);
    AssertEqual(0, state.DisplayTimerRoot1570);
    AssertEqual(0, state.MotionAccumulator17DB);
    AssertEqual(0, state.ImpactSweep17DD);
    AssertEqual(0x3333, state.SecondaryMotion17DF);
    AssertEqual(0x4444, state.DirectVertical17E1);
    AssertEqual(0x5555, state.DepthMotion17E3);
    AssertEqual(0x6666, state.RangeValue17E5);

    state.SharedImpactObjectState1546 = 0;
    state.SharedImpactObjectSubstate1548 = 0x77;
    state.DisplayTimerRoot1570 = 0x88;
    state.StagedPulseThresholdCounter14CC = 20;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(21, state.StagedPulseThresholdCounter14CC);
    AssertEqual(0x29, state.ImpactTier1540);
    AssertEqual(0x29, state.LastImpactTier1503);
    AssertEqual(0x80, state.SharedImpactObjectState1546);
    AssertEqual(0, state.SharedImpactObjectSubstate1548);
    AssertEqual(0, state.DisplayTimerRoot1570);

    state.StagedPulseThresholdCounter14CC = 34;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(0x2A, state.ImpactTier1540);
    AssertEqual(0x2A, state.LastImpactTier1503);

    state.StagedPulseThresholdCounter14CC = 48;
    EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(0x2B, state.ImpactTier1540);
    AssertEqual(0x2B, state.LastImpactTier1503);

    state = new EffectVmControlState
    {
        StagedPulseGate47 = 0x80,
        StagedPulseThresholdCounter14CC = 10,
        StagedPulseWaitCounter14CDCE = 0x012B,
        ActorCommandTimer2B = 0x44,
        StagedPulseMarker153B = 0x82
    };

    var complete = EffectVmImpactCommandExecutor.Execute(new byte[] { 0x7A }, 0, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, complete.Outcome);
    AssertTrue(complete.ContinuesSameTick);
    AssertEqual(1, complete.NextCursor!.Value);
    AssertEqual(11, state.StagedPulseThresholdCounter14CC);
    AssertEqual(0x012C, state.StagedPulseWaitCounter14CDCE);
    AssertEqual(0x80, state.StagedPulseMarker153B);
    AssertEqual(0, state.ActorCommandTimer2B);
}

static void EffectVmSchedulerExecutesSameTickTracesAndWaits()
{
    var state = new EffectVmControlState
    {
        ActorCommandTimer2B = 0x44,
        CurrentSideReadinessMask = 0x02
    };
    var stream = new byte[] { 0x14, 0x09, 0x15, 0x09, 0x01, 0x02, 0x00 };

    var wait = EffectVmScheduler.ExecuteTick(stream, state);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, wait.StopReason);
    AssertEqual(0, wait.StartCursor);
    AssertEqual(4, wait.EndCursor);
    AssertEqual(4, state.CurrentActorStreamCursor3536);
    AssertEqual(1, state.ActorCommandTimer2B);
    AssertEqual(0x09, state.SyncTokenB9);
    AssertEqual(3, wait.Trace.Count);
    AssertEqual((byte)0x14, wait.Trace[0].CommandId);
    AssertEqual(EffectVmCommandOutcome.Advanced, wait.Trace[0].Outcome);
    AssertEqual(2, wait.Trace[0].NextCursor!.Value);
    AssertEqual((byte)0x15, wait.Trace[1].CommandId);
    AssertEqual(4, wait.Trace[1].NextCursor!.Value);
    AssertEqual((byte)0x01, wait.Trace[2].CommandId);
    AssertEqual(EffectVmCommandOutcome.Waiting, wait.Trace[2].Outcome);
    AssertFalse(wait.Trace[2].ContinuesSameTick);

    var release = EffectVmScheduler.ExecuteTick(stream, state);
    AssertEqual(EffectVmSchedulerStopReason.Returned, release.StopReason);
    AssertEqual(4, release.StartCursor);
    AssertEqual(6, release.EndCursor);
    AssertEqual(6, state.CurrentActorStreamCursor3536);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(0, state.SideReadinessB8);
    AssertEqual(1, release.Trace.Count);
    AssertEqual((byte)0x01, release.Trace[0].CommandId);
    AssertEqual(EffectVmCommandOutcome.Advanced, release.Trace[0].Outcome);
    AssertEqual(6, release.Trace[0].NextCursor!.Value);
    AssertFalse(release.Trace[0].ContinuesSameTick);
    var ready = EffectVmScheduler.ExecuteTick(stream, state);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, ready.StopReason);
    AssertEqual(0x02, state.SideReadinessB8);
    AssertEqual((byte)0x00, ready.Trace[0].CommandId);
}

static void EffectVmSchedulerRoutesBranchesReturnsAndBattleSlotCommands()
{
    var branchState = new EffectVmControlState();
    var branch = EffectVmScheduler.ExecuteTick(
        new byte[] { 0x37, 0x04, 0x14, 0x00, 0x14, 0x09 },
        branchState);
    AssertEqual(EffectVmSchedulerStopReason.EndOfStream, branch.StopReason);
    AssertEqual(6, branch.EndCursor);
    AssertEqual(6, branchState.CurrentActorStreamCursor3536);
    AssertEqual(0x09, branchState.SyncTokenB9);
    AssertEqual(2, branch.Trace.Count);
    AssertEqual(EffectVmCommandOutcome.RelativeBranch, branch.Trace[0].Outcome);
    AssertEqual(4, branch.Trace[0].NextCursor!.Value);
    AssertEqual((byte)0x14, branch.Trace[1].CommandId);

    var returnedState = new EffectVmControlState
    {
        ActorCommandTimer2B = 0x77
    };
    var returned = EffectVmScheduler.ExecuteTick(
        new byte[] { 0x27, 0x02, 0x04, 0x14, 0x09 },
        returnedState);
    AssertEqual(EffectVmSchedulerStopReason.Returned, returned.StopReason);
    AssertEqual(3, returned.EndCursor);
    AssertEqual(3, returnedState.CurrentActorStreamCursor3536);
    AssertEqual(0, returnedState.ActorCommandTimer2B);
    AssertEqual(0, returnedState.SyncTokenB9);
    AssertEqual(1, returned.Trace.Count);
    AssertEqual((byte)0x27, returned.Trace[0].CommandId);
    AssertEqual(EffectVmCommandOutcome.Returned, returned.Trace[0].Outcome);
    AssertFalse(returned.Trace[0].ContinuesSameTick);

    var source = PlayerRecord(cardId: 0x22);
    source.CurrentHp = 80;
    source.MaxHp = 120;
    source.EffectiveBattlePower = 4000;
    var target = OpponentRecord(cardId: 0x44);
    var battleState = BattleStateWith(source, target);
    var copy = EffectVmScheduler.ExecuteTick(
        new byte[] { 0x3D, 0x00 },
        new EffectVmControlState(),
        battleState: battleState,
        activeActor: new BattleActorRef(BattleSide.Opponent, 0));
    AssertEqual(EffectVmSchedulerStopReason.Waiting, copy.StopReason);
    AssertEqual(1, copy.EndCursor);
    AssertEqual(2, copy.Trace.Count);
    AssertEqual((byte)0x3D, copy.Trace[0].CommandId);
    AssertEqual((byte)0x22, target.CardId);
    AssertEqual(3000L, target.EffectiveBattlePower);
}

static void EffectVmSchedulerResolvesPointerTablesAndSpecialStreams()
{
    static void WriteWord(byte[] data, int offset, int value)
    {
        data[offset] = (byte)(value & 0xFF);
        data[offset + 1] = (byte)((value >> 8) & 0xFF);
    }

    var bank = new byte[0x8250];
    const int effectId = 0x02;
    const int activeStream = 0x8100;
    const int opposingStream = 0x8120;
    WriteWord(bank, EffectVmStreamBank.OriginalActivePointerTableOffset + (effectId * 2), activeStream);
    WriteWord(bank, EffectVmStreamBank.OriginalOpposingPointerTableOffset + (effectId * 2), opposingStream);
    WriteBytes(bank, activeStream, 0x14, 0x11, 0x00);
    WriteBytes(bank, opposingStream, 0x14, 0x22, 0x00);
    var streamBank = new EffectVmStreamBank(bank);

    var activeState = new EffectVmControlState
    {
        CurrentEffectIdB7 = effectId,
        CurrentSideReadinessMask = 0x01
    };
    var active = EffectVmScheduler.ExecuteTick(streamBank, activeState, currentActorIsActiveSlot: true);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, active.StopReason);
    AssertEqual(0x11, activeState.SyncTokenB9);
    AssertEqual(2, activeState.CurrentActorStreamCursor3536);
    AssertEqual(2, active.Trace.Count);
    AssertEqual(EffectVmResolvedStreamKind.ActivePointerTable, active.Trace[0].StreamKind);
    AssertEqual(activeStream, active.Trace[0].StreamBaseOffset);
    AssertEqual(activeStream, active.Trace[0].AbsoluteCommandCursor);
    AssertEqual(activeStream + 2, active.Trace[1].AbsoluteCommandCursor);

    var pointerActiveState = new EffectVmControlState
    {
        CurrentEffectIdB7 = effectId,
        CurrentSideReadinessMask = 0x01
    };
    var pointerActive = EffectVmScheduler.ExecuteTick(streamBank, pointerActiveState, currentActorSlotPointer: 0x1400);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, pointerActive.StopReason);
    AssertEqual(0x11, pointerActiveState.SyncTokenB9);
    AssertEqual(EffectVmResolvedStreamKind.ActivePointerTable, pointerActive.Trace[0].StreamKind);

    var pointerOpposingState = new EffectVmControlState
    {
        CurrentEffectIdB7 = effectId,
        CurrentSideReadinessMask = 0x02
    };
    var pointerOpposing = EffectVmScheduler.ExecuteTick(streamBank, pointerOpposingState, currentActorSlotPointer: 0x1440);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, pointerOpposing.StopReason);
    AssertEqual(0x22, pointerOpposingState.SyncTokenB9);
    AssertEqual(EffectVmResolvedStreamKind.OpposingPointerTable, pointerOpposing.Trace[0].StreamKind);

    var swappedPointerState = new EffectVmControlState
    {
        CurrentEffectIdB7 = effectId,
        CurrentSideReadinessMask = 0x01,
        PresentationSide14C2 = 0x01
    };
    var swappedPointer = EffectVmScheduler.ExecuteTick(streamBank, swappedPointerState, currentActorSlotPointer: 0x1440);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, swappedPointer.StopReason);
    AssertEqual(0x11, swappedPointerState.SyncTokenB9);
    AssertEqual(EffectVmResolvedStreamKind.ActivePointerTable, swappedPointer.Trace[0].StreamKind);

    var opposingState = new EffectVmControlState
    {
        CurrentEffectIdB7 = effectId,
        CurrentSideReadinessMask = 0x02
    };
    var opposing = EffectVmScheduler.ExecuteTick(streamBank, opposingState, currentActorIsActiveSlot: false);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, opposing.StopReason);
    AssertEqual(0x22, opposingState.SyncTokenB9);
    AssertEqual(2, opposingState.CurrentActorStreamCursor3536);
    AssertEqual(EffectVmResolvedStreamKind.OpposingPointerTable, opposing.Trace[0].StreamKind);
    AssertEqual(opposingStream, opposing.Trace[0].StreamBaseOffset);
    AssertEqual(opposingStream, opposing.Trace[0].AbsoluteCommandCursor);

    const int strongResultStream = 0x8140;
    WriteWord(bank, EffectVmStreamBank.OriginalActivePointerTableOffset + (0x04 * 2), strongResultStream);
    WriteBytes(bank, strongResultStream, 0x1C, 0x00);
    WriteBytes(bank, EffectVmStreamBank.OriginalSpecialStream2Offset, 0x14, 0x55, 0x00);
    var specialState = new EffectVmControlState
    {
        CurrentEffectIdB7 = 0x04,
        CurrentSideReadinessMask = 0x04,
        StrongResultRank14CD = 0x04,
        State01E7 = 0x80,
        ActorCommandTimer2B = 0x77
    };
    var special = EffectVmScheduler.ExecuteTick(streamBank, specialState, currentActorIsActiveSlot: true);
    AssertEqual(EffectVmSchedulerStopReason.Returned, special.StopReason);
    AssertEqual(0, specialState.CurrentActorStreamCursor3536);
    AssertEqual(0, specialState.SyncTokenB9);
    AssertEqual(1, special.Trace.Count);
    AssertEqual(EffectVmResolvedStreamKind.ActivePointerTable, special.Trace[0].StreamKind);
    AssertEqual(strongResultStream, special.Trace[0].StreamBaseOffset);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, special.Trace[0].Outcome);
    special = EffectVmScheduler.ExecuteTick(streamBank, specialState, currentActorIsActiveSlot: true);
    AssertEqual(EffectVmSchedulerStopReason.Waiting, special.StopReason);
    AssertEqual(2, specialState.CurrentActorStreamSubstate33);
    AssertEqual(2, specialState.CurrentActorStreamCursor3536);
    AssertEqual(0, specialState.ActorCommandTimer2B);
    AssertEqual(0x55, specialState.SyncTokenB9);
    AssertEqual(0x04, specialState.SideReadinessB8);
    AssertEqual(2, special.Trace.Count);
    AssertEqual(EffectVmResolvedStreamKind.SpecialStream2, special.Trace[0].StreamKind);
    AssertEqual(EffectVmStreamBank.OriginalSpecialStream2Offset, special.Trace[0].StreamBaseOffset);
    AssertEqual((byte)0x14, special.Trace[0].CommandId);
    AssertEqual(EffectVmStreamBank.OriginalSpecialStream2Offset + 2, special.Trace[1].AbsoluteCommandCursor);
}

static void EffectVmControlExecutorRunsSyncAndBranchCursorRules()
{
    static EffectVmCommandExecutionResult Run(
        byte[] stream,
        EffectVmControlState state,
        BattleResultState? result = null)
    {
        return EffectVmControlCommandExecutor.Execute(stream, 0, state, result);
    }

    var state = new EffectVmControlState();

    var setSync = Run(new byte[] { 0x14, 0x09 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, setSync.Outcome);
    AssertEqual(2, setSync.NextCursor!.Value);
    AssertEqual(0x09, state.SyncTokenB9);

    var blockedSync = Run(new byte[] { 0x15, 0x08 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, blockedSync.Outcome);
    AssertEqual(0, blockedSync.NextCursor!.Value);
    AssertFalse(blockedSync.ContinuesSameTick);

    var releasedSync = Run(new byte[] { 0x15, 0x09 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, releasedSync.Outcome);
    AssertEqual(2, releasedSync.NextCursor!.Value);

    var zeroTarget = Run(
        new byte[] { 0x08, 0x00, 0x04, 0x08, 0x0C },
        state,
        new BattleResultState(hitCount: 0, rank: 3, damage24: 1));
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, zeroTarget.Outcome);
    AssertEqual(0, zeroTarget.NextCursor!.Value);
    AssertTrue(zeroTarget.NextCursorIsStreamRelative && zeroTarget.ContinuesSameTick);
    AssertEqual(1, state.CurrentActorStreamSubstate33);
    AssertEqual(0, state.ActorCommandTimer2B);
    AssertEqual(0, zeroTarget.BranchIndex!.Value);

    var unsignedTableBranch = Run(
        new byte[] { 0x08, 0x00, 0x04, 0xFE, 0x0C },
        state,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 1));
    AssertEqual(EffectVmCommandOutcome.RelativeBranch, unsignedTableBranch.Outcome);
    AssertEqual(0xFE, unsignedTableBranch.NextCursor!.Value);
    AssertEqual(2, unsignedTableBranch.BranchIndex!.Value);
    AssertEqual((byte)0xFE, unsignedTableBranch.SelectedOperand!.Value);

    var alternateResultBranch = Run(
        new byte[] { 0x2E, 0x02, 0x04, 0x06, 0x08, 0x0A },
        state,
        new BattleResultState(hitCount: 1, rank: 0, damage24: 1));
    AssertEqual(EffectVmCommandOutcome.RelativeBranch, alternateResultBranch.Outcome);
    AssertEqual(0x0A, alternateResultBranch.NextCursor!.Value);
    AssertEqual(4, alternateResultBranch.BranchIndex!.Value);

    state.State01E7 = 0x84;
    state.SideState17D2 = 1;
    var stateBranchBit7 = Run(new byte[] { 0x11, 0x05, 0x06, 0x07, 0x08 }, state);
    AssertEqual(0x05, stateBranchBit7.NextCursor!.Value);
    AssertEqual(0, stateBranchBit7.BranchIndex!.Value);

    state.State01E7 = 0x04;
    var stateBranchBit2 = Run(new byte[] { 0x11, 0x05, 0x06, 0x07, 0x08 }, state);
    AssertEqual(0x06, stateBranchBit2.NextCursor!.Value);
    AssertEqual(1, stateBranchBit2.BranchIndex!.Value);

    state.State01E7 = 0;
    state.SideState17D2 = 0;
    var stateBranchSideClear = Run(new byte[] { 0x11, 0x05, 0x06, 0x07, 0x08 }, state);
    AssertEqual(0x07, stateBranchSideClear.NextCursor!.Value);
    AssertEqual(2, stateBranchSideClear.BranchIndex!.Value);

    state.SideState17D2 = 1;
    var stateBranchSideSet = Run(new byte[] { 0x11, 0x05, 0x06, 0x07, 0x08 }, state);
    AssertEqual(0x08, stateBranchSideSet.NextCursor!.Value);
    AssertEqual(3, stateBranchSideSet.BranchIndex!.Value);

    state.SelectedActorId01 = 0x1A;
    state.SelectedActorState34 = 0x08;
    AssertEqual(0x06, Run(new byte[] { 0x36, 0x1A, 0x06 }, state).NextCursor!.Value);
    AssertEqual(0x06, Run(new byte[] { 0x36, 0x88, 0x06 }, state).NextCursor!.Value);
    state.SelectedActorState34 = 0x88;
    AssertEqual(0x03, Run(new byte[] { 0x36, 0x88, 0x06 }, state).NextCursor!.Value);
    state.SelectedActorState34 = 0x08;
    AssertEqual(0x03, Run(new byte[] { 0x36, 0x99, 0x06 }, state).NextCursor!.Value);

    var unconditional = Run(new byte[] { 0x37, 0xFE }, state);
    AssertEqual(EffectVmCommandOutcome.RelativeBranch, unconditional.Outcome);
    AssertEqual(0xFE, unconditional.NextCursor!.Value);

    state.AttackScaleModifier14D3 = 4;
    AssertEqual(0x06, Run(new byte[] { 0x39, 0x04, 0x06 }, state).NextCursor!.Value);
    AssertEqual(0x03, Run(new byte[] { 0x39, 0x03, 0x06 }, state).NextCursor!.Value);

    var absoluteJump = Run(new byte[] { 0x3A, 0x34, 0x12 }, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, absoluteJump.Outcome);
    AssertEqual(0x1234, absoluteJump.NextCursor!.Value);

    state.CurrentEffectIdB7 = 0x28;
    state.PresentationCounter14E8 = 2;
    AssertEqual(0x06, Run(new byte[] { 0x3C, 0xFF, 0x06 }, state).NextCursor!.Value);
    state.PresentationCounter14E8 = 1;
    AssertEqual(0x03, Run(new byte[] { 0x3C, 0xFF, 0x06 }, state).NextCursor!.Value);

    state.TargetActorState20 = 0x80;
    state.TargetActorState34 = 0x0A;
    state.SourceActorStyle1B = 0;
    state.CurrentEffectIdB7 = 0x55;
    AssertEqual(0x0A, Run(new byte[] { 0x4A, 0x0A }, state).NextCursor!.Value);
    state.TargetActorState20 = 0; // Normal Goku, not a failed lookup.
    AssertEqual(0x0A, Run(new byte[] { 0x4A, 0x0A }, state).NextCursor!.Value);
    state.TargetActorState20 = 16; // The table's high bit marks a large form.
    AssertEqual(0x02, Run(new byte[] { 0x4A, 0x0A }, state).NextCursor!.Value);

    state.TargetActorState20 = 0x80;
    state.CurrentEffectIdB7 = 0x54;
    state.SourceActorStyle1B = 0x05;
    AssertEqual(0x02, Run(new byte[] { 0x4A, 0x0A }, state).NextCursor!.Value);
    state.SourceActorStyle1B = 0x06;
    AssertEqual(0x0A, Run(new byte[] { 0x4A, 0x0A }, state).NextCursor!.Value);

    state.CurrentEffectIdB7 = 0x29;
    state.SourceActorState34 = 0x19;
    state.TargetActorState34 = 0x1B;
    AssertEqual(0x08, Run(new byte[] { 0x4B, 0x08 }, state).NextCursor!.Value);
    state.SourceActorState34 = 0x18;
    AssertEqual(0x02, Run(new byte[] { 0x4B, 0x08 }, state).NextCursor!.Value);
    state.SourceActorState34 = 0x1B;
    state.TargetActorState34 = 0x02;
    AssertEqual(0x02, Run(new byte[] { 0x4B, 0x08 }, state).NextCursor!.Value);

    state.SyncTokenB9 = 0x09;
    var syncTokenBranch = Run(new byte[] { 0x4C, 0x09, 0x3F, 0xBC }, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, syncTokenBranch.Outcome);
    AssertEqual(0xBC3F, syncTokenBranch.NextCursor!.Value);
    state.SyncTokenB9 = 0x08;
    var syncTokenMismatch = Run(new byte[] { 0x4C, 0x09, 0x3F, 0xBC }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, syncTokenMismatch.Outcome);
    AssertEqual(4, syncTokenMismatch.NextCursor!.Value);

    state.CurrentEffectIdB7 = 0x4D;
    state.BodySwitchState15F1 = 0x80;
    AssertEqual(0x25, Run(new byte[] { 0x4D, 0x25 }, state).NextCursor!.Value);
    state.CurrentEffectIdB7 = 0x4E;
    AssertEqual(0x02, Run(new byte[] { 0x4D, 0x25 }, state).NextCursor!.Value);

    state.VisualEngineLatch071B = 1;
    AssertEqual(EffectVmCommandOutcome.Waiting, Run(new byte[] { 0x5F }, state).Outcome);
    state.VisualEngineLatch071B = 0;
    AssertEqual(0x01, Run(new byte[] { 0x5F }, state).NextCursor!.Value);

    state.BranchSelector14C1 = 0x17;
    AssertEqual(0x05, Run(new byte[] { 0x61, 0x17, 0x05 }, state).NextCursor!.Value);
    AssertEqual(0x03, Run(new byte[] { 0x61, 0x13, 0x05 }, state).NextCursor!.Value);

    state.DefeatedPartyBits14D2 = 0x08;
    var defeatedBranch = Run(new byte[] { 0x62, 0x3F, 0xBC }, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, defeatedBranch.Outcome);
    AssertEqual(0xBC3F, defeatedBranch.NextCursor!.Value);
    state.DefeatedPartyBits14D2 = 0;
    var defeatedFallthrough = Run(new byte[] { 0x62, 0x3F, 0xBC }, state);
    AssertEqual(EffectVmCommandOutcome.Returned, defeatedFallthrough.Outcome);
    AssertEqual(0x03, defeatedFallthrough.NextCursor!.Value);
    AssertFalse(defeatedFallthrough.ContinuesSameTick);

    state.CurrentSlotAction14 = 0x09;
    AssertEqual(0x04, Run(new byte[] { 0x64, 0x04 }, state).NextCursor!.Value);
    state.CurrentSlotAction14 = 0x08;
    AssertEqual(0x02, Run(new byte[] { 0x64, 0x04 }, state).NextCursor!.Value);

    state.Command66ActiveSlotCardId01 = 0x90;
    state.Command66OpposingSlotCardId01 = 0x11;
    state.CardAttributeLookup = cardId => cardId switch
    {
        0x10 => 0x89,
        0x11 => 0x0F,
        0x12 => 0x89,
        _ => 0x00
    };
    AssertEqual(0x21, Run(new byte[] { 0x66, 0x00, 0x21 }, state).NextCursor!.Value);
    AssertEqual(0x03, Run(new byte[] { 0x66, 0x01, 0x21 }, state).NextCursor!.Value);
    state.Command66OpposingSlotCardId01 = 0x12;
    AssertEqual(0x21, Run(new byte[] { 0x66, 0x01, 0x21 }, state).NextCursor!.Value);

    state.CardAttributeLookup = null;
    state.Command66ActiveSlotCardAttribute = 0x01;
    state.Command66OpposingSlotCardAttribute = 0x89;
    AssertEqual(0x03, Run(new byte[] { 0x66, 0x00, 0x21 }, state).NextCursor!.Value);
    AssertEqual(0x21, Run(new byte[] { 0x66, 0x01, 0x21 }, state).NextCursor!.Value);

    state.SideLaneDisplayLatch1551 = 0x80;
    AssertEqual(EffectVmCommandOutcome.Waiting, Run(new byte[] { 0x69 }, state).Outcome);
    state.SideLaneDisplayLatch1551 = 0x01;
    AssertEqual(0x01, Run(new byte[] { 0x69 }, state).NextCursor!.Value);

    AssertEqual(0x08, Run(new byte[] { 0x79, 0x09, 0x08 }, state, new BattleResultState(9, 0, 1)).NextCursor!.Value);
    AssertEqual(0x03, Run(new byte[] { 0x79, 0x09, 0x08 }, state, new BattleResultState(8, 0, 1)).NextCursor!.Value);

    state.ScaledWord0B0C = 10;
    state.ScaledWord0B05 = 4;
    AssertEqual(0x5D, Run(new byte[] { 0x7B, 0x5D }, state).NextCursor!.Value);
    state.ScaledWord0B0C = 8;
    AssertEqual(0x02, Run(new byte[] { 0x7B, 0x5D }, state).NextCursor!.Value);

    state.OpposingSlotFlags00 = 0x40;
    AssertEqual(0x04, Run(new byte[] { 0x83, 0x04 }, state).NextCursor!.Value);
    state.OpposingSlotFlags00 = 0;
    AssertEqual(0x02, Run(new byte[] { 0x83, 0x04 }, state).NextCursor!.Value);

    state.BattleFlowFlags14C7 = 0x10;
    var flowBranch = Run(new byte[] { 0x84, 0xAD, 0xA6 }, state);
    AssertEqual(EffectVmCommandOutcome.AbsoluteBranch, flowBranch.Outcome);
    AssertEqual(0xA6AD, flowBranch.NextCursor!.Value);
    state.BattleFlowFlags14C7 = 0;
    var flowFallthrough = Run(new byte[] { 0x84, 0xAD, 0xA6 }, state);
    AssertEqual(EffectVmCommandOutcome.Returned, flowFallthrough.Outcome);
    AssertEqual(0x03, flowFallthrough.NextCursor!.Value);
}

static void EffectVmControlExecutorRunsWaitCursorRules()
{
    static EffectVmCommandExecutionResult Run(byte[] stream, EffectVmControlState state)
    {
        return EffectVmControlCommandExecutor.Execute(stream, 0, state);
    }

    var state = new EffectVmControlState
    {
        CurrentSideReadinessMask = 0x02
    };

    var stopReady = Run(new byte[] { 0x00 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, stopReady.Outcome);
    AssertEqual(0, stopReady.NextCursor!.Value);
    AssertEqual(0x02, state.SideReadinessB8);

    var hold = Run(new byte[] { 0x06 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, hold.Outcome);
    AssertEqual(0, hold.NextCursor!.Value);

    state.ActorCommandTimer2B = 1;
    var timedWait = Run(new byte[] { 0x01, 0x03 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, timedWait.Outcome);
    AssertEqual(2, state.ActorCommandTimer2B);
    AssertEqual(0, timedWait.NextCursor!.Value);

    var timedRelease = Run(new byte[] { 0x01, 0x03 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, timedRelease.Outcome);
    AssertEqual(2, timedRelease.NextCursor!.Value);
    AssertEqual(0, state.ActorCommandTimer2B);

    var zeroThreshold = Run(new byte[] { 0x01, 0x00 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, zeroThreshold.Outcome);
    AssertEqual(2, zeroThreshold.NextCursor!.Value);
    AssertEqual(0, state.ActorCommandTimer2B);

    state.ActorState30 = 0x7F;
    AssertEqual(EffectVmCommandOutcome.Waiting, Run(new byte[] { 0x05 }, state).Outcome);
    state.ActorState30 = 0xFF;
    AssertEqual(1, Run(new byte[] { 0x05 }, state).NextCursor!.Value);

    state.CameraMotionFlags14FF = 1;
    AssertEqual(EffectVmCommandOutcome.Waiting, Run(new byte[] { 0x0F }, state).Outcome);
    state.CameraMotionFlags14FF = 0;
    AssertEqual(1, Run(new byte[] { 0x0F }, state).NextCursor!.Value);

    state.RangeValue17E5 = 0x13;
    var rangeRelease = Run(new byte[] { 0x18, 0x10, 0x20 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, rangeRelease.Outcome);
    AssertEqual(3, rangeRelease.NextCursor!.Value);
    AssertEqual(0x10, state.RangeValue17E5);

    state.RangeValue17E5 = 0x20;
    var rangeHighExclusive = Run(new byte[] { 0x18, 0x10, 0x20 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, rangeHighExclusive.Outcome);
    AssertEqual(0x20, state.RangeValue17E5);

    state.SharedImpactObjectState1546 = 0x80;
    AssertEqual(EffectVmCommandOutcome.Waiting, Run(new byte[] { 0x24 }, state).Outcome);
    state.SharedImpactObjectState1546 = 0x01;
    AssertEqual(1, Run(new byte[] { 0x24 }, state).NextCursor!.Value);

    state.ActorCommandTimer2B = 1;
    state.ActorStyle1B = 0x05;
    state.ActorPose21 = 0;
    state.ActorPoseWriteCount = 0;
    var poseWait = Run(new byte[] { 0x33, 0x03, 0x25 }, state);
    AssertEqual(EffectVmCommandOutcome.Waiting, poseWait.Outcome);
    AssertEqual(0x25, state.LastSelectedPose33);
    AssertEqual(0xA5, state.ActorPose21);
    AssertEqual(1, state.ActorPoseWriteCount);
    AssertEqual(2, state.ActorCommandTimer2B);

    state.ActorStyle1B = 0x06;
    state.ActorPose21 = 0xA7;
    state.ActorCommandTimer2B = 2;
    var poseRelease = Run(new byte[] { 0x33, 0x03, 0x25 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, poseRelease.Outcome);
    AssertEqual(3, poseRelease.NextCursor!.Value);
    AssertEqual(0x27, state.LastSelectedPose33);
    AssertEqual(0xA7, state.ActorPose21);
    AssertEqual(2, state.ActorPoseWriteCount);
    AssertEqual(0, state.ActorCommandTimer2B);

    state.ActorCommandTimer2B = 0;
    state.ActorPose21 = 0x97;
    state.ActorStyle1B = 0;
    var fullByteCompare = Run(new byte[] { 0x33, 0x00, 0x17 }, state);
    AssertEqual(EffectVmCommandOutcome.Advanced, fullByteCompare.Outcome);
    AssertEqual(0x97, state.ActorPose21);
    AssertEqual(3, state.ActorPoseWriteCount);
}

static void ActiveEffectContextMapsDocumentedIdRoles()
{
    var selection = ActiveEffectContext.SelectEntry(0x17);
    AssertEqual(0x17, selection.ContextId);
    AssertEqual(0x17, selection.MirroredContextId);
    AssertTrue(selection.Clear0724);
    AssertTrue(selection.Clear0733);
    AssertEqual(0x90, selection.AssetSelector);

    AssertEqual(0x1B, ActiveEffectContext.ForceContext());

    var completed = ActiveEffectContext.CompleteIfContext13(0x13);
    AssertTrue(completed.Completed);
    AssertEqual(0, completed.ContextId);
    AssertEqual(0x20, completed.SelectorValue!.Value);

    var notCompleted = ActiveEffectContext.CompleteIfContext13(0x12);
    AssertFalse(notCompleted.Completed);
    AssertEqual(0x12, notCompleted.ContextId);
    AssertTrue(notCompleted.SelectorValue is null);

    foreach (var contextId in new[] { 0x16, 0x17, 0x18, 0x1A, 0x21, 0x27 })
    {
        AssertTrue(ActiveEffectContext.IsSpecialEligibleGroup(contextId));
    }

    AssertFalse(ActiveEffectContext.IsSpecialEligibleGroup(0x15));
    AssertFalse(ActiveEffectContext.IsSpecialEligibleGroup(0x1B));
    AssertFalse(ActiveEffectContext.IsSpecialEligibleGroup(0x28));
    AssertTrue(ActiveEffectContext.IsRoshiSpecialCase(0x05));
    AssertFalse(ActiveEffectContext.ShouldSetRoshiContextFlag(0x05));
    AssertTrue(ActiveEffectContext.ShouldSetRoshiContextFlag(0x04));
}

static void LocalSelectorStateWrapsAndClearsDocumentedPresentationBytes()
{
    var state = new LocalSelectorState();
    state.Set(selector: 4, page: 2, bound: 5);
    state.MoveForwardBounded();
    AssertEqual((byte)0, state.Selector);
    AssertEqual((byte)2, state.Page);
    AssertEqual((byte)5, state.Bound);

    state.MoveBackwardBounded();
    AssertEqual((byte)4, state.Selector);

    state.Set(selector: 2, page: 1, bound: 0);
    state.MoveForwardFixed(3);
    AssertEqual((byte)0, state.Selector);
    state.MoveBackwardFixed(3);
    AssertEqual((byte)2, state.Selector);

    state.Set(selector: 1, page: 2, bound: 0);
    state.MoveBackwardFixed(0);
    AssertEqual((byte)0, state.Selector);

    state.Set(selector: 1, page: 2, bound: 3);
    var snapshot = state.Save();
    state.Set(selector: 2, page: 0, bound: 5);
    state.Restore(snapshot);
    AssertEqual((byte)1, state.Selector);
    AssertEqual((byte)2, state.Page);
    AssertEqual((byte)3, state.Bound);

    state.AdvancePageToBoundTail(maxPage: 3);
    AssertEqual((byte)3, state.Page);
    AssertEqual((byte)2, state.Selector);
    state.AdvancePageToBoundTail(maxPage: 3);
    AssertEqual((byte)3, state.Page);

    state.DecrementPageOrClear(selectorWhenPageRemains: 2);
    AssertEqual((byte)2, state.Page);
    AssertEqual((byte)2, state.Selector);
    state.Set(selector: 2, page: 0, bound: 3);
    state.DecrementPageOrClear(selectorWhenPageRemains: 2);
    AssertEqual((byte)0, state.Page);
    AssertEqual((byte)0, state.Selector);
    AssertEqual((byte)3, state.Bound);

    state.Set(selector: 2, page: 1, bound: 5);
    state.ClearAfterQueueCopy();
    AssertEqual((byte)0, state.Selector);
    AssertEqual((byte)1, state.Page);
    AssertEqual((byte)5, state.Bound);
    state.ClearSelectorPair();
    AssertEqual((byte)0, state.Selector);
    AssertEqual((byte)0, state.Page);
    AssertEqual((byte)5, state.Bound);
}

static void DeferredTransferFlagGatesStandardDescriptorEmission()
{
    AssertEqual((byte)0x80, DeferredTransferFlag.MarkPending());
    AssertEqual((byte)0x00, DeferredTransferFlag.Clear());
    AssertTrue(DeferredTransferFlag.IsPending(0x80));
    AssertTrue(DeferredTransferFlag.IsPending(0xFF));
    AssertFalse(DeferredTransferFlag.IsPending(0x7F));

    AssertTrue(DeferredTransferFlag.ShouldFlushFrameGate(waitMarker: 0x80, flag: 0x80));
    AssertFalse(DeferredTransferFlag.ShouldFlushFrameGate(waitMarker: 0x00, flag: 0x80));
    AssertFalse(DeferredTransferFlag.ShouldFlushFrameGate(waitMarker: 0x80, flag: 0x00));

    AssertTrue(DeferredTransferFlag.ShouldFlushAfterAssetSelector(flag: 0x80, descriptorSlotActive: false));
    AssertFalse(DeferredTransferFlag.ShouldFlushAfterAssetSelector(flag: 0x80, descriptorSlotActive: true));

    AssertTrue(DeferredTransferFlag.ShouldRefreshImmediately(0x00));
    AssertFalse(DeferredTransferFlag.ShouldRefreshImmediately(0x80));
    AssertTrue(DeferredTransferFlag.ShouldRefreshPending(0x80, branch0061: 1));
    AssertFalse(DeferredTransferFlag.ShouldRefreshPending(0x80, branch0061: 0));

    var flush = DeferredTransferFlag.FlushStandard();
    AssertEqual((byte)0x00, flush.FlagValue);
    AssertEqual(0x7E4068, flush.Descriptor.SourceAddress);
    AssertEqual(0x0800, flush.Descriptor.LengthControl);
}

static void AssetSelectorRequestDecodesSlotsAndEmitsTransferDescriptors()
{
    var localBytes = new byte[0x20];
    localBytes[0x05] = 0x7A;

    AssertFalse(AssetSelectorRequest.IsActive(0x70));
    AssertTrue(AssetSelectorRequest.IsActive(0x91));
    AssertTrue(AssetSelectorRequest.TryDecode(0x01, localBytes, transferParameter: 0x1080) is null);

    var decoded = AssetSelectorRequest.TryDecode(0x91, localBytes, transferParameter: 0x1080)!;
    AssertEqual(1, decoded.SlotIndex);
    AssertEqual(0x0D05, decoded.SlotDataAddress);
    AssertEqual(0x0D41, decoded.SlotStatusAddress);
    AssertEqual((byte)0x7A, decoded.SlotData);
    AssertEqual(0x1080, decoded.TransferParameter);
    AssertEqual(AssetSelectorPointerFamily.Family90, decoded.PointerFamily);

    AssertEqual(AssetSelectorPointerFamily.FamilyA0, AssetSelectorRequest.GetPointerFamily(0xA3));
    AssertEqual(AssetSelectorPointerFamily.FamilyC0, AssetSelectorRequest.GetPointerFamily(0xC1));
    AssertEqual(AssetSelectorPointerFamily.Unknown, AssetSelectorRequest.GetPointerFamily(0xB0));

    var latch = AssetSelectorRequest.LatchResolvedPointer(0xA0, pointerWord: 0x2345, pointerBank: 0x02);
    AssertEqual(AssetSelectorPointerFamily.FamilyA0, latch.PointerFamily);
    AssertEqual((ushort)0x2345, latch.PointerWord);
    AssertEqual((byte)0x02, latch.PointerBank);

    var emission = AssetSelectorRequest.EmitTransferDescriptors(destinationOffset: 0x3000, pointerWord: 0x1200);
    AssertEqual((byte)0x00, emission.SelectorValue);
    AssertEqual(2, emission.Descriptors.Count);
    AssertEqual(0x3000, emission.Descriptors[0].DestinationOffset);
    AssertEqual(0x1200, emission.Descriptors[0].SourceOffset);
    AssertEqual((byte)0x7E, emission.Descriptors[0].SourceBank);
    AssertEqual(0x0100, emission.Descriptors[0].LengthControl);
    AssertEqual(0x3100, emission.Descriptors[1].DestinationOffset);
    AssertEqual(0x1400, emission.Descriptors[1].SourceOffset);
}

static void PostDamageControllerConsumesBattleResultStateBytes()
{
    var noHit = OpponentRecord();
    noHit.CurrentHp = 50;
    var noHitResult = PostDamageController.Apply(
        noHit,
        new BattleResultState(hitCount: 0, rank: 4, damage24: 0x0010),
        BattleSide.Opponent);
    AssertEqual(PostDamagePresentation.NoHitOrNoDamage, noHitResult.PresentationId);
    AssertEqual(50, noHit.CurrentHp);

    var rankZero = OpponentRecord();
    rankZero.CurrentHp = 50;
    var rankZeroResult = PostDamageController.Apply(
        rankZero,
        new BattleResultState(hitCount: 1, rank: 0, damage24: 0x0010),
        BattleSide.Opponent);
    AssertEqual(PostDamagePresentation.RankZero, rankZeroResult.PresentationId);
    AssertEqual(50, rankZero.CurrentHp);

    var rankOne = OpponentRecord();
    rankOne.CurrentHp = 50;
    var rankOneResult = PostDamageController.Apply(
        rankOne,
        new BattleResultState(hitCount: 1, rank: 1, damage24: 0x0010),
        BattleSide.Opponent);
    AssertEqual(PostDamagePresentation.RankOne, rankOneResult.PresentationId);
    AssertEqual(50, rankOne.CurrentHp);

    var zeroMagnitude = OpponentRecord();
    zeroMagnitude.CurrentHp = 50;
    var zeroMagnitudeResult = PostDamageController.Apply(
        zeroMagnitude,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0),
        BattleSide.Opponent);
    AssertEqual(PostDamagePresentation.RankOne, zeroMagnitudeResult.PresentationId);
    AssertEqual(50, zeroMagnitude.CurrentHp);

    var lowWord = OpponentRecord();
    lowWord.CurrentHp = 70000;
    var lowWordResult = PostDamageController.Apply(
        lowWord,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0x00FFFF),
        BattleSide.Opponent);
    AssertTrue(lowWordResult.SubtractedHp);
    AssertEqual(4465, lowWord.CurrentHp);

    var highByte = OpponentRecord();
    highByte.CurrentHp = 70000;
    var highByteResult = PostDamageController.Apply(
        highByte,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0x010000),
        BattleSide.Opponent);
    AssertTrue(highByteResult.Defeated);
    AssertEqual(0, highByte.CurrentHp);
    AssertEqual(PostDamageController.KoEffectId, highByte.CurrentEffectId);

    var protectedTarget = OpponentRecord();
    protectedTarget.CurrentHp = 70000;
    var protectedResult = PostDamageController.Apply(
        protectedTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0x010000),
        BattleSide.Opponent,
        sideSkipMode: DamageSideSkipMode.ProtectOpponentTarget);
    AssertTrue(protectedResult.SideSkipProtected);
    AssertEqual(70000, protectedTarget.CurrentHp);

    var ginyuTarget = OpponentRecord();
    ginyuTarget.CurrentHp = 70000;
    var ginyuResult = PostDamageController.Apply(
        ginyuTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0x010000),
        BattleSide.Opponent,
        scenarioId: PostDamageController.CaptainGinyuScenarioId,
        bodySwitchState: 1);
    AssertTrue(ginyuResult.OneHpExceptionApplied);
    AssertEqual(1, ginyuTarget.CurrentHp);
    AssertEqual(0x40, ginyuTarget.SlotFlags);
}

static void DamageSideSkipDecodesRaw1700MaskBits()
{
    AssertEqual(DamageSkipMask.None, DamageSideSkip.DecodeMask(0x80));
    AssertEqual(DamageSkipMask.Slot1400, DamageSideSkip.DecodeMask(0x81));
    AssertEqual(DamageSkipMask.Slot1440, DamageSideSkip.DecodeMask(0x82));
    AssertEqual(DamageSkipMask.Both, DamageSideSkip.DecodeMask(0x83));
    AssertTrue(DamageSideSkip.IsArmed(0x87));
    AssertTrue(DamageSideSkip.IsControlLatchSet(0x84));
    AssertFalse(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1400, 0x84));
    AssertFalse(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1440, 0x84));
    AssertTrue(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1400, 0x85));
    AssertFalse(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1440, 0x85));
    AssertFalse(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1400, 0x86));
    AssertTrue(DamageSideSkip.IsProtected(DamageExchangeSlot.Slot1440, 0x86));

    var reset = DamageSideSkip.ResetRawValue();
    AssertEqual(0, reset);
    AssertEqual(DamageSkipMask.None, DamageSideSkip.DecodeMask(reset));
}

static void PostDamageControllerAppliesRawSideSkipExchangeSlots()
{
    var normal = ApplyRawSideSkip(raw1700: 0x00, DamageExchangeSlot.Slot1400);
    AssertTrue(normal.Result.SubtractedHp);
    AssertFalse(normal.Result.SideSkipProtected);
    AssertEqual(80, normal.Target.CurrentHp);

    var protect1400 = ApplyRawSideSkip(raw1700: 0x01, DamageExchangeSlot.Slot1400);
    AssertTrue(protect1400.Result.SideSkipProtected);
    AssertEqual(100, protect1400.Target.CurrentHp);

    var mode1Allows1440 = ApplyRawSideSkip(raw1700: 0x01, DamageExchangeSlot.Slot1440);
    AssertTrue(mode1Allows1440.Result.SubtractedHp);
    AssertEqual(80, mode1Allows1440.Target.CurrentHp);

    var mode2Allows1400 = ApplyRawSideSkip(raw1700: 0x02, DamageExchangeSlot.Slot1400);
    AssertTrue(mode2Allows1400.Result.SubtractedHp);
    AssertEqual(80, mode2Allows1400.Target.CurrentHp);

    var protect1440 = ApplyRawSideSkip(raw1700: 0x02, DamageExchangeSlot.Slot1440);
    AssertTrue(protect1440.Result.SideSkipProtected);
    AssertEqual(100, protect1440.Target.CurrentHp);

    var protectBoth1400 = ApplyRawSideSkip(raw1700: 0x03, DamageExchangeSlot.Slot1400);
    var protectBoth1440 = ApplyRawSideSkip(raw1700: 0x83, DamageExchangeSlot.Slot1440);
    AssertTrue(protectBoth1400.Result.SideSkipProtected);
    AssertTrue(protectBoth1440.Result.SideSkipProtected);
    AssertEqual(100, protectBoth1400.Target.CurrentHp);
    AssertEqual(100, protectBoth1440.Target.CurrentHp);

    var bit2Only = ApplyRawSideSkip(raw1700: 0x84, DamageExchangeSlot.Slot1400);
    AssertTrue(bit2Only.Result.SubtractedHp);
    AssertEqual(80, bit2Only.Target.CurrentHp);

    var afterReset = ApplyRawSideSkip(DamageSideSkip.ResetRawValue(), DamageExchangeSlot.Slot1400);
    AssertTrue(afterReset.Result.SubtractedHp);
    AssertEqual(80, afterReset.Target.CurrentHp);

    var restoreState = new BattleState();
    var restoreTarget = OpponentRecord(cardId: 0);
    restoreTarget.QueuedCardId = 1;
    restoreTarget.CurrentHp = 100;
    restoreTarget.BaseBattlePower = 123450;
    restoreTarget.EffectiveBattlePower = 123450;
    var restoreResult = PostDamageController.Apply(
        restoreState,
        restoreTarget,
        new BattleResultState(hitCount: 1, rank: 4, damage24: 0x010000),
        DamageExchangeSlot.Slot1440,
        rawSideSkip1700: 0,
        isSpecialCard: cardId => cardId is 0 or 2);
    AssertTrue(restoreResult.BpX10Restored);
    AssertFalse(restoreResult.SubtractedHp);
    AssertFalse(restoreResult.Defeated);
    AssertEqual(PostDamagePresentation.BpX10Restored, restoreResult.PresentationId);
    AssertEqual((byte)1, restoreTarget.CardId);
    AssertEqual(12345L, restoreTarget.BaseBattlePower);
    AssertEqual(12345L, restoreTarget.EffectiveBattlePower);
    AssertEqual(100, restoreTarget.CurrentHp);
    AssertEqual(KoSideMarker.None, restoreState.SecondSideKoMarker);

    var sourceSlotTarget = OpponentRecord(cardId: 0);
    sourceSlotTarget.QueuedCardId = 1;
    sourceSlotTarget.CurrentHp = 100;
    sourceSlotTarget.BaseBattlePower = 123450;
    sourceSlotTarget.EffectiveBattlePower = 123450;
    var sourceSlotResult = PostDamageController.Apply(
        new BattleState(),
        sourceSlotTarget,
        new BattleResultState(hitCount: 1, rank: 4, damage24: 20),
        DamageExchangeSlot.Slot1400,
        rawSideSkip1700: 0,
        isSpecialCard: cardId => cardId == 0);
    AssertTrue(sourceSlotResult.BpX10Restored);
    AssertFalse(sourceSlotResult.SubtractedHp);
    AssertEqual((byte)1, sourceSlotTarget.CardId);
    AssertEqual(12345L, sourceSlotTarget.BaseBattlePower);
    AssertEqual(100, sourceSlotTarget.CurrentHp);

    foreach (var slot in new[] { DamageExchangeSlot.Slot1400, DamageExchangeSlot.Slot1440 })
    foreach (var presentation in new byte[] { 0, 0x7F, 0x80, 0xFF })
    {
        var transformed = OpponentRecord(cardId: 0x80);
        transformed.QueuedCardId = 0x81;
        transformed.CurrentHp = 100;
        transformed.BaseBattlePower = transformed.EffectiveBattlePower = 123450;
        var result = PostDamageController.Apply(new BattleState(), transformed,
            new BattleResultState(hitCount: 1, rank: 2, damage24: 20), slot, 0,
            isSpecialCard: id => id == 0, presentationState01D6: presentation);
        AssertEqual(presentation < 0x80, result.BpX10Restored);
        AssertEqual(presentation < 0x80 ? 100 : 80, transformed.CurrentHp);
        AssertEqual(presentation < 0x80 ? (byte)0x81 : (byte)0x80, transformed.CardId);
        AssertEqual(presentation < 0x80 ? 12345L : 123450L, transformed.BaseBattlePower);
    }

    foreach (var slot in new[] { DamageExchangeSlot.Slot1400, DamageExchangeSlot.Slot1440 })
    foreach (var scenario in new[] { 0, 0x51 })
    foreach (var switched in new[] { 0, 2 })
    {
        var empty = OpponentRecord(); empty.CurrentHp = 0; empty.SlotFlags = 0x40;
        var result = PostDamageController.Apply(empty, new BattleResultState(1, 2, 20), slot, 3, scenario, switched);
        var survives = slot == DamageExchangeSlot.Slot1440 && scenario == 0x51 && switched != 2;
        AssertTrue(result.SideSkipProtected); AssertFalse(result.SubtractedHp);
        AssertEqual(survives, result.OneHpExceptionApplied); AssertEqual(!survives, result.Defeated);
        AssertEqual(survives ? 1 : 0, empty.CurrentHp);
    }

    var queuedSpecialTarget = OpponentRecord(cardId: 0);
    queuedSpecialTarget.QueuedCardId = 2;
    queuedSpecialTarget.CurrentHp = 100;
    queuedSpecialTarget.BaseBattlePower = 123450;
    queuedSpecialTarget.EffectiveBattlePower = 123450;
    var queuedSpecialResult = PostDamageController.Apply(
        new BattleState(),
        queuedSpecialTarget,
        new BattleResultState(hitCount: 1, rank: 4, damage24: 20),
        DamageExchangeSlot.Slot1440,
        rawSideSkip1700: 0,
        isSpecialCard: cardId => cardId is 0 or 2);
    AssertFalse(queuedSpecialResult.BpX10Restored);
    AssertTrue(queuedSpecialResult.SubtractedHp);
    AssertEqual((byte)0, queuedSpecialTarget.CardId);
    AssertEqual(123450L, queuedSpecialTarget.BaseBattlePower);
    AssertEqual(80, queuedSpecialTarget.CurrentHp);

    static (PostDamageResult Result, BattleRecord Target) ApplyRawSideSkip(int raw1700, DamageExchangeSlot targetSlot)
    {
        var target = OpponentRecord();
        target.CurrentHp = 100;
        var result = PostDamageController.Apply(
            target,
            new BattleResultState(hitCount: 1, rank: 2, damage24: 20),
            targetSlot,
            raw1700);
        return (result, target);
    }
}

static void KoSideMarkersFollowSlotAndRefreshRules()
{
    var reset = KoSideMarker.Reset();
    AssertEqual(KoSideMarker.None, reset.FirstSideMarker);
    AssertEqual(KoSideMarker.None, reset.SecondSideMarker);

    var firstSideDefeated = KoSideMarker.MarkDefeated(DamageExchangeSlot.Slot1400);
    AssertEqual(KoSideMarker.Defeated, firstSideDefeated.FirstSideMarker);
    AssertEqual(KoSideMarker.None, firstSideDefeated.SecondSideMarker);

    var secondSideDefeated = KoSideMarker.MarkDefeated(DamageExchangeSlot.Slot1440);
    AssertEqual(KoSideMarker.None, secondSideDefeated.FirstSideMarker);
    AssertEqual(KoSideMarker.Defeated, secondSideDefeated.SecondSideMarker);

    AssertEqual(KoSideMarker.Idle, KoSideMarker.ComputeSingleSlotMarker(0x00));
    AssertEqual(KoSideMarker.SlotFlag20, KoSideMarker.ComputeSingleSlotMarker(0x20));
    AssertEqual(KoSideMarker.Defeated, KoSideMarker.ComputeSingleSlotMarker(0x24));
    AssertEqual(KoSideMarker.None, KoSideMarker.ConsumeForRefresh(KoSideMarker.Idle));
    AssertEqual(KoSideMarker.Defeated, KoSideMarker.ConsumeForRefresh(KoSideMarker.Defeated));
}

static void DefeatedPartyQueueMapsAndConsumesActorBits()
{
    var reset = DefeatedPartyQueue.Reset();
    AssertEqual(0, reset);
    AssertEqual(0x08, DefeatedPartyQueue.GetBitForActor(0x0A));
    AssertEqual(0, DefeatedPartyQueue.GetBitForActor(0x31));

    var queued = DefeatedPartyQueue.QueueActor(reset, 0x0A);
    queued = DefeatedPartyQueue.QueueActor(queued, 0x31);
    AssertEqual(0x08, queued);
    AssertTrue(DefeatedPartyQueue.ShouldBranchCommand62(queued));
    AssertFalse(DefeatedPartyQueue.ShouldBranchCommand62(0));

    var pair = DefeatedPartyQueue.SelectVisualActors(0x09);
    AssertEqual((byte)0x09, pair.FirstActorId);
    AssertEqual((byte)0x0A, pair.SecondActorId);
    AssertEqual(0, pair.RemainingBits);

    var single = DefeatedPartyQueue.SelectVisualActors(0x02);
    AssertEqual((byte)0x01, single.FirstActorId);
    AssertEqual(DefeatedPartyQueue.FallbackActorId, single.SecondActorId);
    AssertEqual(0, single.RemainingBits);

    var unknownRemaining = DefeatedPartyQueue.SelectVisualActors(0x80);
    AssertEqual(DefeatedPartyQueue.FallbackActorId, unknownRemaining.FirstActorId);
    AssertEqual(DefeatedPartyQueue.FallbackActorId, unknownRemaining.SecondActorId);
    AssertEqual(0x80, unknownRemaining.RemainingBits);
}

static void DefeatedPartyScenarioTransitionGateFollowsDocumentedRules()
{
    var active = PlayerRecord(cardId: 0x00, level: 0x2F);
    active.FavoriteCardStyle = 0x05;

    AssertTrue(DefeatedPartyScenarioTransition.ShouldTrigger(0x56, active, 0x08));
    AssertTrue(DefeatedPartyScenarioTransition.ShouldTrigger(0x6E, active, 0x08));
    AssertFalse(DefeatedPartyScenarioTransition.ShouldTrigger(0x55, active, 0x08));
    AssertFalse(DefeatedPartyScenarioTransition.ShouldTrigger(0x56, active, 0));

    var nonZeroActorClass = PlayerRecord(cardId: 0x10, level: 0x2F);
    AssertFalse(DefeatedPartyScenarioTransition.ShouldTrigger(0x56, nonZeroActorClass, 0x08));

    var blockedStyle = PlayerRecord(cardId: 0x00, level: 0x2F);
    blockedStyle.FavoriteCardStyle = 0x06;
    AssertFalse(DefeatedPartyScenarioTransition.ShouldTrigger(0x56, blockedStyle, 0x08));

    var lowLevel = PlayerRecord(cardId: 0x00, level: 0x2E);
    AssertFalse(DefeatedPartyScenarioTransition.ShouldTrigger(0x56, lowLevel, 0x08));
}

static void PostDamageControllerPublishesKoStateToBattleState()
{
    var firstSideState = new BattleState();
    var firstSideTarget = PlayerRecord(cardId: 0x0A);
    firstSideTarget.CurrentHp = 20;
    firstSideTarget.SlotFlags = 0x40;
    var firstSideResult = PostDamageController.Apply(
        firstSideState,
        firstSideTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 20),
        DamageExchangeSlot.Slot1400,
        rawSideSkip1700: 0);
    AssertTrue(firstSideResult.Defeated);
    AssertEqual(KoSideMarker.Defeated, firstSideState.FirstSideKoMarker);
    AssertEqual(KoSideMarker.None, firstSideState.SecondSideKoMarker);
    AssertEqual(0x08, firstSideState.DefeatedPartyBits);

    var secondSideState = new BattleState();
    var secondSideTarget = OpponentRecord(cardId: 0x09);
    secondSideTarget.CurrentHp = 20;
    secondSideTarget.SlotFlags = 0x40;
    var secondSideResult = PostDamageController.Apply(
        secondSideState,
        secondSideTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 20),
        DamageExchangeSlot.Slot1440,
        rawSideSkip1700: 0);
    AssertTrue(secondSideResult.Defeated);
    AssertEqual(KoSideMarker.None, secondSideState.FirstSideKoMarker);
    AssertEqual(KoSideMarker.Defeated, secondSideState.SecondSideKoMarker);
    AssertEqual(0, secondSideState.DefeatedPartyBits);

    var protectedState = new BattleState();
    var protectedTarget = PlayerRecord(cardId: 0x0A);
    protectedTarget.CurrentHp = 20;
    var protectedResult = PostDamageController.Apply(
        protectedState,
        protectedTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 20),
        DamageExchangeSlot.Slot1400,
        rawSideSkip1700: 1);
    AssertTrue(protectedResult.SideSkipProtected);
    AssertEqual(KoSideMarker.None, protectedState.FirstSideKoMarker);
    AssertEqual(KoSideMarker.None, protectedState.SecondSideKoMarker);
    AssertEqual(0, protectedState.DefeatedPartyBits);

    var ginyuState = new BattleState
    {
        ScenarioId = PostDamageController.CaptainGinyuScenarioId,
        BodySwitchState = 1
    };
    var ginyuTarget = OpponentRecord(cardId: 0x09);
    ginyuTarget.CurrentHp = 20;
    var ginyuResult = PostDamageController.Apply(
        ginyuState,
        ginyuTarget,
        new BattleResultState(hitCount: 1, rank: 2, damage24: 0x010000),
        DamageExchangeSlot.Slot1440,
        rawSideSkip1700: 0);
    AssertTrue(ginyuResult.OneHpExceptionApplied);
    AssertEqual(1, ginyuTarget.CurrentHp);
    AssertEqual(KoSideMarker.None, ginyuState.FirstSideKoMarker);
    AssertEqual(KoSideMarker.None, ginyuState.SecondSideKoMarker);
    AssertEqual(0, ginyuState.DefeatedPartyBits);
}

static void BattleTurnRunnerSelectsActionAndAppliesDamage()
{
    var player = PlayerRecord(cardId: 0x22, cardAttack: 8);
    player.CurrentHp = 100;
    player.MaxHp = 100;
    player.CurrentKi = 10;
    player.EffectiveBattlePower = 1000;

    var opponent = OpponentRecord(cardDefense: 2);
    opponent.CurrentHp = 300;
    opponent.MaxHp = 300;
    opponent.EffectiveBattlePower = 500;
    opponent.DefenseScale = 50;

    var state = new BattleState { ActiveSide = BattleSide.Player };
    state.PlayerRecords.Add(player);
    state.OpponentRecords.Add(opponent);

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x22,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 4, metadata: 0x01, scale: 12)
            })
    });

    var runner = new BattleTurnRunner(catalog, new SequenceRandomSource(0x00));
    var result = runner.Run(state);

    AssertTrue(result.PrioritySelection.FoundRecord);
    AssertEqual(0x12, result.ActionSelection!.ActionId);
    AssertTrue(result.Damage!.Damage > 0);
    AssertTrue(result.PostDamage!.SubtractedHp);
    AssertEqual(0x01, result.PostDamage.PresentationId);
    AssertTrue(opponent.CurrentHp < 300);
}

static void BattleTurnRunnerEmitsEventTrace()
{
    var player = PlayerRecord(cardId: 0x22, cardAttack: 8);
    player.CurrentHp = 100;
    player.MaxHp = 100;
    player.CurrentKi = 10;
    player.EffectiveBattlePower = 10000;

    var opponent = OpponentRecord(cardDefense: 2);
    opponent.CurrentHp = 20;
    opponent.MaxHp = 20;
    opponent.EffectiveBattlePower = 100;
    opponent.DefenseScale = 10;

    var state = new BattleState { ActiveSide = BattleSide.Player };
    state.PlayerRecords.Add(player);
    state.OpponentRecords.Add(opponent);

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x22,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 4, metadata: 0x01, scale: 12)
            })
    });

    var runner = new BattleTurnRunner(catalog, new SequenceRandomSource(0x00));
    var result = runner.Run(state);
    var events = result.Events;

    AssertEqual(7, events.Count);
    AssertEqual(BattleTurnEventKind.PrioritySelected, events[0].Kind);
    AssertEqual(new BattleActorRef(BattleSide.Player, 0), events[0].Actor!.Value);
    AssertEqual(BattleTurnEventKind.ActionSelected, events[1].Kind);
    AssertEqual((byte)0x12, events[1].ActionId!.Value);
    AssertEqual(BattleTurnEventKind.TargetSelected, events[2].Kind);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), events[2].Target!.Value);
    AssertEqual(BattleTurnEventKind.DamageCalculated, events[3].Kind);
    AssertTrue(events[3].Damage!.Value > 0);
    AssertEqual(BattleTurnEventKind.PresentationSelected, events[4].Kind);
    AssertEqual((byte)0x02, events[4].PresentationId!.Value);
    AssertEqual(BattleTurnEventKind.HpChanged, events[5].Kind);
    AssertEqual(20, events[5].PreviousHp!.Value);
    AssertEqual(0, events[5].CurrentHp!.Value);
    AssertEqual(BattleTurnEventKind.ActorDefeated, events[6].Kind);
}

static void BattleTurnRunnerCanApplyActionPropertyFlags()
{
    var withoutFlags = Run(applyActionPropertyFlags: false);
    AssertEqual(0, withoutFlags.Result.Damage!.Rank);
    AssertEqual(0, withoutFlags.Result.Events[3].DamageRank!.Value);
    AssertEqual(PostDamagePresentation.RankZero, withoutFlags.Result.PostDamage!.PresentationId);
    AssertEqual(100, withoutFlags.Target.CurrentHp);

    var withFlags = Run(applyActionPropertyFlags: true);
    AssertEqual(0, withFlags.Result.Damage!.Rank);
    AssertEqual(1, withFlags.Result.Events[3].DamageRank!.Value);
    AssertEqual(PostDamagePresentation.RankOne, withFlags.Result.PostDamage!.PresentationId);
    AssertEqual(100, withFlags.Target.CurrentHp);

    static (BattleTurnResult Result, BattleRecord Target) Run(bool applyActionPropertyFlags)
    {
        var player = PlayerRecord(cardId: 0x22, cardAttack: 0);
        player.CurrentHp = 100;
        player.MaxHp = 100;
        player.CurrentKi = 10;
        player.EffectiveBattlePower = 0;

        var opponent = OpponentRecord(cardDefense: 7);
        opponent.CurrentHp = 100;
        opponent.MaxHp = 100;
        opponent.EffectiveBattlePower = 1000;
        opponent.DefenseScale = 50;

        var state = new BattleState { ActiveSide = BattleSide.Player };
        state.PlayerRecords.Add(player);
        state.OpponentRecords.Add(opponent);

        var catalog = new ActionSelectionCatalog(new[]
        {
            new ActionOptionList(
                0x22,
                new[]
                {
                    new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 4, metadata: 0x40, scale: 1)
                })
        });

        var result = new BattleTurnRunner(catalog, new SequenceRandomSource(0x00)).Run(
            state,
            new BattleTurnOptions { ApplyActionPropertyFlags = applyActionPropertyFlags });

        return (result, opponent);
    }
}

static void BattleTurnRunnerEmitsStatusSkipEvent()
{
    var player = PlayerRecord();
    player.StatusCounter = 0x82;

    var state = new BattleState { ActiveSide = BattleSide.Player };
    state.PlayerRecords.Add(player);

    var runner = new BattleTurnRunner(
        new ActionSelectionCatalog(Array.Empty<ActionOptionList>()),
        new SequenceRandomSource(0x00));
    var result = runner.Run(state);

    AssertEqual(2, result.Events.Count);
    AssertEqual(BattleTurnEventKind.PrioritySelected, result.Events[0].Kind);
    AssertEqual(BattleTurnEventKind.StatusSkipped, result.Events[1].Kind);
    AssertEqual((byte)0x55, result.Events[1].VisualId!.Value);
    AssertEqual((byte)0x82, result.Events[1].PreviousStatusCounter!.Value);
    AssertEqual((byte)0x81, result.Events[1].CurrentStatusCounter!.Value);
}

static void BattleTurnRunnerCoversRepresentativeSelectorDamageRoutes()
{
    var rendererOnlyRoutes = new byte[]
    {
        0x01, 0x02, 0x05, 0x06, 0x08, 0x0A, 0x0E, 0x11,
        0x12, 0x14, 0x15, 0x16, 0x19, 0x1B, 0x1C, 0x1D,
        0x20, 0x23, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x2B,
        0x30
    };

    for (var index = 0; index < rendererOnlyRoutes.Length; index++)
    {
        RunRoute(rawActionId: rendererOnlyRoutes[index], cardId: (byte)(0x30 + index));
    }

    static void RunRoute(byte rawActionId, byte cardId)
    {
        var player = PlayerRecord(cardId: cardId, cardAttack: 8);
        player.CurrentHp = 100;
        player.MaxHp = 100;
        player.CurrentKi = 20;
        player.EffectiveBattlePower = 1200;

        var opponent = OpponentRecord(cardDefense: 3);
        opponent.CurrentHp = 240;
        opponent.MaxHp = 240;
        opponent.EffectiveBattlePower = 450;
        opponent.DefenseScale = 40;

        var state = new BattleState { ActiveSide = BattleSide.Player };
        state.PlayerRecords.Add(player);
        state.OpponentRecords.Add(opponent);

        var catalog = new ActionSelectionCatalog(new[]
        {
            new ActionOptionList(
                cardId,
                new[]
                {
                    new ActionListEntry(selectorKey: 0x01, actionId: rawActionId, kiCost: 2, metadata: 0x01, scale: 10)
                })
        });

        var result = new BattleTurnRunner(catalog, new SequenceRandomSource(0x00)).Run(state);

        AssertTrue(result.PrioritySelection.FoundRecord);
        AssertEqual(rawActionId, result.ActionSelection!.ActionId);
        AssertTrue(result.Damage!.Damage > 0);
        AssertTrue(result.PostDamage!.SubtractedHp);
        AssertEqual(BattleTurnEventKind.ActionSelected, result.Events[1].Kind);
        AssertEqual(rawActionId, result.Events[1].ActionId!.Value);
        AssertEqual(BattleTurnEventKind.DamageCalculated, result.Events[3].Kind);
        AssertTrue(opponent.CurrentHp < 240);
    }
}

static void ContentPackLoaderRoundTrips()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.core",
            Name = "Demo Pack",
            License = "CC0-1.0"
        },
        Characters =
        {
            new CharacterDefinition
            {
                Id = "demo.hero",
                Role = "playable",
                Stats = new StatBlock { Hp = 100, Ki = 50, Attack = 12, Defense = 8, Speed = 6 },
                ActionRefs = { "demo.energy_beam" }
            }
        },
        Actions =
        {
            new ActionDefinition
            {
                Id = "demo.energy_beam",
                Type = "energy",
                Target = "opponent",
                KiCost = 4,
                SelectorMetadata = 1,
                DamageScale = 12,
                EffectRefs = { "demo.beam_damage" },
                SpriteRefs = { ["projectile"] = "demo.beam" },
                SoundRefs = { ["cast"] = "demo.beam" }
            }
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.beam_damage",
                Kind = "damage",
                Operations =
                {
                    new EffectOperation { Op = "modifyHp", Target = "target", Amount = -10 }
                }
            }
        },
        Sprites =
        {
            new SpriteAsset
            {
                Id = "demo.beam",
                Kind = "animation",
                Path = "sprites/beam.png",
                MimeType = "image/png",
                FrameWidth = 32,
                FrameHeight = 32,
                Frames =
                {
                    new SpriteFrameRect { X = 0, Y = 0, Width = 32, Height = 32, PivotX = 16, PivotY = 30 },
                    new SpriteFrameRect { X = 32, Y = 0, Width = 32, Height = 32, PivotX = 16, PivotY = 30 }
                },
                Animations =
                {
                    new SpriteAnimation { Id = "demo.beam.fire", FrameIndexes = { 0, 1 }, Fps = 15, Loop = true }
                }
            }
        },
        Sounds =
        {
            new SoundAsset
            {
                Id = "demo.beam",
                Kind = "sfx",
                Path = "sounds/beam.wav",
                MimeType = "audio/wav",
                StartMs = 10,
                EndMs = 120
            }
        }
    };

    var json = ContentPackLoader.ToJson(pack);
    AssertTrue(json.Contains("\"$schema\"", StringComparison.Ordinal));
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
    var loaded = ContentPackLoader.Load(stream);
    AssertEqual("content-pack.schema.json", loaded.Schema);
    AssertEqual("demo.core", loaded.Metadata.PackId);
    AssertEqual("demo.hero", loaded.Characters[0].Id);
    AssertEqual(2, loaded.Sprites[0].Frames.Count);
    AssertEqual("demo.beam.fire", loaded.Sprites[0].Animations[0].Id);
    AssertEqual(1, loaded.Sprites[0].Animations[0].FrameIndexes[1]);
    AssertEqual(10, loaded.Sounds[0].StartMs);
    AssertEqual(120, loaded.Sounds[0].EndMs);
}

static void ContentPackLoaderRejectsDanglingReferences()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.core",
            Name = "Demo Pack",
            License = "CC0-1.0"
        },
        Characters =
        {
            new CharacterDefinition
            {
                Id = "demo.hero",
                ActionRefs = { "demo.missing_action" }
            }
        }
    };

    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("Unknown action id 'demo.missing_action'", StringComparison.Ordinal));
}

static void ContentPackLoaderRejectsInvalidIdSyntax()
{
    var pack = ValidationPack();
    pack.Characters[0].Id = "Demo Hero";

    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("Invalid id 'Demo Hero'", StringComparison.Ordinal));
}

static void ContentPackLoaderRejectsInvalidEnumValues()
{
    var pack = ValidationPack();
    pack.Actions[0].Type = "beam";

    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("Invalid value 'beam'", StringComparison.Ordinal));
    AssertTrue(ex.Message.Contains("actions[demo.attack].type", StringComparison.Ordinal));
}

static void ContentPackLoaderRejectsInvalidOperationRanges()
{
    var pack = ValidationPack();
    pack.Effects[0].Operations[0].Chance = 1.5;

    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("effects[demo.damage].operations[0].chance", StringComparison.Ordinal));
}

static void ContentPackLoaderValidatesAssetMetadata()
{
    var pack = ValidationPack();
    pack.Sprites.Add(new SpriteAsset
    {
        Id = "demo.sprite",
        Kind = "animation",
        Path = "sprites/demo.png",
        MimeType = "image/png"
    });
    pack.Sounds.Add(new SoundAsset
    {
        Id = "demo.sound",
        Kind = "sfx",
        Path = "sounds/demo.wav",
        MimeType = "audio/wav"
    });
    pack.Sprites[0].Frames.Add(new SpriteFrameRect { X = 0, Y = 0, Width = 16, Height = 16 });
    pack.Sprites[0].Animations.Add(new SpriteAnimation { Id = "demo.anim", FrameIndexes = { 0 }, Fps = 12 });
    ContentPackLoader.Validate(pack);

    pack.Sprites[0].Animations[0].FrameIndexes[0] = 1;
    var frameIndex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(frameIndex.Message.Contains("outside the sprite frame list", StringComparison.Ordinal));

    pack.Sprites[0].Animations[0].FrameIndexes[0] = 0;
    pack.Sounds[0].StartMs = 200;
    pack.Sounds[0].EndMs = 100;
    var soundClip = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(soundClip.Message.Contains("endMs", StringComparison.Ordinal));
}

static void ContentPackLoaderRejectsDanglingMapReferences()
{
    var pack = ValidationPack();
    pack.Maps.Add(new MapDefinition
    {
        Id = "demo.map",
        StartNodeRef = "demo.node.start",
        Nodes =
        {
            new MapNodeDefinition
            {
                Id = "demo.node.start",
                Kind = "start",
                EncounterRef = "demo.encounter.missing"
            }
        }
    });

    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("Unknown encounter id 'demo.encounter.missing'", StringComparison.Ordinal));
}

static void ContentPackLoaderValidatesEncounterRewards()
{
    var pack = ValidationPack();
    pack.Encounters.Add(new EncounterDefinition
    {
        Id = "demo.encounter.training",
        PlayerRefs = { "demo.hero" },
        OpponentRefs = { "demo.hero" },
        Rewards =
        {
            Experience = 25,
            Currency = 3,
            FlagRefs = { "demo.flag.reward" },
            StatBonuses =
            {
                new EncounterStatRewardDefinition
                {
                    CharacterRef = "demo.hero",
                    Stats = new StatBlock { Attack = 1 }
                }
            }
        }
    });

    ContentPackLoader.Validate(pack);

    pack.Encounters[0].Rewards.StatBonuses[0].CharacterRef = "demo.missing";
    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("Unknown character id 'demo.missing'", StringComparison.Ordinal));
}

static void ContentPackLoaderValidatesMetadataDependencies()
{
    var pack = ValidationPack();
    pack.Metadata.Homepage = "https://example.invalid/demo";
    pack.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
    {
        PackId = "demo.base",
        Version = "1.2.3"
    });
    pack.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
    {
        PackId = "demo.optional",
        Version = "0.1.x",
        Optional = true
    });

    var json = ContentPackLoader.ToJson(pack);
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
    var loaded = ContentPackLoader.Load(stream);

    AssertEqual("https://example.invalid/demo", loaded.Metadata.Homepage);
    AssertEqual(2, loaded.Metadata.Dependencies.Count);
    AssertEqual("demo.base", loaded.Metadata.Dependencies[0].PackId);
    AssertFalse(loaded.Metadata.Dependencies[0].Optional);
    AssertTrue(loaded.Metadata.Dependencies[1].Optional);

    pack.Metadata.Dependencies[0].Version = ">=1.0.0";
    var dependencyVersion = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(dependencyVersion.Message.Contains("Invalid dependency version", StringComparison.Ordinal));

    loaded.Metadata.Dependencies[0].PackId = loaded.Metadata.PackId;
    var self = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(loaded));
    AssertTrue(self.Message.Contains("Pack cannot depend on itself", StringComparison.Ordinal));

    pack.Metadata.Homepage = "relative/home";
    var homepage = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(homepage.Message.Contains("metadata.homepage", StringComparison.Ordinal));
}

static void ContentPackLoaderValidatesCampaignSystems()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.systems", "Demo Systems");
    ContentPackLoader.Validate(pack);

    pack.Shops[0].Entries[0].ItemRef = "demo.systems.item.missing";
    var itemRef = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(itemRef.Message.Contains("Unknown item id 'demo.systems.item.missing'", StringComparison.Ordinal));

    pack = ContentPackTemplates.CreateStarterPack("demo.systems", "Demo Systems");
    pack.LevelCurves[0].Levels[1].Experience = -1;
    var level = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(level.Message.Contains("levelCurves[demo.systems.curve.hero].levels[1].experience", StringComparison.Ordinal));

    pack = ContentPackTemplates.CreateStarterPack("demo.systems", "Demo Systems");
    pack.Campaigns[0].Scripts[1].Steps[2].EncounterRef = "demo.systems.encounter.missing";
    var encounter = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(encounter.Message.Contains("Unknown encounter id 'demo.systems.encounter.missing'", StringComparison.Ordinal));

    pack = ContentPackTemplates.CreateStarterPack("demo.systems", "Demo Systems");
    pack.Campaigns[0].Scripts[1].Steps[0].Quantity = 0;
    var grantItem = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(grantItem.Message.Contains("quantity must be greater than 0 for grantItem", StringComparison.Ordinal));
}

static void ContentPackDependencyCheckerMatchesVersions()
{
    AssertTrue(ContentPackDependencyChecker.IsVersionSatisfied("1.2.3", "1.2.3"));
    AssertTrue(ContentPackDependencyChecker.IsVersionSatisfied("1.2.x", "1.2.7"));
    AssertTrue(ContentPackDependencyChecker.IsVersionSatisfied("1.*", "1.9.0"));
    AssertFalse(ContentPackDependencyChecker.IsVersionSatisfied("1.2.3", "1.2.4"));
    AssertFalse(ContentPackDependencyChecker.IsVersionSatisfied("1.2.x", "1.3.0"));
    AssertFalse(ContentPackDependencyChecker.IsVersionSatisfied("1.2", "1.2.0"));
}

static void ContentPackLinterAcceptsExamplePack()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var warnings = ContentPackLinter.Lint(pack);

    AssertEqual(0, warnings.Count);
}

static void ContentPackLinterReportsAuthoringWarnings()
{
    var pack = ValidationPack();
    pack.Encounters.Add(new EncounterDefinition
    {
        Id = "demo.encounter.training",
        PlayerRefs = { "demo.hero" },
        OpponentRefs = { "demo.hero" }
    });
    pack.Cards[0].ActionRefs.Clear();
    pack.Actions[0].EffectRefs.Clear();
    pack.Effects[0].Operations.Clear();

    var warnings = ContentPackLinter.Lint(pack);

    AssertTrue(warnings.Any(warning => warning.Code == "CARD001"));
    AssertTrue(warnings.Any(warning => warning.Code == "CHAR002"));
    AssertTrue(warnings.Any(warning => warning.Code == "ACTION001"));
    AssertTrue(warnings.Any(warning => warning.Code == "EFFECT001"));
}

static void ContentPackLinterReportsUnreachableMapProgression()
{
    var pack = ValidationPack();
    pack.Encounters.Add(new EncounterDefinition
    {
        Id = "demo.encounter.training",
        PlayerRefs = { "demo.hero" },
        OpponentRefs = { "demo.hero" }
    });
    pack.Maps.Add(new MapDefinition
    {
        Id = "demo.map.broken",
        StartNodeRef = "demo.node.start",
        Nodes =
        {
            new MapNodeDefinition { Id = "demo.node.start", Kind = "start" },
            new MapNodeDefinition { Id = "demo.node.locked", Kind = "story" },
            new MapNodeDefinition { Id = "demo.node.island", Kind = "story" }
        },
        Routes =
        {
            new MapRouteDefinition
            {
                FromNodeRef = "demo.node.start",
                ToNodeRef = "demo.node.locked",
                RequirementFlag = "demo.flag.never"
            }
        }
    });

    var warnings = ContentPackLinter.Lint(pack);

    AssertTrue(warnings.Any(warning => warning.Code == "MAP003" && warning.Path.Contains("demo.node.locked", StringComparison.Ordinal)));
    AssertTrue(warnings.Any(warning => warning.Code == "MAP003" && warning.Path.Contains("demo.node.island", StringComparison.Ordinal)));
    AssertTrue(warnings.Any(warning => warning.Code == "MAP004"));
}

static void ContentPackReadinessCheckerAcceptsReadyPack()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.ready", "Demo Ready");

    var report = ContentPackReadinessChecker.Check(pack, maxRounds: 16);

    AssertTrue(report.IsReady);
    AssertFalse(report.HasWarnings);
    AssertTrue(report.AllEncountersComplete);
    AssertEqual(1, report.Encounters.Count);
    AssertEqual("demo.ready.encounter.training", report.Encounters[0].EncounterId);
    AssertEqual(BattleSide.Player, report.Encounters[0].Winner!.Value);
    AssertFalse(report.Encounters[0].ReachedRoundLimit);
    AssertEqual(25, report.Encounters[0].Rewards.Experience);
    AssertTrue(report.Encounters[0].Rewards.FlagRefs.Contains("demo.ready.flag.training_reward"));
}

static void ContentPackReadinessCheckerReportsRoundLimit()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.not_ready", "Demo Not Ready");

    var report = ContentPackReadinessChecker.Check(pack, maxRounds: 2);

    AssertFalse(report.IsReady);
    AssertFalse(report.HasWarnings);
    AssertFalse(report.AllEncountersComplete);
    AssertEqual(1, report.Encounters.Count);
    AssertFalse(report.Encounters[0].IsComplete);
    AssertTrue(report.Encounters[0].ReachedRoundLimit);
    AssertEqual(2, report.Encounters[0].RoundsRun);
    AssertEqual(2, report.Encounters[0].MaxRounds);
}

static void ContentPackTemplatesCreateLintCleanPacks()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.template", "Demo Template");

    AssertEqual("demo.template", pack.Metadata.PackId);
    AssertEqual("content-pack.schema.json", pack.Schema);
    AssertEqual("Demo Template", pack.Metadata.Name);
    AssertEqual(2, pack.Characters.Count);
    AssertEqual(2, pack.Cards.Count);
    AssertEqual(1, pack.Actions.Count);
    AssertEqual(1, pack.Effects.Count);
    AssertEqual(1, pack.Encounters.Count);
    AssertEqual(0, ContentPackLinter.Lint(pack).Count);

    var session = ContentBattleSession.FromEncounter(pack, "demo.template.encounter.training");
    var loop = ContentBattleLoopRunner.Run(session, maxRounds: 16);
    AssertTrue(loop.IsComplete);
    AssertEqual(BattleSide.Player, loop.Winner!.Value);
    AssertEqual("demo.template.map.training", pack.Maps[0].Id);

    var advanced = ContentPackTemplates.CreateAdvancedPack("demo.advanced_template", "Demo Advanced Template");
    var advancedSession = ContentBattleSession.FromEncounter(advanced, "demo.advanced_template.encounter.guardian_duel");
    var advancedLoop = ContentBattleLoopRunner.Run(advancedSession, maxRounds: 16);

    AssertEqual("demo.advanced_template", advanced.Metadata.PackId);
    AssertEqual("content-pack.schema.json", advanced.Schema);
    AssertEqual("Demo Advanced Template", advanced.Metadata.Name);
    AssertEqual(5, advanced.Actions.Count);
    AssertEqual(6, advanced.Effects.Count);
    AssertEqual(11, advanced.Sprites.Count);
    AssertEqual(6, advanced.Sounds.Count);
    AssertEqual(0, ContentPackLinter.Lint(advanced).Count);
    AssertTrue(advancedLoop.IsComplete);
    AssertEqual(BattleSide.Player, advancedLoop.Winner!.Value);
    AssertEqual(8, advancedLoop.Rounds.Count);

    var fromGenericFactory = ContentPackTemplates.CreatePack("demo.generic_template", template: ContentPackTemplates.AdvancedTemplate);
    AssertEqual("demo.generic_template.encounter.guardian_duel", fromGenericFactory.Encounters[0].Id);
}

static void ContentPackTemplateReadmeListsAssetsAndCommands()
{
    var starter = ContentPackTemplates.CreateStarterPack("demo.readme", "Demo Readme");
    var starterReadme = ContentPackTemplateReadme.Create(starter, ContentPackTemplates.StarterTemplate);

    AssertTrue(starterReadme.Contains("# Demo Readme", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("Template: `starter`", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("`sprites/impact.png`", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("`sounds/impact.wav`", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("PackTool assets \"content-pack.json\" --missing", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("PackTool check \"content-pack.json\" --check-assets --rounds 10", StringComparison.Ordinal));
    AssertTrue(starterReadme.Contains("PackTool doctor \"content-pack.json\" --rounds 10", StringComparison.Ordinal));

    var advanced = ContentPackTemplates.CreateAdvancedPack("demo.advanced_readme", "Demo Advanced Readme");
    var advancedReadme = ContentPackTemplateReadme.Create(advanced, ContentPackTemplates.AdvancedTemplate);

    AssertTrue(advancedReadme.Contains("Template: `advanced`", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("`sprites/focus-aura.png`", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("`sounds/map-theme.ogg`", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("PackTool assets \"content-pack.json\" --missing", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("PackTool check \"content-pack.json\" --check-assets --rounds 16", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("PackTool doctor \"content-pack.json\" --rounds 16", StringComparison.Ordinal));
    AssertTrue(advancedReadme.Contains("lotss-pack", StringComparison.Ordinal));

    var customReadme = ContentPackTemplateReadme.Create(starter, "custom", recommendedRounds: 12);
    AssertTrue(customReadme.Contains("Template: `custom`", StringComparison.Ordinal));
    AssertTrue(customReadme.Contains("PackTool check \"content-pack.json\" --check-assets --rounds 12", StringComparison.Ordinal));
    AssertTrue(customReadme.Contains("PackTool doctor \"content-pack.json\" --rounds 12", StringComparison.Ordinal));
}

static void ContentPackBundleReaderValidatesCompleteBundle()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle", "Demo Bundle");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle.zip");
        CreateTestBundle(bundlePath, pack, includeAssets: true);

        var bundle = ContentPackBundleReader.LoadFromFile(bundlePath);

        AssertEqual("demo.bundle", bundle.Pack.Metadata.PackId);
        AssertTrue(bundle.HasAllAssets);
        AssertEqual(0, bundle.MissingAssetEntryNames.Count);
        AssertEqual(5, bundle.RequiredAssetEntryNames.Count);
        AssertTrue(bundle.EntryNames.Contains(ContentPackBundleReader.ManifestEntryName));
        AssertEqual(0, bundle.DocumentEntryNames.Count);
        AssertTrue(bundle.EntryNames.Contains("sprites/impact.png"));
        AssertTrue(bundle.EntryNames.Contains("sounds/impact.wav"));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleReaderReportsMissingEntries()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_missing", "Demo Bundle Missing");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-missing.zip");
        CreateTestBundle(bundlePath, pack, includeAssets: false);

        var bundle = ContentPackBundleReader.LoadFromFile(bundlePath);

        AssertFalse(bundle.HasAllAssets);
        AssertEqual(5, bundle.MissingAssetEntryNames.Count);
        AssertTrue(bundle.MissingAssetEntryNames.Contains("sprites/hero-battle.png"));
        AssertTrue(bundle.MissingAssetEntryNames.Contains("sounds/impact.wav"));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleInstallerExtractsCompleteBundle()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_install", "Demo Bundle Install");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-install.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: true);

        var result = ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot);

        AssertEqual("demo.bundle_install", result.Pack.Metadata.PackId);
        AssertEqual(6, result.InstalledEntryNames.Count);
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, "content-pack.json")));
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, "sprites", "impact.png")));
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, "sounds", "impact.wav")));

        var installedPack = ContentPackLoader.LoadFromFile(Path.Combine(result.InstallDirectory, "content-pack.json"));
        AssertEqual("demo.bundle_install", installedPack.Metadata.PackId);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleInstallerRejectsMissingAssetsByDefault()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_missing_install", "Demo Bundle Missing Install");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-missing-install.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: false);

        var ex = AssertThrows<InvalidDataException>(() =>
            ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot));

        AssertTrue(ex.Message.Contains("missing required asset entries", StringComparison.OrdinalIgnoreCase));
        AssertFalse(Directory.Exists(Path.Combine(installRoot, "demo.bundle_missing_install")));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleInstallerInstallsWithSkippedAssets()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_skip_assets", "Demo Bundle Skip Assets");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-skip-assets.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: false);

        var result = ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot, checkAssets: false);

        AssertEqual("demo.bundle_skip_assets", result.Pack.Metadata.PackId);
        AssertEqual(Path.Combine(installRoot, "demo.bundle_skip_assets"), result.InstallDirectory);
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, ContentPackBundleReader.ManifestEntryName)));
        AssertTrue(Directory.Exists(result.InstallDirectory));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleReaderReportsDocumentEntries()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_docs", "Demo Bundle Docs");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-docs.zip");
        CreateTestBundle(bundlePath, pack, includeAssets: true, includeDocs: true);

        var bundle = ContentPackBundleReader.LoadFromFile(bundlePath);
        var installRoot = Path.Combine(tempDirectory, "installed");
        var result = ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot);

        AssertEqual(2, bundle.DocumentEntryNames.Count);
        AssertTrue(bundle.DocumentEntryNames.Contains("LICENSE.txt"));
        AssertTrue(bundle.DocumentEntryNames.Contains("README.md"));
        AssertTrue(bundle.EntryNames.Contains("README.md"));
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, "README.md")));
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, "LICENSE.txt")));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleInstallerChecksRequiredDependencies()
{
    var basePack = ContentPackTemplates.CreateStarterPack("demo.bundle_base", "Demo Bundle Base");
    var addonPack = ContentPackTemplates.CreateStarterPack("demo.bundle_addon", "Demo Bundle Addon");
    addonPack.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
    {
        PackId = "demo.bundle_base",
        Version = "1.0.0"
    });
    addonPack.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
    {
        PackId = "demo.bundle_optional",
        Version = "0.1.x",
        Optional = true
    });

    var tempDirectory = CreateTempDirectory();
    try
    {
        var baseBundlePath = Path.Combine(tempDirectory, "demo.bundle-base.zip");
        var addonBundlePath = Path.Combine(tempDirectory, "demo.bundle-addon.zip");
        var compatibleAddonBundlePath = Path.Combine(tempDirectory, "demo.bundle-addon-compatible.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(baseBundlePath, basePack, includeAssets: true);
        CreateTestBundle(addonBundlePath, addonPack, includeAssets: true);

        var ex = AssertThrows<InvalidDataException>(() =>
            ContentPackBundleInstaller.InstallFromFile(addonBundlePath, installRoot));

        AssertTrue(ex.Message.Contains("demo.bundle_base", StringComparison.Ordinal));
        AssertFalse(Directory.Exists(Path.Combine(installRoot, "demo.bundle_addon")));

        ContentPackBundleInstaller.InstallFromFile(baseBundlePath, installRoot);
        var mismatch = AssertThrows<InvalidDataException>(() =>
            ContentPackBundleInstaller.InstallFromFile(addonBundlePath, installRoot));
        AssertTrue(mismatch.Message.Contains("installed 0.1.0", StringComparison.Ordinal));

        addonPack.Metadata.Dependencies[0].Version = "0.1.x";
        CreateTestBundle(compatibleAddonBundlePath, addonPack, includeAssets: true);
        var result = ContentPackBundleInstaller.InstallFromFile(compatibleAddonBundlePath, installRoot);

        AssertEqual("demo.bundle_addon", result.Pack.Metadata.PackId);
        AssertTrue(File.Exists(Path.Combine(result.InstallDirectory, ContentPackBundleReader.ManifestEntryName)));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackBundleInstallerRejectsUnsafeEntries()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.bundle_unsafe", "Demo Bundle Unsafe");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.bundle-unsafe.zip");
        CreateUnsafeTestBundle(bundlePath, pack, "../escape.txt");

        var ex = AssertThrows<InvalidDataException>(() =>
            ContentPackBundleInstaller.InstallFromFile(bundlePath, Path.Combine(tempDirectory, "installed")));

        AssertTrue(ex.Message.Contains("Unsafe bundle entry path", StringComparison.Ordinal));
        AssertFalse(File.Exists(Path.Combine(tempDirectory, "escape.txt")));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackInstallScannerDiscoversInstalledPacks()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.scan", "Demo Scan");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.scan.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: true, includeDocs: true);
        ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot);

        var catalog = ContentPackInstallScanner.Scan(installRoot);

        AssertFalse(catalog.HasProblems);
        AssertEqual(0, catalog.Issues.Count);
        AssertEqual(1, catalog.Packs.Count);
        AssertEqual("demo.scan", catalog.Packs[0].Pack.Metadata.PackId);
        AssertTrue(catalog.Packs[0].HasAllAssets);
        AssertTrue(catalog.Packs[0].DocumentPaths.Contains("README.md"));
        AssertTrue(catalog.Packs[0].DocumentPaths.Contains("LICENSE.txt"));
        AssertTrue(catalog.Packs[0].Directory.EndsWith("demo.scan", StringComparison.Ordinal));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackInstallScannerDiscoversManifestOnlyInstalledPackWithoutAssets()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.scan_manifest_only", "Demo Scan Manifest Only");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var installRoot = Path.Combine(tempDirectory, "installed");
        WriteInstalledPack(installRoot, pack);

        var catalog = ContentPackInstallScanner.Scan(installRoot, checkAssets: false);

        AssertFalse(catalog.HasProblems);
        AssertEqual(0, catalog.Issues.Count);
        AssertEqual(1, catalog.Packs.Count);
        AssertEqual("demo.scan_manifest_only", catalog.Packs[0].Pack.Metadata.PackId);
        AssertTrue(catalog.Packs[0].HasAllAssets);
        AssertEqual(0, catalog.Packs[0].MissingAssets.Count);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackInstallScannerRejectsManifestOnlyInstalledPackWithAssets()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.scan_manifest_with_assets", "Demo Scan Manifest With Assets");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var installRoot = Path.Combine(tempDirectory, "installed");
        WriteInstalledPack(installRoot, pack);

        var catalog = ContentPackInstallScanner.Scan(installRoot);

        AssertTrue(catalog.HasProblems);
        AssertEqual(1, catalog.Packs.Count);
        AssertEqual("demo.scan_manifest_with_assets", catalog.Packs[0].Pack.Metadata.PackId);
        AssertFalse(catalog.Packs[0].HasAllAssets);
        AssertTrue(catalog.Packs[0].MissingAssets.Count > 0);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void InstalledContentPackCreatesRuntimeAndAssetResolver()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.installed_helpers", "Demo Installed Helpers");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.installed-helpers.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: true);
        ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot);

        var catalog = ContentPackInstallScanner.Scan(installRoot);
        var installed = catalog.Packs.Single();
        var runtime = installed.BuildRuntimeCatalog();
        var assetResolver = ContentAssetResolver.FromInstalledPack(installed);
        var sprite = assetResolver.ResolveSprite(installed.Pack.Sprites[0].Id);
        var installDirectory = Path.GetFullPath(installed.Directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
            Path.DirectorySeparatorChar;

        AssertEqual(installed.Pack.Sprites[0].Id, runtime.GetSprite(installed.Pack.Sprites[0].Id).Id);
        AssertTrue(sprite.FullPath.StartsWith(installDirectory, StringComparison.OrdinalIgnoreCase));
        AssertTrue(File.Exists(sprite.FullPath));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackInstallScannerReportsBrokenInstalls()
{
    var tempDirectory = CreateTempDirectory();
    try
    {
        var installRoot = Path.Combine(tempDirectory, "installed");
        var missingManifestDirectory = Path.Combine(installRoot, "missing_manifest");
        var invalidManifestDirectory = Path.Combine(installRoot, "invalid_manifest");
        var missingAssetsDirectory = Path.Combine(installRoot, "missing_assets");
        Directory.CreateDirectory(missingManifestDirectory);
        Directory.CreateDirectory(invalidManifestDirectory);
        Directory.CreateDirectory(missingAssetsDirectory);
        File.WriteAllText(
            Path.Combine(invalidManifestDirectory, ContentPackBundleReader.ManifestEntryName),
            "{ \"metadata\": { \"packId\": \"Bad Id\", \"name\": \"Bad\", \"version\": \"0.1.0\", \"license\": \"CC0-1.0\" } }");

        var pack = ContentPackTemplates.CreateStarterPack("demo.scan_missing_assets", "Demo Scan Missing Assets");
        File.WriteAllText(
            Path.Combine(missingAssetsDirectory, ContentPackBundleReader.ManifestEntryName),
            ContentPackLoader.ToJson(pack));

        var catalog = ContentPackInstallScanner.Scan(installRoot);

        AssertTrue(catalog.HasProblems);
        AssertEqual(1, catalog.Packs.Count);
        AssertEqual("demo.scan_missing_assets", catalog.Packs[0].Pack.Metadata.PackId);
        AssertFalse(catalog.Packs[0].HasAllAssets);
        AssertEqual(5, catalog.Packs[0].MissingAssets.Count);
        AssertEqual(2, catalog.Issues.Count);
        AssertTrue(catalog.Issues.Any(issue => issue.Message.Contains("Missing content-pack.json", StringComparison.Ordinal)));
        AssertTrue(catalog.Issues.Any(issue => issue.Message.Contains("Invalid id", StringComparison.Ordinal)));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackInstallScannerReportsMissingDependencies()
{
    var tempDirectory = CreateTempDirectory();
    try
    {
        var installRoot = Path.Combine(tempDirectory, "installed");
        var addon = ContentPackTemplates.CreateStarterPack("demo.addon", "Demo Addon");
        addon.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
        {
            PackId = "demo.base",
            Version = "1.0.0"
        });
        addon.Metadata.Dependencies.Add(new ContentPackDependencyDefinition
        {
            PackId = "demo.optional",
            Version = "0.1.x",
            Optional = true
        });

        WriteInstalledPack(installRoot, addon);
        var missing = ContentPackInstallScanner.Scan(installRoot, checkAssets: false);

        AssertTrue(missing.HasProblems);
        AssertEqual(1, missing.Packs.Count);
        AssertEqual(1, missing.Issues.Count);
        AssertTrue(missing.Issues[0].Message.Contains("Missing required dependency 'demo.base'", StringComparison.Ordinal));

        var basePack = ContentPackTemplates.CreateStarterPack("demo.base", "Demo Base");
        WriteInstalledPack(installRoot, basePack);
        var mismatch = ContentPackInstallScanner.Scan(installRoot, checkAssets: false);

        AssertTrue(mismatch.HasProblems);
        AssertEqual(2, mismatch.Packs.Count);
        AssertEqual(1, mismatch.Issues.Count);
        AssertTrue(mismatch.Issues[0].Message.Contains("does not satisfy required version '1.0.0'", StringComparison.Ordinal));

        basePack.Metadata.Version = "1.0.0";
        WriteInstalledPack(installRoot, basePack);
        var complete = ContentPackInstallScanner.Scan(installRoot, checkAssets: false);

        AssertFalse(complete.HasProblems);
        AssertEqual(2, complete.Packs.Count);
        AssertEqual(0, complete.Issues.Count);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentPackRuntimeBuilderCreatesActionCatalog()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var cardId = runtime.GetCardId("example.card.power_1");
    var actionId = runtime.GetActionId("example.energy_beam");
    AssertEqual((byte)0x00, cardId);
    AssertEqual((byte)0x01, actionId);
    AssertEqual(4, runtime.GetActionKiCost(actionId));

    var record = PlayerRecord(cardId: cardId);
    record.CurrentKi = 4;

    var result = ActionSelector.SelectAutomaticAction(
        BattleSide.Player,
        record,
        runtime.ActionSelectionCatalog);

    AssertEqual(actionId, result.ActionId);
    AssertEqual((byte)0x01, result.Metadata);
    AssertEqual((byte)0x0C, result.Scale);
    AssertEqual((byte)0x01, record.ActionMetadata);
    AssertEqual((byte)0x0C, record.ActionScale);
}

static void ContentPackCatalogBuilderCreatesLauncherSummary()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var catalog = ContentPackCatalogBuilder.Build(pack);

    AssertEqual("example.core", catalog.PackId);
    AssertEqual("Example Core", catalog.Name);
    AssertEqual(2, catalog.CardIds.Count);
    AssertEqual("example.card.power_1", catalog.CardIds[0].Id);
    AssertEqual((byte)0x00, catalog.CardIds[0].RuntimeId);
    AssertEqual(2, catalog.ActionIds.Count);
    AssertEqual((byte)0x01, catalog.ActionIds[0].RuntimeId);
    AssertEqual(2, catalog.Characters.Count);
    AssertEqual("example.hero", catalog.Characters[0].Id);
    AssertEqual("playable", catalog.Characters[0].Role);
    AssertEqual(1, catalog.Encounters.Count);
    AssertEqual("example.encounter.training", catalog.Encounters[0].Id);
    AssertEqual(25, catalog.Encounters[0].ExperienceReward);
    AssertEqual(1, catalog.Maps.Count);
    AssertEqual("example.map.training", catalog.Maps[0].Id);
    AssertEqual(3, catalog.Maps[0].NodeCount);
    AssertEqual(4, catalog.SpriteCount);
    AssertEqual(1, catalog.SoundCount);
    AssertTrue(catalog.AssetPaths.Contains("sprites/energy-beam.png"));
}

static void ContentPackRuntimeCatalogResolvesEncounters()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var encounter = runtime.GetEncounter("example.encounter.training");
    AssertEqual("Training Battle", encounter.Name);
    AssertEqual("example.hero", encounter.PlayerRefs[0]);
    AssertEqual("example.enemy", encounter.OpponentRefs[0]);
}

static void ContentPackRuntimeCatalogResolvesMaps()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var map = runtime.GetMap("example.map.training");

    AssertEqual("example.node.start", map.StartNodeRef);
    AssertEqual(3, map.Nodes.Count);
    AssertEqual(2, map.Routes.Count);
    AssertEqual("example.encounter.training", map.Nodes[1].EncounterRef);
    AssertEqual("example.flag.training_complete", map.Nodes[1].SetFlagOnEncounterComplete);
}

static void ContentEncounterRewardResolverExposesRewards()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var reward = ContentEncounterRewardResolver.Resolve(pack, "example.encounter.training");

    AssertEqual("example.encounter.training", reward.EncounterId);
    AssertEqual(25, reward.Experience);
    AssertEqual(3, reward.Currency);
    AssertTrue(reward.FlagRefs.Contains("example.flag.training_reward"));
    AssertEqual(1, reward.StatBonuses.Count);
    AssertEqual("example.hero", reward.StatBonuses[0].CharacterRef);
    AssertEqual(1, reward.StatBonuses[0].Attack);
}

static void ContentProgressionStateAppliesEncounterRewardsOnce()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var progression = new ContentProgressionState(pack.Metadata.PackId);

    var first = progression.ApplyEncounterRewards(pack, "example.encounter.training");
    AssertTrue(first.Applied);
    AssertEqual(25L, progression.Experience);
    AssertEqual(3L, progression.Currency);
    AssertTrue(progression.HasFlag("example.flag.training_reward"));
    AssertTrue(progression.HasCompletedEncounter("example.encounter.training"));
    AssertEqual(1, progression.GetCharacterStatBonus("example.hero").Attack);

    var second = progression.ApplyEncounterRewards(pack, "example.encounter.training");
    AssertFalse(second.Applied);
    AssertEqual(25L, progression.Experience);
    AssertEqual(3L, progression.Currency);
    AssertEqual(1, progression.GetCharacterStatBonus("example.hero").Attack);

    var restored = ContentProgressionState.FromSaveState(progression.CreateSaveState());
    AssertEqual("example.core", restored.PackId);
    AssertEqual(25L, restored.Experience);
    AssertEqual(3L, restored.Currency);
    AssertTrue(restored.HasFlag("example.flag.training_reward"));
    AssertTrue(restored.HasCompletedEncounter("example.encounter.training"));
    AssertEqual(1, restored.GetCharacterStatBonus("example.hero").Attack);
}

static void ContentProgressionStateGrantsPerCharacterExperience()
{
    // Authoring an encounter with a per-character XP grant should accumulate XP only against the
    // named character (not the global Experience pool), should be idempotent on the second apply,
    // and should round-trip through ContentProgressionSaveState.
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.charxp", "Demo Character XP");
    var encounter = pack.Encounters.First();
    encounter.Rewards.CharacterExperience.Add(new EncounterCharacterExperienceDefinition
    {
        CharacterRef = "demo.charxp.hero",
        Amount = 75
    });

    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var first = progression.ApplyEncounterRewards(pack, encounter.Id);
    AssertTrue(first.Applied);
    AssertEqual(1, first.Rewards.CharacterExperience.Count);
    AssertEqual("demo.charxp.hero", first.Rewards.CharacterExperience[0].CharacterRef);
    AssertEqual(75, first.Rewards.CharacterExperience[0].Amount);
    AssertEqual(75L, progression.GetCharacterExperience("demo.charxp.hero"));
    AssertEqual(0L, progression.GetCharacterExperience("demo.charxp.guardian"));

    // Replaying the same encounter must not double-grant XP.
    var second = progression.ApplyEncounterRewards(pack, encounter.Id);
    AssertFalse(second.Applied);
    AssertEqual(75L, progression.GetCharacterExperience("demo.charxp.hero"));

    // Direct AddCharacterExperience (e.g. quest reward) accumulates on top.
    var total = progression.AddCharacterExperience("demo.charxp.hero", 30);
    AssertEqual(105L, total);
    AssertEqual(105L, progression.GetCharacterExperience("demo.charxp.hero"));

    // Save round-trip preserves per-character XP.
    var restored = ContentProgressionState.FromSaveState(progression.CreateSaveState());
    AssertEqual(105L, restored.GetCharacterExperience("demo.charxp.hero"));
    AssertEqual(0L, restored.GetCharacterExperience("demo.charxp.guardian"));

    // Negative grants are rejected.
    AssertThrows<ArgumentOutOfRangeException>(() => progression.AddCharacterExperience("demo.charxp.hero", -1));
}

static void ContentCharacterProgressionResolvesLevelSnapshot()
{
    // ContentCharacterProgression should fold per-character XP through ContentLevelCurveResolver
    // and overlay any pack-applied stat bonuses on top of the curve's base stats.
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.charlevel", "Demo Character Level");
    var progression = new ContentProgressionState(pack.Metadata.PackId);

    // No XP yet -> level 1.
    var initial = ContentCharacterProgression.Resolve(pack, progression, "demo.charlevel.hero");
    AssertEqual(1, initial.Level);
    AssertEqual(0L, initial.Experience);
    AssertEqual(initial.BaseStats.Hp, initial.TotalStats.Hp);

    // Grant enough XP to clear level 2 threshold (advanced pack uses 50 XP for level 2).
    progression.AddCharacterExperience("demo.charlevel.hero", 60);
    var leveled = ContentCharacterProgression.Resolve(pack, progression, "demo.charlevel.hero");
    AssertEqual(2, leveled.Level);
    AssertEqual(60L, leveled.Experience);
    AssertTrue(leveled.ActionRefs.Contains("demo.charlevel.burst_beam"));
    AssertEqual(leveled.BaseStats.Hp, leveled.TotalStats.Hp);

    // Apply a stat bonus reward and confirm TotalStats includes it on top of the curve base.
    progression.ApplyEncounterRewards(new ContentEncounterRewardGrant(
        "demo.charlevel.bonus_event",
        experience: 0,
        currency: 0,
        flagRefs: Array.Empty<string>(),
        statBonuses: new[] { new ContentStatRewardGrant("demo.charlevel.hero", Hp: 10, Ki: 0, Attack: 2, Defense: 0, Speed: 0) }));

    var bonused = ContentCharacterProgression.Resolve(pack, progression, "demo.charlevel.hero");
    AssertEqual(leveled.BaseStats.Hp + 10, bonused.TotalStats.Hp);
    AssertEqual(leveled.BaseStats.Attack + 2, bonused.TotalStats.Attack);
    AssertEqual(10, bonused.BonusStats.Hp);
}

static void ContentInventoryAndShopServiceBuysAndSells()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.shop_flow", "Demo Shop Flow");
    var inventory = new ContentInventoryState(pack.Metadata.PackId);
    inventory.AddCurrency(10);

    var buy = ContentShopService.Buy(
        pack,
        "demo.shop_flow.shop.training",
        "demo.shop_flow.item.training_capsule",
        inventory,
        quantity: 1);

    AssertTrue(buy.Succeeded);
    AssertEqual("bought", buy.Reason);
    AssertEqual(5L, inventory.Currency);
    AssertEqual(1, inventory.GetItemQuantity("demo.shop_flow.item.training_capsule"));

    var sell = ContentShopService.Sell(
        pack,
        "demo.shop_flow.shop.training",
        "demo.shop_flow.item.training_capsule",
        inventory);

    AssertTrue(sell.Succeeded);
    AssertEqual("sold", sell.Reason);
    AssertEqual(7L, inventory.Currency);
    AssertEqual(0, inventory.GetItemQuantity("demo.shop_flow.item.training_capsule"));

    var poor = ContentShopService.Buy(
        pack,
        "demo.shop_flow.shop.training",
        "demo.shop_flow.item.training_capsule",
        inventory,
        quantity: 2);
    AssertFalse(poor.Succeeded);
    AssertEqual("insufficient-currency", poor.Reason);
}

static void ContentLevelCurvesAndEncounterTablesResolve()
{
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.tables", "Demo Tables");
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var levelOne = ContentLevelCurveResolver.ResolveForCharacter(pack, "demo.tables.hero", experience: 0);
    var levelTwo = ContentLevelCurveResolver.ResolveForCharacter(pack, "demo.tables.hero", experience: 50);

    AssertEqual(1, levelOne.Level);
    AssertEqual(120, levelOne.Stats.Hp);
    AssertEqual(2, levelTwo.Level);
    AssertTrue(levelTwo.ActionRefs.Contains("demo.tables.burst_beam"));

    var encounter = ContentEncounterTableResolver.Resolve(
        pack,
        "demo.tables.encounter_table.training_path",
        roll: 123,
        progression);

    AssertEqual("demo.tables.encounter.guardian_duel", encounter.Id);
}

static void OriginalRomExtractorDecodesMechanicsTables()
{
    var rom = new byte[0x100000];

    rom[0x00CB8B] = 0x0A;
    rom[0x00C584] = 0xC8;
    rom[0x00CB8C] = 0x06;
    rom[0x00C585] = 0x40;
    WriteUInt16(rom, 0x00DC1E, 0xDC60);
    WriteBytes(rom, 0x00DC60, 0xAD, 0x3C, 0x07, 0x20, 0x44, 0xBF, 0x68, 0xDC, 0x6B);
    for (var index = 0; index < 34; index++)
    {
        rom[0x01982F + index] = (byte)index;
        WriteUInt16(rom, 0x019851 + index * 2, 0x9898);
    }

    rom[0x01982F] = 0x07;
    WriteUInt16(rom, 0x019851, 0x9895);
    WriteBytes(rom, 0x019895, 0x00, 0x01, 0xFF);
    WriteBytes(rom, 0x019898, 0xFF);

    rom[0x013214] = 0x01;
    rom[0x013215] = 0x02;
    WriteUInt16(rom, 0x013216, 300);
    WriteUInt24(rom, 0x013218, 0x012345);
    WriteUInt16(rom, 0x01321B, 64);
    rom[0x01321D] = 9;
    rom[0x01321E] = 7;
    WriteUInt24(rom, 0x01321F, 0x010203);
    WriteUInt16(rom, 0x0137D2, 0xB8A4);
    WriteBytes(rom, 0x0138A4, 0x03, 0x00, 0x38, 0xFF);
    WriteUInt16(rom, 0x06829E, 0x2002);
    WriteBytes(
        rom,
        0x0E8CD0,
        1, 1, 1, 2, 2, 2, 2, 3,
        3, 3, 3, 3, 4, 4, 4, 4,
        4, 4, 5, 5, 5, 5, 5, 6,
        6, 6, 6, 7, 7, 7, 8, 8,
        1, 1, 1, 1, 1, 1, 1, 1,
        1, 1, 2, 2, 2, 2, 2, 2,
        2, 2, 2, 2, 3, 3, 3, 3,
        3, 3, 3, 3, 4, 4, 4, 4,
        1, 2, 3, 4, 4, 4, 4, 5,
        5, 5, 5, 5, 5, 6, 6, 6,
        6, 6, 6, 7, 7, 7, 7, 7,
        7, 8, 8, 8, 8, 8, 8, 8,
        1, 1, 1, 1, 2, 2, 2, 2,
        3, 3, 3, 3, 4, 4, 4, 4,
        5, 5, 5, 5, 6, 6, 6, 6,
        7, 7, 7, 7, 8, 8, 8, 8,
        1, 1, 1, 1, 1, 1, 1, 1,
        2, 2, 2, 2, 2, 2, 3, 3,
        6, 6, 7, 7, 7, 7, 7, 7,
        7, 8, 8, 8, 8, 8, 8, 8);
    WriteBytes(rom, 0x0E8D70, 0, 1, 2, 3, 4, 5, 6, 0, 1, 2, 3, 4, 5, 6, 1, 3);
    WriteBytes(rom, 0x01884B, 0x00, 0x02, 0x04, 0x04);
    rom[0x01884B + 0x38] = 12;
    WriteBytes(rom, 0x0E8E3A, 0xFF, 0x06, 0x08, 0x09);
    rom[0x0E8E3A + 0x38] = 0x21;
    WriteBytes(rom, 0x0E8FAB, 0x40, 0x60, 0x60, 0x60);
    rom[0x0E8FAB + 0x38] = 0x24;

    WriteUInt24(rom, 0x014155, 416);
    WriteUInt24(rom, 0x014158, 0);
    WriteUInt16(rom, 0x01415B, 80);
    WriteUInt16(rom, 0x01415D, 12);
    rom[0x01415F] = 4;
    rom[0x01850E + 11] = 3;

    WriteBytes(rom, 0x013F0B, 0x03, 0xFF, 0xFF, 0x04, 0x05);
    WriteUInt16(rom, 0x0156EA, 0xD74A);
    for (var index = 0; index < 64; index++)
    {
        rom[0x01574A + index] = (byte)(index % 6);
    }

    for (var index = 0; index < 64; index++)
    {
        rom[0x00B50A + index] = (byte)(index % 0x18);
    }

    WriteBytes(rom, 0x0088A8, 0xAD, 0x5F, 0x0D, 0x20, 0x44, 0xBF);
    WriteBytes(rom, 0x00A4EF, 0xAD, 0x66, 0x0D, 0x20, 0x44, 0xBF);
    WriteBytes(rom, 0x0197C5, 0xA9, 0x03, 0x85, 0x02, 0xA2, 0x00, 0x00, 0xBF, 0x2F, 0x98, 0x03, 0xCD, 0xBD, 0x01);
    WriteBytes(rom, 0x0187C5, 0xDA, 0xA9, 0x00, 0xEB, 0xA5, 0x10, 0xAA, 0xBF, 0x4B, 0x88, 0x03, 0x85, 0x00, 0x64, 0x01, 0xFA, 0x6B);
    WriteBytes(rom, 0x0288A6, 0x20, 0xB2, 0xB6, 0xB9, 0x12, 0x00, 0xF0, 0x11, 0x18, 0x69, 0x1F, 0xC9, 0x54, 0xD0, 0x07, 0x2C, 0x37, 0x0C, 0x70, 0x02, 0xA9, 0x59, 0x20, 0x8F, 0xC9);
    WriteBytes(rom, 0x02C98F, 0x85, 0xB7, 0xC9, 0x1E, 0xF0, 0x10, 0xA5, 0xB7, 0xC9, 0x12, 0xF0, 0x08, 0xC9, 0x15, 0xF0, 0x04, 0xC9, 0x17, 0xD0, 0x02, 0x64, 0xB0, 0x64, 0xB8, 0x64, 0xB9, 0x9C, 0x33, 0x14, 0x9C, 0x73, 0x14);
    WriteBytes(rom, 0x02AB0A, 0xB9, 0x12, 0x00, 0xF0, 0x31, 0xAA, 0xBF, 0x3A, 0x8E, 0x1D, 0x8D, 0xE0, 0x14, 0x9C, 0xE1, 0x14);
    WriteBytes(rom, 0x02BDAF, 0x20, 0xB2, 0xB6, 0xA9, 0x00, 0xEB, 0xB9, 0x12, 0x00, 0xAA, 0xBF, 0xAB, 0x8F, 0x1D, 0x29, 0x04);
    WriteBytes(rom, 0x02A584, 0x20, 0xB2, 0xB6, 0xA5, 0xB7, 0xC9, 0x23, 0xF0, 0x04, 0xC9, 0x3E, 0xD0, 0x15, 0xAD, 0x2C, 0x15);
    WriteBytes(rom, 0x02A5A3, 0xC9, 0x2A, 0xD0, 0x1A, 0xA2, 0x40, 0x00, 0xA9, 0x04, 0x85, 0xB6, 0x20, 0xB2, 0xB6, 0xB9, 0x01, 0x00, 0xA0, 0xFF, 0xFF);
    WriteBytes(rom, 0x02A5C1, 0xC9, 0x5F, 0xD0, 0x18, 0xA9, 0x05, 0x85, 0xB6, 0x20, 0xB2, 0xB6, 0xA9, 0x00, 0x99, 0x05, 0x00, 0x99, 0x06, 0x00);
    WriteBytes(rom, 0x02A5F7, 0xC9, 0x39, 0xD0, 0x17, 0xAD, 0x2C, 0x15, 0xF0, 0x09, 0xA9, 0x01, 0x85, 0x00, 0xA9, 0x02, 0x20, 0x0D, 0xA9);
    WriteBytes(rom, 0x02A612, 0xC9, 0x5A, 0xF0, 0x04, 0xC9, 0x3D, 0xD0, 0x3E, 0xB9, 0x20, 0x00, 0x99, 0x01, 0x00, 0xC2, 0x20, 0xB9, 0x07, 0x00);
    WriteBytes(rom, 0x02A394, 0xC9, 0x28, 0xD0, 0x16, 0xAD, 0xE8, 0x14, 0xC9, 0x02, 0xD0, 0x0F, 0xA9, 0x03, 0x8D, 0xCC, 0x14, 0x8D, 0xCD, 0x14, 0xA0, 0xFF, 0xFF, 0x8C, 0xCF, 0x14, 0x60);
    WriteBytes(rom, 0x02A650, 0xC9, 0x41, 0xD0, 0x1A, 0xA9, 0x01, 0x85, 0x00, 0xA5, 0x2F, 0x29, 0x03, 0xD0, 0x02, 0xE6, 0x00, 0xA9, 0x04, 0x20, 0x0D, 0xA9);
    WriteBytes(rom, 0x02A676, 0xC9, 0x44, 0xD0, 0x09, 0xA2, 0x00, 0x00, 0xA0, 0x50, 0x00, 0x4C, 0x07, 0xA9);
    WriteBytes(rom, 0x02A6BA, 0xC9, 0x4E, 0xD0, 0x42, 0xAD, 0xCC, 0x14, 0xF0, 0x34, 0xAD, 0xCD, 0x14, 0xC9, 0x02, 0x90, 0x2D);
    WriteBytes(rom, 0x02A776, 0xC9, 0x40, 0xD0, 0x32, 0xA0, 0x00, 0x00, 0xB9, 0x18, 0x0B, 0x09, 0x70, 0x99, 0x18, 0x0B);
    WriteBytes(rom, 0x02A7AC, 0xC9, 0x2B, 0xD0, 0x35, 0xA9, 0x00, 0xEB, 0xAD, 0xC3, 0x14, 0x4A, 0x4A, 0x4A, 0x4A, 0xAA, 0xC2, 0x20, 0xBF, 0x88, 0xA9, 0x05);
    WriteBytes(rom, 0x02A700, 0xC9, 0x4B, 0xD0, 0x72, 0xA9, 0x00, 0xEB, 0xAD, 0xC5, 0x14, 0x4A, 0x4A, 0x4A, 0x4A, 0xAA, 0xBF, 0x88, 0xA9, 0x05, 0x2D, 0x29, 0x15, 0xD0, 0x50);
    WriteBytes(rom, 0x02A7E5, 0xC9, 0x4C, 0xD0, 0x6A, 0xAD, 0xCC, 0x14, 0xF0, 0x64, 0xA2, 0x00, 0x00, 0xAD, 0xCD, 0x14, 0xC9, 0x02);
    WriteBytes(rom, 0x02A87B, 0xC9, 0x52, 0xD0, 0x17, 0xA9, 0x03, 0x85, 0xB6, 0xA9, 0x3A, 0x99, 0x01, 0x00, 0xA9, 0x80, 0x8D, 0x36, 0x0C, 0xA2, 0x00, 0x00, 0xA0, 0xFF, 0xFF);
    WriteBytes(rom, 0x02A5DD, 0xC9, 0x36, 0xF0, 0x0F, 0xC9, 0x37, 0xF0, 0x0B, 0xC9, 0x5E, 0xD0, 0x0E, 0xB9, 0x01, 0x00, 0xC9, 0x21, 0xD0, 0x06, 0xA2, 0x20);
    WriteBytes(rom, 0x02A8BD, 0xC9, 0x32, 0xF0, 0x0D, 0xC9, 0x56, 0xF0, 0x09, 0xC9, 0x51, 0xD0, 0x0B, 0xA9, 0x20, 0x8D, 0x27, 0x15, 0xA9, 0x80, 0x8D, 0x28, 0x15, 0x60);
    WriteBytes(rom, 0x02A8D4, 0xC9, 0x5B, 0xD0, 0x10, 0xEE, 0xE8, 0x14, 0xA9, 0x02, 0x85, 0xB6, 0xA2, 0x00, 0x00, 0xA0, 0x44, 0x00, 0x4C, 0x07, 0xA9);
    WriteBytes(rom, 0x02A853, 0xC9, 0x50, 0xD0, 0x24, 0xAD, 0xCC, 0x14, 0xD0, 0x05, 0x9C, 0xCD, 0x14, 0x80, 0x11, 0xA5, 0x2F, 0x29, 0x01, 0x1A);
    WriteBytes(rom, 0x0294A1, 0xDA, 0x48, 0x48, 0xA9, 0x00, 0xEB, 0x68, 0x0A, 0xAA, 0xC2, 0x20, 0xBF, 0x9E, 0x82, 0x0D, 0x85, 0x03);
    WriteBytes(rom, 0x0294D0, 0xA5, 0x03, 0x29, 0xF0, 0xD0, 0x18, 0xA5, 0x03, 0x29, 0x0F, 0x85, 0x02, 0xA5, 0x04, 0x29, 0xF0);
    WriteBytes(rom, 0x0294EE, 0x22, 0xA3, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x2F, 0x29, 0x1F, 0x05, 0x00, 0xAA, 0xBF, 0xD0, 0x8C, 0x1D);
    WriteBytes(rom, 0x029502, 0x22, 0xB5, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x31, 0x29, 0x1F, 0x05, 0x01, 0xAA, 0xBF, 0xD0, 0x8C, 0x1D);
    WriteBytes(rom, 0x029516, 0x22, 0xB5, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x31, 0x29, 0x0F, 0xAA, 0xBF, 0x70, 0x8D, 0x1D);
    WriteBytes(rom, 0x029528, 0xA5, 0x02, 0xF0, 0x24, 0xC9, 0x03, 0xB0, 0x14, 0xC9, 0x01, 0xD0, 0x04, 0xA5, 0x2F, 0x30, 0x18);
    WriteBytes(rom, 0x029544, 0xA5, 0x02, 0xC9, 0x03, 0xD0, 0x0A, 0xA5, 0x03, 0xC5, 0x05, 0xF0, 0xC6, 0xA5, 0x03, 0x80, 0x12);
    WriteBytes(rom, 0x02A056, 0xB9, 0x01, 0x0B, 0x22, 0xA1, 0x94, 0x05, 0xA5, 0x00, 0x99, 0x14, 0x0B, 0xA5, 0x01, 0x99, 0x15, 0x0B);
    WriteBytes(rom, 0x02A0C6, 0xB9, 0x01, 0x0E, 0x22, 0xA1, 0x94, 0x05, 0xA5, 0x00, 0x99, 0x14, 0x0E, 0xA5, 0x01, 0x99, 0x15, 0x0E);
    WriteBytes(rom, 0x0E8B6B, 0xA9, 0x53, 0x22, 0xA1, 0x94, 0x05, 0xA4, 0x00, 0x8C, 0xD8, 0x14, 0xA5, 0x02, 0x8D, 0xDA, 0x14);
    WriteBytes(rom, 0x0002A3, 0xC2, 0x20, 0xA5, 0x2F, 0x0A, 0x0A, 0x18, 0x65, 0x2F, 0x18, 0x69, 0x11, 0x00, 0x85, 0x2F);
    WriteBytes(rom, 0x0002B5, 0xC2, 0x20, 0xA5, 0x31, 0x0A, 0x0A, 0x18, 0x65, 0x31, 0x18, 0x69, 0x11, 0x00, 0x85, 0x31);
    WriteBytes(rom, 0x00CACB, 0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xC9, 0x0F, 0xD0, 0x0A);
    WriteBytes(rom, 0x01A92C, 0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xBF, 0x8B, 0xCB, 0x01, 0x8D, 0xB2, 0x07);
    WriteBytes(rom, 0x01A790, 0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xBF, 0x8B, 0xCB, 0x01, 0x8D, 0xB2, 0x07);
    WriteBytes(rom, 0x00EA74, 0xAD, 0x35, 0x0C, 0x09, 0x40, 0x8D, 0x35, 0x0C);
    WriteBytes(rom, 0x01D30B, 0xAD, 0xD8, 0x01, 0xC9, 0x48, 0xD0, 0x03, 0x4C, 0xA6, 0xD4);
    WriteBytes(rom, 0x01D315, 0xAD, 0xA1, 0x01, 0x10, 0x03, 0x4C, 0x83, 0xD4);
    WriteBytes(rom, 0x01D31D, 0xAD, 0xA0, 0x01, 0xC9, 0x05, 0xF0, 0x24);
    WriteBytes(rom, 0x01D324, 0xC9, 0x09, 0xD0, 0x03, 0x4C, 0xB9, 0xD3);
    WriteBytes(rom, 0x01D32B, 0xC9, 0x0B, 0xD0, 0x03, 0x4C, 0xCE, 0xD3);
    WriteBytes(rom, 0x01D332, 0xC9, 0x10, 0xD0, 0x03, 0x4C, 0x0A, 0xD4);
    WriteBytes(rom, 0x01D339, 0xC9, 0x16, 0xD0, 0x03, 0x4C, 0x2D, 0xD4);
    WriteBytes(rom, 0x01D340, 0xC9, 0x18, 0xD0, 0x03, 0x4C, 0x73, 0xD4);
    WriteBytes(rom, 0x01D348, 0xAD, 0x73, 0x01, 0x29, 0x20, 0xF0, 0x04);
    WriteBytes(rom, 0x01D3B9, 0xAD, 0x48, 0x16, 0x10, 0x0F, 0xAD, 0xD8, 0x01);
    WriteBytes(rom, 0x01D3CE, 0xAD, 0x48, 0x16, 0x10, 0x24, 0xAD, 0xD8, 0x01);
    WriteBytes(rom, 0x01D40A, 0xAD, 0x48, 0x16, 0x10, 0x0A, 0xAD, 0xD8, 0x01);
    WriteBytes(rom, 0x01D42D, 0xAD, 0x48, 0x16, 0x10, 0x1A, 0xAD, 0xD8, 0x01);
    WriteBytes(rom, 0x01D473, 0xAD, 0x71, 0x01, 0x4A, 0x90, 0x09);
    WriteBytes(rom, 0x01D483, 0xAD, 0x48, 0x16, 0x10, 0x0A, 0xAD, 0xD8, 0x01);
    WriteBytes(rom, 0x01D4A6, 0xA9, 0x05, 0x85, 0x27, 0xA9, 0xE1, 0x8D, 0xBC, 0x01);
    WriteBytes(rom, 0x01D378, 0xA9, 0x03, 0x8D, 0x5F, 0x0D, 0xEE, 0x60, 0x0D);
    WriteBytes(rom, 0x01D68F, 0xAD, 0x61, 0x16, 0x20, 0x00, 0x80);
    WriteBytes(rom, 0x01D6AD, 0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0xEE, 0x6E, 0x16);
    WriteBytes(rom, 0x01D6FF, 0xAD, 0x40, 0x0C, 0xD0, 0x27, 0xA0, 0xA8, 0x04);
    WriteBytes(rom, 0x01D72C, 0xAD, 0x64, 0x16, 0x30, 0x11, 0xAD, 0x40, 0x0C);
    WriteBytes(rom, 0x01D74B, 0xA9, 0x01, 0x22, 0xB0, 0xD4, 0x03, 0x90, 0x31);
    WriteBytes(rom, 0x01D785, 0x22, 0x01, 0xB3, 0x03, 0xAD, 0x40, 0x0C, 0xD0);
    WriteBytes(rom, 0x01D7A4, 0x22, 0x01, 0xB3, 0x03, 0xA9, 0x03, 0x22, 0x4D, 0xD7, 0x03);
    WriteBytes(rom, 0x01D7C4, 0x22, 0x01, 0xB3, 0x03, 0x22, 0x0F, 0xD8, 0x03);
    WriteBytes(rom, 0x01D7F6, 0xAD, 0x64, 0x16, 0x10, 0x04, 0x22, 0x42, 0xD7, 0x03);
    WriteBytes(rom, 0x01D800, 0x22, 0xBD, 0xB7, 0x03, 0xAD, 0x40, 0x0C, 0xC9, 0x03);
    WriteBytes(rom, 0x01D93B, 0xC2, 0x20, 0xA9, 0x40, 0x02, 0x8D, 0xA2, 0x01);
    WriteBytes(rom, 0x01D97F, 0xAD, 0x40, 0x0C, 0xC9, 0x01, 0xD0, 0x1E);
    WriteBytes(rom, 0x01D9A7, 0x6B);
    WriteBytes(rom, 0x01D9A8, 0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0x22, 0xBF, 0xB6, 0x01);
    WriteBytes(rom, 0x01DA35, 0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0x22, 0xBF, 0xB6, 0x01, 0x22, 0x24, 0x83, 0x00, 0x6B);
    WriteBytes(rom, 0x01DA43, 0x22, 0xB1, 0xD9, 0x03, 0x4C, 0x74, 0xDC);
    WriteBytes(rom, 0x01DA4A, 0x6B);
    WriteBytes(rom, 0x01DA55, 0x9C, 0x1B, 0x07, 0xA9, 0x05, 0x85, 0x27, 0x9C, 0xA1, 0x0E, 0xEE, 0x40, 0x0C, 0x6B);
    WriteBytes(rom, 0x01DA63, 0x9C, 0x66, 0x0D, 0x4C, 0xE0, 0xD7);
    WriteBytes(rom, 0x01D579, 0x6B);
    WriteBytes(rom, 0x01DA76, 0x22, 0xB1, 0xD9, 0x03, 0xAD, 0xC5, 0x10, 0xC9, 0x0A, 0xB0, 0x0C, 0xA0, 0x4B, 0x01, 0x22, 0xAC, 0x89, 0x00);
    WriteBytes(rom, 0x01DB92, 0xAD, 0x64, 0x16, 0x10, 0x06, 0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B, 0x22, 0xF4, 0xB7, 0x03);
    WriteBytes(rom, 0x01DB50, 0xEE, 0x60, 0x0D, 0xA0, 0x00, 0x00, 0x22, 0xAC, 0x89, 0x00, 0x6B);
    WriteBytes(rom, 0x01DBAC, 0xAD, 0x62, 0x16, 0x10, 0x06, 0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B, 0x22, 0xF4, 0xB7, 0x03);
    WriteBytes(rom, 0x01DBC6, 0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B);
    WriteBytes(rom, 0x01DBCC, 0x6B);
    WriteBytes(rom, 0x01DC5F, 0xA0, 0x17, 0x01, 0x22, 0xAC, 0x89, 0x00, 0x6B);
    WriteBytes(rom, 0x01DC67, 0xA0, 0x18, 0x01, 0x22, 0xAC, 0x89, 0x00, 0xA9, 0x01, 0x8D, 0x60, 0x0D, 0x6B);
    WriteBytes(rom, 0x01DC74, 0xA0, 0x00, 0x00, 0xB9, 0x00, 0x0B, 0x10, 0x07, 0xB9, 0x1C, 0x0B, 0xC9, 0x0B);
    WriteBytes(rom, 0x01DC94, 0x6B);
    WriteBytes(rom, 0x01DDCB, 0x6B);
    WriteBytes(rom, 0x01DDCC, 0x6B);
    WriteBytes(rom, 0x01DDCD, 0xA9, 0x01, 0x22, 0xB0, 0xD4, 0x03, 0xB0, 0x01, 0x6B, 0xAD, 0x40, 0x0C, 0xC9, 0x03, 0x90, 0xF8);
    WriteBytes(rom, 0x01DF91, 0x6B);
    WriteBytes(rom, 0x01DF92, 0xAD, 0x40, 0x0C, 0xC9, 0x03, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80);
    WriteBytes(rom, 0x01DFD8, 0xAD, 0x40, 0x0C, 0xC9, 0x07, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80);
    WriteBytes(rom, 0x01E009, 0x6B);
    WriteBytes(rom, 0x01E00A, 0xAD, 0x40, 0x0C, 0xC9, 0x03, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80);
    WriteBytes(rom, 0x01E093, 0xA9, 0x80, 0x8D, 0xD7, 0x01, 0xA9, 0x01, 0x8D, 0xD2, 0x01, 0x8D, 0xE2, 0x01, 0x6B);
    WriteBytes(rom, 0x01E098, 0xA9, 0x01, 0x8D, 0xD2, 0x01, 0x8D, 0xE2, 0x01, 0x6B);
    WriteBytes(rom, 0x01DDFA, 0xAD, 0x63, 0x16, 0xD0, 0x1E, 0x22, 0xD7, 0xB7, 0x03, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D);
    WriteBytes(rom, 0x01DE3A, 0x22, 0xCB, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x93, 0x00, 0x22, 0xAC, 0x89, 0x00);
    WriteBytes(rom, 0x01DE5E, 0xAD, 0x1B, 0x07, 0x30, 0x16, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D);
    WriteBytes(rom, 0x01DE7A, 0xAD, 0x1B, 0x07, 0x30, 0x1D, 0x9C, 0x1B, 0x12, 0xA9, 0x03, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12);
    WriteBytes(rom, 0x01DE9D, 0xAD, 0x63, 0x16, 0xD0, 0x0B, 0x9C, 0x04, 0x0D, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B);
    WriteBytes(rom, 0x01DEC8, 0xAD, 0x63, 0x16, 0xD0, 0x19, 0x22, 0xC7, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x8F, 0x00);
    WriteBytes(rom, 0x01DEF2, 0xAD, 0x63, 0x16, 0xD0, 0x17, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D);
    WriteBytes(rom, 0x01DF31, 0xAD, 0x63, 0x16, 0xD0, 0x1A, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D);
    WriteBytes(rom, 0x01DF67, 0xAD, 0x1B, 0x07, 0x30, 0x24, 0x9C, 0x89, 0x0D, 0x9C, 0x62, 0x16, 0x9C, 0x64, 0x16, 0xEE, 0x61, 0x16);
    WriteBytes(rom, 0x01DFAD, 0xAD, 0x1B, 0x07, 0x30, 0x25, 0x9C, 0x1B, 0x12, 0xA9, 0x04, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12);
    WriteBytes(rom, 0x01DFF7, 0xAD, 0x1B, 0x07, 0x30, 0x0C, 0x22, 0x6C, 0xDF, 0x03, 0xAD, 0x70, 0x01, 0x29, 0xF7, 0x8D, 0x70, 0x01, 0x6B);
    WriteBytes(rom, 0x01E02B, 0xAD, 0x63, 0x16, 0xD0, 0x08, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B, 0x9C, 0x63, 0x16, 0xEE, 0x62, 0x16, 0x22);
    WriteBytes(rom, 0x01E05F, 0xAD, 0x1B, 0x07, 0x30, 0x06, 0x9C, 0x63, 0x16, 0xEE, 0x62, 0x16, 0x6B);
    WriteBytes(rom, 0x01E06B, 0x22, 0x6C, 0xDF, 0x03, 0xA9, 0x80, 0x8D, 0x24, 0x00, 0x8D, 0xD4, 0x01, 0xA9, 0x84, 0x22, 0xA1, 0x85, 0x04);
    WriteBytes(rom, 0x01E0B1, 0x6B);
    WriteBytes(rom, 0x01E0B2, 0xAD, 0x1B, 0x07, 0x30, 0x03, 0x9C, 0x89, 0x0D, 0x6B);
    WriteBytes(rom, 0x01E0BB, 0xAD, 0x1B, 0x07, 0x30, 0x4C, 0xA9, 0x00, 0xEB, 0xAD, 0xBB, 0x01, 0xC2, 0x20, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0xA8);
    WriteBytes(rom, 0x01E130, 0xAD, 0x1B, 0x07, 0x30, 0x1A, 0x9C, 0x89, 0x0D, 0xA9, 0x02, 0x8D, 0x61, 0x16, 0xA9, 0x02, 0x85, 0x24);
    WriteBytes(rom, 0x01E160, 0xAD, 0x1B, 0x07, 0x30, 0x1D, 0xA9, 0x00, 0x85, 0x24, 0xA9, 0xA1, 0x8D, 0x16, 0x07, 0xA9, 0x03, 0x85, 0x25);
    WriteBytes(rom, 0x01E183, 0xEE, 0x61, 0x16, 0x6B);
    WriteBytes(rom, 0x01E187, 0xAD, 0x1B, 0x07, 0x30, 0x03, 0xEE, 0x61, 0x16, 0x6B);
    WriteBytes(rom, 0x01E190, 0xAD, 0xA3, 0x0E, 0xC9, 0x55, 0xF0, 0x30, 0xAD, 0x40, 0x0C, 0xC9, 0x04, 0xD0, 0x29);
    WriteBytes(rom, 0x01E1C8, 0xAD, 0x40, 0x0C, 0xCF, 0xE0, 0x2A, 0x7E, 0x90, 0x1D, 0x22, 0x2E, 0xE2, 0x03);
    WriteBytes(rom, 0x01E21E, 0x6B);
    WriteBytes(rom, 0x01DF7F, 0x9C, 0x67, 0x0D, 0x9C, 0x7D, 0x0D, 0x9C, 0x7E, 0x0D);
    WriteBytes(rom, 0x0E8A85, 0x85, 0x11, 0xAD, 0xB2, 0x01, 0xF0, 0x13);

    var report = LotssOriginalRomExtractor.Extract(rom);
    AssertEqual(47, report.Items.Count);
    AssertEqual(105, report.Battlers.Count);
    AssertEqual(112, report.EncounterGroups.Count);
    AssertEqual(26, report.MapEncounterTables.Count);
    AssertEqual(0, report.HeaderSize);

    var item = report.Items[0];
    AssertEqual(10, item.Price);
    AssertFalse(item.IsPriceless);
    AssertTrue(item.UsableInBattle);
    AssertTrue(item.UsableOnField);
    AssertTrue(item.DisplayAlliesWindow);
    AssertEqual(0xDC60, item.UseScriptPointer);
    AssertEqual(0x00DC60, item.UseScriptPcOffset);
    AssertEqual(0x81DC60, item.UseScriptIdaAddress);
    var itemScript = report.SupportScripts.ItemScripts.Single(script => script.Pointer == 0xDC60);
    AssertTrue(itemScript.DispatcherVerified);
    AssertEqual(1, itemScript.StateHandlers.Count);
    AssertEqual(0xDC68, itemScript.StateHandlers[0].Pointer);
    AssertEqual(0x00DC68, itemScript.StateHandlers[0].PcOffset);
    AssertEqual(1, itemScript.HandlerSummaries.Count);
    AssertTrue(itemScript.HandlerSummaries[0].Tags.Contains("return"));
    AssertEqual(34, report.ShopInventories.Count);
    AssertEqual(0x07, report.ShopInventories[0].SelectorKey);
    AssertEqual(0x9895, report.ShopInventories[0].Pointer);
    AssertEqual(0x019895, report.ShopInventories[0].PcOffset);
    AssertTrue(report.ShopInventories[0].Terminated);
    AssertEqual(2, report.ShopInventories[0].Entries.Count);
    AssertEqual(0, report.ShopInventories[0].Entries[0].ItemIndex);
    AssertEqual(10, report.ShopInventories[0].Entries[0].Price);
    AssertEqual(1, report.ShopInventories[0].Entries[1].ItemIndex);
    AssertEqual(6, report.ShopInventories[0].Entries[1].Price);
    AssertEqual(0, report.ShopInventories[1].Entries.Count);

    var battler = report.Battlers[0];
    AssertEqual(0x012345, battler.BattlePower);
    AssertEqual(300, battler.Health);
    AssertEqual(3, battler.SkillIds.Count);
    AssertEqual(0x38, battler.SkillIds[1]);
    AssertEqual(72, report.ActionMetadata.Actions.Count);
    AssertTrue(report.ActionMetadata.Sites.All(site => site.Verified));
    AssertEqual(0, report.ActionMetadata.Actions[0].KiCost);
    AssertEqual(0xFF, report.ActionMetadata.Actions[0].VisualIdRaw);
    AssertFalse(report.ActionMetadata.Actions[0].VisualId.HasValue);
    AssertEqual(0x40, report.ActionMetadata.Actions[0].PropertyFlagsRaw);
    AssertEqual(12, report.ActionMetadata.Actions[0x38].KiCost);
    AssertEqual(0x21, report.ActionMetadata.Actions[0x38].VisualId!.Value);
    AssertEqual(0x24, report.ActionMetadata.Actions[0x38].PropertyFlagsRaw);
    AssertTrue(report.ActionMetadata.Actions[0x38].PropertyFlagBits.SequenceEqual(new[] { 2, 5 }));
    AssertTrue(report.ActionMetadata.Actions[0x38].UsedByBattlerIndexes.Contains(0));
    AssertTrue(report.ActionMetadata.Actions[0x38].UsedByPlayerBattlers);
    AssertEqual(72, report.ActionEffects.Actions.Count);
    AssertTrue(report.ActionEffects.Sites.All(site => site.Verified));
    AssertEqual(24, report.ActionEffects.Classifications.Count);
    AssertTrue(report.ActionEffects.Classifications.All(classification => classification.Verified));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x28 && classification.Tags.Contains("original.effect.staged_result_force")));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x2B && classification.Tags.Contains("original.effect.defense_debuff")));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x3D && classification.Tags.Contains("original.effect.bp_x10")));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x50 && classification.Tags.Contains("original.status_bit.08")));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x5A && classification.Tags.Contains("original.effect.copy_slot_20_to_card")));
    AssertTrue(report.ActionEffects.Classifications.Any(classification =>
        classification.EffectId == 0x5F && classification.Tags.Contains("original.effect.zero_active_ki")));
    AssertFalse(report.ActionEffects.Actions[0].PrimaryEffectId.HasValue);
    AssertEqual(0x20, report.ActionEffects.Actions[1].PrimaryEffectId!.Value);
    AssertEqual(0x54, report.ActionEffects.Actions[0x35].PrimaryEffectId!.Value);
    AssertTrue(report.ActionEffects.Actions[0x35].AlternateEffectIds.SequenceEqual(new[] { 0x59 }));
    AssertEqual(5, report.CardSetup.ValueProfiles.Count);
    AssertEqual(16, report.CardSetup.StyleTable.Entries.Count);
    AssertEqual(105, report.CardSetup.ActorPolicies.Count);
    AssertTrue(report.CardSetup.Sites.All(site => site.Verified));
    var expectedCardProfiles = new[]
    {
        new[]
        {
            1, 1, 1, 2, 2, 2, 2, 3,
            3, 3, 3, 3, 4, 4, 4, 4,
            4, 4, 5, 5, 5, 5, 5, 6,
            6, 6, 6, 7, 7, 7, 8, 8
        },
        new[]
        {
            1, 1, 1, 1, 1, 1, 1, 1,
            1, 1, 2, 2, 2, 2, 2, 2,
            2, 2, 2, 2, 3, 3, 3, 3,
            3, 3, 3, 3, 4, 4, 4, 4
        },
        new[]
        {
            1, 2, 3, 4, 4, 4, 4, 5,
            5, 5, 5, 5, 5, 6, 6, 6,
            6, 6, 6, 7, 7, 7, 7, 7,
            7, 8, 8, 8, 8, 8, 8, 8
        },
        new[]
        {
            1, 1, 1, 1, 2, 2, 2, 2,
            3, 3, 3, 3, 4, 4, 4, 4,
            5, 5, 5, 5, 6, 6, 6, 6,
            7, 7, 7, 7, 8, 8, 8, 8
        },
        new[]
        {
            1, 1, 1, 1, 1, 1, 1, 1,
            2, 2, 2, 2, 2, 2, 3, 3,
            6, 6, 7, 7, 7, 7, 7, 7,
            7, 8, 8, 8, 8, 8, 8, 8
        }
    };
    for (var profileIndex = 0; profileIndex < expectedCardProfiles.Length; profileIndex++)
    {
        var profile = report.CardSetup.ValueProfiles[profileIndex];
        AssertEqual(profileIndex, profile.Index);
        AssertEqual(0x0E8CD0 + profileIndex * 32, profile.PcOffset);
        AssertTrue(profile.Entries.SequenceEqual(expectedCardProfiles[profileIndex]));
    }

    AssertDistribution(report.CardSetup.ValueProfiles[0].Distribution, (1, 3), (2, 4), (3, 5), (4, 6), (5, 5), (6, 4), (7, 3), (8, 2));
    AssertDistribution(report.CardSetup.ValueProfiles[1].Distribution, (1, 10), (2, 10), (3, 8), (4, 4));
    AssertDistribution(report.CardSetup.ValueProfiles[2].Distribution, (1, 1), (2, 1), (3, 1), (4, 4), (5, 6), (6, 6), (7, 6), (8, 7));
    AssertDistribution(report.CardSetup.ValueProfiles[3].Distribution, (1, 4), (2, 4), (3, 4), (4, 4), (5, 4), (6, 4), (7, 4), (8, 4));
    AssertDistribution(report.CardSetup.ValueProfiles[4].Distribution, (1, 8), (2, 6), (3, 2), (6, 2), (7, 7), (8, 7));
    AssertTrue(report.CardSetup.StyleTable.Entries.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 0, 1, 2, 3, 4, 5, 6, 1, 3 }));
    AssertDistribution(report.CardSetup.StyleTable.Distribution, (0, 2), (1, 3), (2, 2), (3, 3), (4, 2), (5, 2), (6, 2));
    var cardSetup = report.CardSetup.ActorPolicies[0];
    AssertEqual(0x2002, cardSetup.SetupWord);
    AssertTrue(cardSetup.UsesPackedProfileNibbles);
    AssertEqual(2, cardSetup.AttackProfile);
    AssertEqual(0, cardSetup.DefenseProfile);
    AssertEqual(2, cardSetup.ModeSeed);
    AssertEqual("mode5_gate_high", cardSetup.ModePolicy);
    AssertEqual(1, cardSetup.DefaultMode);

    AssertEqual(48, report.LevelCurves[0].Levels.Count);
    AssertEqual(416, report.LevelCurves[0].Levels[0].BattlePower);
    AssertEqual(80, report.LevelCurves[0].Levels[0].Health);
    AssertEqual(3, report.LevelCurves[11].Levels.Count);

    AssertFalse(report.EncounterGroups[0].Slots[0].HasValue);
    AssertEqual(3, report.EncounterGroups[0].Slots[2]!.Value);
    AssertEqual(4, report.EncounterGroups[0].Slots[3]!.Value);
    AssertEqual(0xD74A, report.MapEncounterTables[0].Pointer);
    AssertEqual(64, report.MapEncounterTables[0].GroupIndexes.Count);
    AssertEqual(5, report.MapEncounterTables[0].GroupIndexes[5]);
    AssertEqual(64, report.MessageFlow.SelectorToControlStates.Count);
    AssertEqual(31, report.MessageFlow.ControlStateHandlerTable.Handlers.Count);
    AssertEqual(80, report.MessageFlow.SelectorHandlerTable.Handlers.Count);
    AssertTrue(report.SupportScripts.DispatchSignaturePcOffsets.Contains(0x00DC60));
    AssertTrue(report.Economy.Sites.Any(site => site.Label == "shop inventory list builder" && site.Verified));
    AssertTrue(report.Economy.Sites.Any(site => site.Label == "shop buy debit flow" && site.Verified));
    AssertTrue(report.Economy.Sites.Any(site => site.Label == "shop sell refund flow" && site.Verified));
    AssertTrue(report.BattleEventTokens.Sites.Any(site => site.Label == "battle token scan helper" && site.Verified));
    AssertTrue(report.ScriptedActorInjection.Sites.Any(site => site.Label == "story writer for Yajirobe support" && site.Verified));
    AssertTrue(report.CampaignVm.MessageControlDispatcherSignatures.Any(site => site.PcOffset == 0x0088A8));
    AssertTrue(report.CampaignVm.PhaseDispatcherSignatures.Any(site => site.PcOffset == 0x01D68F));
    AssertTrue(report.CampaignVm.KnownSites.Any(site => site.Label == "external message/control producer" && site.Verified));
    AssertEqual(15, report.CampaignVm.KnownPointerTables.Count);
    AssertEqual(12, report.CampaignVm.KnownPointerTables[0].Handlers.Count);
    AssertEqual(7, report.CampaignVm.KnownPointerTables[^1].Handlers.Count);
    AssertTrue(report.CampaignVm.StateAccessPatterns.Any(pattern => pattern.Label == "$0D5F writes" && pattern.PcOffsets.Contains(0x01D37A)));
    AssertEqual(8, report.CampaignVm.BranchRules.Count);
    AssertTrue(report.CampaignVm.BranchRules.All(rule => rule.Verified));
    AssertTrue(report.CampaignVm.BranchRules.Any(rule => rule.StateByte == "$01A0" && rule.MatchValue == 0x18 && rule.TargetPcOffset == 0x01D473));
    AssertEqual(8, report.CampaignVm.BranchTargets.Count);
    AssertTrue(report.CampaignVm.BranchTargets.All(target => target.Verified));
    AssertTrue(report.CampaignVm.BranchTargets.Any(target => target.PcOffset == 0x01D348 && target.Writes.Contains("$0D66 = 8")));
    AssertTrue(report.CampaignVm.BranchTargets.Any(target => target.PcOffset == 0x01D42D && target.Calls.Contains("$03:F7DE with A=$3A")));
    AssertEqual(75, report.CampaignVm.PhaseHandlers.Count);
    AssertTrue(report.CampaignVm.PhaseHandlers.All(handler => handler.Verified));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01D6FF && handler.TableIndexes.SequenceEqual(new[] { 0, 1, 9 })));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01D7C4 && handler.Writes.Contains("$1664 = $80")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01D9A7 && handler.TableIndexes.SequenceEqual(new[] { 2, 3 })));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01D9A8 && handler.Writes.Contains("$0D66 = $20")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DA43 && handler.Calls.Contains("$83:DC74 shared party/entity scan")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DA55 && handler.Writes.Contains("$0C40++")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DA76 && handler.Calls.Contains("$06:E837")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DB92 && handler.TableIndexes.SequenceEqual(new[] { 0, 2, 3 })));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DB50 && handler.Calls.Contains("$00:89AC with Y=$0000")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DBAC && handler.Reads.Contains("$1662")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DC5F && handler.Calls.Contains("$00:89AC with Y=$0117")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DC74 && handler.Reads.Contains("$0B1C,Y")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DDCD && handler.Calls.Contains("$83:DDE2 nested $1662 dispatcher")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DFD8 && handler.Calls.Contains("$83:DFE5 nested $1662 dispatcher")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E093 && handler.Writes.Contains("$01D7 = $80")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DDFA && handler.StateByte == "$1662"));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DE7A && handler.Writes.Contains("$121C = 3")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DF67 && handler.Writes.Contains("$1661++")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01DFAD && handler.Writes.Contains("$1661 = 6")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E02B && handler.Writes.Contains("$7E4800 = $FFFF")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E06B && handler.Writes.Contains("$1661 = 9")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E0BB && handler.Writes.Contains("$121C = 4")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E190 && handler.Writes.Contains("$0171 bit0 set")));
    AssertTrue(report.CampaignVm.PhaseHandlers.Any(handler => handler.PcOffset == 0x01E21E && handler.TableIndexes.SequenceEqual(new[] { 0, 1 })));

    var pack = LotssOriginalRomExtractor.ToContentPack(report);
    var json = ContentPackLoader.ToJson(pack);
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
    var loaded = ContentPackLoader.Load(stream);

    AssertEqual("original.lotss.mechanics", loaded.Metadata.PackId);
    AssertEqual(105, loaded.Characters.Count);
    AssertEqual(72, loaded.Actions.Count);
    AssertEqual(71, loaded.Effects.Count);
    AssertEqual(47, loaded.Items.Count);
    AssertEqual(112, loaded.Encounters.Count);
    AssertEqual(26, loaded.Maps.Count);
    AssertEqual(35, loaded.Shops.Count);
    var extractedAction = loaded.Actions.Single(action => action.Id == "original.action.38");
    AssertEqual(12, extractedAction.KiCost);
    AssertEqual(0x24, extractedAction.SelectorMetadata);
    AssertEqual(0, extractedAction.DamageScale);
    AssertTrue(extractedAction.EffectRefs.Contains("original.effect.57"));
    AssertTrue(extractedAction.Tags.Contains("original.effect_id.57"));
    AssertTrue(extractedAction.Tags.Contains("original.visual_id.21"));
    AssertTrue(extractedAction.Tags.Contains("original.used_by_playable"));
    var extractedEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.57");
    AssertEqual("custom", extractedEffect.Kind);
    AssertTrue(extractedEffect.Tags.Contains("original.source.action_effect_bridge"));
    AssertTrue(extractedEffect.Tags.Contains("original.action_index.38"));
    var classifiedEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.50");
    AssertEqual("status", classifiedEffect.Kind);
    AssertTrue(classifiedEffect.Tags.Contains("original.status_bit.08"));
    AssertTrue(classifiedEffect.Tags.Contains("original.evidence_pc.02a853"));
    var massControlEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.40");
    AssertEqual("status", massControlEffect.Kind);
    AssertTrue(massControlEffect.Tags.Contains("original.control_bits.70"));
    AssertEqual(1, massControlEffect.Operations.Count);
    AssertEqual("setControlBits", massControlEffect.Operations[0].Op);
    AssertEqual("all-records", massControlEffect.Operations[0].Target);
    AssertEqual(0x70, massControlEffect.Operations[0].Amount);
    var transformPhaseEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.2a");
    AssertEqual("presentation", transformPhaseEffect.Kind);
    AssertTrue(transformPhaseEffect.Tags.Contains("original.presentation_flag.40"));
    AssertTrue(transformPhaseEffect.Tags.Contains("original.executable_operation.set_battle_phase_b6_04"));
    AssertTrue(transformPhaseEffect.Tags.Contains("original.executable_operation.set_presentation_flag_1527_40"));
    AssertTrue(transformPhaseEffect.Tags.Contains("original.executable_operation.set_result_3e_when_card_37"));
    AssertEqual(3, transformPhaseEffect.Operations.Count);
    AssertEqual("setGlobalCounter", transformPhaseEffect.Operations[0].Op);
    AssertEqual("original.global_counter.battle_phase_b6", transformPhaseEffect.Operations[0].FlagId);
    AssertEqual(4, transformPhaseEffect.Operations[0].Amount);
    AssertEqual("setGlobalFlag", transformPhaseEffect.Operations[1].Op);
    AssertEqual("original.global_flag.presentation_1527_40", transformPhaseEffect.Operations[1].FlagId);
    AssertEqual("setGlobalCounterIfActiveCardEquals", transformPhaseEffect.Operations[2].Op);
    AssertEqual("self", transformPhaseEffect.Operations[2].Target);
    AssertEqual("original.global_counter.effect_result", transformPhaseEffect.Operations[2].FlagId);
    AssertEqual(0x37, transformPhaseEffect.Operations[2].CardId);
    AssertEqual(0x3E, transformPhaseEffect.Operations[2].Amount);
    var selfDestructEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.2c");
    AssertEqual("custom", selfDestructEffect.Kind);
    AssertTrue(selfDestructEffect.Tags.Contains("original.executable_operation.self_destruct_source_ko"));
    AssertTrue(selfDestructEffect.Tags.Contains("original.executable_operation.self_destruct_visual_29"));
    AssertTrue(selfDestructEffect.Tags.Contains("original.executable_operation.set_controller_phase_ab_14"));
    AssertEqual(3, selfDestructEffect.Operations.Count);
    AssertEqual("knockOut", selfDestructEffect.Operations[0].Op);
    AssertEqual("self", selfDestructEffect.Operations[0].Target);
    AssertEqual("setGlobalCounter", selfDestructEffect.Operations[1].Op);
    AssertEqual("original.global_counter.self_destruct_visual_14e4", selfDestructEffect.Operations[1].FlagId);
    AssertEqual(0x29, selfDestructEffect.Operations[1].Amount);
    AssertEqual("setGlobalCounter", selfDestructEffect.Operations[2].Op);
    AssertEqual("original.global_counter.battle_controller_phase_ab", selfDestructEffect.Operations[2].FlagId);
    AssertEqual(0x14, selfDestructEffect.Operations[2].Amount);
    var demonWaveResultForce = loaded.Effects.Single(effect => effect.Id == "original.effect.28");
    AssertEqual("presentation", demonWaveResultForce.Kind);
    AssertTrue(demonWaveResultForce.Tags.Contains("original.effect.staged_result_force"));
    AssertTrue(demonWaveResultForce.Tags.Contains("original.result_state.14cc_14cd_14cf"));
    AssertTrue(demonWaveResultForce.Tags.Contains("original.executable_operation.effect_28_staged_result_force"));
    AssertEqual(1, demonWaveResultForce.Operations.Count);
    AssertEqual("runEffect28StagedResultForce", demonWaveResultForce.Operations[0].Op);
    var defenseDebuffEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.2b");
    AssertEqual("stat-modifier", defenseDebuffEffect.Kind);
    AssertTrue(defenseDebuffEffect.Tags.Contains("original.effect.defense_debuff"));
    AssertEqual(1, defenseDebuffEffect.Operations.Count);
    AssertEqual("setStatHalfPlusQuarter", defenseDebuffEffect.Operations[0].Op);
    AssertEqual("defenseScale", defenseDebuffEffect.Operations[0].Stat);
    AssertEqual("target", defenseDebuffEffect.Operations[0].Target);
    var statusCounterEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.41");
    AssertEqual("status", statusCounterEffect.Kind);
    AssertTrue(statusCounterEffect.Tags.Contains("original.executable_operation.status_counter_bit.04"));
    AssertEqual(1, statusCounterEffect.Operations.Count);
    AssertEqual("applyStatusCounter", statusCounterEffect.Operations[0].Op);
    AssertEqual("target", statusCounterEffect.Operations[0].Target);
    AssertEqual("original.status_bit.04", statusCounterEffect.Operations[0].StatusId);
    AssertEqual(1, statusCounterEffect.Operations[0].Amount);
    AssertEqual(0x04, statusCounterEffect.Operations[0].BitMask);
    AssertEqual(1, statusCounterEffect.Operations[0].BonusAmount);
    AssertEqual(0x03, statusCounterEffect.Operations[0].RandomMask);
    AssertEqual(0, statusCounterEffect.Operations[0].RandomEquals);
    var sharedStatusEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.23");
    AssertTrue(sharedStatusEffect.Tags.Contains("original.executable_operation.shared_status_counter_bit.01"));
    AssertEqual(1, sharedStatusEffect.Operations.Count);
    AssertEqual("applySharedStatusCounter", sharedStatusEffect.Operations[0].Op);
    AssertEqual("original.status_bit.01", sharedStatusEffect.Operations[0].StatusId);
    AssertEqual(0x01, sharedStatusEffect.Operations[0].BitMask);
    var paralysisEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.39");
    AssertTrue(paralysisEffect.Tags.Contains("original.executable_operation.shared_status_counter_bit.02"));
    AssertEqual("applySharedStatusCounter", paralysisEffect.Operations[0].Op);
    AssertEqual(1, paralysisEffect.Operations[0].Amount);
    AssertEqual(0x02, paralysisEffect.Operations[0].BitMask);
    AssertTrue(classifiedEffect.Tags.Contains("original.executable_operation.status_counter_bit.08"));
    AssertEqual(1, classifiedEffect.Operations.Count);
    AssertEqual("applyStatusCounter", classifiedEffect.Operations[0].Op);
    AssertEqual(0x08, classifiedEffect.Operations[0].BitMask);
    AssertEqual(0x01, classifiedEffect.Operations[0].RandomMask);
    AssertEqual(0x01, classifiedEffect.Operations[0].RandomEquals);
    var hpTransferEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.4e");
    AssertEqual("custom", hpTransferEffect.Kind);
    AssertTrue(hpTransferEffect.Tags.Contains("original.executable_operation.hp_quarter_transfer"));
    AssertEqual("transferHpQuarter", hpTransferEffect.Operations[0].Op);
    var powerUpKiEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.44");
    AssertEqual("presentation", powerUpKiEffect.Kind);
    AssertTrue(powerUpKiEffect.Tags.Contains("original.effect.power_up_ki_defense_prepass"));
    AssertTrue(powerUpKiEffect.Tags.Contains("original.executable_operation.power_up_ki_random_defense_boost"));
    AssertEqual(1, powerUpKiEffect.Operations.Count);
    AssertEqual("boostRandomActiveOpponentDefense", powerUpKiEffect.Operations[0].Op);
    AssertEqual(20, powerUpKiEffect.Operations[0].Amount);
    var transformEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.5a");
    AssertEqual("transform", transformEffect.Kind);
    AssertTrue(transformEffect.Tags.Contains("original.effect.bp_x10"));
    AssertTrue(transformEffect.Tags.Contains("original.executable_operation.copy_queued_card_bp_x10"));
    AssertEqual("copyQueuedCardAndMultiplyBattlePower", transformEffect.Operations[0].Op);
    var zeroKiEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.5f");
    AssertEqual("resource", zeroKiEffect.Kind);
    AssertTrue(zeroKiEffect.Tags.Contains("original.effect.zero_active_ki"));
    AssertTrue(zeroKiEffect.Tags.Contains("original.executable_operation.zero_active_ki"));
    AssertTrue(zeroKiEffect.Tags.Contains("original.executable_operation.set_copy_flag_1527"));
    AssertTrue(zeroKiEffect.Tags.Contains("original.executable_operation.copy_strongest_eligible_player_record"));
    AssertEqual(3, zeroKiEffect.Operations.Count);
    AssertEqual("modifyKi", zeroKiEffect.Operations[0].Op);
    AssertEqual("self", zeroKiEffect.Operations[0].Target);
    AssertEqual(-100, zeroKiEffect.Operations[0].Percent);
    AssertEqual("setGlobalFlag", zeroKiEffect.Operations[1].Op);
    AssertEqual("original.global_flag.copy_1527", zeroKiEffect.Operations[1].FlagId);
    AssertEqual("copyStrongestEligiblePlayerRecord", zeroKiEffect.Operations[2].Op);
    AssertEqual("self", zeroKiEffect.Operations[2].Target);

    var drainKiEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.4c");
    AssertEqual("resource", drainKiEffect.Kind);
    AssertTrue(drainKiEffect.Tags.Contains("original.effect.drain_ki"));
    AssertTrue(drainKiEffect.Tags.Contains("original.executable_operation.drain_ki_divisor_table"));
    AssertEqual(1, drainKiEffect.Operations.Count);
    AssertEqual("drainKiByDivisorTable", drainKiEffect.Operations[0].Op);
    AssertEqual("target", drainKiEffect.Operations[0].Target);

    var bpBoostEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.4b");
    AssertEqual("stat-modifier", bpBoostEffect.Kind);
    AssertTrue(bpBoostEffect.Tags.Contains("original.effect.bp_boost_once"));
    AssertTrue(bpBoostEffect.Tags.Contains("original.once_per_target_gate.1529"));
    AssertTrue(bpBoostEffect.Tags.Contains("original.executable_operation.bp_boost_half_or_quarter_once"));
    AssertEqual(1, bpBoostEffect.Operations.Count);
    AssertEqual("boostBattlePowerHalfOrQuarterOnce", bpBoostEffect.Operations[0].Op);
    AssertEqual("self", bpBoostEffect.Operations[0].Target);

    var kaiokenEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.52");
    AssertEqual("transform", kaiokenEffect.Kind);
    AssertTrue(kaiokenEffect.Tags.Contains("original.effect.kaioken_state"));
    AssertTrue(kaiokenEffect.Tags.Contains("original.kaioken_card.3a"));
    AssertTrue(kaiokenEffect.Tags.Contains("original.executable_operation.set_kaioken_state"));
    AssertEqual(1, kaiokenEffect.Operations.Count);
    AssertEqual("setKaiokenState", kaiokenEffect.Operations[0].Op);
    AssertEqual("self", kaiokenEffect.Operations[0].Target);

    var spiritBombGateEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.54");
    AssertTrue(spiritBombGateEffect.Tags.Contains("original.spirit_bomb.effect_54_gate"));
    AssertTrue(spiritBombGateEffect.Tags.Contains("original.executable_operation.spirit_bomb_charge_gate"));
    AssertEqual(1, spiritBombGateEffect.Operations.Count);
    AssertEqual("runSpiritBombChargeGate", spiritBombGateEffect.Operations[0].Op);
    var spiritBombClearEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.55");
    AssertTrue(spiritBombClearEffect.Tags.Contains("original.spirit_bomb.effect_55_clear"));
    AssertTrue(spiritBombClearEffect.Tags.Contains("original.executable_operation.clear_spirit_bomb_charge_state"));
    AssertEqual(1, spiritBombClearEffect.Operations.Count);
    AssertEqual("clearSpiritBombChargeState", spiritBombClearEffect.Operations[0].Op);
    var spiritBombProgressEffect = loaded.Effects.Single(effect => effect.Id == "original.effect.59");
    AssertTrue(spiritBombProgressEffect.Tags.Contains("original.spirit_bomb.effect_59_progress"));
    AssertTrue(spiritBombProgressEffect.Tags.Contains("original.executable_operation.spirit_bomb_charge_progress"));
    AssertTrue(spiritBombProgressEffect.Tags.Contains("original.alternate_for_action.35"));
    AssertEqual(1, spiritBombProgressEffect.Operations.Count);
    AssertEqual("runSpiritBombChargeProgress", spiritBombProgressEffect.Operations[0].Op);

    // Kienzan presentation flag groups: $36/$37/$5E share the $1527 write at $85:A5DD,
    // and $32/$56/$51 share the $1528 write at $85:A8BD. $51 also writes $1527 first.
    foreach (var kienzan27Id in new[] { "original.effect.36", "original.effect.37" })
    {
        var kienzanEffect = loaded.Effects.Single(effect => effect.Id == kienzan27Id);
        AssertEqual("presentation", kienzanEffect.Kind);
        AssertTrue(kienzanEffect.Tags.Contains("original.effect.kienzan_flag_27"));
        AssertTrue(kienzanEffect.Tags.Contains("original.kienzan_flag.1527.20"));
        AssertTrue(kienzanEffect.Tags.Contains("original.executable_operation.set_kienzan_flag_1527"));
        AssertTrue(kienzanEffect.Tags.Contains("original.executable_operation.follow_up_phase_emitter"));
        AssertEqual(2, kienzanEffect.Operations.Count);
        AssertEqual("setGlobalFlag", kienzanEffect.Operations[0].Op);
        AssertEqual("original.global_flag.kienzan_1527", kienzanEffect.Operations[0].FlagId);
        AssertEqual("runFollowUpPhaseEmitter", kienzanEffect.Operations[1].Op);
    }
    var kienzan5e = loaded.Effects.Single(effect => effect.Id == "original.effect.5e");
    AssertEqual("presentation", kienzan5e.Kind);
    AssertTrue(kienzan5e.Tags.Contains("original.effect.kienzan_flag_27"));
    AssertTrue(kienzan5e.Tags.Contains("original.gate_card.21"));
    AssertEqual(2, kienzan5e.Operations.Count);
    AssertEqual("setGlobalFlagIfActiveCardEquals", kienzan5e.Operations[0].Op);
    AssertEqual("original.global_flag.kienzan_1527", kienzan5e.Operations[0].FlagId);
    AssertEqual(0x21, kienzan5e.Operations[0].CardId);
    AssertEqual("self", kienzan5e.Operations[0].Target);
    AssertEqual("runFollowUpPhaseEmitter", kienzan5e.Operations[1].Op);
    AssertTrue(kienzan5e.Tags.Contains("original.executable_operation.set_kienzan_flag_1527_when_card_21"));
    AssertTrue(kienzan5e.Tags.Contains("original.executable_operation.follow_up_phase_emitter"));

    foreach (var kienzan28Id in new[] { "original.effect.32", "original.effect.56" })
    {
        var kienzanEffect = loaded.Effects.Single(effect => effect.Id == kienzan28Id);
        AssertEqual("presentation", kienzanEffect.Kind);
        AssertTrue(kienzanEffect.Tags.Contains("original.effect.kienzan_flag_28"));
        AssertTrue(kienzanEffect.Tags.Contains("original.kienzan_flag.1528.80"));
        AssertTrue(kienzanEffect.Tags.Contains("original.executable_operation.set_kienzan_flag_1528"));
        AssertTrue(kienzanEffect.Tags.Contains("original.executable_operation.follow_up_phase_emitter"));
        AssertEqual(2, kienzanEffect.Operations.Count);
        AssertEqual("setGlobalFlag", kienzanEffect.Operations[0].Op);
        AssertEqual("original.global_flag.kienzan_1528", kienzanEffect.Operations[0].FlagId);
        AssertEqual("runFollowUpPhaseEmitter", kienzanEffect.Operations[1].Op);
    }
    var kienzan51 = loaded.Effects.Single(effect => effect.Id == "original.effect.51");
    AssertTrue(kienzan51.Tags.Contains("original.kienzan_flag.1527.20"));
    AssertTrue(kienzan51.Tags.Contains("original.kienzan_flag.1528.80"));
    AssertTrue(kienzan51.Tags.Contains("original.executable_operation.follow_up_phase_emitter"));
    AssertEqual(3, kienzan51.Operations.Count);
    AssertTrue(kienzan51.Operations.Any(op => op.Op == "setGlobalFlag" && op.FlagId == "original.global_flag.kienzan_1527"));
    AssertTrue(kienzan51.Operations.Any(op => op.Op == "setGlobalFlag" && op.FlagId == "original.global_flag.kienzan_1528"));
    AssertEqual("runFollowUpPhaseEmitter", kienzan51.Operations[2].Op);

    var presentationCounter = loaded.Effects.Single(effect => effect.Id == "original.effect.5b");
    AssertEqual("presentation", presentationCounter.Kind);
    AssertTrue(presentationCounter.Tags.Contains("original.effect.presentation_counter"));
    AssertTrue(presentationCounter.Tags.Contains("original.presentation_counter.14e8"));
    AssertTrue(presentationCounter.Tags.Contains("original.battle_phase.02"));
    AssertTrue(presentationCounter.Tags.Contains("original.executable_operation.increment_presentation_counter"));
    AssertTrue(presentationCounter.Tags.Contains("original.executable_operation.set_battle_phase_b6_02"));
    AssertEqual(2, presentationCounter.Operations.Count);
    AssertEqual("incrementGlobalCounter", presentationCounter.Operations[0].Op);
    AssertEqual("original.global_counter.presentation_14e8", presentationCounter.Operations[0].FlagId);
    AssertEqual(1, presentationCounter.Operations[0].Amount);
    AssertEqual("setGlobalCounter", presentationCounter.Operations[1].Op);
    AssertEqual("original.global_counter.battle_phase_b6", presentationCounter.Operations[1].FlagId);
    AssertEqual(2, presentationCounter.Operations[1].Amount);

    AssertTrue(loaded.Cards[0].ActionRefs.Contains("original.action.38"));
    AssertEqual("original.mode.01", loaded.Cards[0].Suit);
    AssertTrue(loaded.Cards[0].Tags.Contains("original.card_setup_attack_profile.02"));
    AssertTrue(loaded.Characters[0].Tags.Contains("original.card_setup.mode_policy.mode5_gate_high"));
    var extractedShop = loaded.Shops.Single(shop => shop.Id == "original.lotss.mechanics.shop.original.00");
    AssertTrue(extractedShop.Tags.Contains("original.shop_inventory"));
    AssertEqual(2, extractedShop.Entries.Count);
    AssertEqual("original.item.00", extractedShop.Entries[0].ItemRef);
    AssertEqual(10, extractedShop.Entries[0].Price);
    AssertEqual("original.item.01", extractedShop.Entries[1].ItemRef);
    AssertEqual(6, extractedShop.Entries[1].Price);
    AssertTrue(loaded.Items[0].Tags.Contains("original.script_states.01"));
    AssertTrue(loaded.Campaigns[0].Tags.Contains("original.battle_event_token_lifecycle_extracted"));
    AssertTrue(loaded.Campaigns[0].Tags.Contains("event_vm_not_fully_decoded"));
    AssertTrue(loaded.Campaigns[0].Scripts.Count >= 28);
    AssertTrue(loaded.Campaigns[0].Tags.Contains("original.vm_pointer_tables.15"));
    AssertTrue(loaded.Campaigns[0].Tags.Contains("original.vm_phase_handlers.75"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.vm.branch_rules" && script.Steps.Count == 8));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.vm.table.00" && script.Steps.Any(step => step.Tags.Contains("original.pc.01d6ff"))));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.vm.branch_targets" && script.Steps.Any(step => step.Tags.Contains("original.write.0d66.8"))));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Steps.Any(step => step.Tags.Contains("original.call.03.f7de.with.a.3a"))));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.vm.message_flow"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.economy"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.battle_event_tokens"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.scripted_actor_injection"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.vm.signatures"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.action_metadata"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.action_effect_bridge"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.card_setup"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.level_curves"));
    AssertTrue(loaded.Campaigns[0].Scripts.Any(script => script.Id == "original.lotss.mechanics.script.mechanics.support_scripts"));

    AssertEqual(1, loaded.Stories.Count);
    var storyFlow = loaded.Stories.Single(story => story.Id == "original.lotss.mechanics.story.message_flow");
    AssertEqual("original.lotss.mechanics.story.message_flow.main", storyFlow.StartScriptRef);
    AssertTrue(storyFlow.Tags.Contains("original.message_flow"));
    AssertTrue(storyFlow.Tags.Contains("original.story_scaffold"));
    AssertTrue(storyFlow.Tags.Contains("original.story_vm_partial"));
    AssertTrue(storyFlow.Tags.Contains("original.story.not_fully_decoded"));
    AssertTrue(storyFlow.Scripts.Any(script => script.Id == "original.lotss.mechanics.story.message_flow.main"));

    var storyScript = storyFlow.Scripts.Single(script => script.Id == "original.lotss.mechanics.story.message_flow.main");
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Op == "say"));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Op == "end"));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("IDA lifecycle evidence")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("IDA selector dispatcher evidence")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("Selector handling modes")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("Top inbound control states")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("Campaign/event VM storyline bridge")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("IDA campaign producer evidence")));
    AssertTrue(storyScript.Instructions.Any(instruction => instruction.Text.Contains("Message-producing campaign targets")));
    AssertTrue(storyScript.Instructions.All(instruction =>
        string.IsNullOrWhiteSpace(instruction.Op) ||
        instruction.Op is "say" or "label" or "end"));

    var session = ContentStorySession.Start(loaded, storyFlow.Id);
    var firstStoryEvent = session.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, firstStoryEvent.Kind);
    AssertTrue(firstStoryEvent.Text.Contains("message-flow"));
}

static void ContentCampaignSessionExecutesAuthoredFlow()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.campaign_flow", "Demo Campaign Flow");
    var campaign = ContentCampaignSession.Start(pack, "demo.campaign_flow.campaign.main");

    var intro = campaign.Advance();
    AssertEqual("dialogue", intro.Kind);
    AssertEqual("Training begins.", intro.Text);

    var choicePrompt = campaign.Advance();
    AssertEqual("choice", choicePrompt.Kind);
    AssertEqual(1, choicePrompt.Choices.Count);
    AssertFalse(campaign.IsComplete);

    var choice = campaign.Advance(choiceIndex: 0);
    AssertEqual("choice", choice.Kind);
    AssertTrue(campaign.Progression.HasFlag("demo.campaign_flow.flag.training_started"));

    var grant = campaign.Advance();
    AssertEqual("grantItem", grant.Kind);
    AssertEqual(1, campaign.Inventory.GetItemQuantity("demo.campaign_flow.item.training_capsule"));

    var shop = campaign.Advance();
    AssertEqual("openShop", shop.Kind);
    AssertEqual("demo.campaign_flow.shop.training", shop.ShopRef);

    var encounter = campaign.Advance();
    AssertEqual("startEncounter", encounter.Kind);
    AssertEqual("demo.campaign_flow.encounter.training", encounter.EncounterRef);

    var end = campaign.Advance();
    AssertTrue(end.ScriptComplete);
    AssertTrue(campaign.IsComplete);
}

static ContentPack BuildStoryDemoPack(StoryDefinition story)
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.story_flow", "Demo Story Flow");
    pack.Stories.Add(story);
    return pack;
}

static ContentPackRuntimeCatalog BuildOriginalRawActionFixtureRuntime()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.original_raw_action_fixtures",
            Name = "Demo Original Raw Action Fixtures",
            License = "CC0-1.0"
        }
    };

    pack.Cards.Add(new CardDefinition { Id = "original.card.normal_00" });
    pack.Cards.Add(new CardDefinition
    {
        Id = "original.card.special_01",
        Tags = { "original.card_attr.special" }
    });

    AddOriginalAction(pack, 0x03, 4, "energy", "opponent", 0x22, "custom",
        new EffectOperation { Op = "runAttackScaleModifierPrepass", Amount = 0x03 },
        new EffectOperation { Op = "runCard9AttackScaleGate" });
    AddOriginalAction(pack, 0x04, 6, "status", "opponent", 0x23, "status",
        new EffectOperation { Op = "applySharedStatusCounter", Target = "target", StatusId = "original.status_bit.01", BitMask = 0x01 });
    AddOriginalAction(pack, 0x07, 4, "energy", "opponent", 0x26, "custom",
        new EffectOperation { Op = "runAttackScaleModifierPrepass", Amount = 0x07 },
        new EffectOperation { Op = "runCard9AttackScaleGate" });
    AddOriginalAction(pack, 0x09, 10, "energy", "opponent", 0x28, "presentation",
        new EffectOperation { Op = "runEffect28StagedResultForce" });
    AddOriginalAction(pack, 0x0F, 6, "energy", "opponent", 0x2E, "custom",
        new EffectOperation { Op = "runAttackScaleModifierPrepass", Amount = 0x0F },
        new EffectOperation { Op = "runCard9AttackScaleGate" });
    AddOriginalAction(pack, 0x0C, 6, "custom", "opponent", 0x2B, "stat-modifier",
        new EffectOperation { Op = "setStatHalfPlusQuarter", Target = "target", Stat = "defenseScale" });
    AddOriginalAction(pack, 0x1A, 6, "status", "opponent", 0x39, "status",
        new EffectOperation { Op = "applySharedStatusCounter", Target = "target", StatusId = "original.status_bit.02", Amount = 1, BitMask = 0x02 });
    AddOriginalAction(pack, 0x1F, 6, "status", "opponent", 0x3E, "status",
        new EffectOperation { Op = "applySharedStatusCounter", Target = "target", StatusId = "original.status_bit.01", BitMask = 0x01 });
    AddOriginalAction(pack, 0x22, 10, "status", "opponent", 0x41, "status",
        new EffectOperation { Op = "applyStatusCounter", Target = "target", StatusId = "original.status_bit.04", Amount = 1, BitMask = 0x04, BonusAmount = 1, RandomMask = 0x03, RandomEquals = 0x00 });
    AddOriginalAction(pack, 0x31, 2, "status", "opponent", 0x50, "status",
        new EffectOperation { Op = "applyStatusCounter", Target = "target", StatusId = "original.status_bit.08", Amount = 1, BitMask = 0x08, BonusAmount = 1, RandomMask = 0x01, RandomEquals = 0x01 });
    AddOriginalAction(pack, 0x2D, 5, "custom", "opponent", 0x4C, "resource",
        new EffectOperation { Op = "drainKiByDivisorTable", Target = "target" });
    AddOriginalAction(pack, 0x2F, 10, "custom", "opponent", 0x4E, "custom",
        new EffectOperation { Op = "transferHpQuarter", Target = "target" });
    AddOriginalAction(pack, 0x0B, 0, "transform", "self", 0x2A, "presentation",
        new EffectOperation { Op = "setGlobalCounter", FlagId = "original.global_counter.battle_phase_b6", Amount = 4 },
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.presentation_1527_40" },
        new EffectOperation { Op = "setGlobalCounterIfActiveCardEquals", Target = "self", FlagId = "original.global_counter.effect_result", CardId = 0x37, Amount = 0x3E });
    AddOriginalAction(pack, 0x0D, 10, "custom", "self", 0x2C, "custom",
        new EffectOperation { Op = "knockOut", Target = "self" },
        new EffectOperation { Op = "setGlobalCounter", FlagId = "original.global_counter.self_destruct_visual_14e4", Amount = 0x29 },
        new EffectOperation { Op = "setGlobalCounter", FlagId = "original.global_counter.battle_controller_phase_ab", Amount = 0x14 });
    AddOriginalAction(pack, 0x10, 10, "transform", "self", 0x2F, "presentation");
    AddOriginalAction(pack, 0x1E, 25, "transform", "self", 0x3D, "transform",
        new EffectOperation { Op = "copyQueuedCardAndMultiplyBattlePower", Target = "self" });
    AddOriginalAction(pack, 0x24, 10, "transform", "self", 0x43, "presentation");
    AddOriginalAction(pack, 0x25, 6, "support", "self", 0x44, "presentation",
        new EffectOperation { Op = "boostRandomActiveOpponentDefense", Amount = 20 });
    AddOriginalAction(pack, 0x21, 8, "custom", "opponent", 0x40, "status",
        new EffectOperation { Op = "setControlBits", Target = "all-records", Amount = 0x70 });
    AddOriginalAction(pack, 0x2C, 10, "custom", "self", 0x4B, "stat-modifier",
        new EffectOperation { Op = "boostBattlePowerHalfOrQuarterOnce", Target = "self" });
    AddOriginalAction(pack, 0x2E, 0, "custom", "opponent", 0x4D, "custom",
        new EffectOperation { Op = "runBodySwitchPrepass", FlagId = "original.event_token.18", Amount = 1, BonusAmount = 2 },
        new EffectOperation { Op = "runBodySwitchExecutor", Target = "target", Amount = 1, BonusAmount = 2 },
        new EffectOperation { Op = "stageBodySwitchSwap", Target = "target" });
    AddOriginalAction(pack, 0x33, 10, "transform", "self", 0x52, "transform",
        new EffectOperation { Op = "setKaiokenState", Target = "self" });
    AddOriginalAction(pack, 0x34, 10, "energy", "opponent", 0x53, "presentation");
    AddOriginalAction(pack, 0x13, 12, "custom", "opponent", 0x32, "presentation",
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1528" },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x17, 12, "custom", "opponent", 0x36, "presentation",
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1527" },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x18, 12, "custom", "opponent", 0x37, "presentation",
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1527" },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x32, 20, "custom", "opponent", 0x51, "presentation",
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1527" },
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1528" },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x3F, 6, "custom", "opponent", 0x5E, "presentation",
        new EffectOperation { Op = "setGlobalFlagIfActiveCardEquals", Target = "self", FlagId = "original.global_flag.kienzan_1527", CardId = 0x21 },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x3C, 15, "transform", "self", 0x5B, "presentation",
        new EffectOperation { Op = "incrementGlobalCounter", FlagId = "original.global_counter.presentation_14e8", Amount = 1 },
        new EffectOperation { Op = "setGlobalCounter", FlagId = "original.global_counter.battle_phase_b6", Amount = 2 });
    AddOriginalAction(pack, 0x35, 20, "custom", "self", 0x59, "custom",
        new EffectOperation { Op = "runSpiritBombChargeProgress" });
    AddOriginalAction(pack, 0x3A, 4, "custom", "self", 0x59, "custom",
        new EffectOperation { Op = "runSpiritBombChargeProgress" });
    AddOriginalAction(pack, 0x36, 20, "custom", "opponent", 0x55, "custom",
        new EffectOperation { Op = "clearSpiritBombChargeState" });
    AddOriginalAction(pack, 0x37, 12, "custom", "opponent", 0x56, "presentation",
        new EffectOperation { Op = "runAttackScaleModifierPrepass", Amount = 0x37 },
        new EffectOperation { Op = "runCard9AttackScaleGate" },
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.kienzan_1528" },
        new EffectOperation { Op = "runFollowUpPhaseEmitter" });
    AddOriginalAction(pack, 0x3B, 6, "transform", "self", 0x5A, "transform",
        new EffectOperation { Op = "copyQueuedCardAndMultiplyBattlePower", Target = "self" });
    AddOriginalAction(pack, 0x3D, 12, "custom", "opponent", 0x5C, "custom");
    AddOriginalAction(pack, 0x40, 10, "transform", "self", 0x5F, "resource",
        new EffectOperation { Op = "modifyKi", Target = "self", Percent = -100 },
        new EffectOperation { Op = "setGlobalFlag", FlagId = "original.global_flag.copy_1527" },
        new EffectOperation { Op = "copyStrongestEligiblePlayerRecord", Target = "self" });
    AddOriginalAction(pack, 0x44, 0, "support", "self", 0x63, "presentation",
        new EffectOperation { Op = "runBattleHealPresentation" });

    return ContentPackRuntimeBuilder.Build(pack);
}

static void AddOriginalAction(
    ContentPack pack,
    int rawActionId,
    int kiCost,
    string actionType,
    string target,
    int effectId,
    string effectKind,
    params EffectOperation[] operations)
{
    var actionRef = $"original.action.{rawActionId:x2}";
    var effectRef = $"original.effect.{effectId:x2}";
    pack.Actions.Add(new ActionDefinition
    {
        Id = actionRef,
        Type = actionType,
        Target = target,
        KiCost = kiCost,
        EffectRefs = { effectRef },
        Tags =
        {
            $"original.raw_action.{rawActionId:x2}",
            $"original.effect_id.{effectId:x2}"
        }
    });
    var effect = pack.Effects.FirstOrDefault(existing => existing.Id == effectRef);
    if (effect is not null)
    {
        if (!effect.Tags.Contains($"original.raw_action.{rawActionId:x2}"))
        {
            effect.Tags.Add($"original.raw_action.{rawActionId:x2}");
        }

        return;
    }

    effect = new EffectDefinition
    {
        Id = effectRef,
        Kind = effectKind,
        Tags =
        {
            $"original.effect.{effectId:x2}",
            $"original.raw_action.{rawActionId:x2}",
            "original.raw_action_fixture"
        }
    };
    effect.Operations.AddRange(operations);
    pack.Effects.Add(effect);
}

static BattleState BattleStateWith(BattleRecord player, BattleRecord opponent)
{
    var state = new BattleState();
    state.PlayerRecords.Add(player);
    state.OpponentRecords.Add(opponent);
    return state;
}

static ContentEffectResult ExecuteOriginalRawAction(
    ContentPackRuntimeCatalog runtime,
    BattleState state,
    BattleActorRef source,
    BattleActorRef target,
    int rawActionId,
    IRandomSource? random = null)
{
    return ContentEffectExecutor.ExecuteAction(
        runtime,
        new ContentEffectContext(state, source, target, random),
        runtime.GetActionId($"original.action.{rawActionId:x2}"));
}

static void ContentStorySessionExecutesAuthoredScript()
{
    // Linear story: dialogue -> wait -> setFlag -> dialogue -> end. Verifies that say/wait/end
    // each surface as observable events, that setFlag writes through to ContentProgressionState,
    // and that the session reports Complete after the trailing 'end' op.
    var story = new StoryDefinition
    {
        Id = "demo.story_flow.story.intro",
        Name = "Intro",
        StartScriptRef = "demo.story_flow.story.intro.main",
        Scripts =
        {
            new StoryScriptDefinition
            {
                Id = "demo.story_flow.story.intro.main",
                Instructions =
                {
                    new StoryInstructionDefinition { Op = "say", SpeakerRef = "demo.story_flow.hero", Text = "Training begins." },
                    new StoryInstructionDefinition { Op = "wait", WaitMs = 500 },
                    new StoryInstructionDefinition { Op = "setFlag", FlagId = "demo.story_flow.flag.intro_done" },
                    new StoryInstructionDefinition { Op = "say", SpeakerRef = "demo.story_flow.hero", Text = "Let's go." },
                    new StoryInstructionDefinition { Op = "end" }
                }
            }
        }
    };

    var pack = BuildStoryDemoPack(story);
    var session = ContentStorySession.Start(pack, story.Id);

    var first = session.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, first.Kind);
    AssertEqual("Training begins.", first.Text);
    AssertEqual("demo.story_flow.hero", first.SpeakerRef);
    AssertEqual(0, first.InstructionIndex);

    var wait = session.Step();
    AssertEqual(ContentStoryEventKind.Wait, wait.Kind);
    AssertEqual(500, wait.WaitMs);

    var flag = session.Step();
    AssertEqual(ContentStoryEventKind.FlagSet, flag.Kind);
    AssertEqual("demo.story_flow.flag.intro_done", flag.FlagId);
    AssertTrue(session.Progression.HasFlag("demo.story_flow.flag.intro_done"));

    var second = session.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, second.Kind);
    AssertEqual("Let's go.", second.Text);

    var done = session.Step();
    AssertEqual(ContentStoryEventKind.Complete, done.Kind);
    AssertTrue(session.IsComplete);

    // Subsequent calls remain Complete and do not advance further.
    var doneAgain = session.Step();
    AssertEqual(ContentStoryEventKind.Complete, doneAgain.Kind);
}

static void ContentStorySessionBranchesAndJumpsOnFlags()
{
    // Branch + label + jumpScript exercise: with the gate flag preset on progression, the
    // branchIfFlag should jump past the 'fallback' say, into the 'gated' say, and then
    // jumpScript into the second script's terminating dialogue.
    var story = new StoryDefinition
    {
        Id = "demo.story_flow.story.branch",
        Name = "Branch",
        StartScriptRef = "demo.story_flow.story.branch.entry",
        Scripts =
        {
            new StoryScriptDefinition
            {
                Id = "demo.story_flow.story.branch.entry",
                Instructions =
                {
                    new StoryInstructionDefinition { Op = "branchIfFlag", FlagId = "demo.story_flow.flag.gate", Label = "gated" },
                    new StoryInstructionDefinition { Op = "say", Text = "fallback" },
                    new StoryInstructionDefinition { Op = "goto", Label = "tail" },
                    new StoryInstructionDefinition { Op = "label", Label = "gated" },
                    new StoryInstructionDefinition { Op = "say", Text = "gated path" },
                    new StoryInstructionDefinition { Op = "label", Label = "tail" },
                    new StoryInstructionDefinition { Op = "jumpScript", ScriptRef = "demo.story_flow.story.branch.outro" }
                }
            },
            new StoryScriptDefinition
            {
                Id = "demo.story_flow.story.branch.outro",
                Instructions =
                {
                    new StoryInstructionDefinition { Op = "say", Text = "outro" },
                    new StoryInstructionDefinition { Op = "end" }
                }
            }
        }
    };

    var pack = BuildStoryDemoPack(story);
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    progression.SetFlag("demo.story_flow.flag.gate");
    var session = ContentStorySession.Start(pack, story.Id, progression);

    var gated = session.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, gated.Kind);
    AssertEqual("gated path", gated.Text);

    var jump = session.Step();
    AssertEqual(ContentStoryEventKind.ScriptJumped, jump.Kind);
    AssertEqual("demo.story_flow.story.branch.outro", jump.TargetScriptRef);
    AssertEqual("demo.story_flow.story.branch.outro", session.CurrentScriptRef);

    var outro = session.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, outro.Kind);
    AssertEqual("outro", outro.Text);

    var done = session.Step();
    AssertEqual(ContentStoryEventKind.Complete, done.Kind);

    // Without the gate flag the session takes the fallback branch instead.
    var withoutFlag = ContentStorySession.Start(pack, story.Id);
    var fallback = withoutFlag.Step();
    AssertEqual(ContentStoryEventKind.Dialogue, fallback.Kind);
    AssertEqual("fallback", fallback.Text);
}

static void ContentPackLoaderRejectsMalformedStoryScripts()
{
    // Reference to an undeclared label must fail validation.
    var unknownLabel = new StoryDefinition
    {
        Id = "demo.story_flow.story.bad_label",
        StartScriptRef = "demo.story_flow.story.bad_label.main",
        Scripts =
        {
            new StoryScriptDefinition
            {
                Id = "demo.story_flow.story.bad_label.main",
                Instructions =
                {
                    new StoryInstructionDefinition { Op = "goto", Label = "nope" },
                    new StoryInstructionDefinition { Op = "end" }
                }
            }
        }
    };

    var ex1 = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(BuildStoryDemoPack(unknownLabel)));
    AssertTrue(ex1.Message.Contains("nope", StringComparison.Ordinal));

    // Unknown op must fail enum validation.
    var unknownOp = new StoryDefinition
    {
        Id = "demo.story_flow.story.bad_op",
        StartScriptRef = "demo.story_flow.story.bad_op.main",
        Scripts =
        {
            new StoryScriptDefinition
            {
                Id = "demo.story_flow.story.bad_op.main",
                Instructions = { new StoryInstructionDefinition { Op = "summonGoku" } }
            }
        }
    };

    var ex2 = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(BuildStoryDemoPack(unknownOp)));
    AssertTrue(ex2.Message.Contains("summonGoku", StringComparison.Ordinal) || ex2.Message.Contains("op", StringComparison.OrdinalIgnoreCase));
}

static void ContentGameSaveStoreRoundTripsProgressionAndMapState()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var map = ContentMapSession.FromPack(pack, flags: progression.Flags);
    map.MoveTo("example.node.training");
    var session = map.StartEncounter();
    var loop = ContentBattleLoopRunner.Run(session, maxRounds: 10);
    AssertTrue(loop.IsComplete);
    map.CompleteEncounter(session, progression: progression);

    var save = ContentGameSaveStore.Create(
        pack,
        progression,
        map,
        new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));
    var json = ContentGameSaveStore.ToJson(save);
    var loaded = ContentGameSaveStore.FromJson(json);
    var restoredProgression = ContentGameSaveStore.RestoreProgression(pack, loaded);
    var restoredMap = ContentGameSaveStore.RestoreMap(pack, loaded);

    AssertTrue(json.Contains("\"$schema\"", StringComparison.Ordinal));
    AssertEqual("game-save.schema.json", loaded.Schema);
    AssertEqual("1.0.0", loaded.FormatVersion);
    AssertEqual("example.core", loaded.PackId);
    AssertEqual("0.1.0", loaded.PackVersion);
    AssertEqual(25L, restoredProgression.Experience);
    AssertTrue(restoredProgression.HasFlag("example.flag.training_reward"));
    AssertTrue(restoredProgression.HasCompletedEncounter("example.encounter.training"));
    AssertTrue(restoredMap is not null);
    AssertEqual("example.node.training", restoredMap!.CurrentNodeRef);
    AssertTrue(restoredMap.HasFlag("example.flag.training_complete"));
    AssertTrue(restoredMap.HasFlag("example.flag.training_reward"));

    loaded.PackId = "other.pack";
    var ex = AssertThrows<InvalidOperationException>(() =>
        ContentGameSaveStore.RestoreProgression(pack, loaded));
    AssertTrue(ex.Message.Contains("other.pack", StringComparison.Ordinal));
}

static void ContentGameSaveStoreRoundTripsBattleState()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var battle = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");
    var actor = new BattleActorRef(BattleSide.Player, 0);
    battle.SubmitActionChoice(actor, "example.energy_beam");
    battle.State.OpponentRecords[0].StatusCounter = 0x82;
    battle.State.OpponentRecords[0].OriginalStatusGate = 0x04;
    battle.State.ScenarioId = 0x51;
    battle.State.BattleFlowFlags = 0x02;
    battle.State.BattleModeFlags = 0x0A;
    battle.State.AttackScaleModifier = 4;
    battle.State.Card9AttackScaleState = 0x51;
    battle.State.BodySwitchState = 2;
    battle.State.PlayerRecords[0].Level = 7;
    battle.State.PlayerRecords[0].CardLinkedActionScale = 0x0E;
    battle.State.FirstSideKoMarker = KoSideMarker.Defeated;
    battle.State.SecondSideKoMarker = KoSideMarker.SlotFlag20;
    battle.State.DefeatedPartyBits = 0x09;
    battle.State.SelectorState.PowerUpOnceMask = 0x81;
    battle.State.SelectorState.GalickGunOnceMask = 0x42;
    battle.State.SelectorState.StagedGalickGunMask = 0xF0;
    battle.State.SelectorState.KaiokenState = 0x80;
    battle.State.SelectorState.SpiritBombState = 0xC0;
    battle.State.BodySwitchSourceSide = BattleSide.Player;
    battle.State.BodySwitchSourceIndex = 0;
    battle.State.BodySwitchTargetSide = BattleSide.Opponent;
    battle.State.BodySwitchTargetIndex = 0;
    battle.State.BodySwitchSourceSnapshot = BattleRecordSnapshot.FromRecord(battle.State.PlayerRecords[0]);
    battle.State.BodySwitchTargetSnapshot = BattleRecordSnapshot.FromRecord(battle.State.OpponentRecords[0]);
    battle.State.EventTokens.Add("original.event_token.18");
    battle.State.GlobalFlags.Add("original.global_flag.kienzan_1527");
    battle.State.GlobalCounters["original.global_counter.battle_phase_b6"] = 4;

    var save = ContentGameSaveStore.Create(
        pack,
        progression,
        savedAtUtc: new DateTimeOffset(2026, 3, 4, 5, 6, 7, TimeSpan.Zero),
        battle: battle);
    var json = ContentGameSaveStore.ToJson(save);
    var loaded = ContentGameSaveStore.FromJson(json);
    var restoredBattle = ContentGameSaveStore.RestoreBattle(pack, loaded);

    AssertTrue(json.Contains("\"battle\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"originalStatusGate\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"bodySwitchState\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"battleModeFlags\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"level\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"cardLinkedActionScale\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"attackScaleModifier\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"card9AttackScaleState\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"firstSideKoMarker\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"defeatedPartyBits\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"powerUpOnceMask\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"spiritBombState\"", StringComparison.Ordinal));
    AssertTrue(json.Contains("\"globalCounters\"", StringComparison.Ordinal));
    AssertTrue(restoredBattle is not null);
    AssertEqual("example.encounter.training", restoredBattle!.EncounterRef);
    AssertEqual("example.hero", restoredBattle.PlayerCharacterRefs[0]);
    AssertEqual("example.enemy", restoredBattle.OpponentCharacterRefs[0]);
    AssertEqual(68, restoredBattle.CreateSnapshot().Opponents[0].CurrentHp);
    AssertEqual((byte)0x82, restoredBattle.State.OpponentRecords[0].StatusCounter);
    AssertEqual((byte)0x04, restoredBattle.State.OpponentRecords[0].OriginalStatusGate);
    AssertEqual(0x51, restoredBattle.State.ScenarioId);
    AssertEqual(0x02, restoredBattle.State.BattleFlowFlags);
    AssertEqual(0x0A, restoredBattle.State.BattleModeFlags);
    AssertEqual(4, restoredBattle.State.AttackScaleModifier);
    AssertEqual(0x51, restoredBattle.State.Card9AttackScaleState);
    AssertEqual(2, restoredBattle.State.BodySwitchState);
    AssertEqual((byte)7, restoredBattle.State.PlayerRecords[0].Level);
    AssertEqual((byte)0x0E, restoredBattle.State.PlayerRecords[0].CardLinkedActionScale);
    AssertEqual(KoSideMarker.Defeated, restoredBattle.State.FirstSideKoMarker);
    AssertEqual(KoSideMarker.SlotFlag20, restoredBattle.State.SecondSideKoMarker);
    AssertEqual(0x09, restoredBattle.State.DefeatedPartyBits);
    AssertEqual((byte)0x81, restoredBattle.State.SelectorState.PowerUpOnceMask);
    AssertEqual((byte)0x42, restoredBattle.State.SelectorState.GalickGunOnceMask);
    AssertEqual((byte)0xF0, restoredBattle.State.SelectorState.StagedGalickGunMask);
    AssertEqual((byte)0x80, restoredBattle.State.SelectorState.KaiokenState);
    AssertEqual((byte)0xC0, restoredBattle.State.SelectorState.SpiritBombState);
    AssertEqual(BattleSide.Player, restoredBattle.State.BodySwitchSourceSide!.Value);
    AssertEqual(0, restoredBattle.State.BodySwitchSourceIndex);
    AssertEqual(BattleSide.Opponent, restoredBattle.State.BodySwitchTargetSide!.Value);
    AssertEqual(0, restoredBattle.State.BodySwitchTargetIndex);
    AssertTrue(restoredBattle.State.BodySwitchSourceSnapshot is not null);
    AssertTrue(restoredBattle.State.BodySwitchTargetSnapshot is not null);
    AssertTrue(restoredBattle.State.EventTokens.Contains("original.event_token.18"));
    AssertTrue(restoredBattle.State.GlobalFlags.Contains("original.global_flag.kienzan_1527"));
    AssertEqual(4, restoredBattle.State.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual("example.energy_beam", restoredBattle.GetSelectedActionId(
        new ContentActionExecutionResult(
            actor,
            new BattleActorRef(BattleSide.Opponent, 0),
            new ActionSelectionResult(restoredBattle.Runtime.GetActionId("example.energy_beam"), 0, 1, false, 0, 0),
            effectResult: null)));

    loaded.Battle!.PackId = "other.pack";
    var issues = ContentGameSaveStore.Validate(loaded, pack);
    AssertTrue(issues.Any(issue => issue.Path == "battle.packId"));
    var ex = AssertThrows<InvalidOperationException>(() =>
        ContentGameSaveStore.RestoreBattle(pack, loaded));
    AssertTrue(ex.Message.Contains("other.pack", StringComparison.Ordinal));
}

static void ContentGameSaveStoreRoundTripsInventoryState()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.inventory_save", "Demo Inventory Save");
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var inventory = new ContentInventoryState(pack.Metadata.PackId);
    inventory.AddCurrency(20);
    inventory.AddItem("demo.inventory_save.item.training_capsule", 2, maxStack: 9);

    var save = ContentGameSaveStore.Create(
        pack,
        progression,
        savedAtUtc: new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero),
        inventory: inventory);
    var json = ContentGameSaveStore.ToJson(save);
    var loaded = ContentGameSaveStore.FromJson(json);
    var restoredInventory = ContentGameSaveStore.RestoreInventory(pack, loaded);

    AssertTrue(json.Contains("\"inventory\"", StringComparison.Ordinal));
    AssertTrue(restoredInventory is not null);
    AssertEqual(20L, restoredInventory!.Currency);
    AssertEqual(2, restoredInventory.GetItemQuantity("demo.inventory_save.item.training_capsule"));

    loaded.Inventory!.Items["demo.inventory_save.item.missing"] = 1;
    var issues = ContentGameSaveStore.Validate(loaded, pack);
    AssertTrue(issues.Any(issue => issue.Path == "inventory.items[demo.inventory_save.item.missing]"));

    var game = ContentGameSession.FromPack(pack);
    game.Inventory.AddCurrency(5);
    var bought = game.BuyFromShop(
        "demo.inventory_save.shop.training",
        "demo.inventory_save.item.training_capsule");
    AssertTrue(bought.Succeeded);
    AssertEqual(0L, game.Inventory.Currency);
    AssertEqual(1, game.Inventory.GetItemQuantity("demo.inventory_save.item.training_capsule"));

    var gameSave = game.CreateSaveState(new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero));
    var restoredGame = ContentGameSession.FromSaveState(
        pack,
        ContentGameSaveStore.FromJson(ContentGameSaveStore.ToJson(gameSave)));
    AssertEqual(0L, restoredGame.Inventory.Currency);
    AssertEqual(1, restoredGame.Inventory.GetItemQuantity("demo.inventory_save.item.training_capsule"));
}

static void ContentGameSaveStoreReportsValidationIssues()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.save_check", "Demo Save Check");
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    var map = ContentMapSession.FromPack(pack);
    var save = ContentGameSaveStore.Create(
        pack,
        progression,
        map,
        new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero));

    AssertEqual(0, ContentGameSaveStore.Validate(save, pack).Count);

    save.FormatVersion = "2.0.0";
    save.PackId = "other.pack";
    save.Progression.Experience = -1;
    save.Map!.CurrentNodeRef = "demo.missing_node";

    var issues = ContentGameSaveStore.Validate(save, pack);
    AssertTrue(issues.Any(issue => issue.Path == "formatVersion"));
    AssertTrue(issues.Any(issue => issue.Path == "packId"));
    AssertTrue(issues.Any(issue => issue.Path == "progression"));
    AssertTrue(issues.Any(issue => issue.Path == "map.packId"));
    AssertTrue(issues.Any(issue => issue.Path == "map"));

    var ex = AssertThrows<InvalidDataException>(() =>
        ContentGameSaveStore.RestoreProgression(pack, save));
    AssertTrue(ex.Message.Contains("2.0.0", StringComparison.Ordinal));
}

static void ContentGameSessionRunsMapBattleAndSaves()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));

    AssertTrue(game.Map is not null);
    AssertTrue(game.Battle is null);
    AssertEqual("example.node.start", game.Map!.CurrentNodeRef);
    AssertEqual("example.node.start", game.CreateMapSnapshot().CurrentNodeId);
    var routes = game.GetMapRouteOptions();
    AssertEqual(1, routes.Count);
    AssertEqual("example.node.training", routes[0].ToNodeRef);
    AssertTrue(game.CanMoveTo("example.node.training"));

    var moved = game.MoveTo("example.node.training");
    AssertEqual("example.node.training", moved.CurrentNodeId);
    AssertTrue(game.Battle is not null);
    AssertEqual("example.encounter.training", game.Battle!.EncounterRef);

    var loop = game.RunBattleLoop(maxRounds: 10);
    AssertTrue(loop.IsComplete);
    AssertEqual(BattleSide.Player, loop.Winner);

    var completed = game.CompleteBattle();
    AssertEqual(BattleSide.Player, completed.Winner);
    AssertTrue(completed.Rewards is not null);
    AssertTrue(completed.Rewards!.Applied);
    AssertTrue(completed.Map is not null);
    AssertTrue(completed.Map!.Flags.Contains("example.flag.training_complete"));
    AssertEqual(25L, game.Progression.Experience);
    AssertEqual(3L, game.Progression.Currency);
    AssertTrue(game.Progression.HasCompletedEncounter("example.encounter.training"));
    AssertTrue(game.Progression.HasFlag("example.flag.training_reward"));
    AssertTrue(game.Map.HasFlag("example.flag.training_complete"));
    AssertTrue(game.Map.HasFlag("example.flag.training_reward"));
    AssertTrue(game.Battle is null);
    AssertTrue(game.CanMoveTo("example.node.reward"));

    var save = game.CreateSaveState(new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero));
    AssertTrue(save.Battle is null);
    AssertEqual(25L, save.Progression.Experience);
    AssertEqual("example.node.training", save.Map!.CurrentNodeRef);
    AssertTrue(save.Map.Flags.Contains("example.flag.training_complete"));

    var restored = ContentGameSession.FromSaveState(game.Pack, ContentGameSaveStore.FromJson(ContentGameSaveStore.ToJson(save)));
    AssertEqual(25L, restored.Progression.Experience);
    AssertTrue(restored.Progression.HasFlag("example.flag.training_reward"));
    AssertTrue(restored.Map is not null);
    AssertTrue(restored.Map!.CanMoveTo("example.node.reward"));
    AssertTrue(restored.Battle is null);
}

static void ContentGameSessionExposesMenuActionFlow()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    game.MoveTo("example.node.training");

    var actor = new BattleActorRef(BattleSide.Player, 0);
    var choices = game.GetBattleActionChoices(actor);
    AssertEqual(1, choices.Count);
    AssertEqual("example.energy_beam", choices[0].ActionRef);
    AssertTrue(choices[0].IsAffordable);

    var targets = game.GetBattleTargetChoices(actor, choices[0].ActionRef);
    AssertEqual(1, targets.Count);
    AssertTrue(targets[0].IsDefault);
    AssertEqual(BattleSide.Opponent, targets[0].Actor.Side);
    AssertEqual(0, targets[0].Actor.Index);

    var result = game.SubmitBattleActionChoice(actor, choices[0].ActionRef, targets[0].Actor);
    AssertTrue(result.ExecutedAction);
    AssertEqual(targets[0].Actor, result.Target!.Value);
    AssertEqual(68, game.CreateBattleSnapshot().Opponents[0].CurrentHp);

    var save = game.CreateSaveState(new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero));
    AssertTrue(save.Battle is not null);
    AssertEqual(68, save.Battle!.OpponentRecords[0].CurrentHp);
}

static void ContentGameSessionRunsRequestedBattleRound()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "advanced-content-pack.json"));
    game.MoveTo("authoring.node.duel");

    var actor = new BattleActorRef(BattleSide.Player, 0);
    var target = new BattleActorRef(BattleSide.Opponent, 0);
    var duplicate = AssertThrows<ArgumentException>(() => game.RunBattleRound(new[]
    {
        new ContentBattleActionRequest(actor, "authoring.focus"),
        new ContentBattleActionRequest(actor, "authoring.combo_strike")
    }));
    AssertTrue(duplicate.Message.Contains("more than one action request", StringComparison.Ordinal));

    var round = game.RunBattleRound(new[]
    {
        new ContentBattleActionRequest(actor, "authoring.burst_beam", target)
    }, roundIndex: 1);

    AssertEqual(1, round.RoundIndex);
    AssertEqual(2, round.Actions.Count);
    AssertEqual("authoring.burst_beam", game.Battle!.GetSelectedActionId(round.Actions[0]));
    AssertEqual(target, round.Actions[0].Target!.Value);
    AssertEqual(2, round.After.Players[0].CurrentKi);
    AssertEqual(67, round.After.Opponents[0].CurrentHp);
}

static void ContentGameSessionBuildsRenderCommands()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    game.MoveTo("example.node.training");

    var actor = new BattleActorRef(BattleSide.Player, 0);
    var result = game.SubmitBattleActionChoice(actor, "example.energy_beam");
    var commands = game.BuildRenderCommands(result);

    AssertEqual(5, commands.Count);
    AssertEqual(ContentRenderCommandKind.EffectStarted, commands[0].Kind);
    AssertEqual(ContentRenderCommandKind.SoundRequested, commands[1].Kind);
    var soundAsset = commands[1].Asset ?? throw new InvalidOperationException("Expected sound asset command to be resolved.");
    AssertEqual("example.energy_beam.sound", soundAsset.Id);
    AssertEqual("sounds/energy-beam.wav", soundAsset.RelativePath);
    AssertEqual(ContentRenderCommandKind.SpriteRequested, commands[2].Kind);
    var spriteAsset = commands[2].Asset ?? throw new InvalidOperationException("Expected sprite asset command to be resolved.");
    AssertEqual("example.energy_beam.sprite", spriteAsset.Id);
    AssertEqual("sprites/energy-beam.png", spriteAsset.RelativePath);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[4].Kind);
    AssertEqual(80, commands[4].PreviousValue);
    AssertEqual(68, commands[4].CurrentValue);

    var sink = new RecordingCommandSink();
    game.PlayRenderCommands(result, sink);
    AssertEqual(commands.Count, sink.Commands.Count);
    AssertEqual(soundAsset.FullPath, sink.Commands[1].Asset!.FullPath);
}

static void ContentGameSessionBuildsRoundRenderCommands()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    game.MoveTo("example.node.training");

    var round = game.RunBattleRound(roundIndex: 1);
    var commands = game.BuildRenderCommands(round);

    AssertEqual(7, commands.Count);
    AssertEqual(ContentRenderCommandKind.EffectStarted, commands[0].Kind);
    AssertEqual(new BattleActorRef(BattleSide.Player, 0), commands[0].Actor!.Value);
    AssertEqual(ContentRenderCommandKind.SoundRequested, commands[1].Kind);
    AssertTrue(commands[1].Asset is not null);
    AssertEqual("example.energy_beam.sound", commands[1].Asset!.Id);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[4].Kind);
    AssertEqual(80, commands[4].PreviousValue);
    AssertEqual(68, commands[4].CurrentValue);
    AssertEqual(ContentRenderCommandKind.EffectStarted, commands[5].Kind);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), commands[5].Actor!.Value);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[6].Kind);
    AssertEqual(100, commands[6].PreviousValue);
    AssertEqual(94, commands[6].CurrentValue);

    var sink = new RecordingCommandSink();
    game.PlayRenderCommands(round, sink);
    AssertEqual(commands.Count, sink.Commands.Count);
    AssertEqual(commands[1].Asset!.FullPath, sink.Commands[1].Asset!.FullPath);
}

static void ContentGameSessionBuildsLoopRenderCommands()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    game.MoveTo("example.node.training");

    var loop = game.RunBattleLoop(maxRounds: 2);
    var commands = game.BuildRenderCommands(loop);

    AssertFalse(loop.IsComplete);
    AssertTrue(loop.ReachedRoundLimit);
    AssertEqual(2, loop.Rounds.Count);
    AssertEqual(14, commands.Count);
    AssertEqual(ContentRenderCommandKind.SoundRequested, commands[1].Kind);
    AssertEqual("example.energy_beam.sound", commands[1].Asset!.Id);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[4].Kind);
    AssertEqual(80, commands[4].PreviousValue);
    AssertEqual(68, commands[4].CurrentValue);
    AssertEqual(ContentRenderCommandKind.SoundRequested, commands[8].Kind);
    AssertEqual("example.energy_beam.sound", commands[8].Asset!.Id);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[11].Kind);
    AssertEqual(68, commands[11].PreviousValue);
    AssertEqual(56, commands[11].CurrentValue);

    var sink = new RecordingCommandSink();
    game.PlayRenderCommands(loop, sink);
    AssertEqual(commands.Count, sink.Commands.Count);
    AssertEqual(commands[8].Asset!.FullPath, sink.Commands[8].Asset!.FullPath);
}

static void ContentGameSessionResolvesMapPresentationAssets()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "advanced-content-pack.json"));

    var assets = game.ResolveMapPresentationAssets();

    AssertEqual("authoring.map.training_path", assets.MapId);
    AssertTrue(assets.Background is not null);
    AssertEqual("authoring.map.background", assets.Background!.Id);
    AssertEqual("sprites/map-background.png", assets.Background.RelativePath);
    AssertTrue(assets.Music is not null);
    AssertEqual("authoring.map.music", assets.Music!.Id);
    AssertEqual("sounds/map-theme.ogg", assets.Music.RelativePath);
    AssertTrue(assets.Music.Loop);
    AssertEqual(3, assets.NodeSprites.Count);
    AssertEqual("sprites/map-camp.png", assets.NodeSprites["authoring.node.camp"].RelativePath);
    AssertEqual("sprites/map-duel.png", assets.NodeSprites["authoring.node.duel"].RelativePath);
    AssertEqual("sprites/map-reward.png", assets.NodeSprites["authoring.node.reward"].RelativePath);
}

static void ContentGameSessionLoadsInstalledPackAssets()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.game_installed", "Demo Game Installed");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.game-installed.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: true);
        ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot);

        var game = ContentGameSession.LoadFromInstallRoot(installRoot, "demo.game_installed");

        AssertTrue(game.InstalledPack is not null);
        AssertTrue(game.Assets is not null);
        AssertEqual("demo.game_installed", game.Pack.Metadata.PackId);
        AssertTrue(game.InstalledPack!.HasAllAssets);
        AssertTrue(game.Map is not null);

        var sprite = game.Assets!.ResolveSprite("demo.game_installed.hero.battle");
        AssertTrue(File.Exists(sprite.FullPath));
        AssertTrue(sprite.FullPath.StartsWith(game.InstalledPack.Directory, StringComparison.OrdinalIgnoreCase));

        game.MoveTo("demo.game_installed.node.training");
        AssertTrue(game.Battle is not null);
        AssertEqual("demo.game_installed.encounter.training", game.Battle!.EncounterRef);

        var save = game.CreateSaveState(new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero));
        var restored = ContentGameSession.FromInstalledSaveState(game.InstalledPack, save);
        AssertTrue(restored.InstalledPack is not null);
        AssertTrue(restored.Assets is not null);
        AssertTrue(restored.Battle is not null);
        AssertEqual("demo.game_installed.encounter.training", restored.Battle!.EncounterRef);
        AssertTrue(File.Exists(restored.Assets!.ResolveSprite("demo.game_installed.hero.battle").FullPath));

        var actor = new BattleActorRef(BattleSide.Player, 0);
        restored.SubmitBattleActionChoice(actor, "demo.game_installed.quick_strike");
        var savePath = Path.Combine(tempDirectory, "installed-save.json");
        restored.SaveToFile(savePath);

        var restoredFromLibrary = ContentGameSession.LoadFromInstallRootSaveFile(installRoot, savePath);

        AssertEqual("demo.game_installed", restoredFromLibrary.Pack.Metadata.PackId);
        AssertTrue(restoredFromLibrary.InstalledPack is not null);
        AssertTrue(restoredFromLibrary.Assets is not null);
        AssertTrue(restoredFromLibrary.Battle is not null);
        AssertEqual(72, restoredFromLibrary.CreateBattleSnapshot().Opponents[0].CurrentHp);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentGameSessionLoadsInstalledPackAssetsAssetFree()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.game_installed_asset_free", "Demo Game Installed Asset Free");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.game-installed-asset-free.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: false);
        ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot, checkAssets: false);

        AssertThrows<InvalidOperationException>(() =>
            ContentGameSession.LoadFromInstallRoot(installRoot, "demo.game_installed_asset_free"));

        var game = ContentGameSession.LoadFromInstallRootAssetFree(installRoot, "demo.game_installed_asset_free");

        AssertTrue(game.InstalledPack is not null);
        AssertTrue(game.Assets is not null);
        AssertEqual("demo.game_installed_asset_free", game.Pack.Metadata.PackId);
        AssertTrue(game.Map is not null);
        AssertEqual(0, game.InstalledPack!.MissingAssets.Count);

        game.MoveTo("demo.game_installed_asset_free.node.training");
        AssertTrue(game.Battle is not null);
        AssertEqual("demo.game_installed_asset_free.encounter.training", game.Battle!.EncounterRef);

        var savePath = Path.Combine(tempDirectory, "installed-asset-free-save.json");
        game.SaveToFile(savePath);
        AssertThrows<InvalidOperationException>(() =>
            ContentGameSession.LoadFromInstallRootSaveFile(installRoot, savePath));

        var restored = ContentGameSession.LoadFromInstallRootSaveFileAssetFree(installRoot, savePath);
        AssertEqual("demo.game_installed_asset_free", restored.Pack.Metadata.PackId);
        AssertTrue(restored.InstalledPack is not null);
        AssertTrue(restored.Assets is not null);
        AssertTrue(restored.Battle is not null);
        AssertEqual("demo.game_installed_asset_free.encounter.training", restored.Battle!.EncounterRef);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentGameSessionLoadsInstallRootSaveFileAssetFree()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.game_installed_asset_free_save", "Demo Game Installed Asset Free Save");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var bundlePath = Path.Combine(tempDirectory, "demo.game-installed-asset-free-save.zip");
        var installRoot = Path.Combine(tempDirectory, "installed");
        CreateTestBundle(bundlePath, pack, includeAssets: false);
        ContentPackBundleInstaller.InstallFromFile(bundlePath, installRoot, checkAssets: false);

        var game = ContentGameSession.LoadFromInstallRootAssetFree(installRoot, "demo.game_installed_asset_free_save");
        var savePath = Path.Combine(tempDirectory, "installed-asset-free-save.json");
        game.SaveToFile(savePath);

        AssertThrows<InvalidOperationException>(() =>
            ContentGameSession.LoadFromInstallRootSaveFile(installRoot, savePath));

        game.MoveTo("demo.game_installed_asset_free_save.node.training");
        AssertTrue(game.Battle is not null);
        AssertEqual("demo.game_installed_asset_free_save.encounter.training", game.Battle!.EncounterRef);

        var save = game.CreateSaveState(new DateTimeOffset(2026, 5, 5, 6, 7, 8, TimeSpan.Zero));
        game.SaveToFile(savePath);

        var restored = ContentGameSession.LoadFromInstallRootSaveFileAssetFree(installRoot, savePath);
        AssertEqual("demo.game_installed_asset_free_save", restored.Pack.Metadata.PackId);
        AssertTrue(restored.InstalledPack is not null);
        AssertTrue(restored.Assets is not null);
        AssertTrue(restored.Battle is not null);
        AssertEqual("demo.game_installed_asset_free_save.encounter.training", restored.Battle!.EncounterRef);
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentGameSessionRoundTripsActiveBattle()
{
    var root = FindRemakeKitRoot();
    var game = ContentGameSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    game.MoveTo("example.node.training");

    var actor = new BattleActorRef(BattleSide.Player, 0);
    game.SubmitBattleActionChoice(actor, "example.energy_beam");
    var save = game.CreateSaveState(new DateTimeOffset(2026, 4, 5, 6, 7, 8, TimeSpan.Zero));
    AssertTrue(save.Battle is not null);
    AssertEqual("battle-save.schema.json", save.Battle!.Schema);
    AssertEqual("1.0.0", save.Battle.FormatVersion);
    AssertEqual("example.encounter.training", save.Battle.EncounterRef);
    AssertEqual(68, save.Battle.OpponentRecords[0].CurrentHp);

    var restored = ContentGameSession.FromSaveState(game.Pack, ContentGameSaveStore.FromJson(ContentGameSaveStore.ToJson(save)));
    AssertTrue(restored.Map is not null);
    AssertEqual("example.node.training", restored.Map!.CurrentNodeRef);
    AssertTrue(restored.Battle is not null);
    AssertEqual("example.encounter.training", restored.Battle!.EncounterRef);
    AssertEqual(68, restored.Battle.CreateSnapshot().Opponents[0].CurrentHp);

    var ex = AssertThrows<InvalidOperationException>(() => restored.MoveTo("example.node.reward"));
    AssertTrue(ex.Message.Contains("battle is active", StringComparison.Ordinal));
}

static void ContentMapSessionAppliesRewardsToProgressionState()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var map = ContentMapSession.FromPack(pack);
    var progression = new ContentProgressionState(pack.Metadata.PackId);

    map.MoveTo("example.node.training");
    var battle = map.StartEncounter();
    battle.State.OpponentRecords[0].CurrentHp = 0;

    var completed = map.CompleteEncounter(battle, progression: progression);
    AssertTrue(completed.Flags.Contains("example.flag.training_complete"));
    AssertTrue(completed.Flags.Contains("example.flag.training_reward"));
    AssertEqual(25L, progression.Experience);
    AssertTrue(progression.HasCompletedEncounter("example.encounter.training"));

    var repeated = map.CompleteEncounter(battle, progression: progression);
    AssertTrue(repeated.Flags.Contains("example.flag.training_reward"));
    AssertEqual(25L, progression.Experience);
}

static void ContentMapSessionMovesAndStartsEncounter()
{
    var root = FindRemakeKitRoot();
    var session = ContentMapSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));

    var initial = session.CreateSnapshot();
    AssertEqual("example.map.training", initial.MapId);
    AssertEqual("example.node.start", initial.CurrentNodeId);
    AssertEqual(1, initial.Routes.Count);
    AssertEqual("example.node.training", initial.Routes[0].ToNodeRef);

    var moved = session.MoveTo("example.node.training");
    AssertEqual("example.encounter.training", moved.CurrentEncounterId);
    AssertTrue(moved.VisitedNodeRefs.Contains("example.node.start"));
    AssertTrue(moved.VisitedNodeRefs.Contains("example.node.training"));

    var battle = session.StartEncounter();
    AssertEqual("example.hero", battle.PlayerCharacterRefs[0]);
    AssertEqual("example.enemy", battle.OpponentCharacterRefs[0]);
}

static void ContentMapSessionAppliesRouteFlags()
{
    var pack = MapProgressionPack();
    var session = ContentMapSession.FromPack(pack, "demo.map.training");
    var initial = session.CreateSnapshot();

    AssertFalse(initial.Flags.Contains("demo.flag.open"));
    AssertFalse(session.CanMoveTo("demo.node.gate"));
    AssertTrue(session.CanMoveTo("demo.node.switch"));
    AssertEqual(1, initial.Routes.Count);

    var opened = session.MoveTo("demo.node.switch");
    AssertTrue(opened.Flags.Contains("demo.flag.open"));
    AssertTrue(session.HasFlag("demo.flag.open"));
    AssertTrue(session.CanMoveTo("demo.node.gate"));

    session.ClearFlag("demo.flag.open");
    AssertFalse(session.CanMoveTo("demo.node.gate"));
    session.SetFlag("demo.flag.open");

    var gate = session.MoveTo("demo.node.gate");
    AssertEqual("demo.encounter.training", gate.CurrentEncounterId);
    AssertTrue(gate.VisitedNodeRefs.Contains("demo.node.switch"));
    AssertTrue(gate.Flags.Contains("demo.flag.open"));
}

static void ContentMapSessionRestoresSaveState()
{
    var pack = MapProgressionPack();
    var session = ContentMapSession.FromPack(pack, "demo.map.training");

    session.MoveTo("demo.node.switch");
    var saveState = session.CreateSaveState();
    var restored = ContentMapSession.FromSaveState(pack, saveState);

    AssertEqual("demo.validation", saveState.PackId);
    AssertEqual("demo.map.training", saveState.MapId);
    AssertEqual("demo.node.switch", saveState.CurrentNodeRef);
    AssertTrue(saveState.VisitedNodeRefs.Contains("demo.node.start"));
    AssertTrue(saveState.VisitedNodeRefs.Contains("demo.node.switch"));
    AssertTrue(saveState.Flags.Contains("demo.flag.open"));
    AssertEqual("demo.node.switch", restored.CurrentNodeRef);
    AssertTrue(restored.HasFlag("demo.flag.open"));
    AssertTrue(restored.VisitedNodeRefs.Contains("demo.node.start"));
    AssertTrue(restored.CanMoveTo("demo.node.gate"));

    var gate = restored.MoveTo("demo.node.gate");
    AssertEqual("demo.encounter.training", gate.CurrentEncounterId);
}

static void ContentMapSessionCompletesEncounterAndUnlocksRoute()
{
    var root = FindRemakeKitRoot();
    var session = ContentMapSession.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));

    session.MoveTo("example.node.training");
    AssertFalse(session.HasFlag("example.flag.training_complete"));
    AssertFalse(session.CanMoveTo("example.node.reward"));

    var battle = session.StartEncounter();
    AssertEqual("example.encounter.training", battle.EncounterRef);
    battle.State.OpponentRecords[0].CurrentHp = 0;

    var completed = session.CompleteEncounter(battle);
    AssertTrue(completed.Flags.Contains("example.flag.training_complete"));
    AssertTrue(completed.Flags.Contains("example.flag.training_reward"));
    AssertTrue(session.CanMoveTo("example.node.reward"));

    var reward = session.MoveTo("example.node.reward");
    AssertEqual("example.node.reward", reward.CurrentNodeId);
    AssertTrue(reward.VisitedNodeRefs.Contains("example.node.training"));
}

static void ContentPackRuntimeCatalogResolvesAssets()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var sprite = runtime.GetSprite("example.energy_beam.sprite");
    AssertEqual("animation", sprite.Kind);
    AssertEqual("sprites/energy-beam.png", sprite.Path);

    var sound = runtime.GetSound("example.energy_beam.sound");
    AssertEqual("sfx", sound.Kind);
    AssertEqual("sounds/energy-beam.wav", sound.Path);
}

static void ContentAssetAuditorReportsMissingAndPresentFiles()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.asset_audit", "Demo Asset Audit");
    var tempDirectory = CreateTempDirectory();
    try
    {
        var presentSpritePath = Path.Combine(tempDirectory, "sprites", "impact.png");
        Directory.CreateDirectory(Path.GetDirectoryName(presentSpritePath)!);
        File.WriteAllText(presentSpritePath, "owned placeholder");

        var runtime = ContentPackRuntimeBuilder.Build(pack);
        var resolver = ContentAssetResolver.FromPackDirectory(runtime, tempDirectory);
        var audit = ContentAssetAuditor.Audit(pack, resolver);

        AssertEqual(5, audit.Assets.Count);
        AssertFalse(audit.AllAssetsPresent);
        AssertEqual(4, audit.MissingAssets.Count);
        AssertTrue(audit.Assets.Any(entry =>
            entry.Exists &&
            entry.Asset.AssetType == "sprite" &&
            entry.Asset.RelativePath == "sprites/impact.png"));
        AssertTrue(audit.MissingAssets.Any(entry =>
            entry.Asset.AssetType == "sound" &&
            entry.Asset.RelativePath == "sounds/impact.wav"));
    }
    finally
    {
        Directory.Delete(tempDirectory, recursive: true);
    }
}

static void ContentAssetResolverMapsPresentationEvents()
{
    var root = FindRemakeKitRoot();
    var packPath = Path.Combine(root, "examples", "minimal-content-pack.json");
    var session = ContentBattleSession.LoadFromFile(
        packPath,
        new[] { "example.hero" },
        new[] { "example.enemy" });
    var assets = ContentAssetResolver.FromPackPath(session.Runtime, packPath);

    var result = session.SubmitAction(new BattleActorRef(BattleSide.Player, 0));
    var soundEvent = result.EffectResult!.Events.First(item => item.Kind == ContentEffectEventKind.SoundRequested);
    var spriteEvent = result.EffectResult!.Events.First(item => item.Kind == ContentEffectEventKind.SpriteRequested);
    var resolved = assets.ResolveEvent(soundEvent);
    var sprite = assets.ResolveEvent(spriteEvent);

    AssertEqual("sound", resolved!.AssetType);
    AssertEqual("example.energy_beam.sound", resolved.Id);
    AssertEqual("sounds/energy-beam.wav", resolved.RelativePath);
    AssertEqual(0.8, resolved.Volume);
    AssertTrue(resolved.FullPath.EndsWith(
        Path.Combine("examples", "sounds", "energy-beam.wav"),
        StringComparison.OrdinalIgnoreCase));
    AssertEqual("sprite", sprite!.AssetType);
    AssertEqual(32, sprite.FrameWidth);
    AssertEqual(32, sprite.FrameHeight);
}

static void ContentRenderCommandBuilderMapsActionEvents()
{
    var root = FindRemakeKitRoot();
    var packPath = Path.Combine(root, "examples", "minimal-content-pack.json");
    var session = ContentBattleSession.LoadFromFile(
        packPath,
        new[] { "example.hero" },
        new[] { "example.enemy" });
    var assets = ContentAssetResolver.FromPackPath(session.Runtime, packPath);

    var result = session.SubmitAction(new BattleActorRef(BattleSide.Player, 0));
    var commands = ContentRenderCommandBuilder.FromActionResult(result, assets);

    AssertEqual(5, commands.Count);
    AssertEqual(ContentRenderCommandKind.EffectStarted, commands[0].Kind);
    AssertEqual(ContentRenderCommandKind.SoundRequested, commands[1].Kind);
    AssertEqual("sound", commands[1].Asset!.AssetType);
    AssertEqual("sounds/energy-beam.wav", commands[1].Asset!.RelativePath);
    AssertEqual(ContentRenderCommandKind.SpriteRequested, commands[2].Kind);
    AssertEqual("sprite", commands[2].Asset!.AssetType);
    AssertEqual(ContentRenderCommandKind.WaitRequested, commands[3].Kind);
    AssertEqual(120, commands[3].WaitMs);
    AssertEqual(ContentRenderCommandKind.HpChanged, commands[4].Kind);
    AssertEqual(80L, commands[4].PreviousValue);
    AssertEqual(68L, commands[4].CurrentValue);
}

static void ContentRenderCommandPlayerSendsCommandsInOrder()
{
    var root = FindRemakeKitRoot();
    var packPath = Path.Combine(root, "examples", "minimal-content-pack.json");
    var session = ContentBattleSession.LoadFromFile(
        packPath,
        new[] { "example.hero" },
        new[] { "example.enemy" });
    var assets = ContentAssetResolver.FromPackPath(session.Runtime, packPath);
    var sink = new RecordingCommandSink();

    var result = session.SubmitAction(new BattleActorRef(BattleSide.Player, 0));
    ContentRenderCommandPlayer.Play(result, assets, sink);

    AssertEqual(5, sink.Commands.Count);
    AssertEqual(ContentRenderCommandKind.EffectStarted, sink.Commands[0].Kind);
    AssertEqual(ContentRenderCommandKind.SoundRequested, sink.Commands[1].Kind);
    AssertEqual(ContentRenderCommandKind.SpriteRequested, sink.Commands[2].Kind);
    AssertEqual(ContentRenderCommandKind.WaitRequested, sink.Commands[3].Kind);
    AssertEqual(ContentRenderCommandKind.HpChanged, sink.Commands[4].Kind);
}

static void ContentBattleFactoryCreatesStateFromPackCharacters()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var state = ContentBattleFactory.CreateBattleState(
        runtime,
        new[] { "example.hero" },
        new[] { "example.enemy" });

    AssertEqual(1, state.PlayerRecords.Count);
    AssertEqual(1, state.OpponentRecords.Count);

    var hero = state.PlayerRecords[0];
    AssertEqual((byte)0xC0, hero.SlotFlags);
    AssertEqual((byte)0x80, hero.Control);
    AssertEqual(runtime.GetCardId("example.card.power_1"), hero.CardId);
    AssertEqual(100, hero.CurrentHp);
    AssertEqual(100, hero.MaxHp);
    AssertEqual(20, hero.CurrentKi);
    AssertEqual(20, hero.MaxKi);
    AssertEqual(12, hero.Attack);
    AssertEqual(8, hero.Defense);
    AssertEqual(6, hero.Speed);
    AssertEqual(10L, hero.BaseBattlePower);
    AssertEqual((byte)1, hero.CardAttack);
    AssertEqual((byte)8, hero.CardDefense);
    AssertEqual((byte)6, hero.PriorityValue);

    var enemy = state.OpponentRecords[0];
    AssertEqual((byte)0x40, enemy.SlotFlags);
    AssertEqual((byte)0x00, enemy.Control);
    AssertEqual(runtime.GetCardId("example.card.quick_1"), enemy.CardId);
    AssertEqual(80, enemy.CurrentHp);

    var result = ContentActionExecutor.SelectAndExecute(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0));

    AssertTrue(result.ExecutedAction);
    AssertEqual(68, enemy.CurrentHp);
}

static void ContentEffectExecutorAppliesAuthoredActionOperations()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var actionId = runtime.GetActionId("example.energy_beam");

    var source = PlayerRecord();
    source.CurrentHp = 100;
    source.MaxHp = 100;
    var target = OpponentRecord();
    target.CurrentHp = 80;
    target.MaxHp = 80;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteAction(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        actionId);

    AssertEqual(5, result.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, result.Events[0].Kind);
    AssertEqual(ContentEffectEventKind.SoundRequested, result.Events[1].Kind);
    AssertEqual("example.energy_beam.sound", result.Events[1].SoundId);
    AssertEqual(ContentEffectEventKind.SpriteRequested, result.Events[2].Kind);
    AssertEqual("example.energy_beam.sprite", result.Events[2].SpriteId);
    AssertEqual(ContentEffectEventKind.WaitRequested, result.Events[3].Kind);
    AssertEqual(120, result.Events[3].WaitMs);
    AssertEqual(ContentEffectEventKind.HpChanged, result.Events[4].Kind);
    AssertEqual(80L, result.Events[4].PreviousValue);
    AssertEqual(68L, result.Events[4].CurrentValue);
    AssertEqual(68, target.CurrentHp);
}

static void ContentEffectExecutorAppliesStatusFlagsAndStats()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.effects",
            Name = "Demo Effects",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.mixed",
                Kind = "status",
                Operations =
                {
                    new EffectOperation { Op = "modifyKi", Target = "self", Amount = -3 },
                    new EffectOperation { Op = "modifyStat", Target = "self", Stat = "attack", Amount = 5 },
                    new EffectOperation { Op = "applyStatus", Target = "target", StatusId = "demo.stun", DurationTurns = 2 },
                    new EffectOperation { Op = "setFlag", Target = "target", FlagId = "demo.marked" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.CurrentKi = 10;
    source.MaxKi = 12;
    source.Attack = 3;
    var target = OpponentRecord();
    target.CurrentHp = 50;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.mixed");

    AssertEqual(5, result.Events.Count);
    AssertEqual(7, source.CurrentKi);
    AssertEqual(8, source.Attack);
    AssertEqual(2, target.Statuses["demo.stun"]);
    AssertTrue(target.Flags.Contains("demo.marked"));
    AssertEqual(ContentEffectEventKind.KiChanged, result.Events[1].Kind);
    AssertEqual(ContentEffectEventKind.StatChanged, result.Events[2].Kind);
    AssertEqual(ContentEffectEventKind.StatusApplied, result.Events[3].Kind);
    AssertEqual(ContentEffectEventKind.FlagSet, result.Events[4].Kind);
}

static void ContentEffectExecutorPreservesOriginalStatusCounterLifecycle()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.status_lifecycle",
            Name = "Demo Status Lifecycle",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.clear_generic_status",
                Kind = "status",
                Operations =
                {
                    new EffectOperation { Op = "clearStatus", Target = "target", StatusId = "demo.stun" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.field_status_counter",
                Kind = "status",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "applyStatusCounter",
                        Target = "field",
                        StatusId = "demo.status_bit.04",
                        Amount = 1,
                        BitMask = 0x04
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    var target = OpponentRecord();
    target.Statuses["demo.stun"] = 2;
    target.StatusCounter = 0x85;
    target.OriginalStatusGate = 0x04;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);
    var context = new ContentEffectContext(
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    var clear = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.clear_generic_status");
    AssertEqual(2, clear.Events.Count);
    AssertFalse(target.Statuses.ContainsKey("demo.stun"));
    AssertEqual((byte)0x85, target.StatusCounter);
    AssertEqual((byte)0x04, target.OriginalStatusGate);
    AssertEqual(ContentEffectEventKind.StatusCleared, clear.Events[1].Kind);

    var fieldTarget = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.field_status_counter");
    AssertEqual(1, fieldTarget.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, fieldTarget.Events[0].Kind);
    AssertEqual((byte)0x85, target.StatusCounter);
    AssertEqual((byte)0x04, target.OriginalStatusGate);
}

static void ContentEffectExecutorSetsControlBitsOnAllRecords()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.control_bits",
            Name = "Demo Control Bits",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.mass_control",
                Kind = "status",
                Operations =
                {
                    new EffectOperation { Op = "setControlBits", Target = "all-records", Amount = 0x70 }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var player = PlayerRecord(control: 0x83);
    var defeatedPlayer = PlayerRecord(control: 0x00);
    defeatedPlayer.CurrentHp = 0;
    var opponent = OpponentRecord(control: 0x8F);

    var state = new BattleState();
    state.PlayerRecords.Add(player);
    state.PlayerRecords.Add(defeatedPlayer);
    state.OpponentRecords.Add(opponent);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.mass_control");

    AssertEqual(4, result.Events.Count);
    AssertEqual(0xF3, player.Control);
    AssertEqual(0x70, defeatedPlayer.Control);
    AssertEqual(0xFF, opponent.Control);
    AssertTrue(result.Events.Skip(1).All(effectEvent => effectEvent.Kind == ContentEffectEventKind.StatChanged));
    AssertTrue(result.Events.Skip(1).All(effectEvent => effectEvent.Stat == "control"));
}

static void ContentEffectExecutorAppliesHalfPlusQuarterStatTransform()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.half_plus_quarter",
            Name = "Demo Half Plus Quarter",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.defense_debuff",
                Kind = "stat-modifier",
                Operations =
                {
                    new EffectOperation { Op = "setStatHalfPlusQuarter", Target = "target", Stat = "defenseScale" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    var target = OpponentRecord();
    target.DefenseScale = 7;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.defense_debuff");

    AssertEqual(2, result.Events.Count);
    AssertEqual(4, target.DefenseScale);
    AssertEqual(ContentEffectEventKind.StatChanged, result.Events[1].Kind);
    AssertEqual("defenseScale", result.Events[1].Stat);
    AssertEqual(7L, result.Events[1].PreviousValue);
    AssertEqual(4L, result.Events[1].CurrentValue);
}

static void ContentEffectExecutorAppliesOriginalStatusCounterHelper()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.status_counter",
            Name = "Demo Status Counter",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.status_counter",
                Kind = "status",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "applyStatusCounter",
                        Target = "target",
                        StatusId = "demo.status_bit.04",
                        Amount = 1,
                        BitMask = 0x04,
                        BonusAmount = 1,
                        RandomMask = 0x03,
                        RandomEquals = 0x00
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    var target = OpponentRecord();
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);
    var context = new ContentEffectContext(
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        new SequenceRandomSource(0x00, 0x01, 0x00));

    var first = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.status_counter");
    AssertEqual((byte)0x82, target.StatusCounter);
    AssertEqual((byte)0x04, target.OriginalStatusGate);
    AssertEqual(ContentEffectEventKind.StatChanged, first.Events[1].Kind);
    AssertEqual("statusCounter", first.Events[1].Stat);
    AssertEqual("demo.status_bit.04", first.Events[1].StatusId);
    AssertEqual(2, first.Events[1].Amount);
    AssertEqual(0L, first.Events[1].PreviousValue);
    AssertEqual(0x82L, first.Events[1].CurrentValue);

    _ = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.status_counter");
    AssertEqual((byte)0x83, target.StatusCounter);
    AssertEqual((byte)0x04, target.OriginalStatusGate);

    target.StatusCounter = 0xFE;
    _ = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.status_counter");
    AssertEqual((byte)0xFF, target.StatusCounter);
}

static void ContentEffectExecutorAppliesSharedOriginalStatusPrecheck()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.shared_status",
            Name = "Demo Shared Status",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.shared_status",
                Kind = "status",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "applySharedStatusCounter",
                        Target = "target",
                        StatusId = "demo.status_bit.01",
                        BitMask = 0x01
                    }
                }
            },
            new EffectDefinition
            {
                Id = "demo.shared_status_fixed",
                Kind = "status",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "applySharedStatusCounter",
                        Target = "target",
                        StatusId = "demo.status_bit.02",
                        Amount = 1,
                        BitMask = 0x02
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.EffectiveBattlePower = 100;
    var target = OpponentRecord();
    target.EffectiveBattlePower = 50;
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var context = new ContentEffectContext(
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        new SequenceRandomSource(0x01, 0x03, 0x00));

    var first = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.shared_status");
    AssertEqual((byte)0x82, target.StatusCounter);
    AssertEqual((byte)0x01, target.OriginalStatusGate);
    AssertEqual(2, first.Events[1].Amount);

    var skipped = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.shared_status");
    AssertEqual(ContentEffectEventKind.OperationSkipped, skipped.Events[1].Kind);
    AssertEqual((byte)0x82, target.StatusCounter);

    var fixedAmount = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.shared_status_fixed");
    AssertEqual((byte)0x81, target.StatusCounter);
    AssertEqual((byte)0x02, target.OriginalStatusGate);
    AssertEqual(1, fixedAmount.Events[1].Amount);
}

static void ContentEffectExecutorTransfersOriginalHpQuarter()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.hp_transfer",
            Name = "Demo HP Transfer",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.hp_transfer",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "transferHpQuarter", Target = "target" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.CurrentHp = 95;
    source.MaxHp = 100;
    var target = OpponentRecord();
    target.CurrentHp = 44;
    target.MaxHp = 44;
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.hp_transfer");

    AssertEqual(3, result.Events.Count);
    AssertEqual(33, target.CurrentHp);
    AssertEqual(106, source.CurrentHp);
    AssertEqual(ContentEffectEventKind.HpChanged, result.Events[1].Kind);
    AssertEqual(-11, result.Events[1].Amount);
    AssertEqual(44L, result.Events[1].PreviousValue);
    AssertEqual(33L, result.Events[1].CurrentValue);
    AssertEqual(ContentEffectEventKind.HpChanged, result.Events[2].Kind);
    AssertEqual(11, result.Events[2].Amount);
    AssertEqual(95L, result.Events[2].PreviousValue);
    AssertEqual(106L, result.Events[2].CurrentValue);

    // Original A435/A6BA: 65530 + floor(100/4) stores the low HP word.
    // This is distinct from clamping healing to the actor's maximum HP.
    source.CurrentHp = 65530;
    target.CurrentHp = 100;
    var wrapped = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(state, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0)),
        "demo.hp_transfer");
    AssertEqual(19, source.CurrentHp);
    AssertEqual(75, target.CurrentHp);
    AssertEqual(25, wrapped.Events[2].Amount);
    AssertEqual(65530L, wrapped.Events[2].PreviousValue);
    AssertEqual(19L, wrapped.Events[2].CurrentValue);

    source.CurrentHp = 65530;
    target.CurrentHp = 3;
    ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(state, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0)),
        "demo.hp_transfer");
    AssertEqual(65530, source.CurrentHp);
    AssertEqual(3, target.CurrentHp);
}

static void ContentEffectExecutorKnocksOutWithStandardCleanup()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.knockout",
            Name = "Demo Knockout",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.knockout",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "knockOut", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.CurrentHp = 41;
    source.CurrentEffectId = 0x09;
    var target = OpponentRecord();
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.knockout");

    AssertEqual(0, source.CurrentHp);
    AssertEqual((byte)0x80, source.SlotFlags);
    AssertEqual(PostDamageController.KoEffectId, source.CurrentEffectId);
    AssertEqual(4, result.Events.Count);
    AssertEqual(ContentEffectEventKind.HpChanged, result.Events[1].Kind);
    AssertEqual(-41, result.Events[1].Amount);
    AssertEqual(41L, result.Events[1].PreviousValue);
    AssertEqual(0L, result.Events[1].CurrentValue);
    AssertEqual("slotFlags", result.Events[2].Stat);
    AssertEqual(0xC0L, result.Events[2].PreviousValue);
    AssertEqual(0x80L, result.Events[2].CurrentValue);
    AssertEqual("currentEffectId", result.Events[3].Stat);
    AssertEqual(0x09L, result.Events[3].PreviousValue);
    AssertEqual(PostDamageController.KoEffectId, result.Events[3].CurrentValue);
}

static void ContentEffectExecutorCopiesQueuedCardAndMultipliesBattlePower()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.bp_x10",
            Name = "Demo BP x10",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.bp_x10",
                Kind = "transform",
                Operations =
                {
                    new EffectOperation { Op = "copyQueuedCardAndMultiplyBattlePower", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord(cardId: 3);
    source.QueuedCardId = 7;
    source.BaseBattlePower = 12345;
    source.EffectiveBattlePower = 12345;
    var target = OpponentRecord();
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_x10");

    AssertEqual(3, result.Events.Count);
    AssertEqual((byte)7, source.CardId);
    AssertEqual(123450L, source.BaseBattlePower);
    AssertEqual(123450L, source.EffectiveBattlePower);
    AssertEqual("cardId", result.Events[1].Stat);
    AssertEqual(3L, result.Events[1].PreviousValue);
    AssertEqual(7L, result.Events[1].CurrentValue);
    AssertEqual("battlePower", result.Events[2].Stat);
    AssertEqual(12345L, result.Events[2].PreviousValue);
    AssertEqual(123450L, result.Events[2].CurrentValue);
}

static void ContentEffectExecutorRestoresQueuedCardAndDividesBattlePower()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.bp_x10_restore",
            Name = "Demo BP x10 Restore",
            License = "CC0-1.0"
        },
        Cards =
        {
            new CardDefinition { Id = "demo.bp_x10_restore.card.special", Tags = { "original.card_attr.special" } },
            new CardDefinition { Id = "demo.bp_x10_restore.card.normal" },
            new CardDefinition { Id = "demo.bp_x10_restore.card.queued_special", Tags = { "original.card_attr.flagged" } }
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.bp_x10_restore",
                Kind = "transform",
                Operations =
                {
                    new EffectOperation { Op = "restoreQueuedCardAndDivideBattlePower", Target = "target" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    var target = OpponentRecord(cardId: 0);
    target.QueuedCardId = 1;
    target.BaseBattlePower = 123450;
    target.EffectiveBattlePower = 123450;
    var state = BattleStateWith(source, target);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_x10_restore");

    AssertEqual(3, result.Events.Count);
    AssertEqual((byte)1, target.CardId);
    AssertEqual(12345L, target.BaseBattlePower);
    AssertEqual(12345L, target.EffectiveBattlePower);
    AssertEqual("cardId", result.Events[1].Stat);
    AssertEqual(0L, result.Events[1].PreviousValue);
    AssertEqual(1L, result.Events[1].CurrentValue);
    AssertEqual("battlePower", result.Events[2].Stat);
    AssertEqual(123450L, result.Events[2].PreviousValue);
    AssertEqual(12345L, result.Events[2].CurrentValue);

    var normalCurrent = OpponentRecord(cardId: 1);
    normalCurrent.QueuedCardId = 0;
    normalCurrent.BaseBattlePower = 22220;
    normalCurrent.EffectiveBattlePower = 22220;
    var normalSkipState = BattleStateWith(PlayerRecord(), normalCurrent);
    var normalSkip = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            normalSkipState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_x10_restore");

    AssertEqual(2, normalSkip.Events.Count);
    AssertEqual(ContentEffectEventKind.OperationSkipped, normalSkip.Events[1].Kind);
    AssertEqual("cardId", normalSkip.Events[1].Stat);
    AssertEqual((byte)1, normalCurrent.CardId);
    AssertEqual(22220L, normalCurrent.BaseBattlePower);
    AssertEqual(22220L, normalCurrent.EffectiveBattlePower);

    var specialQueued = OpponentRecord(cardId: 0);
    specialQueued.QueuedCardId = 2;
    specialQueued.BaseBattlePower = 33330;
    specialQueued.EffectiveBattlePower = 33330;
    var specialSkipState = BattleStateWith(PlayerRecord(), specialQueued);
    var specialSkip = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            specialSkipState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_x10_restore");

    AssertEqual(2, specialSkip.Events.Count);
    AssertEqual(ContentEffectEventKind.OperationSkipped, specialSkip.Events[1].Kind);
    AssertEqual("queuedCardId", specialSkip.Events[1].Stat);
    AssertEqual((byte)0, specialQueued.CardId);
    AssertEqual(33330L, specialQueued.BaseBattlePower);
    AssertEqual(33330L, specialQueued.EffectiveBattlePower);
}

static void ContentEffectExecutorCopiesStrongestEligiblePlayerRecord()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.copy_strongest",
            Name = "Demo Copy Strongest",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.copy",
                Kind = "transform",
                Operations =
                {
                    new EffectOperation { Op = "copyStrongestEligiblePlayerRecord", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var weak = PlayerRecord(cardId: 0x11);
    weak.CurrentHp = 30;
    weak.MaxHp = 100;
    weak.EffectiveBattlePower = 1000;
    var excluded = PlayerRecord(cardId: 0x61);
    excluded.CurrentHp = 999;
    excluded.MaxHp = 999;
    excluded.EffectiveBattlePower = 9999;
    var strongest = PlayerRecord(cardId: 0x22);
    strongest.CurrentHp = 80;
    strongest.MaxHp = 120;
    strongest.EffectiveBattlePower = 4000;
    var inactive = PlayerRecord(cardId: 0x33);
    inactive.SlotFlags = 0;
    inactive.CurrentHp = 200;
    inactive.MaxHp = 200;
    inactive.EffectiveBattlePower = 8000;
    var copier = OpponentRecord(cardId: 0x44);
    copier.QueuedCardId = 0x55;
    copier.CurrentHp = 12;
    copier.MaxHp = 50;
    copier.EffectiveBattlePower = 600;

    var state = new BattleState();
    state.PlayerRecords.Add(weak);
    state.PlayerRecords.Add(excluded);
    state.PlayerRecords.Add(strongest);
    state.PlayerRecords.Add(inactive);
    state.OpponentRecords.Add(copier);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Opponent, 0),
            new BattleActorRef(BattleSide.Player, 0)),
        "demo.copy");

    AssertEqual((byte)0x22, copier.CardId);
    AssertEqual((byte)0x22, copier.QueuedCardId);
    AssertEqual(80, copier.CurrentHp);
    AssertEqual(120, copier.MaxHp);
    AssertEqual(3000L, copier.EffectiveBattlePower);
    AssertEqual(3000L, copier.BaseBattlePower);
    AssertTrue(copier.Flags.Contains("original.flag.copy_transformed"));
    AssertEqual(7, result.Events.Count);
    AssertTrue(result.Events.Any(effectEvent => effectEvent.Kind == ContentEffectEventKind.StatChanged && effectEvent.Stat == "cardId" && effectEvent.CurrentValue == 0x22));
    AssertTrue(result.Events.Any(effectEvent => effectEvent.Kind == ContentEffectEventKind.StatChanged && effectEvent.Stat == "battlePower" && effectEvent.CurrentValue == 3000));
    AssertTrue(result.Events.Any(effectEvent => effectEvent.Kind == ContentEffectEventKind.FlagSet && effectEvent.FlagId == "original.flag.copy_transformed"));
}

static void ContentEffectExecutorBoostsRandomActiveOpponentDefense()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.power_up_ki",
            Name = "Demo Power Up KI",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.power_up_ki",
                Kind = "stat-modifier",
                Operations =
                {
                    new EffectOperation { Op = "boostRandomActiveOpponentDefense", Amount = 20 }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    var rejectedInactive = OpponentRecord();
    rejectedInactive.Defense = 50;
    rejectedInactive.SlotFlags = 0;
    var selected = OpponentRecord();
    selected.Defense = 250;
    var untouched = OpponentRecord();
    untouched.Defense = 10;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(untouched);
    state.OpponentRecords.Add(rejectedInactive);
    state.OpponentRecords.Add(selected);

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0),
            new SequenceRandomSource(0x06, 0x01, 0x02)),
        "demo.power_up_ki");

    AssertEqual(10, untouched.Defense);
    AssertEqual(50, rejectedInactive.Defense);
    AssertEqual(255, selected.Defense);
    AssertEqual(2, result.Events.Count);
    AssertEqual(ContentEffectEventKind.StatChanged, result.Events[1].Kind);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 2), result.Events[1].Target!.Value);
    AssertEqual("defense", result.Events[1].Stat);
    AssertEqual(250L, result.Events[1].PreviousValue);
    AssertEqual(255L, result.Events[1].CurrentValue);
}

static void ContentEffectExecutorDrainsKiByOriginalDivisorTable()
{
    // Effect $4C handler at LoROM $85:A7E5 reads RNG byte $7E:002F, indexes the 16-byte divisor
    // table at $05:A99A, and deducts floor(targetCurrentKi / divisor) from the active target.
    // First-hit slice (table[0..7]) is selected when the follow-up flag is clear; second-hit slice
    // (table[8..15]) is selected when the flag is set. With rng=0x05 and follow-up clear:
    //   index = (0x05 & 0x07) | 0 = 5 → divisor = table[5] = 0x10
    //   amount = floor(64 / 16) = 4
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.drain_ki",
            Name = "Demo Drain KI",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.drain_ki",
                Kind = "resource",
                Operations =
                {
                    new EffectOperation { Op = "drainKiByDivisorTable", Target = "target" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.CurrentKi = 7;
    source.MaxKi = 10;
    var target = OpponentRecord();
    target.CurrentKi = 64;
    target.MaxKi = 64;
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var firstHit = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0),
            new SequenceRandomSource(0x05)),
        "demo.drain_ki");

    AssertEqual(60, target.CurrentKi);
    AssertEqual(7, source.CurrentKi); // source KI is intentionally unchanged: ROM handler only writes target slot.
    AssertTrue(target.Flags.Contains("original.flag.drain_ki_followup"));
    AssertEqual(ContentEffectEventKind.KiChanged, firstHit.Events[1].Kind);
    AssertEqual(-4, firstHit.Events[1].Amount);
    AssertEqual(64L, firstHit.Events[1].PreviousValue);
    AssertEqual(60L, firstHit.Events[1].CurrentValue);

    // Follow-up hit selects table[8..15]; rng=0x02, follow-up flag set:
    //   index = (0x02 & 0x07) | 0x08 = 0x0A → divisor = table[10] = 0x05
    //   amount = floor(60 / 5) = 12
    var followUp = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0),
            new SequenceRandomSource(0x02)),
        "demo.drain_ki");

    AssertEqual(48, target.CurrentKi);
    AssertEqual(-12, followUp.Events[1].Amount);

    // Zero-amount drain marks the miss flag and emits OperationSkipped instead of KiChanged.
    target.CurrentKi = 4;
    var miss = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0),
            new SequenceRandomSource(0x05)),
        "demo.drain_ki");

    // Follow-up flag still set from the previous hit, so index = 5 | 8 = 0x0D, divisor = table[13] = 0x08, amount = 4/8 = 0.
    AssertEqual(4, target.CurrentKi);
    AssertTrue(target.Flags.Contains("original.flag.drain_ki_missed"));
    AssertEqual(ContentEffectEventKind.OperationSkipped, miss.Events[1].Kind);
}

static void ContentEffectExecutorBoostsBattlePowerHalfOrQuarterOnce()
{
    // Effect $4B handler at LoROM $85:A700 adds floor(BP/2) to the active record's BP, halving
    // again to floor(BP/4) when the active card byte +$01 equals $2F. The once-per-target gate is
    // modeled with a per-record flag.
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.bp_boost_once",
            Name = "Demo BP Boost Once",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.bp_boost_once",
                Kind = "stat-modifier",
                Operations =
                {
                    new EffectOperation { Op = "boostBattlePowerHalfOrQuarterOnce", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord(cardId: 0x10);
    source.EffectiveBattlePower = 1000;
    var target = OpponentRecord();
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var first = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_boost_once");

    AssertEqual(1500L, source.EffectiveBattlePower);
    AssertEqual(ContentEffectEventKind.StatChanged, first.Events[1].Kind);
    AssertEqual(500, first.Events[1].Amount);
    AssertEqual("battlePower", first.Events[1].Stat);
    AssertTrue(source.Flags.Contains("original.flag.boost_4b_used"));

    // Second activation hits the once-per-target gate and emits OperationSkipped.
    var second = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_boost_once");

    AssertEqual(1500L, source.EffectiveBattlePower);
    AssertEqual(ContentEffectEventKind.OperationSkipped, second.Events[1].Kind);

    // Quarter-card path: cardId == $2F → BP += BP / 4.
    var quarter = PlayerRecord(cardId: 0x2F);
    quarter.EffectiveBattlePower = 4000;
    var quarterState = new BattleState();
    quarterState.PlayerRecords.Add(quarter);
    quarterState.OpponentRecords.Add(OpponentRecord());

    ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            quarterState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_boost_once");

    AssertEqual(5000L, quarter.EffectiveBattlePower);

    // Saturation: starting BP near the 24-bit ceiling clamps at $FFFFFF.
    var saturated = PlayerRecord(cardId: 0x10);
    saturated.EffectiveBattlePower = 0xFF_0000;
    var satState = new BattleState();
    satState.PlayerRecords.Add(saturated);
    satState.OpponentRecords.Add(OpponentRecord());

    ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            satState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bp_boost_once");

    AssertEqual(0xFF_FFFFL, saturated.EffectiveBattlePower);
}

static void ContentEffectExecutorSetsKaiokenState()
{
    // Effect $52 handler at LoROM $85:A87B writes the Kaioken card byte $3A to the active slot
    // card field +$01 and sets the Kaioken state sentinel $0C36=$80.
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.kaioken",
            Name = "Demo Kaioken",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.kaioken",
                Kind = "transform",
                Operations =
                {
                    new EffectOperation { Op = "setKaiokenState", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord(cardId: 0x05);
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(OpponentRecord());

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.kaioken");

    AssertEqual((byte)0x3A, source.CardId);
    AssertTrue(source.Flags.Contains("original.flag.kaioken_active"));
    AssertEqual(3, result.Events.Count);
    AssertEqual(ContentEffectEventKind.StatChanged, result.Events[1].Kind);
    AssertEqual("cardId", result.Events[1].Stat);
    AssertEqual(0x05L, result.Events[1].PreviousValue);
    AssertEqual(0x3AL, result.Events[1].CurrentValue);
    AssertEqual(ContentEffectEventKind.FlagSet, result.Events[2].Kind);
    AssertEqual("original.flag.kaioken_active", result.Events[2].FlagId);
}

static void ContentEffectExecutorRunsAttackScaleAndCard9StateMechanics()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.attack_scale_state",
            Name = "Demo Attack Scale State",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.attack_scale",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runAttackScaleModifierPrepass", Amount = 0x03 }
                }
            },
            new EffectDefinition
            {
                Id = "demo.card9_intermediate",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "setCard9AttackScaleStateBits", Amount = 0x01 },
                    new EffectOperation { Op = "runCard9AttackScaleGate" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.card9_boost_ready",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "setCard9AttackScaleStateBits", Amount = 0x11 },
                    new EffectOperation { Op = "runCard9AttackScaleGate" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord(cardId: 0x11, cardAttack: 9);
    source.CurrentKi = 10;
    source.EffectiveBattlePower = 1000;
    var target = OpponentRecord(cardDefense: 2);
    target.CurrentHp = 300;
    target.MaxHp = 300;
    target.EffectiveBattlePower = 500;
    target.DefenseScale = 50;
    var state = BattleStateWith(source, target);

    var prepass = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0),
            new SequenceRandomSource(0x0D)),
        "demo.attack_scale");

    AssertEqual(0x02, state.BattleFlowFlags);
    AssertEqual(4, state.AttackScaleModifier);
    AssertEqual("battleFlowFlags", prepass.Events[1].Stat);
    AssertEqual("attackScaleModifier", prepass.Events[2].Stat);

    var intermediate = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.card9_intermediate");

    AssertEqual(0x81, state.Card9AttackScaleState);
    AssertEqual((byte)0xEE, source.CurrentEffectId);
    AssertEqual("card9AttackScaleState", intermediate.Events[1].Stat);
    AssertEqual("card9AttackScaleState", intermediate.Events[2].Stat);
    AssertEqual("currentEffectId", intermediate.Events[3].Stat);

    state.Card9AttackScaleState = 0;
    source.CurrentEffectId = 0;
    var boostReady = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.card9_boost_ready");

    AssertEqual(0x51, state.Card9AttackScaleState);
    AssertEqual((byte)0xEF, source.CurrentEffectId);
    AssertEqual("currentEffectId", boostReady.Events[3].Stat);

    var catalog = new ActionSelectionCatalog(new[]
    {
        new ActionOptionList(
            0x11,
            new[]
            {
                new ActionListEntry(selectorKey: 0x01, actionId: 0x12, kiCost: 4, metadata: 0x01, scale: 6)
            })
    });
    var turnRunner = new BattleTurnRunner(catalog, new SequenceRandomSource(0x00));
    var turnState = new BattleState
    {
        ActiveSide = BattleSide.Player,
        AttackScaleModifier = state.AttackScaleModifier,
        Card9AttackScaleState = state.Card9AttackScaleState
    };
    turnState.PlayerRecords.Add(source);
    turnState.OpponentRecords.Add(target);
    var turn = turnRunner.Run(turnState);

    AssertEqual(28, turn.Damage!.ResolvedAttackScale);
}

static void ContentEffectExecutorRunsSupportRecoveryMechanics()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.support_recovery",
            Name = "Demo Support Recovery",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.battle_heal",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation { Op = "runBattleHealPresentation" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.hp_stage",
                Kind = "healing",
                Operations =
                {
                    new EffectOperation { Op = "stageSupportHpRecoveryTarget", Target = "target" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.hp_apply",
                Kind = "healing",
                Operations =
                {
                    new EffectOperation { Op = "applySupportHpRecoveryStep", Target = "target" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.ki_stage",
                Kind = "resource",
                Operations =
                {
                    new EffectOperation { Op = "stageSupportKiRecoveryTarget", Target = "target" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.ki_apply",
                Kind = "resource",
                Operations =
                {
                    new EffectOperation { Op = "applySupportKiRecoveryStep", Target = "target" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.CurrentHp = 20;
    source.CurrentKi = 2;
    source.StatusCounter = 0x85;
    var target = OpponentRecord();
    target.CurrentHp = 95;
    target.MaxHp = 100;
    target.CurrentKi = 7;
    target.MaxKi = 15;
    target.StatusCounter = 0x82;
    var state = BattleStateWith(source, target);
    var context = new ContentEffectContext(
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    var heal = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.battle_heal");
    AssertEqual((byte)0x63, source.CurrentEffectId);
    AssertEqual(20, source.CurrentHp);
    AssertEqual(2, source.CurrentKi);
    AssertEqual((byte)0x85, source.StatusCounter);
    AssertEqual(95, target.CurrentHp);
    AssertEqual(7, target.CurrentKi);
    AssertEqual((byte)0x82, target.StatusCounter);
    AssertEqual(0x0B, state.GlobalCounters["original.global_counter.battle_heal_source_1401"]);
    AssertEqual(0x0C, state.GlobalCounters["original.global_counter.battle_heal_target_1441"]);
    AssertEqual("currentEffectId", heal.Events[1].Stat);

    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.hp_stage");
    AssertEqual(100, state.GlobalCounters["original.global_counter.support_hp_target_0740"]);

    var hpApply = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.hp_apply");
    AssertEqual(100, target.CurrentHp);
    AssertEqual((byte)0x82, target.StatusCounter);
    AssertEqual(ContentEffectEventKind.HpChanged, hpApply.Events[1].Kind);
    AssertEqual(5, hpApply.Events[1].Amount);

    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.ki_stage");
    AssertEqual(15, state.GlobalCounters["original.global_counter.support_ki_target_0742"]);

    var firstKiApply = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.ki_apply");
    AssertEqual(11, target.CurrentKi);
    AssertEqual(ContentEffectEventKind.KiChanged, firstKiApply.Events[1].Kind);
    AssertEqual(4, firstKiApply.Events[1].Amount);

    var secondKiApply = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.ki_apply");
    AssertEqual(15, target.CurrentKi);
    AssertEqual(4, secondKiApply.Events[1].Amount);
    AssertEqual(0, state.GlobalCounters["original.global_counter.support_substep_073d"]);
    AssertTrue(state.GlobalCounters["original.global_counter.support_state_073c"] >= 4);
}

static void ContentEffectExecutorRunsSupportItemScriptMechanics()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.support_items",
            Name = "Demo Support Items",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.roshi",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runRoshiSupportBoostSetup", Target = "self" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.bulma",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runBulmaSupportCompactSetup", Target = "self" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.mr_popo",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runMrPopoSupportCompactSetup", Target = "self" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.puar",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runPuarSupportFlag" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.kaio",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runKaioSupportSwapAndLoop", Target = "self", Amount = 1 }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord();
    source.SlotFlags = 0x80;
    source.BaseBattlePower = 0x123456;
    var target = OpponentRecord();
    var state = BattleStateWith(source, target);
    var actor = new BattleActorRef(BattleSide.Player, 0);
    var context = new ContentEffectContext(
        state,
        actor,
        new BattleActorRef(BattleSide.Opponent, 0));

    state.GlobalCounters["original.global_counter.active_effect_context_0d7c"] = 4;
    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.roshi");
    AssertEqual((byte)0xA4, source.SlotFlags);
    AssertEqual(0x3456, state.GlobalCounters["original.global_counter.support_roshi_target_0744"]);
    AssertEqual(0x12, state.GlobalCounters["original.global_counter.support_roshi_target_0746"]);
    AssertEqual(1, state.GlobalCounters["original.global_counter.support_state_073c"]);

    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.roshi");
    AssertEqual(4, state.GlobalCounters["original.global_counter.support_state_073c"]);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.support_presentation_073b_40"));

    var roshiSpecialSource = PlayerRecord();
    roshiSpecialSource.SlotFlags = 0x80;
    roshiSpecialSource.BaseBattlePower = 0x222222;
    var roshiSpecialState = BattleStateWith(roshiSpecialSource, OpponentRecord());
    roshiSpecialState.GlobalCounters["original.global_counter.active_effect_context_0d7c"] = ActiveEffectContext.RoshiSpecialContextId;
    ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            roshiSpecialState,
            actor,
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.roshi");
    AssertEqual((byte)0xA0, roshiSpecialSource.SlotFlags);
    AssertEqual(0x2222, roshiSpecialState.GlobalCounters["original.global_counter.support_roshi_target_0744"]);
    AssertEqual(0x22, roshiSpecialState.GlobalCounters["original.global_counter.support_roshi_target_0746"]);

    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.bulma");
    AssertEqual(8, state.GlobalCounters["original.global_counter.support_compact_player_0_0143"]);
    AssertEqual(8, state.GlobalCounters["original.global_counter.support_compact_player_0_0144"]);
    AssertEqual(5, state.GlobalCounters["original.global_counter.support_compact_player_0_0145"]);

    state.GlobalCounters["original.global_counter.support_branch_0061"] = 1;
    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.mr_popo");
    AssertEqual(5, state.GlobalCounters["original.global_counter.support_state_073c"]);

    state.GlobalCounters["original.global_counter.direct_page_47"] = -1;
    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.puar");
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.support_0c35_bit3"));
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.support_presentation_073b_40"));

    state.GlobalCounters["original.global_counter.support_compact_player_0_0143"] = 2;
    state.GlobalCounters["original.global_counter.support_compact_player_0_0144"] = 9;
    ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.kaio");
    AssertEqual(9, state.GlobalCounters["original.global_counter.support_compact_player_0_0143"]);
    AssertEqual(2, state.GlobalCounters["original.global_counter.support_compact_player_0_0144"]);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.support_0c35_bit5"));
    AssertEqual(1, state.GlobalCounters["original.global_counter.support_loop_0d62"]);
}

static void ContentEffectExecutorRunsSpiritBombChargeMechanics()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.spirit_bomb",
            Name = "Demo Spirit Bomb",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.charge_gate",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runSpiritBombChargeGate" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.charge_progress",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runSpiritBombChargeProgress" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.charge_clear",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "clearSpiritBombChargeState" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var state = BattleStateWith(PlayerRecord(), OpponentRecord());
    var context = new ContentEffectContext(
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    var progress = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.charge_progress");
    AssertEqual(3, state.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(1, state.GlobalCounters["original.global_counter.spirit_bomb_0c37"]);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, progress.Events[1].Kind);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, progress.Events[2].Kind);

    var gateProgress = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.charge_gate");
    AssertEqual(3, state.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(2, state.GlobalCounters["original.global_counter.spirit_bomb_0c37"]);
    AssertEqual(3, gateProgress.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, gateProgress.Events[0].Kind);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, gateProgress.Events[1].Kind);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, gateProgress.Events[2].Kind);

    state.GlobalCounters["original.global_counter.spirit_bomb_0c37"] = 0x40;
    var gateClear = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.charge_gate");
    AssertTrue(!state.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
    AssertEqual(2, gateClear.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, gateClear.Events[1].Kind);
    AssertEqual(0x40L, gateClear.Events[1].PreviousValue);
    AssertEqual(0L, gateClear.Events[1].CurrentValue);

    state.GlobalCounters["original.global_counter.spirit_bomb_0c37"] = 0x85;
    var clear = ContentEffectExecutor.ExecuteEffect(runtime, context, "demo.charge_clear");
    AssertTrue(!state.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
    AssertEqual(2, clear.Events.Count);
    AssertEqual(0x85L, clear.Events[1].PreviousValue);
    AssertEqual(0L, clear.Events[1].CurrentValue);
}

static void ContentEffectExecutorRunsBodySwitchPrepassAndExecutor()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.body_switch",
            Name = "Demo Body Switch",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.body_switch_prepass",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "runBodySwitchPrepass",
                        FlagId = "original.event_token.18",
                        Amount = 1,
                        BonusAmount = 2
                    }
                }
            },
            new EffectDefinition
            {
                Id = "demo.body_switch_executor",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "runBodySwitchExecutor",
                        Target = "target",
                        Amount = 1,
                        BonusAmount = 2
                    }
                }
            },
            new EffectDefinition
            {
                Id = "demo.body_switch_stage",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "stageBodySwitchSwap",
                        Target = "target"
                    }
                }
            },
            new EffectDefinition
            {
                Id = "demo.body_switch_restore",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "restoreBodySwitchStagedRecords"
                    }
                }
            },
            new EffectDefinition
            {
                Id = "demo.body_switch_copy_back",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "runBodySwitchCopyBack"
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var normalSource = PlayerRecord(cardId: 0x10);
    normalSource.CurrentHp = 80;
    normalSource.FavoriteCardStyle = 3;
    normalSource.Control = 0;
    var normalTarget = OpponentRecord();
    normalTarget.CardId = 0x22;
    normalTarget.CurrentHp = 100;
    normalTarget.FavoriteCardStyle = 5;
    var normalState = BattleStateWith(normalSource, normalTarget);
    normalState.GlobalCounters["original.global_counter.spirit_bomb_0c37"] = 1;
    normalSource.Flags.Add("original.flag.kaioken_active");
    var normalContext = new ContentEffectContext(
        normalState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    var normalPrepass = ContentEffectExecutor.ExecuteEffect(runtime, normalContext, "demo.body_switch_prepass");
    AssertEqual(1, normalState.BodySwitchState);
    AssertEqual(ContentEffectEventKind.StatChanged, normalPrepass.Events[1].Kind);
    AssertEqual("bodySwitchState", normalPrepass.Events[1].Stat);
    AssertEqual(1L, normalPrepass.Events[1].CurrentValue);

    ContentEffectExecutor.ExecuteEffect(runtime, normalContext, "demo.body_switch_executor");
    AssertEqual(2, normalState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(100, normalTarget.CurrentHp);

    ContentEffectExecutor.ExecuteEffect(runtime, normalContext, "demo.body_switch_stage");
    AssertEqual(2, normalState.BodySwitchState);
    AssertEqual(BattleSide.Player, normalState.BodySwitchSourceSide!.Value);
    AssertEqual(0, normalState.BodySwitchSourceIndex);
    AssertEqual(BattleSide.Opponent, normalState.BodySwitchTargetSide!.Value);
    AssertEqual(0, normalState.BodySwitchTargetIndex);
    AssertTrue(normalState.BodySwitchSourceSnapshot is not null);
    AssertTrue(normalState.BodySwitchTargetSnapshot is not null);
    AssertEqual((byte)0x31, normalSource.CardId);
    AssertEqual((byte)0x04, normalSource.FavoriteCardStyle);
    AssertEqual(10, normalSource.CurrentHp);
    AssertEqual((byte)0x70, normalSource.Control);
    AssertEqual((byte)0x10, normalTarget.CardId);
    AssertEqual((byte)0x03, normalTarget.FavoriteCardStyle);
    AssertEqual(80, normalTarget.CurrentHp);
    AssertTrue(!normalState.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
    AssertTrue(!normalSource.Flags.Contains("original.flag.kaioken_active"));

    ContentEffectExecutor.ExecuteEffect(runtime, normalContext, "demo.body_switch_restore");
    AssertEqual(0, normalState.BodySwitchState);
    AssertTrue(normalState.BodySwitchSourceSnapshot is null);
    AssertTrue(normalState.BodySwitchTargetSnapshot is null);
    AssertEqual((byte)0x10, normalSource.CardId);
    AssertEqual((byte)0x03, normalSource.FavoriteCardStyle);
    AssertEqual(80, normalSource.CurrentHp);
    AssertEqual((byte)0x31, normalTarget.CardId);
    AssertEqual((byte)0x04, normalTarget.FavoriteCardStyle);
    AssertEqual(10, normalTarget.CurrentHp);

    var copyBackSource = PlayerRecord(cardId: 0x14);
    copyBackSource.Level = 8;
    copyBackSource.CurrentHp = 75;
    copyBackSource.CurrentKi = 20;
    copyBackSource.MaxKi = 30;
    copyBackSource.BaseBattlePower = 120_000;
    copyBackSource.EffectiveBattlePower = 120_000;
    copyBackSource.MaxHp = 110;
    copyBackSource.FavoriteCardStyle = 2;
    var copyBackTarget = OpponentRecord(cardId: 0x26);
    copyBackTarget.Level = 12;
    copyBackTarget.CurrentHp = 140;
    copyBackTarget.CurrentKi = 35;
    copyBackTarget.MaxKi = 45;
    copyBackTarget.BaseBattlePower = 450_000;
    copyBackTarget.EffectiveBattlePower = 450_000;
    copyBackTarget.MaxHp = 160;
    copyBackTarget.FavoriteCardStyle = 9;
    var copyBackState = BattleStateWith(copyBackSource, copyBackTarget);
    var copyBackContext = new ContentEffectContext(
        copyBackState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    ContentEffectExecutor.ExecuteEffect(runtime, copyBackContext, "demo.body_switch_prepass");
    ContentEffectExecutor.ExecuteEffect(runtime, copyBackContext, "demo.body_switch_executor");
    ContentEffectExecutor.ExecuteEffect(runtime, copyBackContext, "demo.body_switch_stage");
    AssertEqual(2, copyBackState.BodySwitchState);
    copyBackSource.CurrentHp = 0;
    var copyBack = ContentEffectExecutor.ExecuteEffect(runtime, copyBackContext, "demo.body_switch_copy_back");
    AssertEqual(0, copyBackState.BodySwitchState);
    AssertTrue(copyBackState.BodySwitchSourceSnapshot is null);
    AssertTrue(copyBackState.BodySwitchTargetSnapshot is null);
    AssertEqual((byte)0x14, copyBackSource.CardId);
    AssertEqual((byte)0x02, copyBackSource.FavoriteCardStyle);
    AssertEqual(0, copyBackSource.CurrentHp);
    AssertEqual(20, copyBackSource.CurrentKi);
    AssertEqual(30, copyBackSource.MaxKi);
    AssertEqual(120_000L, copyBackSource.BaseBattlePower);
    AssertEqual(120_000L, copyBackSource.EffectiveBattlePower);
    AssertEqual(110, copyBackSource.MaxHp);
    AssertEqual((byte)0x26, copyBackTarget.CardId);
    AssertEqual((byte)0x09, copyBackTarget.FavoriteCardStyle);
    AssertEqual(ContentEffectEventKind.StatChanged, copyBack.Events[1].Kind);
    AssertEqual("bodySwitchState", copyBack.Events[1].Stat);
    AssertEqual(0L, copyBack.Events[1].CurrentValue);

    var ginyuCopyBackSource = PlayerRecord(cardId: 0x16);
    ginyuCopyBackSource.CurrentHp = 88;
    ginyuCopyBackSource.FavoriteCardStyle = 4;
    var ginyuCopyBackTarget = OpponentRecord(cardId: 0x28);
    ginyuCopyBackTarget.CurrentHp = 150;
    ginyuCopyBackTarget.CurrentKi = 40;
    ginyuCopyBackTarget.MaxKi = 50;
    ginyuCopyBackTarget.BaseBattlePower = 800_000;
    ginyuCopyBackTarget.EffectiveBattlePower = 800_000;
    ginyuCopyBackTarget.MaxHp = 170;
    ginyuCopyBackTarget.FavoriteCardStyle = 10;
    var ginyuCopyBackState = BattleStateWith(ginyuCopyBackSource, ginyuCopyBackTarget);
    ginyuCopyBackState.ScenarioId = PostDamageController.CaptainGinyuScenarioId;
    var ginyuCopyBackContext = new ContentEffectContext(
        ginyuCopyBackState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    ContentEffectExecutor.ExecuteEffect(runtime, ginyuCopyBackContext, "demo.body_switch_prepass");
    ContentEffectExecutor.ExecuteEffect(runtime, ginyuCopyBackContext, "demo.body_switch_executor");
    ContentEffectExecutor.ExecuteEffect(runtime, ginyuCopyBackContext, "demo.body_switch_stage");
    ginyuCopyBackSource.CurrentHp = 0;
    ginyuCopyBackTarget.CardId = 0x62;
    ginyuCopyBackTarget.FavoriteCardStyle = 6;
    ginyuCopyBackTarget.CurrentKi = 21;
    ginyuCopyBackTarget.MaxKi = 55;
    ginyuCopyBackTarget.BaseBattlePower = 600_000;
    ginyuCopyBackTarget.EffectiveBattlePower = 600_000;
    ginyuCopyBackTarget.MaxHp = 180;
    var ginyuCopyBack = ContentEffectExecutor.ExecuteEffect(runtime, ginyuCopyBackContext, "demo.body_switch_copy_back");
    AssertEqual(2, ginyuCopyBackState.BodySwitchState);
    AssertTrue(ginyuCopyBackState.BodySwitchSourceSnapshot is not null);
    AssertTrue(ginyuCopyBackState.BodySwitchTargetSnapshot is not null);
    AssertEqual((byte)0x62, ginyuCopyBackSource.CardId);
    AssertEqual((byte)0x06, ginyuCopyBackSource.FavoriteCardStyle);
    AssertEqual(0, ginyuCopyBackSource.CurrentHp);
    AssertEqual(21, ginyuCopyBackSource.CurrentKi);
    AssertEqual(55, ginyuCopyBackSource.MaxKi);
    AssertEqual(600_000L, ginyuCopyBackSource.BaseBattlePower);
    AssertEqual(600_000L, ginyuCopyBackSource.EffectiveBattlePower);
    AssertEqual(180, ginyuCopyBackSource.MaxHp);
    AssertEqual((byte)0x28, ginyuCopyBackTarget.CardId);
    AssertEqual((byte)0x0A, ginyuCopyBackTarget.FavoriteCardStyle);
    AssertEqual(ContentEffectEventKind.StatChanged, ginyuCopyBack.Events[1].Kind);
    AssertEqual(2L, ginyuCopyBack.Events[1].CurrentValue);

    var prepassRestoreSource = PlayerRecord(cardId: 0x18);
    prepassRestoreSource.CurrentHp = 60;
    prepassRestoreSource.FavoriteCardStyle = 8;
    var prepassRestoreTarget = OpponentRecord(cardId: 0x29);
    prepassRestoreTarget.CurrentHp = 95;
    prepassRestoreTarget.FavoriteCardStyle = 9;
    var prepassRestoreState = BattleStateWith(prepassRestoreSource, prepassRestoreTarget);
    var prepassRestoreContext = new ContentEffectContext(
        prepassRestoreState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    ContentEffectExecutor.ExecuteEffect(runtime, prepassRestoreContext, "demo.body_switch_prepass");
    ContentEffectExecutor.ExecuteEffect(runtime, prepassRestoreContext, "demo.body_switch_executor");
    ContentEffectExecutor.ExecuteEffect(runtime, prepassRestoreContext, "demo.body_switch_stage");
    AssertEqual(2, prepassRestoreState.BodySwitchState);
    AssertEqual((byte)0x31, prepassRestoreSource.CardId);
    AssertEqual((byte)0x18, prepassRestoreTarget.CardId);

    prepassRestoreSource.CardId = 0x66;
    prepassRestoreSource.CurrentHp = 1;
    prepassRestoreTarget.CardId = 0x77;
    prepassRestoreTarget.CurrentHp = 2;
    ContentEffectExecutor.ExecuteEffect(runtime, prepassRestoreContext, "demo.body_switch_prepass");
    AssertEqual(1, prepassRestoreState.BodySwitchState);
    AssertTrue(prepassRestoreState.BodySwitchSourceSnapshot is null);
    AssertTrue(prepassRestoreState.BodySwitchTargetSnapshot is null);
    AssertEqual((byte)0x77, prepassRestoreSource.CardId);
    AssertEqual(2, prepassRestoreSource.CurrentHp);
    AssertEqual((byte)0x66, prepassRestoreTarget.CardId);
    AssertEqual(1, prepassRestoreTarget.CurrentHp);

    var removalTarget = OpponentRecord();
    removalTarget.CurrentHp = 33;
    removalTarget.SlotFlags = 0x40;
    var removalState = BattleStateWith(PlayerRecord(), removalTarget);
    removalState.EventTokens.Add("original.event_token.18");
    var removalContext = new ContentEffectContext(
        removalState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0));

    ContentEffectExecutor.ExecuteEffect(runtime, removalContext, "demo.body_switch_prepass");
    AssertEqual(0x80, removalState.BodySwitchState);
    AssertTrue(!removalState.EventTokens.Contains("original.event_token.18"));
    AssertEqual(0, removalState.GlobalCounters["original.global_counter.hit_count_14cc"]);

    ContentEffectExecutor.ExecuteEffect(runtime, removalContext, "demo.body_switch_executor");
    AssertEqual(0, removalTarget.CurrentHp);
    AssertEqual(0, removalTarget.SlotFlags);
    AssertEqual(PostDamageController.KoEffectId, removalTarget.CurrentEffectId);
    AssertEqual(4, removalState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    var removalStage = ContentEffectExecutor.ExecuteEffect(runtime, removalContext, "demo.body_switch_stage");
    AssertEqual(0x80, removalState.BodySwitchState);
    AssertEqual(ContentEffectEventKind.OperationSkipped, removalStage.Events[1].Kind);

    var ginyuState = BattleStateWith(PlayerRecord(), OpponentRecord());
    ginyuState.ScenarioId = PostDamageController.CaptainGinyuScenarioId;
    ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            ginyuState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.body_switch_prepass");

    AssertEqual(1, ginyuState.BodySwitchState);
    AssertEqual(3, ginyuState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(3, ginyuState.GlobalCounters["original.global_counter.result_rank_14cd"]);
}

static void ContentEffectExecutorRunsDefeatedPartyScenarioTransition()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.defeated_party_transition",
            Name = "Demo Defeated Party Transition",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.transition",
                Kind = "custom",
                Operations =
                {
                    new EffectOperation { Op = "runDefeatedPartyScenarioTransition", Target = "self" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var source = PlayerRecord(cardId: 0x00, level: 0x2F);
    source.CurrentEffectId = 0x22;
    source.FavoriteCardStyle = 0x05;
    source.Flags.Add("original.flag.kaioken_active");
    var target = OpponentRecord();
    var state = BattleStateWith(source, target);
    state.ScenarioId = DefeatedPartyScenarioTransition.Scenario56;
    state.DefeatedPartyBits = 0x08;
    state.SelectorState.KaiokenState = 0x80;
    state.SelectorState.SpiritBombState = 0xC0;
    state.GlobalCounters["original.global_counter.spirit_bomb_0c37"] = 0x41;
    state.GlobalFlags.Add("original.global_flag.body_switch_support_01ee");

    var result = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.transition");

    AssertEqual((byte)0x68, source.CurrentEffectId);
    AssertEqual((byte)0, state.SelectorState.KaiokenState);
    AssertEqual((byte)0, state.SelectorState.SpiritBombState);
    AssertTrue(!source.Flags.Contains("original.flag.kaioken_active"));
    AssertTrue(!state.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
    AssertTrue(!state.GlobalFlags.Contains("original.global_flag.body_switch_support_01ee"));
    AssertEqual(0x1A, state.GlobalCounters["original.global_counter.battle_controller_phase_ab"]);
    AssertEqual(0, state.GlobalCounters["original.global_counter.battle_controller_subphase_ac"]);
    AssertEqual(ContentEffectEventKind.EffectTriggered, result.Events[0].Kind);
    AssertEqual(ContentEffectEventKind.StatChanged, result.Events[1].Kind);
    AssertEqual("currentEffectId", result.Events[1].Stat);
    AssertEqual(0x22L, result.Events[1].PreviousValue);
    AssertEqual(0x68L, result.Events[1].CurrentValue);

    var skippedSource = PlayerRecord(cardId: 0x00, level: 0x2F);
    var skippedState = BattleStateWith(skippedSource, OpponentRecord());
    skippedState.ScenarioId = 0x55;
    skippedState.DefeatedPartyBits = 0x08;
    var skipped = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            skippedState,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.transition");

    AssertEqual((byte)0, skippedSource.CurrentEffectId);
    AssertEqual(ContentEffectEventKind.OperationSkipped, skipped.Events[1].Kind);
    AssertEqual("defeatedPartyScenarioTransition", skipped.Events[1].Stat);
}

static void ContentEffectExecutorSetsAndClearsGlobalFlag()
{
    // Encounter-scoped flag bytes ($1527/$1528) live on BattleState.GlobalFlags rather than on
    // any single record. setGlobalFlag / clearGlobalFlag should toggle them and emit the
    // corresponding GlobalFlagSet / GlobalFlagCleared events.
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.global_flag",
            Name = "Demo Global Flag",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.set_global",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation { Op = "setGlobalFlag", FlagId = "demo.global.kienzan" }
                }
            },
            new EffectDefinition
            {
                Id = "demo.clear_global",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation { Op = "clearGlobalFlag", FlagId = "demo.global.kienzan" }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var state = new BattleState();
    state.PlayerRecords.Add(PlayerRecord());
    state.OpponentRecords.Add(OpponentRecord());

    var setResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.set_global");

    AssertTrue(state.GlobalFlags.Contains("demo.global.kienzan"));
    AssertEqual(2, setResult.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalFlagSet, setResult.Events[1].Kind);
    AssertEqual("demo.global.kienzan", setResult.Events[1].FlagId);

    var clearResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.clear_global");

    AssertTrue(!state.GlobalFlags.Contains("demo.global.kienzan"));
    AssertEqual(2, clearResult.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalFlagCleared, clearResult.Events[1].Kind);
    AssertEqual("demo.global.kienzan", clearResult.Events[1].FlagId);
}

static void ContentEffectExecutorSetsGlobalFlagIfActiveCardEquals()
{
    // Effect $5E equivalent: set the same encounter flag only when active card byte +$01 is $21.
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.kienzan_5e",
            Name = "Demo Kienzan Conditional Flag",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.set_kienzan_if_21",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation
                    {
                        Op = "setGlobalFlagIfActiveCardEquals",
                        FlagId = "demo.global.kienzan_1527",
                        CardId = 0x21,
                        Target = "self"
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var matchingSource = PlayerRecord(cardId: 0x21);
    var nonMatchingSource = PlayerRecord(cardId: 0x22);
    var state = new BattleState();
    state.PlayerRecords.Add(matchingSource);
    state.PlayerRecords.Add(nonMatchingSource);
    state.OpponentRecords.Add(OpponentRecord());

    var matchResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.set_kienzan_if_21");

    AssertTrue(state.GlobalFlags.Contains("demo.global.kienzan_1527"));
    AssertEqual(2, matchResult.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalFlagSet, matchResult.Events[1].Kind);

    state.GlobalFlags.Clear();
    var skipResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 1),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.set_kienzan_if_21");

    AssertTrue(!state.GlobalFlags.Contains("demo.global.kienzan_1527"));
    AssertEqual(2, skipResult.Events.Count);
    AssertEqual(ContentEffectEventKind.OperationSkipped, skipResult.Events[1].Kind);
}

static void ContentEffectExecutorSetsGlobalCounterIfActiveCardEquals()
{
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.global_counter_gate",
            Name = "Demo Global Counter Gate",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.set_phase",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation { Op = "setGlobalCounter", FlagId = "demo.counter.phase", Amount = 4 },
                    new EffectOperation
                    {
                        Op = "setGlobalCounterIfActiveCardEquals",
                        Target = "self",
                        FlagId = "demo.counter.result",
                        CardId = 0x37,
                        Amount = 0x3E
                    }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var matchingSource = PlayerRecord(cardId: 0x37);
    var nonMatchingSource = PlayerRecord(cardId: 0x36);
    var state = new BattleState();
    state.PlayerRecords.Add(matchingSource);
    state.PlayerRecords.Add(nonMatchingSource);
    state.OpponentRecords.Add(OpponentRecord());

    var matchResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.set_phase");

    AssertEqual(4, state.GlobalCounters["demo.counter.phase"]);
    AssertEqual(0x3E, state.GlobalCounters["demo.counter.result"]);
    AssertEqual(3, matchResult.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, matchResult.Events[1].Kind);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, matchResult.Events[2].Kind);
    AssertEqual(0L, matchResult.Events[2].PreviousValue);
    AssertEqual(0x3EL, matchResult.Events[2].CurrentValue);

    state.GlobalCounters.Clear();
    var skipResult = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 1),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.set_phase");

    AssertEqual(4, state.GlobalCounters["demo.counter.phase"]);
    AssertTrue(!state.GlobalCounters.ContainsKey("demo.counter.result"));
    AssertEqual(3, skipResult.Events.Count);
    AssertEqual(ContentEffectEventKind.OperationSkipped, skipResult.Events[2].Kind);
}

static void ContentEffectExecutorIncrementsGlobalCounter()
{
    // Models the original ROM presentation counter byte $14E8 incremented by effect $5B.
    var pack = new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.global_counter",
            Name = "Demo Global Counter",
            License = "CC0-1.0"
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.bump",
                Kind = "presentation",
                Operations =
                {
                    new EffectOperation { Op = "incrementGlobalCounter", FlagId = "demo.counter.presentation", Amount = 1 }
                }
            }
        }
    };

    var runtime = ContentPackRuntimeBuilder.Build(pack);
    var state = new BattleState();
    state.PlayerRecords.Add(PlayerRecord());
    state.OpponentRecords.Add(OpponentRecord());

    var first = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bump");

    AssertEqual(1, state.GlobalCounters["demo.counter.presentation"]);
    AssertEqual(2, first.Events.Count);
    AssertEqual(ContentEffectEventKind.GlobalCounterIncremented, first.Events[1].Kind);
    AssertEqual(0L, first.Events[1].PreviousValue);
    AssertEqual(1L, first.Events[1].CurrentValue);
    AssertEqual(1L, first.Events[1].Amount);

    var second = ContentEffectExecutor.ExecuteEffect(
        runtime,
        new ContentEffectContext(
            state,
            new BattleActorRef(BattleSide.Player, 0),
            new BattleActorRef(BattleSide.Opponent, 0)),
        "demo.bump");

    AssertEqual(2, state.GlobalCounters["demo.counter.presentation"]);
    AssertEqual(1L, second.Events[1].PreviousValue);
    AssertEqual(2L, second.Events[1].CurrentValue);
}

static void ContentActionExecutorSelectsAndExecutesPackAction()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var source = PlayerRecord(cardId: runtime.GetCardId("example.card.power_1"));
    source.CurrentKi = 4;
    source.MaxKi = 10;
    var target = OpponentRecord();
    target.CurrentHp = 80;
    target.MaxHp = 80;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentActionExecutor.SelectAndExecute(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0));

    AssertTrue(result.ExecutedAction);
    AssertEqual(runtime.GetActionId("example.energy_beam"), result.ActionSelection.ActionId);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), result.Target!.Value);
    AssertEqual(5, result.EffectResult!.Events.Count);
    AssertEqual(68, target.CurrentHp);
}

static void ContentActionExecutorListsManualChoices()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var source = PlayerRecord(cardId: runtime.GetCardId("example.card.power_1"));
    source.CurrentKi = 3;
    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(OpponentRecord());

    var choices = ContentActionExecutor.GetActionChoices(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0));

    AssertEqual(1, choices.Count);
    AssertEqual("example.energy_beam", choices[0].ActionRef);
    AssertEqual("energy", choices[0].Type);
    AssertEqual("opponent", choices[0].Target);
    AssertEqual(4, choices[0].KiCost);
    AssertFalse(choices[0].IsAffordable);
    AssertEqual((byte)1, choices[0].RuntimeActionId);
}

static void ContentActionExecutorListsManualTargets()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var actor = new BattleActorRef(BattleSide.Player, 0);
    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "example.hero" },
        new[] { "example.enemy", "example.enemy" });

    var targets = session.GetTargetChoices(actor, "example.energy_beam");
    AssertEqual(2, targets.Count);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), targets[0].Actor);
    AssertTrue(targets[0].IsDefault);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 1), targets[1].Actor);
    AssertFalse(targets[1].IsDefault);

    var result = session.SubmitActionChoice(
        actor,
        "example.energy_beam",
        new BattleActorRef(BattleSide.Opponent, 1));
    AssertTrue(result.ExecutedAction);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 1), result.Target!.Value);

    var snapshot = session.CreateSnapshot();
    AssertEqual(80, snapshot.Opponents[0].CurrentHp);
    AssertEqual(68, snapshot.Opponents[1].CurrentHp);

    var invalidSession = ContentBattleSession.FromPack(
        pack,
        new[] { "example.hero" },
        new[] { "example.enemy", "example.enemy" });
    var invalid = AssertThrows<InvalidOperationException>(() =>
        invalidSession.SubmitActionChoice(
            actor,
            "example.energy_beam",
            new BattleActorRef(BattleSide.Player, 0)));
    AssertTrue(invalid.Message.Contains("not a valid target", StringComparison.Ordinal));
}

static void ContentActionExecutorDefaultsSelfTarget()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "advanced-content-pack.json"));
    var actor = new BattleActorRef(BattleSide.Player, 0);
    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "authoring.hero" },
        new[] { "authoring.guardian" });

    var targets = session.GetTargetChoices(actor, "authoring.focus");
    AssertEqual(1, targets.Count);
    AssertEqual(actor, targets[0].Actor);
    AssertTrue(targets[0].IsDefault);

    var result = session.SubmitActionChoice(actor, "authoring.focus");
    AssertTrue(result.ExecutedAction);
    AssertEqual(actor, result.Target!.Value);

    var snapshot = session.CreateSnapshot();
    AssertEqual(17, snapshot.Players[0].Attack);
    AssertTrue(snapshot.Players[0].Statuses.ContainsKey("authoring.status.focused"));
}

static void ContentActionExecutorExecutesManualChoice()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");

    var actor = new BattleActorRef(BattleSide.Player, 0);
    var choices = session.GetActionChoices(actor);
    AssertTrue(choices.Any(choice => choice.ActionRef == "example.energy_beam" && choice.IsAffordable));

    var result = session.SubmitActionChoice(actor, "example.energy_beam");
    AssertTrue(result.ExecutedAction);
    AssertEqual(pack.Metadata.PackId, session.Pack.Metadata.PackId);
    AssertEqual("example.energy_beam", session.GetSelectedActionId(result));
    AssertEqual(session.Runtime.GetActionId("example.energy_beam"), result.ActionSelection.ActionId);
    AssertEqual(68, session.CreateSnapshot().Opponents[0].CurrentHp);

    var lowKiSession = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");
    lowKiSession.State.PlayerRecords[0].CurrentKi = 3;
    var ex = AssertThrows<InvalidOperationException>(() =>
        lowKiSession.SubmitActionChoice(actor, "example.energy_beam"));
    AssertTrue(ex.Message.Contains("costs 4 KI", StringComparison.Ordinal));
}

static void ContentActionExecutorSuppressesUnaffordableAction()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var runtime = ContentPackRuntimeBuilder.Build(pack);

    var source = PlayerRecord(cardId: runtime.GetCardId("example.card.power_1"));
    source.CurrentKi = 3;
    var target = OpponentRecord();
    target.CurrentHp = 80;
    target.MaxHp = 80;

    var state = new BattleState();
    state.PlayerRecords.Add(source);
    state.OpponentRecords.Add(target);

    var result = ContentActionExecutor.SelectAndExecute(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0));

    AssertFalse(result.ExecutedAction);
    AssertEqual((byte)0x00, result.ActionSelection.ActionId);
    AssertTrue(result.ActionSelection.UsedFallback);
    AssertEqual(80, target.CurrentHp);
}

static void OriginalRawActionFixturesExecuteAttackScaleMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var card9Source = PlayerRecord(cardAttack: 9);
    var card9State = BattleStateWith(card9Source, OpponentRecord());
    card9State.Card9AttackScaleState = 0x11;
    var energyBarrage = ExecuteOriginalRawAction(
        runtime,
        card9State,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x03,
        new SequenceRandomSource(0x09));

    AssertEqual("original.effect.22", energyBarrage.Events[0].EffectId);
    AssertEqual(0x02, card9State.BattleFlowFlags);
    AssertEqual(3, card9State.AttackScaleModifier);
    AssertEqual(0x51, card9State.Card9AttackScaleState);
    AssertEqual((byte)0xEF, card9Source.CurrentEffectId);

    var stagedState = BattleStateWith(PlayerRecord(cardAttack: 1), OpponentRecord());
    stagedState.GlobalCounters["original.global_counter.presentation_14e8"] = 2;
    ExecuteOriginalRawAction(
        runtime,
        stagedState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x07,
        new SequenceRandomSource(0x00));

    AssertEqual(4, stagedState.AttackScaleModifier);
    AssertEqual(0, stagedState.Card9AttackScaleState);

    var specialTarget = OpponentRecord();
    specialTarget.Flags.Add("original.flag.attack_scale_special_card");
    var specialState = BattleStateWith(PlayerRecord(cardAttack: 9), specialTarget);
    ExecuteOriginalRawAction(
        runtime,
        specialState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0F,
        new SequenceRandomSource(0x0F));

    AssertEqual(1, specialState.AttackScaleModifier);

    var taggedSpecialState = BattleStateWith(PlayerRecord(cardAttack: 9), OpponentRecord(cardId: 1));
    ExecuteOriginalRawAction(
        runtime,
        taggedSpecialState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0F,
        new SequenceRandomSource(0x0F));

    AssertEqual(1, taggedSpecialState.AttackScaleModifier);

    var quadState = BattleStateWith(PlayerRecord(cardAttack: 1), OpponentRecord());
    ExecuteOriginalRawAction(
        runtime,
        quadState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x37,
        new SequenceRandomSource(0x02));

    AssertEqual(1, quadState.AttackScaleModifier);
    AssertTrue(quadState.GlobalFlags.Contains("original.global_flag.kienzan_1528"));
}

static void OriginalRawActionFixturesExecuteSupportHealMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();
    var source = PlayerRecord();
    source.CurrentHp = 40;
    source.MaxHp = 100;
    source.CurrentKi = 3;
    source.MaxKi = 20;
    source.StatusCounter = 0x83;
    var target = OpponentRecord();
    target.CurrentHp = 30;
    target.MaxHp = 80;
    target.CurrentKi = 6;
    target.MaxKi = 18;
    target.StatusCounter = 0x82;
    var state = BattleStateWith(source, target);

    var heal = ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x44);

    AssertEqual("original.effect.63", heal.Events[0].EffectId);
    AssertEqual((byte)0x63, source.CurrentEffectId);
    AssertEqual(40, source.CurrentHp);
    AssertEqual(3, source.CurrentKi);
    AssertEqual((byte)0x83, source.StatusCounter);
    AssertEqual(30, target.CurrentHp);
    AssertEqual(6, target.CurrentKi);
    AssertEqual((byte)0x82, target.StatusCounter);
    AssertEqual(0x0B, state.GlobalCounters["original.global_counter.battle_heal_source_1401"]);
    AssertEqual(0x0C, state.GlobalCounters["original.global_counter.battle_heal_target_1441"]);
}

static void OriginalRawActionFixturesExecuteStatusDrainPowerAndCopyMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var statusSource = PlayerRecord();
    statusSource.EffectiveBattlePower = 50;
    var statusTarget = OpponentRecord();
    statusTarget.EffectiveBattlePower = 100;
    var statusState = BattleStateWith(statusSource, statusTarget);
    var solar = ExecuteOriginalRawAction(
        runtime,
        statusState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x04,
        new SequenceRandomSource(0x01));
    AssertEqual("original.effect.23", solar.Events[0].EffectId);
    AssertEqual((byte)0x00, statusTarget.StatusCounter);
    AssertEqual((byte)0x00, statusTarget.OriginalStatusGate);

    var paralysisTarget = OpponentRecord();
    paralysisTarget.EffectiveBattlePower = 100;
    var paralysisState = BattleStateWith(statusSource, paralysisTarget);
    ExecuteOriginalRawAction(
        runtime,
        paralysisState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x1A,
        new SequenceRandomSource(0x00));
    AssertEqual((byte)0x81, paralysisTarget.StatusCounter);
    AssertEqual((byte)0x02, paralysisTarget.OriginalStatusGate);

    var paralyzeBeamTarget = OpponentRecord();
    paralyzeBeamTarget.EffectiveBattlePower = 100;
    var paralyzeBeamState = BattleStateWith(statusSource, paralyzeBeamTarget);
    var paralyzeBeam = ExecuteOriginalRawAction(
        runtime,
        paralyzeBeamState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x1F,
        new SequenceRandomSource(0x00));
    AssertEqual("original.effect.3e", paralyzeBeam.Events[0].EffectId);
    AssertEqual((byte)0x81, paralyzeBeamTarget.StatusCounter);
    AssertEqual((byte)0x01, paralyzeBeamTarget.OriginalStatusGate);

    var freezeTarget = OpponentRecord();
    var freezeState = BattleStateWith(PlayerRecord(), freezeTarget);
    ExecuteOriginalRawAction(
        runtime,
        freezeState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x22,
        new SequenceRandomSource(0x00));
    AssertEqual((byte)0x82, freezeTarget.StatusCounter);
    AssertEqual((byte)0x04, freezeTarget.OriginalStatusGate);

    var psychoTarget = OpponentRecord();
    var psychoState = BattleStateWith(PlayerRecord(), psychoTarget);
    ExecuteOriginalRawAction(
        runtime,
        psychoState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x31,
        new SequenceRandomSource(0x01));
    AssertEqual((byte)0x82, psychoTarget.StatusCounter);
    AssertEqual((byte)0x08, psychoTarget.OriginalStatusGate);

    var debuffTarget = OpponentRecord();
    debuffTarget.DefenseScale = 12;
    var debuffState = BattleStateWith(PlayerRecord(), debuffTarget);
    var defenseDebuff = ExecuteOriginalRawAction(
        runtime,
        debuffState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0C);
    AssertEqual("original.effect.2b", defenseDebuff.Events[0].EffectId);
    AssertEqual(9, debuffTarget.DefenseScale);

    var drainSource = PlayerRecord();
    var drainTarget = OpponentRecord();
    drainTarget.CurrentKi = 64;
    drainTarget.MaxKi = 64;
    var drainState = BattleStateWith(drainSource, drainTarget);
    var drainKi = ExecuteOriginalRawAction(
        runtime,
        drainState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2D,
        new SequenceRandomSource(0x05));
    AssertEqual("original.effect.4c", drainKi.Events[0].EffectId);
    AssertEqual(60, drainTarget.CurrentKi);

    var hpSource = PlayerRecord();
    hpSource.CurrentHp = 95;
    hpSource.MaxHp = 100;
    var hpTarget = OpponentRecord();
    hpTarget.CurrentHp = 44;
    hpTarget.MaxHp = 44;
    var hpState = BattleStateWith(hpSource, hpTarget);
    ExecuteOriginalRawAction(
        runtime,
        hpState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2F);
    AssertEqual(106, hpSource.CurrentHp);
    AssertEqual(33, hpTarget.CurrentHp);

    var powerSource = PlayerRecord();
    var powerUntouched = OpponentRecord();
    powerUntouched.Defense = 9;
    var powerInactive = OpponentRecord();
    powerInactive.Defense = 40;
    powerInactive.SlotFlags = 0;
    var powerSelected = OpponentRecord();
    powerSelected.Defense = 244;
    var powerState = new BattleState();
    powerState.PlayerRecords.Add(powerSource);
    powerState.OpponentRecords.Add(powerUntouched);
    powerState.OpponentRecords.Add(powerInactive);
    powerState.OpponentRecords.Add(powerSelected);
    ExecuteOriginalRawAction(
        runtime,
        powerState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x25,
        new SequenceRandomSource(0x07, 0x01, 0x02));
    AssertEqual(9, powerUntouched.Defense);
    AssertEqual(40, powerInactive.Defense);
    AssertEqual(255, powerSelected.Defense);

    var controlPlayer = PlayerRecord(control: 0x83);
    var controlDefeated = PlayerRecord(control: 0x00);
    controlDefeated.CurrentHp = 0;
    controlDefeated.SlotFlags = 0;
    var controlOpponent = OpponentRecord(control: 0x8F);
    var controlState = new BattleState();
    controlState.PlayerRecords.Add(controlPlayer);
    controlState.PlayerRecords.Add(controlDefeated);
    controlState.OpponentRecords.Add(controlOpponent);
    var massControl = ExecuteOriginalRawAction(
        runtime,
        controlState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x21);
    AssertEqual("original.effect.40", massControl.Events[0].EffectId);
    AssertEqual(0xF3, controlPlayer.Control);
    AssertEqual(0x70, controlDefeated.Control);
    AssertEqual(0xFF, controlOpponent.Control);

    var boostSource = PlayerRecord(cardId: 0x10);
    boostSource.EffectiveBattlePower = 1000;
    var boostState = BattleStateWith(boostSource, OpponentRecord());
    ExecuteOriginalRawAction(
        runtime,
        boostState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2C);
    AssertEqual(1500L, boostSource.EffectiveBattlePower);
    AssertTrue(boostSource.Flags.Contains("original.flag.boost_4b_used"));

    var kaiokenSource = PlayerRecord(cardId: 0x05);
    var kaiokenState = BattleStateWith(kaiokenSource, OpponentRecord());
    ExecuteOriginalRawAction(
        runtime,
        kaiokenState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x33);
    AssertEqual((byte)0x3A, kaiokenSource.CardId);
    AssertTrue(kaiokenSource.Flags.Contains("original.flag.kaioken_active"));

    var copyWeak = PlayerRecord(cardId: 0x11);
    copyWeak.CurrentHp = 20;
    copyWeak.MaxHp = 100;
    copyWeak.EffectiveBattlePower = 1000;
    var copyBest = PlayerRecord(cardId: 0x22);
    copyBest.CurrentHp = 80;
    copyBest.MaxHp = 120;
    copyBest.EffectiveBattlePower = 4000;
    var copyExcluded = PlayerRecord(cardId: 0x54);
    copyExcluded.CurrentHp = 200;
    copyExcluded.MaxHp = 200;
    copyExcluded.EffectiveBattlePower = 9000;
    var copySource = OpponentRecord(cardId: 0x44);
    copySource.CurrentKi = 30;
    copySource.MaxKi = 30;
    copySource.EffectiveBattlePower = 600;
    var copyState = new BattleState();
    copyState.PlayerRecords.Add(copyWeak);
    copyState.PlayerRecords.Add(copyBest);
    copyState.PlayerRecords.Add(copyExcluded);
    copyState.OpponentRecords.Add(copySource);

    var copy = ExecuteOriginalRawAction(
        runtime,
        copyState,
        new BattleActorRef(BattleSide.Opponent, 0),
        new BattleActorRef(BattleSide.Player, 0),
        0x40);

    AssertEqual("original.effect.5f", copy.Events[0].EffectId);
    AssertEqual(0, copySource.CurrentKi);
    AssertTrue(copyState.GlobalFlags.Contains("original.global_flag.copy_1527"));
    AssertEqual((byte)0x22, copySource.CardId);
    AssertEqual((byte)0x22, copySource.QueuedCardId);
    AssertEqual(80, copySource.CurrentHp);
    AssertEqual(120, copySource.MaxHp);
    AssertEqual(3000L, copySource.EffectiveBattlePower);
    AssertTrue(copySource.Flags.Contains("original.flag.copy_transformed"));
}

static void OriginalRawActionFixturesExecuteDrainResourceEdgeMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var drainSource = PlayerRecord();
    drainSource.CurrentKi = 7;
    drainSource.MaxKi = 10;
    var drainTarget = OpponentRecord();
    drainTarget.CurrentKi = 64;
    drainTarget.MaxKi = 64;
    var drainState = BattleStateWith(drainSource, drainTarget);

    var firstHit = ExecuteOriginalRawAction(
        runtime,
        drainState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2D,
        new SequenceRandomSource(0x05));
    AssertEqual("original.effect.4c", firstHit.Events[0].EffectId);
    AssertEqual(60, drainTarget.CurrentKi);
    AssertEqual(7, drainSource.CurrentKi);
    AssertTrue(drainTarget.Flags.Contains("original.flag.drain_ki_followup"));
    AssertEqual(ContentEffectEventKind.KiChanged, firstHit.Events[1].Kind);
    AssertEqual(-4, firstHit.Events[1].Amount);
    AssertEqual(64L, firstHit.Events[1].PreviousValue);
    AssertEqual(60L, firstHit.Events[1].CurrentValue);

    var followUp = ExecuteOriginalRawAction(
        runtime,
        drainState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2D,
        new SequenceRandomSource(0x02));
    AssertEqual(48, drainTarget.CurrentKi);
    AssertEqual(ContentEffectEventKind.KiChanged, followUp.Events[1].Kind);
    AssertEqual(-12, followUp.Events[1].Amount);
    AssertEqual(60L, followUp.Events[1].PreviousValue);
    AssertEqual(48L, followUp.Events[1].CurrentValue);

    drainTarget.CurrentKi = 4;
    var miss = ExecuteOriginalRawAction(
        runtime,
        drainState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2D,
        new SequenceRandomSource(0x05));
    AssertEqual(4, drainTarget.CurrentKi);
    AssertTrue(drainTarget.Flags.Contains("original.flag.drain_ki_missed"));
    AssertEqual(ContentEffectEventKind.OperationSkipped, miss.Events[1].Kind);
    AssertEqual("ki", miss.Events[1].Stat);

    var hpSource = PlayerRecord();
    hpSource.CurrentHp = 99;
    hpSource.MaxHp = 100;
    var hpTarget = OpponentRecord();
    hpTarget.CurrentHp = 3;
    hpTarget.MaxHp = 44;
    var hpState = BattleStateWith(hpSource, hpTarget);
    var lowHpDrain = ExecuteOriginalRawAction(
        runtime,
        hpState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2F);
    AssertEqual("original.effect.4e", lowHpDrain.Events[0].EffectId);
    AssertEqual(99, hpSource.CurrentHp);
    AssertEqual(3, hpTarget.CurrentHp);
    AssertEqual(0, lowHpDrain.Events[1].Amount);
    AssertEqual(0, lowHpDrain.Events[2].Amount);
}

static void OriginalRawActionFixturesExecuteFollowUpStateMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();
    var source = PlayerRecord(cardId: 0x21);
    var state = BattleStateWith(source, OpponentRecord());

    var demonWaveStagedState = BattleStateWith(PlayerRecord(), OpponentRecord());
    demonWaveStagedState.GlobalCounters["original.global_counter.presentation_14e8"] = 2;
    var demonWaveStaged = ExecuteOriginalRawAction(
        runtime,
        demonWaveStagedState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x09);
    AssertEqual("original.effect.28", demonWaveStaged.Events[0].EffectId);
    AssertEqual(3, demonWaveStagedState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(3, demonWaveStagedState.GlobalCounters["original.global_counter.result_rank_14cd"]);
    AssertEqual(0xFFFF, demonWaveStagedState.GlobalCounters["original.global_counter.result_damage_low_14cf"]);

    var demonWaveUnstagedState = BattleStateWith(PlayerRecord(), OpponentRecord());
    demonWaveUnstagedState.GlobalCounters["original.global_counter.presentation_14e8"] = 1;
    var demonWaveUnstaged = ExecuteOriginalRawAction(
        runtime,
        demonWaveUnstagedState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x09);
    AssertEqual(ContentEffectEventKind.OperationSkipped, demonWaveUnstaged.Events[1].Kind);
    AssertTrue(!demonWaveUnstagedState.GlobalCounters.ContainsKey("original.global_counter.hit_count_14cc"));
    AssertTrue(!demonWaveUnstagedState.GlobalCounters.ContainsKey("original.global_counter.result_rank_14cd"));
    AssertTrue(!demonWaveUnstagedState.GlobalCounters.ContainsKey("original.global_counter.result_damage_low_14cf"));

    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x13);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1528"));

    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x17);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1527"));

    var sokidanFollowSource = PlayerRecord(cardId: 0x21, actionId: 0x17);
    sokidanFollowSource.ActionMetadata = 0x06;
    var sokidanFollowState = BattleStateWith(sokidanFollowSource, OpponentRecord(priorityValue: 0x02));
    ExecuteOriginalRawAction(
        runtime,
        sokidanFollowState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x17,
        new SequenceRandomSource(0x03));
    AssertEqual(1, sokidanFollowState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(0x3B, sokidanFollowState.GlobalCounters["original.global_counter.follow_up_setup_id"]);
    AssertEqual(2, sokidanFollowState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(0x57, sokidanFollowState.GlobalCounters["original.global_counter.follow_up_effect_id"]);
    AssertEqual((byte)0x57, sokidanFollowSource.CurrentEffectId);

    var sokidanMissSource = PlayerRecord(cardId: 0x21, actionId: 0x17);
    sokidanMissSource.ActionMetadata = 0x03;
    var sokidanMissState = BattleStateWith(sokidanMissSource, OpponentRecord(priorityValue: 0x02));
    var sokidanMiss = ExecuteOriginalRawAction(
        runtime,
        sokidanMissState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x17,
        new SequenceRandomSource(0x02));
    AssertTrue(sokidanMiss.Events.Any(evt => evt.Kind == ContentEffectEventKind.OperationSkipped && evt.Stat == "bit5FallbackChance"));
    AssertTrue(!sokidanMissState.GlobalCounters.ContainsKey("original.global_counter.follow_up_effect_id"));

    var fallbackEqualitySource = PlayerRecord(cardId: 0x21, actionId: 0x17);
    fallbackEqualitySource.ActionMetadata = 3;
    var fallbackEqualityState = BattleStateWith(fallbackEqualitySource, OpponentRecord(priorityValue: 2));
    ExecuteOriginalRawAction(runtime, fallbackEqualityState, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0),
        0x17, new SequenceRandomSource(1));
    AssertEqual(1, fallbackEqualityState.GlobalCounters["original.global_counter.hit_count_14cc"]);

    var fallbackWrapSource = PlayerRecord(cardId: 0x21, actionId: 0x17);
    fallbackWrapSource.ActionMetadata = 0;
    var fallbackWrapState = BattleStateWith(fallbackWrapSource, OpponentRecord(priorityValue: 1));
    ExecuteOriginalRawAction(runtime, fallbackWrapState, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0),
        0x17, new SequenceRandomSource(15));
    AssertEqual(1, fallbackWrapState.GlobalCounters["original.global_counter.hit_count_14cc"]);

    state.GlobalFlags.Clear();
    var sokidanLarge = ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x18);
    AssertEqual("original.effect.37", sokidanLarge.Events[0].EffectId);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1527"));

    var sokidanLargeFollowSource = PlayerRecord(cardId: 0x21, actionId: 0x18);
    sokidanLargeFollowSource.ActionMetadata = 0xFF;
    var sokidanLargeFollowState = BattleStateWith(sokidanLargeFollowSource, OpponentRecord(priorityValue: 0x0F));
    ExecuteOriginalRawAction(
        runtime,
        sokidanLargeFollowState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x18,
        new SequenceRandomSource(0x0F));
    AssertEqual(2, sokidanLargeFollowState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(0x5D, sokidanLargeFollowState.GlobalCounters["original.global_counter.follow_up_effect_id"]);
    AssertEqual((byte)0x5D, sokidanLargeFollowSource.CurrentEffectId);

    state.GlobalFlags.Clear();
    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x32);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1527"));
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1528"));

    var doubleKienzanSource = PlayerRecord(cardId: 0x21, actionId: 0x32);
    var doubleKienzanState = BattleStateWith(doubleKienzanSource, OpponentRecord());
    doubleKienzanState.BattleFlowFlags = 0x40;
    ExecuteOriginalRawAction(
        runtime,
        doubleKienzanState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x32);
    AssertEqual(1, doubleKienzanState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertTrue(!doubleKienzanState.GlobalCounters.ContainsKey("original.global_counter.follow_up_setup_id"));
    AssertEqual((byte)0, doubleKienzanSource.ActionId);
    AssertEqual(2, doubleKienzanState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(0x58, doubleKienzanState.GlobalCounters["original.global_counter.follow_up_effect_id"]);
    AssertEqual((byte)0x58, doubleKienzanSource.CurrentEffectId);
    AssertEqual(0x08, doubleKienzanState.BattleModeFlags);
    AssertEqual(0, doubleKienzanState.BattleFlowFlags);

    foreach (var rawAction in new byte[] { 0x13, 0x32 })
    {
        // Fixture card 1 explicitly carries the flagged-form tag.
        var flaggedState = BattleStateWith(PlayerRecord(cardId: 1, actionId: rawAction), OpponentRecord());
        var flagged = ExecuteOriginalRawAction(runtime, flaggedState, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0),
            rawAction, new SequenceRandomSource(0));
        AssertTrue(flagged.Events.Any(evt => evt.FlagId == "flaggedFormExcluded"));
        AssertTrue(!flaggedState.GlobalCounters.ContainsKey("original.global_counter.follow_up_effect_id"));
    }

    var kienzanSpecialSource = PlayerRecord(
        cardAttack: 4,
        priorityValue: 5,
        actionId: 0x13,
        cardId: 0,
        level: 10);
    var kienzanSpecialState = BattleStateWith(kienzanSpecialSource, OpponentRecord(level: 3));
    kienzanSpecialState.BattleFlowFlags = 0x40;
    ExecuteOriginalRawAction(
        runtime,
        kienzanSpecialState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x13,
        new SequenceRandomSource(0x07));
    AssertEqual(1, kienzanSpecialState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(2, kienzanSpecialState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(0x12, kienzanSpecialState.GlobalCounters["original.global_counter.follow_up_effect_id"]);
    AssertEqual((byte)0, kienzanSpecialSource.ActionId);
    AssertEqual((byte)0x12, kienzanSpecialSource.CurrentEffectId);
    AssertEqual(0x08, kienzanSpecialState.BattleModeFlags);
    AssertEqual(0, kienzanSpecialState.BattleFlowFlags);

    var kienzanNormalizeMissSource = PlayerRecord(
        cardAttack: 8,
        priorityValue: 0,
        actionId: 0x13,
        cardId: 0,
        level: 1);
    var kienzanNormalizeMissState = BattleStateWith(kienzanNormalizeMissSource, OpponentRecord(level: 5));
    var kienzanNormalizeMiss = ExecuteOriginalRawAction(
        runtime,
        kienzanNormalizeMissState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x13,
        new SequenceRandomSource(0x00));
    AssertTrue(kienzanNormalizeMiss.Events.Any(evt =>
        evt.Kind == ContentEffectEventKind.OperationSkipped &&
        evt.Stat == "specialCardChance" &&
        evt.Amount == -4));
    AssertTrue(!kienzanNormalizeMissState.GlobalCounters.ContainsKey("original.global_counter.follow_up_effect_id"));

    var quadKienzanSpecialSource = PlayerRecord(
        cardAttack: 4,
        priorityValue: 5,
        actionId: 0x37,
        cardId: 0,
        level: 10);
    var quadKienzanSpecialState = BattleStateWith(quadKienzanSpecialSource, OpponentRecord(level: 3));
    quadKienzanSpecialState.BattleFlowFlags = 0x40;
    ExecuteOriginalRawAction(
        runtime,
        quadKienzanSpecialState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x37,
        new SequenceRandomSource(0x00, 0x07));
    AssertEqual(1, quadKienzanSpecialState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(0x12, quadKienzanSpecialState.GlobalCounters["original.global_counter.follow_up_effect_id"]);
    AssertEqual((byte)0, quadKienzanSpecialSource.ActionId);
    AssertEqual((byte)0x12, quadKienzanSpecialSource.CurrentEffectId);
    AssertEqual(0x08, quadKienzanSpecialState.BattleModeFlags);
    AssertEqual(0x02, quadKienzanSpecialState.BattleFlowFlags);

    var stagedFollowState = BattleStateWith(PlayerRecord(cardId: 0x21), OpponentRecord());
    stagedFollowState.GlobalCounters["original.global_counter.presentation_14e8"] = 2;
    var stagedFollow = ExecuteOriginalRawAction(
        runtime,
        stagedFollowState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x32);
    AssertTrue(stagedFollow.Events.Any(evt => evt.Kind == ContentEffectEventKind.OperationSkipped && evt.FlagId == "original.global_counter.presentation_14e8"));
    AssertTrue(!stagedFollowState.GlobalCounters.ContainsKey("original.global_counter.follow_up_effect_id"));

    state.GlobalFlags.Clear();
    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3F);
    AssertTrue(state.GlobalFlags.Contains("original.global_flag.kienzan_1527"));

    state.GlobalFlags.Clear();
    source.CardId = 0x20;
    var gatedSkip = ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3F);
    AssertTrue(!state.GlobalFlags.Contains("original.global_flag.kienzan_1527"));
    AssertEqual(ContentEffectEventKind.OperationSkipped, gatedSkip.Events[1].Kind);

    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3C);
    AssertEqual(1, state.GlobalCounters["original.global_counter.presentation_14e8"]);
    AssertEqual(2, state.GlobalCounters["original.global_counter.battle_phase_b6"]);

    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x35);
    AssertEqual(3, state.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(1, state.GlobalCounters["original.global_counter.spirit_bomb_0c37"]);

    var lightGrenade = ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3A);
    AssertEqual("original.effect.59", lightGrenade.Events[0].EffectId);
    AssertEqual(3, state.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual(2, state.GlobalCounters["original.global_counter.spirit_bomb_0c37"]);

    ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x36);
    AssertTrue(!state.GlobalCounters.ContainsKey("original.global_counter.spirit_bomb_0c37"));
}

static void OriginalRawActionFixturesExecuteBodySwitchMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var pendingSource = PlayerRecord(cardId: 0x12);
    pendingSource.CurrentHp = 70;
    pendingSource.FavoriteCardStyle = 6;
    var pendingTarget = OpponentRecord();
    pendingTarget.CardId = 0x24;
    pendingTarget.CurrentHp = 90;
    pendingTarget.FavoriteCardStyle = 7;
    var pendingState = BattleStateWith(pendingSource, pendingTarget);
    var pending = ExecuteOriginalRawAction(
        runtime,
        pendingState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2E);

    AssertEqual("original.effect.4d", pending.Events[0].EffectId);
    AssertEqual(2, pendingState.BodySwitchState);
    AssertEqual(2, pendingState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertEqual((byte)0x31, pendingSource.CardId);
    AssertEqual((byte)0x04, pendingSource.FavoriteCardStyle);
    AssertEqual(10, pendingSource.CurrentHp);
    AssertEqual((byte)0x12, pendingTarget.CardId);
    AssertEqual((byte)0x06, pendingTarget.FavoriteCardStyle);
    AssertEqual(70, pendingTarget.CurrentHp);
    AssertTrue(pendingState.BodySwitchSourceSnapshot is not null);
    AssertTrue(pendingState.BodySwitchTargetSnapshot is not null);

    var removalTarget = OpponentRecord();
    removalTarget.CurrentHp = 44;
    removalTarget.SlotFlags = 0x40;
    var removalState = BattleStateWith(PlayerRecord(), removalTarget);
    removalState.EventTokens.Add("original.event_token.18");
    var removal = ExecuteOriginalRawAction(
        runtime,
        removalState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2E);

    AssertEqual("original.effect.4d", removal.Events[0].EffectId);
    AssertEqual(0x80, removalState.BodySwitchState);
    AssertTrue(!removalState.EventTokens.Contains("original.event_token.18"));
    AssertEqual(0, removalTarget.CurrentHp);
    AssertEqual(0, removalTarget.SlotFlags);
    AssertEqual(PostDamageController.KoEffectId, removalTarget.CurrentEffectId);
    AssertEqual(4, removalState.GlobalCounters["original.global_counter.battle_phase_b6"]);

    var ginyuState = BattleStateWith(PlayerRecord(), OpponentRecord());
    ginyuState.ScenarioId = PostDamageController.CaptainGinyuScenarioId;
    ExecuteOriginalRawAction(
        runtime,
        ginyuState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x2E);

    AssertEqual(2, ginyuState.BodySwitchState);
    AssertEqual(3, ginyuState.GlobalCounters["original.global_counter.hit_count_14cc"]);
    AssertEqual(3, ginyuState.GlobalCounters["original.global_counter.result_rank_14cd"]);
    AssertEqual(2, ginyuState.GlobalCounters["original.global_counter.battle_phase_b6"]);
}

static void OriginalRawActionFixturesExecuteSourceKoAndBpX10Mechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var selfDestructSource = PlayerRecord();
    selfDestructSource.CurrentHp = 55;
    var selfDestructTarget = OpponentRecord();
    selfDestructTarget.CurrentHp = 120;
    var selfDestructState = BattleStateWith(selfDestructSource, selfDestructTarget);
    var selfDestruct = ExecuteOriginalRawAction(
        runtime,
        selfDestructState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0D);

    AssertEqual("original.effect.2c", selfDestruct.Events[0].EffectId);
    AssertEqual(0, selfDestructSource.CurrentHp);
    AssertEqual((byte)0x80, selfDestructSource.SlotFlags);
    AssertEqual(PostDamageController.KoEffectId, selfDestructSource.CurrentEffectId);
    AssertEqual(0x29, selfDestructState.GlobalCounters["original.global_counter.self_destruct_visual_14e4"]);
    AssertEqual(0x14, selfDestructState.GlobalCounters["original.global_counter.battle_controller_phase_ab"]);
    AssertEqual(120, selfDestructTarget.CurrentHp);

    var ooazaruSource = PlayerRecord(cardId: 0x12);
    ooazaruSource.QueuedCardId = 0x37;
    ooazaruSource.BaseBattlePower = 2000;
    ooazaruSource.EffectiveBattlePower = 2000;
    var ooazaruState = BattleStateWith(ooazaruSource, OpponentRecord());
    var ooazaru = ExecuteOriginalRawAction(
        runtime,
        ooazaruState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x1E);

    AssertEqual("original.effect.3d", ooazaru.Events[0].EffectId);
    AssertEqual((byte)0x37, ooazaruSource.CardId);
    AssertEqual(20000L, ooazaruSource.BaseBattlePower);
    AssertEqual(20000L, ooazaruSource.EffectiveBattlePower);

    var zeroBpSource = PlayerRecord(cardId: 0x13);
    zeroBpSource.QueuedCardId = 0x38;
    zeroBpSource.BaseBattlePower = 0;
    zeroBpSource.EffectiveBattlePower = 0;
    var zeroBpState = BattleStateWith(zeroBpSource, OpponentRecord());
    var zeroBpTransform = ExecuteOriginalRawAction(
        runtime,
        zeroBpState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x1E);

    AssertEqual("original.effect.3d", zeroBpTransform.Events[0].EffectId);
    AssertEqual((byte)0x38, zeroBpSource.CardId);
    AssertEqual(0L, zeroBpSource.BaseBattlePower);
    AssertEqual(0L, zeroBpSource.EffectiveBattlePower);

    var alternateTransformSource = PlayerRecord(cardId: 0x22);
    alternateTransformSource.QueuedCardId = 0x45;
    alternateTransformSource.BaseBattlePower = 2_000_000;
    alternateTransformSource.EffectiveBattlePower = 2_000_000;
    var alternateTransformState = BattleStateWith(alternateTransformSource, OpponentRecord());
    var alternateTransform = ExecuteOriginalRawAction(
        runtime,
        alternateTransformState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3B);

    AssertEqual("original.effect.5a", alternateTransform.Events[0].EffectId);
    AssertEqual((byte)0x45, alternateTransformSource.CardId);
    AssertEqual(0xFFFFFFL, alternateTransformSource.BaseBattlePower);
    AssertEqual(0xFFFFFFL, alternateTransformSource.EffectiveBattlePower);
}

static void OriginalRawActionFixturesExecuteTransformPhaseMechanics()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();

    var matchingSource = PlayerRecord(cardId: 0x37);
    var matchingState = BattleStateWith(matchingSource, OpponentRecord());
    var matching = ExecuteOriginalRawAction(
        runtime,
        matchingState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0B);

    AssertEqual("original.effect.2a", matching.Events[0].EffectId);
    AssertEqual(4, matchingState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertTrue(matchingState.GlobalFlags.Contains("original.global_flag.presentation_1527_40"));
    AssertEqual(0x3E, matchingState.GlobalCounters["original.global_counter.effect_result"]);

    var nonMatchingSource = PlayerRecord(cardId: 0x36);
    var nonMatchingState = BattleStateWith(nonMatchingSource, OpponentRecord());
    var nonMatching = ExecuteOriginalRawAction(
        runtime,
        nonMatchingState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x0B);

    AssertEqual("original.effect.2a", nonMatching.Events[0].EffectId);
    AssertEqual(4, nonMatchingState.GlobalCounters["original.global_counter.battle_phase_b6"]);
    AssertTrue(nonMatchingState.GlobalFlags.Contains("original.global_flag.presentation_1527_40"));
    AssertTrue(!nonMatchingState.GlobalCounters.ContainsKey("original.global_counter.effect_result"));
    AssertEqual(ContentEffectEventKind.OperationSkipped, nonMatching.Events[3].Kind);
}

static void OriginalRawActionFixturesExecuteSplitFormVariantBridges()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();
    var splitTwoSource = PlayerRecord(cardId: 0x10);
    splitTwoSource.CurrentHp = 70;
    splitTwoSource.MaxHp = 120;
    splitTwoSource.EffectiveBattlePower = 1234;
    var splitTwoState = BattleStateWith(splitTwoSource, OpponentRecord());
    var splitTwo = ExecuteOriginalRawAction(
        runtime,
        splitTwoState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x10);

    AssertEqual(1, splitTwo.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, splitTwo.Events[0].Kind);
    AssertEqual("original.effect.2f", splitTwo.Events[0].EffectId);
    AssertTrue(splitTwoState.GlobalCounters.Count == 0);
    AssertTrue(splitTwoState.GlobalFlags.Count == 0);
    AssertEqual((byte)0x10, splitTwoSource.CardId);
    AssertEqual(70, splitTwoSource.CurrentHp);
    AssertEqual(120, splitTwoSource.MaxHp);
    AssertEqual(1234L, splitTwoSource.EffectiveBattlePower);

    var splitThreeSource = PlayerRecord(cardId: 0x24);
    splitThreeSource.CurrentHp = 80;
    splitThreeSource.MaxHp = 130;
    splitThreeSource.EffectiveBattlePower = 2345;
    var splitThreeState = BattleStateWith(splitThreeSource, OpponentRecord());
    var splitThree = ExecuteOriginalRawAction(
        runtime,
        splitThreeState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x24);

    AssertEqual(1, splitThree.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, splitThree.Events[0].Kind);
    AssertEqual("original.effect.43", splitThree.Events[0].EffectId);
    AssertTrue(splitThreeState.GlobalCounters.Count == 0);
    AssertTrue(splitThreeState.GlobalFlags.Count == 0);
    AssertEqual((byte)0x24, splitThreeSource.CardId);
    AssertEqual(80, splitThreeSource.CurrentHp);
    AssertEqual(130, splitThreeSource.MaxHp);
    AssertEqual(2345L, splitThreeSource.EffectiveBattlePower);
}

static void OriginalRawActionFixturesExecuteScriptedRouteBridges()
{
    var runtime = BuildOriginalRawActionFixtureRuntime();
    var kaiokenKamehamehaSource = PlayerRecord(cardId: 0x34);
    kaiokenKamehamehaSource.CurrentHp = 88;
    kaiokenKamehamehaSource.MaxHp = 128;
    kaiokenKamehamehaSource.EffectiveBattlePower = 2345;
    var kaiokenKamehamehaTarget = OpponentRecord();
    kaiokenKamehamehaTarget.CurrentHp = 66;
    kaiokenKamehamehaTarget.MaxHp = 99;
    kaiokenKamehamehaTarget.EffectiveBattlePower = 1234;
    var kaiokenKamehamehaState = BattleStateWith(kaiokenKamehamehaSource, kaiokenKamehamehaTarget);

    var kaiokenKamehameha = ExecuteOriginalRawAction(
        runtime,
        kaiokenKamehamehaState,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x34);

    AssertEqual(1, kaiokenKamehameha.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, kaiokenKamehameha.Events[0].Kind);
    AssertEqual("original.effect.53", kaiokenKamehameha.Events[0].EffectId);
    AssertTrue(kaiokenKamehamehaState.GlobalCounters.Count == 0);
    AssertTrue(kaiokenKamehamehaState.GlobalFlags.Count == 0);
    AssertTrue(!kaiokenKamehamehaSource.Flags.Contains("original.flag.kaioken_active"));
    AssertEqual((byte)0x34, kaiokenKamehamehaSource.CardId);
    AssertEqual(88, kaiokenKamehamehaSource.CurrentHp);
    AssertEqual(128, kaiokenKamehamehaSource.MaxHp);
    AssertEqual(2345L, kaiokenKamehamehaSource.EffectiveBattlePower);
    AssertEqual(66, kaiokenKamehamehaTarget.CurrentHp);
    AssertEqual(99, kaiokenKamehamehaTarget.MaxHp);
    AssertEqual(1234L, kaiokenKamehamehaTarget.EffectiveBattlePower);

    var source = PlayerRecord(cardId: 0x3D);
    source.CurrentHp = 90;
    source.MaxHp = 140;
    source.EffectiveBattlePower = 3456;
    var target = OpponentRecord();
    target.CurrentHp = 75;
    target.MaxHp = 110;
    target.EffectiveBattlePower = 789;
    var state = BattleStateWith(source, target);

    var spiritBall = ExecuteOriginalRawAction(
        runtime,
        state,
        new BattleActorRef(BattleSide.Player, 0),
        new BattleActorRef(BattleSide.Opponent, 0),
        0x3D);

    AssertEqual(1, spiritBall.Events.Count);
    AssertEqual(ContentEffectEventKind.EffectTriggered, spiritBall.Events[0].Kind);
    AssertEqual("original.effect.5c", spiritBall.Events[0].EffectId);
    AssertTrue(state.GlobalCounters.Count == 0);
    AssertTrue(state.GlobalFlags.Count == 0);
    AssertEqual((byte)0x3D, source.CardId);
    AssertEqual(90, source.CurrentHp);
    AssertEqual(140, source.MaxHp);
    AssertEqual(3456L, source.EffectiveBattlePower);
    AssertEqual(75, target.CurrentHp);
    AssertEqual(110, target.MaxHp);
    AssertEqual(789L, target.EffectiveBattlePower);
}

static void ContentBattleSessionStartsFromEncounterDefinition()
{
    var root = FindRemakeKitRoot();
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");

    AssertEqual("example.hero", session.PlayerCharacterRefs[0]);
    AssertEqual("example.enemy", session.OpponentCharacterRefs[0]);
    var snapshot = session.CreateSnapshot();
    AssertEqual(100, snapshot.Players[0].CurrentHp);
    AssertEqual(80, snapshot.Opponents[0].CurrentHp);
}

static void ContentBattleSessionSeedsStatsFromProgressionLevelCurve()
{
    // Without progression: hero seeds from CharacterDefinition.Stats (level 1 baseline).
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.battle_xp", "Demo Battle XP");
    var baseline = ContentBattleSession.FromEncounter(pack, "demo.battle_xp.encounter.guardian_duel");
    AssertEqual((byte)1, baseline.State.PlayerRecords[0].Level);
    AssertEqual(120, baseline.State.PlayerRecords[0].MaxHp);
    AssertEqual(14, baseline.State.PlayerRecords[0].Attack);

    // With progression carrying enough XP to clear level 2 + a stat bonus reward, the seeded
    // record uses level-2 curve stats (HP 125, Attack 15) plus the +3 attack bonus.
    var progression = new ContentProgressionState(pack.Metadata.PackId);
    progression.AddCharacterExperience("demo.battle_xp.hero", 60);
    progression.ApplyEncounterRewards(new ContentEncounterRewardGrant(
        "demo.battle_xp.bonus_event",
        experience: 0,
        currency: 0,
        flagRefs: Array.Empty<string>(),
        statBonuses: new[] { new ContentStatRewardGrant("demo.battle_xp.hero", Hp: 0, Ki: 0, Attack: 3, Defense: 0, Speed: 0) }));

    var leveled = ContentBattleSession.FromEncounter(pack, "demo.battle_xp.encounter.guardian_duel", progression);
    AssertEqual((byte)2, leveled.State.PlayerRecords[0].Level);
    AssertEqual(125, leveled.State.PlayerRecords[0].MaxHp);
    AssertEqual(125, leveled.State.PlayerRecords[0].CurrentHp);
    AssertEqual(15 + 3, leveled.State.PlayerRecords[0].Attack);

    // Opponent has no level curve in the advanced template, so it falls back to bare stats.
    AssertEqual((byte)1, leveled.State.OpponentRecords[0].Level);
    AssertEqual(95, leveled.State.OpponentRecords[0].MaxHp);
}

static void ContentBattleSessionAiPicksActionsPerBehaviorRules()
{
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.ai", "Demo AI");
    pack.Behaviors.Add(new BehaviorDefinition
    {
        Id = "demo.ai.behavior.hero_smart",
        Rules =
        {
            new BehaviorRule
            {
                Condition = "selfHpBelowPercent",
                Threshold = 50,
                Action = "useAction",
                ActionRef = "demo.ai.focus",
                TargetSelector = "self"
            },
            new BehaviorRule
            {
                Condition = "selfKiAtLeast",
                Amount = 8,
                Action = "useAction",
                ActionRef = "demo.ai.burst_beam"
            },
            new BehaviorRule
            {
                Condition = "always",
                Action = "useAction",
                ActionRef = "demo.ai.combo_strike"
            }
        }
    });
    var hero = pack.Characters.First(character => character.Id == "demo.ai.hero");
    hero.BehaviorRef = "demo.ai.behavior.hero_smart";

    var session = ContentBattleSession.FromEncounter(pack, "demo.ai.encounter.guardian_duel");
    var heroActor = new BattleActorRef(BattleSide.Player, 0);

    // Hero starts with KI=10 → KI-rule wins, picks burst_beam.
    var firstResult = session.SubmitAction(heroActor);
    AssertEqual("demo.ai.burst_beam", session.GetSelectedActionId(firstResult)!);

    // Burst beam costs KI 8, leaving KI=2 → falls through to always-combo_strike.
    AssertEqual(2, session.State.PlayerRecords[0].CurrentKi);
    var secondResult = session.SubmitAction(heroActor);
    AssertEqual("demo.ai.combo_strike", session.GetSelectedActionId(secondResult)!);

    // Drop HP below 50% → low-HP rule wins, picks self-targeted focus.
    session.State.PlayerRecords[0].CurrentHp = 40;
    var thirdResult = session.SubmitAction(heroActor);
    AssertEqual("demo.ai.focus", session.GetSelectedActionId(thirdResult)!);
    AssertEqual(heroActor, thirdResult.Target!.Value);
}

static void ContentPackLoaderRejectsCharacterWithUnknownBehaviorRef()
{
    var pack = ContentPackTemplates.CreateAdvancedPack("demo.bad_behavior", "Demo Bad Behavior");
    pack.Characters.First(character => character.Id == "demo.bad_behavior.hero")
        .BehaviorRef = "demo.bad_behavior.behavior.missing";
    var ex = AssertThrows<InvalidDataException>(() => ContentPackLoader.Validate(pack));
    AssertTrue(ex.Message.Contains("behaviorRef", StringComparison.Ordinal));
    AssertTrue(ex.Message.Contains("missing", StringComparison.Ordinal));
}

static void ContentEquipmentOverlaysBattleStatsFromInventory()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.equip_overlay", "Demo Equip Overlay");
    pack.Items.Add(new ItemDefinition
    {
        Id = "demo.equip_overlay.item.power_band",
        Name = "Power Band",
        Kind = "equipment",
        EquipSlot = "accessory",
        Price = 10,
        SellPrice = 4,
        MaxStack = 1,
        StatModifiers = new StatBlock { Hp = 25, Attack = 7 }
    });
    ContentPackLoader.Validate(pack);

    var heroRef = "demo.equip_overlay.hero";
    var enemyRef = "demo.equip_overlay.enemy";

    var baseline = ContentBattleSession.FromPack(pack, new[] { heroRef }, new[] { enemyRef });
    var baseAttack = baseline.State.PlayerRecords[0].Attack;
    var baseHp = baseline.State.PlayerRecords[0].MaxHp;

    var inventory = new ContentInventoryState(pack.Metadata.PackId);
    inventory.AddItem("demo.equip_overlay.item.power_band", 1);
    ContentEquipmentService.Equip(pack, inventory, heroRef, "demo.equip_overlay.item.power_band");

    AssertEqual("demo.equip_overlay.item.power_band",
        inventory.GetEquippedItem(heroRef, "accessory"));
    AssertEqual(0, inventory.GetItemQuantity("demo.equip_overlay.item.power_band"));

    var equipped = ContentBattleSession.FromPack(
        pack, new[] { heroRef }, new[] { enemyRef }, progression: null, inventory);
    AssertEqual(baseAttack + 7, equipped.State.PlayerRecords[0].Attack);
    AssertEqual(baseHp + 25, equipped.State.PlayerRecords[0].MaxHp);

    var unequipped = ContentEquipmentService.Unequip(inventory, heroRef, "accessory");
    AssertEqual("demo.equip_overlay.item.power_band", unequipped);
    AssertEqual(1, inventory.GetItemQuantity("demo.equip_overlay.item.power_band"));

    var restored = ContentBattleSession.FromPack(
        pack, new[] { heroRef }, new[] { enemyRef }, progression: null, inventory);
    AssertEqual(baseAttack, restored.State.PlayerRecords[0].Attack);
    AssertEqual(baseHp, restored.State.PlayerRecords[0].MaxHp);
}

static void ContentEquipmentServiceRejectsWrongKindItem()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.equip_reject", "Demo Equip Reject");
    var inventory = new ContentInventoryState(pack.Metadata.PackId);
    inventory.AddItem("demo.equip_reject.item.training_capsule", 1);

    var ex = AssertThrows<InvalidOperationException>(() =>
        ContentEquipmentService.Equip(
            pack,
            inventory,
            "demo.equip_reject.hero",
            "demo.equip_reject.item.training_capsule"));
    AssertTrue(ex.Message.Contains("not equipment", StringComparison.Ordinal));
    AssertEqual(1, inventory.GetItemQuantity("demo.equip_reject.item.training_capsule"));
}

static void ContentInventoryEquipmentRoundTripsThroughSaveState()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.equip_save", "Demo Equip Save");
    pack.Items.Add(new ItemDefinition
    {
        Id = "demo.equip_save.item.gi",
        Name = "Training Gi",
        Kind = "equipment",
        EquipSlot = "armor",
        Price = 6,
        SellPrice = 2,
        MaxStack = 1,
        StatModifiers = new StatBlock { Defense = 4 }
    });
    ContentPackLoader.Validate(pack);

    var inventory = new ContentInventoryState(pack.Metadata.PackId);
    inventory.AddItem("demo.equip_save.item.gi", 1);
    ContentEquipmentService.Equip(pack, inventory, "demo.equip_save.hero", "demo.equip_save.item.gi");

    var saveState = inventory.CreateSaveState();
    AssertTrue(saveState.Equipment.ContainsKey("demo.equip_save.hero"));
    AssertEqual("demo.equip_save.item.gi",
        saveState.Equipment["demo.equip_save.hero"]["armor"]);

    var restored = ContentInventoryState.FromSaveState(saveState);
    AssertEqual("demo.equip_save.item.gi",
        restored.GetEquippedItem("demo.equip_save.hero", "armor"));
    AssertEqual(0, restored.GetItemQuantity("demo.equip_save.item.gi"));
}

static void ContentBattleSessionRestoresSaveState()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "advanced-content-pack.json"));
    var actor = new BattleActorRef(BattleSide.Player, 0);
    var session = ContentBattleSession.FromEncounter(pack, "authoring.encounter.guardian_duel");

    var result = session.SubmitActionChoice(actor, "authoring.focus");
    AssertTrue(result.ExecutedAction);
    session.State.PlayerRecords[0].Flags.Add("authoring.flag.test_marker");

    var saveState = session.CreateSaveState();
    var restored = ContentBattleSession.FromSaveState(pack, saveState);
    var snapshot = restored.CreateSnapshot();

    AssertEqual("authoring.advanced", saveState.PackId);
    AssertEqual("authoring.encounter.guardian_duel", restored.EncounterRef);
    AssertEqual("authoring.hero", restored.PlayerCharacterRefs[0]);
    AssertEqual("authoring.guardian", restored.OpponentCharacterRefs[0]);
    AssertEqual(actor, result.Target!.Value);
    AssertEqual(17, snapshot.Players[0].Attack);
    AssertTrue(snapshot.Players[0].Statuses.ContainsKey("authoring.status.focused"));
    AssertTrue(snapshot.Players[0].Flags.Contains("authoring.flag.test_marker"));

    saveState.PackId = "other.pack";
    var ex = AssertThrows<InvalidOperationException>(() =>
        ContentBattleSession.FromSaveState(pack, saveState));
    AssertTrue(ex.Message.Contains("other.pack", StringComparison.Ordinal));
}

static void ContentBattleSessionListsActorRefs()
{
    var pack = ContentPackTemplates.CreateStarterPack("demo.actor_refs", "Demo Actor Refs");
    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "demo.actor_refs.hero" },
        new[] { "demo.actor_refs.enemy", "demo.actor_refs.enemy" });

    var actors = session.GetActorRefs();
    AssertEqual(3, actors.Count);
    AssertEqual(new BattleActorRef(BattleSide.Player, 0), actors[0]);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), actors[1]);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 1), actors[2]);

    var opponents = session.GetActorRefs(BattleSide.Opponent);
    AssertEqual(2, opponents.Count);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 0), opponents[0]);
    AssertEqual(new BattleActorRef(BattleSide.Opponent, 1), opponents[1]);
    AssertEqual(3, session.GetLivingActorRefs().Count);

    session.State.OpponentRecords[1].CurrentHp = 0;

    AssertTrue(session.IsActorLiving(new BattleActorRef(BattleSide.Player, 0)));
    AssertFalse(session.IsActorLiving(new BattleActorRef(BattleSide.Opponent, 1)));
    var living = session.GetLivingActorRefs();
    AssertEqual(2, living.Count);
    AssertTrue(living.Contains(new BattleActorRef(BattleSide.Player, 0)));
    AssertTrue(living.Contains(new BattleActorRef(BattleSide.Opponent, 0)));
    AssertFalse(living.Contains(new BattleActorRef(BattleSide.Opponent, 1)));
    AssertEqual(1, session.GetLivingActorRefs(BattleSide.Opponent).Count);

    var ex = AssertThrows<ArgumentOutOfRangeException>(() =>
        session.IsActorLiving(new BattleActorRef(BattleSide.Player, 99)));
    AssertTrue(ex.Message.Contains("outside the battle state", StringComparison.Ordinal));
}

static void ContentBattleSnapshotUsesBodySwitchPresentationIdentity()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "example.hero" },
        new[] { "example.enemy" });
    var powerCard = session.Runtime.GetCardId("example.card.power_1");
    var quickCard = session.Runtime.GetCardId("example.card.quick_1");

    var source = session.State.PlayerRecords[0];
    var target = session.State.OpponentRecords[0];
    source.CardId = quickCard;
    target.CardId = powerCard;
    session.State.BodySwitchState = 2;
    session.State.BodySwitchSourceSide = BattleSide.Player;
    session.State.BodySwitchSourceIndex = 0;
    session.State.BodySwitchTargetSide = BattleSide.Opponent;
    session.State.BodySwitchTargetIndex = 0;
    session.State.BodySwitchSourceSnapshot = BattleRecordSnapshot.FromRecord(new BattleRecord { CardId = powerCard });
    session.State.BodySwitchTargetSnapshot = BattleRecordSnapshot.FromRecord(new BattleRecord { CardId = quickCard });

    var staged = session.CreateSnapshot();
    AssertEqual("example.card.power_1", staged.Players[0].CardId);
    AssertEqual(quickCard, staged.Players[0].RuntimeCardId);
    AssertEqual("example.card.quick_1", staged.Opponents[0].CardId);
    AssertEqual(powerCard, staged.Opponents[0].RuntimeCardId);

    session.State.BodySwitchState = 0;
    var restored = session.CreateSnapshot();
    AssertEqual("example.card.quick_1", restored.Players[0].CardId);
    AssertEqual(quickCard, restored.Players[0].RuntimeCardId);
    AssertEqual("example.card.power_1", restored.Opponents[0].CardId);
    AssertEqual(powerCard, restored.Opponents[0].RuntimeCardId);
}

static void ContentBattleSaveStoreValidatesBattleState()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");
    session.SubmitActionChoice(new BattleActorRef(BattleSide.Player, 0), "example.energy_beam");

    var saveState = session.CreateSaveState();
    var json = ContentBattleSaveStore.ToJson(saveState);
    var loaded = ContentBattleSaveStore.FromJson(json);

    AssertTrue(json.Contains("\"$schema\"", StringComparison.Ordinal));
    AssertEqual("battle-save.schema.json", loaded.Schema);
    AssertEqual("1.0.0", loaded.FormatVersion);
    AssertEqual(0, ContentBattleSaveStore.Validate(loaded, pack).Count);
    var restored = ContentBattleSession.FromSaveState(pack, loaded);
    AssertEqual(68, restored.CreateSnapshot().Opponents[0].CurrentHp);

    loaded.FormatVersion = "2.0.0";
    loaded.BattleModeFlags = 0x100;
    loaded.FirstSideKoMarker = 0x100;
    loaded.SecondSideKoMarker = -1;
    loaded.DefeatedPartyBits = 0x100;
    loaded.PowerUpOnceMask = 0x100;
    loaded.GalickGunOnceMask = -1;
    loaded.StagedGalickGunMask = 0x100;
    loaded.KaiokenState = -1;
    loaded.SpiritBombState = 0x100;
    loaded.OpponentRecords[0].CurrentHp = -1;
    loaded.OpponentRecords[0].ActionRef = "Missing.Action";
    loaded.PackId = "other.pack";
    var issues = ContentBattleSaveStore.Validate(loaded, pack);
    AssertTrue(issues.Any(issue => issue.Path == "formatVersion"));
    AssertTrue(issues.Any(issue => issue.Path == "battleModeFlags"));
    AssertTrue(issues.Any(issue => issue.Path == "firstSideKoMarker"));
    AssertTrue(issues.Any(issue => issue.Path == "secondSideKoMarker"));
    AssertTrue(issues.Any(issue => issue.Path == "defeatedPartyBits"));
    AssertTrue(issues.Any(issue => issue.Path == "powerUpOnceMask"));
    AssertTrue(issues.Any(issue => issue.Path == "galickGunOnceMask"));
    AssertTrue(issues.Any(issue => issue.Path == "stagedGalickGunMask"));
    AssertTrue(issues.Any(issue => issue.Path == "kaiokenState"));
    AssertTrue(issues.Any(issue => issue.Path == "spiritBombState"));
    AssertTrue(issues.Any(issue => issue.Path == "packId"));
    AssertTrue(issues.Any(issue => issue.Path == "opponentRecords[0].currentHp"));
    AssertTrue(issues.Any(issue => issue.Path == "opponentRecords[0].actionRef"));
    AssertTrue(issues.Any(issue => issue.Path == "battle"));
}

static void ContentBattleSessionSubmitsActionsAndSnapshotsState()
{
    var root = FindRemakeKitRoot();
    var session = ContentBattleSession.LoadFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        new[] { "example.hero" },
        new[] { "example.enemy" });

    var before = session.CreateSnapshot();
    AssertEqual("example.hero", before.Players[0].CharacterId);
    AssertEqual("example.enemy", before.Opponents[0].CharacterId);
    AssertEqual(80, before.Opponents[0].CurrentHp);
    AssertFalse(before.IsComplete);

    var result = session.SubmitAction(new BattleActorRef(BattleSide.Player, 0));
    AssertTrue(result.ExecutedAction);
    AssertEqual("example.energy_beam", session.GetSelectedActionId(result));

    var after = session.CreateSnapshot();
    AssertEqual(68, after.Opponents[0].CurrentHp);
    AssertEqual(100, after.Players[0].CurrentHp);
    AssertFalse(after.IsComplete);
}

static void ContentBattleSessionReportsCompletion()
{
    var pack = ValidationPack();
    pack.Effects[0].Operations[0].Amount = -999;

    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "demo.hero" },
        new[] { "demo.hero" });

    var result = session.SubmitAction(new BattleActorRef(BattleSide.Player, 0));
    AssertTrue(result.ExecutedAction);
    AssertTrue(session.IsComplete);
    AssertEqual(BattleSide.Player, session.Winner!.Value);

    var snapshot = session.CreateSnapshot();
    AssertTrue(snapshot.IsComplete);
    AssertEqual(BattleSide.Player, snapshot.Winner!.Value);
    AssertEqual(0, snapshot.Opponents[0].CurrentHp);

    var ex = AssertThrows<InvalidOperationException>(() => session.SubmitAction(new BattleActorRef(BattleSide.Player, 0)));
    AssertTrue(ex.Message.Contains("battle is complete", StringComparison.Ordinal));
}

static void ContentBattleRoundRunnerExecutesBothSides()
{
    var root = FindRemakeKitRoot();
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");

    var round = ContentBattleRoundRunner.Run(session, roundIndex: 1);

    AssertEqual(1, round.RoundIndex);
    AssertEqual(2, round.Actions.Count);
    AssertEqual(80, round.Before.Opponents[0].CurrentHp);
    AssertEqual(68, round.After.Opponents[0].CurrentHp);
    AssertEqual(94, round.After.Players[0].CurrentHp);
    AssertFalse(round.IsComplete);
}

static void ContentBattleRoundRunnerStopsAfterCompletion()
{
    var pack = ValidationPack();
    pack.Effects[0].Operations[0].Amount = -999;

    var session = ContentBattleSession.FromPack(
        pack,
        new[] { "demo.hero" },
        new[] { "demo.hero" });

    var round = ContentBattleRoundRunner.Run(session);

    AssertEqual(1, round.Actions.Count);
    AssertTrue(round.IsComplete);
    AssertEqual(BattleSide.Player, round.Winner!.Value);
    AssertEqual(0, round.After.Opponents[0].CurrentHp);
    AssertEqual(100, round.After.Players[0].CurrentHp);
}

static void ContentBattleLoopRunnerCompletesBattle()
{
    var root = FindRemakeKitRoot();
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");

    var loop = ContentBattleLoopRunner.Run(session, maxRounds: 10);

    AssertTrue(loop.IsComplete);
    AssertFalse(loop.ReachedRoundLimit);
    AssertEqual(BattleSide.Player, loop.Winner!.Value);
    AssertEqual(7, loop.Rounds.Count);
    AssertEqual(0, loop.Final.Opponents[0].CurrentHp);
    AssertEqual(64, loop.Final.Players[0].CurrentHp);
}

static void ContentBattleLoopRunnerReportsRoundLimit()
{
    var root = FindRemakeKitRoot();
    var session = ContentBattleSession.LoadEncounterFromFile(
        Path.Combine(root, "examples", "minimal-content-pack.json"),
        "example.encounter.training");

    var loop = ContentBattleLoopRunner.Run(session, maxRounds: 2);

    AssertFalse(loop.IsComplete);
    AssertTrue(loop.ReachedRoundLimit);
    AssertEqual(2, loop.Rounds.Count);
    AssertEqual(56, loop.Final.Opponents[0].CurrentHp);
    AssertEqual(88, loop.Final.Players[0].CurrentHp);
}

static void ExampleContentPackLoads()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "minimal-content-pack.json"));
    AssertEqual("example.core", pack.Metadata.PackId);
    AssertEqual(2, pack.Characters.Count);
    AssertEqual(4, pack.Sprites.Count);
    AssertEqual(1, pack.Encounters.Count);
    AssertEqual(1, pack.Maps.Count);
}

static void AdvancedExampleContentPackIsPlayable()
{
    var root = FindRemakeKitRoot();
    var pack = ContentPackLoader.LoadFromFile(Path.Combine(root, "examples", "advanced-content-pack.json"));
    var warnings = ContentPackLinter.Lint(pack);
    var session = ContentBattleSession.FromEncounter(pack, "authoring.encounter.guardian_duel");
    var loop = ContentBattleLoopRunner.Run(session, maxRounds: 16);
    var map = ContentMapSession.FromPack(pack, "authoring.map.training_path");

    AssertEqual("authoring.advanced", pack.Metadata.PackId);
    AssertEqual(0, warnings.Count);
    AssertTrue(loop.IsComplete);
    AssertEqual(BattleSide.Player, loop.Winner!.Value);
    AssertEqual(8, loop.Rounds.Count);

    map.MoveTo("authoring.node.duel");
    map.CompleteEncounter(session, progression: new ContentProgressionState(pack.Metadata.PackId));
    AssertTrue(map.HasFlag("authoring.flag.duel_complete"));
    AssertTrue(map.CreateSnapshot().Routes.Any(route => route.ToNodeRef == "authoring.node.reward"));
}

static ContentPack ValidationPack()
{
    return new ContentPack
    {
        Metadata = new ContentPackMetadata
        {
            PackId = "demo.validation",
            Name = "Demo Validation",
            License = "CC0-1.0"
        },
        Characters =
        {
            new CharacterDefinition
            {
                Id = "demo.hero",
                Role = "playable",
                Stats = new StatBlock { Hp = 100, Ki = 20, Attack = 12, Defense = 8, Speed = 6 },
                CardRefs = { "demo.card" },
                ActionRefs = { "demo.attack" }
            }
        },
        Cards =
        {
            new CardDefinition
            {
                Id = "demo.card",
                Rank = 1,
                Suit = "demo.suit.power",
                BattlePower = 10,
                ActionRefs = { "demo.attack" }
            }
        },
        Actions =
        {
            new ActionDefinition
            {
                Id = "demo.attack",
                Type = "physical",
                Target = "opponent",
                SelectorMetadata = 1,
                DamageScale = 8,
                EffectRefs = { "demo.damage" }
            }
        },
        Effects =
        {
            new EffectDefinition
            {
                Id = "demo.damage",
                Kind = "damage",
                Operations =
                {
                    new EffectOperation { Op = "modifyHp", Target = "target", Amount = -5 }
                }
            }
        }
    };
}

static ContentPack MapProgressionPack()
{
    var pack = ValidationPack();
    pack.Encounters.Add(new EncounterDefinition
    {
        Id = "demo.encounter.training",
        PlayerRefs = { "demo.hero" },
        OpponentRefs = { "demo.hero" }
    });
    pack.Maps.Add(new MapDefinition
    {
        Id = "demo.map.training",
        StartNodeRef = "demo.node.start",
        Nodes =
        {
            new MapNodeDefinition { Id = "demo.node.start", Kind = "story" },
            new MapNodeDefinition { Id = "demo.node.switch", Kind = "story" },
            new MapNodeDefinition
            {
                Id = "demo.node.gate",
                Kind = "battle",
                EncounterRef = "demo.encounter.training"
            }
        },
        Routes =
        {
            new MapRouteDefinition
            {
                FromNodeRef = "demo.node.start",
                ToNodeRef = "demo.node.gate",
                RequirementFlag = "demo.flag.open"
            },
            new MapRouteDefinition
            {
                FromNodeRef = "demo.node.start",
                ToNodeRef = "demo.node.switch",
                SetFlag = "demo.flag.open"
            },
            new MapRouteDefinition
            {
                FromNodeRef = "demo.node.switch",
                ToNodeRef = "demo.node.gate",
                RequirementFlag = "demo.flag.open"
            }
        }
    });

    return pack;
}

static string FindRemakeKitRoot()
{
    var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "LotssIndependentPc.sln")))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    throw new DirectoryNotFoundException("Could not find RemakeKit root.");
}

static string CreateTempDirectory()
{
    var path = Path.Combine(Path.GetTempPath(), "lotss-remakekit-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}

static void CreateTestBundle(string bundlePath, ContentPack pack, bool includeAssets, bool includeDocs = false)
{
    using var archive = ZipFile.Open(bundlePath, ZipArchiveMode.Create);
    WriteZipEntry(archive, ContentPackBundleReader.ManifestEntryName, ContentPackLoader.ToJson(pack));

    if (includeDocs)
    {
        WriteZipEntry(archive, "README.md", ContentPackTemplateReadme.Create(pack, "starter"));
        WriteZipEntry(archive, "LICENSE.txt", "Original pack license placeholder.");
    }

    if (!includeAssets)
    {
        return;
    }

    foreach (var sprite in pack.Sprites)
    {
        WriteZipEntry(archive, sprite.Path, $"sprite {sprite.Id}");
    }

    foreach (var sound in pack.Sounds)
    {
        WriteZipEntry(archive, sound.Path, $"sound {sound.Id}");
    }
}

static void CreateUnsafeTestBundle(string bundlePath, ContentPack pack, string unsafeEntryName)
{
    using var archive = ZipFile.Open(bundlePath, ZipArchiveMode.Create);
    WriteZipEntry(archive, ContentPackBundleReader.ManifestEntryName, ContentPackLoader.ToJson(pack));
    WriteZipEntry(archive, unsafeEntryName, "unsafe");
}

static void WriteInstalledPack(string installRoot, ContentPack pack)
{
    var directory = Path.Combine(installRoot, pack.Metadata.PackId);
    Directory.CreateDirectory(directory);
    File.WriteAllText(
        Path.Combine(directory, ContentPackBundleReader.ManifestEntryName),
        ContentPackLoader.ToJson(pack));
}

static void WriteZipEntry(ZipArchive archive, string entryName, string contents)
{
    var entry = archive.CreateEntry(entryName.Replace('\\', '/'));
    using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
    writer.Write(contents);
}

static CompactCardEntry CompactEntry(
    byte attack,
    byte defense,
    byte mode,
    byte flags = 0,
    ushort companionWord = 0)
{
    return new CompactCardEntry
    {
        Flags = flags,
        CompanionWord = companionWord,
        Attack = attack,
        Defense = defense,
        Mode = mode
    };
}

static BattleRecord PlayerRecord(
    byte cardAttack = 1,
    byte cardDefense = 1,
    byte priorityValue = 1,
    byte actionId = 0,
    byte cardId = 0,
    byte control = 0x80,
    byte level = 1)
{
    return new BattleRecord
    {
        SlotFlags = 0xC0,
        CardAttack = cardAttack,
        CardDefense = cardDefense,
        PriorityValue = priorityValue,
        ActionId = actionId,
        CardId = cardId,
        Control = control,
        Level = level
    };
}

static BattleRecord OpponentRecord(
    byte cardAttack = 1,
    byte cardDefense = 1,
    byte priorityValue = 1,
    byte actionId = 0,
    byte cardId = 0,
    byte control = 0x00,
    byte level = 1)
{
    return new BattleRecord
    {
        SlotFlags = 0x40,
        CardAttack = cardAttack,
        CardDefense = cardDefense,
        PriorityValue = priorityValue,
        ActionId = actionId,
        CardId = cardId,
        Control = control,
        Level = level
    };
}

static void WriteUInt16(byte[] data, int offset, int value)
{
    data[offset] = (byte)(value & 0xFF);
    data[offset + 1] = (byte)((value >> 8) & 0xFF);
}

static void WriteUInt24(byte[] data, int offset, int value)
{
    data[offset] = (byte)(value & 0xFF);
    data[offset + 1] = (byte)((value >> 8) & 0xFF);
    data[offset + 2] = (byte)((value >> 16) & 0xFF);
}

static void WriteBytes(byte[] data, int offset, params byte[] values)
{
    values.CopyTo(data, offset);
}

static void AssertTrue(bool condition)
{
    if (!condition)
    {
        throw new InvalidOperationException("Expected condition to be true.");
    }
}

static void AssertFalse(bool condition)
{
    if (condition)
    {
        throw new InvalidOperationException("Expected condition to be false.");
    }
}

static void AssertEqual<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }
}

static void AssertDistribution(Dictionary<int, int> actual, params (int Value, int Count)[] expected)
{
    AssertEqual(expected.Length, actual.Count);
    foreach (var (value, count) in expected)
    {
        if (!actual.TryGetValue(value, out var actualCount))
        {
            throw new InvalidOperationException($"Expected distribution entry {value}.");
        }

        AssertEqual(count, actualCount);
    }
}

static TException AssertThrows<TException>(Action action)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException ex)
    {
        return ex;
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException($"Expected {typeof(TException).Name}, got {ex.GetType().Name}.", ex);
    }

    throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
}

sealed class RecordingCommandSink : IContentRenderCommandSink
{
    public List<ContentRenderCommand> Commands { get; } = new();

    public void Handle(ContentRenderCommand command)
    {
        Commands.Add(command);
    }
}
