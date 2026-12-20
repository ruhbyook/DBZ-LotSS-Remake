namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private byte[] CartridgeGravityHistory(PcCartridgeSlot slot)=>Enumerable.Range(0,10).Select(i=>(byte)slot.ProgressByte(0x136+i)).ToArray();
    private void RestoreCartridgeChapter(PcCartridgeSlot slot)
    {
        int B(int at)=>slot.ProgressByte(at);
        switch(State.Map)
        {
            case 1:
                // The persisted solo Piccolo/group2/day5 context distinguishes
                // this interlude from other original map1 owners.
                if(State.Party.Count!=1||State.Party[0] is not{Id:1,Curve:2}||State.WorldPlayerGroup!=2||B(0x180)!=5||
                    B(0x1DB)>3||QuestFlag(0)!=(B(0x1DB)==3)||!State.StoredParty.Any(p=>p.Curve==0))
                    throw new InvalidDataException("This original map1 slot needs a different Otherworld Continue owner.");
                // Native return uses this fixed source roster, not an invented
                // earlier active order. Its only other readers validate this book-keeping;
                // GokuShip/Piccolo commands never consume it. Keep every bank row.
                var namekOrder=new[]{1,3,4,5,6,11,12}.Where(c=>State.StoredParty.Any(p=>p.Curve==c&&p.ToRecord(Data).SlotFlags>=0xC0)).ToArray();
                if(namekOrder.Length==0)throw new InvalidDataException("Original Piccolo slot has no ready stored Namek return party.");
                State.PiccoloField=new(){TrainingStage=B(0x1DB),Ship=new(){NamekOrder=namekOrder,GravityWins=CartridgeGravityHistory(slot)}};
                break;
            case 3:
                if(State.Party.Count!=1||State.Party[0].Curve!=1||!State.StoredParty.Any(p=>p.Curve==2))
                    throw new InvalidDataException("Original Gohan training slot lacks its actual Gohan/Piccolo records.");
                // Script4 adds01B6 only on its loss branch. EB23 clears it on
                // chapter entry; neutral cold Continue does not rerun EB23.
                State.TrainingLosses=(byte)B(0x1B6);State.StoryFlags.Add("chapter:gohan-training");
                if(QuestFlag(0))
                {
                    var opponent=ReadCartridgeFighter(slot,0x2B00,2);opponent.RosterIdentity=B(0x2B1C);
                    if(opponent is not{Id:1,Hp:>0,RosterIdentity:1}||!opponent.BattlePresent)
                        throw new InvalidDataException("Original Gohan retry slot lacks its living cached Piccolo opponent.");
                    State.TrainingOpponent=opponent;
                }
                break;
            case 5:
                if(B(0x1D7)>=128)RestoreCartridgeVegetaField(slot);
                else State.StoryFlags.Add("chapter:saiyan-earth");
                break;
            case 7:
                if(State.Party.Count!=1||State.Party[0].Curve!=0||B(0x1DB)>3||QuestFlag(0)!=(B(0x1DB)==3))
                    throw new InvalidDataException("Original King Kai slot lacks its source training-stage/solo Goku context.");
                // 01 KingKai menu increments01B6 on each committed card;
                // the later Earth constructor uses this exact total.
                State.KingKaiStage=(byte)B(0x1DB);State.KingKaiCardsUsed=(byte)B(0x1B6);State.StoryFlags.Add("chapter:king-kai");
                break;
            case 11:
                State.StoredGravityWins=CartridgeGravityHistory(slot);
                // FB07 runs even when cold boot cleared1648. Its quest2/Y gate
                // requests2E before ordinary exploration; it grants no reward.
                if(QuestFlag(2)&&State.Y>=980)
                {
                    if(State.Flying)throw new InvalidDataException("Original flying post-Guru slot needs its source landing Continue owner.");
                    TryPostGuruReturn();
                }
                // ReturnedParty/BulmaReturned are live script1C effects. Do not
                // invent them from quest31 on a cold SRAM reconstruction.
                break;
            case 16:
                State.StoredGravityWins=CartridgeGravityHistory(slot);
                // F7A4/FB07 restores table graphics/quest-conditioned objects.
                // No live script or frozen Ginyu scene is stored in SRAM.
                break;
            default:throw new InvalidDataException("No qualified original chapter Continue owner.");
        }
    }
    private void RestoreCartridgeVegetaField(PcCartridgeSlot slot)
    {
        int B(int at)=>slot.ProgressByte(at);
        int W(int at)=>slot.ProgressWord(at);
        if(B(0x1D8)!=0x11||B(0x2AC0)!=1||State.Party.Count is <1 or >8||State.Party.Any(p=>p.Curve is null or 0))
            throw new InvalidDataException("Original special Earth slot lacks its source survivor/rejoin context.");
        var goku=ReadCartridgeFighter(slot,0x29A0,0);
        var enemy=ReadCartridgeFighter(slot,0x2B00,null);enemy.FormationSlot=0;
        var originX=W(0x2AE2)-584;var originY=W(0x2AE4)-688;
        if(goku.Hp<=0||goku.Unavailable||goku.BodyFlags<0xC0||B(0x29BC)!=0||enemy.Id is not(15 or 17)||enemy.Hp<=0||!enemy.BattlePresent||
            originX<316||originY<0||originX+584>=Data.Map(5).Width||originY+688>=Data.Map(5).Height)
            throw new InvalidDataException("Original Vegeta rejoin slot lacks its actual cached duel, Goku bench or coordinates.");
        // E66B sets stage10/group1 and restores this saved power backup.
        goku.BattlePowerBackup=slot.ProgressLong(0x2BD8);State.WorldPlayerGroup=1;
        var cards=new int[5];var group=Data.Encounters.Single(e=>e.Id==21);
        for(var i=0;i<cards.Length;i++)cards[i]=group.Slots[i]??0;
        // F247 explicitly sets native C40=1 when the actual field contact
        // rejoins the cached duel: native PC round2, not a restored old clock.
        State.SaiyanField=new(){Phase=PcSaiyanPhase.VegetaRejoinField,SourceStage=10,
            OriginalOrder=State.Party.Select(p=>p.Curve!.Value).ToArray(),Vegeta=new(){
                OriginX=originX,OriginY=originY,RouteClock=PcVegetaRoute.Frames.Count,
                Survivors=State.Party.Select(CloneFighter).ToList(),WaitingGoku=goku,EnemyCards=cards,
                RetainedBattle=new(){Encounter=21,Round=2,Enemies=[enemy]}}};
    }
}
