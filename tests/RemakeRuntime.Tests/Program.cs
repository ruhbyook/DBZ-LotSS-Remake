using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;


if(args.Length==6&&args[0]=="--late-goku-turbo")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcLateGokuTurboChecks.Run(c,old,File.ReadAllBytes(args[3]),args[4],args[5])));return;}

if(args.Length==5&&args[0]=="--dende-portrait-gap-baseline")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcDendePortraitGapChecks.Baseline(c,args[2],args[3],args[4])));return;}
if(args.Length==4&&args[0]=="--dende-portrait-gap")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcDendePortraitGapChecks.Check(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--purple-comet-partner")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcPurpleCometPartnerChecks.Run(c,File.ReadAllBytes(args[2]),args[3])));return;}

if(args.Length==5&&args[0]=="--goku-arrival-avatar")
{using var c=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcGokuArrivalAvatarChecks.Run(c,args[1],args[3],args[4])));return;}

if(args.Length==4&&args[0]=="--raditz-opening-cleanup")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcRaditzOpeningChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--item-target-roster")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcItemTargetRosterChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--ssj-dialogue-window")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcSuperSaiyanDialogueChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--ssj-upper-strip")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcSuperSaiyanUpperChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--late-goku-field")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcLateGokuFieldChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--fusion-return-sprites")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcFusionReturnSpriteChecks.Run(c,args[2],args[3])));return;}

if(args.Length==4&&args[0]=="--clean-recoome-rush")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcCleanRushSpriteChecks.Run(c,args[2],args[3])));return;}

if(args.Length is 4 or 5&&args[0]=="--porunga-panel-layout")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcPorungaPanelChecks.Run(c,args[2],args[3],args.Length==5&&args[4]=="--paused-pages-only")));return;}

if(args.Length==4&&args[0]=="--second-body-appearance")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcSecondBodyAppearanceChecks.Run(c,args[2],args[3])));return;}

if(args.Length==5&&args[0]=="--check-stock-stats")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcStockStatsChecks.Run(c,old,File.ReadAllBytes(args[3]),args[4])));return;
}

if(args.Length==5&&args[0]=="--check-stock-battle-power")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcStockBattlePowerChecks.Run(c,old,File.ReadAllBytes(args[3]),args[4])));return;
}

if(args.Length is 3 or 4&&args[0]=="--check-purple-comet-caption")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcPurpleCometCaptionChecks.Run(c,args[2],args.Length==4&&args[3]=="--baseline")));return;
}

if(args.Length is 3 or 4&&args[0]=="--check-vegeta-refusal")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcVegetaRefusalBackgroundChecks.Run(c,args[2],args.Length==4&&args[3]=="--baseline")));return;
}

if(args.Length is 3 or 4&&args[0]=="--check-recovery-caption")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcRecoveryCaptionLayoutChecks.Run(c,args[2],args.Length==4&&args[3]=="--baseline")));return;
}

if(args.Length==5&&args[0]=="--check-ginyu-boss-power")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcGinyuBossPowerChecks.Run(c,old,File.ReadAllBytes(args[3]),args[4])));return;
}

if(args.Length==3&&args[0]=="--check-zarbon-dialogue")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcZarbonDialogueChecks.Run(c,args[2])));return;
}

if(args.Length==7&&args[0]=="--check-nail-departure")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    using var earlier=new PcContent(args[3],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcNailDepartureChecks.Run(c,old,earlier,args[4],args[5],args[6])));return;
}

if(args.Length is 4 or 5&&args[0]=="--check-guru-layout")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcGuruDialogueLayoutChecks.Run(c,args[2],args.Length==4&&args[3]=="--baseline",args.Length==5?args[3]:null,args.Length==5?args[4]:null)));return;
}

if(args.Length==6&&args[0]=="--check-nail-power")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var old=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcNailPowerChecks.Run(c,old,File.ReadAllBytes(args[3]),args[4],args[5])));return;
}

if(args.Length is 5 or 6&&args[0]=="--check-escape-connections")
{
    if(Directory.Exists(args[4]))throw new IOException("Preserve prior Escape connection evidence.");Directory.CreateDirectory(args[4]);
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var rom=File.ReadAllBytes(args[2]);
    var oldText=File.ReadAllText(args[3]);var old=PcSession.Restore(c,oldText);if(old.State.Story?.Escape is not{SourceRouteFrames:false})throw new InvalidDataException("An older Escape continuation is required.");
    var legacyTicks=0;while(old.State.Story?.Escape is not null){if(++legacyTicks>600)throw new InvalidDataException("Older Escape did not finish.");var copy=PcSession.Restore(c,old.Save());old.TickStory();copy.TickStory();if(copy.Save()!=old.Save())throw new InvalidDataException("Older Escape saved future diverged.");}
    if(oldText!=File.ReadAllText(args[3])||old.State.Flying)throw new InvalidDataException("Older Escape control/file retention failed.");
    if(args.Length==6)File.Copy(args[5],Path.Combine(args[4],"wish11987-full.json"));
    var field=PcFieldEscapeChecks.Run(c,rom,args[4]);
    File.WriteAllText(Path.Combine(args[4],"field.json"),JsonSerializer.Serialize(new{Passed=true,Checks=field}));
    var ship=PcShipEscapeChecks.Run(c,rom,Path.Combine(args[4],"ship.json"));
    File.WriteAllText(Path.Combine(args[4],"ship.json"),JsonSerializer.Serialize(ship));
    var flight=PcWorldFlightChecks.Run(c,rom,Path.Combine(args[4],"world-flight"));
    File.WriteAllText(Path.Combine(args[4],"flight.json"),JsonSerializer.Serialize(flight));
    var artwork=PcFieldFlightArtworkChecks.Run(c,rom);
    var result=new{Passed=true,LegacySavedFutures=legacyTicks,Field=field,Ship=ship,WorldFlight=flight,FlightArtwork=artwork,PlayerFilesTouched=false};
    File.WriteAllText(Path.Combine(args[4],"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length is 4 or 5&&args[0]=="--check-escape-visuals")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcEscapeVisualChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args.Length==5&&args[4]=="--baseline",args.Length==5&&args[4].StartsWith("--family=")?int.Parse(args[4][9..]):null,args.Length==5&&args[4]=="--medical-only")));return;}

if(args.Length==5&&args[0]=="--check-grimen-split")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcGrimenSplitChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4])));return;}

if(args.Length==3&&args[0]=="--probe-grimen-split")
{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);Console.WriteLine(JsonSerializer.Serialize(PcGrimenSplitChecks.Probe(c,args[2])));return;}

if(args.Length==5&&args[0]=="--check-dodoria-aftermath")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior Dodoria aftermath checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcDodoriaAftermathChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4])));return;
}

if(args.Length==4&&args[0]=="--check-spirit-ball-damage")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Spirit Ball damage checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcSpiritBallDamageChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);Console.WriteLine("Yamcha Spirit Ball damage, original result flags and saved futures passed.");return;
}

if(args.Length==4&&args[0]=="--check-tien-quadruple")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior split-attack checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcTienQuadrupleChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);Console.WriteLine("Tien split-attack enemy pictures, source banks and saved futures passed.");return;
}

if(args.Length==4&&args[0]=="--check-disc-damage")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior disc damage checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcDiscDamageChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);Console.WriteLine("Krillin Destructo Disc damage and saved-result checks passed.");return;
}

if(args.Length==4&&args[0]=="--check-spacecraft-backgrounds")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior spacecraft checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcSpacecraftBackgroundChecks.Run(c,args[2],args[3]);Console.WriteLine("Spacecraft backgrounds, ship anchors and saved continuations passed.");return;
}

if(args.Length==4&&args[0]=="--check-gohan-ape-hud")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior giant panel checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcGohanApeHudChecks.Run(c,args[2],args[3]);Console.WriteLine("Great Ape panels, public attacks and saved futures passed.");return;
}

if(args.Length==4&&args[0]=="--check-nappa-caption")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Nappa caption checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    _=PcNappaCaptionChecks.Run(c,args[2],args[3]);Console.WriteLine("Nappa caption repair, dialogue and saved futures passed.");return;
}

if(args.Length==5&&args[0]=="--check-native-power-boost")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);_=PcNativePowerBoostChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);Console.WriteLine("Power Up public playback, source component and saved-future checks passed.");return;
}

if(args.Length==5&&args[0]=="--check-namek-loss-bundle")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior loss-branch bundle.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var roster=PcNamekRoundRosterChecks.Run(c,args[2],args[3],args[4]+".roster.json");
    var ending=PcNamekNoGokuEndingChecks.Run(c,args[3],args[4]+".ending.json",args[4]+".roster.json.files/piccolo-continues.pcsave.json");
    File.WriteAllText(args[4],JsonSerializer.Serialize(new{Roster=roster,Ending=ending}));Console.WriteLine("Namek active-roster loss and Piccolo-only ending checks passed.");return;
}

if(args.Length==4&&args[0]=="--check-namek-no-goku-ending")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);_=PcNamekNoGokuEndingChecks.Run(c,args[2],args[3]);Console.WriteLine("Piccolo-only victory/ending checks passed.");return;
}

if(args.Length==5&&args[0]=="--check-namek-round-roster")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);_=PcNamekRoundRosterChecks.Run(c,args[2],args[3],args[4]);Console.WriteLine("Namek active-round loss checks passed.");return;
}

if(args.Length==4&&args[0]=="--check-second-ending-native")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior second-ending checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);_=PcSecondEndingVisualChecks.Run(c,args[2],args[3]);Console.WriteLine("Native second-ending pictures, saved futures and compatibility passed.");return;
}

if(args.Length is 4 or 5&&args[0]=="--check-ending-branches-native")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior ending branch checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);_=PcEndingBranchChecks.Run(c,args[2],args[3]);
    if(args.Length==5)
    {
        var retained=PcFirstEndingChecks.Run(c,args[2],args[3]+".previous.json");
        var recovery=PcDendeRecoveryChecks.Run(c,File.ReadAllBytes(args[4]));
        File.WriteAllText(args[3]+".checks.json",JsonSerializer.Serialize(new{PreviousFirstEnding=retained,DendeRecovery=recovery}));
    }
    Console.WriteLine("Native ending branch checks passed.");return;
}

if(args.Length==4&&args[0]=="--check-first-ending-native")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior ending checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var result=PcFirstEndingChecks.Run(c,args[2],args[3]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine("Native first-credit picture and continuation checks passed.");return;
}

if(args.Length==4&&args[0]=="--check-super-saiyan-native-scene")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior transformation scene checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcSuperSaiyanSceneChecks.Run(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine("Native transformation controls and saved futures passed.");return;
}

if(args.Length==4&&args[0]=="--check-super-saiyan-right-portrait")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior portrait comparison.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcSuperSaiyanPortraitChecks.Run(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-final-planning-suite")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior planning suite.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var previous=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[2]))!,"qa-namek-final-approach-20261202");
    var planning=PcFinalPlanningChecks.Run(c,args[2]);var approach=PcFinalApproachChecks.Physical(c,previous);var delayed=PcFinalApproachChecks.Delayed(c,previous);
    var parts=new[]{JsonSerializer.SerializeToElement(planning),JsonSerializer.SerializeToElement(approach),JsonSerializer.SerializeToElement(delayed)};
    var result=new{Passed=parts.All(p=>p.GetProperty("Passed").GetBoolean()),Planning=planning,Approach=approach,Delayed=delayed};File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-final-planning")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior planning comparison.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var result=PcFinalPlanningChecks.Run(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0] is "--check-final-approach" or "--check-final-approach-controls" or "--check-final-approach-delayed")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior final entrance check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=args[0]=="--check-final-approach"?PcFinalApproachChecks.Physical(c,args[2]):args[0]=="--check-final-approach-delayed"?PcFinalApproachChecks.Delayed(c,args[2]):PcFinalApproachChecks.Controls(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0]=="--check-goku-return-field")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior field comparison.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var g=PcSession.LoadSave(c,File.ReadAllText(args[2]));var saved=g.Save();
    var p=PcFieldRenderer.Render(g,256,239);var expected=File.ReadAllBytes(args[3]+".argb32");var differences=0;
    for(var i=0;i<expected.Length;i+=4)if((expected[i]>>3)!=(p[i+2]>>3)||(expected[i+1]>>3)!=(p[i+1]>>3)||(expected[i+2]>>3)!=(p[i]>>3))differences++;
    if(g.Save()!=saved)throw new InvalidDataException("Field drawing mutated its save.");File.WriteAllBytes(args[4]+".rgba",p);
    var result=new{Passed=differences==0,DifferentPixels=differences,FullRgb555=true,ExcludedPixels=0,SourcePrefix=args[3],Save=args[2]};File.WriteAllText(args[4],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0] is "--check-goku-return-wait" or "--check-goku-return-controls")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior Goku return check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=args[0]=="--check-goku-return-wait"?PcGokuReturnChecks.LongerWait(c,args[2],args[3]):PcGokuReturnChecks.Controls(c,args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-goku-return")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Goku return comparison.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcGokuReturnChecks.Physical(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0]=="--diagnose-goku-captions")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior Goku caption diagnostic.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeDataCompiler.PcGokuReturnCaptionProbe.Run(c,args[2],args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0] is "--diagnose-goku-power" or "--diagnose-goku-power-holds" or "--diagnose-goku-power-draw-holds" or "--diagnose-goku-power-fresh-holds" or "--diagnose-goku-power-owned")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Goku power diagnostic.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcGokuPowerDiagnostics.Run(c,args[2],args[0]!="--diagnose-goku-power",args[0] is "--diagnose-goku-power-draw-holds" or "--diagnose-goku-power-fresh-holds",args[0]=="--diagnose-goku-power-fresh-holds",args[0]=="--diagnose-goku-power-owned");File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0]=="--check-dende-blast-controls")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior Dende blast control check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcDendeBlastChecks.Controls(c,args[2],args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0]=="--diagnose-dende-blast")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior Dende blast comparison.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcDendeActionDiagnostics.Run(c,args[3],entrySeed:args[2]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0] is "--diagnose-dende-action" or "--diagnose-dende-action-retained" or "--diagnose-dende-action-source-seed" or "--diagnose-dende-action-source-holds" or "--diagnose-dende-action-retained-holds" or "--diagnose-dende-action-direct-holds")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier physical Dende diagnostic.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcDendeActionDiagnostics.Run(c,args[2],args[0] is "--diagnose-dende-action-retained" or "--diagnose-dende-action-retained-holds",args[0] is "--diagnose-dende-action-source-seed" or "--diagnose-dende-action-source-holds",args[0] is "--diagnose-dende-action-source-holds" or "--diagnose-dende-action-retained-holds" or "--diagnose-dende-action-direct-holds",args[0]=="--diagnose-dende-action-direct-holds");File.WriteAllText(args[3],JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-healer-transform-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier healer transformation check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcHealerTransformFilmChecks.Run(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine("Passed healer transformation pictures, clocks and saved futures.");return;
}

if(args.Length==4&&args[0]=="--check-dende-recovery")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier Dende recovery check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcDendeRecoveryChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result);
    File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-final-form-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier final-form check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcFinalFormFilmChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine("Passed complete final-form pictures, clocks and saved futures.");return;
}

if(args.Length==4&&args[0]=="--check-island-geometry")
{
    if(File.Exists(args[3]))throw new IOException("Preserve island axis components.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNamekIslandChecks.Geometry(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-namek-island")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous island check.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNamekIslandChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==3&&args[0]=="--check-field-counts")
{
    if(File.Exists(args[2]))throw new IOException("Preserve previous counter checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcFieldEncounterCountChecks.Run(c);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[2],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-namek-repeat-escape")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous repeat escape checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNamekRepeatEscapeChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-namek-guard-escape")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous escape checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNamekGuardEscapeChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-namek-guard-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous guard-film checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNamekGuardFilmChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==4&&args[0]=="--check-namek-guard-rewards")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous guard reward checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var guardRewardResult=PcNamekGuardRewardChecks.Run(c,args[2]);var guardRewardJson=JsonSerializer.Serialize(guardRewardResult);File.WriteAllText(args[3],guardRewardJson);Console.WriteLine(guardRewardJson);return;
}

