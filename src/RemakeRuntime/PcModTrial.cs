namespace DbzLotss.RemakeRuntime;

public sealed record PcModTrial(int Map,int? Door,string? Location,int X,int Y,string? Event,int Step,
    bool Battle,PcModAlly[] Party,string[] Flags,int[] Bag,int Zeni);

public sealed partial class PcSession
{
    // Private Studio starts are built from the checked project, never a player save.
    public static PcSession StartTrial(PcContent content,PcModTrial start)
    {
        var book=content.ModStory ?? throw new InvalidDataException("A story project is required.");
        var game=New(content,skipOpening:true);
        var s=game.State;
        s.Dialogue=null;
        s.TestAssisted=true;
        if (start.Party.Length is <1 or >9 || start.Party.DistinctBy(p=>p.Curve).Count()!=start.Party.Length ||
            start.Bag.Length>24 || start.Zeni is <0 or >999)
            throw new InvalidDataException("Check the playtest party, bag and money.");
        s.Party=start.Party.Select(game.CreateModAlly).ToList();
        s.Inventory=start.Bag.Select(id=>new PcInventoryItem(id,game.Data.Items.Single(i=>i.Id==id).Attributes)).ToList();
        s.Zeni=start.Zeni;
        foreach (var flag in start.Flags) s.StoryFlags.Add("mod-flag:"+flag);
        if (start.Location is {} map) game.TravelMod(map,null);
        else if (start.Door is int door)
        {
            var room=game.Data.Rooms.Single(r=>r.Door==door);
            s.Map=room.ExteriorMap; s.X=room.ReturnX; s.Y=room.ReturnY;
            game.EnterRoom(door);
        }
        else { s.Map=start.Map; game.SeedFieldTravel(s.Map); }
        s.X=start.X; s.Y=start.Y;
        if(s.ModLocation!=null && !game.ModMap.Open(s.X,s.Y))
            (s.X,s.Y)=(game.ModMap.StartX,game.ModMap.StartY);
        if (start.Event is {} key)
        {
            if (book.Field.TryGetValue(key,out var ev))
            {
                s.ModChapter=ev.Chapter;
                if (ev.Requires!=null) s.StoryFlags.Add("mod-event:"+ev.Requires);
                if (ev.IfFlag!=null) s.StoryFlags.Add("mod-flag:"+ev.IfFlag);
                if (ev.Training!=null) { game.StartCourse(ev); return game; }
                if (ev.Shop!=null) { game.OpenProjectShop(ev); return game; }
            }
            if(!book.Events.TryGetValue(key,out var rows) || (uint)start.Step>=rows.Length)
                throw new InvalidDataException("This scenario needs a new event or starting step.");
            s.ModEvent=new(){Id=key,Step=start.Step};
            if (start.Battle) game.BeginStoryBattle(book.Events[key][start.Step].Encounter ??
                throw new InvalidDataException("Choose a battle step."));
            else game.EnterModStep(s.ModEvent);
        }
        return game;
    }

    public IEnumerable<string> DebugKeys()
    {
        if(!State.TestAssisted || Content.ModStory is not {} book)return [];
        var steps=book.Definitions.Values.SelectMany(s=>s).ToArray();
        var rules=steps.SelectMany(s=>s.Sequence?.Rules??[]).ToArray();
        return rules.Where(r=>r.Kind is "Set" or "Add" or "Subtract" or "At least" or "Below" or "Equals").Select(r=>r.Name)
            .Concat((State.Variables??[]).Keys.Where(PcModFiles.ValidId))
            .Concat(steps.SelectMany(s=>new[]{s.IfFlag,s.SetFlag,s.ClearFlag})
                .Concat(book.Field.Values.SelectMany(e=>new[]{e.IfFlag,e.UnlessFlag}))
                .Concat(rules.Where(r=>r.Kind.StartsWith("Flag ")).Select(r=>r.Name))
                .Where(x=>x!=null).Select(x=>"flag:"+x)).Distinct().Order().ToArray();
    }
    public string TrialValue(string key)=>key+" = "+(key.StartsWith("flag:")?HasModFlag(key[5..]).ToString():(State.Variables?.GetValueOrDefault(key)??0).ToString());
    public void AdjustTrial(string key,int delta)
    {
        if(!DebugKeys().Contains(key))return;
        if(key.StartsWith("flag:"))
        {
            if(delta>0)State.StoryFlags.Add("mod-"+key);else State.StoryFlags.Remove("mod-"+key);
            EnsureSagaLanding();
        }
        else
        {
            var vars=State.Variables??=[];
            vars[key]=Math.Clamp(vars.GetValueOrDefault(key)+delta,0,int.MaxValue);
        }
    }

