using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcPorungaChargesChecks
{
    internal static object Run(PcContent content,byte[] rom,string choiceInput,string report)
    {
        PcPorungaStockReference.Check(rom);var checks=0;var futures=0;var guards=0;var paths=0;var rounds=0;var imports=0;
        var root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!,"porunga-charges-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical partial-card save");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved wish future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action action)
        {var before=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidOperationException){Check(before==g.Save(),"Refused wish leaves all state intact");guards++;return;}throw new InvalidOperationException("Unavailable wish accepted.");}
        void Invalid(PcSession g,Action<PcSave> edit)
        {var data=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(data);try{_=PcSession.Restore(content,JsonSerializer.Serialize(data));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed stock accepted.");}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,1,2,20)];
            var p=g.State.Party[0];p.Hp=100;p.Ki=1;p.Bp=1000000;
            g.State.Inventory=[new(0,64),new(15,146),new(15,146),new(22,64)];g.BeginBattle(18);
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Status=255;e.Attack=e.Defense=1;}
            return g;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        foreach(var first in Enum.GetValues<PcPorungaWish>())foreach(var second in Enum.GetValues<PcPorungaWish>().Where(w=>w!=first))
        {
            var third=Enum.GetValues<PcPorungaWish>().Single(w=>w!=first&&w!=second);var g=Fixture();var charge=150;byte used=0;
            var untouched=g.State.Inventory[2];var original=g.Save();Check(!original.Contains("\"Porunga\""),"Old two-field stock remains canonical until used");
            foreach(var wish in new[]{first,second,third})
            {
                var expected=PcPorungaStockReference.Spend(rom,charge,used,wish);charge=expected.Charge;used=expected.Used;
                var rng=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.Battle!.Round);var events=g.State.Battle.Events.Count;
                Step(g,x=>x.UsePorunga(1,wish,wish==PcPorungaWish.Level?0:-1));
                Check(rng==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.Battle.Round)&&g.State.Battle.Events.Count==events,"Wish spending creates no round,damage event or RNG draw");
                if(charge>0)
                {
                    Check(g.State.Inventory.Count==4&&g.State.Inventory[1].Porunga==new PcPorungaStock(charge,used)&&g.State.Inventory[2]==untouched,"Source charge/used mask remains attached to the selected card");
                    Check(g.AvailablePorungaWishes(1).SequenceEqual(PcPorungaStockReference.Available(rom,used)),"Used wishes are skipped according to original table");
                    Refuse(g,()=>g.UsePorunga(1,wish,wish==PcPorungaWish.Level?0:-1));
                    if(wish==PcPorungaWish.Level)Check(g.PorungaLevelTargets(1).Count==0,"Used level wish has no eligible targets");
                }
                else Check(g.State.Inventory.Count==3&&g.State.Inventory[1]==untouched&&g.AvailablePorungaWishes(1).Count==3,"Third distinct wish consumes only its own card; next card stays fresh");
            }
            paths++;
        }
        var carry=Fixture();Step(carry,x=>x.UsePorunga(1,PcPorungaWish.Hand));var partial=carry.State.Inventory[1].Porunga;
        Step(carry,x=>x.UseBattleItem(0,0));Check(carry.State.Inventory[0].Porunga==partial&&carry.State.Inventory[1].Porunga is null,"Inventory compaction retains per-card wish state");
        File.WriteAllText(Path.Combine(root,"partial-battle.pcsave.json"),carry.Save());
        foreach(var foe in carry.State.Battle!.Enemies){foe.Hp=1;foe.Bp=1;}
        for(var i=0;carry.State.Phase==PcPhase.Battle;i++)
        {Check(i<8,"Actual battle finishes after first wish");Step(carry,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(carry);}
        Check(carry.State.Phase==PcPhase.Victory,"Native victory reached");Step(carry,x=>PcBattleDropChecks.FinishVictory(x));
        Check(carry.State.Phase==PcPhase.Field&&carry.State.Inventory[0].Porunga==partial,"Victory retains unused wishes in field stock");
        var escape=carry.State.Inventory.FindIndex(i=>i.Id==22);Step(carry,x=>x.UseFieldUtility(escape));
        for(var i=0;carry.State.Story is not null;i++){Check(i<600,"Field Escape returns");if(i%32==0)Step(carry,x=>x.TickStory());else carry.TickStory();}
        Check(carry.State.Inventory[0].Porunga==partial,"Escape context refresh does not refill or discard wishes");
        File.WriteAllText(Path.Combine(root,"partial-field.pcsave.json"),carry.Save());
        Step(carry,x=>x.BeginBattle(18));Check(carry.AvailablePorungaWishes(0).SequenceEqual(new[]{PcPorungaWish.Level,PcPorungaWish.EnemyHp}),"Next battle keeps exactly the two unused wishes");
        Step(carry,x=>x.UsePorunga(0,PcPorungaWish.Level,0));Step(carry,x=>x.UsePorunga(0,PcPorungaWish.EnemyHp));Check(carry.State.Inventory[0].Porunga is null&&carry.State.Inventory[0].Id==15,"Remaining wishes finish across battles without touching second card");
        var run=Fixture();Step(run,x=>x.UsePorunga(1,PcPorungaWish.EnemyHp));
        for(ushort seed=0;seed<128;seed++)
        {
            var trial=PcSession.Restore(content,run.Save());trial.State.AttackRandom=seed;
            if(!trial.TryRun())continue;
            Check(trial.State.Phase==PcPhase.Field&&trial.State.Inventory[1].Porunga==new PcPorungaStock(100,32),"Successful Run preserves partial wish state through field normalization");paths++;break;
        }
        Check(paths==7,"A real successful Run was exercised");
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(15,146){Porunga=new(50,160)}];
        Step(field,x=>x.UseFieldUtility(0));Check(field.State.Inventory.Count==0&&field.State.Hand.All(c=>c==new PcCard(8,8,5)),"Original automatic field effect consumes the selected card even when its battle hand wish is spent");
        var malformed=Fixture();
        foreach(var bad in new[]{new PcPorungaStock(0,224),new(100,0),new(150,128),new(50,128),new(50,161),new(151,0),new(-1,0)})Invalid(malformed,s=>s.Inventory[1]=s.Inventory[1] with{Porunga=bad});
        Invalid(malformed,s=>s.Inventory[0]=s.Inventory[0] with{Porunga=new(150,0)});
        var choiceBytes=File.ReadAllBytes(choiceInput);var choice=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(choiceBytes));
        choice.State.TestAssisted=true;choice.State.Inventory[0]=new(15,146){Porunga=new(50,160)};
        Step(choice,x=>x.SelectPorungaReward(15));Step(choice,x=>x.ContinueNamekStoryPage());
        for(var i=0;choice.State.Story is not null;i++)
        {Check(i<1600,"Summoning returns");if(choice.State.Dialogue is not null)choice.AdvanceDialogue();else if(choice.NamekStoryConfirmation)Step(choice,x=>x.ContinueNamekStoryPage());else if(i%64==0)Step(choice,x=>x.TickStory());else choice.TickStory();}
        Check(choice.State.Inventory[0].Porunga==new PcPorungaStock(50,160)&&choice.State.Inventory.Last() is{Id:15,Porunga:null},"New reward stays fresh while a carried partial card survives Namek normalization");
        Check(SHA256.HashData(choiceBytes).SequenceEqual(SHA256.HashData(File.ReadAllBytes(choiceInput))),"Retained source choice save is read-only");
        File.WriteAllText(Path.Combine(root,"partial-after-summoning.pcsave.json"),choice.Save());
        string Legacy(int charge,int used)
        {
            var g=PcSession.New(content,skipOpening:true);var p=g.State.Party[0];var m=new byte[131072];
            void B(int at,int value)=>m[at]=checked((byte)value);void W(int at,int value)=>BinaryPrimitives.WriteUInt16LittleEndian(m.AsSpan(at,2),checked((ushort)value));
            void L(int at,long value){W(at,(int)value&65535);B(at+2,(int)(value>>16));}
            B(0x1BB,1);B(0x1B2,1);W(0x1A2,g.State.X);W(0x1A4,g.State.Y);B(0xD59,g.State.Facing);B(0x100,15);B(0x101,146);B(0x2BA0,used);B(0x2BA1,charge);
            B(0xB00,192);B(0xB01,p.Id);B(0xB02,p.Level);W(0xB03,p.Hp);W(0xB05,p.Ki);L(0xB07,p.Bp);W(0xB0A,p.MaxHp);W(0xB0C,p.MaxKi);L(0xB0F,p.Experience);B(0xB1C,0);
            for(var i=0;i<5;i++){B(0x143+i*6,1);B(0x144+i*6,1);}
            return JsonSerializer.Serialize(new{format="lotss-clocked-desktop-2",romIdentity="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c",game=new{cartridge=new{hardware=new{memory=Convert.ToBase64String(m)}}}});
        }
        foreach(var used in new[]{0,32,64,128,96,160,192})
        {
            var remaining=150-50*System.Numerics.BitOperations.PopCount((uint)used);var imported=PcSession.LoadSave(content,Legacy(remaining,used));imports++;
            Check((imported.State.Inventory[0].Porunga??PcPorungaStock.Fresh)==new PcPorungaStock(remaining,(byte)used),"Older field import preserves actual partial side state without a ROM/core");
            Step(imported,x=>x.BeginBattle(18));Check(imported.AvailablePorungaWishes(0).SequenceEqual(PcPorungaStockReference.Available(rom,used)),"Imported unused choices match original used bitmap");
        }
        foreach(var bad in new[]{(0,224),(100,0),(50,128)})
        {try{_=PcSession.LoadSave(content,Legacy(bad.Item1,bad.Item2));}catch(InvalidDataException){guards++;continue;}throw new InvalidOperationException("Invalid legacy stock was refilled.");}
        var oldChecks=PcDragonItemChecks.Run(content,rom,Path.GetDirectoryName(Path.GetFullPath(report))!);
        return new{Passed=true,Checks=checks,SavedFutures=futures,Guards=guards,AllWishOrders=6,NativeRounds=rounds,LegacyStockShapes=imports,PriorDragonChecks=oldChecks,CaptureDirectory=root,SourceCpuExecuted=false,RuntimeRomRequired=false,RuntimeEmulatorCoreRequired=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
