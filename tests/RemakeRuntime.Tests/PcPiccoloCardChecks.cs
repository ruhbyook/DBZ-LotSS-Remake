using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcPiccoloCardChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var guards=0;var timed=0;var contexts=0;var rounds=0;var hostChecks=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Pin(int address,params byte[] bytes)=>Check(Enumerable.Range(0,bytes.Length).All(i=>source.ReadByte(address+i)==bytes[i]),"Original Piccolo source body "+address.ToString("X"));
        Check(source.ReadWord(0x01DC1E+29*2)==0xED2E&&source.ReadByte(0x01C584+29)==128,"Original Piccolo item29 dispatch and battle-only attribute");
        Pin(0x01ED2E,0xAD,0x3C,7,0x20,0x44,0xBF,0x3E,0xED,0x5D,0xED,0x54,0xDD,0xC6,0xED,0xDE,0xED);
        Pin(0x01EDC6,0x22,0x30,0xB1,1,0xC2,0x20,0xA9,1,1,0x9D,0x14,0x0E,0xE2,0x20,0x9D,0x16,0x0E,0x22,0xE6,0xF0,1,0x4C,0x54,0xDD);
        Pin(0x01DD54,0xA9,48,0x4C,0x50,0xF1);Pin(0x01EDDE,0x22,0xCF,0xDD,1,0xA9,19,0x22,0x70,0xBE,1);
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Piccolo card canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Piccolo exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action<PcSession> action)
        {var saved=g.Save();try{action(g);}catch(Exception e)when(e is ArgumentException or InvalidOperationException or InvalidDataException){Check(g.Save()==saved,"Piccolo rejection atomic");guards++;return;}throw new InvalidOperationException("Invalid Piccolo command accepted");}
        void Bad(PcSession g,Action<PcSave> action)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;action(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Piccolo owner accepted");}
        PcSession Fixture(int slot=0,int physical=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(18);
            var enemy=g.State.Battle!.Enemies[0];enemy.FormationSlot=physical;g.State.Battle.Enemies=[enemy];g.State.EnemyCardIdentities[physical]=enemy.Id;enemy.Attack=8;enemy.Defense=6;enemy.Style=5;
            g.State.Inventory=Enumerable.Range(0,24).Select(i=>new PcInventoryItem(0,(byte)(128+i))).ToList();g.State.Inventory[slot]=new(29,128);return g;
        }
        PcCard Project(PcCard card,int physical)
        {
            // Project the pinned original LDA/STA operands onto a physical
            // record; no CPU or production weakening helper is used.
            var m=new EffectVmMemory(new byte[0x20000]);var offset=physical*32;m.WriteByte(0xE14+offset,card.Attack);m.WriteByte(0xE15+offset,card.Defense);m.WriteByte(0xE16+offset,card.Style);
            var value=source.ReadWord(0x01EDCD);m.WriteWord(source.ReadWord(0x01EDD0)+offset,value);m.WriteByte(source.ReadWord(0x01EDD5)+offset,value&255);
            return new((byte)m.ReadByte(0xE14+offset),(byte)m.ReadByte(0xE15+offset),(byte)m.ReadByte(0xE16+offset));
        }
        PcCard Card(PcFighter e)=>new(e.Attack,e.Defense,e.Style);
        for(byte a=1;a<=8;a++)for(byte d=1;d<=8;d++)for(byte style=0;style<8;style++)
        {
            var g=Fixture();var enemy=g.State.Battle!.Enemies[0];var before=new PcCard(a,d,style);enemy.Attack=a;enemy.Defense=d;enemy.Style=style;var expected=Project(before,0);
            g.UseBattleItem(0,0);for(var tick=1;tick<=49;tick++){g.TickCardUtility();Check(Card(g.State.Battle.Enemies[0])==(tick<=48?before:expected),"Original48-tick pre-wait followed by selected physical-card write");}vectors++;
        }
        string Stable(PcSession g)
        {var n=JsonNode.Parse(g.Save())!.AsObject();foreach(var key in new[]{"CardUtility","Ticks","Inventory"})n.Remove(key);foreach(var e in n["Battle"]!["Enemies"]!.AsArray())foreach(var key in new[]{"Attack","Defense","Style"})e!.AsObject().Remove(key);return n.ToJsonString();}
        foreach(var slot in new[]{0,23})foreach(var physical in new[]{1,4})foreach(var already in new[]{false,true})
        {
            var g=Fixture(slot,physical);var target=g.State.Battle!.Enemies[0];if(already)target.Attack=target.Defense=target.Style=1;
            var other=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(target))!;other.FormationSlot=physical==4?1:4;other.Attack=7;other.Defense=8;other.Style=7;g.State.Battle.Enemies.Insert(0,other);g.State.EnemyCardIdentities[other.FormationSlot]=other.Id;
            var enemyBefore=Card(target);var otherBefore=Card(other);var stable=Stable(g);var stock=g.State.Inventory.ToArray();var clock=g.State.Ticks;
            Check(g.BattleItemTargetsEnemies(slot)&&g.BattleItemTargets(slot).SequenceEqual(new[]{0,1})&&!g.CanUseFieldUtility(slot),"Piccolo offers living enemy array targets with sparse physical identities");
            Step(g,x=>x.UseBattleItem(slot,1));Check(g.State.CardUtility is{Item:29,EnemyTarget.Index:1}&&!g.CanOpenBattleItems&&!g.CanOpenCharacterTools&&!g.CanAttemptRun&&g.AvailableSkills(0,0).Count==0,"Confirmed enemy item owns planning without spending a round or stock");
            Refuse(g,x=>x.UseBattleItem(slot,1));Refuse(g,x=>x.UseBattleItem(slot,0));Refuse(g,x=>x.CommitRound([new(0,0,0,0)]));Refuse(g,x=>x.TickBattleClock());Refuse(g,x=>x.ConfirmCardUtility());Refuse(g,x=>x.TryRun());
            var current=g.Save();Check(!g.Move(0,1)&&!g.ToggleFlight()&&g.Save()==current,"Piccolo effect does not allow field movement");
            if(slot==23&&physical==4&&!already)File.WriteAllText(PcCapturePaths.State(content,output,"piccolo-card-0"),g.Save());
            for(var tick=1;tick<=97;tick++)
            {
                Step(g,x=>x.TickCardUtility());timed++;
                Check(Card(g.State.Battle!.Enemies[1])==(tick<=48?enemyBefore:Project(enemyBefore,physical))&&Card(g.State.Battle.Enemies[0])==otherBefore,"Only selected physical enemy changes; compact-array index never aliases another slot");
                Check(g.CardUtilityActive==(tick<97)&&g.State.Inventory.SequenceEqual(tick<97?stock:stock.Where((_,i)=>i!=slot))&&g.State.Ticks==clock+tick&&Stable(g)==stable,"One exact stock debit on source teardown;HP,Ki,BP,XP,hand,RNG,round,events,economy and flags preserved");
                if(slot==23&&physical==4&&!already&&tick is 47 or 48 or 49 or 95 or 96)File.WriteAllText(PcCapturePaths.State(content,output,$"piccolo-card-{tick}"),g.Save());
            }
            Check(g.CanOpenBattleItems&&g.State.Inventory.Count==23,"Piccolo returns native battle control after97ticks");Refuse(g,x=>x.TickCardUtility());contexts++;
        }
        var guard=Fixture();Refuse(guard,x=>x.UseBattleItem(0,-1));Refuse(guard,x=>x.UseBattleItem(-1,0));Refuse(guard,x=>x.UseBattleItem(24,0));Refuse(guard,x=>x.UseBattleItem(0,1));
        foreach(var unavailable in new[]{0,1,2})
        {var g=Fixture();var e=g.State.Battle!.Enemies[0];if(unavailable==0)e.Hp=0;else if(unavailable==1)e.Unavailable=true;else e.BodyFlags=128;Check(g.BattleItemTargets(0).Count==0,"KO/unavailable/occupied enemy has no card target");Refuse(g,x=>x.UseBattleItem(0,0));}
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(29,128)];Refuse(field,x=>x.UseFieldUtility(0));Refuse(field,x=>x.UseBattleItem(0,0));
        var busy=Fixture();busy.State.Battle!.Events.Add(new(0,true,0,0,0,false,false));Refuse(busy,x=>x.UseBattleItem(0,0));
        foreach(var phase in new[]{0,48,49,96})
        {
            var g=Fixture();g.UseBattleItem(0,0);for(var i=0;i<phase;i++)g.TickCardUtility();
            foreach(var edit in new Action<PcSave>[] {s=>s.CardUtility!.EnemyTarget=null,s=>s.CardUtility!.EnemyTarget!.Index=-1,s=>s.CardUtility!.EnemyTarget!.Index=1,s=>s.CardUtility!.EnemyTarget!.PhysicalSlot=4,s=>s.CardUtility!.EnemyTarget!.Identity++,s=>s.CardUtility!.EnemyTarget!.Card=null!,s=>s.CardUtility!.EnemyTarget!.Card=new(0,1,1),s=>s.CardUtility!.EnemyTarget!.Card=new(1,9,1),s=>s.CardUtility!.EnemyTarget!.Card=new(1,1,8),s=>s.CardUtility!.Cursor=1,s=>s.CardUtility!.Timer=48,s=>s.CardUtility!.Timer=-1,s=>s.CardUtility!.Phase=PcCardUtilityPhase.Announcement,s=>s.CardUtility!.InventoryCount--,s=>s.Inventory[0]=new(29,129),s=>s.Hand[0]=new(8,8,7),s=>s.Battle!.Round++,s=>s.Battle!.Enemies[0].Hp=0,s=>s.Battle!.Enemies[0].Unavailable=true,s=>s.Battle!.Enemies[0].BodyFlags=128,s=>s.Dialogue=new(){Script=27}})Bad(g,edit);
            Bad(g,s=>s.Battle!.Enemies[0].Attack=phase>=49?(byte)8:(byte)1);
        }
        var old=Fixture();old.State.Inventory[0]=new(25,210);old.UseBattleItem(0,-1);Bad(old,s=>s.CardUtility!.EnemyTarget=new());
        foreach(var weakened in new[]{false,true})
        {
            var g=Fixture();var e=g.State.Battle!.Enemies[0];e.Id=4;g.State.EnemyCardIdentities[0]=4;e.Hp=e.MaxHp=60000;e.Bp=100;e.Ki=e.MaxKi=200;e.Status=0;e.Attack=e.Defense=8;e.Style=5;
            foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=1000;p.Ki=p.MaxKi=200;p.Status=0;}g.State.Hand[0]=new(1,8,0);
            if(weakened){Step(g,x=>x.UseBattleItem(0,0));while(g.CardUtilityActive)g.TickCardUtility();}else g.State.Ticks+=97;
            var ki=e.Ki;Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            File.WriteAllText(PcCapturePaths.State(content,output,$"piccolo-card-round-diagnostic-{weakened}"),g.Save());var expectedAction=content.Data.ResolveEnemyAction(4,weakened?0:1,(byte)(weakened?1:8),(byte)(weakened?1:5)).ActionId;
            Check(g.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Damage&&e.Action==expectedAction),"Source card mode change reaches real native enemy physical/Ki action selection");
            Check(weakened?g.State.Battle.Enemies[0].Ki==ki:g.State.Battle.Enemies[0].Ki<ki,"Physical weakened card suppresses Ki casting without inventing an item Ki drain");
            File.WriteAllText(PcCapturePaths.State(content,output,$"piccolo-card-round-{weakened}"),g.Save());
        }
        var room=content.Data.Rooms.Single(r=>r.Door==108);var shop=PcSession.New(content,skipOpening:true);shop.State.TestAssisted=true;shop.State.Map=room.ExteriorMap;shop.State.X=room.ReturnX;shop.State.Y=room.ReturnY;shop.State.Zeni=999;Step(shop,x=>x.EnterRoom(room.Door));
        var npc=room.Npcs.Single(n=>content.Data.Npcs.Single(d=>d.Id==n.Id).Rules.Any(r=>r.Kind=="message"&&r.Value==27));shop.State.X=npc.X;shop.State.Y=npc.Y+8;shop.State.Facing=1;Step(shop,x=>x.Talk());Step(shop,x=>x.AdvanceDialogue());Step(shop,x=>x.ChooseShopMode(PcShopMode.Buy));var row=shop.ShopStock.Single(i=>i.Item==29);Step(shop,x=>x.TradeShop(row.Slot,false));Check(shop.State.Inventory.Last()==new PcInventoryItem(29,128),"Actual mapped merchant supplies the source battle-only Piccolo card");Step(shop,x=>x.LeaveShop());Step(shop,x=>x.AdvanceDialogue());Step(shop,x=>x.ExitRoom());shop.BeginBattle(18);Step(shop,x=>x.UseBattleItem(x.State.Inventory.Count-1,0));while(shop.CardUtilityActive)shop.TickCardUtility();
        foreach(var tick in new[]{0,47,48,49,95,96})
        {
            var input=PcCapturePaths.State(content,output,$"piccolo-card-{tick}");var bytes=File.ReadAllBytes(input);var report=Path.Combine(PcCapturePaths.Root(content,output),$"piccolo-card-{tick}-host.json");DbzLotss.RemakePc.PcInstallVerification.Saved(content,input,report);var result=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report));Check(result.GetProperty("Passed").GetBoolean()&&result.GetProperty("CardUtilityTicks").GetInt32()==97-tick&&bytes.SequenceEqual(File.ReadAllBytes(input)),"Saved-host helper resumes both48-tick windows and teardown read-only");hostChecks++;
        }
        return [$"Independent Piccolo card: {vectors} original value/style projections,{contexts} full-bag/sparse-slot contexts,{timed} canonical timed steps,{futures} exact saved futures,{guards} malformed/atomic guards,{rounds} actual native physical/Ki-selection rounds,{hostChecks} read-only saved-host continuations and real merchant purchase. Original target menu/palette/animation/audio/global cadence and full earned campaign acceptance remain open."];
    }
}
