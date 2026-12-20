using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

internal static class PcGohanReactionChecks
{
    internal static string[] Run(PcContent content, byte[] rom, string output)
    {
        var data=content.Data; var conditions=0; var damageCases=0; var progressCases=0; var futures=0; var rounds=0; var guards=0; var refreshes=0;var refreshedSkills=0;var allyRounds=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> command)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Gohan canonical save");command(game);command(copy);Check(game.Save()==copy.Save(),"Gohan exact saved future");_=PcSession.Restore(content,game.Save());futures++;}
        BattleRecord Gohan(int level=11,long bp=500)=>new(){SlotFlags=192,CardId=9,Level=(byte)level,BaseBattlePower=bp,CurrentHp=80,MaxHp=100,CurrentKi=1000,MaxKi=1000,Control=128};
        foreach(var level in new[]{10,11})foreach(var bp in new[]{500,1677721,1677722})foreach(var offset in new[]{-1,0,1})foreach(var hp in new[]{9,10,19,20})foreach(var max in new[]{100,201})foreach(var ready in new[]{false,true})foreach(byte control in new byte[]{0,128})foreach(byte previous in new byte[]{0,64,128})
        {
            var p=Gohan(level,bp);p.Control=control;var wounded=new BattleRecord{SlotFlags=(byte)(ready?192:128),CardId=0,CurrentHp=hp,MaxHp=max};
            var e=new BattleRecord{SlotFlags=64,CardId=17,BaseBattlePower=Math.Min(0xFFFFFF,bp*10+offset)};
            var actual=PcGohanReactions.Prepare(previous,[p,wounded],[e]);var expected=PcGohanReference.Prepare(rom,previous,[p,wounded],[e]);
            Check(actual==expected,"IDA-derived level11,10x BP/24-bit overflow,HP<20 andstrict10xHP thresholds");conditions++;
        }
        foreach(var identity in new[]{0,9,16,63,66,76,77})foreach(byte control in new byte[]{0,127,128})
        {
            var first=Gohan();first.CardId=(byte)identity;first.Control=control;var second=Gohan();var foe=new BattleRecord{SlotFlags=64,CardId=17,BaseBattlePower=5000};
            Check(PcGohanReactions.Prepare(0,[first,second],[foe])==PcGohanReference.Prepare(rom,0,[first,second],[foe]),"First ready base-class9,forms/body andunselected first-record rule");conditions++;
        }
        foreach(var id in new[]{0,9,16,63,66,76,77})foreach(var enemy in new[]{false,true})foreach(byte state in new byte[]{0,1,17,64,81,128})foreach(byte status in new byte[]{0,128})foreach(byte latch in new byte[]{0,1,2,3})
        {
            var actor=Gohan();actor.CardId=(byte)id;actor.StatusCounter=status;
            var delta=TurnProgression.ResolveDelta(actor,!enemy,0,state,0,latch,data.Combat.ProgressProfiles[id],data.Combat.ProgressDeltas);
            Check(delta==PcGohanReference.Progress(rom,actor,enemy,state,latch),"Unchanged source completion progress:rage30,status70,ordinary profiles");progressCases++;
        }
        foreach(var id in new[]{0,9,16,63,66,76,77})foreach(var enemy in new[]{false,true})foreach(byte state in new byte[]{0,64,81,128})foreach(byte scale in new byte[]{0,10,127,128,255})foreach(byte modifier in new byte[]{1,4,255})foreach(var follow in new[]{false,true})
        {
            var actor=Gohan();actor.CardId=(byte)id;actor.CardAttack=6;actor.Mode=0;actor.ActionMetadata=255;actor.ActionScale=scale;
            var target=new BattleRecord{SlotFlags=64,CardId=17,BaseBattlePower=500,CurrentHp=2000,MaxHp=2000,CardDefense=5,DefenseScale=30};
            var expected=PcReferenceCombat.Calculate(rom,actor,target,74,0,0,modifier,0,enemy,follow,forcedHits:1,physicalSideData:false,gohanState:state);
            var actual=DamageFormula.Calculate(new(){AttackerEffectiveBattlePower=CardBattlePower.CalculateEffectiveBattlePower(actor,id=>(CardBattlePower.GetOriginalCardAttribute(id)&128)!=0),DefenderEffectiveBattlePower=CardBattlePower.CalculateEffectiveBattlePower(target,id=>(CardBattlePower.GetOriginalCardAttribute(id)&128)!=0),AttackCardValue=actor.CardAttack,DefenseCardValue=target.CardDefense,AttackScale=scale,AttackScaleModifier=modifier,DoubleAttackScale=PcGohanReactions.DoublesScale(actor,enemy,state),DefenseScale=target.DefenseScale,TargetMaxHp=target.MaxHp,Entry=follow?DamageFormulaEntry.ShiftBy4:DamageFormulaEntry.ShiftBy3});
            Check(actual.Damage==expected.Damage&&actual.Rank==expected.Rank,$"Unchanged source rage damage id{id},enemy{enemy},state{state},scale{scale},modifier{modifier},follow{follow}: {actual.Damage}/{actual.Rank} vs {expected.Damage}/{expected.Rank}");damageCases++;
        }
        foreach(byte state in new byte[]{1,2,3,17,18,19,64,81,128,129})foreach(var enemy in new[]{false,true})foreach(byte status in new byte[]{0,128})
        {
            var actor=Gohan();actor.StatusCounter=status;var next=state;var reaction=PcGohanReactions.Select(actor,enemy,ref next);
            var expected=enemy||status>=128||state>=64||(state&3)==0?PcGohanReaction.None:(state&16)==0?PcGohanReaction.Fear:PcGohanReaction.Rage;
            Check(reaction==expected&&next==(state|(reaction==PcGohanReaction.Fear?128:reaction==PcGohanReaction.Rage?64:0)),"One-time fear/rage reaction andstatus ordering");conditions++;
        }
        foreach(var id in new[]{0,1,9,10,11,12,13,15,16,57,61,62,63,64,65,66,67,68,69,70,71,74,76,77})foreach(var seed in new[]{1,17,123,321,1024,4096,8191,65535})foreach(var ki in new[]{0,5,60000})foreach(byte cursor in new byte[]{0,3,6})
        {
            var actor=Gohan();actor.CardId=(byte)id;actor.CurrentKi=ki;actor.ActionCursor=cursor;actor.SlotFlags=208;actor.Control=160;actor.FavoriteCardStyle=(byte)data.Actor(id).Favorite;
            var random=new OriginalRandomState((ushort)seed,(ushort)(seed^0xA537));var expected=PcGohanReference.Refresh(rom,actor,(ushort)seed,(ushort)(seed^0xA537));
            var action=PcPlayerCardRefresh.Refresh(data,actor,random);
            Check((actor.CardAttack,actor.CardDefense,actor.Mode,actor.Control,actor.SlotFlags,actor.ActionCursor,action.ActionId,action.Metadata,action.Scale,random.Attack,random.Defense)==(expected.Attack,expected.Defense,expected.Mode,expected.Control,expected.Flags,expected.Cursor,expected.Action,expected.Metadata,expected.Scale,expected.AttackRandom,expected.DefenseRandom),$"Unchanged source player extra-card refresh id{id},seed{seed},ki{ki},cursor{cursor}");
            refreshes++;if(action.ActionId!=0)refreshedSkills++;
        }
        Check(refreshedSkills>0,"Source-selected Ki skills witnessed onextra action cards");
        PcSession Fixture(int level,bool wound=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,9,1,level)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=60000;p.Bp=1000;
            g.BeginBattle(74);foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=wound?1:10000;e.Ki=0;e.Style=0;}
            if(wound)p.Hp=19;g.State.Hand[0]=new(8,8,5);_=PcSession.Restore(content,g.Save());return g;
        }
        foreach(var level in new[]{10,11})foreach(var wound in new[]{false,true})
        {
            var g=Fixture(level,wound);var before=g.State.Party[0].ToRecord(data);var skill=g.AvailableSkills(0,0).First(s=>s>0&&g.SkillCost(0,0,s)>0);before.ActionId=(byte)data.ResolveAction(9,skill,8).ActionId;
            var expectedKi=PcGohanReference.CompletionKi(rom,before);var bp=g.State.Party[0].Bp;var xp=g.State.Party[0].Experience;
            Step(g,x=>x.CommitRound([new(0,0,skill,0)]));rounds++;
            var b=g.State.Battle!;var kind=level<11?PcBattleEventKind.GohanFear:PcBattleEventKind.GohanRage;
            Check(b.Events.Count(e=>e.Kind==kind)==1,"Native round emits exactlyone Gohan reaction");
            Check((b.GohanState&(level<11?128:64))!=0&&g.State.Party[0].Bp==bp&&g.State.Party[0].Experience==xp,"Reaction retains battle flag withoutpermanentBP/XP growth");
            if(level<11)Check(!b.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Action==before.ActionId&&e.Kind==PcBattleEventKind.Damage)&&g.State.Party[0].Ki==expectedKi,"Fear skips selectedskill butcharges original chosenKi cost");
            else Check(b.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Action==before.ActionId&&e.Kind==PcBattleEventKind.Damage),"Rage continues the selectedattack");
            File.WriteAllText(PcCapturePaths.State(content,output,$"gohan-{level}-{(wound?"wound":"power")}-reaction"),g.Save());
            foreach(byte invalid in new byte[]{4,16|64,192,255})
            {var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;saved.Battle!.GohanState=invalid;try{PcSession.Restore(content,JsonSerializer.Serialize(saved));}catch(InvalidDataException){guards++;continue;}throw new InvalidOperationException("Malformed Gohan flags accepted");}
            while(b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());
            if(g.State.Phase==PcPhase.Battle)
            {
                g.State.Party[0].Hp=g.State.Party[0].MaxHp;g.State.Hand[0]=new(8,8,0);
                var nextTarget=g.State.Battle!.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable&&e.BattlePresent); Step(g,x=>x.CommitRound([new(0,0,0,nextTarget)]));rounds++;b=g.State.Battle!;
                Check(b.GohanState==(level<11?128:64)&&!b.Events.Any(e=>e.Kind is PcBattleEventKind.GohanFear or PcBattleEventKind.GohanRage),"Next round retains highstate only;no duplicate warning orfear skip");
                while(b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());
                File.WriteAllText(PcCapturePaths.State(content,output,$"gohan-{level}-{(wound?"wound":"power")}-next-round"),g.Save());
            }
        }
        // First-impact support for ordinary ally techniques reached by the
        // original extra-card cursor. Split/projectile continuation and full
        // multi-target/animation fidelity remain separate unfinished coverage.
        foreach(var entry in new[]{(Id:10,Curve:3,Skills:new[]{1}),(Id:11,Curve:4,Skills:new[]{4,5}),(Id:12,Curve:6,Skills:new[]{2}),(Id:13,Curve:5,Skills:new[]{1,2,3}),(Id:67,Curve:3,Skills:new[]{4})})
        foreach(var skill in entry.Skills)foreach(byte attack in new byte[]{3,8})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,entry.Id,entry.Curve,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=60000;p.Bp=10000;g.BeginBattle(74);
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Status=129;}
            g.State.Hand[0]=new(attack,8,5);Check(g.AvailableSkills(0,0).Contains(skill),"Original ally action is selectable andaffordable");
            var action=data.ResolveAction(entry.Id,skill,attack);Step(g,x=>x.CommitRound([new(0,0,skill,x.BattleOrderTargets(0,0,skill).First())]));allyRounds++;
            Check(g.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Action==action.ActionId),"Actual native ally technique completes firstimpact withoutunported-action failure");
            if(entry.Id==13&&skill==3)Check(g.State.Party[0].Hp==60000&&!g.State.Battle.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.SelfDestruct),"Source3A Goodbye preserves its caster on hit or miss while stunned foes cannot retaliate");
        }
        // Paralysis wins the selection check and consumes the turn without
        // falsely triggering fear/rage or looping on zero progress.
        var stunned=Fixture(11);stunned.State.Party[0].Status=129;
        Step(stunned,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(stunned.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.StatusSkipped)&&!stunned.State.Battle.Events.Any(e=>e.Kind is PcBattleEventKind.GohanFear or PcBattleEventKind.GohanRage),"Status precedes Gohan reaction andfinishes withsource70 progress");
        return [$"Independent Gohan fear/rage: {conditions} IDA-derived condition/reaction cases, {damageCases} unchanged-source damage comparisons, {progressCases} unchanged-source progress comparisons, {refreshes} original extra-card refresh comparisons ({refreshedSkills} skills), {rounds} actual Gohan rounds, {allyRounds} ally first-impact rounds, {guards} malformed guards and {futures} exact saved futures pass. Fear pays chosen Ki, rage doubles byte attack scale, high bits persist without duplicate warnings; existing source70 status completion is retained. Ally projectile continuations/multi-target fidelity remain open. Altered stats are assisted components,not earned campaign or full presentation/audio acceptance."];
    }
}
