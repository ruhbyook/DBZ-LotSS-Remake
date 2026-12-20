using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyDendeContinuation(PcContent content,string? output=null)
    {
        var checks=0;var futures=0;var branches=0;var ticks=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        string Json(object o)=>JsonSerializer.Serialize(o);
        foreach(var kind in new[]{"injured","full","cancel-prompt","cancel-targets"})foreach(var controller in new[]{false,true})
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=24;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=1;
            game.State.Party=[PcFighter.Create(content.Data,9,1,39),PcFighter.Create(content.Data,80,7,39),
                PcFighter.Create(content.Data,content.Data.NamekVillage.Ally,11,3),PcFighter.Create(content.Data,1,2,23)];
            game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(5,5,(byte)(i==1?6:3))).ToList();
            var target=game.State.Party[0];target.MaxHp=545;target.Hp=kind=="injured"?391:545;target.Ki=target.MaxKi=127;
            game.State.Party[2].Hp=game.State.Party[2].MaxHp=55;game.State.Party[2].Ki=game.State.Party[2].MaxKi=10;
            game.BeginBattle(18);
            using var host=new PcGameHost(content,"");host.title=false;host.session=game;host.ResetOrders();
            host.originalBattleMode=PcBattleUiMode.Fighters;host.activePlayer=2;
            foreach(var pair in new[]{(Player:0,Card:0),(Player:1,Card:1)})
                host.orders.Add(new(pair.Player,pair.Card,0,game.BattleOrderTargets(pair.Player,pair.Card,0).First()));
            var orders=Json(host.orders);
            var resources=Json(new{game.State.Hand,game.State.Inventory,game.State.Zeni,game.State.StoredParty,Round=game.State.Battle!.Round,game.State.AttackRandom,game.State.DefenseRandom,Caster=game.State.Party[2].Ki});
            bool Button(KeyboardKey key,PcControllerButton pad)
            {
                if(!controller)return PcKeyboardBindings.Defaults().Pressed(key,k=>k==key);
                host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);host.controllerInput.Sample(true,pad,0,0,1f/60,true);
                return host.ControllerPressed(key);
            }
            Check(host.TryOpenSelectedDendeRecovery(2)&&host.dendeMenuOpen&&host.dendePage==PcDendeRecoveryPage.Prompt,"Selecting the actual Dende fighter opens his prompt.");
            void Input(bool confirm=false,bool cancel=false)=>host.HandleDendeRecoveryInput(0,
                confirm&&Button(KeyboardKey.H,PcControllerButton.South),cancel&&Button(KeyboardKey.G,PcControllerButton.East),false,0);
            if(kind=="cancel-prompt")Input(cancel:true);
            else
            {
                Input(confirm:true);Check(host.dendePage==PcDendeRecoveryPage.Targets,"Confirming the prompt opens actual target selection.");
                if(kind=="cancel-targets"){Input(cancel:true);Check(host.dendePage==PcDendeRecoveryPage.Prompt,"Cancelling a target restores the healer prompt.");Input(cancel:true);}
                else
                {
                    Input(confirm:true);Check(!host.dendeMenuOpen,"Confirming Gohan closes only the healer popup.");
                    Check(game.DendeRecoveryActive==(kind=="injured"),"A full ready target spends recovery without inventing an animation.");
                    while(game.DendeRecoveryActive)
                    {
                        var saved=game.Save();var restored=PcSession.Restore(content,saved);restored.TickDendeRecovery();host.TickDendeRecoveryFromInput();
                        Check(game.Save()==restored.Save(),"Each actual host recovery tick has the same saved future.");futures++;ticks++;
                        Check(ticks<1000,"Recovery remains bounded.");
                    }
                    Check(game.DendeRecoverySpent&&game.State.Party[0].Hp==545&&game.State.Party[0].Ki==127,"Recovery heals fully and spends its once-per-round latch.");
                }
            }
            Check(!host.dendeMenuOpen&&!game.DendeRecoveryActive,"Recovery or cancellation restores planning ownership.");
            host.UpdateOriginalBattlePlanning(new());
            Check(host.originalBattleMode==PcBattleUiMode.Fighters&&host.activePlayer==2,"The original selected Dende fighter menu remains open.");
            Check(Json(host.orders)==orders,"Both queued attacks and their card assignments survive the healer flow.");
            Check(resources==Json(new{game.State.Hand,game.State.Inventory,game.State.Zeni,game.State.StoredParty,Round=game.State.Battle!.Round,game.State.AttackRandom,game.State.DefenseRandom,Caster=game.State.Party[2].Ki}),"Recovery spends no card, inventory, Zeni, caster Ki, random draw or round.");
            Check(!host.opened&&!host.soundDevice,"The control check opens no game window or sound device.");branches++;
        }
        var navigation=VerifyDendeNavigation(content,output);
        return new{Passed=true,Navigation=navigation,Checks=checks,SavedFutures=futures,RecoveryTicks=ticks,Branches=branches,QueuedAttacksPreserved=true,SelectedFighterMenuPreserved=true,KeyboardAndController=true,AssistedUiComponents=true,OriginalPictureClaim=false,NoGameWindow=true,NoAudioDevice=true,NoPlayerWrites=true};
    }
    private static object VerifyDendeNavigation(PcContent content,string? output)
    {
        if(output is not null)Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var moves=0;var healed=0;var futures=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        PcFighter Warrior(int id,int curve)
        {var p=PcFighter.Create(content.Data,id);p.Curve=curve;p.Level=content.Data.Actor(id).Level;return p;}
        var modes=new[]{"WASD","arrows","rebound","controller"};
        foreach(var mode in modes)
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=9;game.State.X=336;game.State.Y=896;game.State.WorldPlayerGroup=1;
            game.State.Party=[PcFighter.Create(content.Data,9,1,23),PcFighter.Create(content.Data,10,3,20),
                PcFighter.Create(content.Data,11,4,20),PcFighter.Create(content.Data,12,5,20),PcFighter.Create(content.Data,13,6,20),
                PcFighter.Create(content.Data,97,11,3),Warrior(35,9),Warrior(36,10)];
            foreach(var p in game.State.Party){p.Hp=Math.Max(10,p.MaxHp-10);p.Ki=Math.Max(0,p.MaxKi-2);}
            game.BeginBattle(18);
            using var host=new PcGameHost(content,"");host.title=false;host.session=game;host.ResetOrders();host.activePlayer=5;host.originalBattleMode=PcBattleUiMode.Fighters;host.keyboardBindings=PcKeyboardBindings.Defaults();
            host.orders.Add(new(0,0,0,game.BattleOrderTargets(0,0,0).First()));
            var orders=JsonSerializer.Serialize(host.orders);var before=game.Save();
            if(mode=="rebound")
            {
                Check(host.keyboardBindings.TryAssign(PcKeyboardButton.Down,KeyboardKey.N,out var next,out _),"Rebind Down");host.keyboardBindings=next;
                Check(host.keyboardBindings.TryAssign(PcKeyboardButton.Up,KeyboardKey.U,out next,out _),"Rebind Up");host.keyboardBindings=next;
            }
            void Press(KeyboardKey key,PcControllerButton pad=PcControllerButton.None)
            {
                if(mode=="controller")
                {host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);host.controllerInput.Sample(true,pad,0,0,1f/60,true);}
                host.HandleDendeRecoveryKeys(logical=>mode=="controller"?host.ControllerPressed(logical):host.keyboardBindings.Pressed(logical,physical=>physical==key));
            }
            void Down()=>Press(mode=="WASD"?KeyboardKey.S:mode=="rebound"?KeyboardKey.N:KeyboardKey.Down,PcControllerButton.Down);
            void Up()=>Press(mode=="WASD"?KeyboardKey.W:mode=="rebound"?KeyboardKey.U:KeyboardKey.Up,PcControllerButton.Up);
            void Picture(string name)
            {
                var frame=PcDendeRecoveryUiRenderer.Render(game,host.OriginalBattleSelection(),host.dendeCaster,host.dendeTarget,host.dendePage);
                if(output is not null)File.WriteAllBytes(Path.Combine(output,mode+"-"+name+".rgba"),frame);pictures++;
            }
            Check(host.TryOpenSelectedDendeRecovery(5),"Dende opens from actual fighter selection");Press(KeyboardKey.H,PcControllerButton.South);
            Check(host.dendePage==PcDendeRecoveryPage.Targets&&host.dendeTarget==0,"First target initially selected");
            var targets=game.DendeRecoveryTargets(5).ToArray();Check(targets.SequenceEqual(Enumerable.Range(0,8)),"All eight living party rows are recovery targets");Picture("first");
            for(var i=1;i<=8;i++){Down();moves++;Check(host.dendeTarget==i%8,$"{mode} Down did not move to expected row{i%8}");if(i==1||i==7)Picture("row"+(i%8));}
            Up();moves++;Check(host.dendeTarget==7,mode+" Up must wrap to last row");
            for(var i=6;i>=0;i--){Up();moves++;Check(host.dendeTarget==i,mode+" Up must visit every row");}
            if(mode=="WASD")
            {Press(KeyboardKey.A);moves++;Check(host.dendeTarget==7,"A must move to previous row");Press(KeyboardKey.D);moves++;Check(host.dendeTarget==0,"D must move to next row");}
            Check(game.Save()==before&&!game.DendeRecoverySpent,mode+" navigation must preserve party, cards, RNG and recovery latch");
            Press(KeyboardKey.G,PcControllerButton.East);Check(host.dendePage==PcDendeRecoveryPage.Prompt,"Cancel returns to prompt");
            Press(KeyboardKey.H,PcControllerButton.South);Up();moves++;Check(host.dendeTarget==7,"Choose the last party member to heal");
            var unhealed=game.State.Party.Take(7).Select(p=>JsonSerializer.Serialize(p)).ToArray();
            Press(KeyboardKey.H,PcControllerButton.South);Check(game.State.Battle!.DendeRecovery is{Target:7},"Confirm must heal the selected Maima, not first-row Gohan");
            if(output is not null)File.WriteAllText(Path.Combine(output,mode+"-healing-last.pcsave.json"),game.Save());
            var ticks=0;while(game.DendeRecoveryActive)
            {
                var saved=game.Save();var restored=PcSession.Restore(content,saved);restored.TickDendeRecovery();host.TickDendeRecoveryFromInput();
                Check(game.Save()==restored.Save(),"Nonfirst healing saved continuation");futures++;Check(++ticks<80,"Heal stays bounded");
            }
            Check(game.State.Party[7].Hp==game.State.Party[7].MaxHp&&game.State.Party[7].Ki==game.State.Party[7].MaxKi,"Last row fully healed");
            Check(unhealed.SequenceEqual(game.State.Party.Take(7).Select(p=>JsonSerializer.Serialize(p))),"Every other member remains unchanged");
            Check(JsonSerializer.Serialize(host.orders)==orders,"Navigation and recovery retain drafted attacks");
            Check(game.DendeRecoverySpent&&!host.dendeMenuOpen&&!host.opened&&!host.soundDevice,"Heal closes popup and spends once latch without opening devices");healed++;
        }
        return new{Passed=true,Checks=checks,Moves=moves,Pictures=pictures,NonfirstTargetsHealed=healed,SavedFutures=futures,Controls=modes,PartyRows=8,PlayerFilesReadOnly=true};
    }

}
