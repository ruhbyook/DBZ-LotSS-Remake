using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcLateGokuTurboChecks
{
    internal static object Run(PcContent content,PcContent parent,byte[] rom,string seed,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve turbo check evidence.");Directory.CreateDirectory(output);
        var checks=0;var sourceCases=0;var fieldCases=0;var controls=0;var futures=0;var guards=0;var inputs=0;
        var missing=new HashSet<string>();var pictures=new List<object>();var data=content.Data;var flight=data.WorldFlight!;
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string Normal(string text)=>text.Replace(content.Identity,parent.Identity,StringComparison.Ordinal);
        var original=PcSession.Restore(content,File.ReadAllText(seed));var canonical=original.Save();
        Check(flight.Contexts.Contains(new(0,22)),"Late Goku flight context missing.");
        var validate=typeof(PcWorldFlightData).GetMethod("Validate",BindingFlags.NonPublic|BindingFlags.Static)!;
        for(var facing=0;facing<4;facing++)foreach(var stopped in new[]{false,true})
        {
            var id=PcWorldFlightData.Streak(0,22,facing,stopped);var image=data.FieldFlightArtwork!.Images[id];
            Check(image.Pixels.Where((_,i)=>i%4==3).Any(a=>a!=0),"Empty streak: "+id);
            data.FieldFlightArtwork.Images.Remove(id);
            try{validate.Invoke(null,[data]);throw new Exception("Missing streak accepted: "+id);}
            catch(TargetInvocationException ex) when(ex.InnerException is InvalidDataException){guards++;}
            finally{data.FieldFlightArtwork.Images.Add(id,image);}
        }
        for(var facing=0;facing<4;facing++)foreach(var stopped in new[]{false,true})foreach(var turbo in new[]{false,true})for(var clock=0;clock<16;clock++)
        {
            var state=JsonSerializer.Deserialize<PcSave>(canonical)!;state.Flying=true;state.Facing=facing;state.Ticks=clock;
            state.LastMovedTick=stopped?-1:clock;state.FastFlightTick=turbo?clock:null;state.FlightMotion=new(){Direction=facing,Stopped=stopped,Turbo=turbo};
            var component=JsonSerializer.Deserialize<PcSave>(JsonSerializer.Serialize(state))!;component.X=128;component.Y=112;
            foreach(var family in new[]{0,1,2})
            {
                var expected=PcWorldFlightReference.Sprites(rom,24,family,22,128,112,facing,clock,stopped,turbo);
                var actual=Compose(flight.Sprites(data,component,family,22));
                Check(actual.Pixels.SequenceEqual(expected.Pixels),"Source player/streak/shadow picture differs for family "+family);Check(actual.Priority.SequenceEqual(expected.Priority),"Source player/streak/shadow priority differs.");sourceCases++;
            }
            var game=PcSession.Restore(content,JsonSerializer.Serialize(state));var old=PcSession.Restore(parent,Normal(JsonSerializer.Serialize(state)));
            var before=game.Save();var field=PcFieldRenderer.Render(game,height:239);Check(game.Save()==before&&Normal(before)==old.Save(),"Drawing changed state or legacy restoration.");fieldCases++;
            if(!turbo||(clock&1)==0){Check(PcFieldRenderer.Render(old,height:239).SequenceEqual(field),"Existing non-streak field changed.");controls++;}
            else
            {
                try{_=PcFieldRenderer.Render(old,height:239);throw new Exception("Old turbo failure did not reproduce.");}
                catch(InvalidDataException ex) when(ex.Message=="Missing PC image: "+PcWorldFlightData.Streak(0,22,facing,stopped)){missing.Add(PcWorldFlightData.Streak(0,22,facing,stopped));}
            }
            var sample=turbo&&(clock is 1 or 9)||!turbo&&clock==0;
            if(sample)
            {
                var label=$"field-{facing}-{(stopped?1:0)}-{(turbo?1:0)}-{clock}";var copy=PcSession.Restore(content,before);
                Check(PcFieldRenderer.Render(copy,height:239).SequenceEqual(field)&&copy.Save()==before,"Saved turbo picture differs.");
                File.WriteAllText(Path.Combine(output,label+".pcsave.json"),before);File.WriteAllBytes(Path.Combine(output,label+".rgba"),field);pictures.Add(new{Label=label,Sha256=Hash(field)});
                game.MoveFromFieldInput(0);copy.MoveFromFieldInput(0);old.MoveFromFieldInput(0);
                Check(game.Save()==copy.Save()&&Normal(game.Save())==old.Save(),"Saved flight future changed.");futures++;
            }
        }
        Check(missing.Count==8&&missing.Contains("field/player/0/22/flight-streak/0/1"),"Screenshot failure or direction coverage missing.");
        var moving=JsonSerializer.Deserialize<PcSave>(canonical)!;moving.Flying=true;moving.X=1968;moving.Y=864;moving.FlightMotion=new(){Direction=0,Stopped=true,Turbo=false};
        var native=PcSession.Restore(content,JsonSerializer.Serialize(moving));var prior=PcSession.Restore(parent,Normal(JsonSerializer.Serialize(moving)));
        foreach(var direction in new byte[]{8,1,4,2})for(var tick=0;tick<8;tick++)
        {
            var keys=tick is 0 or 1?direction:(byte)0;var fast=tick==0;var stop=tick==4;var slow=tick==6;
            native.MoveFromFieldInput(keys,fast,stop,slow);prior.MoveFromFieldInput(keys,fast,stop,slow);
            Check(Normal(native.Save())==prior.Save(),"Turbo/stop/coast/slow gameplay changed.");
            var saved=native.Save();var restored=PcSession.Restore(content,saved);Check(PcFieldRenderer.Render(native,height:239).SequenceEqual(PcFieldRenderer.Render(restored,height:239))&&native.Save()==saved,"Input-driven saved field differs.");inputs++;
        }
        File.WriteAllText(Path.Combine(output,"public-input-exit.pcsave.json"),native.Save());
        var result=new{Passed=true,Checks=checks,SourceFlightCases=sourceCases,CompleteFieldCases=fieldCases,UnchangedControlFields=controls,ReproducedMissingImages=missing.Order().ToArray(),MalformedGuards=guards,SavedFutures=futures,PublicFlightInputTicks=inputs,Pictures=pictures,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true,NoRuntimeRomRequired=true,OriginalCpuExecuted=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;

        (byte[] Pixels,byte[] Priority) Compose(PcWorldFlightSprite[] sprites)
        {
            var pixels=new byte[256*224*4];var priority=new byte[256*224];
            foreach(var sprite in sprites.AsEnumerable().Reverse())
            {
                var extra=data.LateGoku!.FieldArtwork!.Images.GetValueOrDefault(sprite.Image)??data.FieldFlightArtwork!.Images.GetValueOrDefault(sprite.Image);
                var image=extra?.Image??content.Image(sprite.Image);var rgba=extra?.Pixels??content.Pixels(sprite.Image);
                var left=sprite.X+(sprite.Flip?image.OriginX-image.Width:-image.OriginX);var top=sprite.Y-image.OriginY;
                for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++)
                {
                    var dx=left+x;var dy=top+y;if((uint)dx>=256||(uint)dy>=224)continue;
                    var at=y*image.Width+(sprite.Flip?image.Width-1-x:x);if(rgba[at*4+3]==0)continue;
                    rgba.AsSpan(at*4,4).CopyTo(pixels.AsSpan((dy*256+dx)*4,4));priority[dy*256+dx]=image.Priority?[at]??9;
                }
            }
            return(pixels,priority);
        }
    }
}
