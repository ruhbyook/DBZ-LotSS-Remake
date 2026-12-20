namespace DbzLotss.RemakeRuntime;

public sealed partial class PcModStoryBook
{
    internal Dictionary<string,PcModStoryStep[]> Definitions { get; } = new();
    internal Dictionary<string,PcModFieldEvent> Field { get; } = new();
    internal Dictionary<string,PcModMap> Maps { get; } = new();

    private void IndexMaps(PcGameData data, PcModStory story)
    {
        if (story.Maps is not { Length: <= MapLimit }) throw new InvalidDataException("Use up to 1024 maps.");
        foreach (var m in story.Maps)
        {
            if (m == null || !PcModFiles.ValidId(m.Id) || m.Id == "return" || !Maps.TryAdd(m.Id,m))
                throw new InvalidDataException("Choose a unique map ID.");
            m.Validate(data);
        }
    }

    private void IndexSteps(PcGameData data, string id, PcModStoryStep[] steps)
    {
        Definitions.Add(id,steps);
        var labels = new HashSet<string> { "end" };
        bool Sprite(string name) => data.Images.Any(i => i.Id == name && i.Width <= 128 && i.Height <= 128);
        for (int i = steps.Length-1; i >= 0; --i)
        {
            var step = steps[i] ?? throw new InvalidDataException("Missing step in " + id);
            if(step.Transform is {} change && (change.MinLevel is <0 or >99 ||
                change.Hp is <0 or >9999 || change.Ki is <0 or >9999 || change.Bp is <0 or >999999999 || change.PreviousBp is <0 or >999999999 ||
                change.SpriteCurve is int sprite && !Heroes.Any(h=>h.Curve==sprite && h.Fighter!=null) ||
                change.Failure!=null && !labels.Contains(change.Failure)))
                throw new InvalidDataException("Check the form, level, bonuses and fallback in "+id);
            CheckBeat(data,step,steps);
            CheckDirector(data,step);
            CheckSequence(step,labels);
            CheckActions(data,step,labels,$"{id} step {i+1}");
            if ((step.Yes == null) != (step.No == null) ||
                step.Yes != null && (step.Next != null || step.Opponent != null || step.Encounter != null) ||
                new[] { step.Yes,step.No,step.Next,step.Otherwise }.Any(t => t != null && !labels.Contains(t)) ||
                step.Label != null && (!PcModFiles.ValidId(step.Label) || !labels.Add(step.Label)))
                throw new InvalidDataException($"{id} step {i+1}: choose yes/no or next, pointing to later labels or end.");
            if (step.Travel is {} destination && destination != "return" && !Maps.ContainsKey(destination))
                throw new InvalidDataException("Unknown destination " + destination);
            ValidateExtensionStep(id, step);
            if (step.Film is {} film && (step.Cue != null || !Films.ContainsKey(film)))
                throw new InvalidDataException($"Check film '{film}' in {id}. Use a film or a cue per step.");
            if (step.Cue is {} cue && (!Sprite(cue.Image) || cue.FinalImage != null && !Sprite(cue.FinalImage) ||
                cue.Frames is < 1 or > 96 || new[] {cue.FromX,cue.FromY,cue.ToX,cue.ToY}.Any(v => v is < -128 or > 384)))
                throw new InvalidDataException("Check the cutscene sprites, screen coordinates and duration (1..96 frames).");
            if (step.Leave is int leaving && !ValidCurve(leaving) ||
                step.Join is {} ally && (!data.Actors.Any(a => a.Id == ally.Actor) ||
                    !data.Curves.Any(c => c.Id == ally.Curve && c.Levels.Any(l => l.Level == ally.Level)) &&
                    !Heroes.Any(h => h.Curve == ally.Curve && h.Levels.Any(l => l.Level == ally.Level)) && !Saga.Growth.Any(g=>g.Curve==ally.Curve && g.Rows.Any(r=>r.Level==ally.Level))) ||
                step.Transform is {} form && (!ValidCurve(form.Curve) || !data.Actors.Any(a => a.Id == form.Actor)))
                throw new InvalidDataException("Check the party actors, levels and curves in " + id);
        }
    }
}

public sealed partial class PcSession
{
    private PcModStoryStep? CurrentModStep => State.ModEvent is {} p ? Content.ModStory!.Definitions[p.Id][p.Step] : null;
    public bool ModCueActive => State.Dialogue is { WaitTicks: > 0 } && CurrentModStep?.Cue != null;

