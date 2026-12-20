using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCardUtilityChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var data=new OriginalFieldEncounterData(source);var vectors=0;var ticks=0;var futures=0;var guards=0;var contexts=0;var hostChecks=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Card utility canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Card utility identical saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action<PcSession> command)
        {var saved=g.Save();try{command(g);}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Utility refusal is atomic");guards++;return;}throw new InvalidOperationException("Invalid utility command accepted");}
        void Bad(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid utility save accepted");}
        void Pin(int address,params byte[] bytes)=>Check(Enumerable.Range(0,bytes.Length).All(i=>source.ReadByte(address+i)==bytes[i]),"Original utility source body "+address.ToString("X"));
        Check(source.ReadWord(0x01DC1E+21*2)==0xEB73&&source.ReadWord(0x01DC1E+24*2)==0xEC4C&&source.ReadWord(0x01DC1E+25*2)==0xEC51,"Original Bubbles and both Turtle dispatch entries");
        Pin(0x01C599,0x40,0x40,0x44,0x85,0xD2,0x25);
        Pin(0x01EB7F,0xA9,0x80,0x8D,0xBE,1);
        Pin(0x01EC4C,0x22,0x73,0xEB,1,0x6B);
        Pin(0x02D33C,0xEE,0xBE,1,0xA9,0x85,0xCD,0xBE,1,0xB0,3,0x9C,0xBE,1,0x6B);
        Pin(0x01EC5D,0xA9,0x60,0x22,0x50,0xF1,1);
        Pin(0x01EC6B,0xB9,0x44,1,0x85,0,0xB9,0x43,1,0x99,0x44,1,0xA5,0,0x99,0x43,1,0x6B);
        Pin(0x01EC7C,0xA9,0x20,0x22,0xC5,0xE0,1);
        EffectVmMemory Memory(int counter,int map=11)
        {var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,map);m.WriteByte(0x1BC,1);m.WriteByte(0xD8B,1);m.WriteByte(0xD8A,255);m.WriteByte(0x1BE,counter);return m;}
        for(var counter=0;counter<256;counter++)
        {
            var m=Memory(counter);var expected=new OriginalFieldEncounters(data,m).ExecuteTick();var actual=PcEncounterAvoidance.Advance((byte)counter);
            Check(actual.Counter==m.ReadByte(0x1BE)&&actual.Active==(counter>=128)&&actual.Suppressed==(expected.Outcome==OriginalFieldEncounterOutcome.Suppressed),"Every suppression byte including wrap matches unchanged original encounter routine");vectors++;
        }
        foreach(var gate in new[]{0,1,2,3,4,5})
        {var m=Memory(128);switch(gate){case 0:m.WriteByte(0xD8B,0);break;case 1:m.WriteByte(0x716,1);break;case 2:m.WriteByte(0x51,1);break;case 3:m.WriteByte(0xAA,5);break;case 4:m.WriteByte(0xD8A,0);break;case 5:m.WriteByte(0xD8A,1);m.WriteByte(0x51,14);break;}new OriginalFieldEncounters(data,m).ExecuteTick();Check(m.ReadByte(0x1BE)==128,"Original blocked or ineligible attempt retains suppression lifetime");vectors++;}
        foreach(var counter in new[]{0,128,132,133})
        {var m=Memory(counter,24);m.WriteByte(0x170,1);m.WriteByte(0x1B0,5);m.WriteByte(0x1B1,2);var expected=new OriginalFieldEncounters(data,m).ExecuteTick();Check(expected.Outcome==(counter==0?OriginalFieldEncounterOutcome.ScriptRequested:counter==133?OriginalFieldEncounterOutcome.BattleRequested:OriginalFieldEncounterOutcome.Suppressed)&&m.ReadByte(0x1B0)==(counter==133?6:5)&&m.ReadByte(0x1B1)==(counter==0?3:2),"Protection expiry bypasses special chase request for one chance but counts ordinary encounter");vectors++;}
        for(byte a=1;a<=8;a++)for(byte d=1;d<=8;d++)for(byte style=0;style<8;style++)
        {
            // Direct projection of pinned EC6A operands, independent of native Swap.
            var m=Memory(0);m.WriteByte(0x143,a);m.WriteByte(0x144,d);m.WriteByte(0x145,style);var temporary=m.ReadByte(source.ReadWord(0x01EC6C));m.WriteByte(source.ReadWord(0x01EC74),m.ReadByte(source.ReadWord(0x01EC71)));m.WriteByte(source.ReadWord(0x01EC79),temporary);
            Check(PcTurtleCardRules.Swap(new(a,d,style))==new PcCard((byte)m.ReadByte(0x143),(byte)m.ReadByte(0x144),(byte)m.ReadByte(0x145)),"Every attack/defense/style projection matches original physical-card operands");vectors++;
        }
        PcSession Fixture(bool battle,int item,int slot=1)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;if(battle)g.BeginBattle(18);
            g.State.Inventory=Enumerable.Range(0,24).Select(i=>new PcInventoryItem(0,(byte)(128+i))).ToList();g.State.Inventory[slot]=new(item,content.Data.Items.Single(i=>i.Id==item).Attributes);
            g.State.Hand=[new(1,8,0),new(8,1,5),new(3,6,7),new(5,5,2),new(2,7,4)];return g;
        }
        void Use(PcSession g,int slot){if(g.State.Phase==PcPhase.Battle)g.UseBattleItem(slot,-1);else g.UseFieldUtility(slot);}
        string Stable(PcSession g)
        {var n=JsonNode.Parse(g.Save())!;foreach(var key in new[]{"CardUtility","Hand","Inventory","Ticks","EncounterAvoidance"})n.AsObject().Remove(key);return n.ToJsonString();}
        foreach(var battle in new[]{false,true})foreach(var slot in new[]{0,1,23})
        {
            var g=Fixture(battle,25,slot);var hand=g.State.Hand.ToArray();var stock=g.State.Inventory.ToArray();var before=Stable(g);var clock=g.State.Ticks;
            Step(g,x=>Use(x,slot));Check(g.CardUtilityActive&&!g.CanOpenFieldItems&&!g.CanOpenBattleItems&&!g.CanOpenCharacterTools&&!g.CanAttemptRun,"Timed item owns field/battle/character/run control");
            Refuse(g,x=>Use(x,slot));Refuse(g,x=>x.CommitRound([new(0,0,0,0)]));Refuse(g,x=>x.BeginBattle(18));Refuse(g,x=>x.EnterRoom(0));Refuse(g,x=>x.ExitRoom());Refuse(g,x=>x.Talk());Refuse(g,x=>x.Search());Refuse(g,x=>x.ConfirmCardUtility());
            var unchanged=g.Save();Check(!g.Move(0,1)&&!g.ToggleFlight()&&g.Save()==unchanged&&g.BattleOrderTargets(0,0,0).Count==0,"Timed card blocks movement,flight and planning without state mutation");
            if(battle)Refuse(g,x=>x.TickBattleClock());
            for(var tick=1;tick<=641;tick++)
            {
                if(tick%16==0||tick is 1 or 95 or 96 or 127 or 128 or 607 or 608 or 639 or 640 or 641)Step(g,x=>x.TickCardUtility());else g.TickCardUtility();ticks++;
                var changed=Enumerable.Range(0,5).Count(i=>tick>=96+128*i);
                Check(g.State.Hand.SequenceEqual(hand.Select((c,i)=>i<changed?new PcCard(c.Defense,c.Attack,c.Style):c)),"Each of five physical cards swaps at original96/32 boundaries");
                Check(g.CardUtilityActive==(tick<641)&&g.State.Inventory.SequenceEqual(tick<641?stock:stock.Where((_,i)=>i!=slot))&&g.State.Ticks==clock+tick&&Stable(g)==before,"One final stock removal;unchanged character stats,round,events,RNG,economy,flags and field metadata");
                if(slot==1&&tick is 1 or 96 or 640)File.WriteAllText(PcCapturePaths.State(content,output,$"turtle-{battle}-{tick}"),g.Save());
            }
            Check(battle?g.CanOpenBattleItems:g.CanOpenFieldItems,"Original context returns after utility completion");Refuse(g,x=>x.TickCardUtility());contexts++;
            if(battle&&slot==1)
            {
                g.State.Party=[PcFighter.Create(content.Data,1,2,20)];foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=10000;p.Ki=p.MaxKi=200;p.Status=0;}
                var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=10;e.Ki=0;e.Status=255;e.Attack=e.Defense=1;e.Style=0;
                Step(g,x=>x.CommitRound([new(0,0,0,0)]));File.WriteAllText(PcCapturePaths.State(content,output,"turtle-round-diagnostic"),g.Save());Check(g.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Damage>0)&&g.State.Battle.Enemies[0].Hp<60000,"Swapped card drives a real native physical round after ownership returns");
                File.WriteAllText(PcCapturePaths.State(content,output,"turtle-battle-round"),g.Save());
            }
        }
        foreach(var battle in new[]{false,true})foreach(var prior in new byte[]{0,128,130,133})
        {
            var item=battle?24:21;var g=Fixture(battle,item);g.State.EncounterAvoidance=prior;var before=Stable(g);var stock=g.State.Inventory.ToArray();Step(g,x=>Use(x,1));
            Check(g.CardUtilityNeedsConfirmation&&g.State.EncounterAvoidance==128&&g.State.Inventory.SequenceEqual(stock),"Activation or reactivation resets80 immediately and preserves stock until confirmation");
            Step(g,x=>x.TickCardUtility());Check(g.CardUtilityNeedsConfirmation&&g.State.Inventory.SequenceEqual(stock)&&Stable(g)==before,"Announcement waits for explicit confirmation without stock or resource mutation");
            if(prior==0)File.WriteAllText(PcCapturePaths.State(content,output,$"avoidance-{battle}-confirmation"),g.Save());
            Step(g,x=>x.ConfirmCardUtility());Check(g.State.CardUtility is{Phase:PcCardUtilityPhase.Consume}&&g.State.Inventory.SequenceEqual(stock),"Confirmation advances to source teardown without premature consumption");Refuse(g,x=>x.ConfirmCardUtility());
            if(prior==0)File.WriteAllText(PcCapturePaths.State(content,output,$"avoidance-{battle}-consume"),g.Save());
            Step(g,x=>x.TickCardUtility());Check(!g.CardUtilityActive&&g.State.Inventory.SequenceEqual(stock.Where((_,i)=>i!=1))&&g.State.EncounterAvoidance==128&&Stable(g)==before,"Confirmation consumes exact selected card once");Refuse(g,x=>x.ConfirmCardUtility());
        }
        var wrong=Fixture(false,24);Refuse(wrong,x=>x.UseFieldUtility(1));wrong=Fixture(true,21);Refuse(wrong,x=>x.UseBattleItem(1,-1));wrong=Fixture(false,21);Refuse(wrong,x=>x.UseBattleItem(1,-1));
        foreach(var battle in new[]{false,true})
        {
            var g=Fixture(battle,25);Use(g,1);
            foreach(var change in new Action<PcSave>[] {s=>s.CardUtility!.Item=21,s=>s.CardUtility!.Slot=24,s=>s.CardUtility!.InventoryCount--,s=>s.CardUtility!.Context=PcPhase.Victory,s=>s.CardUtility!.Map++,s=>s.CardUtility!.Room=0,s=>s.CardUtility!.Cursor=-1,s=>s.CardUtility!.Cursor=5,s=>s.CardUtility!.Timer=-1,s=>s.CardUtility!.Timer=96,s=>s.CardUtility!.Phase=(PcCardUtilityPhase)99,s=>s.CardUtility!.OriginalHand=[],s=>s.CardUtility!.OriginalHand[0]=new(8,8,0),s=>s.Inventory[1]=new(0,0),s=>s.Hand[0]=new(8,8,0),s=>s.EncounterAvoidance=1,s=>s.Dialogue=new(){Script=27}})Bad(g,change);
            for(var i=0;i<96;i++)g.TickCardUtility();Bad(g,s=>s.CardUtility!.Timer=32);Bad(g,s=>s.CardUtility!.Cursor=1);Bad(g,s=>s.Hand[0]=s.CardUtility!.OriginalHand[0]);
            while(g.State.CardUtility?.Phase!=PcCardUtilityPhase.Consume)g.TickCardUtility();Bad(g,s=>s.CardUtility!.Cursor=4);Bad(g,s=>s.CardUtility!.Timer=1);
            g=Fixture(battle,battle?24:21);Use(g,1);Bad(g,s=>s.EncounterAvoidance=129);Bad(g,s=>s.CardUtility!.Phase=PcCardUtilityPhase.Waiting);Bad(g,s=>s.CardUtility!.Timer=1);
        }
        void Arm(PcSession g,int delay=0,int rate=255)
        {if((g.State.Ticks&1)==0)g.State.Ticks++;g.State.Region=1;g.State.EncounterDelay=(byte)delay;g.State.EncounterRate=(byte)rate;if(g.State.ChaseField is{} chase)chase.Counter=1;}
        var field=Fixture(false,21);field.State.Flying=true;Use(field,1);field.ConfirmCardUtility();field.TickCardUtility();field.State.Scouter=new(){Item=16,Counter=129};
        Arm(field,5);Step(field,x=>x.Move(0,1));Check(field.State.EncounterAvoidance==128&&field.State.Battle is null,"Native delay gate does not spend suppression");
        Arm(field,0,0);Step(field,x=>x.Move(0,1));Check(field.State.EncounterAvoidance==128&&field.State.Battle is null,"Native zero rate does not spend suppression");
        Arm(field,0,1);field.State.Ticks=(field.State.Ticks&~15L)|13;Step(field,x=>x.Move(0,1));Check(field.State.EncounterAvoidance==128&&field.State.Battle is null,"Native increasing rate does not spend suppression");
        for(var chance=1;chance<=6;chance++)
        {Arm(field);Step(field,x=>x.Move(0,1));Check(field.State.EncounterAvoidance==(chance<6?128+chance:0)&&(field.State.Battle is not null)==(chance==6)&&field.State.Scouter!.Counter==(chance==6?130:129),"Native flying field suppresses five eligible chances without aging Scouter; sixth creates ordinary battle");}
        foreach(var counter in new byte[]{0,128,132,133})
        {
            var g=Fixture(false,21);g.State.Map=24;g.State.X=2048;g.State.Y=2048;g.State.Flying=true;g.State.StoryFlags.Add("quest:0");g.State.ChaseField=new(){Encounters=5,Repeats=2};g.State.EncounterAvoidance=counter;Arm(g);Step(g,x=>x.Move(0,1));
            Check(counter==0?g.State.Story?.Chase?.Sequence==3:counter==133?g.State.Battle is not null&&g.State.Story is null&&g.State.ChaseField.Encounters==6&&g.State.ChaseField.Repeats==2:g.State.Battle is null&&g.State.Story is null&&g.State.ChaseField.Encounters==5,"Native Namek protection matches suppression,expiry ordinary battle and later chase request");
        }
        var room=content.Data.Rooms.Single(r=>r.Door==7);var bought=PcSession.New(content,skipOpening:true);bought.State.TestAssisted=true;bought.State.Map=room.ExteriorMap;bought.State.X=room.ReturnX;bought.State.Y=room.ReturnY;bought.State.Zeni=999;
        Step(bought,x=>x.EnterRoom(7));var merchant=room.Npcs.Single(n=>content.Data.Npcs.Single(d=>d.Id==n.Id).Rules.Any(r=>r.Kind=="message"&&r.Value==27));bought.State.X=merchant.X;bought.State.Y=merchant.Y+8;bought.State.Facing=1;Step(bought,x=>x.Talk());Step(bought,x=>x.AdvanceDialogue());Step(bought,x=>x.ChooseShopMode(PcShopMode.Buy));var row=bought.ShopStock.Single(i=>i.Item==25);var money=bought.State.Zeni;Step(bought,x=>x.TradeShop(row.Slot,false));Check(bought.State.Zeni==money-row.Price&&bought.State.Inventory.Last()==new PcInventoryItem(25,210),"Real mapped merchant sells ordinary Turtle card with sourceD2 attributes");Step(bought,x=>x.LeaveShop());Step(bought,x=>x.AdvanceDialogue());Step(bought,x=>x.ExitRoom());Step(bought,x=>x.UseFieldUtility(x.State.Inventory.Count-1));while(bought.CardUtilityActive)bought.TickCardUtility();
        foreach(var name in new[]{"turtle-False-1","turtle-False-96","turtle-False-640","turtle-True-1","turtle-True-96","turtle-True-640","avoidance-False-confirmation","avoidance-True-confirmation","avoidance-False-consume","avoidance-True-consume"})
        {
            var input=PcCapturePaths.State(content,output,name);var bytes=File.ReadAllBytes(input);var report=Path.Combine(PcCapturePaths.Root(content,output),name+"-host.json");DbzLotss.RemakePc.PcInstallVerification.Saved(content,input,report);var result=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report));Check(result.GetProperty("Passed").GetBoolean()&&bytes.SequenceEqual(File.ReadAllBytes(input)),"Actual saved-host helper resumes timed utility or preserves waiting confirmation without player writes");hostChecks++;
        }
        return [$"Independent Bubbles/Turtle: {vectors} source-byte/lifetime/card vectors,{contexts} field/battle/full-bag contexts,{ticks} timed native steps,{futures} canonical saved futures,{guards} atomic/invalid-save guards,{hostChecks} read-only saved-host checks. Merchant purchase,actual native physical round,all five physical swaps,five eligible encounter prevention,Scouter lifetime and Namek expiry/chase gate pass. Assisted gameplay components;original item animation/audio/global cadence and full earned campaign acceptance remain open."];
    }
}
