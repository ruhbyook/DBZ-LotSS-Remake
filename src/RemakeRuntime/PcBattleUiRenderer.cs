namespace DbzLotss.RemakeRuntime;

// Original 32-column tilemap presentation around the retained combat viewport.
// Rendering reads historical HUD values and never resolves a combat action.
public static partial class PcBattleUiRenderer
{
    public const int Width = 256;
    public const int Height = 239;

    // Wait for the native window and its first glyph before substituting text.
    internal static bool ModCaptionVisible(byte[] pixels, int textTop = 183)
    {
        ReadOnlySpan<byte> paper = [255,239,206,255];
        if (!pixels.AsSpan((175*Width+56)*4,4).SequenceEqual(paper) ||
            !pixels.AsSpan((222*Width+199)*4,4).SequenceEqual(paper)) return false;
        for (int y=textTop; y<textTop+8; y++)
        for (int x=64; x<192; x++)
            if (!pixels.AsSpan((y*Width+x)*4,4).SequenceEqual(paper)) return true;
        return false;
    }

    internal static string WrapCaption(string text,int columns,int rows)
    {
        var lines=new List<string>();var line=string.Empty;
        foreach(var word in text.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
        {
            if(line.Length>0 && line.Length+1+word.Length>columns)
            {lines.Add(line);line=string.Empty;}
            var rest=word;
            while(rest.Length>columns)
            {lines.Add(rest[..columns]);rest=rest[columns..];}
            line+= (line.Length==0?"":" ")+rest;
        }
        if(line.Length>0)lines.Add(line);
        if(lines.Count>rows)lines[rows-1]=lines[rows-1][..Math.Min(lines[rows-1].Length,columns-3)]+"...";
        return string.Join("\n",lines.Take(rows));
    }

    public static byte[] Render(PcSession game, PcBattleUiSelection selection, string? caption = null)
        => RenderCore(game,selection,caption,null);

    internal static byte[] RenderCopyFriezaReveal(PcSession view,string image)
        => RenderCore(view,new(PcBattleUiMode.Playback,0,0,0,0,0,[]),null,image);

    private static byte[] RenderCore(PcSession game,PcBattleUiSelection selection,string? caption,string? revealImage)
    {
        if(game.RenderSuperSaiyanScene() is{} transformation)return transformation;
        if(game.RenderFinalPlanning() is{} loading)return loading;
        var art = game.Data.BattleUi ?? throw new InvalidOperationException("Original battle UI is unavailable.");
        var battle = game.State.Battle ?? throw new InvalidOperationException("No battle is active.");
        if(game.FinitePhysicalAttackPlaying)caption=null;
        if(game.RenderSaiyanAmbushGraphics() is{} ambush)return ambush;
        if (game.RenderOriginalBattleResult() is { } completed) return completed;
        var result = new byte[Width * Height * 4];
        for (var at = 3; at < result.Length; at += 4) result[at] = 255;
        var tiles = new ushort[1024];
        var priorities = new byte[Width * Height];
        var interfaceSprites = new List<(byte[] Pixels, int Width, int Height, int X, int Y, byte[]? Priority)>();
        var hud = game.BattleHud;
        var playerIndex = Math.Clamp(selection.Player, 0, hud.Party.Length - 1);
        // Keep actual party indexes for orders and saved bodies, but present
        // the original compact living command roster. Status remains inspectable.
        var partyRows = Enumerable.Range(0, hud.Party.Length).Where(index =>
            selection.Mode == PcBattleUiMode.Status ||
            hud.Party[index].Hp > 0 && !hud.Party[index].Unavailable && game.State.Party[index].BattlePresent).ToArray();
        var customParty = game.CustomParty;
        var partyPosition = Math.Max(0, Array.IndexOf(partyRows, playerIndex));
        var enemyIndex = selection.Target >= 0 && selection.Target < hud.Enemies.Length ? selection.Target : 0;
        var introduction=game.EncounterIntroductionActive||game.SaiyanAmbushAnnouncement;
        var scouter = !introduction && game.ScouterScanning && art.Scouter is not null;
        var playback = !scouter && (battle.EventCursor < battle.Events.Count || game.State.Phase != PcPhase.Battle);
        // 1D:82B3 selects scroll58 for the two Jump effect phases. This wraps
        // the top statistics into the lower HUD, including the planet HP gauge.
        // Announcement/result messages retain scroll08. Old saved clips have
        // no new caption metadata but must use the same training HUD.
        var trainingEffect = playback && (game.InKingKaiTraining || game.InPiccoloTraining || game.InGravityTraining) &&
            battle.Presentation is {TrainingCaption:null} && battle.EventCursor < battle.Events.Count &&
            battle.Events[battle.EventCursor].Kind == PcBattleEventKind.Damage;
        if (playback)
        {
            var ev = battle.EventCursor < battle.Events.Count ? battle.Events[battle.EventCursor] : null;
            if (ev is not null)
            {
                playerIndex = Math.Clamp(ev.EnemyActor ? ev.Target : ev.Actor, 0, hud.Party.Length - 1);
                enemyIndex = Math.Clamp(ev.EnemyActor ? ev.Actor : ev.Target, 0, hud.Enemies.Length - 1);
            }
            var arena = PcBattleRenderer.Render(game, playerIndex, enemyIndex);
            arena.CopyTo(result, PcBattleRenderer.FirstRow * Width * 4);
            CombatHud();
        }
        else Planning();

        if (scouter && battle.ScouterScan!.Phase != PcScouterPhase.Broken)
        {
            var scroll = ScouterScroll(game);
            Rasterize(art, tiles, result, scroll.Y, 168, Height - 1, scroll.X, priorities);
            Rasterize(art, tiles, result, 0, 0, 167, pixelPriorities: priorities);
        }
        else Rasterize(art, tiles, result, playback ? trainingEffect ? 0x58 : 8 : 0, playback ? 40 : -1, playback ? 166 : -1,
            pixelPriorities: priorities, mode0: playback);
        foreach (var sprite in interfaceSprites)
            Blit(sprite.Pixels, sprite.Width, sprite.Height, sprite.X, sprite.Y, playback, sprite.Priority);
        if (playback)
        {
            // Training messages animate the complete native window tilemap,
            // including its border. A second cropped caption would reinsert
            // pieces of the moving border over the static combat template.
            var captionPixels = battle.Presentation?.TrainingCaption is null ? game.NativeBattleCaption() : null;
            if (game.ActiveSuperSaiyan is not null && PcSuperSaiyanRenderer.Caption(game) is { } image)
                captionPixels = game.Data.SuperSaiyan!.CaptionOverrides?.GetValueOrDefault(image)?.Pixels ?? game.Content.Pixels(image);
            if (captionPixels is not null) Blit(captionPixels, 144, 48, 56, 175);
        }
        // Native full-raster owners retain their source screen masks.
        // Draw after the interface composition, so hidden BG1 text/cards
        // cannot leak through the source's main-screen mask.
        var full = playback ? game.RenderNativeBattleFull() : null;
        if (full is not null)
        {
            if(game.NappaFinaleActive)full.Pixels.AsSpan(0,Math.Min(full.Pixels.Length,result.Length)).CopyTo(result);
            else if (battle.Presentation is { NativeSkill: not null, NativeGraphics: null })
                full.Pixels.AsSpan(0, 40 * Width * 4).CopyTo(result);
            else if (game.LegacySyougekihaOpeningActive)
                full.Pixels.AsSpan(0, Math.Min(full.Pixels.Length, result.Length)).CopyTo(result);
            else if (battle.Presentation is { NativeHeader: null, NativeSkill: null, NativeResult: null })
            {
                // Finite clips own their qualified actor viewport. The retained
                // source drawing supplies the upper background and lower HUD.
                full.Pixels.AsSpan(0, 40 * Width * 4).CopyTo(result);
                full.Pixels.AsSpan(167 * Width * 4).CopyTo(result.AsSpan(167 * Width * 4));
            }
            else
                full.Pixels.AsSpan(0, Math.Min(full.Pixels.Length, result.Length)).CopyTo(result);
        }
        else if (playback && battle.Presentation is { NativeHeader: null, NativeSkill: null, NativeResult: null })
        {
            // Resolved upper backgrounds complement the retained actor viewport.
            // Older content keeps its bounded presentation until conversion.
            if (PcBattleRenderer.RenderContinuationUpper(game) is { } upper)
                upper.CopyTo(result, 0);
            else
            {
                result.AsSpan(0, 40 * Width * 4).Clear();
                for (var at = 3; at < 40 * Width * 4; at += 4) result[at] = 255;
            }
        }
        // Full attack movies draw their own numbers from 24-bit records. They
        // also use a single glyph for the millions digit. Keep the project's
        // resolved BP row when either fighter needs the extended range.
        if (game.Content.ModStory is { } story && full?.Settings is { Backgrounds.Count: > 0, Brightness: 15 } screen &&
            screen.Backgrounds[0] is { Screen: 0x3C, ScrollX: 0 } panel &&
            (hud.Party.Any(p => p.Bp > 9999999) || hud.Enemies.Any(p => p.Bp > 9999999) ||
             story.Saga.Abilities.Any(a => a.Power > 0)))
        {
            int y = (6 * 8 - 1 - panel.ScrollY) & 255;
            if (y >= 167 && y < screen.RenderHeight && (screen.Rows == null || (screen.Rows[y].MainScreen & 1) != 0))
            {
                Span<ushort> powerRow = stackalloc ushort[1024];
                powerRow.Clear();
                CopyPower(0x18C, powerRow);
                if (game.ScouterActive) CopyPower(0x1A6, powerRow);
                int visibleRows = Math.Min(8, screen.RenderHeight - y);
                Rasterize(art, powerRow, result.AsSpan(y * Width * 4, visibleRows * Width * 4), 6 * 8 - 1, mode0: true);
            }
        }
        var heroArt = playback ? game.ModHero(playerIndex) : null;
        if (playback && game.ModContact() is {} contact)
            game.DrawModContact(result, contact.Attacker, contact.Move, contact.Frame);
        else if (playback && (heroArt != null || game.OpponentAt(enemyIndex) is { Independent:true }) &&
            battle.Presentation is {} presenting &&
            battle.Events[presenting.Event] is {} strike &&
            (strike.Kind == PcBattleEventKind.Damage || PcSession.PhysicalPoseEvent(strike)))
        {
            var actor = hud.Party[playerIndex].Id;
            var foe = game.OpponentAt(enemyIndex);
            bool waiting = presenting.NativeHeader != null || presenting.NativeResult != null;
            if (heroArt != null || foe is { CampaignReactions:false } && (strike.Kind != PcBattleEventKind.Damage || waiting || presenting.NativeSkill != null && (!strike.EnemyActor || strike.Missed) && strike.Action == 0))
                game.DrawModDefense(result,foe,heroArt,actor,presenting,strike,waiting);

            // Only rename text that refers to the template enemy. Skills keep
            // their own introductions. The contact phase owns the card HUD.
            bool header = presenting.NativeHeader != null && strike.Action == 0;
            bool damage = (presenting.NativeResult != null || presenting.SyougekihaResultCaption != null) &&
                (strike.EnemyActor ? heroArt != null : foe != null);
            if ((header || damage) && ModCaptionVisible(result))
            {
                var name = game.State.Party[playerIndex].Curve is >= 128 and int curve
                    ? game.Data.Curves.Single(c => c.Id == curve).Name
                    : game.Data.ActorTextNames.GetValueOrDefault(actor, game.Data.Actor(actor).Name);
                var enemyName = foe?.Actor.Name ?? game.Data.Actor(presenting.EnemyIdentity).Name;
                var source = strike.EnemyActor ? enemyName : name;
                var target = strike.EnemyActor ? name : enemyName;
                var attacker = strike.EnemyActor ? foe : heroArt;
                string message;
                if (header && attacker != null)
                {
                    var id = battle.ModMoves?.GetValueOrDefault(presenting.Event);
                    var move = attacker.Moves.FirstOrDefault(m => m.Source.Id == id) ?? attacker.Moves[0];
                    message = $"{source} uses\n{move.Source.Name ?? "Attack"}";
                }
                else if (header) message = $"{source} attacks {target}!";
                else message = strike.Missed ? $"{target} dodged!" : $"{target} took {strike.Damage} damage!";
                Array.Clear(tiles);
                for (int row=0; row<3; row++)
                    Array.Fill(tiles,(ushort)0x2801,(0x610 + row*0x80)/2,16);
                Text(header && attacker != null ? message : WrapCaption(message,16,3),0x610,16,3);
                Rasterize(art,tiles,result,8,0,166,mode0:true);
            }
        }
        // A follow-up carries a fully rendered caption with the original
        // combatants' names. Replace that whole band, including its moving border.
        if (playback && battle.Presentation is {} extra && battle.Events[extra.Event] is {} follow &&
            follow.Kind != PcBattleEventKind.Damage && PcSession.PhysicalPoseEvent(follow) &&
            (heroArt != null || game.OpponentAt(enemyIndex) is { Independent:true }))
        {
            var actor = hud.Party[playerIndex].Id;
            var heroName = game.State.Party[playerIndex].Curve is >= 128 and int curve
                ? game.Data.Curves.Single(c => c.Id == curve).Name
                : game.Data.ActorTextNames.GetValueOrDefault(actor, game.Data.Actor(actor).Name);
            var foeName = game.OpponentAt(enemyIndex)?.Actor.Name ?? game.Data.Actor(extra.EnemyIdentity).Name;
            var source = follow.EnemyActor ? foeName : heroName;
            var target = follow.EnemyActor ? heroName : foeName;
            string line = extra.NativeResult != null || extra.Frame >= extra.Frames * 3 / 4 && extra.NativeHeader == null
                ? follow.Missed ? $"{target} dodged!" : $"{target} took {follow.Damage} damage!"
                : follow.Kind switch
                {
                    PcBattleEventKind.Counterattack => $"{source} counters!",
                    PcBattleEventKind.Pursuit => $"{source} chases {target}!",
                    _ => $"{source} attacks again!"
                };
            Array.Clear(tiles);
            for (int i = 167 * Width * 4; i < result.Length; i += 4)
            {
                result[i] = 32; result[i + 1] = 49; result[i + 2] = 80; result[i + 3] = 255;
            }
            Border(0x58C, 20, 8);
            Text(WrapCaption(line, 16, 3), 0x610, 16, 3);
            Rasterize(art, tiles, result, 8, 0, 166, mode0: true);
            if (heroArt == null && art.LeftPortraits.TryGetValue(actor, out var portrait))
                Blit(portrait.Pixels, portrait.Width, portrait.Height, 32 + portrait.OriginX, 191 + portrait.OriginY);
            if (game.OpponentAt(enemyIndex)?.Portrait == null && art.RightPortraits.TryGetValue(extra.EnemyIdentity, out var enemyFace))
                Blit(enemyFace.Pixels, enemyFace.Width, enemyFace.Height, 224 + enemyFace.OriginX, 191 + enemyFace.OriginY);
        }
        if (heroArt != null) game.DrawModPortrait(result, playerIndex, 16, 175);
        if (playback && game.OpponentAt(enemyIndex) is { Portrait: {} face } opponent &&
            (heroArt != null || !face.AsSpan().SequenceEqual(art.RightPortraits[opponent.Actor.Id].Pixels)))
            Blit(face, 32, 32, 208, 175);
        var composed = ComposeRaditzDialogue(game, selection.PartyMenu is { } partyMenu
            ? PcFieldMenuRenderer.ComposeBattleParty(game, result, partyMenu, game.FrameCounter) : result);
        return game.PiccoloTrainingIntroductionActive||PcZarbonDialoguePresentation.Active(game) ? PcDialogueRenderer.Compose(game, composed) : composed;

        // A header or result also contains blank frames and the moving HUD.
        void Planning()
        {
            // 01:B61E, dialogue mode61=1. The lower hand/menu area owns BG3.
            Array.Fill(tiles, (ushort)0x3D40, 0x580 / 2, tiles.Length - 0x580 / 2);
            var bank = game.Data.BattleArtwork!;
            var background = game.CombatBackgroundIndex(game.BattleTerrain, game.InKingKaiTraining || game.InGravityTraining || game.PiccoloTrainingVisualsActive);
            if(game.ProjectBackdrop is {} arena)arena.CopyTo(result,0);
            else if (art.PlanningBackgrounds?.TryDraw(game, result) != true)
                game.Content.Pixels(bank.Backgrounds[background]).CopyTo(result, 0);
            if (scouter) TintScouterBackground(result);
            var trainingPlanning = game.InKingKaiTraining || game.PiccoloTrainingVisualsActive || game.InGravityTraining;
            // 01:F4B2 displays all three main formation slots together.
            for (var index = hud.Enemies.Length - 1; index >= 0 && !trainingPlanning && (!introduction || game.SaiyanAmbushAnnouncement || game.EncounterIntroductionEnemiesVisible); index--)
            {
                var enemy = hud.Enemies[index];
                if (enemy.Hp == 0 || enemy.Unavailable) continue;
                var physical = game.State.Battle!.Enemies[index].FormationSlot;
                physical = Math.Clamp(physical, 0, 4);
                if (!art.PlanningActors.TryGetValue(enemy.Id, out var sprite) ||
                    PcPlanningFormation.BodyPosition(art,enemy.Id,physical) is not {} body) continue;
                if (!game.State.Flying && physical >= 3 &&
                    art.SmallPlanningActors.TryGetValue(enemy.Id,out var shadow) &&
                    PcPlanningFormation.ShadowPosition(art,enemy.Id,physical) is {} shadowPosition)
                    Blit(shadow.Pixels,shadow.Width,shadow.Height,shadowPosition.X,shadowPosition.Y);
                if (physical < 3) DrawPlanningGround(enemy.Id, physical);
                if(revealImage is not null&&physical==0)
                {
                    var reveal=game.Data.Images.Single(i=>i.Id==revealImage);
                    Blit(game.Content.Pixels(revealImage),reveal.Width,reveal.Height,body.X,body.Y);
                }
                else if (game.OpponentAt(index) is {} mod && mod.Actor.Id == enemy.Id)
                {
                    var idle = mod.Sheet.Pixels[mod.Sheet.Index("idle")].Value;
                    Blit(idle, 64, 64, body.X + sprite.Width / 2 - 32, body.Y + sprite.Height / 2 - 32);
                }
                else Blit(sprite.Pixels, sprite.Width, sprite.Height, body.X, body.Y);
            }
            // Training opponents85..95 own exercises rather than enemy bodies.
            // The real training frame uses Goku's existing pose23 at center slot0.
            if (trainingPlanning && art.PlanningActors.TryGetValue(hud.Party[0].Id, out var trainee) &&
                PcPlanningFormation.BodyPosition(art, hud.Party[0].Id, 0) is {} center)
            {
                DrawPlanningGround(hud.Party[0].Id);
                Blit(trainee.Pixels, trainee.Width, trainee.Height, center.X, center.Y);
            }
            if(game.RaditzDialogueActive||PcZarbonDialoguePresentation.Active(game))return;
            if(introduction){if(game.SaiyanAmbushAnnouncement)SaiyanContactCaption(game,tiles);else EncounterCaption(game,tiles);return;}
            if (scouter) { ApplyScouter(game, tiles, result); return; }
            if (trainingPlanning)
            {
                Window(0x49); Template(0x4B);
                if (selection.Mode != PcBattleUiMode.TrainingCommands)
                    Cursor(0x49, selection.Mode==PcBattleUiMode.TrainingStop?1:selection.Mode==PcBattleUiMode.TrainingMenu?2:0);
            }
            else if (game.RaditzSupportArtworkAvailable && game.RaditzSpPlayers.Count > 0 &&
                !selection.Orders.Any(order => order.Skill == PcSession.GrabSkill))
            { SupportWindow(0x38); Template(0x35); Label(art.Labels,0x27,0x4C8); }
            else if(game.InBountyCourse && selection.Mode is PcBattleUiMode.Commands or PcBattleUiMode.Status)
            {
                Window(0x49);
                int first=art.Windows[0x49].Cursor+2;
                Text("Atk",first,4);
                Text("Flee",first+0x80,4);
                Text("Menu",first+0x100,4);
            }
            else { Window(0x22); Template(0x35); }
            Window(0x21); PartyRows(partyPosition / 3 * 3, details: false);
            Hand();
            // Atk/Pick remains the parent through manual assignment; drawing
            // its smaller window replaces Item/Run/Menu without losing Atk.
            var manualAttack = selection.Mode is PcBattleUiMode.Attack or PcBattleUiMode.Fighters or
                PcBattleUiMode.Cards or PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.NeedKi or PcBattleUiMode.Targets or PcBattleUiMode.AllTargets or PcBattleUiMode.FightConfirmation;
            if (manualAttack && !game.InKingKaiTraining && !game.InGravityTraining && !game.InPiccoloTraining)
            {
                Window(0x23); Template(0x36); Cursor(0x22, 0);
                Cursor(0x23, selection.Mode == PcBattleUiMode.Attack ? selection.Cursor : 0);
            }
            switch (selection.Mode)
            {
                case PcBattleUiMode.Commands:
                    if (game.RaditzSupportArtworkAvailable && game.RaditzSpPlayers.Count > 0 && !selection.Orders.Any(order => order.Skill == PcSession.GrabSkill)) SupportCursor(0x38,selection.Cursor); else Cursor(game.InBountyCourse?0x49:0x22, selection.Cursor);
                    break;
                case PcBattleUiMode.Attack:
                    Window(0x23); Template(0x36); Cursor(0x23, selection.Cursor);
                    break;
                case PcBattleUiMode.FightConfirmation:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected(); Cursor(0x26,partyPosition%3);
                    // Source command2B:02:E19E window, template5 at041A,
                    // attribute template3 at04B2, cursor02:E2B4 at04B0.
                    Border(0x396,19,8);
                    byte[] question=[232,84,84,5,9,23,1,87,21,84,17,27,85,84,1,
                        1,27,84,17,12,82,83,62,1,1,1,1,1,1,1];
                    for(var i=0;i<question.Length;i++)
                        Put(0x41A+(i/15)*0x80+(i%15)*2,(ushort)(0x2400|question[i]));
                    byte[] answers=[69,12,83,1,1,1,80,27,1];
                    for(var i=0;i<answers.Length;i++)Put(0x4B2+(i/3)*0x40+(i%3)*2,(ushort)(0x2400|answers[i]));
                    Put(0x4B0+selection.Cursor*0x80,(ushort)((game.FrameCounter&8)==0?0x2927:0x2928));
                    break;
                case PcBattleUiMode.Fighters:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected();
                    Cursor(0x26, partyPosition % 3);
                    break;
                case PcBattleUiMode.Cards:
                    if (!trainingPlanning) { Window(0x26); PartyRows(partyPosition / 3 * 3); Selected(); }
                    Put(0x596 + HandSlot(Math.Clamp(selection.Card, 0, 4)) * 8,
                        (ushort)((game.FrameCounter & 8) == 0 ? 0x2D10 : 0x2D11));
                    break;
                case PcBattleUiMode.RaditzSpRoster:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected(); Cursor(0x26,partyPosition % 3);
                    break;
                case PcBattleUiMode.RaditzSpConfirm:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected(); Cursor(0x26,partyPosition % 3);
                    if (selection.SupportCaption is {} support)
                    { var overlay=support.Tiles(art.RaditzSupport!,unchecked((ushort)game.State.Ticks)); for(var i=0;i<tiles.Length;i++)if(overlay[i]!=0)tiles[i]=overlay[i]; }
                    break;
                case PcBattleUiMode.RaditzCardSkills:
                case PcBattleUiMode.Skills:
                case PcBattleUiMode.NeedKi:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected();
                    // Source02:E1A6/E1AA descriptors2D/2E;01:B0D0 moves
                    // the selected card to05D4 and03:8717 starts labels0320.
                    Border(0x29C, 16, 16);
                    var selectedKiCard = game.State.Hand[Math.Clamp(selection.Card, 0, 4)];
                    Card(selectedKiCard.Attack, selectedKiCard.Defense, selectedKiCard.Style, 0x5D4);
                    var skills = game.RaditzSupportArtworkAvailable ? game.OrdinaryCardSkills(playerIndex,selection.Card) : game.ManualSkills(playerIndex, selection.Card);
                    var first = Math.Max(0, selection.Cursor - 5);
                    for (var row = 0; row < Math.Min(6, skills.Count - first); row++)
                    {
                        var slot = skills[first + row];
                        var destination = 0x320 + row * 0x80;
                        // Selector0's source Ki label is Heal, used by the
                        // separate Dende owner. A PC physical/Grab choice is Attack.
                        if (game.ModHero(playerIndex) != null) Text(game.SkillName(playerIndex, selection.Card, slot), destination, 17);
                        else if (slot == 0) Text("Attack", destination, 17);
                        else if (slot > 0 && !PcSession.IsSpiritContinuation(slot))
                            Label(art.ActionLabels, game.Data.Actor(hud.Party[playerIndex].Id).Skills
                                .Single(skill => skill.Slot == slot).Selector, destination);
                        else Text(game.SkillName(playerIndex, selection.Card, slot), destination, 17);
                    }
                    Put(0x31E + (selection.Cursor - first) * 0x80,
                        (ushort)((game.FrameCounter & 8) == 0 ? 0x2927 : 0x2928));
                    Border(0x65C, 16, 4);
                    // 01:B0E7: refusal label1B replaces the KI-USE14/cost.
                    Label(art.Labels, selection.Mode == PcBattleUiMode.NeedKi ? 0x1B : 0x14, 0x6E0);
                    if (selection.Mode != PcBattleUiMode.NeedKi)
                        foreach (var (digit, index) in PcBattleUiNumbers.PackedGlyphs(
                            game.SkillCost(playerIndex, selection.Card, selection.Skill), 2, true).Select((digit, index) => (digit, index)))
                            Put(0x6F2 + index * 2, (ushort)(0x2400 | digit));
                    break;
                case PcBattleUiMode.AllTargets:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected();
                    // 01:B264 retains the chosen card at 05D4 and opens the
                    // original command35 caption over the other four slots.
                    var chosen = game.State.Hand[selection.Card];
                    Card(chosen.Attack, chosen.Defense, chosen.Style, 0x5D4);
                    Border(0x55C, 16, 8);
                    var script = battle.Enemies.Count == 1 ? 48 : 8;
                    var prompt = game.Data.Messages.Single(message => message.Id == script)
                        .Operations.SelectMany(operation => operation.Pages ?? []).Single().Text;
                    Text(prompt, 0x5E0, 12, 3, skipSpaces: true);
                    break;
                case PcBattleUiMode.Targets:
                    // Enemy selection retains the chosen fighter's parent
                    // detail panel, as in the matched original targeting frame.
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected();
                    Window(0x28); Label(art.Labels, 0x19, 0x4B0);
                    for (var index = 0; index < hud.Enemies.Length; index++)
                    {
                        var enemy = hud.Enemies[index];
                        if (enemy.Unavailable || enemy.Hp == 0) continue;
                        var physical = Math.Clamp(game.State.Battle!.Enemies[index].FormationSlot, 0, 4);
                        var destination = art.EnemyRows[physical];
                        Label(art.ActorLabels, enemy.Id, destination,index);
                        Gauge(enemy.Hp, enemy.MaxHp, destination + 16);
                        if (selection.Target == PcSession.AllBattleTargets || index == selection.Target)
                            Put(destination - 2, (ushort)((game.FrameCounter & 8) == 0 ? 0x2927 : 0x2928));
                        if (index == selection.Target && PcPlanningFormation.TargetMarkerDestination(physical) is {} marker)
                            // 01:B86A keeps the overhead down-marker separate
                            // from the ordinary right-arrow in the HP list.
                            Put(marker, (ushort)((game.FrameCounter & 8) == 0 ? 0x2971 : 0x2970));
                    }
                    break;
                case PcBattleUiMode.Status:
                    Window(0x26); PartyRows(partyPosition / 3 * 3); Selected();
                    Cursor(0x26, partyPosition % 3);
                    break;
                case PcBattleUiMode.Items:
                    Items();
                    break;
                case PcBattleUiMode.GeneralMenu:
                    Window(0x24); Template(0x37); Cursor(0x24, selection.Cursor);
                    break;
                case PcBattleUiMode.Run:
                    // Source command25 starts the attempt during dispatch.
                    break;
                case PcBattleUiMode.TrainingCommands:
                    Window(0x49); Template(0x4B); Cursor(0x49, selection.Cursor);
                    break;
                case PcBattleUiMode.TrainingStop:
                    Window(0x4B); Template(0x4C); Label(art.Labels, 0x29, art.Windows[0x4B].Destination + 0x84); Cursor(0x4B, selection.Cursor);
                    break;
                case PcBattleUiMode.TrainingMenu:
                    Window(0x24); Template(0x37); Cursor(0x24, selection.Cursor);
                    break;
            }
            // The selected fighter remains the parent of card, skill and target
            // selection. Keep its arrow through the entire manual assignment.
            if (selection.Mode is PcBattleUiMode.Cards or PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.NeedKi or
                    PcBattleUiMode.Targets or PcBattleUiMode.AllTargets &&
                !game.InKingKaiTraining && !game.InGravityTraining && !game.InPiccoloTraining)
                Cursor(0x26, partyPosition % 3);
            if (selection.EnemyInfo && game.CanInspectBattleEnemies) EnemyRows();
            if(selection.EnemyCardPreview is{} preview && (uint)preview<battle.Enemies.Count)
            {
                // 01:EDB8/F83D replaces the header BG1 words at00F2.
                // Rasterize with the header in one pass: transparent card
                // corners reveal BG2, not pixels of the replaced cream tiles.
                var card=battle.Enemies[preview];Card(card.Attack,card.Defense,card.Style,0xF2);
            }
        }

        void DrawPlanningGround(int actor, int physical = 0)
        {
            if (game.State.Flying || !art.PlanningGround.TryGetValue(actor, out var ground) ||
                PcPlanningFormation.GroundPosition(art, actor, physical) is not {} position) return;
            var paletteMap = game.BattleVisualMap;
            if (!art.PlanningPalettes.TryGetValue(paletteMap, out var palette)) return;
            var pixels = new byte[ground.Indices.Length * 4];
            for (var pixel = 0; pixel < ground.Indices.Length; pixel++)
            {
                var color = ground.Indices[pixel];
                if (color == 0) continue;
                if (color >= palette.Length) throw new InvalidDataException("Planning ground palette index is unavailable.");
                var rgb = palette[color];
                for (var channel = 0; channel < 3; channel++)
                { var value = (rgb >> (channel * 5)) & 31; pixels[pixel * 4 + channel] = (byte)(value << 3 | value >> 2); }
                pixels[pixel * 4 + 3] = 255;
            }
            Blit(pixels, ground.Width, 8, position.X, position.Y);
        }

        void EnemyRows()
        {
            // 02:E19A and01:AF27/AFC2: source X-held panel and physical-row order.
            Border(0x84, 28, 12);
            Label(art.Labels, 0x17, 0xD8); Label(art.Labels, 0x1C, 0xEC);
            int[] rows = [0x208, 0x188, 0x288, 0x108, 0x308];
            for (var index = 0; index < battle.Enemies.Count; index++)
            {
                var current = battle.Enemies[index];
                if (!current.BattlePresent || current.Unavailable || current.Hp == 0) continue;
                var destination = rows[Math.Clamp(current.FormationSlot, 0, 4)];
                var fighter = hud.Enemies[index];
                Label(art.ActorLabels, fighter.Id, destination,index);
                if (game.ScouterActive)
                {
                    WordNumber(fighter.Hp, destination + 0x10);
                    WordNumber(fighter.Ki, destination + 0x1A);
                }
                else Gauge(fighter.Hp, fighter.MaxHp, destination + 0x10);
                PackedNumber(fighter.Bp, destination + 0x22, 6);
            }
        }

        void PartyRows(int first, bool details = true)
        {
            // Reserve a separator after seven-character hero names. On the
            // split screen the roster extends one tile to the left instead.
            int pad = customParty ? 2 : 0;
            Label(art.Labels, 0x17, 0xD6 + pad); Label(art.Labels, 0x1C, 0xEA + pad);
            for (var row = 0; row < 3 && first + row < partyRows.Length; row++)
            {
                var index = partyRows[first + row];
                var fighter = hud.Party[index];
                var destination = 0x108 + row * 0x80 - (details ? pad : 0);
                var name = (int?)fighter.MenuNameIndex ?? game.State.Party[index].RosterIdentity ?? game.State.Party[index].Curve;
                if (name is { } nameIndex && art.Labels.ContainsKey(nameIndex)) Label(art.Labels,nameIndex,destination);
                else Label(art.ActorLabels,fighter.Id,destination);
                WordNumber(fighter.Hp, destination + 14 + pad);
                WordNumber(fighter.Ki, destination + 24 + pad);
                PackedNumber(fighter.Bp, destination + 0x22 + pad, 6);
                if (selection.Orders.Any(order => order.Player == index)) Put(destination - 2, 0x252F);
                if (fighter.Hp == 0 || fighter.Unavailable) Put(destination + (customParty ? -0x34 : 12), 0x2130);
                if (game.State.Party[index].PowerCard is not null) Put(destination + 0x30, 0x2132);
            }
        }

        void Selected()
        {
            Window(0x27);
            Label(art.Labels, 0x18, 0x116); Label(art.Labels, 0x19, 0x122);
            Label(art.Labels, 0x1D, 0x1A2); Label(art.Labels, 0x1C, 0x222);
            Resource(0x2A, 0x9A, 0);
            var fighter = hud.Party[playerIndex];
            var current = game.State.Party[playerIndex];
            ByteNumber(current.Level, 0x196);
            Fraction(fighter.Hp, fighter.MaxHp, 0x128);
            Fraction(fighter.Ki, fighter.MaxKi, 0x1A8);
            PackedNumber(fighter.Bp, 0x228, 6);
            if (current.Status >= 128) Put(0x21A, 0x2130);
            if ((current.ToRecord(game.Data).SlotFlags & 0x20) != 0) Put(0x21C, 0x2132);
            if (selection.Orders.Any(order => order.Player == playerIndex && order.Target == PcSession.AllBattleTargets))
                Put(0x21E, 0x2916);
            Resource(0x2C, 0x19A);
            Resource(0x20 + current.ToRecord(game.Data).FavoriteCardStyle, 0x19C);
            if (!game.DrawModPortrait(result, playerIndex, 104, 15)) Portrait(fighter.Id, 120, 31);
        }

        // Orders keep their original card indices until the atomic commit.
        // Display only the remaining compact hand, as01:C2AE/C30E do.
        // Jump exercises retain stable card IDs for existing saves, but source
        // 01:C2AE/C30E closes the gap before returning to the command panel.
        int HandSlot(int card) => Enumerable.Range(0,card).Count(index=>
            !selection.Orders.Any(order=>order.Card==index)&&!selection.SpReservations.Any(row=>row.Card==index)&&
            (!(game.InKingKaiTraining||game.InGravityTraining||game.InPiccoloTraining)||!battle.UsedCards.Contains(index)));

        void Hand()
        {
            var bank = game.Data.BattleArtwork!;
            for (var index = 0; index < game.State.Hand.Count; index++)
            {
                if (selection.Orders.Any(order => order.Card == index) || selection.SpReservations.Any(row=>row.Card==index) ||
                    (game.InKingKaiTraining || game.InGravityTraining || game.InPiccoloTraining) &&
                    battle.UsedCards.Contains(index)) continue;
                var card = game.State.Hand[index];
                Card(card.Attack, card.Defense, card.Style, 0x5D4 + HandSlot(index) * 8);
            }
        }

        void Items()
        {
            var stock = game.State.Inventory;
            var count = Math.Min(8, stock.Count - selection.Item / 8 * 8);
            var layout = art.Windows[0x0B];
            Border(layout.Destination, 10, Math.Max(4, count * 2 + 2));
            var first = selection.Item / 8 * 8;
            for (var row = 0; row < count; row++)
                Label(art.ItemLabels, stock[first + row].Id, 0x108 + row * 0x80);
            Cursor(0x0B, selection.Item - first);
            if (stock.Count == 0) Text("No items", 0x108, 8);
            if (stock.Count > 0)
            {
                Window(0x0E);
                Label(art.ItemLabels, stock[Math.Clamp(selection.Item, 0, stock.Count - 1)].Id, 0x1A0);
                var targetsEnemy = game.BattleItemTargetsEnemies(selection.Item);
                var fighters = targetsEnemy ? hud.Enemies : hud.Party;
                if ((uint)selection.ItemTarget < fighters.Length)
                {
                    var target = fighters[selection.ItemTarget];
                    if (!targetsEnemy && game.State.Party[selection.ItemTarget].Curve is >= 128 and int hero)
                        Label(art.Labels, hero, 0x22E);
                    else Label(art.ActorLabels, target.Id, 0x22E,targetsEnemy ? selection.ItemTarget : -1);
                    if (targetsEnemy && game.OpponentAt(selection.ItemTarget)?.Portrait is {} targetFace)
                        Blit(targetFace,32,32,160,31);
                    else if (targetsEnemy || !game.DrawModPortrait(result, selection.ItemTarget, 160, 31))
                        Portrait(target.Id, 176, 47, art.ItemPortraits);
                }
                if (selection.Wish is { } wish)
                {
                    Border(0x390, 22, 8);
                    Text("Cards", 0x3D4, 16); Text("Level", 0x454, 16); Text("Enemy HP", 0x4D4, 16);
                    Put(0x3D2 + wish * 0x80, 0x2928);
                }
                if (selection.Drop)
                {
                    Border(0x390, 22, 6); Text("Drop?", 0x3D4, 16);
                    Text("Yes   No", 0x454, 16); Put(0x452 + (selection.DropYes ? 0 : 12), 0x2928);
                }
            }
        }

        void CombatHud()
        {
            // 1D:805C/83EC uses a five-row top panel and the lower caption/card band.
            art.CombatTiles.CopyTo(tiles, 0);
            if(battle.Presentation?.TrainingCaption is not null)
            {
                var display=game.TrainingCaptionDisplayMemory();
                for(var i=0;i<tiles.Length;i++)tiles[i]=(ushort)display.ReadWord(0x3000+i*2);
            }
            var left = hud.Party[playerIndex];
            var right = hud.Enemies[enemyIndex];
            Portrait(left.Id, 32, 191, art.LeftPortraits);
            // Effect68 is Goku's own scene. Its original lower-right band
            // remains clear through every transformation caption.
            // 1D:85AE selects UI resource96 for the spaceship, retaining the real exercise identity.
            if (game.ActiveSuperSaiyan is null) Portrait(game.InGravityTraining ? 0x96 : right.Id, 224, 191, art.RightPortraits);
            Values(left, 0x8C);
            if (game.ScouterActive) Values(right,0xA6);
            else Gauge(right.Hp,right.MaxHp,0xA6);
            Favorite(left.Favorite ?? game.State.Party[playerIndex].BattleFavorite ?? game.Data.Actor(left.Id).Favorite,0x144);
            Favorite(right.Favorite ?? game.State.Battle!.Enemies[enemyIndex].BattleFavorite ?? game.Data.Actor(right.Id).Favorite,0x174);
            var leftCard = game.State.Party[playerIndex];
            var rightCard = game.State.Battle!.Enemies[enemyIndex];
            var enemyAttacks = battle.EventCursor < battle.Events.Count && battle.Events[battle.EventCursor].EnemyActor;
            if (enemyAttacks) { LeftCard(); RightCard(); }
            else { RightCard(); LeftCard(); }
            void LeftCard() => Card(left.CardAttack ?? leftCard.Attack, left.CardDefense ?? leftCard.Defense,
                left.CardStyle ?? leftCard.Style, 0x9A);
            void RightCard() => Card(right.CardAttack ?? rightCard.Attack, right.CardDefense ?? rightCard.Defense,
                right.CardStyle ?? rightCard.Style, 0x1E);
            if (!trainingEffect && game.NativeBattleCaption() is null && caption is { Length: > 0 })
                Text(WrapCaption(caption,18,3), 0x5CE, 18, 3);
        }

        void Favorite(int favorite,int destination)
        {
            var tile=art.FavoriteTiles[favorite&7];
            Put(destination+2,tile); Put(destination+4,(ushort)(tile+1));
            Put(destination+0x42,(ushort)(tile+14)); Put(destination+0x44,(ushort)(tile+15));
            Put(destination,0xD17); Put(destination+6,0xC95);
            Put(destination+0x40,0xCA2); Put(destination+0x46,0xD18);
        }

        void CopyPower(int destination, Span<ushort> row)
        {
            int start = destination / 2;
            for (int i = start; i < start + 7; i++)
                row[i] = tiles[i] == 1 ? (ushort)0x2801 : tiles[i];
        }

        void Values(PcBattleHudFighter fighter, int destination)
        {
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 7; column++) Put(destination + row * 0x80 + column * 2, 1);
            PackedNumber(fighter.Hp,destination,7,0x0400,zeroDigit:true);
            PackedNumber(fighter.Ki,destination+0x80,7,0x0400,zeroDigit:true);
            PackedNumber(fighter.Bp,destination+0x100,7,0x0400,zeroDigit:true);
            Put(destination + 0x40, 0x8D); Put(destination + 0x42, 0x8E);
            Put(destination + 0xC0, 0x8C); Put(destination + 0xC2, 0x8B);
        }

        void Card(int attack, int defense, int style, int destination)
        {
            if (attack is < 0 or > 9 || defense is < 0 or > 9 || style is < 0 or > 7) return;
            // Source cards share BG1 tiles with values and can overlap. Their
            // source-ordered writes must finish before a single raster pass.
            Resource(0x27, destination, 8);
            Resource(attack + 0x0F, destination, 8);
            Resource(style == 7 ? 0x43 : style + 0x20, destination + 0x82);
            Resource(defense + 0x17, destination + 0x104, 8);
        }

        void Resource(int id, int destination, int? attribute = null)
        {
            var resource = art.Resources[id | (attribute ?? 255) << 8];
            for (var row = 0; row < resource.Rows; row++)
            for (var column = 0; column < resource.Columns; column++)
                Put(destination + row * 64 + column * 2, resource.Words[row * resource.Columns + column]);
        }

        void Portrait(int id, int x, int y, Dictionary<int, PcBattleUiSprite>? images = null)
        {
            if ((images ?? art.Portraits).TryGetValue(id, out var sprite))
                interfaceSprites.Add((sprite.Pixels, sprite.Width, sprite.Height, x + sprite.OriginX, y + sprite.OriginY, sprite.Priority));
        }
        void Window(int command)
        {
            if (!art.Windows.TryGetValue(command, out var window) || window.Width < 2 || window.Height < 2) return;
            int extra = customParty && command == 0x26 ? 1 : 0;
            Border(window.Destination - extra * 2, window.Width + extra, window.Height);
        }
        void Border(int destination, int columns, int rows)
        {
            for (var y = 0; y < rows; y++)
            for (var x = 0; x < columns; x++)
            {
                var tile = y == 0 ? x == 0 ? 0x2832 : x == columns - 1 ? 0x2834 : 0x2833 :
                    y == rows - 1 ? x == 0 ? 0x283B : x == columns - 1 ? 0x283D : 0x283C :
                    x == 0 ? 0x2835 : x == columns - 1 ? 0x2836 : 0x2801;
                Put(destination + y * 64 + x * 2, (ushort)tile);
            }
        }
        void SupportWindow(int id)
        {
            var window=art.RaditzSupport!.Windows[id]; Border(window.Destination,window.Width,window.Height);
        }
        void SupportCursor(int id,int row)
        { Put(art.RaditzSupport!.Windows[id].Cursor+row*0x80,(ushort)((game.FrameCounter&8)==0?0x2927:0x2928)); }
        void Template(int id)
        {
            foreach (var (word, index) in art.Templates[id].Select((word, index) => (word, index)))
                if (word != 0) tiles[index] = word;
        }
        void Cursor(int command, int row)
        {
            if (game.PlanningCursorVisible&&art.Windows.TryGetValue(command, out var window))
                Put(window.Cursor + row * 0x80 - (customParty && command == 0x26 ? 2 : 0), (ushort)((game.PlanningCursorClock & 8) == 0 ? 0x2927 : 0x2928));
        }
        void Label(Dictionary<int, byte[]> labels, int id, int destination,int opponentIndex = -1)
        {
            if (labels == art.ActorLabels && game.OpponentAt(opponentIndex) is {} mod && mod.Actor.Id == id)
            {
                Text(mod.Actor.Name, destination, 7);
                return;
            }
            if (!labels.TryGetValue(id, out var glyphs)) return;
            foreach (var glyph in glyphs) { Glyph(glyph, destination); destination += 2; }
        }
        void Glyph(int glyph, int destination)
        {
            if (glyph is >= 0xA0 and < 0xE8)
            {
                Put(destination - 64, (ushort)(0x2400 | (glyph < 0xD2 ? 0x40 : 0x41)));
                glyph -= glyph < 0xB9 ? 0x97 : glyph < 0xD2 ? 0x70 : glyph < 0xD7 ? 0xB5 : 0x7A;
            }
            Put(destination, (ushort)(0x2400 | glyph));
        }
        void Text(string text, int destination, int columns, int rows = 1, bool skipSpaces = false)
        {
            var x = 0; var y = 0;
            for (var at = 0; at < text.Length && y < rows;)
            {
                if (text[at] == '\n' || x == columns)
                { x = 0; y++; if (text[at] == '\n') { at++; continue; } if (y == rows) break; }
                var length = at + 1 < text.Length && art.Glyphs.ContainsKey(text.Substring(at, 2)) ? 2 : 1;
                if (!skipSpaces || text[at] != ' ')
                    Glyph(art.Glyphs.GetValueOrDefault(text.Substring(at, length), art.Glyphs["?"]),
                        destination + y * 0x80 + x * 2);
                x++; at += length;
            }
        }
        void PackedNumber(long value,int destination,int lastDigit,int attributes=0x2400,bool zeroDigit=false)
        {
            if(game.Content.ModStory!=null && value>9999999)
            {
                Text(PcBattleUiNumbers.CompactPower(value),destination,7);
                return;
            }
            foreach(var glyph in PcBattleUiNumbers.PackedGlyphs(unchecked((int)value),lastDigit,false,zeroDigit))
            {Put(destination,(ushort)(attributes|glyph));destination+=2;}
        }
        void ByteNumber(int value,int destination)
        {
            foreach(var glyph in PcBattleUiNumbers.ByteGlyphs(value))
            {Put(destination,(ushort)(0x2400|glyph));destination+=2;}
        }
        int WordNumber(int value,int destination,bool zeroDigit=true)
        {
            var glyphs=value==0&&!zeroDigit?Array.Empty<byte>():PcBattleUiNumbers.WordGlyphs(value);
            foreach(var glyph in glyphs){Put(destination,(ushort)(0x2400|glyph));destination+=2;}
            return destination;
        }
        void Fraction(int value,int maximum,int destination)
        {
            var end=WordNumber(value,destination);
            Put(end,0x248F);WordNumber(maximum,end+2,zeroDigit:false);
        }
        void Gauge(int hp, int maximum, int destination)
        {
            var source=PcBattleUiNumbers.GaugeTiles(hp,maximum);
            for(var index=0;index<source.Length;index++) Put(destination+index*2,source[index]);
        }
        void Put(int destination, ushort word)
        {
            if ((uint)destination < 2048) tiles[destination / 2] = word;
        }
        void Blit(byte[] pixels, int width, int height, int left, int top, bool hudOnly = false, byte[]? objectPriority = null)
        {
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var source = (y * width + x) * 4;
                if (hudOnly && top + y is >= 40 and <= 166) continue;
                if (pixels[source + 3] == 0 || (uint)(left + x) >= Width || (uint)(top + y) >= Height) continue;
                var destination = (top + y) * Width + left + x;
                if (objectPriority is not null)
                {
                    var priority = objectPriority[y * width + x];
                    if (!playback) priority = priority switch { 3 => 2, 6 => 3, 9 => 6, 12 => 9, _ => 0 };
                    if (priority <= priorities[destination]) continue;
                    priorities[destination] = priority;
                }
                pixels.AsSpan(source, 4).CopyTo(result.AsSpan(destination * 4, 4));
            }
        }
    }

    public static void Rasterize(PcBattleUiData art, ReadOnlySpan<ushort> tiles, Span<byte> result,
        int scrollY = 0, int firstHiddenRow = -1, int lastHiddenRow = -1, int scrollX = 0,
        Span<byte> pixelPriorities = default, bool mode0 = false)
    {
        var height = result.Length / (Width * 4);
        if (tiles.Length != 1024 || result.Length != Width * height * 4 || height is < 1 or > 239 ||
            !pixelPriorities.IsEmpty && pixelPriorities.Length != Width * height)
            throw new ArgumentException("Wrong original battle interface surface.");
        for (var y = 0; y < height; y++)
        for (var x = 0; x < Width; x++)
        {
            // Original scanline zero is cropped in the standard frame raster.
            if (y >= firstHiddenRow && y <= lastHiddenRow) continue;
            var sourceY = (y + 1 + scrollY) & 255;
            var sourceX = (x + scrollX) & 255;
            var word = tiles[sourceY / 8 * 32 + sourceX / 8];
            if (word == 0) continue;
            var row = (sourceY & 7) ^ ((word & 0x8000) == 0 ? 0 : 7);
            var bit = (sourceX & 7) ^ ((word & 0x4000) == 0 ? 7 : 0);
            var address = (word & 1023) * 16 + row * 2;
            if (address + 1 >= art.Font.Length) throw new InvalidDataException("Battle interface tile outside font.");
            var color = ((art.Font[address] >> bit) & 1) | (((art.Font[address + 1] >> bit) & 1) << 1);
            if (color == 0) continue;
            var rgb = art.Palette[((word >> 10) & 7) * 4 + color];
            var destination = (y * Width + x) * 4;
            if (!pixelPriorities.IsEmpty)
                pixelPriorities[y * Width + x] = mode0 ? (byte)((word & 0x2000) != 0 ? 11 : 8)
                    : (byte)((word & 0x2000) != 0 ? 10 : 1);
            for (var channel = 0; channel < 3; channel++)
            { var value = (rgb >> (channel * 5)) & 31; result[destination + channel] = (byte)(value << 3 | value >> 2); }
            result[destination + 3] = 255;
        }
    }
}
