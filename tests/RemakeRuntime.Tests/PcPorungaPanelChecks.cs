using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// Directed native-movie layout checks; the old fixture's formation-ball
// coordinate is normalized only in this assisted test setup.
internal static class PcPorungaPanelChecks
{
    internal static object Run(PcContent content,string input,string output,bool pausedPagesOnly=false)
    {
Directory.CreateDirectory(output);var source=File.ReadAllText(input);
var checks=0;var pictures=0;var changed=0;long protectedPixels=0;var futures=0;var rows=new List<object>();
void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
PcSession Fixture(int variant,int reward)
{
 var legacy=JsonSerializer.Deserialize<PcSave>(source)!;var point=content.Data.Summoning.Coordinates[^1];
 var old=legacy.Story!.Dende!.Nail.Prelude!;old.Actors[^1]=old.Actors[^1] with{X=point.X,Y=point.Y};
 var g=PcSession.Restore(content,JsonSerializer.Serialize(legacy));g.State.TestAssisted=true;var n=g.State.Story!.Dende!;
 foreach(var flag in new[]{"quest:0","quest:7"}){g.State.StoryFlags.Remove(flag);n.OriginalFlags.Remove(flag);}
 if((variant&1)!=0){g.State.StoryFlags.Add("quest:0");n.OriginalFlags.Add("quest:0");}
 if((variant&2)!=0){g.State.StoryFlags.Add("quest:7");n.OriginalFlags.Add("quest:7");}
 n.Variant=variant;n.RewardItem=reward==20?20:null;n.Frame=reward==20?699:0;n.CardGranted=false;
 return PcSession.Restore(content,g.Save());
}
byte[] Raw(PcSession g,int frame)
{
 var clip=g.Data.Dende.Clip(g.State);var key=clip.Frames[frame];if(clip.Pauses.Any(p=>p.Frame==frame)&&g.Data.Dende.SettledPages!.TryGetValue(key,out var full))return full.ToArray();
 var p=new byte[256*239*4];content.Pixels(key).CopyTo(p,0);g.Data.Dende.MovieFooters![clip.FooterFrames![frame]].CopyTo(p,256*224*4);return p;
}
foreach(var variant in new[]{0,1,2,3})foreach(var reward in (variant&1)==0?new[]{15}:new[]{15,20})
{
 var game=Fixture(variant,reward);var n=game.State.Story!.Dende!;var clip=game.Data.Dende.Clip(game.State);var start=reward==20?699:0;
 var oldPlan=clip.Pauses.Select(p=>p.Frame).ToArray();
 foreach(var frame in pausedPagesOnly?clip.Pauses.Where(p=>p.Frame>=start).Select(p=>p.Frame):Enumerable.Range(start,clip.Frames.Length-start))
 {
  n.Frame=frame;n.CardGranted=clip.GiftFrame>=0&&frame>=clip.GiftFrame;
  var raw=Raw(game,frame);var actual=PcDendeRenderer.Render(game);pictures++;
  var different=0;var outside=0;var vegetaCaption=(variant&2)!=0&&frame>clip.Pauses[^7].Frame;
  for(var y=0;y<239;y++)for(var x=0;x<256;x++)
  {
   var p=(y*256+x)*4;var same=raw.AsSpan(p,4).SequenceEqual(actual.AsSpan(p,4));
   if(!(x>=136&&y>=27&&y<=207)&&!(vegetaCaption&&x>=16&&y>=175)){if(!same)outside++;protectedPixels++;}
   if(!same)different++;
  }
  if(vegetaCaption)
      foreach(var y in Enumerable.Range(183,8).Concat(Enumerable.Range(199,8)))
          Check(actual.AsSpan((y*256+208)*4,128).SequenceEqual(raw.AsSpan((y*256+208)*4,128)),"Vegeta portrait appearance/fade changed before or between text rows.");
  Check(outside==0,$"Protected scene pixels changed:{variant}/{reward}/{frame}");if(different>0)changed++;
  if(variant==2&&reward==15&&frame is 1063 or 1069 or 1071 or 1073 or 1114 or 1150 or 1274 or 1275)
      File.WriteAllBytes(Path.Combine(output,$"partial-v2-f{frame}.rgba"),actual);
  if(clip.Pauses.Any(p=>p.Frame==frame))
  {
   if(frame==699&&reward==20)
    for(var y=143;y<151;y++)Check(actual.AsSpan((y*256+152)*4,32).SequenceEqual(raw.AsSpan((y*256+152)*4,32)),"Moon reward cursor changed.");
   if(vegetaCaption)
   {
       var portrait=content.Data.DialogueArtwork!.Portraits.Single(p=>p.Id==15);
       for(var y=0;y<32;y++)Check(actual.AsSpan(((y+183)*256+208)*4,128).SequenceEqual(portrait.Pixels.AsSpan(y*128,128)),"Vegeta portrait obscured by movie lettering.");
   }
   var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Saved page state changed on restore.");
   Check(PcDendeRenderer.Render(copy).SequenceEqual(actual),"Saved complete page image changed.");
   var label=$"v{variant}-r{reward}-f{frame}";
   var expected=label switch
   {
       "v0-r15-f536"=>"AD90A51B1DB20F08CC34BF8CB9FF6B235AA6736659EC59803C54361435C92AE7",
       "v0-r15-f616"=>"11E80CE727E41D407A6F2360D735318F887CBCC4E57EFFEDD89A0D458FEC0938",
       "v1-r15-f815"=>"7B7E10DA3E8EED9D0CBEE8A5B77AF91B34B5859785D80C04886E77EFF8F64585",
       "v1-r20-f699"=>"3C084999E0743F77B398869E21B4E725EE53853BA79ACDFF84E853E791BA0FEF",
       _=>null
   };
   if(expected is not null)
   {
       using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
       for(var y=27;y<=207;y++)hash.AppendData(actual.AsSpan((y*256+136)*4,96*4));
       Check(Convert.ToHexString(hash.GetHashAndReset())==expected,"Approved wrapped words, arrow, border or reward cursor changed.");
   }
   var vegetaExpected=label switch
   {
       "v2-r15-f1109"=>"1B8C64B8D166AADDD1BB21B43ABBFB142FE020C8CD67E8E6ED4147089203D167",
       "v2-r15-f1142"=>"CFD9FB3D2F95C85997C847EEAC3D61D77ACFAAC29F22389666156E4037156DA7",
       "v2-r15-f1159"=>"CDF0D16EA92FBA0FB0175288B6BBA5A9748CD4B72B9AD11FD943D47E83109A3E",
       "v2-r15-f1198"=>"5A8757C75D342CBAF68A75C474BAB51D291D7F4516EE7946E536300D941C1291",
       "v2-r15-f1237"=>"941D116F014FAA8E90BD432E82B1DDE00A395CD5D80D620450A37A0B05E6C7E6",
       "v2-r15-f1264"=>"F343F28605B8C5DA40BB17FA2B88C24BDA6B7EFB4EFCFA2729423D77764FD51D",
       _=>null
   };
   if(vegetaExpected is not null)
   {
       using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
       for(var y=175;y<239;y++)hash.AppendData(actual.AsSpan((y*256+16)*4,224*4));
       Check(Convert.ToHexString(hash.GetHashAndReset())==vegetaExpected,"Reviewed Vegeta words, continue arrow, border or portrait changed.");
   }
File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);
   Check(game.Save()==saved,"Rendering changed live page state.");
   if(frame==536||frame==616||frame==698||frame==699||vegetaCaption)
   {
    var peer=PcSession.Restore(content,saved);copy.ContinueNamekStoryPage();peer.ContinueNamekStoryPage();
    Check(copy.Save()==peer.Save(),"Saved page confirmation differs.");
    for(var t=0;t<12&&copy.StoryNeedsTicks&&peer.StoryNeedsTicks;t++){copy.TickStory();peer.TickStory();Check(copy.Save()==peer.Save(),"Saved following-page future differs.");futures++;}
   }
   rows.Add(new{Variant=variant,Reward=reward,Frame=frame,DifferentPixels=different,ProtectedPixelsChanged=outside});
  }
 }
 Check(changed>0,"Porunga overflow was not corrected.");
 Check(clip.Pauses.Select(p=>p.Frame).SequenceEqual(oldPlan),"Page clock changed.");
 Console.WriteLine($"Checked Porunga variant{variant}/reward{reward}.");
}
var report=new{Passed=true,PausedPagesOnly=pausedPagesOnly,Checks=checks,FullPictures=pictures,ChangedPictures=changed,ProtectedPixelComparisons=protectedPixels,SavedFutureTicks=futures,Pauses=rows,AssistedFixtures=true,NoActualPlayerWrites=true};
File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