    private void EnterModStep(PcModStoryProgress progress)
    {
        var step = CurrentModStep!;
        if(step.Sequence is {} seq && !seq.Rules.All(Passes))
        {
            if(seq.Failure==null)LeaveModEvent();else NextModStep(progress,seq.Failure);
            return;
        }
        if (step.IfFlag != null && !HasModFlag(step.IfFlag))
        {
            NextModStep(progress, step.Otherwise);
            return;
        }
        if (step.Transform is {MinLevel:>0} change &&
            !State.Party.Any(p=>p.Curve==change.Curve && p.Level>=change.MinLevel) &&
            !(step.Join?.Curve==change.Curve && step.Join.Level>=change.MinLevel &&
              State.Party.Count<9 && !State.Party.Any(p=>p.Curve==change.Curve)))
        {
            if (change.Failure is null or "end") LeaveModEvent();
            else NextModStep(progress,change.Failure);
            return;
        }
        if (step.Reward is {} reward && !ApplyReward(reward))
        {
            // The default exit leaves a one-time quest available for another try.
            if (reward.Failure=="end") LeaveModEvent();
            else NextModStep(progress,reward.Failure);
            return;
        }
        if(step.Beat?.Team is {} team) SwitchTeam(team);
        Intervene(step.Action);
        ApplySequence(step.Sequence);
        if (step.Travel is {} destination) TravelMod(destination, step.Arrival);
        if (step.Chapter != null) State.ModChapter = step.Chapter;
        if (step.SetFlag != null) State.StoryFlags.Add("mod-flag:" + step.SetFlag);
        if (step.ClearFlag != null) State.StoryFlags.Remove("mod-flag:" + step.ClearFlag);
        if (step.Join != null || step.Leave != null || step.Transform != null)
        {
            // Keep the campaign roster parked. Participants retain earned XP and damage.
            // Match on the progression curve, which survives form changes and save/load.
            if (!step.Permanent) progress.OriginalParty ??= [.. State.Party];
            if (step.Join is {} join && State.Party.Count < 9 && !State.Party.Any(p => p.Curve == join.Curve))
            {
                var old = progress.OriginalParty?.FirstOrDefault(p => p.Curve == join.Curve)
                    ?? State.ModReserve?.FirstOrDefault(p => p.Curve == join.Curve);
                if (step.Permanent && old != null) State.ModReserve?.Remove(old);
                State.Party.Add(old ?? CreateModAlly(join));
            }
            if (step.Leave is int curve && State.Party.Any(p => p.Curve != curve && p.Hp > 0 && p.CanReceiveOrders))
            {
                if (step.Permanent && State.Party.FirstOrDefault(p => p.Curve == curve) is {} ally)
                    (State.ModReserve ??= []).Add(ally);
                State.Party.RemoveAll(p => p.Curve == curve);
            }
            if (step.Transform is {} form && State.Party.FirstOrDefault(p => p.Curve == form.Curve) is {} target)
            {
                if (!step.Permanent)
                {
                    progress.OriginalForms ??= new();
                    progress.OriginalForms.TryAdd(form.Curve,target.Id);
                    (progress.PriorBoosts??=[]).TryAdd(form.Curve,target.ActiveForm);
                }
                target.Id = form.Actor;
                SwitchBoost(target,form.Hp+form.Ki+form.Bp==0 && form.SpriteCurve==null ? null : form);
            }
        }
        EnsureSagaLanding();
        StartMessage(Content.ModStory!.Events[progress.Id][progress.Step].Script);
        if (step.Cue != null) State.Dialogue!.WaitTicks = step.Cue.Frames;
    }

    // Only migrate exact legacy totals. Preserve earned bonuses, damage and
    // custom stats. Never replace a live battle's power or its backup.
    private void AlignSavedHeroPower()
    {
        if (Content.ModStory is not {} book || book.Heroes.Length == 0) return;
        foreach (var p in State.Party.Concat(State.ModReserve ?? []))
        {
            if (p.NamekHpBonus != 0 || p.PowerCard != null || p.BattlePowerBackup != null || p.Kaioken != null) continue;
            var hero = book.Heroes.FirstOrDefault(h => h.Curve == p.Curve);
            if (hero?.PreviousBaseBp is not {} old || p.Level < 1 || p.Level > old.Length ||
                old[p.Level-1] == 0 || p.Bp - (p.ActiveForm?.Bp ?? 0) != old[p.Level-1]) continue;
            if (p.ActiveForm is {} form && form.PreviousBp == null)
            {
                var replacement = book.Definitions.Values.SelectMany(steps => steps)
                    .Select(step => step.Transform).FirstOrDefault(f => f?.PreviousBp == form.Bp && f.Accepts(form));
                if (replacement != null) p.ActiveForm = replacement;
            }
            p.Bp = Math.Min(999999999L, hero.Levels.Take(p.Level).Sum(l => (long)l.Bp) + (p.ActiveForm?.Bp ?? 0));
        }
    }

    private void ValidateForms()
    {
        foreach(var p in State.Party.Concat(State.ModReserve ?? []))
            if (p.ActiveForm is {} form && (form.Curve!=p.Curve || Content.ModStory==null ||
                !Content.ModStory.Definitions.Values.Any(steps=>steps.Any(step=>step.Transform?.Accepts(form)==true || step.Action?.Form?.Accepts(form)==true || step.Boss?.Phases.Any(p=>p.Action?.Form?.Accepts(form)==true)==true))))
                throw new InvalidDataException("This save needs its project transformation.");
    }