    // Explore a copy. Choices fork at the original dialogue cursor. No trial
    // action writes a save slot or consumes the running session's RNG.
    public string[] ProbeTrial()
    {
        if(!State.TestAssisted || State.ModEvent==null)return ["Start an event or battle before running a route test."];
        var results=new List<string>();
        var paths=new Queue<(string Save,string Name,int Choice)>();
        paths.Enqueue((Save(),"Start",-1));
        while(paths.Count>0 && results.Count<32)
        {
            var (snapshot,name,answer)=paths.Dequeue();
            try
            {
                var sim=Restore(Content,snapshot);
                if(answer>=0)sim.ChooseDialogue(answer);
                string outcome="Limit reached";
                for(int tick=0;tick<256;tick++)
                {
                    var s=sim.State;
                    if(s.ModEvent==null){outcome="Complete on "+(s.ModLocation?.Id??"map "+s.Map);break;}
                    if(sim.ModFilmActive || sim.ModCueActive){sim.SkipTrialScene();continue;}
                    if(s.Dialogue is {} d)
                    {
                        if(d.Choice!=null)
                        {
                            for(int i=0;i<Math.Max(2,sim.Responses.Length) && results.Count+paths.Count<32;i++)
                                paths.Enqueue((sim.Save(),name+" > "+(i+1),i));
                            outcome="Choice";break;
                        }
                        sim.AdvanceDialogue();continue;
                    }
                    if(s.Battle is {} battle)
                    {
                        if(battle.Presentation!=null){sim.SkipTrialScene();continue;}
                        if(battle.EventCursor<battle.Events.Count){sim.AdvanceEvent();continue;}
                        if(sim.ModBattlePage!=null){sim.AdvanceModBattle();continue;}
                        if(s.Phase==PcPhase.Defeat){outcome="Defeat at step "+(s.ModEvent.Step+1);break;}
                        if(s.Phase==PcPhase.Victory)
                        {
                            if(!sim.VictoryPresentationActive && !sim.BeginVictoryPresentation()){outcome="Reward pending";break;}
                            for(int i=0;i<4000 && sim.VictoryPresentationActive;i++){sim.ConfirmVictoryPresentation();sim.TickVictoryPresentation();}
                            continue;
                        }
                        if(battle.Round>40){outcome="Check balance or phase gates (40 rounds)";break;}
                        sim.CommitAutomaticRound();continue;
                    }
                    outcome="Manual input at step "+(s.ModEvent.Step+1);break;
                }
                results.Add(name+"    "+outcome);
            }
            catch(Exception e){results.Add(name+"    "+e.Message);}
        }
        return [..results];
    }

    public IEnumerable<string> TrialReport()
    {
        var s=State;
        yield return $"{s.ModLocation?.Id??"Map "+s.Map}    ({s.X}, {s.Y})     Chapter   {s.ModChapter??"-"}     Tick   {s.Ticks}";
        if(s.ModEvent is {} e)
        {
            yield return $"Event   {e.Id}    Step   {e.Step+1}     Phases complete   {e.Phase}";
            if(CurrentModStep is {} step)
            {
                if(step.IfFlag!=null)yield return $"Flag   {step.IfFlag}    {HasModFlag(step.IfFlag)}";
                foreach(var rule in step.Sequence?.Rules??[])
                    yield return $"{rule.Kind}   {rule.Name}   {rule.Value}    {(Passes(rule)?"Ready":"Blocked")}";
                if(s.Battle is {} battle && step.Boss is {} boss)
                {
                    yield return $"Round   {battle.Round}     Objective   {boss.Goal?.Kind??"Defeat all"}";
                    foreach(var phase in boss.Phases.Skip(e.Phase))
                        yield return $"Round {phase.Round}   {phase.When?.Kind??"Any"}    {(battle.Round>=phase.Round && PhaseReady(phase.When,battle)?"Ready":"Waiting")}";
                }
            }
        }
        foreach(var p in s.Party)yield return $"Party   {p.Id}   Level {p.Level}    HP {p.Hp}/{p.MaxHp}    KI {p.Ki}/{p.MaxKi}    BP {p.Bp}";
        foreach(var kv in s.Variables??[])yield return $"{kv.Key}    {kv.Value}";
        foreach(var f in s.StoryFlags.Where(x=>x.StartsWith("mod-")).Order())yield return f;
        if(Content.ModStory is {} book)
        foreach(var entry in book.Field.Values.Where(x=>x.Location==s.ModLocation?.Id && (x.Location!=null || x.Map==s.Map)))
        {
            string reason=entry.Requires!=null && !EventDone(entry.Requires) ? "Needs "+entry.Requires :
                entry.IfFlag!=null && !HasModFlag(entry.IfFlag) ? "Needs flag "+entry.IfFlag :
                entry.UnlessFlag!=null && HasModFlag(entry.UnlessFlag) ? "Hidden by "+entry.UnlessFlag :
                entry.Chapter!=null && entry.Chapter!=s.ModChapter ? "Needs chapter "+entry.Chapter :
                !entry.Repeat && EventDone(entry.Id) ? "Done" : entry.Trigger;
            yield return $"{entry.Id}    ({entry.X}, {entry.Y})    {reason}";
        }
    }

    public bool SkipTrialScene()
    {
        if(ModFilmActive && CurrentFilm is {} film)
        {
            ActiveFilmCursor=new(film.Id,film.Shots.Length,0);
            timedSounds.Clear();
            return true;
        }
        if(State.ModEvent==null || ShopOpen)return false;
        if(State.Dialogue is {} d)
        {
            if(d.Choice!=null || d.PendingGift!=null)return false;
            if(ModCueActive)
            {
                for(int i=0;i<3600 && d.WaitTicks>0 && ReferenceEquals(State.Dialogue,d);i++)TickDialogue();
            }
            else if(d.WaitTicks==0)ConfirmDialogue();
            return true;
        }
        if(State.Battle is not {} b || b.EventCursor>=b.Events.Count)return false;
        // Run presentation completion hooks instead of clearing live graphics state.
        for(int i=0;i<1800 && BattlePresentationActive;i++)
        {
            if(NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})
                ConfirmNativeSelection();
            else if(!NativeSuperSaiyanSceneActive && SuperSaiyanNeedsConfirmation)ConfirmSuperSaiyanCaption();
            // Confirmations set input bits. A tick lets the scene consume them.
            TickMotionAudioRelease();
            if(State.Phase==PcPhase.Battle)TickBattleClock();
            TickBattlePresentation();
        }
        if(BattlePresentationActive)return true;
        while(b.EventCursor<b.Events.Count && b.RewardReceipt==null && ReferenceEquals(State.Battle,b))
        {
            int before=b.EventCursor;
            AdvanceEvent();
            if(b.EventCursor==before)break;
        }
        return true;
    }
}
