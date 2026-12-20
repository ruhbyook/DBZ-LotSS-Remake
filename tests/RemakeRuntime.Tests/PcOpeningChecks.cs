using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcOpeningChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var checks=0;var futures=0;var rejected=0;var frames=0;var pages=0;
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);checks++;}
        var data=content.Data.Opening??throw new InvalidOperationException("No native opening data.");
        var source=new OriginalEffectData(rom);var reference=new PcOpeningMotionReference(rom);
        Check(data.ZoomThresholds.SequenceEqual(new[]{320,272,256,240,192,160,128,0})&&data.ZoomSteps.SequenceEqual(new byte[]{16,8,4,2,4,8,16,24}),"Original zoom table");
        Check(data.Music==2&&data.Heads.Select(h=>(h.X,h.Y)).SequenceEqual(new[]{(40,135),(216,135),(128,47)}),"Original soundtrack and portrait positions");
        Check(data.PreservedParentIdentity is not null&&content.Data.PreviousContentIdentities.Contains(data.PreservedParentIdentity),"Opening preserves immediate parent save identity");
        for(var a=0;a<256;a++)foreach(var scale in new[]{0,1,239,240,255,256,320,1024,32767,32768,65535})
        {var n=new PcOpeningState{Angle=a,Scale=scale};Check(PcOpeningMotion.Matrix(data,a,scale)==reference.Run(n,0,0,"matrix").Matrix,"Byte sine table transform including word wrap");}
        foreach(var scale in new[]{0,1,16,127,128,160,191,192,239,240,255,256,271,272,287,288,319,320,1024,32768,65535})
        for(var row=0;row<8;row++)foreach(var angle in new[]{0,1,255,65535})
        {
            var n=new PcOpeningState{Scale=scale,ZoomStep=row,Angle=angle,CenterX=65535,CenterY=65535};var expected=reference.Run(n,0,0,"zoom");var active=PcOpeningMotion.Zoom(data,n);
            Check(active==expected.Active&&n.Scale==expected.Scale&&n.Angle==expected.Angle&&n.CenterX==expected.CenterX&&n.CenterY==expected.CenterY&&n.ZoomStep==expected.Step,"Source zoom old-row decrement,thresholds and terminal wrap");
        }
        for(var step=0;step<16;step++)foreach(var exiting in new[]{false,true})foreach(var angle in new[]{0,4,5,65519,65520,65535})for(var clock=0;clock<64;clock++)
        {
            var n=new PcOpeningState{Scale=(clock&1)==0?240:255,ScaleUp=(clock&2)!=0,CameraStep=step,Angle=angle,ScrollX=(clock&4)==0?0:65535,ScrollY=clock%10};var expected=reference.Run(n,clock,0,"camera",exiting);PcOpeningMotion.Camera(n,clock,exiting);
            Check(n.Scale==expected.Scale&&n.ScaleUp==expected.ScaleUp&&n.Angle==expected.Angle&&n.ScrollX==expected.X&&n.ScrollY==expected.Y&&n.CameraStep==expected.Camera,"Original camera steps,pulsation and word arithmetic");
        }
        foreach(var color in new[]{0,1,31,992,31744,32767,65535,data.PaletteZero})for(var clock=0;clock<256;clock++)
        {var n=new PcOpeningState{Backdrop=color};Check(PcOpeningMotion.Backdrop(color,data.PaletteZero,clock)==reference.Run(n,clock,data.PaletteZero,"color").Color,"Source two-pass backdrop palette pulse");}
        var g=PcSession.New(content);var initial=g.Save();var initialResources=Resources(g);var phases=new HashSet<PcOpeningPhase>();var captures=new List<string>();var portraitTicks=0;var leadTicks=0;var waitTicks=0;var phaseSaves=new Dictionary<PcOpeningPhase,string>();
        while(g.OpeningActive)
        {
            var n=g.State.Story!.Opening!;phases.Add(n.Phase);phaseSaves.TryAdd(n.Phase,g.Save());
            if(n.Phase==PcOpeningPhase.Lead)leadTicks++;
            if(n.Phase==PcOpeningPhase.Portraits){portraitTicks++;Check(g.CurrentDialoguePage?.Text=="and has came to recruit\nGoku to help him\ndestroy the planet!","First caption held during three portraits");Check(g.State.Dialogue is null,"Portrait reveal owns input independently");}
            if(n.Phase==PcOpeningPhase.ExitWait)waitTicks++;
            Check(!g.Move(1,0)&&!g.ToggleFlight()&&!g.CanOpenCharacterTools&&!g.CanOpenFieldItems,"Opening owns field and character controls");
            var saved=g.Save();var loaded=PcSession.Restore(content,saved);Check(loaded.Save()==saved,"Canonical opening save");futures++;
            if(g.CanAdvanceOpening)
            {
                Check(g.CurrentDialoguePage is not null,"Text phase has visible page");
                // Leave each ready page on screen for several motion ticks,then advance.
                if(n.Timer==0&&frames%5!=0){g.TickStory();loaded.TickStory();}
                else{pages++;g.AdvanceDialogue();loaded.AdvanceDialogue();}
            }
            else
            {try{g.AdvanceDialogue();throw new InvalidDataException("Accepted opening input");}catch(InvalidOperationException){}Check(g.Save()==saved,"Input cannot skip zoom,reveal or fade");g.TickStory();loaded.TickStory();}
            Check(g.Save()==loaded.Save(),"Saved opening future");Check(Resources(g)==initialResources,"Opening preserves party,cards,inventory and RNG");
            if(g.OpeningActive&&(frames%32==0||g.State.Story!.Opening!.Phase==PcOpeningPhase.Portraits&&g.State.Story.Opening.Timer%32==1))
            {
                var now=g.State.Story!.Opening!;var id=$"opening-{frames:D4}-{now.Phase}-{now.Heads}";var file=Path.Combine(PcCapturePaths.Root(content,output),id+".rgba");File.WriteAllBytes(file,PcOpeningRenderer.Render(g));captures.Add(file);
            }
            Check(++frames<4096,"Opening terminates without old runtime");
        }
        Check(phases.Count==Enum.GetValues<PcOpeningPhase>().Length&&pages==7,"All ten opening phases and seven pages reach field control");
        Check(portraitTicks==96&&leadTicks==31&&waitTicks==64,"Native lead,three portrait holds and exit wait");
        Check(g.State.Map==0&&g.State.X==2160&&g.State.Y==2688&&g.State.Dialogue is null&&g.State.Story is null&&g.CanOpenCharacterTools,"Original first-map entry and released controls");
        Check(g.Move(0,1),"Walking works immediately after opening");
        File.WriteAllText(PcCapturePaths.State(content,output,"native-opening-new-game"),initial);
        foreach(var (phase,saved) in phaseSaves)File.WriteAllText(PcCapturePaths.State(content,output,"opening-"+phase),saved);
        var corruptions=new Action<JsonObject>[]
        {
            j=>Opening(j)["Phase"]=999,j=>Opening(j)["Timer"]=-1,j=>Opening(j)["Scale"]=65536,j=>Opening(j)["ZoomStep"]=8,
            j=>Opening(j)["CameraStep"]=16,j=>Opening(j)["NextMatrix"]=null,j=>Opening(j)["Display"]!["Matrix"]=null,
            j=>Opening(j)["NextMatrix"]!["HorizontalScale"]=32768,j=>Opening(j)["Display"]!["CenterX"]=-1,
            j=>Opening(j)["Display"]!["Brightness"]=16,j=>Opening(j)["Lines"]=12,j=>Opening(j)["Heads"]=4,
            j=>j["Story"]!["Scene"]!["PlayerX"]=1,j=>j["Story"]!["Scene"]!["Takeoff"]=1,j=>j["Map"]=1,j=>j["Flying"]=true,j=>j["PendingFieldScript"]=0,j=>j["Story"]!["Stage"]=0,
            j=>j["Story"]!["Recovery"]=JsonSerializer.SerializeToNode(new PcFieldRecovery()),
            j=>j["Dialogue"]=JsonSerializer.SerializeToNode(new PcDialogueState{Script=47}),
        };
        foreach(var edit in corruptions)Reject(initial,edit);
        Reject(phaseSaves[PcOpeningPhase.Lead],j=>Opening(j)["Timer"]=32);
        Reject(phaseSaves[PcOpeningPhase.Portraits],j=>Opening(j)["PendingDialogue"]=null);
        Reject(phaseSaves[PcOpeningPhase.Portraits],j=>Opening(j)["Timer"]=96);
        Reject(phaseSaves[PcOpeningPhase.Portraits],j=>Opening(j)["Heads"]=3);
        Reject(phaseSaves[PcOpeningPhase.FirstText],j=>j["Dialogue"]!["StopBeforeOperation"]=1);
        Reject(phaseSaves[PcOpeningPhase.FirstText],j=>j["Dialogue"]!["SourceValue"]=0);
        Reject(phaseSaves[PcOpeningPhase.FirstText],j=>j["Dialogue"]!["Page"]=3);
        Reject(phaseSaves[PcOpeningPhase.SecondText],j=>j["Dialogue"]!["Operation"]=2);
        Reject(phaseSaves[PcOpeningPhase.FinalText],j=>j["Dialogue"]!["Script"]=0);
        Reject(phaseSaves[PcOpeningPhase.ExitWait],j=>Opening(j)["Timer"]=65);
        Reject(phaseSaves[PcOpeningPhase.FadeOut],j=>Opening(j)["Timer"]=data.FadeOut.Length);
        Reject(phaseSaves[PcOpeningPhase.FieldEntry],j=>Opening(j)["Timer"]=data.FieldFade.Length);
        // An immediate-parent stable save must load without re-running older content migrations.
        var parent=PcSession.New(content,skipOpening:true);var node=JsonNode.Parse(parent.Save())!.AsObject();node["Content"]=data.PreservedParentIdentity;var migrated=PcSession.Restore(content,node.ToJsonString());Check(migrated.Save()==parent.Save(),"Format46 stable field save migrates canonically");
        var renderSave=phaseSaves[PcOpeningPhase.SecondText];var snapshot=PcSession.Restore(content,renderSave);var before=snapshot.Save();var rendered=PcOpeningRenderer.Render(snapshot);Check(rendered.Length==256*239*4&&snapshot.Save()==before&&rendered.Where((_,i)=>(i&3)==3).All(v=>v==255),"Native renderer is deterministic,opaque and read-only");
        var receipt=new{Passed=true,Checks=checks,CanonicalFutures=futures,RejectedSaves=rejected,SceneSteps=frames,Pages=pages,PortraitTicks=portraitTicks,LeadTicks=leadTicks,ExitWaitTicks=waitTicks,Phases=phases.Select(p=>p.ToString()),Captures=captures,CpuExecuted=false,AudioEngineExecuted=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(Path.Combine(PcCapturePaths.Root(content,output),"opening-component-detail.json"),JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
        return [$"Independent opening: {checks} arithmetic/scene checks,{futures} canonical futures,{rejected} malformed saves,{frames} scene steps,7 pages and first-map control; no original CPU/audio engine. Full presentation/campaign acceptance remains open."];
        static JsonObject Opening(JsonObject j)=>j["Story"]!["Opening"]!.AsObject();
        void Reject(string saved,Action<JsonObject> edit)
        {var j=JsonNode.Parse(saved)!.AsObject();edit(j);try{PcSession.Restore(content,j.ToJsonString());}catch(Exception ex)when(ex is InvalidDataException or ArgumentException or InvalidOperationException){rejected++;return;}throw new InvalidOperationException("Accepted malformed opening save");}
        static string Resources(PcSession s)=>JsonSerializer.Serialize(new{s.State.Map,s.State.X,s.State.Y,s.State.Party,s.State.StoredParty,s.State.Hand,s.State.Inventory,s.State.AttackRandom,s.State.DefenseRandom,s.State.StoryFlags,s.State.Zeni,s.State.EncounterDelay,s.State.EncounterRate});
    }
}