if(args.Length==4&&args[0]=="--check-namek-fusion-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous fusion checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var fusionResult=PcNamekFusionFilmChecks.Run(c,args[2]);var fusionJson=JsonSerializer.Serialize(fusionResult);File.WriteAllText(args[3],fusionJson);Console.WriteLine(fusionJson[..Math.Min(120,fusionJson.Length)]);return;
}

if(args.Length==4&&args[0]=="--check-frieza-withdrawal")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous withdrawal checks.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var result=PcFriezaWithdrawalChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);
    using var withdrawalResult=JsonDocument.Parse(json);Console.WriteLine(JsonSerializer.Serialize(new{Passed=withdrawalResult.RootElement.GetProperty("Passed").GetBoolean()}));return;
}

if(args.Length==4&&args[0]=="--check-frieza-reinforcement-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous arrival evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcFriezaReinforcementFilmChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);
    using var arrivalResult=JsonDocument.Parse(json);Console.WriteLine(JsonSerializer.Serialize(new{Passed=arrivalResult.RootElement.GetProperty("Passed").GetBoolean()}));return;
}

if(args.Length==4&&args[0]=="--check-first-frieza-film")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous transformation evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcFirstFriezaMovieChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);
    using var movieResult=JsonDocument.Parse(json);Console.WriteLine(JsonSerializer.Serialize(new{Passed=movieResult.RootElement.GetProperty("Passed").GetBoolean(),Pictures=movieResult.RootElement.GetProperty("ConsecutivePictures").GetInt32(),SavedFutures=movieResult.RootElement.GetProperty("SavedFutures").GetInt32()}));return;
}

if(args.Length==4&&args[0]=="--check-nail-fusion")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous fusion evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNailFusionSceneChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result);File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}

