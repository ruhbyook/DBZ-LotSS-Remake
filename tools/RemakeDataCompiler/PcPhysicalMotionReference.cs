using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline geometry projection of the existing pure source effect producer.
// No source scripts, address-space state or VM objects enter player content.
public static class PcPhysicalMotionReference
{
    public static PcMotionClip Build(OriginalEffectData data,int effect,bool air,bool enemy,int resultKey,int flags=0,bool strong=false,OriginalBattleGraphics? graphics=null,Action<int,EffectVmMemory,OriginalVideoMemory,int,int,int>? observeEffects=null,Action<int,int,OriginalActorDisplayAndFadeTick>? observeDisplay=null,Action<int,IReadOnlyList<OriginalPpuWrite>>? observeWrites=null,Action<int,EffectVmMemory,OriginalPaletteTick>? observePalette=null,int playerIdentity=0,int enemyIdentity=21,bool skill=false,BattleResultState? resultOverride=null,int playerFavorite=0,int enemyFavorite=0,int presentationCounter=0,Action<int,int,int,int>? observeActorSprites=null,int supportActor=0,int? bodySwitchState=null,int? spiritBombState=null,bool spiritBombGrouped=false,bool transformation=false,bool superSaiyan=false,byte knockoutMask=1,Action<int,int>? observeCaptionInput=null,bool counterattack=false,int continuation=0,BattleResultState? projectileOrigin=null,Action<byte[],byte[]>? observeProjectileBoundary=null,Action<int,int,OriginalActorUpdateTick>? observeActorUpdate=null,int giantProjectile=0,bool repairGiantZeroRankWait=false,Action<int>? observeGiantRecovery=null,bool giantPhysical=false,bool solarFlare=false,bool jumpTraining=false,bool gravityTraining=false,bool moonPhysical=false,JsonElement? normalMenuSkill=null,int normalMenuModifier=0,JsonElement? ordinaryBarrage=null,int ordinaryBarrageModifier=0,JsonElement? timeFreeze=null,int timeFreezeModifier=0,int timeFreezeLatch=0,JsonElement? syougekiha=null,JsonElement? groupedExplosion=null,JsonElement? selectedStatus=null,int selectedStatusModifier=0,JsonElement? arenaContext=null,ushort initialClock4F=0,ushort initialClock51=0,bool superSaiyanBattleWindow=false)
    {
        if(supportActor!=0&&(enemy||skill||playerIdentity!=supportActor||supportActor==9&&effect!=0x5C||supportActor==83&&effect!=0x6B||supportActor is not(9 or 83)))throw new ArgumentException("Invalid source support entry.");
        if(bodySwitchState is{} body&&(effect!=0x4D||!skill||body is not(0 or 1 or 128)))throw new ArgumentException("Invalid source Body Switch entry.");
        if(spiritBombState is{} charge&&(effect is not(0x54 or 0x55 or 0x59)||!skill||enemy||playerIdentity!=58||charge is <0 or >255))throw new ArgumentException("Invalid source Spirit Bomb scene.");
        if(transformation&&(effect!=0x2A||!enemy||!skill||enemyIdentity is not(30 or 53 or 55)))throw new ArgumentException("Invalid source transformation entry.");
        if(superSaiyan&&(effect!=0x68||enemy||!skill||transformation||supportActor!=0||bodySwitchState is not null||spiritBombState is not null))throw new ArgumentException("Invalid Super Saiyan source request.");
        if(continuation!=0&&(continuation is not(1 or 240)||effect!=0x12||skill||counterattack||supportActor!=0||continuation==240&&enemy))throw new ArgumentException("Invalid physical continuation entry.");
        if(giantProjectile!=0&&(giantProjectile is not(16 or 17 or 77)||!skill||effect is not(0x51 or 0x58)||
            (enemy?playerIdentity:enemyIdentity)!=giantProjectile||(enemy?enemyIdentity:playerIdentity)!=56||
            resultOverride is null||effect==0x58&&projectileOrigin is null||
            supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||counterattack||continuation!=0))
            throw new ArgumentException("Giant disc requires the actual Frieza/giant origin pair.");
        if(repairGiantZeroRankWait&&giantProjectile==0)throw new ArgumentException("Giant wait correction requires its actual giant source entry.");
        if(giantPhysical&&((effect!=0x6D||!enemy)&&(effect!=0x6E||enemy)||!PcGiantPhysicalContext.Normal(playerIdentity)||enemyIdentity!=17||skill||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0))throw new ArgumentException("Keyed giant physical requires actual Oozaru17/Goku ordinary6D/6E entry.");
        if(solarFlare&&(effect!=0x23||!skill||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical))throw new ArgumentException("Solar Flare setup requires its ordinary effect23 skill owner.");
        if(jumpTraining&&(effect is <0x70 or >0x7B||playerIdentity is not(0 or 1)||enemyIdentity!=85||flags!=2||(effect&1)!=(enemy?1:0)||skill||strong||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare))throw new ArgumentException("Jump presentation requires its source70..7B training owner.");
        if(gravityTraining&&(effect is <0x70 or >0x7B||playerIdentity!=57||enemyIdentity is <86 or >95||flags!=16||air||(effect&1)!=(enemy?1:0)||skill||strong||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare||jumpTraining))throw new ArgumentException("Gravity presentation requires its source70..7B training owner.");
        if(moonPhysical&&(effect!=(enemy?0x6E:0x6D)||playerIdentity!=77||enemyIdentity!=53||flags!=1||air||skill||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare||jumpTraining||gravityTraining))throw new ArgumentException("Moon physical requires actual77/53 ordinary postfusion6D/6E entry.");
        var normalMenu=normalMenuSkill is not null;
        if(!normalMenu&&normalMenuModifier!=0)throw new ArgumentException("Normal-menu modifier requires its actual keyed skill context.");
        if(normalMenu&&(!skill||enemy||air||flags!=0||enemyIdentity!=2||!(playerIdentity==0&&effect is 0x20 or 0x22||playerIdentity==1&&effect==0x26)||resultOverride is null||!PcNormalMenuSkillContext.Modifiers(effect-31,resultOverride.HitCount).Contains(normalMenuModifier)||strong||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare||jumpTraining||gravityTraining||moonPhysical))throw new ArgumentException("Normal menu context requires its actual0/1->2 free-Raditz selected skill.");
        var barrage=ordinaryBarrage is not null;
        if(barrage)
        {
            if(!skill||enemy||air||effect is not(0x22 or 0x26)||resultOverride is null||strong||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare||jumpTraining||gravityTraining||moonPhysical||normalMenu)throw new ArgumentException("Ordinary barrage requires its selected normal-body skill entry.");
            PcOrdinaryBarrageReference.ValidateInput(ordinaryBarrage!.Value,effect-31,resultOverride.HitCount,resultOverride.Rank,ordinaryBarrageModifier);
            if(PcOrdinaryBarrageReference.Selected(ordinaryBarrage.Value,false,effect-31).GetProperty("CardId").GetInt32()!=playerIdentity||PcOrdinaryBarrageReference.Selected(ordinaryBarrage.Value,true,effect-31).GetProperty("CardId").GetInt32()!=enemyIdentity||PcOrdinaryBarrageReference.Flags(ordinaryBarrage.Value)!=flags)throw new ArgumentException("Barrage geometry arguments differ from actual selected records.");
        }
        else if(ordinaryBarrageModifier!=0)throw new ArgumentException("Barrage modifier requires selected records.");
        var freeze=timeFreeze is not null;
        if(freeze)
        {
            if(effect!=0x41||!skill||!enemy||air||flags!=1||playerIdentity!=66||enemyIdentity!=37||resultOverride is null||strong||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||giantProjectile!=0||giantPhysical||solarFlare||jumpTraining||gravityTraining||moonPhysical||normalMenu||barrage)throw new ArgumentException("Time Freeze requires its actual selected Guldo77 source entry.");
            PcTimeFreezeReference.ValidateInput(timeFreeze!.Value,resultOverride.HitCount,resultOverride.Rank,timeFreezeModifier,timeFreezeLatch,resultOverride.Damage24);
        }
        else if(timeFreezeModifier!=0||timeFreezeLatch!=0)throw new ArgumentException("Time Freeze result data requires its actual selected context.");
        var syougekihaEntry=syougekiha is not null;
        if(syougekihaEntry)
        {
            if(effect!=0x20||!skill||enemy||air||flags!=1||playerIdentity is not(57 or 59 or 80)||enemyIdentity!=56||
                resultOverride is null||strong||counterattack||continuation!=0||supportActor!=0||
                bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||
                giantProjectile!=0||giantPhysical||solarFlare||jumpTraining||gravityTraining||moonPhysical||
                normalMenu||barrage||freeze||projectileOrigin is not null)
                throw new ArgumentException("Syougekiha requires its actual chosen normal-body source entry.");
            PcSyougekihaReference.ValidateInput(syougekiha!.Value,resultOverride.HitCount,resultOverride.Rank,
                resultOverride.HitCount==0?1:0);
            if(PcSyougekihaReference.Selected(syougekiha.Value,false).GetProperty("CardId").GetInt32()!=playerIdentity)
                throw new ArgumentException("Syougekiha geometry identity differs from its selected physical row.");
        }
        var explosionGroup = groupedExplosion is not null;
        if (explosionGroup)
        {
            if (effect != 0x3B || !skill || !enemy || air || enemyIdentity != 14 ||
                resultOverride is null || strong || counterattack || continuation != 0 || supportActor != 0 ||
                bodySwitchState is not null || spiritBombState is not null || transformation || superSaiyan ||
                giantProjectile != 0 || giantPhysical || solarFlare || jumpTraining || gravityTraining || moonPhysical ||
                normalMenu || barrage || freeze || syougekihaEntry || projectileOrigin is not null)
                throw new ArgumentException("Grouped Explosion requires its actual enemy14/raw28 contact.");
            PcGroupedExplosionReference.ValidateInput(groupedExplosion!.Value, resultOverride);
            if (PcGroupedExplosionReference.Selected(groupedExplosion.Value, false).GetProperty("CardId").GetInt32() != playerIdentity ||
                groupedExplosion.Value.GetProperty("Flags").GetInt32() != flags)
                throw new ArgumentException("Grouped Explosion geometry differs from the selected physical rows.");
        }
        var selectedStatusEntry = selectedStatus is not null;
        if (selectedStatusEntry)
        {
            if (effect != 0x50 || !skill || !enemy || air || flags != 1 ||
                playerIdentity != 59 || enemyIdentity != 56 || resultOverride is null || strong ||
                counterattack || continuation != 0 || supportActor != 0 || bodySwitchState is not null ||
                spiritBombState is not null || transformation || superSaiyan || giantProjectile != 0 ||
                giantPhysical || solarFlare || jumpTraining || gravityTraining || moonPhysical ||
                normalMenu || barrage || freeze || syougekihaEntry || explosionGroup || projectileOrigin is not null)
                throw new ArgumentException("Selected status setup requires the independently qualified Psycho Beam entry.");
            PcPsychoBeamReference.ValidateInput(selectedStatus!.Value, resultOverride, selectedStatusModifier);
        }
        else if (selectedStatusModifier != 0)
            throw new ArgumentException("Selected status modifier requires its selected source records.");
        var giantWaitRepaired=false;
        var returningEffect=effect;var prefix=projectileOrigin is not null;
        if(prefix)
        {
            if(effect is not(0x57 or 0x58 or 0x5D)||!skill||counterattack||continuation!=0||supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||superSaiyan||resultOverride is null||
                (effect==0x58?(resultOverride.HitCount!=1||resultOverride.Rank!=projectileOrigin!.Rank||resultOverride.Damage24!=projectileOrigin.Damage24||resultOverride.Companion!=projectileOrigin.Companion||projectileOrigin.HitCount!=0&&projectileOrigin.Rank==0&&giantProjectile==0):projectileOrigin!.HitCount!=0))
                throw new ArgumentException("Returning projectile requires its actual first result.");
            effect=effect==0x57?0x36:effect==0x58?0x51:0x37;
        }
        else if(effect is 0x57 or 0x58 or 0x5D)throw new ArgumentException("Missing projectile origin.");
        if(superSaiyanBattleWindow&&!superSaiyan)throw new ArgumentException("Transformation caption window requires effect68.");
        var m=new EffectVmMemory(new byte[0x20000]);
        void B(int a,int n)=>m.WriteByte(a,n);void W(int a,int n)=>m.WriteWord(a,n);
        W(0x4F,initialClock4F);W(0x51,initialClock51);
        B(0x1401,playerIdentity);B(0x1441,enemyIdentity);B(0x1420,playerIdentity);B(0x1460,enemyIdentity);B(0x1480,128);B(0x14A0,128);
        if(giantProjectile!=0)
            foreach(var slot in new[]{0x1400,0x1440})
            {
                B(slot,0xC0|((enemy?slot==0x1400:slot==0x1440)?2:0));
                W(slot+3,60000);W(slot+10,60000);W(slot+5,1000);W(slot+7,20000);B(slot+9,0);
            }
        if(moonPhysical)
        {
            foreach(var slot in new[]{0x1400,0x1440})
            {
                B(slot,slot==0x1400?0xC2:0xC0);B(slot+2,1);W(slot+3,60000);W(slot+10,60000);W(slot+5,1000);
                var bp=strong?10000:1000;W(slot+7,bp);B(slot+9,bp>>16);B(slot+0x12,0);
            }
            B(0x2F,0x34);W(0x14E4,0);
        }
        B(0x141B,playerFavorite);B(0x145B,enemyFavorite);B(0x14E8,presentationCounter);
        W(0x1422,2);W(0x1462,0x145);W(0x1424,64);W(0x1464,192);W(0x1426,112);W(0x1466,112);
        B(0x1421,0x85);B(0x1461,0x85);B(0x1432,2);B(0x1472,0x45);
        B(0x1434,data.ReadByte(0x1ECB09+playerIdentity*4));B(0x1474,data.ReadByte(0x1ECB09+enemyIdentity*4));
        B(0x1E7,flags);B(0xB7,effect);B(0x14C2,enemy?1:0);B(0x17D2,air?1:0);B(0x14C8,24);B(0xB0,air?0x18:0x1C);W(0x17E5,air?0xAC:0x158);
        var result=projectileOrigin??resultOverride??new BattleResultState(resultKey==0?0:1,resultKey==0?0:resultKey-1,100);B(0x14CC,result.HitCount);B(0x14CD,result.Rank);B(0x14CE,result.Companion);W(0x14CF,result.Damage24);B(0x14D1,result.DamageHigh);
        if(normalMenuSkill is{} normalRecords)PcNormalMenuSkillReference.InitializeRecords(m,normalRecords,playerIdentity,effect-31,normalMenuModifier);
        if(ordinaryBarrage is{} barrageRecords)PcOrdinaryBarrageReference.InitializeRecords(m,barrageRecords,effect-31,ordinaryBarrageModifier);
        if(timeFreeze is{} freezeRecords)PcTimeFreezeReference.InitializeRecords(m,freezeRecords,timeFreezeModifier,timeFreezeLatch);
        if(syougekiha is{} syougekihaRecords)PcSyougekihaReference.InitializeRecords(m,syougekihaRecords,result.HitCount==0?1:0);
        if(groupedExplosion is{} explosionRecords)PcGroupedExplosionReference.InitializeRecords(m,explosionRecords);
        if(selectedStatus is{} statusRecords)PcPsychoBeamReference.InitializeRecords(m,statusRecords,selectedStatusModifier);
        if(bodySwitchState is{} phase)
        {
            if((phase==1)!=(result.HitCount!=0&&result.Rank>=2)||phase==128&&result.HitCount!=0)
                throw new ArgumentException("Body Switch requires its completed source prepass result.");
            B(0x15F1,phase);
        }
        if(supportActor==9)
        {
            // 05:84E5 copies the transient 1D:9502 Gohan record. This does
            // not add a party actor or run ordinary skill-result application.
            for(var i=0;i<32;i++)B(0x1400+i,data.ReadByte(0x1D9502+i));
            B(0xC35,0x30);B(0xC42,0x40);W(0x14E4,0x42);
        }
        else if(supportActor==83)
        {
            B(0x1400,0xC0);B(0x1402,5);W(0x1403,0);W(0x1405,0);W(0x1407,750);
            B(0x1409,0);B(0x1412,0);B(0x1414,4);B(0x1415,4);B(0x1416,16);B(0x1417,4);B(0x141B,1);
        }
        if(supportActor!=0||bodySwitchState is not null||spiritBombState is not null||transformation||giantProjectile!=0||giantPhysical||solarFlare||moonPhysical)
            foreach(var lane in new[]{0,2})
            {
                var actor=lane==0?0x1400:0x1440;
                if((data.ReadByte(0x0D8200+(m.ReadByte(actor+0x20)&127))&128)!=0)
                    B(0x10000+data.ReadWord(0x05C021+lane)+1,128);
            }
        if(spiritBombState is{} spirit)B(0xC37,spirit);
        if(spiritBombGrouped){if(spiritBombState is null)throw new ArgumentException("Group probe requires a Spirit scene.");B(0x14C7,4);}
        var frame=0;var sounds=new List<PcMotionCue>();var frames=new List<PcMotionFrame>();
        // Source script3A initializes arena4 before ordinary selected-action tier5.
        // Keep this exact video through drawing; the legacy generic initializer
        // includes another tier5 prefill and does not belong to this owner.
        var normalVideo=arenaContext is{} explicitArena?PcResolvedSkillComponentReference.InitializeArena(data,m,explicitArena):selectedStatus is{} statusArena?PcResolvedSkillComponentReference.InitializeArena(data,m,statusArena):groupedExplosion is{} explosionArena?PcResolvedSkillComponentReference.InitializeArena(data,m,explosionArena):syougekiha is{} syougekihaArena?PcResolvedSkillComponentReference.InitializeArena(data,m,syougekihaArena):timeFreeze is{} freezeArena?PcResolvedSkillComponentReference.InitializeArena(data,m,freezeArena):ordinaryBarrage is{} barrageArena?PcOrdinaryBarrageReference.InitializeArena(data,m,barrageArena):normalMenuSkill is{} normalArena?PcNormalMenuSkillReference.InitializeArena(data,m,normalArena):null;
        var moonVideo=moonPhysical?PcMoonPhysicalReference.InitializeArena(data,m):null;
        var setup=new OriginalCounterattackPresentation(data,m);
        if(normalMenu||barrage||freeze||syougekihaEntry||explosionGroup||selectedStatusEntry){var selected=setup.SelectEffect();observeWrites?.Invoke(0,selected);}
        var initialWrites=moonPhysical?setup.SelectEffect():new OriginalBattleEffectSetup(m).Start(effect);observeWrites?.Invoke(0,initialWrites);
        if(moonPhysical&&m.ReadByte(0xB7)!=effect)throw new InvalidDataException("Moon physical source selector changed effect.");
        if(jumpTraining||gravityTraining)
        {
            // 05:86EA seeds both fades before B045 clears the active lane.
            // Training skips the opposing display/fade lane, retaining15.
            B(0x1429,15);B(0x1469,15);B(0x1D6,128);W(0xE03,effect<0x74?10:effect<0x78?5:2);W(0xE0A,10);
            if(jumpTraining){for(var i=0;i<16;i++)B(0x1480+i,data.ReadByte(0x1D9522+i));setup.LoadPalette(0x1460);}
        }
        var selectionFinish=selectedStatusEntry||syougekihaEntry||ordinaryBarrage is{} selectionContext&&selectionContext.TryGetProperty("SelectionFinish",out var sourceFinish)&&sourceFinish.GetBoolean();
        if(!explosionGroup)setup.ResetScroll();
        var selectedBarrageEntry = ordinaryBarrage is {} entryContext &&
            entryContext.TryGetProperty("SelectedBarrage", out var selectedEntry) && selectedEntry.GetBoolean();
        var afterActionNameWait = ordinaryBarrage is {} barrageEntry &&
            barrageEntry.TryGetProperty("EffectEntryAfterHeader", out var sourceEntry) && sourceEntry.GetBoolean() ||
            syougekiha is {} syougekihaEntryContext &&
            syougekihaEntryContext.TryGetProperty("EffectEntryAfterHeader", out var sourceSyougekihaEntry) && sourceSyougekihaEntry.GetBoolean() ||
            selectedStatus is {} statusEntryContext &&
            statusEntryContext.GetProperty("EffectEntryAfterHeader").GetBoolean();
        if (afterActionNameWait && (!selectionFinish || effect is not (0x20 or 0x22 or 0x26 or 0x50) ||
            (m.ReadByte(0x14C7) & 0x44) == 0x44 || m.ReadByte(0x1D6) >= 128 || m.ReadByte(0x14E8) != 0))
            throw new InvalidDataException("Post-header phase2 requires an ordinary, unstaged selected raw1/3/7 context.");
        if (selectedBarrageEntry && (!selectionFinish || !afterActionNameWait))
            throw new InvalidDataException("Selected SS barrage requires its explicit post-header phase2 entry state.");
        if (selectionFinish)
        {
            // 86EA's initial15 has completed during the action-name wait.
            // Ordinary894A preserves that zero when it reinitializes actors.
            var fade = afterActionNameWait ? 0 : 15;
            B(0x1429, fade);
            B(0x1469, fade);
        }
        if(!explosionGroup){setup.InitializeActors();B(0xB6,enemy?1:0);}
        if(selectionFinish)
        {
            // Match ordinary selection's C1C8 pulse classification after
            // InitializeActors. Existing contexts keep their prior setup.
            int Pulse(int slot)
            {
                var bodyFlags=m.ReadByte(slot)&0x24;
                var attribute=data.ReadByte(0x0D8200+(m.ReadByte(slot+0x20)&127));
                if((attribute&127)==0&&m.ReadByte(0x1EE)>=128)return 0x81;
                return bodyFlags==0x20?0x82:bodyFlags==0x24?0x83:0x80;
            }
            B(0x153B,Pulse(0x1400));B(0x153C,Pulse(0x1440));
        }
        if(strong&&!giantPhysical&&!moonPhysical){W(0x1407,10000);W(0x1447,10000);var initial=setup.StartHighPowerImpact();observeWrites?.Invoke(0,initial);}
        if(skill&&!explosionGroup)
        {
            B(0xB6,2);B(0x1427,2);B(0x1467,2);B((enemy?0x1440:0x1400)+0x12,effect-31);
            if(!transformation&&!superSaiyan){B(0x1541,2);var initial=new OriginalImpactAnimation(data,m).StartTierGraphics(5);observeWrites?.Invoke(0,initial);}
        }
        if (explosionGroup)
            PcGroupedExplosionReference.InitializeAfterImmediateResult(data, m);
        if(giantPhysical||moonPhysical)
        {
            // 05:8887/894A: ordinary selected6D belongs to20..6F,
            // retaining phase2, raising both bodies and loading tier5
            // without the counterattack-only05:8C45 BP gate.
            B(0xB6,2);B(0x1427,2);B(0x1467,2);B(0x1541,2);
            var initial=new OriginalImpactAnimation(data,m).StartTierGraphics(5);observeWrites?.Invoke(0,initial);
        }
        if(jumpTraining||gravityTraining){B(0xB6,enemy?1:0);B(0x1427,0);B(0x1467,0);B(0x1541,2);var initial=new OriginalImpactAnimation(data,m).StartTierGraphics(5);observeWrites?.Invoke(0,initial);}
        if(transformation){B(0xB0,0);B(0xB6,4);B(0x153C,0);}
        if(superSaiyan)
        {
            // 05:8772 selects effect68 before ordinary skill setup. It keeps
            // the selection phase5, raises both bodies and clears charging.
            if(superSaiyanBattleWindow){B(0xD66,0x1D);B(0x61,1);}
            B(0x14D2,knockoutMask);B(0xB6,5);B(0x1429,0);B(0xC37,0);B(0xC36,0);B(0x1EE,0);
        }
        if(spiritBombState is not null){B(0x1412,effect==0x55?54:53);if(effect==0x59)B(0xB6,3);}
        if(bodySwitchState==128)B(0xB6,4);
        if(supportActor!=0)
        {
            // Gohan message42 and selected effect6B use their own setup,
            // not the ordinary skill tier5 prelude. Both begin with B0=0.
            B(0xB6,2);B(0xB0,0);B(0x1427,2);B(0x1467,2);B(0x1429,15);B(0x1469,15);
            B(0x153B,0x80);B(0x153C,0x80);
            if(supportActor==83){B(0x1421,0x80);B(0x71B,0);W(0x726,65535);if(presentationCounter==2){B(0x1467,1);B(0x1487,1);}}
        }
        // 05:BBF1 reverses side and sets counter mode; 05:8BED starts phase2.
        // Ordinary small actors retain the shared SelectEffect/ResetScroll layout.
        if(counterattack){B(0x14C2,(enemy?1:0)|2);B(0xB6,2);}
        if(continuation!=0)
        {
            // 05:8B5E/8CCC: physical continuation and escape pursuit own
            // effect12,phase2 and raised actors,not ordinary attack entry.
            B(0x14C2,(enemy?1:0)|(continuation==1?8:0));B(0x14C7,continuation==240?1:0);
            B(0xB6,2);B(0x1427,2);B(0x1467,2);B((enemy?0x1440:0x1400)+0x12,0);
            var restart=new OriginalBattleEffectSetup(m).Start(0x12);observeWrites?.Invoke(0,restart);
            // 05:95C9 preserves the request bus for display identities mapped to FF.
            var request=data.ReadByte(0x1D8C67+(m.ReadByte((enemy?0x1440:0x1400)+0x20)&127));
            if(request!=255){B(0x121B,request);B(0x121C,0x82);B(0x15E8,1);B(0x121E,4);B(0x24,0x8C);}
        }
        var actors=new OriginalActorAnimation(data,m);var display=new OriginalActorDisplay(data,graphics??data.CreateBattleGraphics(),m);
        var video=normalVideo??moonVideo??new OriginalVideoMemory();if(observeEffects is not null&&arenaContext is null&&!moonPhysical&&!normalMenu&&!barrage&&!freeze&&!syougekihaEntry&&!explosionGroup&&!selectedStatusEntry)PcBattleEffectReference.Initialize(data,m,video);var uploads=new OriginalVideoTransfers(data,m,video);
        // High-power physical setup and State894A run after the drawing pass.
        // The following NMI drains
        // its tier5 source buffer before another actor pose can overwrite it.
        // This setup boundary contributes no movie/input/audio clock tick.
        if(strong||giantPhysical||solarFlare||jumpTraining||gravityTraining||moonPhysical||normalMenu||barrage||freeze||syougekihaEntry||explosionGroup||selectedStatusEntry)uploads.ExecuteBlankingUpload();
        var markers=new OriginalHitMarkerAnimation(data,m);var objects=new OriginalObjectAnimation(data,m);var timed=new OriginalTimedObjectAnimation(data,m);
        var palettes=new OriginalActorPalettePulse(data,m);var backgrounds=new OriginalBackgroundAnimation(data,m);var shadows=new OriginalActorShadows(data,m);var auxiliary=new OriginalAuxiliaryActorAnimation(m);
        foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480})actors.Actor(slot).SoundEffectDispatcher=command=>{if(!prefix)sounds.Add(new(frame,command));};
        // Effect6B launches the ordinary timed battle caption (4F) and
        // waits for its completion (5F). Run the same message service before
        // the drawing pass; do not bypass the latch or supply player input.
        PcCaptionMessageReference? messages=null;
        if(supportActor==83||superSaiyan)
        {
            new OriginalBattleVisualScript(data,m).InitializeBattleTable();
            messages=new(data,m,null,id=>sounds.Add(new(frame,id)),true);
        }
        var camera=new OriginalBattleCamera(m);
        for(frame=0;frame<1800;frame++)
        {
            // High-power actor updates queue BG2 tile-map transfers in shared
            // WRAM. NMI consumes them before the next drawing pass reuses it.
            if(strong)uploads.ExecuteBlankingUpload();
            // Super Saiyan captions are interactive. Supply a canonical A
            // press at each real waiting boundary for offline conversion;
            // the clip owner must retain these gates for live player input.
            if(superSaiyan)
            {
                var waiting=(m.ReadByte(0x71B)&0x7F) is 2 or 3;
                if(waiting)observeCaptionInput?.Invoke(frame-1,m.ReadWord(0x14E4));
                B(0x47,waiting?128:0);
            }
            messages?.ExecuteTick();
            W(0x55,0);markers.ExecuteTick();objects.ExecuteTick(0);timed.ExecuteTick();var frontEnd=m.ReadWord(0x55);
            foreach(var lane in m.ReadByte(0x14E8)==2?new[]{0,4,2,6}:new[]{0,2,4,6})
            {
                if((jumpTraining||gravityTraining)&&lane==2)continue; // 05:828x skips the primary opponent lane for1D6>=80.
                var begin=m.ReadWord(0x55);var d=display.ExecuteDisplayAndFade(lane);
                observeActorSprites?.Invoke(frame,lane,begin,m.ReadWord(0x55));observeDisplay?.Invoke(frame,lane,d);
            }
            var actorEnd=m.ReadWord(0x55);palettes.ExecuteTick();var bg0=backgrounds.ExecuteTick(0);var bg1=backgrounds.ExecuteTick(16);observeWrites?.Invoke(frame,bg0.PpuWrites.Concat(bg1.PpuWrites).ToArray());objects.ExecuteTick(8);objects.ExecuteTick(16);var backEnd=m.ReadWord(0x55);shadows.ExecuteTick();auxiliary.ExecuteTick();
            // Match the complete source14258 drawing boundary, including
            // hidden unused OAM entries before its upload and state hash.
            // This owner exports all OAM; other producers retain their keys.
            if(moonPhysical||normalMenu||barrage||freeze||syougekihaEntry||explosionGroup||selectedStatusEntry)for(var at=m.ReadWord(0x55);at<512;at+=4)B(0x401+at,240);
            uploads.ExecuteBlankingUpload();
            if(!prefix)observeEffects?.Invoke(frame,m,video,frontEnd,actorEnd,backEnd);
            if(!prefix)frames.Add(new(m.ReadWord(0x1424),m.ReadWord(0x1426),m.ReadByte(0x1421)&127,m.ReadByte(0x1422)^(m.ReadByte(0x1428)==25?64:0),
                m.ReadWord(0x1464),m.ReadWord(0x1466),m.ReadByte(0x1461)&127,m.ReadByte(0x1462)^(m.ReadByte(0x1468)==25?64:0),
                m.ReadWord(0x33),m.ReadWord(0x35),m.ReadWord(0x17DF),m.ReadWord(0x17E1),m.ReadWord(0x17E3),m.ReadWord(0x17E5),m.ReadByte(0xB0)));
            camera.ExecuteTick();
            foreach(var slot in new[]{0x1400,0x1440})
            {
                try
                {
                    var tick=actors.ExecuteActorUpdate(slot);observeActorUpdate?.Invoke(frame,slot,tick);
                    if(repairGiantZeroRankWait&&!giantWaitRepaired&&(effect is 0x51 or 0x58)&&m.ReadByte(0x14CC)>0&&m.ReadByte(0x14CD)==0)
                    {
                        var caster=enemy?0x1440:0x1400;var recipient=caster^0x40;
                        // PC correction, not original-ROM equivalence: 9E:82EB's
                        // rank0 branch skips the 29 at82F4 and stops at82F7.
                        // The giant's B938 waits forever for that same cleanup;
                        // tier24/F06A deliberately has no autonomous completion.
                        // Insert exactly that omitted29 at the demonstrated
                        // deadlock. Keep rank/count/identity and all later script.
                        if(slot==caster&&m.ReadByte(caster+0x33)==0&&m.ReadByte(recipient+0x33)==0&&
                            ((data.ReadWord(0x1E8000+effect*2)+m.ReadWord(caster+0x35))&65535)==0x82F7&&
                            ((data.ReadWord(0x1E80FA+effect*2)+m.ReadWord(recipient+0x35))&65535)==0xB938&&
                            m.ReadByte(0xB8)==128&&m.ReadByte(0x1540)==0x24&&m.ReadByte(0x1546)==0x81&&m.ReadByte(recipient+0x20)==giantProjectile)
                        {
                            if(data.ReadByte(0x1E82EB)!=0x2E||data.ReadByte(0x1E82F0)!=10||data.ReadByte(0x1E82F4)!=0x29||data.ReadByte(0x1EB938)!=0x24||data.ReadWord(0x05E15F)!=0xF06A)
                                throw new InvalidDataException("Giant zero-rank correction does not match the demonstrated source wait.");
                            B(0xB0,m.ReadByte(0xB0)&0xFD);DbzLotss.RemakeCore.Content.Effects.EffectVmImpactCommandExecutor.ClearSharedImpactRoots(actors.Actor(caster));
                            giantWaitRepaired=true;observeGiantRecovery?.Invoke(frame);
                        }
                    }
                    observeWrites?.Invoke(frame+1,tick.PpuWrites);if(tick.Palette is{} palette)observePalette?.Invoke(frame+1,m,palette);
                    if(!skill&&supportActor==0&&!giantPhysical&&!jumpTraining&&!gravityTraining&&!moonPhysical&&tick.Script.Effect?.Trace.Any(t=>t.CommandId is 0x31 or 0x3B or 0x44)==true)throw new NotSupportedException("Identity/family-dependent main effect requires a keyed track.");
                }
                catch(NotSupportedException ex)
                {throw new NotSupportedException($"Source motion effect{effect:X2}/player{playerIdentity}/enemy{enemyIdentity}/side{enemy}/air{air}/flags{flags}/result{resultKey}/override{resultOverride}/frame{frame}/slot{slot:X4}/cursor{actors.Actor(slot).CurrentActorStreamCursor3536:X4}: {ex.Message}",ex);}
            }
            if((m.ReadByte(0xB8)&0xC0)==0xC0)
            {
                if(!prefix)return new(){Frames=frames.ToArray(),Cues=sounds.ToArray()};
                // 05:8B5E restarts the effect streams without resetting the
                // first projectile's geometry, VRAM, camera or object clocks.
                if(giantProjectile!=0)
                {
                    // A52E sees the giant long identity and the normal display
                    // identity installed by effect51. It restores BP and takes
                    // its nonlocal message40 return before ordinary skill flags.
                    var target=enemy?0x1400:0x1440;var normal=PcGiantForms.NormalIdentity(giantProjectile);
                    var originalMiss=projectileOrigin!.HitCount==0;var displayed=originalMiss?giantProjectile:normal;
                    if(m.ReadByte(target+1)!=giantProjectile||m.ReadByte(target+0x20)!=displayed)throw new InvalidDataException("Giant disc origin display differs before its return.");
                    var message=new OriginalBattleResultApplication(data,m).Apply();
                    if(originalMiss?(message!=4||m.ReadByte(target+1)!=giantProjectile||m.ReadLong(target+7)!=20000||m.ReadWord(0x1527)!=0x8020):
                        (message!=0x40||m.ReadByte(target+1)!=normal||m.ReadLong(target+7)!=2000||m.ReadWord(0x1527)!=0))
                        throw new InvalidDataException("Giant disc origin result differs from A52E.");
                }
                prefix=false;effect=returningEffect;var next=resultOverride!;
                B(0xB6,2);B(0x14C2,(enemy?1:0)|(effect==0x58?8:0));B(0x14C7,0);if(effect==0x58)B((enemy?0x1440:0x1400)+0x12,0);
                B(0x14CC,next.HitCount);B(0x14CD,next.Rank);B(0x14CE,next.Companion);W(0x14CF,next.Damage24);B(0x14D1,next.DamageHigh);
                var before=observeProjectileBoundary is null?null:m.Bytes.ToArray();
                var restart=new OriginalBattleEffectSetup(m).Start(effect);observeWrites?.Invoke(0,restart);
                if(before is not null)observeProjectileBoundary!(before,m.Bytes.ToArray());
                frame=-1;continue;
            }
            W(0x4F,m.ReadWord(0x4F)+1);W(0x51,m.ReadWord(0x51)+1);
        }
        throw new NotSupportedException($"Source effect unfinished: L cursor {actors.Actor(0x1400).CurrentActorStreamCursor3536:X4} R cursor {actors.Actor(0x1440).CurrentActorStreamCursor3536:X4}; range {m.ReadWord(0x17E5):X4} camera {m.ReadByte(0x14FF):X2}; ready {m.ReadByte(0xB8):X2} sync {m.ReadByte(0xB9):X2}; L {m.ReadWord(0x1424):X4},{m.ReadWord(0x1426):X4} R {m.ReadWord(0x1464):X4},{m.ReadWord(0x1466):X4}.");
    }
    public static (int Effect,int Power,int OpposingPower) Select(OriginalEffectData data,int level,int attack,int random,bool air,int flags,int power,int opposingPower)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1401,0);m.WriteByte(0x1441,21);m.WriteByte(0x1402,level);m.WriteByte(0x1414,attack);m.WriteByte(0x1454,4);
        m.WriteWord(0x1407,power);m.WriteByte(0x1409,power>>16);m.WriteWord(0x1447,opposingPower);m.WriteByte(0x1449,opposingPower>>16);
        m.WriteByte(0x1E7,flags);m.WriteByte(0x17D2,air?1:0);m.WriteByte(0x2F,random);
        var original=new OriginalBattleHitCalculation(data,m);var a=original.EffectivePower(0x1400);var b=original.EffectivePower(0x1440);
        new OriginalCounterattackPresentation(data,m).SelectEffect();return (m.ReadByte(0xB7),a,b);
    }
    public static byte[] Backdrop(OriginalEffectData data,int arena,PcMotionFrame f)
    {
        var m=new EffectVmMemory(new byte[0x20000]);new PcBattleBackgroundReference(data,m).InitializeIndex(arena,arena==10?2:0);
        var vram=new byte[65536];m.Bytes.Span.Slice(0x18000,0x4000).CopyTo(vram.AsSpan(0x8000));m.Bytes.Span.Slice(0x1C000,0x3000).CopyTo(vram.AsSpan(0xD000));
        var video=new OriginalVideoMemory(vram,m.Bytes.Slice(0x200,512).ToArray(),new byte[544]);
        return OriginalMode0Renderer.Render(video,[new(0x3C,2),new(0x61,3),new(0x69,4,(ushort)f.NearX,(ushort)f.NearY),new(0x73,5,(ushort)f.FarX,(ushort)f.FarY)],(byte)(f.Layers&12),opaqueBackdrop:true);
    }
    public static void Probe(string rom,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh report.");
        var data=new OriginalEffectData(File.ReadAllBytes(rom));var good=new List<object>();var bad=new List<object>();
        foreach(var effect in Enumerable.Range(0,16).Concat(new[]{0x12,0x13,0x14}))foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})for(var result=0;result<5;result++)
        {
            try{var clip=Build(data,effect,air,enemy,result);good.Add(new{effect,air,enemy,result,frames=clip.Frames.Length,poses=clip.Frames.Select(f=>(f.LeftPose,f.RightPose)).Distinct().Count(),cues=clip.Cues.Length});}
            catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or InvalidOperationException){bad.Add(new{effect,air,enemy,result,reason=ex.Message});}
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Converted=good,Unresolved=bad,CpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Physical projection: {good.Count} finished tracks; {bad.Count} explicit unresolved owners. No CPU, window, audio device or player files.");
    }
}