    private static void SwitchBoost(PcFighter p,PcModForm? form)
    {
        // Preserve damage and spent KI. A new form replaces the previous bonus.
        int hp=p.MaxHp,ki=p.MaxKi;
        p.MaxHp=Math.Clamp(hp-(p.ActiveForm?.Hp??0)+(form?.Hp??0),1,65535);
        p.MaxKi=Math.Clamp(ki-(p.ActiveForm?.Ki??0)+(form?.Ki??0),0,65535);
        if(p.Hp>0)p.Hp=Math.Clamp(p.Hp+p.MaxHp-hp,1,p.MaxHp);
        p.Ki=Math.Clamp(p.Ki+p.MaxKi-ki,0,p.MaxKi);
        p.Bp=Math.Clamp(p.Bp-(p.ActiveForm?.Bp??0)+(form?.Bp??0),1,999999999);
        p.ActiveForm=form;
    }

    // Only the original END transition grants credit. A fresh chapter, a team
    // switch or reloading a mod save must never pay the same credit again.
    private void PrepareNamekAllies()
    {
        foreach (var hero in Content.ModStory!.Heroes)
        {
            if (hero.FromNamek is not {} link || State.Party.Any(p => p.Curve == hero.Curve) ||
                State.ModReserve?.Any(p => p.Curve == hero.Curve) == true) continue;

            // Prefer the live team over the older stored copy, including KO'd allies.
            var source = State.Party.Concat(State.StoredParty).Concat(State.ModReserve ?? [])
                .FirstOrDefault(p => (p.RosterIdentity ?? p.Curve) == link.SourceCurve && !p.IsVegetaSupport);
            if (source == null) continue;
            var ally = CreateModAlly(new(link.Actor, hero.Curve, link.Level));
            // Preserve earned differences on the chapter's scale. Limit pre-training
            // to 10% of starting stats and less than one full level of XP.
            long power = source.BattlePowerBackup ?? source.Bp;
            ally.Bp = Math.Min(999999999L, ally.Bp + Math.Min(power, ally.Bp) / 10);
            ally.NamekHpBonus = Math.Min(source.MaxHp, ally.MaxHp) / 10;
            ally.Hp = ally.MaxHp = ally.FormHp(ally.MaxHp);
            ally.Ki = ally.MaxKi = Math.Min(65535, ally.MaxKi + Math.Min(source.MaxKi, ally.MaxKi) / 10);
            var levels = Data.Curves.Single(c => c.Id == hero.Curve).Levels;
            if (link.Level < levels.Length)
                ally.Experience += Math.Min(source.Experience / 10, levels[link.Level].Experience - ally.Experience - 1);
            (State.ModReserve ??= []).Add(ally);
        }
    }

    private PcFighter CreateModAlly(PcModAlly join)
    {
        var ally = PcFighter.Create(Data,join.Actor,join.Curve,join.Level);
        if (join.Level > 1 && join.Level<=Data.Combat.LevelCaps[join.Curve])
        {
            var levels = Data.Curves.Single(c => c.Id == join.Curve).Levels.Take(join.Level);
            ally.Bp = Math.Min(999999999L,levels.Sum(row => (long)row.Bp));
            ally.Ki = ally.MaxKi = levels.Sum(row => row.Ki) & 65535;
        }
        return ally;
    }

    private void RestoreModParty(PcModStoryProgress progress)
    {
        if (progress.OriginalParty == null) return;
        State.Party = progress.OriginalParty.Select(original =>
        {
            var current = State.Party.FirstOrDefault(p => p.Curve == original.Curve) ?? original;
            if (original.Curve is int curve && progress.OriginalForms?.TryGetValue(curve,out var actor) == true)
            {
                current.Id = actor;
                if (progress.PriorBoosts?.TryGetValue(curve,out var old)==true) SwitchBoost(current,old);
            }
            return current;
        }).ToList();
    }

    internal void DrawModCue(byte[] pixels,int width,int height)
    {
        if (CurrentModStep?.Cue is not {} cue || State.Dialogue is not {} dialogue) return;
        int remaining = dialogue.WaitTicks;
        int Interpolate(int from,int to) => to + (from-to)*remaining/cue.Frames;
        PcModMap.Sprite(Content,pixels,width,height,remaining == 0 ? cue.FinalImage ?? cue.Image : cue.Image,
            Interpolate(cue.FromX,cue.ToX),Interpolate(cue.FromY,cue.ToY));
    }

    private bool TryStepEvent()
    {
        if (State.Flying || State.ModEvent != null || Content.ModStory is not {} book) return false;
        if (ResidentStep(book)) return true;
        foreach (var npc in StoryModNpcs)
        {
            if (Math.Abs(npc.X-State.X) > 6 || Math.Abs(npc.Y-State.Y) > 6) continue;
            var scene = book.ByNpc[npc.Id];
            if (scene.Trigger != "step" || State.ModStepContact == scene.Id) continue;
            State.ModStepContact = scene.Id;
            State.ModEvent = new() { Id = scene.Id };
            EnterModStep(State.ModEvent);
            return true;
        }
        if (State.ModStepContact is {} last && !book.Residents.ContainsKey(last) && (!book.Field.TryGetValue(last,out var old) ||
            Math.Abs(old.X-State.X)>6 || Math.Abs(old.Y-State.Y)>6)) State.ModStepContact = null;
        return false;
    }
}
