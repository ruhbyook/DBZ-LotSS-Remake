using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcOpeningCaptionChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var count=0;var frames=0;var futures=0;var refused=0;var captures=new List<string>();
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        var d=content.Data.Opening!.Caption!;Check(d.Height==239&&d.FirstRow==159&&d.Pages.Length==7,"Full source overscan and caption split");Check(d.Pages.Select(p=>p.SetupTicks).SequenceEqual(new[]{8,0,0,8,0,8,0}),"Original group startup waits");
        foreach(var speed in Enumerable.Range(0,5))
        foreach(var accelerateAt in speed==2?new[]{-1,0,7,16,35}:new[]{-1,7})
        {
            var g=PcSession.New(content);g.SetTextSpeed(speed);while(g.State.Story!.Opening!.Phase!=PcOpeningPhase.FirstText)g.TickStory();var reference=new PcCaptionRasterReference(rom);reference.Memory.WriteByte(0x1D0,speed);reference.Tick((int)(g.State.Story.Scene!.Frames-1),false);var pages=0;var sincePage=0;var lastPage=-1;var readyTicks=0;
            for(var t=0;t<2048&&g.OpeningActive;t++)
            {
                var n=g.State.Story!.Opening!;if(n.Phase==PcOpeningPhase.ExitZoom)break;var c=n.Caption!;if(lastPage!=c.Page){lastPage=c.Page;sincePage=0;readyTicks=0;}
                var frozen=n.Phase==PcOpeningPhase.Portraits;var clock=(int)g.State.Story.Scene!.Frames;var confirm=false;
                if(g.CanAdvanceOpening){readyTicks++;if(readyTicks==12){confirm=true;pages++;}}
                else if(!frozen&&sincePage==accelerateAt)confirm=true;
                if(confirm)g.ConfirmOpening();var before=g.Save();var copy=PcSession.Restore(content,before);Check(before==copy.Save(),"Caption canonical state");g.TickStory();copy.TickStory();Check(g.Save()==copy.Save(),"Caption exact saved future");futures++;
                reference.Tick(clock,confirm,frozen);n=g.State.Story!.Opening!;c=n.Caption!;
                if(accelerateAt==-1&&c.Page==0&&sincePage==15)File.WriteAllText(PcCapturePaths.State(content,output,"caption-speed-"+speed+"-partial"),g.Save());
                var native=new byte[256*239*4];for(var y=159;y<239;y++)for(var x=0;x<256;x++){var at=(y*256+x)*4;for(var ch=0;ch<3;ch++){var v=(n.Display.Backdrop>>(ch*5))&31;native[at+ch]=(byte)(v<<3|v>>2);}native[at+3]=255;}
                PcOpeningCaptionRenderer.Draw(g,native);var expected=reference.Render(n.Display.Backdrop);var equal=native.AsSpan(159*256*4).SequenceEqual(expected.AsSpan(159*256*4));
                if(!equal){File.WriteAllBytes(Path.Combine(output,"caption-mismatch-native.rgba"),native);File.WriteAllBytes(Path.Combine(output,"caption-mismatch-source.rgba"),expected);throw new InvalidOperationException($"Caption source raster mismatch speed{speed},accel{accelerateAt},tick{t},page{c.Page},cursor{c.Cursor},delay{c.Delay},display{c.DisplayPage}/{c.DisplayCursor},clock{clock},sourcephase{reference.Memory.ReadByte(0x71B):X2}");}
                count++;
                if(speed==2&&accelerateAt==-1&&g.CanAdvanceOpening&&readyTicks==1){var path=Path.Combine(PcCapturePaths.Root(content,output),$"native-caption-page-{c.Page}.rgba");File.WriteAllBytes(path,PcOpeningRenderer.Render(g));captures.Add(path);}
                if((t&31)==0)Reject(g,j=>j["Story"]!["Opening"]!["Caption"]!["Cursor"]=999);
                frames++;sincePage++;
            }
            Check(pages==7,"Native/source seven-page progression with normal and accelerated text");
        }
        var stable=PcSession.New(content);while(!stable.CanAdvanceOpening)stable.TickStory();var saved=stable.Save();Reject(stable,j=>j["Story"]!["Opening"]!["Caption"]=null);Reject(stable,j=>j["Story"]!["Opening"]!["Caption"]!["DisplayPage"]=7);Reject(stable,j=>j["Story"]!["Opening"]!["Caption"]!["Delay"]=-1);
        var legacy=JsonNode.Parse(stable.Save())!.AsObject();legacy["Content"]=content.Data.Opening.CompatibleParentIdentities.Last();legacy["Story"]!["Opening"]!.AsObject().Remove("Caption");
        var imported=PcSession.Restore(content,legacy.ToJsonString());Check(imported.CanAdvanceOpening&&imported.State.Story!.Opening!.Caption!.Cursor==d.Pages[0].Steps.Length,"Historical47 ready text migrates without replaying a page");Check(imported.Save()==PcSession.Restore(content,imported.Save()).Save(),"Migrated caption is canonical");
        var field=PcSession.New(content,skipOpening:true);var image=PcFieldRenderer.Render(field,256,239);Check(image.Length==256*239*4&&image.Where((_,i)=>(i&3)==3).All(v=>v==255),"Full239-row field fade and ordinary host view have complete pixels");
        var receipt=new{Passed=true,Checks=count,ComparedFrames=frames,CanonicalFutures=futures,RejectedSaves=refused,Height=239,Pages=7,Captures=captures,OriginalCpuExecuted=false,OfflineSoundEngineExecuted=false,PlayerFilesChanged=false,FullCampaignAcceptance=false};File.WriteAllText(Path.Combine(PcCapturePaths.Root(content,output),"caption-component-detail.json"),JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
        return [$"Native opening captions:{count} checks,{frames} original 2bpp/raster frame comparisons,{futures} saved futures,{refused} malformed saves;all seven pages and239 rows,all five text speeds and input acceleration. Full scene/audio/campaign acceptance remains open."];
        void Reject(PcSession game,Action<JsonObject> change)
        {var j=JsonNode.Parse(game.Save())!.AsObject();change(j);try{PcSession.Restore(content,j.ToJsonString());}catch(Exception ex)when(ex is InvalidDataException or ArgumentException or InvalidOperationException){refused++;return;}throw new InvalidOperationException("Malformed caption accepted");}
    }
}