if(args.Length==5&&args[0]=="--check-timed-frieza")
{
    if(File.Exists(args[4]))throw new IOException("Preserve previous timed-Freeza evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcTimedFriezaChecks.Run(c,args[2],args[3]=="-"?null:args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-porunga-footer")
{
    if(File.Exists(args[3]))throw new IOException("Preserve previous Porunga footer evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcPorungaFooterChecks.Run(c,args[2]);File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==5&&args[0]=="--check-nail-messenger")
{
    if(File.Exists(args[4]))throw new IOException("Preserve previous messenger evidence.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcNailMessengerChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);File.WriteAllText(args[4],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-summoning-scenes")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier scene reports.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcSummoningSceneChecks.Run(c,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if(args.Length==4&&args[0]=="--check-copy-reveal-pictures")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier reveal reports.");
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=PcCopyFriezaRevealChecks.CompareTimedPictures(c,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));return;
}

if (args.Length == 3 && args[0] == "--scene-boundary-fade")
{
    if (File.Exists(args[2])) throw new IOException("Preserve previous fade evidence.");
    var result = PcSceneBoundaryFadeChecks.Run(File.ReadAllBytes(args[1]));
    File.WriteAllText(args[2], JsonSerializer.Serialize(result));
    return;
}

if (args.Length == 4 && args[0] == "--check-field-party-menus")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier nested party menu checks.");
    try
    {
        using var partyMenuContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = DbzLotss.RemakeRuntime.Tests.PcFieldPartyMenusChecks.Run(partyMenuContent, args[2]);
        File.WriteAllText(args[3], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 2 && args[0] == "--deferred-transformation-only")
{
    if (File.Exists(args[1])) throw new IOException("Preserve earlier deferred transformation checks.");
    try
    {
        var result = DbzLotss.RemakeRuntime.Tests.PcDeferredTransformationChecks.Run();
        File.WriteAllText(args[1], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-world-flight")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier world flight checks.");
    try
    {
        using var flightContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcWorldFlightChecks.Run(flightContent, File.ReadAllBytes(args[2]), args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--check-field-flight-artwork")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier flight artwork checks.");
    try
    {
        using var flightContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        var result = PcFieldFlightArtworkChecks.Run(flightContent, File.ReadAllBytes(args[2]));
        File.WriteAllText(args[3], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--audio-loading-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier lazy audio checks.");
    try
    {
        var result = DbzLotss.RemakeRuntime.Tests.PcAudioLoadingChecks.Run(args[1]);
        File.WriteAllText(args[2], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--check-field-dialogue")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier dialogue checks.");
    try
    {
        using var dialogueContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
        using var dialogueParent = new PcContent(args[2], validateImagePixels: false, deferAnimations: true);
        var result = DbzLotss.RemakeRuntime.Tests.PcFieldDialogueChecks.Run(dialogueContent, dialogueParent, File.ReadAllBytes(args[3]), args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--native-ki-training-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier native Ki training checks.");
    try
    {
        using var kiContent = new PcContent(args[1]);
        using var kiParent = new PcContent(args[2]);
        var kiResult = DbzLotss.RemakeRuntime.Tests.PcNativeKiTrainingChecks.Run(
            kiContent, kiParent, new PcAudioBank(args[3]), args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(kiResult, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-dende-seam")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier Dende seam reports.");
    try
    {
        using var dendeContent = new PcContent(args[1]);
        var result = DbzLotss.RemakeRuntime.Tests.PcDendeSummoningContinuityChecks.Run(dendeContent, args[2], args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--earth-namek-handoff-only")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier Earth-to-Namek handoff checks.");
    try
    {
        using var handoffContent = new PcContent(args[1]);
        var handoffResult = DbzLotss.RemakeRuntime.Tests.PcEarthNamekHandoffChecks.Run(handoffContent, args[2]);
        File.WriteAllText(args[3], JsonSerializer.Serialize(handoffResult, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 8 && args[0] == "--native-moon-support-only")
{
    if (File.Exists(args[7])) throw new IOException("Preserve earlier native Moon support checks.");
    try
    {
        using var moonContent = new PcContent(args[1]);
        using var moonParent = new PcContent(args[2]);
        var moonResult = DbzLotss.RemakeRuntime.Tests.PcNativeMoonSupportChecks.Run(
            moonContent, moonParent, new PcAudioBank(args[3]), args[4], args[5], args[6]);
        File.WriteAllText(args[7], JsonSerializer.Serialize(moonResult, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[7], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--native-defense-boost-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier native defense boost checks.");
    try
    {
        using var defenseContent = new PcContent(args[1]);
        using var defenseParent = new PcContent(args[2]);
        var defenseResult = DbzLotss.RemakeRuntime.Tests.PcNativeDefenseBoostPlaybackChecks.Run(
            defenseContent, defenseParent, new PcAudioBank(args[3]), args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(defenseResult, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--image-constructor-only")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier image constructor checks.");
    try
    {
        var result = DbzLotss.RemakeRuntime.Tests.PcImageConstructorValidationChecks.Run(args[1], args[2]);
        File.WriteAllText(args[3], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if(args.Length==4&&args[0]=="--body-switch-upload-only")
{
    using var uploadContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcBodySwitchUploadChecks.RunConfigured(uploadContent,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine("PASS authenticated stolen-body source pictures.");
    return;
}

if (args.Length == 7 && args[0] == "--native-body-switch-only")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier native Body Switch checks.");
    try
    {
        using var bodyContent = new PcContent(args[1]);
        using var bodyParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeBodySwitchPlaybackChecks.RunConfigured(
            bodyContent, bodyParent, new PcAudioBank(args[3]), args[4], args[5]);
        File.WriteAllText(args[6], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[6], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--compare-animations")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier animation comparisons.");
    var poseComparison = DbzLotss.RemakeRuntime.Tests.PcImageLoadingChecks.CompareAnimations(args[1], args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(poseComparison));
    return;
}

if (args.Length == 3 && args[0] is "--check-image-loading" or "--check-startup-loading")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier image-loading checks.");
    var result = DbzLotss.RemakeRuntime.Tests.PcImageLoadingChecks.Run(args[1], validateImagePixels: args[0] == "--check-image-loading");
    File.WriteAllText(args[2], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 7 && args[0] == "--check-native-damaging-groups")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier damaging-group checks.");
    try
    {
        using var damagingGroupContent = new PcContent(args[1]);
        using var damagingGroupParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeDamagingGroupPlaybackChecks.Run(
            damagingGroupContent, damagingGroupParent, args[3], args[4], args[5]);
        File.WriteAllText(args[6], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[6], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 7 && args[0] == "--native-copy-only")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier native Copy checks.");
    try
    {
        using var copyContent = new PcContent(args[1]);
        using var copyParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeCopyPlaybackChecks.Run(copyContent, copyParent, new PcAudioBank(args[3]), args[4], args[5]);
        File.WriteAllText(args[6], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[6], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-native-power-restored")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier native power-restoration checks.");
    try
    {
        using var restoredContent = new PcContent(args[1]);
        using var restoredParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativePowerRestoredChecks.Run(restoredContent, restoredParent, args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--check-native-kaioken-entry")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier native Kaioken checks.");
    try
    {
        using var kaiokenContent = new PcContent(args[1]);
        using var kaiokenParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeKaiokenEntryChecks.Run(kaiokenContent, kaiokenParent, args[3]);
        File.WriteAllText(args[4], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--check-native-projectile-returns")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier returning-disc reports.");
    try
    {
        using var projectileContent = new PcContent(args[1]);
        using var projectileParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeProjectileReturnChecks.Run(
            projectileContent, projectileParent, args[3], args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 7 && args[0] == "--check-native-grouped-large")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier large-group checks.");
    try
    {
        using var largeContent = new PcContent(args[1]);
        using var largeParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeGroupedLargeChecks.Run(largeContent, largeParent, args[3], args[4], args[5]);
        File.WriteAllText(args[6], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[6], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if(args.Length==5&&args[0]=="--check-physical-caption-timing")
{
    using var physicalCaptionContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcPhysicalCaptionTimingChecks.Run(physicalCaptionContent,args[2],args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==6&&args[0]=="--check-high-power-fallback")
{
    using var impactContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    using var impactParent=new PcContent(args[2],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcHighPowerFallbackChecks.Run(impactContent,impactParent,args[3],args[4]);
    File.WriteAllText(args[5],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if (args.Length is 6 or 7 && args[0] == "--check-native-physical-continuations")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier physical continuation reports.");
    try
    {
        using var continuationContent = new PcContent(args[1]);
        using var continuationParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativePhysicalContinuationPlaybackChecks.Run(
            continuationContent, continuationParent, args[3], args[4], args.Length == 7 ? new PcAudioBank(args[6]) : null);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--check-native-super-residency")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier transformation residency checks.");
    try
    {
        using var superContent = new PcContent(args[1]);
        using var superParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeSuperSaiyanResidencyChecks.Run(superContent, superParent, args[3], args[4]);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length is 6 or 7 && args[0] == "--check-native-battle-entry")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier native entry checks.");
    try
    {
        using var entryContent = new PcContent(args[1]);
        using var entryParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeBattleEntryPlaybackChecks.Run(entryContent, entryParent, args[3], args[4], args.Length == 7 ? new PcAudioBank(args[6]) : null);
        File.WriteAllText(args[5], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 2 && args[0] == "--native-physical-impact-only")
{
    if (File.Exists(args[1])) throw new IOException("Preserve earlier physical impact checks.");
    var result = DbzLotss.RemakeRuntime.Tests.PcNativePhysicalImpactChecks.Run();
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[1], json);
    Console.WriteLine(json);
    return;
}

if (args.Length == 5 && args[0] == "--native-effect-audio-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier native effect audio checks.");
    try
    {
        using var effectAudioContent = new PcContent(args[1]);
        var result = PcNativeEffectAudioChecks.Run(effectAudioContent, new PcAudioBank(args[2]), args[3]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[4], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--native-finite-audio-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier native finite audio checks.");
    try
    {
        using var finiteAudioContent = new PcContent(args[1]);
        var result = PcNativeFiniteAudioChecks.Run(finiteAudioContent, new PcAudioBank(args[2]), args[3]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[4], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--native-grouped-public-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier native grouped checks.");
    try
    {
        using var groupedNativeContent = new PcContent(args[1]);
        using var groupedNativeParent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeGroupedSkillPlaybackChecks.Run(
            groupedNativeContent, groupedNativeParent, new PcAudioBank(args[3]), args[4], args[5]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[5], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.ToString() }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--native-grouped-films-only")
{
    var result = DbzLotss.RemakeRuntime.Tests.PcNativeGroupedSkillFilmChecks.Run(args[1], args[2], args[3], args[4]);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 4 && args[0] == "--native-battle-captions-only")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier native caption checks.");
    try
    {
        var result = PcNativeBattleCaptionChecks.Run(File.ReadAllBytes(args[1]), args[2]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[3], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--native-selected-module-compatibility-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier retained-module checks.");
    using var originalNativeContent = new PcContent(args[1]);
    using var expandedNativeContent = new PcContent(args[2]);
    var result = PcNativeSelectedSkillModuleCompatibilityChecks.Run(
        originalNativeContent, expandedNativeContent, args[3], args[4]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[5], json);
    Console.WriteLine(json);
    return;
}

if (args.Length == 7 && args[0] == "--native-selected-public-only")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier public native skill checks.");
    try
    {
        using var publicNativeContent = new PcContent(args[1]);
        using var parent = new PcContent(args[2]);
        var result = DbzLotss.RemakeRuntime.Tests.PcNativeSelectedSkillPlaybackChecks.Run(
            publicNativeContent, parent, new PcAudioBank(args[3]), args[4], args[5], args[6] + ".active-native.pcsave.json");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[6], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[6], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 2 && args[0] == "--effect-selected-input-only")
{
    if (File.Exists(args[1])) throw new IOException("Preserve previous selected-input checks.");
    try
    {
        var result = PcEffectOrdinarySkillInputChecks.Run();
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[1], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}
if (args.Length == 3 && args[0] == "--native-spirit-bomb-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve prior native Spirit Bomb evidence.");
    using var spiritContent = new PcContent(args[1], validateImagePixels: false, deferAnimations: true);
    var result = PcNativeSpiritBombChecks.Run(spiritContent, Path.ChangeExtension(args[2], null)!);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[2], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 2 && args[0] == "--native-selected-request-only")
{
    if (File.Exists(args[1])) throw new IOException("Preserve previous selected-request checks.");
    try
    {
        var result = PcNativeSelectedSkillRequestChecks.Run();
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[1], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--effect-selected-private-rng-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve previous private seed checks.");
    try
    {
        var result = PcEffectSelectedPrivateRngChecks.Run(args[1]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--native-skill-films-only")
{
    var result = DbzLotss.RemakeRuntime.Tests.PcNativeSkillFilmChecks.Run(args[1], args[2], args[3]);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 5 && args[0] == "--psycho-native-program-film-only")
{
    var result = DbzLotss.RemakeRuntime.Tests.PcPsychoNativeProgramFilmChecks.Run(args[1], args[2], args[3], args[4]);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 3 && args[0] == "--effect-presentation-services-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier native callback checks.");
    try
    {
        var result = PcEffectPresentationServicesChecks.Run(File.ReadAllBytes(args[1]), args[2] + ".resources.json");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--psycho-native-program-tick-only")
{
    var result = DbzLotss.RemakeRuntime.Tests.PcPsychoNativeProgramTickChecks.Run(args[1], args[2], args[3], args[4], args[5]);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 2 && args[0] == "--effect-mode0-raster-only")
{
    if (File.Exists(args[1])) throw new IOException("Preserve earlier native raster checks.");
    try
    {
        var result = PcEffectMode0RendererChecks.Run();
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[1], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[1], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--effect-outer-drawing-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier native drawing checks.");
    try
    {
        var result = PcEffectOuterDrawingChecks.Run(File.ReadAllBytes(args[1]));
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--effect-impact-golden-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier native impact checks.");
    try
    {
        var result = PcEffectImpactAnimationChecks.Run(File.ReadAllBytes(args[1]), args[2] + ".resources.json");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--effect-actor-graphics-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier native actor graphics checks.");
    try
    {
        var result = PcEffectActorGraphicsChecks.Run(File.ReadAllBytes(args[1]), args[2] + ".resources.json");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--effect-palette-golden-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve previous native palette golden checks.");
    try
    {
        var result = PcEffectPaletteAnimationChecks.Run(File.ReadAllBytes(args[1]), args[2], args[3], args[4] + ".resources.json");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[4], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 9 && args[0] == "--psycho-beam-body-only")
{
    if (File.Exists(args[8])) throw new IOException("Preserve previous Psycho body checks.");
    try
    {
        using var psychoBodyContent = new PcContent(args[1]);
        var result = PcOrdinaryBarrageBindingChecks.RunPsychoBody(psychoBodyContent, File.ReadAllBytes(args[2]),
            args[1], args[3], args[4], args[5], args[6], args[7], args[8] + ".saves");
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[8], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[8], JsonSerializer.Serialize(new { Passed = false,
            Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--psycho-time-freeze-regression")
{
    if (File.Exists(args[5])) throw new IOException("Preserve previous Time Freeze compatibility evidence.");
    try
    {
        var result = PcPsychoTimeFreezeRegressionChecks.Run(args[1], args[2], args[3], args[4]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[5], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 3 && args[0] == "--psycho-beam-playback-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve previous public Psycho checks.");
    try
    {
        var result = PcPsychoBeamPlaybackChecks.Run(args[1]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[2], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 6 && args[0] == "--psycho-beam-indexed-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve previous Psycho indexed checks.");
    try
    {
        using var indexedPsychoContent = new PcContent(args[1]);
        var result = PcPsychoBeamIndexedChecks.Run(indexedPsychoContent, args[1], args[2], args[3], args[4]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[5], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[5], JsonSerializer.Serialize(new { Passed = false, Error = error.Message, Stack = error.StackTrace }));
        throw;
    }
    return;
}

if (args.Length == 5 && args[0] == "--psycho-beam-components-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve previous Psycho component checks.");
    try
    {
        using var psychoContent = new PcContent(args[1]);
        var result = PcPsychoBeamComponentChecks.Run(psychoContent, args[1], args[2], args[3]);
        var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(args[4], json);
        Console.WriteLine(json);
    }
    catch (Exception error)
    {
        File.WriteAllText(args[4], JsonSerializer.Serialize(new
        {
            Passed = false, Stage = "PsychoBeamComponentComposition", Error = error.Message,
            Stack = error.StackTrace, RuntimeOwnerConnected = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        throw;
    }
    return;
}

if (args.Length == 4 && args[0] == "--grouped-explosion-body-witness")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier grouped body-witness results.");
    using var bodyExplosionContent = new PcContent(args[1]);
    var bodyExplosion = PcGroupedExplosionBodyChecks.Run(bodyExplosionContent, args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(bodyExplosion, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 3 && args[0] == "--grouped-explosion-broad-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier broad grouped reports.");
    var broadResult = PcGroupedExplosionBroadPlaybackChecks.Run(args[1]);
    File.WriteAllText(args[2], JsonSerializer.Serialize(broadResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--chapter-defeat-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier chapter defeat reports.");
    using var chapterContent = new PcContent(args[1]);
    var chapterResult = PcChapterDefeatChecks.Run(chapterContent, File.ReadAllBytes(args[2]), args[3], args[4]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(chapterResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 3 && args[0] == "--grouped-explosion-reuse-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier grouped reuse reports.");
    using var reuseContent = new PcContent(args[1]);
    var reuseResult = PcGroupedExplosionReuseChecks.Run(reuseContent);
    File.WriteAllText(args[2], JsonSerializer.Serialize(reuseResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 7 && args[0] == "--export-psycho-beam")
{
    if (File.Exists(args[6])) throw new IOException("Preserve earlier Psycho Beam fixture reports.");
    using var psychoContent = new PcContent(args[1]);
    var psychoFixture = PcPsychoBeamFixtureChecks.Run(psychoContent, args[2], args[3],
        int.Parse(args[4]), bool.Parse(args[5]));
    File.WriteAllText(args[6], JsonSerializer.Serialize(psychoFixture, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--map22-defeat-only")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier required-survivor reports.");
    using var map22Content = new PcContent(args[1]);
    var map22Result = PcMap22DefeatChecks.Run(map22Content, File.ReadAllBytes(args[2]), args[3], args[4]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(map22Result, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 3 && args[0] == "--grouped-explosion-playback-only")
{
    if (File.Exists(args[2])) throw new IOException("Preserve earlier grouped playback reports.");
    var groupedPlayback = PcGroupedExplosionPlaybackChecks.Run(args[1]);
    File.WriteAllText(args[2], JsonSerializer.Serialize(groupedPlayback, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--grouped-explosion-indexed-clocks")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier grouped indexed-clock results.");
    using var indexedExplosionContent = new PcContent(args[1]);
    var indexedExplosion = PcGroupedExplosionIndexedChecks.Run(indexedExplosionContent,
        args[1], args[2], args[3], args[4]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(indexedExplosion, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 5 && args[0] == "--grouped-explosion-components-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier grouped component reports.");
    using var groupedContent = new PcContent(args[1]);
    var groupedResult = PcGroupedExplosionComponentChecks.Run(groupedContent, args[1], args[2], args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(groupedResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--grouped-explosion-fixture")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier grouped explosion fixture results.");
    using var explosionContent = new PcContent(args[1]);
    var explosionFixture = PcGroupedExplosionFixtureChecks.Run(explosionContent,
        args[2] == "-" ? null : args[2], args[3], ushort.Parse(args[5]));
    File.WriteAllText(args[4], JsonSerializer.Serialize(explosionFixture, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 4 && args[0] == "--skill-palette-bank-storage-checks")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier palette-bank compatibility reports.");
    var paletteBankCompatibility = PcSkillPaletteBankStorageChecks.Run(args[1], args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(paletteBankCompatibility, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 2 && args[0] == "--skill-palette-bank-codec-checks")
{
    if (File.Exists(args[1])) throw new IOException("Preserve earlier palette-bank codec reports.");
    File.WriteAllText(args[1], JsonSerializer.Serialize(PcSkillPaletteBankMalformedChecks.Run(), new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 5 && args[0] == "--battle-completion-clock-only")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier completion-clock results.");
    using var completionContent = new PcContent(args[1]);
    var completionResult = PcBattleCompletionClockChecks.Run(completionContent, args[2], args[3]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(completionResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--modern-indexed-skills-native")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier modern indexed qualification reports.");
    using var modernContent = new PcContent(args[1]);
    var modernResult = PcOrdinaryBarrageBindingChecks.RunModernIndexed(modernContent,
        File.ReadAllBytes(args[2]), args[3], args[4]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(modernResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 11 && args[0] == "--ss-goku-barrage-phase-checks")
{
    var phaseOutputs = new[] { args[9] + ".palettes.json", args[9] + ".geometry.json", args[10] + ".palettes.json", args[10] + ".geometry.json" };
    if (phaseOutputs.Any(File.Exists)) throw new IOException("Preserve previous barrage phase reports.");
    using var phaseContent = new PcContent(args[1]);
    var phaseRom = File.ReadAllBytes(args[2]);
    string phaseContentHash;
    using (var phaseInput = File.OpenRead(args[1])) phaseContentHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(phaseInput));
    foreach (var phaseCase in new[] { (Packet: args[3], Source: args[4], Native: args[5], Output: args[9]), (Packet: args[6], Source: args[7], Native: args[8], Output: args[10]) })
    {
        using var phaseProof = JsonDocument.Parse(File.ReadAllBytes(phaseCase.Native));
        var phaseNative = phaseProof.RootElement;
        if (!phaseNative.GetProperty("Passed").GetBoolean() || phaseNative.GetProperty("ContentSha256").GetString() != phaseContentHash ||
            phaseNative.GetProperty("NativeContextSha256").GetString() != Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(phaseCase.Packet))) ||
            phaseNative.GetProperty("SourceProofSha256").GetString() != Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(phaseCase.Source))))
            throw new InvalidDataException("Existing native qualification differs from these phase-check inputs.");
        var phaseTables = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanPaletteTables(phaseContent, phaseRom, phaseCase.Packet, phaseCase.Source, args[1]);
        File.WriteAllText(phaseCase.Output + ".palettes.json", JsonSerializer.Serialize(phaseTables, new JsonSerializerOptions { WriteIndented = true }));
        var phaseGeometry = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanGeometryMatrix(phaseContent, phaseRom, phaseCase.Packet, phaseCase.Source, args[1] + ".palettes.json", args[1]);
        File.WriteAllText(phaseCase.Output + ".geometry.json", JsonSerializer.Serialize(phaseGeometry, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Verified barrage phases " + Path.GetFileName(phaseCase.Packet));
    }
    return;
}

if (args.Length == 11 && args[0] == "--ss-goku-barrage-indexed-checks")
{
    var indexedReports = new[] { args[8], args[8] + ".palettes.json", args[9], args[9] + ".palettes.json", args[8] + ".geometry.json", args[9] + ".geometry.json", args[10] };
    if (indexedReports.Any(File.Exists)) throw new IOException("Preserve previous indexed barrage reports.");
    using var indexedContent = new PcContent(args[1]);
    var indexedRom = File.ReadAllBytes(args[3]);
    var indexedRetention = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanPaletteRetention(indexedContent, args[2], args[1]);
    File.WriteAllText(args[10], JsonSerializer.Serialize(indexedRetention, new JsonSerializerOptions { WriteIndented = true }));
    foreach (var indexedCase in new[] { (Packet: args[4], Source: args[5], Report: args[8]), (Packet: args[6], Source: args[7], Report: args[9]) })
    {
        var indexedNative = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanBarrage(indexedContent, indexedRom,
            indexedCase.Packet, indexedCase.Source, args[1]);
        File.WriteAllText(indexedCase.Report, JsonSerializer.Serialize(indexedNative, new JsonSerializerOptions { WriteIndented = true }));
        var indexedTables = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanPaletteTables(indexedContent, indexedRom,
            indexedCase.Packet, indexedCase.Source, args[1]);
        File.WriteAllText(indexedCase.Report + ".palettes.json", JsonSerializer.Serialize(indexedTables, new JsonSerializerOptions { WriteIndented = true }));
        var indexedGeometry = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanGeometryMatrix(indexedContent, indexedRom,
            indexedCase.Packet, indexedCase.Source, args[1] + ".palettes.json", args[1]);
        File.WriteAllText(indexedCase.Report + ".geometry.json", JsonSerializer.Serialize(indexedGeometry, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Verified indexed barrage " + Path.GetFileName(indexedCase.Packet));
    }
    return;
}

if (args.Length == 9 && args[0] == "--ss-goku-barrage-native-pair")
{
    if (File.Exists(args[7]) || File.Exists(args[8]))
        throw new IOException("Preserve earlier Super Saiyan barrage native reports.");
    using var superBarrageContent = new PcContent(args[1]);
    var superBarrageRom = File.ReadAllBytes(args[2]);
    foreach (var (superPacket, superSource, superReport) in new[] { (args[3], args[4], args[7]), (args[5], args[6], args[8]) })
    {
        var superBarrageResult = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanBarrage(superBarrageContent,
            superBarrageRom, superPacket, superSource, args[1]);
        File.WriteAllText(superReport, JsonSerializer.Serialize(superBarrageResult, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine("Verified native barrage " + Path.GetFileName(superPacket));
    }
    return;
}

if (args.Length == 6 && args[0] == "--ss-goku-barrage-native")
{
    if (File.Exists(args[5])) throw new IOException("Preserve earlier Super Saiyan barrage native reports.");
    using var superBarrageContent = new PcContent(args[1]);
    var superBarrageResult = PcOrdinaryBarrageBindingChecks.RunSuperSaiyanBarrage(superBarrageContent,
        File.ReadAllBytes(args[2]), args[3], args[4], args[1]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(superBarrageResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 6 && args[0] == "--ss-goku-barrage-public-pair")
{
    if (File.Exists(args[4]) || File.Exists(args[5]))
        throw new IOException("Preserve earlier Super Saiyan barrage public reports.");
    using var superBarrageContent = new PcContent(args[1]);
    var superBarrageNormal = PcSuperSaiyanBarragePlaybackChecks.Run(superBarrageContent, args[2]);
    File.WriteAllText(args[4], JsonSerializer.Serialize(superBarrageNormal, new JsonSerializerOptions { WriteIndented = true }));
    if (!JsonSerializer.SerializeToElement(superBarrageNormal).GetProperty("Passed").GetBoolean())
        throw new InvalidOperationException("The normal Super Saiyan barrage remains unconnected.");
    var superBarrageCharged = PcSuperSaiyanBarragePulseChecks.Run(superBarrageContent, args[3]);
    File.WriteAllText(args[5], JsonSerializer.Serialize(superBarrageCharged, new JsonSerializerOptions { WriteIndented = true }));
    if (!JsonSerializer.SerializeToElement(superBarrageCharged).GetProperty("Passed").GetBoolean())
        throw new InvalidOperationException("The charged Super Saiyan barrage remains unconnected.");
    return;
}

if (args.Length == 4 && args[0] == "--ss-goku-barrage-public")
{
    if (File.Exists(args[3])) throw new IOException("Preserve earlier Super Saiyan barrage playback reports.");
    using var superBarrageContent = new PcContent(args[1]);
    var superBarrageResult = PcSuperSaiyanBarragePlaybackChecks.Run(superBarrageContent, args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(superBarrageResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 5 && args[0] == "--export-super-saiyan-barrage-charged")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier charged SS Goku barrage reports.");
    using var fixtureContent = new PcContent(args[1]);
    var fixtureResult = PcSuperSaiyanBarrageFixtureChecks.RunCharged(fixtureContent, args[2], args[3]);
    var fixtureReport = Path.GetFullPath(args[4]);
    Directory.CreateDirectory(Path.GetDirectoryName(fixtureReport)!);
    File.WriteAllText(fixtureReport, JsonSerializer.Serialize(fixtureResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 5 && args[0] == "--export-super-saiyan-barrage")
{
    if (File.Exists(args[4])) throw new IOException("Preserve earlier SS Goku barrage fixture reports.");
    using var fixtureContent = new PcContent(args[1]);
    var fixtureResult = PcSuperSaiyanBarrageFixtureChecks.Run(fixtureContent, args[2], args[3]);
    var fixtureReport = Path.GetFullPath(args[4]);
    Directory.CreateDirectory(Path.GetDirectoryName(fixtureReport)!);
    File.WriteAllText(fixtureReport, JsonSerializer.Serialize(fixtureResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 4 && args[0] == "--syougekiha-playback-only")
{
    using var playbackContent = new PcContent(args[1]);
    var playbackResult = PcSyougekihaPlaybackChecks.Run(playbackContent, args[2]);
    var playbackReport = Path.GetFullPath(args[3]);
    Directory.CreateDirectory(Path.GetDirectoryName(playbackReport)!);
    File.WriteAllText(playbackReport, JsonSerializer.Serialize(playbackResult, new JsonSerializerOptions { WriteIndented = true }));
    return;
}

if (args.Length == 7 && args[0] == "--syougekiha-vegeta-components-only")
{
    if (File.Exists(args[6]))
        throw new IOException("Preserve earlier Vegeta native comparisons.");
    using var vegetaContent = new PcContent(args[1]);
    var result = PcOrdinaryBarrageBindingChecks.RunSyougekihaVegeta(vegetaContent,
        File.ReadAllBytes(args[2]), args[3], args[4], args[5]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[6], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 8 && args[0] == "--syougekiha-reuse-only")
{
    if (File.Exists(args[7]))
        throw new IOException("Preserve earlier Super Saiyan native comparisons.");
    using var reuseContent = new PcContent(args[1]);
    var result = PcOrdinaryBarrageBindingChecks.RunSyougekihaReuse(reuseContent,
        File.ReadAllBytes(args[2]), args[3], args[4], args[5], args[6]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[7], json);
    Console.WriteLine(json);
    return;
}

if (args.Length == 6 && args[0] == "--export-syougekiha-alternate")
{
    if (File.Exists(args[5]))
        throw new IOException("Preserve earlier alternate shockwave fixtures.");
    using var alternateContent = new PcContent(args[1]);
    var result = PcSyougekihaAlternateFixtureChecks.Run(alternateContent, args[2], int.Parse(args[3]), args[4]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[5], json);
    Console.WriteLine(json);
    return;
}

if (args.Length == 7 && args[0] == "--syougekiha-components-only")
{
    if (File.Exists(args[6]))
        throw new IOException("Preserve earlier shockwave native comparisons.");
    using var shockwaveContent = new PcContent(args[1]);
    var result = PcOrdinaryBarrageBindingChecks.RunSyougekiha(shockwaveContent,
        File.ReadAllBytes(args[2]), args[3], args[4], args[5]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[6], json);
    Console.WriteLine(json);
    return;
}

if (args.Length == 5 && args[0] == "--export-syougekiha")
{
    if (File.Exists(args[4]))
        throw new IOException("Preserve earlier shockwave fixture results.");
    using var shockwaveContent = new PcContent(args[1]);
    var result = PcSyougekihaFixtureChecks.Run(shockwaveContent, args[2], args[3]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[4], json);
    Console.WriteLine(json);
    return;
}

if ((args.Length == 4 || args.Length == 5 && args[4] == "--baseline") &&
    args[0] == "--barrage-clock-only")
{
    if (File.Exists(args[3]))
        throw new IOException("Preserve earlier palette-clock results.");
    using var clockContent = new PcContent(args[1]);
    var baseline = args.Length == 5;
    var result = PcBarrageClockChecks.Run(clockContent, args[2], baseline);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[3], json);
    Console.WriteLine(json);
    if (!baseline && !JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())
        throw new InvalidOperationException("The palette owner captured the resettable clock.");
    return;
}

if (args.Length == 5 && args[0] == "--export-namek-beam")
{
    if (File.Exists(args[4]))
        throw new IOException("Preserve earlier Namek beam results.");
    using var beamContent = new PcContent(args[1]);
    var result = PcNamekBeamFixtureChecks.Run(beamContent, args[2], args[3]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[4], json);
    Console.WriteLine(json);
    return;
}
if ((args.Length == 5 || args.Length == 6 && args[5] == "--baseline") &&
    args[0] == "--piccolo-trainer-save-only")
{
    if (File.Exists(args[4]))
        throw new IOException("Preserve earlier Piccolo trainer results.");
    using var trainerContent = new PcContent(args[1]);
    var result = PcPiccoloTrainerSaveChecks.Run(trainerContent, args[2], args[3], args.Length == 6);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[4], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 4 && args[0] == "--final-support-history-only")
{
    if (File.Exists(args[3]))
        throw new IOException("Preserve earlier final support displacement results.");
    using var displacementContent = new PcContent(args[1]);
    var result = PcFinalSupportHistoryChecks.Run(displacementContent, args[2]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[3], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 4 && args[0] == "--vegeta-ssj-reset-only")
{
    if (File.Exists(args[3]))
        throw new IOException("Preserve earlier Vegeta support regression results.");
    using var supportContent = new PcContent(args[1]);
    var result = PcVegetaSuperSaiyanResetChecks.Run(supportContent, args[2]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[3], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 6 && args[0] == "--nail-warning-only")
{
    if (File.Exists(args[4]))
        throw new IOException("Preserve earlier Nail warning results.");
    using var warningContent = new PcContent(args[1]);
    var baseline = args[5] == "--baseline";
    var result = PcNailWarningChecks.Run(warningContent, args[2], args[3],
        baseline, baseline ? null : args[5]);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[4], json);
    Console.WriteLine(json);
    return;
}
if ((args.Length == 5 || args.Length == 6 && args[5] == "--baseline") &&
    args[0] == "--nail-support-only")
{
    if (File.Exists(args[4]))
        throw new IOException("Preserve earlier Nail support test results.");
    using var nailContent = new PcContent(args[1]);
    var result = PcNailSupportChecks.Run(nailContent, args[2], args[3], args.Length == 6);
    var json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    File.WriteAllText(args[4], json);
    Console.WriteLine(json);
    return;
}
if (args.Length == 4 && args[0] == "--second-ending-scroll-only")
{
    if (File.Exists(args[3]))
        throw new IOException("Preserve earlier second ending test results.");
    using var endingContent = new PcContent(args[1]);
    var checks = PcSecondEndingChecks.RunScrollRestore(endingContent, args[2]);
    File.WriteAllText(args[3], JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    foreach (var check in checks)
        Console.WriteLine(check);
    return;
}
if(args.Length==9&&args[0]=="--time-freeze-playback-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve connected Time Freeze playback evidence.");
    try{using var c=new PcContent(args[1][..^".time-freeze-tracks.json".Length]);var result=PcTimeFreezePlaybackChecks.Run(c,args[1],args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--export-time-freeze-vegeta")
{
    if(File.Exists(args[4]))throw new IOException("Preserve alternate Time Freeze fixture evidence.");
    try{using var c=new PcContent(args[1]);var result=PcTimeFreezeVegetaFixtureChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--time-freeze-vegeta-components-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve alternate Time Freeze component evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageBindingChecks.RunTimeFreezeVegetaComponents(c,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--time-freeze-components-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve Time Freeze component evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageBindingChecks.RunTimeFreezeComponents(c,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--export-time-freeze")
{
    if(File.Exists(args[4]))throw new IOException("Preserve Time Freeze fixture evidence.");
    try{using var c=new PcContent(args[1]);var result=PcTimeFreezeFixtureChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--ordinary-barrage-connected-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve connected ordinary barrage evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageConnectedDataChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==8&&args[0]=="--ordinary-barrage-legacy14339-only")
{
    if(File.Exists(args[7]))throw new IOException("Preserve legacy ordinary barrage evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageLegacy14339Checks.Run(c,args[2],args[3],args[4],args[5],args[6]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[7],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[7],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==10&&args[0]=="--ordinary-barrage-aliases-only")
{
    if(File.Exists(args[9]))throw new IOException("Preserve ordinary barrage alias evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageAliasChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7],args[8]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[9],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[9],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==10&&args[0]=="--ordinary-barrage-playback-only")
{
    if(File.Exists(args[9]))throw new IOException("Preserve ordinary barrage public playback evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarragePlaybackChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7],args[8]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[9],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[9],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--ordinary-barrage-additional-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve additional ordinary barrage binding evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageBindingChecks.RunAdditional(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--ki-contact-trace")
{
    if(File.Exists(args[4]))throw new IOException("Preserve Ki trace evidence.");
    try{using var c=new PcContent(args[1]);var result=PcKiContactTraceChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--charged-beam-playback-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier charged playback results.");
    using var chargedPlaybackContent=new PcContent(args[1]);
    var chargedPlaybackReport=PcChargedBeamPlaybackChecks.Run(chargedPlaybackContent,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(chargedPlaybackReport,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(chargedPlaybackReport));
    return;
}
if(args.Length==8&&args[0]=="--ordinary-beam-pulse-components-only")
{
    if(File.Exists(args[7]))throw new IOException("Preserve earlier pulse component results.");
    using var pulseComponentContent=new PcContent(args[1]);
    var pulseComponentReport=PcOrdinaryBarrageBindingChecks.RunPulse(pulseComponentContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);
    File.WriteAllText(args[7],JsonSerializer.Serialize(pulseComponentReport,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(pulseComponentReport));
    return;
}
if(args.Length==3&&args[0]=="--actor-palette-micro-only")
{
    if(File.Exists(args[2]))throw new IOException("Preserve earlier palette microcheck results.");
    var paletteMicroJson=PcActorPalettePulseChecks.Run(File.ReadAllBytes(args[1]));
    File.WriteAllText(args[2],paletteMicroJson);
    Console.WriteLine(paletteMicroJson);
    return;
}
if(args.Length==5&&args[0]=="--export-charged-beam")
{
    if(File.Exists(args[4]))throw new IOException("Preserve earlier charged-beam fixture results.");
    using var chargedFixtureContent=new PcContent(args[1]);
    var chargedFixtureReport=PcChargedBeamFixtureChecks.Run(chargedFixtureContent,args[2],args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(chargedFixtureReport,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(chargedFixtureReport));
    return;
}
if(args.Length==4&&args[0]=="--ordinary-beam-playback-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve earlier beam playback results.");
    using var selectedBeamContent=new PcContent(args[1]);
    var selectedBeamReport=PcSelectedBeamPlaybackChecks.Run(selectedBeamContent,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(selectedBeamReport,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(selectedBeamReport));
    return;
}
if(args.Length==8&&args[0]=="--ordinary-beam-components-only")
{
    if(File.Exists(args[7]))throw new IOException("Preserve earlier beam component results.");
    using var beamComponentContent=new PcContent(args[1]);
    var beamComponentReport=PcOrdinaryBarrageBindingChecks.RunBeam(beamComponentContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);
    File.WriteAllText(args[7],JsonSerializer.Serialize(beamComponentReport,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine(JsonSerializer.Serialize(beamComponentReport));
    return;
}
if(args.Length==7&&args[0]=="--ordinary-barrage-components-only")
{
    if(File.Exists(args[6]))throw new IOException("Preserve ordinary barrage binding evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryBarrageBindingChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4],args[5]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[6],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[6],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--export-namek-barrage")
{
    if(File.Exists(args[3]))throw new IOException("Preserve Namek barrage fixture evidence.");
    try{using var c=new PcContent(args[1]);var result=PcNamekBarrageFixtureChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--grouped-ki-baseline")
{
    if(File.Exists(args[3]))throw new IOException("Preserve grouped Ki baseline evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGroupedKiChecks.Baseline(c,args[2]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--grouped-ki-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve grouped Ki native evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGroupedKiChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--copy-presentation-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve prior native Copy movie evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCopyPresentationChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--export-copy-presentation")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Copy presentation fixture evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCopyPresentationFixtureChecks.Run(c,args[2]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--normal-menu-baseline")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior normal-menu baseline.");
    try{using var c=new PcContent(args[1]);var result=PcNormalMenuSkillChecks.Baseline(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--normal-menu-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve prior normal-menu native evidence.");
    try{using var c=new PcContent(args[1]);var result=PcNormalMenuSkillChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--export-grouped-ki")
{
    if(File.Exists(args[3]))throw new IOException("Preserve grouped Ki fixture evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGroupedKiFixture.Export(c,args[2]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--cave-gameplay-only")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior cave regression evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCaveGameplayChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--export-normal-menu-raditz")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior assisted Raditz fixture evidence.");
    try
    {
        using var menuContent=new PcContent(args[1]);
        var result=PcNormalMenuSkillFixture.Export(menuContent,args[2]);
        var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(args[3],json);Console.WriteLine(json);
    }
    catch(Exception ex)
    {
        File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;
    }
    return;
}

if((args.Length==8||args.Length==9)&&args[0]=="--moon-postfusion-only")
{
    if(File.Exists(args[7]))throw new IOException("Preserve prior exact-checkpoint Moon evidence.");
    if(args.Length==9&&args[8]!="--baseline")throw new ArgumentException("Unknown Moon baseline option.");
    try{using var c=new PcContent(args[1]);var result=PcMoonPostfusionPresentationChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args.Length==9);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[7],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[7],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--giant-run-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior giant Run evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantRunChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==8&&args[0]=="--moon-physical-only")
{
    if(File.Exists(args[7]))throw new IOException("Preserve prior Moon physical evidence.");
    try{using var c=new PcContent(args[1]);var result=PcMoonPhysicalChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[7],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[7],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-copy-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior captured Copy evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedCopyChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--first-map-defeat-only")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior first-map defeat evidence.");
    try{using var c=new PcContent(args[1]);var result=PcFirstMapDefeatChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-defense-boost-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior captured defense-boost evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedDefenseBoostChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if((args.Length==4||args.Length==5)&&args[0]=="--native-campaign-reviewed-ancestor1306")
{
    using var c=new PcContent(args[1]);
    var result=PcNativeCampaignRouteChecks.RunReviewedAncestor1306Retry(c,args[2],args[3],args.Length==5?int.Parse(args[4]):10000);
    var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine(json);
    var status=JsonSerializer.SerializeToElement(result).GetProperty("Status").GetString();
    if(status is "StoppedDefeat" or "StoppedFailure" or "SourceInvalidRequiredSurvivor")Environment.ExitCode=1;return;
}
if((args.Length==4||args.Length==5)&&args[0]=="--native-campaign-reviewed-latest14278")
{
    using var c=new PcContent(args[1]);
    var result=PcNativeCampaignRouteChecks.RunReviewedLatest14278Continuation(c,args[2],args[3],args.Length==5?int.Parse(args[4]):10000);
    var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine(json);
    var status=JsonSerializer.SerializeToElement(result).GetProperty("Status").GetString();
    if(status is "StoppedDefeat" or "StoppedFailure" or "SourceInvalidRequiredSurvivor")Environment.ExitCode=1;return;
}
if((args.Length==6||args.Length==7)&&args[0]=="--native-campaign-reviewed-latest")
{
    using var c=new PcContent(args[1]);
    var result=PcNativeCampaignRouteChecks.RunReviewedLatestContinuation(c,args[2],args[3],args[4],args[5],args.Length==7?int.Parse(args[6]):10000);
    var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine(json);
    var status=JsonSerializer.SerializeToElement(result).GetProperty("Status").GetString();
    if(status is "StoppedDefeat" or "StoppedFailure" or "SourceInvalidRequiredSurvivor")Environment.ExitCode=1;return;
}
if((args.Length==3||args.Length==4)&&args[0]=="--native-campaign-route")
{
    using var c=new PcContent(args[1]);var result=PcNativeCampaignRouteChecks.Run(c,args[2],args.Length==4?int.Parse(args[3]):10000);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});Console.WriteLine(json);
    var status=JsonSerializer.SerializeToElement(result).GetProperty("Status").GetString();if(status is "StoppedDefeat" or "StoppedFailure" or "SourceInvalidRequiredSurvivor")Environment.ExitCode=1;return;
}
if(args.Length==9&&args[0]=="--moon-transformation-only")
{
    if(File.Exists(args[8]))throw new IOException("Preserve prior Moon transformation evidence.");
    try{using var c=new PcContent(args[1]);var result=PcMoonPresentationChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[8],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[8],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-acid-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior captured Acid evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedAcidChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--field-flight-clearance-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior field flight evidence.");
    try{using var c=new PcContent(args[1]);var result=PcFieldFlightClearanceChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--captured-menu-batch-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior captured-menu batch evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedMenuBatchChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-fver2-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior captured F.ver2 evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedFver2Checks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--crank-music-only")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior crank music evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCrankMusicChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==7&&args[0]=="--giant-party-allies-only")
{
    if(File.Exists(args[6]))throw new IOException("Preserve prior surviving-allies evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantPartyAlliesChecks.Run(c,args[2],args[3],args[4],args[5]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[6],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[6],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--dragonball-pickup-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Dragon Ball pickup evidence.");
    try{using var c=new PcContent(args[1]);var result=PcDragonBallPickupChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-lu-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior captured-Lu evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCapturedLuChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--giant-story-forms-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior earned-form giant evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantStoryFormsChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==7&&args[0]=="--giant-physical-backdrop-only")
{
    if(File.Exists(args[6]))throw new IOException("Preserve prior giant backdrop evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantPhysicalChecks.Run(c,args[2],args[3],args[4],args[5]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[6],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[6],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--victory-cleanup-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior victory cleanup evidence.");
    try{using var c=new PcContent(args[1]);var result=PcOrdinaryVictoryCleanupChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--run-cleanup-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Run cleanup evidence.");
    try{using var c=new PcContent(args[1]);var result=PcPlayerRunCleanupChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);if(!JsonSerializer.SerializeToElement(result).GetProperty("Passed").GetBoolean())Environment.ExitCode=1;}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--solar-flare-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior Solar Flare evidence.");
    try{using var c=new PcContent(args[1]);var result=PcSolarFlareChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--giant-arena-only")
{
    if(File.Exists(args[4]))throw new IOException("Preserve prior physical arena evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantPhysicalArenaChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--check-pre-arrival-exp")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcPreArrivalExperienceChecks.Run(c,args[2],args[3]=="baseline")));return;
}
if(args.Length==3&&args[0]=="--check-reward-portrait-controls")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcRewardPortraitControls.Run(c,args[2])));return;
}

if(args.Length==4&&args[0]=="--check-live-training-caption-layout")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    Console.WriteLine(JsonSerializer.Serialize(PcLiveTrainingCaptionChecks.Run(c,args[2],args[3]=="baseline")));return;
}

if(args.Length==5&&args[0]=="--check-training-caption-layout")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcTrainingCaptionLayoutChecks.Run(c,args[2],args[4]=="require-fit");
    File.WriteAllText(args[3],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==5&&args[0]=="--compare-piccolo-move-samples")
{
    var result=DbzLotss.RemakeRuntime.Tests.PcPiccoloMoveReferenceChecks.Run(File.ReadAllBytes(args[1]),args[2],args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==5&&args[0]=="--piccolo-source-motion")
{
    using var save=JsonDocument.Parse(File.ReadAllText(args[2]));var battle=save.RootElement.GetProperty("Battle");
    var ev=battle.GetProperty("Presentation").GetProperty("Event").GetInt32();
    var r=JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(battle.GetProperty("NativeSkills").GetProperty(ev.ToString()).GetRawText())!;
    var target=r.Enemies.Single(e=>e.Index==r.Enemy).Record.CardId;
    var proof=DbzLotss.RemakeDataCompiler.PcPiccoloVisualReference.Physical(File.ReadAllBytes(args[1]),r.Effect,r.Result.Hits==0?0:r.Result.Rank+1,r.EnemyAttacks,false,target,r.Result,true);
    Directory.CreateDirectory(args[3]);for(var i=0;i<proof.Frames;i+=15)File.WriteAllBytes(Path.Combine(args[3],$"source-{i:D4}.arena.rgba"),proof.Pictures[i]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=true,proof.Frames,proof.Hashes,Scope="Isolated source effect entry; retained header/camera continuity is not reconstructed.",CompleteMovieAcceptance=false}));return;
}

if(args.Length==5&&args[0]=="--check-piccolo-boss-moves")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcPiccoloBossVisualChecks.Run(c,args[2],args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length is 6 or 7&&args[0]=="--audit-piccolo-scenes")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcPiccoloSceneAudit.Run(c,args[2],args[3],args[4],args.Length==7?File.ReadAllBytes(args[6]):null);
    File.WriteAllText(args[5],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==4&&args[0]=="--check-piccolo-introduction")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcPiccoloIntroductionChecks.Run(c,args[2]);
    File.WriteAllText(args[3],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==5&&args[0]=="--check-gravity-characters")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcGravityCharacterChecks.Run(c,args[2],args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==5&&args[0]=="--check-gravity-portrait")
{
    using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcGravityPortraitChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==5&&args[0]=="--check-gravity-planning")
{
    using var gravityPlanningContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var result=DbzLotss.RemakeRuntime.Tests.PcGravityPlanningChecks.Run(gravityPlanningContent,File.ReadAllBytes(args[2]),args[3]);
    File.WriteAllText(args[4],JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return;
}

if(args.Length==6&&args[0]=="--gravity-training-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior Gravity presentation evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGravityTrainingPresentationChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}

if(args.Length==4&&args[0]=="--training-rules-only")
{
    using var c=new PcContent(args[1]);var rom=File.ReadAllBytes(args[2]);var trainingRuleResults=new List<string>();trainingRuleResults.AddRange(PcKingKaiChecks.Run(c,rom));trainingRuleResults.AddRange(PcPiccoloTrainingChecks.Run(c,rom));trainingRuleResults.AddRange(PcGravityTrainingChecks.Run(c,rom));
    File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=true,Results=trainingRuleResults},new JsonSerializerOptions{WriteIndented=true}));return;
}
if(args.Length==5&&args[0]=="--training-hud-only")
{
    using var c=new PcContent(args[1]);var g=PcSession.LoadSave(c,File.ReadAllText(args[3]));var original=DbzLotss.RemakeDataCompiler.PcTrainingHandReference.Gauge(File.ReadAllBytes(args[2]),g.BattleHud.Enemies[0].Hp,g.BattleHud.Enemies[0].MaxHp);var selection=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);var actual=PcBattleUiRenderer.Render(g,selection,"Planet Gravity dealt 3 damage.");var expected=new byte[actual.Length];PcBattleUiRenderer.Rasterize(c.Data.BattleUi!,original,expected,0x58,40,166,mode0:true);
    var count=0;for(var y=183;y<191;y++)for(var x=152;x<184;x++){var at=(y*256+x)*4;if(expected[at+3]!=0){if(!actual.AsSpan(at,4).SequenceEqual(expected.AsSpan(at,4)))throw new InvalidDataException("Training planet HP differs from original gauge pixels.");count++;}}
    if(!c.Data.BattleUi!.RightPortraits.ContainsKey(85))throw new InvalidDataException("Missing original planet portrait.");File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=true,ExactOriginalOpaqueGaugePixels=count,PlanetPortrait=85,SourceHp=g.BattleHud.Enemies[0].Hp,SourceMaxHp=g.BattleHud.Enemies[0].MaxHp,NoCharacterEdits=true}));return;
}
if(args.Length==4&&args[0]=="--training-hand-only")
{
    var folder=Path.GetDirectoryName(Path.GetFullPath(args[3]))!;Directory.CreateDirectory(folder);
    try{using var c=new PcContent(args[1]);var result=PcTrainingHandChecks.Run(c,File.ReadAllBytes(args[2]),folder);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.ToString()}));throw;}return;
}

if(args.Length==6&&args[0]=="--jump-training-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior Jump presentation evidence.");
    try{using var c=new PcContent(args[1]);var result=PcJumpTrainingPresentationChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--jump-continuation-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior Jump continuation evidence.");
    try{using var c=new PcContent(args[1]);var result=PcJumpTrainingContinuationChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--giant-physical-only")
{
    if(File.Exists(args[5]))throw new IOException("Preserve prior giant physical evidence.");
    try{using var c=new PcContent(args[1]);var result=PcGiantPhysicalChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[5],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[5],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--cartridge-chapters-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior cartridge chapter evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCartridgeChapterChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--cartridge-files-only")
{
    if(File.Exists(args[3]))throw new IOException("Preserve prior cartridge file evidence.");
    try{using var c=new PcContent(args[1]);var result=PcCartridgeFileChecks.Run(c,args[2],args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==3&&args[0]=="--healer-cartridge-only")
{
    try
    {
        var input=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;string F(string key)=>input[key];
        using var c=new PcContent(F("Content"));
        var healer=PcHealerServiceChecks.Run(c,File.ReadAllBytes(F("Rom")));File.WriteAllText(args[2]+".healer.json",JsonSerializer.Serialize(healer));
        var slots=PcCartridgeSlotChecks.Run(File.ReadAllBytes(F("Earth")),File.ReadAllBytes(F("Late")),File.ReadAllBytes(F("Third")));
        var imports=PcCartridgeImportChecks.Run(c,File.ReadAllBytes(F("Rom")),File.ReadAllBytes(F("Earth")),File.ReadAllBytes(F("Late")),File.ReadAllBytes(F("Third")));
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,Healer=healer,CartridgeSlots=slots,CartridgeImports=imports},new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--frieza-fade-only")
{
    try{var input=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;using var c=new PcContent(input["Content"]);var json=JsonSerializer.Serialize(PcFriezaFadeChecks.Run(c,input["Intro271"],input["Audio"],args[2]),new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==3&&args[0]=="--save-files-only")
{
    try{using var c=new PcContent(args[1]);var json=JsonSerializer.Serialize(PcSaveFileChecks.Run(c,args[2]),new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==3&&args[0]=="--cutaway-ending-only")
{
    try
    {
        var input=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;string F(string key)=>input[key];
        using var c=new PcContent(F("Content"));
        var cutaway=PcNamekCutawayAudioChecks.Run(c,F("CutawayRequest"),F("Audio"),args[2]+".cutaway.json");
        var ending=PcEndingAudioChecks.Run(c,F("EndingFirst"),F("EndingOptional"),F("EndingSecond"),F("Audio"),args[2]+".ending.json");
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,Cutaway=cutaway,Ending=ending},new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--namek-cutaway-audio-only")
{
    try{using var c=new PcContent(args[1]);var result=PcNamekCutawayAudioChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--native-command-music-only")
{
    try
    {
        var input=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;
        string F(string key)=>input[key];
        using var c=new PcContent(F("Content"));
        var paralyze=PcCapturedParalyzeBeamChecks.Run(c,File.ReadAllBytes(args[2]));File.WriteAllText(args[3]+".paralyze.json",JsonSerializer.Serialize(paralyze));
        var music=PcFriezaMusicChecks.Run(c,F("Intro271"),F("Legacy"),F("Audio"));File.WriteAllText(args[3]+".music.json",JsonSerializer.Serialize(music));
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,ParalyzeBeam=paralyze,FriezaMusic=music},new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--captured-super-blast-only")
{
    try{using var c=new PcContent(args[1]);var result=PcCapturedSuperBlastChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==6&&args[0]=="--connected-namek-from-checkpoint"&&args[5]=="--test-final-healing")
{
    using var c=new PcContent(args[1]);
    Console.WriteLine(JsonSerializer.Serialize(PcConnectedNamekAcceptanceChecks.Run(c,args[2],args[3],args[4],testFinalHealing:true)));return;
}
if(args.Length==5&&args[0]=="--connected-namek-from-checkpoint")
{
    using var c=new PcContent(args[1]);
    Console.WriteLine(JsonSerializer.Serialize(PcConnectedNamekAcceptanceChecks.Run(c,args[2],args[3],args[4])));return;
}
if(args.Length==4&&args[0]=="--connected-namek-only")
{
    using var c=new PcContent(args[1]);
    Console.WriteLine(JsonSerializer.Serialize(PcConnectedNamekAcceptanceChecks.Run(c,args[2],args[3])));return;
}
if(args.Length==3&&args[0]=="--namek-presentation-finish-only")
{
    try
    {
        var input=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]))!;
        string F(string key)=>input[key];
        using var c=new PcContent(F("Content"));
        var dialogue=PcFriezaCombatDialogueChecks.Run(c,F("Intro271"));File.WriteAllText(args[2]+".dialogue.json",JsonSerializer.Serialize(dialogue));
        var arena=PcFriezaArenaChecks.Run(c,F("Legacy"),F("Third"));File.WriteAllText(args[2]+".arena.json",JsonSerializer.Serialize(arena));
        var ending=PcEndingAudioChecks.Run(c,F("EndingFirst"),F("EndingOptional"),F("EndingSecond"),F("Audio"),args[2]+".ending.json");
        var timed=PcTimedFriezaChecks.Run(c,F("Nail"));File.WriteAllText(args[2]+".timed.json",JsonSerializer.Serialize(timed));
        var import=PcLegacyMap22ImportChecks.Run(c,F("Legacy"));File.WriteAllText(args[2]+".import.json",JsonSerializer.Serialize(import));
        var reinforcement=PcFriezaReinforcementChecks.Run(c,F("SecondForm"),F("ReinforcementMedia"),args[2]+".reinforcement.json");
        var reinforcementAudio=PcFriezaReinforcementAudioChecks.Run(c,args[2]+".reinforcement.json.entry-0.pcsave.json",F("Audio"),args[2]+".reinforcement-audio.json");
        var third=PcThirdFriezaMusicChecks.Run(c,F("Third"),F("ThirdSource"),F("Audio"),args[2]+".third.json");
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,FriezaDialogue=dialogue,FriezaArena=arena,EndingAudio=ending,TimedFrieza=timed,LegacyImport=import,Reinforcement=reinforcement,ReinforcementAudio=reinforcementAudio,ThirdFrieza=third},new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(args[2],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length is 10 or 11&&args[0]=="--native-gameplay-next-only")
{
    try
    {
        using var c=new PcContent(args[1]);
        var timed=args.Length==11?PcTimedFriezaChecks.Run(c,args[10]):null;File.WriteAllText(args[3]+".timed.json",JsonSerializer.Serialize(timed));
        var import=PcLegacyMap22ImportChecks.Run(c,args[4]);File.WriteAllText(args[3]+".import.json",JsonSerializer.Serialize(import));
        var counters=PcFieldEncounterCountChecks.Run(c);File.WriteAllText(args[3]+".counters.json",JsonSerializer.Serialize(counters));
        var reinforcement=PcFriezaReinforcementChecks.Run(c,args[5],args[6],args[3]+".reinforcement.json");
        var audio=PcFriezaReinforcementAudioChecks.Run(c,args[3]+".reinforcement.json.entry-0.pcsave.json",args[7],args[3]+".audio.json");
        var introduction=PcThirdFriezaMusicChecks.Run(c,args[8],args[9],args[7],args[3]+".introduction.json");
        var power=PcCapturedPowerChecks.Run(c,File.ReadAllBytes(args[2]));File.WriteAllText(args[3]+".power.json",JsonSerializer.Serialize(power));
        var kiDrain=PcCapturedKiDrainChecks.Run(c,File.ReadAllBytes(args[2]));File.WriteAllText(args[3]+".ki-drain.json",JsonSerializer.Serialize(kiDrain));
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,TimedFrieza=timed,CapturedPower=power,CapturedKiDrain=kiDrain,LegacyMap22Import=import,FieldEncounterCount=counters,Reinforcement=reinforcement,ReinforcementAudio=audio,ThirdFriezaIntroduction=introduction},new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(args[3],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==9&&args[0]=="--gameplay-followup-only")
{
    try
    {
        using var c=new PcContent(args[1]);var rom=File.ReadAllBytes(args[2]);
        var drain=PcCapturedDrainChecks.Run(c,rom);File.WriteAllText(args[3]+".drain.json",JsonSerializer.Serialize(drain));
        var dende=PcDendeRecoveryChecks.Run(c,rom);File.WriteAllText(args[3]+".dende.json",JsonSerializer.Serialize(dende));
        var music=PcThirdFriezaMusicChecks.Run(c,args[6],args[7],args[8],args[3]+".music.json");
        var reinforcement=PcFriezaReinforcementChecks.Run(c,args[4],args[5],args[3]+".reinforcement.json");
        var controller=PcControllerInputChecks.Run();
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,CapturedDrain=drain,DendeRecovery=dende,ThirdFriezaMusic=music,Reinforcement=reinforcement,Controller=controller},new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(args[3],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==3&&args[0]=="--double-knockout-only"){using var c=new PcContent(args[1]);var json=JsonSerializer.Serialize(PcDoubleKnockoutChecks.Run(c));File.WriteAllText(args[2],json);Console.WriteLine(json);return;}
if(args.Length==1&&args[0]=="--controller-input-only"){Console.WriteLine(JsonSerializer.Serialize(PcControllerInputChecks.Run()));return;}
if(args.Length is 4 or 6 or 7&&args[0]=="--ordinary-victory-drop-only")
{
    try
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();using var c=new PcContent(args[1]);clock.Stop();
        File.WriteAllText(args[3]+".load.json",JsonSerializer.Serialize(new{Content=c.Identity,ElapsedMilliseconds=clock.ElapsedMilliseconds,Images=c.Data.Images.Count}));
        var doubleKo=PcDoubleKnockoutChecks.Run(c);File.WriteAllText(args[3]+".double-ko.json",JsonSerializer.Serialize(doubleKo));
        var controller=PcControllerInputChecks.Run();File.WriteAllText(args[3]+".controller.json",JsonSerializer.Serialize(controller));
        var drop=PcInventoryDropChecks.Run(c);File.WriteAllText(args[3]+".drop.json",JsonSerializer.Serialize(drop));
        var cleanup=PcOrdinaryVictoryCleanupChecks.Run(c,File.ReadAllBytes(args[2]));File.WriteAllText(args[3]+".cleanup.json",JsonSerializer.Serialize(cleanup));
        var rage=PcEarnedRageChecks.Run(c,File.ReadAllBytes(args[2]));
        var guard=args.Length>=6?PcNamekGuardCinematicChecks.Run(c,args[4],args[5],args[3]+".guard.json"):null;
        var guardAudio=args.Length==7?PcNamekGuardAudioChecks.Run(c,args[3]+".guard.json.entry.pcsave.json",args[6],args[3]+".guard-audio.json"):null;
        var json=JsonSerializer.Serialize(new{Passed=true,Content=c.Identity,ContentLoadMilliseconds=clock.ElapsedMilliseconds,Drop=drop,OrdinaryVictory=cleanup,EarnedRage=rage,Controller=controller,GuardCinematic=guard,DoubleKnockout=doubleKo,GuardAudio=guardAudio},new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--parallel-gameplay-only")
{
    try
    {
        using var c=new PcContent(args[1]);
        var first=PcFirstFriezaSupportChecks.Run(c);
        var rage=PcEarnedRageChecks.Run(c,File.ReadAllBytes(args[2]));
        var final=PcFinalBodySceneChecks.Run(c,args[3],args[4]+".final.json");
        var json=JsonSerializer.Serialize(new{Passed=true,FirstFrieza=first,EarnedRage=rage,FinalBodyScene=final},new JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(args[4],json);Console.WriteLine(json);
    }
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==3&&args[0]=="--first-frieza-support-only")
{
    try{using var c=new PcContent(args[1]);var result=PcFirstFriezaSupportChecks.Run(c);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--earned-rage-only")
{
    try{using var c=new PcContent(args[1]);var result=PcEarnedRageChecks.Run(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0] is "--final-body-scene-baseline" or "--final-body-scene-only")
{
    try{using var c=new PcContent(args[1]);var result=PcFinalBodySceneChecks.Run(c,args[2],args[3],args[0]=="--final-body-scene-baseline");var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--porunga-charges-only")
{
    try{using var c=new PcContent(args[1]);var result=PcPorungaChargesChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--porunga-reward-only")
{
    try{using var c=new PcContent(args[1]);var result=PcPorungaRewardChecks.Run(c,args[2],args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==8&&args[0]=="--human-training-sounds-only")
{
    try{using var c=new PcContent(args[1]);var result=PcHumanTrainingSoundChecks.Run(c,args[2],args[3],args[4],args[5],args[6],args[7]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[7],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[7],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length is 5 or 6&&args[0]=="--human-training-only")
{
    try{using var c=new PcContent(args[1]);var result=PcHumanTrainingChecks.Run(c,args[2],args[3],args[4],args.Length==6?args[5]:null);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--ship-escape-only")
{
    try{using var c=new PcContent(args[1]);var result=PcShipEscapeChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--otherworld-escape-only")
{
    try{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var result=PcOtherworldEscapeChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--popo-fade-only")
{
    try{using var c=new PcContent(args[1]);var result=PcPopoFadeChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--popo-fade-baseline")
{
    using var c=new PcContent(args[1]);var result=PcPopoFadeChecks.Baseline(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}
if(args.Length==4&&args[0]=="--cave-guard-only")
{
    try{using var c=new PcContent(args[1]);var result=PcCaveGuardChecks.Run(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==4&&args[0]=="--cave-guard-baseline")
{
    using var c=new PcContent(args[1]);var result=PcCaveGuardChecks.Baseline(c,File.ReadAllBytes(args[2]));var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],json);Console.WriteLine(json);return;
}
if(args.Length==5&&args[0]=="--crank-prompt-only")
{
    try{using var c=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);var result=PcCrankPromptChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}return;
}
if(args.Length==5&&args[0]=="--crank-prompt-baseline")
{
    using var c=new PcContent(args[1]);var result=PcCrankPromptChecks.Baseline(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);return;
}
if(args.Length==5&&args[0]=="--namek-warriors-only")
{
    try{using var c=new PcContent(args[1]);var result=PcNamekWarriorChecks.Run(c,File.ReadAllBytes(args[2]),args[3],args[4]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}
    return;
}
if(args.Length==5&&args[0]=="--namek-warriors-baseline")
{
    using var c=new PcContent(args[1]);var result=PcNamekWarriorChecks.Baseline(c,File.ReadAllBytes(args[2]),args[3]);var json=JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],json);Console.WriteLine(json);return;
}
if(args.Length==8&&args[0]=="--healing-tank-presentation-only")
{
    try{using var tankContent=new PcContent(args[1]);var tankReport=PcHealingTankPresentationChecks.Run(tankContent,File.ReadAllBytes(args[2]),args[3],args[1],args[4],args[5],args[6],args[7]);var tankJson=JsonSerializer.Serialize(tankReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[7],tankJson);Console.WriteLine(tankJson);}
    catch(Exception ex){File.WriteAllText(args[7],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}
    return;
}
if(args.Length==5&&args[0]=="--healing-tank-only")
{
    try{using var tankContent=new PcContent(args[1]);var tankReport=PcHealingTankChecks.Run(tankContent,File.ReadAllBytes(args[2]),args[3]);var tankJson=JsonSerializer.Serialize(tankReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],tankJson);Console.WriteLine(tankJson);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}
    return;
}
if(args.Length==5&&args[0]=="--healing-tank-baseline")
{
    using var tankContent=new PcContent(args[1]);var tankReport=PcHealingTankChecks.Baseline(tankContent,File.ReadAllBytes(args[2]),args[3]);var tankJson=JsonSerializer.Serialize(tankReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],tankJson);Console.WriteLine(tankJson);return;
}
if(args.Length==5&&args[0] is "--cui-contact-only" or "--cui-contact-baseline")
{
    try{using var contactContent=new PcContent(args[1]);var contactReport=PcCuiContactChecks.Run(contactContent,File.ReadAllBytes(args[2]),args[3],args[0]=="--cui-contact-baseline");var contactJson=JsonSerializer.Serialize(contactReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],contactJson);Console.WriteLine(contactJson);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}
    return;
}
if(args.Length==5&&args[0] is "--story-contacts-only" or "--story-contacts-baseline")
{
    try{using var contactContent=new PcContent(args[1]);var contactReport=PcStoryContactChecks.Run(contactContent,File.ReadAllBytes(args[2]),args[3],args[0]=="--story-contacts-baseline");var contactJson=JsonSerializer.Serialize(contactReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[4],contactJson);Console.WriteLine(contactJson);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message,Stack=ex.StackTrace}));throw;}
    return;
}
if(args.Length==4&&args[0]=="--namek-enemies-only")
{
    try{using var enemyContent=new PcContent(args[1]);var enemyReport=PcNamekEnemyChecks.Run(enemyContent,File.ReadAllBytes(args[2]));var enemyJson=JsonSerializer.Serialize(enemyReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[3],enemyJson);Console.WriteLine(enemyJson);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message}));throw;}
    return;
}
if(args.Length==3&&args[0]=="--namek-enemy-baseline")
{using var enemyContent=new PcContent(args[1]);var enemyReport=PcNamekEnemyChecks.Baseline(enemyContent);var enemyJson=JsonSerializer.Serialize(enemyReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],enemyJson);Console.WriteLine(enemyJson);return;}
if(args.Length==3&&args[0]=="--quest-exchanges-only")
{
    try{using var questContent=new PcContent(args[1]);var questReport=PcQuestExchangeChecks.Run(questContent);var json=JsonSerializer.Serialize(questReport,new JsonSerializerOptions{WriteIndented=true});File.WriteAllText(args[2],json);Console.WriteLine(json);}
    catch(Exception ex){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message}));throw;}
    return;
}
if(args.Length==5&&args[0]=="--giant-discs-baseline")
{using var giantContent=new PcContent(args[1]);PcGiantDiscChecks.Baseline(giantContent,args[2],args[3],args[4]);return;}
if(args.Length==7&&args[0]=="--giant-discs-only")
{using var giantContent=new PcContent(args[1]);PcGiantDiscChecks.Run(giantContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);return;}
if(args.Length==4&&args[0]=="--projectile-entries-baseline")
{using var projectileContent=new PcContent(args[1]);PcProjectileEntryChecks.Baseline(projectileContent,args[2],args[3]);return;}
if(args.Length==7&&args[0]=="--projectile-entries-only")
{using var projectileContent=new PcContent(args[1]);PcProjectileEntryChecks.Run(projectileContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);return;}
if(args.Length==4&&args[0]=="--projectile-tail-baseline")
{using var projectileContent=new PcContent(args[1]);PcProjectileChecks.TailBaseline(projectileContent,args[2],args[3]);return;}
if(args.Length==5&&args[0]=="--projectile-tail-only")
{using var projectileContent=new PcContent(args[1]);PcProjectileChecks.TailRun(projectileContent,args[2],args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--projectiles-baseline")
{using var projectileContent=new PcContent(args[1]);PcProjectileChecks.Baseline(projectileContent,args[2],args[3]);return;}
if(args.Length==7&&args[0]=="--projectiles-only")
{using var projectileContent=new PcContent(args[1]);PcProjectileChecks.Run(projectileContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);return;}
if(args.Length==5&&args[0]=="--continuations-identities")
{using var continuationContent=new PcContent(args[1]);PcContinuationChecks.CrossIdentity(continuationContent,File.ReadAllBytes(args[2]),args[3],args[4]);return;}
if(args.Length==4&&args[0]=="--continuations-baseline")
{using var continuationContent=new PcContent(args[1]);PcContinuationChecks.Baseline(continuationContent,args[2],args[3]);return;}
if(args.Length==6&&args[0]=="--continuations-only")
{using var continuationContent=new PcContent(args[1]);PcContinuationChecks.Run(continuationContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5]);return;}
if(args.Length==7&&args[0]=="--counter-presentation-only")
{
    using var counterContent=new PcContent(args[1]);PcCounterPresentationChecks.Run(counterContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5],args[6]);return;
}
if(args.Length==4&&args[0]=="--counter-presentation-baseline")
{
    using var counterContent=new PcContent(args[1]);PcCounterPresentationChecks.Baseline(counterContent,args[2],args[3]);return;
}
if(args.Length==4&&args[0]=="--counter-presentation-probe")
{
    using var counterContent=new PcContent(args[1]);PcCounterPresentationChecks.Probe(counterContent,File.ReadAllBytes(args[2]),args[3]);return;
}
if(args.Length==6&&args[0]=="--final-intro-only")
{
    using var introContent=new PcContent(args[1]);PcFinalIntroChecks.Run(introContent,File.ReadAllBytes(args[2]),args[3],args[4],args[5]);return;
}
if(args.Length is 4 or 5&&args[0]=="--general-body-only")
{
    try{using var bodyContent=new PcContent(args[1]);PcGeneralBodyChecks.Run(bodyContent,args[2],args[3],args.Length==5?File.ReadAllBytes(args[4]):null);}
    catch(Exception ex){File.WriteAllText(args[3],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message}));throw;}
    return;
}
if(args.Length==5&&args[0]=="--body-order-only")
{
    try{using var bodyContent=new PcContent(args[1]);PcBodyOrderChecks.Run(bodyContent,File.ReadAllBytes(args[2]),args[3],args[4]);}
    catch(Exception ex){File.WriteAllText(args[4],JsonSerializer.Serialize(new{Passed=false,Error=ex.Message}));throw;}
    return;
}
if(args.Length is 4 or 5&&args[0]=="--battle-order-only")
{
    using var orderContent=new PcContent(args[1]);PcBattlePartyOrderChecks.Run(orderContent,args[2],args[3]);
    if(args.Length==5)PcBodyOrderChecks.Run(orderContent,File.ReadAllBytes(args[4]),args[2],args[3]+".bindings.json");
    return;
}
if(args.Length==5&&args[0] is "--battle-hud-baseline" or "--battle-hud-only")
{
    using var hudContent=new PcContent(args[1]);
    if(args[0]=="--battle-hud-baseline")PcBattleHudChecks.Baseline(hudContent,args[2],args[3],args[4]);
    else PcBattleHudChecks.Run(hudContent,args[2],args[3],args[4]);return;
}
if(args.Length==3&&args[0]=="--content-load-only")
{
    var clock=System.Diagnostics.Stopwatch.StartNew();using var loaded=new PcContent(args[1]);clock.Stop();using var process=System.Diagnostics.Process.GetCurrentProcess();process.Refresh();
    var loadReport=new{Passed=true,Format=loaded.Data.Format,Content=loaded.Identity,Images=loaded.Data.Images.Count,SkillClips=loaded.Data.BattleArtwork?.Skills?.Clips.Length??0,ElapsedMilliseconds=clock.ElapsedMilliseconds,PeakWorkingSetBytes=process.PeakWorkingSet64,RomAccessed=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false};File.WriteAllText(args[2],JsonSerializer.Serialize(loadReport));Console.WriteLine("PASS native content load: "+JsonSerializer.Serialize(loadReport));return;
}
if(args.Length==1&&args[0]=="--native-asset-codecs-only"){Console.WriteLine("PASS "+PcSkillBankChecks.Run());Console.WriteLine("PASS "+PcImageMaskChecks.Run());return;}
if(args.Length==1&&args[0]=="--skill-bank-codec-only"){Console.WriteLine("PASS "+PcSkillBankChecks.Run());return;}
if (args.Length is < 3 or > 6) throw new ArgumentException("Usage: checks <pcdata> <reference-ROM> <report.json>");
var results = new List<string>();
void Check(bool value, string name) { if (!value) throw new InvalidOperationException(name); }
void Reject(Action action, string name)
{ try { action(); } catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException) { return; } throw new InvalidOperationException("Accepted " + name); }
if(args.Length==3&&args[0]=="--native-gohan-reaction-only")
{
    using var gohanContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var gohanReport=PcNativeGohanReactionChecks.Run(gohanContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(gohanReport));
    Console.WriteLine("PASS native Gohan fear/rage, selected attack and saved playback");
    return;
}
if(args.Length==3&&args[0]=="--native-ki-group-only")
{
    using var kiGroupContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var kiGroupReport=PcNativeKiGroupChecks.Run(kiGroupContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(kiGroupReport));
    Console.WriteLine("PASS native grouped Ki headers, immediate entry and saved playback");
    return;
}
if(args.Length==3&&args[0]=="--native-physical-group-only")
{
    using var groupContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var groupReport=PcNativePhysicalGroupChecks.Run(groupContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(groupReport));
    Console.WriteLine("PASS native physical groups, subsequent attacks and saved playback");
    return;
}
if(args.Length==3&&args[0]=="--native-status-only")
{
    using var statusContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var statusReport=PcNativeSkippedTurnChecks.Run(statusContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(statusReport));
    Console.WriteLine("PASS native skipped turns, recovery and following attacks");
    return;
}
if(args.Length==3&&args[0]=="--native-escape-only")
{
    using var escapeContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var escapeReport=PcNativeEscapeChecks.Run(escapeContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(escapeReport));
    Console.WriteLine("PASS native escape, pursuit and following battle playback");
    return;
}
if(args.Length==3&&args[0]=="--native-helper-only")
{
    using var helperContent=new PcContent(args[1],validateImagePixels:false,deferAnimations:true);
    var helperReport=PcNativeHelperContinuityChecks.Run(helperContent,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(helperReport));
    Console.WriteLine("PASS native helper and status-skipped continuity across two public-command rounds");
    return;
}
var helperResume = args.Length > 3 && args[3] is "--gohan-resume-only" or "--yajirobe-resume-only" or "--escape-only";
using var content = new PcContent(args[0],validateImagePixels:!helperResume,deferAnimations:helperResume);
if(args.Length==6&&args[3]=="--super-saiyan-playback-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcSuperSaiyanPlaybackChecks.Run(content,File.ReadAllBytes(args[1]),args[4],args[5],output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false,RuntimePlaybackConnected=true,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--super-saiyan-assets-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcSuperSaiyanAssetChecks.Run(content,args[4],output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,CampaignComplete=false,RuntimePlaybackConnected=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--final-goku-timing-baseline" or "--final-goku-timing-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcFinalGokuTimingChecks.Run(content,File.ReadAllBytes(args[1]),args[4],output,args[3]=="--final-goku-timing-baseline");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==6&&args[3]=="--late-goku-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcLateGokuChecks.Run(content,File.ReadAllBytes(args[1]),args[4],args[5],output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalMachineExecuted=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==6&&args[3] is "--transformation-playback-only" or "--transformation-helper-turn-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcTransformationPlaybackChecks.Run(content,args[4],args[5],output,args[3]=="--transformation-helper-turn-only");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 5 or 6&&args[3] is "--spirit-presentation-only" or "--spirit-resume-only" or "--spirit-added-only" or "--spirit-added-resume-only")
{
    var checks=PcSpiritBombPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args[4],args.Length==6?args[5]:null,scenes:args[3] is not("--spirit-resume-only" or "--spirit-added-resume-only"),addedOnly:args[3] is "--spirit-added-only" or "--spirit-added-resume-only");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--frame-clock-regressions")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=new List<string>();
    checks.AddRange(PcKingKaiChecks.Run(content,rom));checks.AddRange(PcUtilityItemChecks.Run(content,rom,output));
    var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"fusion11575-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    for(var i=0;i<2;i++){var name=$"namek-fusion-{i}-field";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    checks.AddRange(PcNamekGuardChecks.Run(content,rom,output));checks.AddRange(PcNamekChaseChecks.Run(content,rom,output));
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 4 or 5&&args[3] is "--frame-clock-only" or "--frame-clock-baseline")
{
    var checks=args[3]=="--frame-clock-baseline"?PcFrameClockChecks.Baseline(content,File.ReadAllBytes(args[1])):PcFrameClockChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);if(args.Length==5)checks=checks.Concat(PcLegacyFieldImportChecks.Run(content,args[4])).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--vegeta-blast-only" or "--vegeta-blast-baseline")
{
    var checks=PcVegetaBlastChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args[3]=="--vegeta-blast-baseline");if(args[3]=="--vegeta-blast-only")checks=checks.Concat(PcCardTransferChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--stored-story-only" or "--stored-story-baseline")
{
    var baseline=args[3]=="--stored-story-baseline";var checks=PcStoredStoryChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!,baseline);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Baseline=baseline,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--story-construction-only" or "--story-construction-baseline")
{
    var baseline=args[3]=="--story-construction-baseline";var checks=PcStoryConstructionChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!,baseline);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Baseline=baseline,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--guru-companions-only")
{
    var checks=PcGuruCompanionChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-chase-source")
{
    var check=PcGinyuChaseSourceChecks.Run(File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Check=check,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--ginyu-chase-only")
{
    var checks=PcGinyuChaseChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--early-first-frieza-victory-only")
{
    var checks=PcEarlyFirstFriezaChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);using var inputs=JsonDocument.Parse(File.ReadAllText(args[4]));if(inputs.RootElement.TryGetProperty("GinyuInputs",out var ginyu))checks=checks.Concat(PcGinyuSoloWinChecks.Run(content,File.ReadAllBytes(args[1]),ginyu.GetString()!,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--ginyu-solo-win-continuation-only")
{
    var checks=PcGinyuSoloWinChecks.Run(content,File.ReadAllBytes(args[1]),args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--earned-cave-route-only")
{
    var checks=PcEarnedCaveRouteChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--movement-contact-regressions")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);using var inputs=JsonDocument.Parse(File.ReadAllText(args[4]));
    File.Copy(inputs.RootElement.GetProperty("FairyOrigin").GetString()!,PcCapturePaths.State(content,output,"returned-field"));
    var checks=PcMovementContactChecks.Run(content,rom,output).Concat(PcInteriorSearchChecks.Run(content,rom,output)).Concat(PcWorldChecks.Run(content,rom,output)).Concat(PcNamekFairyChecks.Run(content,rom,output)).Concat(PcGuruMusicChecks.Run(content,args[4],output)).ToArray();
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--movement-contact-only")
{
    var checks=PcMovementContactChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--guru-music-only" or "--guru-music-and-earned-piccolo")
{
    var checks=PcGuruMusicChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);if(args[3]=="--guru-music-and-earned-piccolo"){using var inputs=JsonDocument.Parse(File.ReadAllText(args[4]));checks=checks.Concat(PcEarnedPiccoloRouteChecks.Run(content,inputs.RootElement.GetProperty("EarnedPiccolo").GetString()!,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)).ToArray();}File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--earned-piccolo-route-only")
{
    var checks=PcEarnedPiccoloRouteChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--piccolo-revival-only")
{
    var checks=PcPiccoloRevivalChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--imported-namek-route-only" or "--earned-namek-ship-only" or "--earned-namek-gravity-only")
{
    var checks=PcImportedNamekRouteChecks.Run(content,args[4],Path.GetDirectoryName(Path.GetFullPath(args[2]))!,shipOnly:args[3]=="--earned-namek-ship-only",gravityOnly:args[3]=="--earned-namek-gravity-only");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3]=="--legacy-field-import-only")
{
    var checks=PcLegacyFieldImportChecks.Run(content,args[4]);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,RomRead=false,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length>=5&&(args[3] is "--with-audio" or "--battle-audio-only"))
{
    var bank=new PcAudioBank(args[4]);
    var checks=bank.Ids.Any(id=>id.StartsWith("battle-motion-",StringComparison.Ordinal))
        ?PcBattleSoundChecks.Run(content,File.ReadAllBytes(args[1]),args[4],args.Length==6?args[5]:throw new ArgumentException("Battle sound comparisons require the original parent audio pack."))
        :["Legacy music-only bank: no physical sound timelines to compare."];results.AddRange(checks);
    if(args[3]=="--battle-audio-only"){File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
}

if(args.Length==4&&args[3] is "--skill-contexts-only" or "--skill-context-gameplay-only" or "--skill-context-scenes-only")
{
    var check=PcSkillContextChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,scenes:args[3]!="--skill-context-gameplay-only",gameplay:args[3]!="--skill-context-scenes-only");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--skill-invariants-only")
{
    var check=PcSkillInvariantChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--scattered-impacts-only")
{
    var check=PcScatteredImpactChecks.Run(File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--common-beam-impacts-only")
{
    var check=PcCommonBeamImpactChecks.Run(File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--skill-high-damage-only")
{
    var check=PcSkillHighDamageChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--body-switch-coverage-only")
{
    var check=PcBodySwitchCoverageChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--party-selection-state-only")
{
    var checks=PcPartySelectionStateChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--swapped-party-ai-only")
{
    var checks=PcSwappedPartyAiChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 4 or 5&&args[3] is "--body-switch-presentation-only" or "--body-switch-resume-only")
{
    var checks=PcBodySwitchPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length==5?args[4]:null,scenes:args[3]!="--body-switch-resume-only");File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==5&&args[3] is "--gohan-resume-only" or "--raditz-resume-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;
    var checks=args[3]=="--gohan-resume-only"
        ? PcGohanPresentationChecks.Run(content,File.ReadAllBytes(args[1]),output,args[4],scenes:false)
        : PcRaditzSceneChecks.Run(content,File.ReadAllBytes(args[1]),output,args[4],scenes:false);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,SourceScenesRerun=false}));
    foreach(var check in checks)Console.WriteLine("PASS "+check);
    return;
}
if(args.Length==5&&args[3]=="--yajirobe-resume-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcYajirobePresentationChecks.Run(content,File.ReadAllBytes(args[1]),output,args[4],scenes:false);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,SourceScenesRerun=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 4 or 5&&args[3]=="--yajirobe-presentation-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcYajirobePresentationChecks.Run(content,File.ReadAllBytes(args[1]),output,args.Length==5?args[4]:null);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 4 or 5&&args[3]=="--gohan-support-only")
{
    var checks=PcGohanPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length==5?args[4]:null);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length is 4 or 5&&args[3]=="--raditz-scenes-only")
{
    var checks=PcRaditzSceneChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length==5?args[4]:null);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-poses-only")
{
    var checks=PcBattlePoseChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--common-beams-only")
{
    var checks=PcCommonBeamChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--kaioken-presentation-only")
{
    var checks=PcKaiokenPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--beam-impact-only")
{
    var check=PcBeamImpactChecks.Run(File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=new[]{check},CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--beam-forms-only")
{
    var checks=PcBeamFormChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-data-only")
{
    var checks=PcBattleDataChecks.Run(content).Concat(PcSkillAnimationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,scenes:false)).ToArray();
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3] is "--skill-animations-only" or "--skill-gameplay-only")
{
    var checks=PcSkillAnimationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,scenes:args[3]!="--skill-gameplay-only");
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-visuals-only")
{
    var checks=PcBattleVisualChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-effects-only")
{
    var checks=PcBattleEffectChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,ActualPlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
var data = content.Data;
if(args.Length==4&&args[3]=="--opening-caption-only"){var checks=PcOpeningCaptionChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--opening-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcOpeningChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ki-training-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcKiTrainingChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--optional-training-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcOptionalTrainingChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--card-exchange-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcCardExchangeChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--interior-search-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcInteriorSearchChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--search-effects-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcSearchEffectChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--search-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcSearchChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--radar-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcRadarChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--piccolo-card-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcPiccoloCardChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--card-utility-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcCardUtilityChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--card-transfer-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcCardTransferChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--field-audio-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcFieldAudioChecks.Run(content,File.ReadAllBytes(args[1]),output).Concat(PcSceneAudioChecks.Run(content,File.ReadAllBytes(args[1]),output)).ToArray();
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--shops-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcShopChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--field-escape-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcFieldEscapeChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--player-run-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcPlayerRunChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--dragon-items-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcDragonItemChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--launch-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcLaunchChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--hand-items-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcHandItemChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--yajirobe-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcYajirobeChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--grandpa-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcGrandpaChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--utility-items-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcUtilityItemChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--raditz-support-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcRaditzSupportChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--moon-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcMoonChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--counters-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcCounterattackChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--groups-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcGroupAttackChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--gohan-reactions-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcGohanReactionChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-presentation-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcBattleMotionChecks.Run(content,File.ReadAllBytes(args[1]),output).Concat(PcBattlePoseChecks.Run(content,File.ReadAllBytes(args[1]),output)).Concat(PcBattlePresentationChecks.Run(content,File.ReadAllBytes(args[1]),output)).ToArray();
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--goku-ship-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcGokuShipChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--text-speed-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcTextSpeedChecks.Run(content,output);
    checks=[..checks,..PcOpeningCaptionChecks.Run(content,File.ReadAllBytes(args[1]),output)];
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--party-order-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcPartyOrderChecks.Run(content,output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--character-tools-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcCharacterToolChecks.Run(content,output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--field-recovery-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"drops11766-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var name in new[]{"guards-0-outcome","first-frieza-0-piccolo-field"})File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcFieldRecoveryChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--battle-drops-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ordinary11732-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"guards-0-outcome.pcsave.json"),PcCapturePaths.State(content,output,"guards-0-outcome"));var checks=PcBattleDropChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ordinary-enemies-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"early11717-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"guards-0-outcome.pcsave.json"),PcCapturePaths.State(content,output,"guards-0-outcome"));var checks=PcOrdinaryEnemyChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--early-ending-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"spirit11705-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"third-4-outcome.pcsave.json"),PcCapturePaths.State(content,output,"third-4-outcome"));var checks=PcEarlyEndingChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--spirit-bomb-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcSpiritBombChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--second-ending-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ending11670-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"ending-optional-2-outcome.pcsave.json"),PcCapturePaths.State(content,output,"ending-optional-victory"));
    var checks=PcSecondEndingChecks.Run(content,output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ending-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=Environment.GetEnvironmentVariable("LOTSS_PC_RETAINED_CAPTURES")??JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"final11649-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"final-6-outcome.pcsave.json"),PcCapturePaths.State(content,output,"final-6-outcome"));
    var checks=PcEndingChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--final-frieza-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"third11631-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"third-1-outcome.pcsave.json"),PcCapturePaths.State(content,output,"third-arrival-field"));
    var checks=PcFinalFriezaChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--third-frieza-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=Environment.GetEnvironmentVariable("LOTSS_PC_RETAINED_CAPTURES")??JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"gohan11822-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="chase-following85-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcThirdFriezaChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--namek-chase-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=Environment.GetEnvironmentVariable("LOTSS_PC_RETAINED_CAPTURES")??JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"guards11596-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="guards-0-outcome";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcNamekChaseChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--namek-guards-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"fusion11575-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    for(var i=0;i<2;i++){var name=$"namek-fusion-{i}-field";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcNamekGuardChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--namek-fusion-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"map24-11555-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    for(var i=0;i<4;i++){var name=$"map24-{i}-field";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcNamekFusionChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--map24-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"frieza11540-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var i in new[]{1,2,3,4})foreach(var suffix in new[]{"second-form","outcome"}){var name=$"frieza-combat-{i}-{suffix}";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcMap24Checks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--frieza-combat-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"frieza11520-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    for(var i=0;i<4;i++){var name=$"first-frieza-{i}-next-battle-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcFriezaCombatChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--first-frieza-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"dende11485-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="dende-0-field";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcFirstFriezaChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--dende-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"nail11449-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    for(var i=0;i<5;i++){var name=$"nail-{i}-return-caption-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcDendeChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--nail-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"summoning11421-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="summoning-0-guru-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcNailChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--summoning-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"cave-reveal11387-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="porunga-outside-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcSummoningPreludeChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--cave-reveal-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"copy-frieza11358-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var name in new[]{"round1","round5","timed"})File.Copy(Path.Combine(previous,$"copy-frieza-{name}-reveal-request.pcsave.json"),PcCapturePaths.State(content,output,$"copy-frieza-{name}-reveal-request"));
    var checks=PcCopyFriezaRevealChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--copy-frieza-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ginyu-victory11340-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    var name="ginyu-party-burter-swapped-field";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcCopyFriezaChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-victory-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ginyu-party11319-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var name in new[]{"ginyu-party-burter-swapped-victory-request","ginyu-party-jeice-swapped-victory-request","ginyu-party-burter-plain-victory-request","ginyu-party-jeice-plain-victory-request","ginyu-party-no-frog-victory-request","ginyu-party-full-bag-victory-request"})File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcGinyuVictoryChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-party-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"held12867-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var survivor in new[]{"burter","jeice"})foreach(var changed in new[]{"swapped","plain"}){var name=$"ginyu-party-{survivor}-{changed}-request";File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));}
    var checks=PcGinyuPartyChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-solo-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"held12867-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var name in new[]{"goku-ginyu-burter-solo-request","goku-ginyu-jeice-solo-request"})File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcGinyuSoloChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--goku-capsule-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ginyu-duo11237-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    foreach(var name in new[]{"ginyu-duo-controlled-burter-survivor","ginyu-duo-controlled-jeice-survivor","ginyu-early-goku-request","ginyu-duo-early-goku-request"})File.Copy(Path.Combine(previous,name+".pcsave.json"),PcCapturePaths.State(content,output,name));
    var checks=PcGokuCapsuleChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-duo-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ginyu-field11221-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"ginyu-pair-controlled-victory.pcsave.json"),PcCapturePaths.State(content,output,"ginyu-pair-controlled-victory"));
    var checks=PcGinyuDuoChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-field-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"ginyu11205-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"ginyu-script2f-request.pcsave.json"),PcCapturePaths.State(content,output,"ginyu-script2f-request"));
    var checks=PcGinyuFieldChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--ginyu-arrival-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"training-return11193-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"goku-final-training-travel-request.pcsave.json"),PcCapturePaths.State(content,output,"goku-final-training-travel-request"));
    var checks=PcGinyuArrivalChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--training-return-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"zarbon-space11182-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"zarbon-day6-training.pcsave.json"),PcCapturePaths.State(content,output,"zarbon-day6-training"));
    var checks=PcTrainingReturnChecks.Run(content,File.ReadAllBytes(args[1]),output,false);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--zarbon-space-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"zarbon-return11170-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"namek-five-pod-scene-request.pcsave.json"),PcCapturePaths.State(content,output,"namek-five-pod-scene-request"));
    var checks=PcZarbonSpaceChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--zarbon-return-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"zarbon11152-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"zarbon-return-flight-request.pcsave.json"),PcCapturePaths.State(content,output,"zarbon-return-flight-request"));
    var checks=PcZarbonReturnChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}

if(args.Length==4&&args[3]=="--namek-zarbon-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"guru11127-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"guru-connected-departed.pcsave.json"),PcCapturePaths.State(content,output,"guru-connected-departed"));
    var checks=PcNamekZarbonChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}

if(args.Length==4&&args[3]=="--namek-guru-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var parentPath=Path.Combine(output,"pc-namek-bobo-assets29","game.pcdata");if(!File.Exists(parentPath))parentPath=Path.GetFullPath(Path.Combine(output,"..","..","pc-namek-bobo-assets29","game.pcdata"));using var parent=new PcContent(parentPath,intermediateFormat:29);
    var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"bobo11095-full.json"))).GetProperty("CaptureDirectory").GetString()!;
    File.Copy(Path.Combine(previous,"guru-entry-request.pcsave.json"),PcCapturePaths.State(content,output,"guru-entry-request"));
    var checks=PcNamekGuruChecks.Run(content,File.ReadAllBytes(args[1]),output);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}

if(args.Length==4&&args[3]=="--namek-bobo-battle-only")
{
    var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;
    var retained=Directory.EnumerateFiles(Path.Combine(output,"independent-test-states",content.Identity),"western-guard-battle.pcsave.json",SearchOption.AllDirectories).First();
    File.Copy(retained,PcCapturePaths.State(content,output,"western-guard-battle"));
    var checks=PcNamekBoboChecks.Run(content,File.ReadAllBytes(args[1]),output);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false,CaptureDirectory=PcCapturePaths.Root(content,output)}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}

if(args.Length==4&&args[3]=="--namek-bobo-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcPiccoloDepartureChecks.Run(content,rom,output).Concat(PcNamekAttackChecks.Run(content,output)).Concat(PcNamekImpactChecks.Run(content,rom,output)).Concat(PcNamekFieldReturnChecks.Run(content,rom,output)).Concat(PcNamekCaveQuestChecks.Run(content,rom,output)).Concat(PcNamekFairyChecks.Run(content,rom,output)).Concat(PcNamekBoboChecks.Run(content,rom,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-fairy-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcPiccoloDepartureChecks.Run(content,rom,output).Concat(PcNamekAttackChecks.Run(content,output)).Concat(PcNamekImpactChecks.Run(content,rom,output)).Concat(PcNamekFieldReturnChecks.Run(content,rom,output)).Concat(PcNamekCaveQuestChecks.Run(content,rom,output)).Concat(PcNamekFairyChecks.Run(content,rom,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-cave-quest-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcPiccoloDepartureChecks.Run(content,rom,output).Concat(PcNamekAttackChecks.Run(content,output)).Concat(PcNamekImpactChecks.Run(content,rom,output)).Concat(PcNamekFieldReturnChecks.Run(content,rom,output)).Concat(PcNamekCaveQuestChecks.Run(content,rom,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-field-return-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcPiccoloDepartureChecks.Run(content,rom,output).Concat(PcNamekAttackChecks.Run(content,output)).Concat(PcNamekImpactChecks.Run(content,rom,output)).Concat(PcNamekFieldReturnChecks.Run(content,rom,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-impact-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcPiccoloDepartureChecks.Run(content,rom,output).Concat(PcNamekAttackChecks.Run(content,output)).Concat(PcNamekImpactChecks.Run(content,rom,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-attack-only"){var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var checks=PcPiccoloDepartureChecks.Run(content,File.ReadAllBytes(args[1]),output).Concat(PcNamekAttackChecks.Run(content,output)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--piccolo-departure-only"){var checks=PcPiccoloDepartureChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-piccolo-only"){var checks=PcNamekPiccoloChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--gravity-only"){var checks=PcGravityTrainingChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--gravity-setup-only"){var checks=PcGravitySetupChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--goku-ship-only"){var checks=PcGokuShipChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--dodoria-only"){var checks=PcNamekDodoriaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--escape-only"){var checks=PcEnemyEscapeChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--support-only"){var checks=PcVegetaSupportChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--items-only"){var checks=PcBattleItemChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--cui-only"){var checks=PcNamekCuiChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--cave-only"){var checks=PcNamekCaveChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-npc-branches-only")
{
 var output=Path.GetDirectoryName(Path.GetFullPath(args[2]))!;var rom=File.ReadAllBytes(args[1]);var checks=PcNamekChildChecks.Run(content,rom,output).Concat(PcCardExchangeChecks.Run(content,rom,output)).Concat(PcHealerServiceChecks.Run(content,rom)).ToArray();File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,OriginalCpuExecuted=false,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--child-only"){var checks=PcNamekChildChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--pursuit-reference"){var checks=PcPursuitReferenceChecks.Run(content,args[1]);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks,CpuExecuted=false}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if (args.Length == 4 && args[3] == "--world-only") { var checks = PcWorldChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!); File.WriteAllText(args[2],JsonSerializer.Serialize(new { Passed = true, Checks = checks })); foreach(var check in checks) Console.WriteLine("PASS "+check); return; }
if (args.Length == 4 && args[3] == "--story-only")
{
    var checks = PcFirstChapterChecks.Run(content, File.ReadAllBytes(args[1]));
    File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    foreach (var check in checks) Console.WriteLine("PASS " + check);
    return;
}
if (args.Length == 4 && args[3] == "--combat-only")
{
    var checks = PcCombatChecks.Run(content, File.ReadAllBytes(args[1]));
    File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    foreach (var check in checks) Console.WriteLine("PASS " + check);
    return;
}
if (args.Length == 4 && args[3] == "--early-story-only")
{
    var checks = PcEarlyStoryChecks.Run(content, File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if (args.Length == 4 && args[3] == "--training-only")
{
    var checks = PcPiccoloTrainingChecks.Run(content, File.ReadAllBytes(args[1]));
    File.WriteAllText(args[2], JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    foreach (var check in checks) Console.WriteLine("PASS " + check); return;
}
if (args.Length == 4 && args[3] == "--journey-only")
{
    var checks=PcTrainingJourneyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;
}
if(args.Length==4&&args[3]=="--namek-journey-only")
{var checks=PcNamekJourneyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--departure-only")
{var checks=PcVegetaDepartureChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--late-vegeta-only")
{var checks=PcLateVegetaChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--kaioken-only")
{var checks=PcKaiokenChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--giants-only")
{var checks=PcGiantCombatChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--galick-only")
{var checks=PcGalickGunChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--vegeta-return-only")
{var checks=PcVegetaReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--vegeta-only")
{var checks=PcVegetaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--late-nappa-only")
{var checks=PcLateNappaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--nappa-only")
{var checks=PcNappaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--saiyan-only")
{var checks=PcSaiyanChecks.Run(content);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--earth-party-only")
{var checks=PcEarthPartyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--earth-return-only")
{var checks=PcEarthReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--king-kai-only")
{var checks=PcKingKaiChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-survivors-only")
{var checks=PcNamekSurvivorChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--namek-field-only")
{var checks=PcNamekFieldChecks.Run(content,File.ReadAllBytes(args[1]));File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
if(args.Length==4&&args[3]=="--village-only")
{var checks=PcNamekVillageChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);File.WriteAllText(args[2],JsonSerializer.Serialize(new{Passed=true,Checks=checks}));foreach(var check in checks)Console.WriteLine("PASS "+check);return;}
// Full-suite collection follows every focused-mode return. Focused checks
// must not silently replay unrelated animation/campaign suites.
results.Add(PcSkillBankChecks.Run());
results.Add(PcImageMaskChecks.Run());
results.Add(PcCommonBeamImpactChecks.Run(File.ReadAllBytes(args[1])));
results.Add(PcScatteredImpactChecks.Run(File.ReadAllBytes(args[1])));
results.AddRange(PcCommonBeamChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
if(content.Data.BattleArtwork?.Skills?.Tracks.Any(t=>t.Scene==4)==true)results.AddRange(PcYajirobePresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length>=5&&args[3]=="--with-audio"?args[4]:null));
if(content.Data.BattleArtwork?.Skills?.Tracks.Any(t=>t.Scene==3)==true)results.AddRange(PcGohanPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length>=5&&args[3]=="--with-audio"?args[4]:null));
if(content.Data.BattleArtwork?.Skills?.Tracks.Any(t=>t.Scene is 1 or 2)==true)results.AddRange(PcRaditzSceneChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!,args.Length>=5&&args[3]=="--with-audio"?args[4]:null));
results.AddRange(PcKaiokenPresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.Add(PcBeamImpactChecks.Run(File.ReadAllBytes(args[1])));
results.AddRange(PcBattleDataChecks.Run(content));
Console.WriteLine("Checking all native skill scenes and result/recipient invariants.");
results.AddRange(PcSkillAnimationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
Console.WriteLine("All native skill scene and invariant checks completed.");
results.AddRange(PcBattleVisualChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcBattleEffectChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
var motionChecks=PcBattleMotionChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
results.AddRange(motionChecks);
Console.WriteLine("Checking native pose data, legacy display saves and malformed pose guards.");
var poseChecks=PcBattlePoseChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
results.AddRange(poseChecks);
Check(data.Actors.Count == 105 && data.Actions.Count == 72 && data.Maps.Count == 64, "Complete exported table counts");
Check(data.Images.Count > 2700, "Decoded actor/map graphics present");
results.Add("Loads actual resolved data and images through the production PC loader.");

var source = OriginalGameData.Load(args[1]);
foreach (var actor in data.Actors)
foreach (var skill in actor.Skills.Where(s => s.Selector != 255))
foreach (var attack in Enumerable.Range(1, 8))
{
    var old = source.ResolveActionChoice(actor.Id, skill.Slot, (byte)attack);
    var pc = data.ResolveAction(actor.Id, skill.Slot, (byte)attack);
    Check(old.ActionId == pc.ActionId && old.Scale == pc.Scale && old.KiCost == pc.KiCost && old.Metadata == pc.Metadata,
        $"Resolved skill data {actor.Id}/{skill.Slot}/{attack}");
}
results.Add("Every exported action variant, cost, scale and metadata matches existing decoded data at all eight attack ranks.");

var effects = new OriginalEffectData(File.ReadAllBytes(args[1]));
var sampledMaps = 0;
foreach (var map in data.Maps)
{
    var reference = new OriginalFieldMap(effects, (byte)map.Id, alternate: map.Interior);
    foreach (var (x, y) in new[] { (0, 0), (map.Width / 2 - 48, map.Height / 2 - 48), (map.Width - 96, map.Height - 96) })
    {
        Check(PcFieldRenderer.RenderMap(content, map, x, y, 96, 96).SequenceEqual(reference.RenderViewport(x, y, 96, 96)), $"Resolved map pixels {map.Id}/{x}/{y}");
        sampledMaps++;
    }
    for (var y = 0; y < map.Height; y += 8) for (var x = 0; x < map.Width; x += 8)
        Check(map.TerrainAt(x, y) == reference.Sample(x, y)!.Value.Terrain, "Resolved terrain grid");
}
results.Add("All exported terrain cells and three raster samples per map match the existing pure decoder; no CPU used.");

var game = PcSession.New(content, skipOpening:true);
var originalSave = game.Save();
var restored = PcSession.Restore(content, originalSave);
Check(restored.Save() == originalSave, "Canonical PC save roundtrip");
Check(!originalSave.Contains("memory", StringComparison.OrdinalIgnoreCase) && !originalSave.Contains("vram", StringComparison.OrdinalIgnoreCase), "No emulated memory save");
for (var i = 0; i < 30 && game.State.Phase == PcPhase.Field; i++)
{ game.Move(1, 0, i % 3 == 0); restored.Move(1, 0, i % 3 == 0); Check(game.Save() == restored.Save(), "Identical saved field future"); }
var tampered = JsonSerializer.Deserialize<PcSave>(originalSave)!; tampered.Content = "different";
Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(tampered)), "different content save");
tampered = JsonSerializer.Deserialize<PcSave>(originalSave)!; tampered.Party[0].Hp = tampered.Party[0].MaxHp + 1;
Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(tampered)), "invalid HP save");
results.Add("PC saves roundtrip, preserve deterministic field futures and reject wrong content/out-of-range HP.");

var group = data.Encounters.First(e => e.Slots.Any(id => id.HasValue) && e.Slots.Where(id => id.HasValue).All(id => data.Actor(id!.Value).Hp > 0 && data.Actor(id.Value).Bp > 0));
game = PcSession.New(content, skipOpening:true); game.State.Party = [PcFighter.Create(data, 0, 0, 20), PcFighter.Create(data, 1, 2, 17)];
game.BeginBattle(group.Id);
var battleStart = game.Save();
Reject(() => game.CommitRound([new(0, 0, 0, 0), new(1, 0, 0, 0)]), "reused card");
Check(game.Save() == battleStart, "Invalid order must be atomic");
Reject(() => game.CommitRound([new(0, 0, 999, 0), new(1, 1, 0, 0)]), "unported skill");
Check(game.Save() == battleStart, "Unported action must not mutate or pretend to work");
restored = PcSession.Restore(content, game.Save());
var rounds = 0;
while (game.State.Phase == PcPhase.Battle && rounds++ < 100)
{
    var target = game.State.Battle!.Enemies.FindIndex(e => e.Hp > 0);
    var orders = game.State.Party.Select((p, i) => (p, i)).Where(p => p.p.Hp > 0).Select((p, c) => new PcOrder(p.i, c, 0, target)).ToArray();
    game.CommitRound(orders); restored.CommitRound(orders);
    Check(game.Save() == restored.Save(), "Identical saved battle future");
    while (game.AdvanceEvent() is {} ev) Check(ev == restored.AdvanceEvent(), "Identical presentation event future");
    Check(game.Save() == restored.Save(), "Identical presentation cursor save");
}
Check(game.State.Phase == PcPhase.Victory, "Physical battle reaches victory");
var experience = game.State.Party.Select(p => p.Experience).ToArray();
var reward = game.State.Battle!.Enemies.Sum(e => data.Actor(e.Id).Experience);
PcBattleDropChecks.FinishVictory(game); PcBattleDropChecks.FinishVictory(restored);
Check(game.Save() == restored.Save() && game.State.Phase == PcPhase.Field, "PC reward and field return future");
for (var i = 0; i < experience.Length; i++) Check(game.State.Party[i].Experience == experience[i] + reward, "XP awarded in full per living participant");
var after = game.Save(); Reject(game.CompleteVictory, "duplicate reward"); Check(after == game.Save(), "Duplicate reward rejection must be atomic");
results.Add("Independent physical battle finishes; invalid orders are atomic, saved battle/event futures match, full XP is awarded once and the field resumes.");

var assembly = typeof(PcSession).Assembly;
Check(assembly.GetReferencedAssemblies().All(a => a.Name != "RemakeGame" && a.Name != "RemakeDesktop"), "PC runtime dependency boundary");
Check(assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
    .All(m => (m.Attributes & MethodAttributes.PinvokeImpl) == 0), "No native imports in PC runtime");
Check(!game.CampaignPortComplete, "Partial port must not claim campaign completion");
results.Add("Runtime references no old game/desktop assembly, imports no native emulator function and reports campaign port incomplete.");
results.AddRange(PcOpeningCaptionChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcOpeningChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcWorldChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFirstChapterChecks.Run(content, File.ReadAllBytes(args[1])));
results.AddRange(PcCombatChecks.Run(content, File.ReadAllBytes(args[1])));
results.AddRange(PcEarlyStoryChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcPiccoloTrainingChecks.Run(content, File.ReadAllBytes(args[1])));
results.AddRange(PcTrainingJourneyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcKingKaiChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcEarthReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcEarthPartyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSaiyanChecks.Run(content));
results.AddRange(PcNappaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcLateNappaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcLateVegetaChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcVegetaDepartureChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekJourneyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekVillageChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekFieldChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcNamekSurvivorChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcNamekChildChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekCaveChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcPiccoloDepartureChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekAttackChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekImpactChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekFieldReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekCaveQuestChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekFairyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekBoboChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekGuruChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekZarbonChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcZarbonReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcZarbonSpaceChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcTrainingReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuArrivalChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuFieldChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuDuoChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGokuCapsuleChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuSoloChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuSupportChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuPartyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
if(content.Data.Combat.BodyRescans.Length!=0)results.AddRange(PcPartySelectionStateChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGinyuVictoryChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCopyFriezaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCopyFriezaRevealChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSummoningPreludeChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNailChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcDendeChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFirstFriezaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFriezaCombatChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcMap24Checks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekFusionChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekGuardChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekChaseChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcThirdFriezaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFieldRecoveryChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCharacterToolChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcPartyOrderChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcTextSpeedChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcBattlePresentationChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGohanReactionChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGroupAttackChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCounterattackChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcMoonChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcRaditzSupportChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcShopChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFieldAudioChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSceneAudioChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCardTransferChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFieldEscapeChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcPlayerRunChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcDragonItemChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcLaunchChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcHandItemChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcYajirobeChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGrandpaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcRadarChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSearchChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSearchEffectChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcInteriorSearchChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcKiTrainingChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcOptionalTrainingChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCardExchangeChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcPiccoloCardChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcCardUtilityChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcUtilityItemChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcBattleDropChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcOrdinaryEnemyChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcEarlyEndingChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcFinalFriezaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcEndingChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSecondEndingChecks.Run(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcSpiritBombChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekPiccoloChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcGravityTrainingChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcGravitySetupChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcGokuShipChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekDodoriaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcNamekCuiChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcEnemyEscapeChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcVegetaSupportChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcBattleItemChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcKaiokenChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcGiantCombatChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcGalickGunChecks.Run(content,File.ReadAllBytes(args[1])));
results.AddRange(PcVegetaChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
results.AddRange(PcVegetaReturnChecks.Run(content,File.ReadAllBytes(args[1]),Path.GetDirectoryName(Path.GetFullPath(args[2]))!));
var report = new { Passed = true, Checks = results, SampledMapViews = sampledMaps, PhysicalBattleRounds = rounds,
    ActorCount = data.Actors.Count, ImageCount = data.Images.Count, ContentIdentity = content.Identity, CaptureDirectory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(args[2]))!),
    CpuExecuted = false, ActualPlayerFilesTouched = false, CampaignComplete = false };
File.WriteAllText(args[2], JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
foreach (var result in results) Console.WriteLine("PASS " + result);
