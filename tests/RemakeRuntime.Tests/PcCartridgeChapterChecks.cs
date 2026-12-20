using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcCartridgeChapterChecks
{
    internal static object Run(PcContent content,byte[] earth)
    {
        var checks=0;var imports=0;var futures=0;var refusals=0;var contacts=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        int Offset(int at)=>0x100+(at is >=0x2800 and <0x2BF0?at-0x2800:at is >=0x100 and <0x1FE?0x3F0+at-0x100:throw new ArgumentOutOfRangeException(nameof(at)));
        void Byte(byte[] bytes,int at,int value)=>bytes[Offset(at)]=(byte)value;
        void Word(byte[] bytes,int at,int value){Byte(bytes,at,value);Byte(bytes,at+1,value>>8);}
        void Long(byte[] bytes,int at,long value){Word(bytes,at,(int)value);Byte(bytes,at+2,(int)(value>>16));}
        void Flag(byte[] bytes,int id,bool set=true){var at=Offset(0x170+id/8);bytes[at]=(byte)(set?bytes[at]|1<<(id&7):bytes[at]&~(1<<(id&7)));}
        void Stamp(byte[] bytes)
        {var sum=0;for(var i=0;i<0x4EE;i+=2)sum=(sum+bytes[0x100+i]+bytes[0x101+i]*256)&65535;bytes[0x5EE]=(byte)sum;bytes[0x5EF]=(byte)(sum>>8);}
        void Row(byte[] bytes,int at,PcFighter p,int identity)
        {
            var r=p.ToRecord(content.Data);Byte(bytes,at,r.SlotFlags);Byte(bytes,at+1,p.Id);Byte(bytes,at+2,p.Level);
            Word(bytes,at+3,p.Hp);Word(bytes,at+5,p.Ki);Long(bytes,at+7,p.Bp);Word(bytes,at+10,p.MaxHp);Word(bytes,at+12,p.MaxKi);
            Byte(bytes,at+14,r.PriorityValue);Long(bytes,at+15,p.Experience);Byte(bytes,at+18,p.QueuedAction);Byte(bytes,at+19,p.ActionCursor);
            Byte(bytes,at+20,p.Attack);Byte(bytes,at+21,p.Defense);Byte(bytes,at+22,p.Style);Byte(bytes,at+23,r.DefenseScale);
            Byte(bytes,at+25,p.Status);Byte(bytes,at+27,r.FavoriteCardStyle);Byte(bytes,at+28,identity);
        }
        byte[] Build(int map,int stage=0,bool retry=false,bool special=false,bool guru=false)
        {
            // Controlled SRAM fixture derived from the real format image. No
            // user file is changed; no earlier gameplay is claimed or replayed.
            var bytes=(byte[])earth.Clone();Array.Clear(bytes,0x100,0x3E0);Array.Clear(bytes,0x4F0,0xFE);
            var rows=new[]{PcFighter.Create(content.Data,0,0,20),PcFighter.Create(content.Data,9,1,15),PcFighter.Create(content.Data,1,2,13),PcFighter.Create(content.Data,3,3,12)};
            foreach(var row in rows)Row(bytes,0x2800+row.Curve!.Value*32,row,row.Curve.Value);
            var order=map==1?new[]{2}:map==3?new[]{1}:map==7?new[]{0}:new[]{1,2,3};
            for(var i=0;i<order.Length;i++)Byte(bytes,0x190+i,order[i]);Byte(bytes,0x190+order.Length,255);Byte(bytes,0x1BB,order.Length);
            var x=map==1?117:map is 3 or 7?128:map==16?896:512;var y=map==1?78:map==3?51:map==7?95:map==16?2048:512;
            if(guru){x=872;y=1000;Flag(bytes,2);}
            Byte(bytes,0x1A0,map);Word(bytes,0x1AA,x);Word(bytes,0x1AC,y);Byte(bytes,0x1D0,2);
            Byte(bytes,0x1D4,0x80|(map==1?2:content.Data.Map(map).PlayerGroup));Byte(bytes,0x1D2,map==1?2:content.Data.Map(map).PlayerGroup);
            Byte(bytes,0x1E4,PcOptionalTrainingRules.Allowance(map));Word(bytes,0x1B4,77);Byte(bytes,0x1DB,stage);
            Word(bytes,0x1C0,x);Word(bytes,0x1C2,y);Word(bytes,0x1C4,x);Word(bytes,0x1C6,y);Byte(bytes,0x1E5,map);Byte(bytes,0x1F0,map);
            Word(bytes,0x1DE,x);Word(bytes,0x1E0,y);Byte(bytes,0x1B0,9);
            for(var i=0;i<5;i++){Byte(bytes,0x143+i*6,3);Byte(bytes,0x144+i*6,4);Byte(bytes,0x145+i*6,0);}
            if(map is 1 or 7){Flag(bytes,0,stage==3);Byte(bytes,0x1D8,map==1?0x45:0x43);}
            if(map==7)Byte(bytes,0x1B6,17);
            if(map==1){Byte(bytes,0x180,5);for(var i=0;i<10;i++)Byte(bytes,0x136+i,i+1);}
            if(map is 11 or 16){for(var i=0;i<10;i++)Byte(bytes,0x136+i,9-i);Byte(bytes,0x1D8,map==11?0x1B:0x31);}
            if(map==3)
            {
                Byte(bytes,0x1D8,4);Byte(bytes,0x1B6,retry?3:0);Flag(bytes,0,retry);
                if(retry){var p=PcFighter.Create(content.Data,1,2,8);p.BodyFlags=0x40;p.Hp=7;p.Ki=2;Row(bytes,0x2B00,p,1);}
            }
            if(special)
            {
                Byte(bytes,0x1D7,0xC0);Byte(bytes,0x1D8,0x11);Byte(bytes,0x2AC0,1);
                var goku=rows[0];goku.Hp=17;goku.Ki=4;Row(bytes,0x29A0,goku,0);Long(bytes,0x2BD8,goku.Bp);
                var vegeta=PcFighter.Create(content.Data,15);vegeta.Hp=21;vegeta.Ki=3;Row(bytes,0x2B00,vegeta,0);
                Word(bytes,0x2AE2,1096);Word(bytes,0x2AE4,1200);Byte(bytes,0x2AE1,1);Byte(bytes,0x2AE0,0x80);
            }
            Stamp(bytes);return bytes;
        }
        PcSession Import(byte[] bytes)
        {
            var hash=Hash(bytes);var image=PcCartridgeSlots.Decode(bytes);var g=PcSession.ImportCartridgeSlot(content,image,1);imports++;
            Check(Hash(bytes)==hash&&!g.State.TestAssisted&&g.State.CartridgeImport is not null&&g.State.LegacyImport is null,"Controlled cartridge input stays immutable and has its distinct provenance");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Imported chapter is a canonical native save");return g;
        }
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);action(g);action(copy);Check(g.Save()==copy.Save(),"Imported chapter has an exact public saved continuation");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(byte[] bytes,Action<byte[]> edit)
        {
            edit(bytes);Stamp(bytes);var hash=Hash(bytes);var image=PcCartridgeSlots.Decode(bytes);
            Check(image.Slot(1).Readable&&PcSession.CartridgeImportIssue(content,image,1) is not null&&Hash(bytes)==hash,"Unqualified owner remains visible/refused without rewriting source data");refusals++;
        }
        foreach(var stage in new[]{0,1,2,3})
        {
            var g=Import(Build(1,stage));var stored=Json(g.State.StoredParty);var resources=(g.State.Zeni,Json(g.State.Inventory),Json(g.State.Hand));
            Check(g.State.PiccoloField is{ } f&&f.TrainingStage==stage&&f.Ship.GravityWins.SequenceEqual(Enumerable.Range(1,10).Select(i=>(byte)i))&&f.Ship.NamekOrder.SequenceEqual(new[]{1,3}),"Piccolo cold stage/history/bookkeeping come from actual persisted records");
            Check(g.State.Party is[{Id:1,Curve:2}]&&g.State.WorldPlayerGroup==2,"Piccolo keeps the actual solo active roster");
            g.State.Facing=3;Step(g,s=>s.Talk());contacts++;
            Check(g.State.Story?.Piccolo?.Phase==(stage==3?PcNamekPiccoloPhase.StoryOffer:PcNamekPiccoloPhase.Introduction),"Imported Piccolo Talk enters the correct real trainer/story offer without a training session");
            Check(stored==Json(g.State.StoredParty)&&resources==(g.State.Zeni,Json(g.State.Inventory),Json(g.State.Hand)),"Piccolo bookkeeping/contact never rewrites stored fighters or spends resources");
            var kai=Import(Build(7,stage));Check(kai.State.KingKaiStage==stage&&kai.State.KingKaiCardsUsed==17&&kai.State.Party is[{Curve:0}],"King Kai exact saved stage, gameplay-active card total and solo Goku");
            kai.State.Facing=1;Step(kai,s=>s.Talk());contacts++;Check(kai.State.Story?.Stage is PcStoryStage.KingKaiIntroduction or PcStoryStage.KingKaiDuelOffer,"Imported King Kai public Talk resumes original offer owner");
        }
        foreach(var retry in new[]{false,true})
        {
            var g=Import(Build(3,retry:retry));Check(g.State.TrainingLosses==(retry?3:0)&&(!retry||g.State.TrainingOpponent is{Id:1,Hp:7,Ki:2,RosterIdentity:1}),"Gohan imports exact attempt byte and initialized cached opponent");
            g.State.X=128;g.State.Y=51;g.State.Facing=1;
            Step(g,s=>s.Talk());contacts++;for(var i=0;g.State.Dialogue is not null&&i<16;i++)Step(g,s=>s.AdvanceDialogue());
            Check(g.State.Story?.Stage==PcStoryStage.PiccoloPreparation,"Imported Gohan Talk reaches the actual preparation owner");
            for(var i=0;i<16;i++)Step(g,s=>s.TickStory());
            Check(g.State.Battle?.Encounter==29&&(!retry||g.State.Battle.Enemies.Single().Hp==7),"Imported Gohan starts the real retained/new training battle without substituting an opponent");
        }
        foreach(var map in new[]{5,11,16})
        {
            var g=Import(Build(map));var save=g.Save();Check(g.State.Story is null&&g.State.SaiyanField is null&&g.State.NamekField is null,"Neutral chapter does not invent a live story or returned NPC ancestry");
            if(map is 11 or 16)Check(g.State.StoredGravityWins!.SequenceEqual(Enumerable.Range(0,10).Select(i=>(byte)(9-i))),"Later Namek preserves actual stored gravity history");
            var pixels=PcFieldRenderer.Render(g);Check(g.Save()==save&&pixels.Length==256*224*4,"Imported ordinary chapter renders without gameplay mutation");Step(g,s=>s.Move(0,0));
        }
        var guru=Import(Build(11,guru:true));Check(guru.State.Story?.Zarbon?.Phase==PcZarbonPhase.BeforeArrival&&guru.State.Map==11,"Cold FB07 quest2/Y gate resumes mandatory Zarbon owner immediately");
        var duel=Import(Build(5,special:true));var v=duel.State.SaiyanField!.Vegeta!;
        Check(duel.State.WorldPlayerGroup==1&&duel.State.Story is null&&v.RetainedBattle is{Encounter:21,Round:2}&&v.RetainedBattle.Enemies.Single() is{Id:15,Hp:21,Ki:3}&&v.WaitingGoku is{Hp:17,Ki:4},"Special Earth Continue restores the actual cached Vegeta/Goku/resources in a detached rejoin owner");
        Check(v.OriginX==512&&v.OriginY==512&&v.RouteClock==PcVegetaRoute.Frames.Count,"Special owner's cold semantic phase preserves cached duel coordinates without replaying its earlier route");
        var target=duel.VisibleNpcs.First();duel.State.X=target.X;duel.State.Y=target.Y;duel.State.Flying=false;
        Step(duel,s=>s.Talk());contacts++;Check(duel.State.Phase==PcPhase.Battle&&duel.State.Battle is{Encounter:21,Round:2}&&duel.State.Party[0] is{Curve:0,Hp:17,Ki:4}&&duel.State.Battle.Enemies.Single().Hp==21,"Actual public contact rejoins saved duel at source Round2 without healing, replay or reward");
        Refuse(Build(1),b=>Byte(b,0x180,4));Refuse(Build(7),b=>Byte(b,0x1DB,4));Refuse(Build(3,retry:true),b=>Word(b,0x2B03,0));
        Refuse(Build(5,special:true),b=>Byte(b,0x1D8,0x12));Refuse(Build(5,special:true),b=>Word(b,0x2B03,0));Refuse(Build(11,guru:true),b=>Byte(b,0x1BC,1));
        Refuse(Build(5),b=>Byte(b,0x1A1,0x80));
        return new{Passed=true,Checks=checks,NativeChapterImports=imports,SavedFutures=futures,PublicContacts=contacts,VisibleRefusals=refusals,
            Scope="Controlled SRAM fixtures exercise qualified ordinary maps1/3/5/7/11/16 and cached special Vegeta rejoin, exact stages/resources/history, canonical public Talk/field futures and source-cold semantics. No user files, earlier native/earned history, replay, Ki exercise, hardware or full NK13 claim."};
    }
}
