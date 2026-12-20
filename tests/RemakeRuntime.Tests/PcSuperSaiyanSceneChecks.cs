using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

// Directed native scene checks. These typed components are not an earned route
// or a claim that media preparation already has source timing parity.
internal static class PcSuperSaiyanSceneChecks
{
    internal static object Run(PcContent content,string directory)
    {
        var fixture=File.ReadAllText(Path.Combine(directory,"ssj-probe/pending.pcsave.json"));
        var cases=new List<object>();var savedFutures=0;var refused=0;var pages=0;
        static void Tick(PcSession g){g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();}
        var configurations=(from mask in new[]{1,5,127} from speed in Enumerable.Range(0,5) select(Player:57,Mask:mask,Speed:speed)).ToList();
        configurations.Add((0,5,2));configurations.Add((58,5,2));
        foreach(var test in configurations)
        {
            var node=JsonNode.Parse(fixture)!;var battle=node["Battle"]!;
            battle["SuperSaiyanVisuals"]!["0"]!["Player"]=test.Player;
            battle["SuperSaiyanVisuals"]!["0"]!["KnockoutMask"]=test.Mask;
            battle["Hud"]!["Frames"]![0]!["Party"]![0]!["Id"]=test.Player;
            var request=battle["NativeSkills"]!["0"]!;request["CaptionSpeed"]=test.Speed;
            request["Header"]!["KnockoutMask"]=test.Mask;
            foreach(var rows in new[]{request["Party"]!,request["Header"]!["Party"]!})
            {rows[0]!["Record"]!["CardId"]=test.Player;rows[0]!["Record"]!["QueuedCardId"]=test.Player;}
            var g=PcSession.LoadSave(content,node.ToJsonString());g.SetTextSpeed(test.Speed);g.BeginBattlePresentation();
            var header=0;while(g.State.Battle!.Presentation?.NativeHeader is not null){Tick(g);if(++header>500)throw new Exception("Transformation header stuck.");}
            if(!g.NativeSuperSaiyanSceneActive)throw new Exception("Native transformation did not acquire the fresh scene.");
            var frames=0;var gates=new List<int>();var gateHeld=false;var heldTicks=0;var drawingChecks=0;
            while(g.NativeSuperSaiyanSceneActive)
            {
                if(++frames>4000)throw new Exception("Transformation scene stuck.");
                var gate=g.SuperSaiyanSceneGate;
                if(gate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})
                {
                    if(!gateHeld){gateHeld=true;heldTicks=0;}
                    if(heldTicks++<3)
                    {
                        if(gate.Kind==EffectCaptionGateKind.Page)
                        {
                            var before=g.Save();try{g.ConfirmSuperSaiyanCaption(cancel:true);throw new Exception("B accepted a continued page.");}catch(InvalidOperationException){}
                            if(g.Save()!=before)throw new Exception("Refused B altered the page.");pages++;
                        }
                    }
                    else {gates.Add(gate.VisualId);g.ConfirmSuperSaiyanCaption(cancel:gate.Kind==EffectCaptionGateKind.Confirmation&&gates.Count%2==0);gateHeld=false;}
                }
                // Confirm held during typing accelerates actual glyph painting.
                else if(test.Speed==0)g.SetSuperSaiyanSceneInput(true,false);
                if(frames%97==0||gateHeld&&heldTicks==1)
                {
                    var saved=g.Save();var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                    if(saved!=g.Save())throw new Exception("Scene rendering altered saved state.");
                    var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved||!picture.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))))throw new Exception("Saved scene drawing differs.");
                    Tick(copy);Tick(g);if(copy.Save()!=g.Save())throw new Exception("Saved scene future differs.");savedFutures++;drawingChecks++;
                }
                else Tick(g);
            }
            if(!gates.Contains(285)||gates[^1]!=289||g.State.Battle!.EventCursor!=1||g.State.Battle.NativeGraphicsResidency is null||g.State.Battle.NativeGraphicsResidencyUnavailable is not null)throw new Exception("Transformation lost its script or following residency.");
            var exit=g.Save();if(PcSession.Restore(content,exit).Save()!=exit)throw new Exception("Scene exit save differs.");
            Console.WriteLine($"Scene player{test.Player}/mask{test.Mask}/speed{test.Speed}: {frames} ticks, {gates.Count} acknowledgements.");
            cases.Add(new{test.Player,test.Mask,test.Speed,Frames=frames,Header=header,Messages=gates,DrawingAndFutureChecks=drawingChecks});
        }
        // Malformed checks use a real fresh owned entry, rather than relaxed DTOs.
        var fresh=PcSession.LoadSave(content,fixture);fresh.BeginBattlePresentation();while(fresh.State.Battle!.Presentation?.NativeHeader is not null)Tick(fresh);
        var entry=fresh.Save();
        foreach(var variant in new[]{"version","confirm","cancel","orphan","count","complete-owner"})
        {
            var n=JsonNode.Parse(entry)!;var p=n["Battle"]!["Presentation"]!;var scene=p["SuperSaiyanScene"]!;
            switch(variant){case "version":scene["Version"]=2;break;case "confirm":scene["Confirm"]=1;break;case "cancel":scene["Cancel"]=255;break;case "orphan":p["SuperSaiyanTrack"]=null;break;case "count":p["ConfirmedGates"]=-1;break;case "complete-owner":p["CompletionClockResetApplied"]=true;break;}
            try{PcSession.Restore(content,n.ToJsonString());throw new Exception("Malformed native scene accepted: "+variant);}catch(InvalidDataException){refused++;}
        }
        return new{Passed=true,Cases=cases,SavedFutures=savedFutures,MalformedRefusals=refused,PageCancelRefusals=pages,AssistedTypedComponents=true,SourceVisualTimingQualified=false,CampaignComplete=false};
    }
}
