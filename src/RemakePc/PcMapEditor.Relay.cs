using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// A Studio project template. All chapter content goes through the same
// project documents as an ordinary edit. The player has no chapter-specific code.
internal sealed partial class PcMapEditor
{
    internal void BuildRelay()
    {
        const string pod="story/departure/pod", scout="fighter/scout/idle", robot="fighter/rook/field";
        const string keeper="field/npc/0/3/12/0";
        var m=PcModFiles.Read<PcModManifest>(root,"mod.json");
        var drone=cast.Single(c=>c.Id=="scout");
        var rook=cast.Single(c=>c.Id=="rook");
        var warden=drone with {Id="warden",Name="Warden",Ai="desperate",Levels=[
            new(1,800,60,650,24,75,"rush",["pulse-shot"]),
            new(2,430,70,700,26,125,"pulse-shot",["rush"])]};
        library.SaveFile(root,m.Characters!,new[]{drone,rook,warden});
        library.SaveFile(root,m.Dialogue,new PcModDialogue());
        var ridge=PcModMap.Create("ridge",content.CampaignData.Map(0),false,800,1024,width:30,height:18)
            with {StartX=232,StartY=184};
        for(int i=0;i<ridge.Blocked.Length;i++)
        {
            int x=i%30,y=i/30;
            ridge.Blocked[i]=y<8 && x<11 || y<6 && x<13 || y>=3 && y<6 && x>=17 && x<=20 ||
                y>=10 && y<14 && x<3;
        }
        var refuge=story.Maps.Single(x=>x.Id=="shelter");
        var station=story.Maps.Single(x=>x.Id=="station");
        var nurse=content.CampaignData.Rooms.Single(r=>r.Door==7).Npcs.First(n=>n.Image!=null).Image!;
        PcModFieldEvent Event(string id,string map,int x,int y,string art,params PcModStoryStep[] sequence) =>
            new(id,0,x,y,art,sequence){Location=map};
        PcModFieldEvent Door(string id,string from,int x,int y,string to,int dx,int dy,string image,string line)=>
            Event(id,from,x,y,image,new PcModStoryStep([line]){Travel=to,Arrival=new(dx,dy)}) with {Repeat=true};
        var opening=Event("distress","ridge",232,160,robot,
            new(["Three taps. A pause. Three more.",
                 "Rook! Is that you on the radio?",
                 "No. That's my old rescue code."]){Film="sos",Beat=new(null,"The Last Relay",false,[],null)},
            new(["The mine sealed itself with my crew inside!",
                 "Find the missing scout to the north or go west to the relay.",
                 "The hut to the east has supplies."]){Reward=new(null,null,null,150,0,null),
                 Action=new("Join",new(10,128,1),128,0,0,null)});
        var rescue=Event("rescue","ridge",248,72,keeper,
            new(["My leg is stuck!","Rook, watch out! A drone!"],Opponent:"scout",Level:1){Boss=new([],"retreat",0),Next="safe"},
            new(["Come back when you've rested."]){Label="retreat",Next="end"},
            new(["You saved me! Here, take my key.",
                "The Warden keeps a spare body. My key disables its guard."]){Label="safe",SetFlag="key",
                Reward=new(null,null,null,80,0,null),Sequence=new([new("Rest","Party",0)],null,[])}) with {Repeat=true,UnlessFlag="key"};
        var gate=Event("mine","ridge",120,144,pod,
            new(["Go into the mine?"]){Yes="go",No="end"},
            new(["The cable hums."]){Label="go",Travel="station",Arrival=new(128,152)}) with {Repeat=true};
        var boss=Event("warden","station",128,96,scout,
            new(["Rook slots in the key.","Guard offline."]){IfFlag="key",Otherwise="guard",Next="core"},
            new(["Intruder alert!"],Opponent:"scout",Level:2){Label="guard",Boss=new([],"lost",0)},
            new(["I know your voice, Warden. Let my crew go!",
                 "RESCUE UNIT. RETURN TO STORAGE."],Opponent:"warden",Level:1){
                    Label="core",Boss=new([new(2,"Backup shell online!",new(null,"warden",2),null),
                        new(3,"Rook, take my KI!",null,null){Action=new("Transform",null,128,0,0,new(128,10){Hp=140,Ki=30,Bp=350,SpriteCurve=128})},
                        new(4,"A sentry comes online!",null,new(4))],"lost",0),Next="clear"},
            new(["Rook drags you out.","Try the hut. We need to recover."]){Label="lost",Travel="ridge",Arrival=new(232,184),Next="end"},
            new(["The lock clicks.","Three taps from the other side. Rook taps back."]){Label="clear",Film="blackout",SetFlag="rescued"},
            new(["Everyone made it!","Wait. The signal is still coming from the sea..."]){
                Beat=new(null,"Dawn on the ridge",true,["The Last Relay","Next: The island"],"ridge")}) with {Repeat=true,UnlessFlag="rescued"};
        var film=new PcModFilm("sos",[
            new("ridge",112,[new([pod],184,32,120,144)],X:80,ToX:0,FadeIn:14,Text:"Somewhere on Earth...",Sound:"pulse"),
            new("station",90,[new(["fighter/scout/idle","fighter/scout/guard"],128,108,Every:16)],
                Flash:2,Text:"SEAL THE MINE.",Sound:"hit",FadeOut:18),
            new("ridge",96,[new(["fighter/rook/dash"],244,40,110,110,Duration:52),
                new(["fighter/rook/idle"],110,110,Start:52)],FadeIn:10,Sound:"pulse")]);
        var project=new PcModStory([
            opening,rescue,gate,boss,
            Door("refuge","ridge",344,184,"shelter",128,152,"field/object/0/3/4","Come on in!"),
            Door("outside","shelter",128,176,"ridge",312,184,pod,"Back to the ridge."),
            Door("escape","station",128,176,"ridge",144,152,pod,"Back outside."),
            Event("supply","shelter",96,112,nurse) with {Repeat=true,Shop=[new(1,15,5),new(4,12,4),new(8,65,20)]},
            Event("training","shelter",152,112,keeper) with {Repeat=true,Training=new(8,3)},
            Event("rest","shelter",128,96,pod,new PcModStoryStep(["HP and KI restored."]){
                Sequence=new([new("Rest","Party",0)],null,[])}) with {Repeat=true},
            Event("beacon","ridge",232,160,robot,new PcModStoryStep(["Ready to sail?"]){Yes="yes",No="end"},
                new(["A new signal!"]){Label="yes",Travel="relay"}) with {Repeat=true,IfFlag="rescued"},
            Door("home","relay",128,144,"ridge",232,184,pod,"Return to the crew.")
        ],[]){
            Maps=[ridge,refuge,station,story.Maps.Single(x=>x.Id=="relay")],
            Heroes=[new(128,"Rook",[new(1,200,40,565,0,10),new(2,235,8,90,35,12),new(3,260,10,110,140,14)],Fighter:"rook")],
            Films=[film,story.Films.Single(f=>f.Id=="blackout")],
            Saga=new(){Opening=new("ridge","distress",[new(0,0,5)]),Templates=new(){["branch"]=gate.Steps}},
            Audio=[new("Map / ridge","music-0-04",null),new("Film / sos","music-2-05",null),
                new("Event battle / warden","music-2-04",null)]};
        Commit(project);
        SaveChanges();
    }
}
