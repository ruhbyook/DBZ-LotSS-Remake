using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGiantPhysicalArenaChecks
{
    // Two independent initialized-field source receipts, one per direction.
    internal static object Run(PcContent content,string forwardProof,string reverseProof)
    {
        var checks=0;var rasters=0;var futures=0;var cases=0;var arenas=new HashSet<int>();var directions=new HashSet<bool>();var worldContexts=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Hash(byte[] pixels)=>Convert.ToHexString(SHA256.HashData(pixels));
        foreach(var path in new[]{forwardProof,reverseProof})
        {
            using var packet=JsonDocument.Parse(File.ReadAllText(path));var proof=packet.RootElement;
            Check(proof.GetProperty("Passed").GetBoolean()&&proof.GetProperty("InitializedOpaqueArena").GetBoolean()&&proof.GetProperty("VramUploadDescriptorsLogged").GetBoolean()&&proof.GetProperty("DeterministicRepeat").GetBoolean()&&!proof.GetProperty("OriginalCpuExecuted").GetBoolean()&&proof.GetProperty("NativeLibraryCalls").GetInt32()==0,"Qualified initialized opaque physical source receipt required");
            var rows=proof.GetProperty("Cases").EnumerateArray().ToArray();Check(rows.Length==4,"Two real arenas and two physical outcomes per direction");
            foreach(var row in rows)
            {
                var sourceMap=row.GetProperty("Map").GetInt32();var terrain=row.GetProperty("Terrain").GetInt32();var flags=row.GetProperty("Flags").GetInt32();
                var enemy=row.GetProperty("EnemyAttacks").GetBoolean();var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();
                var result=hits==0?0:1+rank;var context=PcGiantPhysicalContext.Create(hits,rank,false);var art=content.Data.BattleArtwork!;
                Check(row.GetProperty("Player").GetInt32()==0&&row.GetProperty("Enemy").GetInt32()==17&&row.GetProperty("Effect").GetInt32()==(enemy?0x6D:0x6E)&&row.GetProperty("OpaqueBackdrop").GetBoolean(),"Actual ordinary giant pair/source direction required");
                // Source05:98C8's flags1 branch selects by terrain only; map
                // identity is read only in its >=128 branch. The offline source
                // seeded Map0+flags1 explicitly; native Map0 actually has flags0.
                // Find an actual native flags1 location without editing content.
                Check(sourceMap==0&&flags==1,"Expected source terrain-only background selection context");
                var map=content.Data.Maps.Where(m=>art.MapFlags[m.Id]==flags&&m.Terrain.Contains((byte)terrain)).OrderBy(m=>m.Id).FirstOrDefault();
                Check(map is not null,"Actual native world contains the qualified flag/terrain context");var mapId=map!.Id;
                Check(art.MapFlags[mapId]==flags,"Opaque source flags match the native world map");
                var cell=Array.FindIndex(map.Terrain,t=>t==terrain);Check(cell>=0,"Actual native world contains the qualified source terrain");
                var x=(cell%(map.Width/8))*8+4;var y=(cell/(map.Width/8))*8+4;var arena=art.BackgroundIndex(mapId,map.TerrainAt(x,y));
                Check(arena==(terrain==0?0:terrain==2?4:-1),"Actual native world selects source arena0/4");arenas.Add(arena);directions.Add(enemy);
                worldContexts.Add(new{SourceMap=sourceMap,NativeMap=mapId,Terrain=terrain,Flags=flags,X=x,Y=y,Arena=arena});
                var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=mapId;game.State.X=x;game.State.Y=y;
                game.State.Party=[PcFighter.Create(content.Data,0,0,20)];game.State.Party[0].Hp=game.State.Party[0].MaxHp=60000;
                game.BeginBattle(21);var battle=game.State.Battle!;battle.Enemies[0].Id=17;battle.Enemies[0].Hp=battle.Enemies[0].MaxHp=60000;
                var idleField=PcBattleRenderer.Render(game,includeTerrain:true);
                battle.Events=[new(0,enemy,0,0,hits==0?0:100,hits==0,false,PcBattleEventKind.Damage)];
                battle.SkillVisuals=new(){{0,new(0,result,flags,false,0,17){Scene=PcGiantPhysicalContext.Scene,Context=context}}};
                game.BeginBattlePresentation();var clock=battle.Presentation!;var hashes=row.GetProperty("FrameHashes");
                Check(game.ScriptedBattleBackground is null&&clock.SkillClip is not null&&clock.Frames==hashes.GetArrayLength(),"Physical owner uses its real native world arena and exact finite interval");
                var hud=JsonSerializer.Serialize(game.BattleHud);
                for(var frame=0;frame<clock.Frames;frame++)
                {
                    clock.Frame=frame;var pixels=PcBattleRenderer.Render(game,includeTerrain:true);
                    var actualHash=Hash(pixels);var expectedHash=hashes[frame].GetString();
                    if(actualHash!=expectedHash)
                    {
                        var prefix=path+".native-failure-"+Guid.NewGuid().ToString("N");var selected=art.Skills!.Clips[clock.SkillClip!.Value];
                        File.WriteAllBytes(prefix+".rgba",pixels);File.WriteAllBytes(prefix+".transparent.rgba",PcBattleRenderer.Render(game,includeTerrain:false));
                        File.WriteAllText(prefix+".json",JsonSerializer.Serialize(new{SourceProof=path,ExpectedHash=expectedHash,ActualHash=actualHash,SourceMap=sourceMap,NativeMap=mapId,Terrain=terrain,Flags=flags,X=x,Y=y,Arena=arena,Enemy=enemy,Hits=hits,Rank=rank,Frame=frame,Presentation=clock,Motion=selected.Motion.Frames[frame],Visual=selected.Visuals.Frames[frame],Effects=selected.Effects[frame],Backdrop=art.Motion!.Backdrops[arena],NativeHud=game.BattleHud},new JsonSerializerOptions{WriteIndented=true}));
                        Check(false,$"Opaque giant raster differs: side{enemy}/terrain{terrain}/hits{hits}/frame{frame}; diagnostic {prefix}.json");
                    }
                    checks++;rasters++;
                    if(frame is 0 or 1 or 10||frame==clock.Frames/2||frame==clock.Frames-1)
                    {
                        var saved=game.Save();Check(PcBattleRenderer.Render(game,includeTerrain:true).SequenceEqual(pixels)&&game.Save()==saved,"Opaque giant render is read-only");
                        Check(JsonSerializer.Serialize(game.BattleHud)==hud,"Opaque giant render preserves current party/enemy HUD");
                        var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved&&PcBattleRenderer.Render(restored,includeTerrain:true).SequenceEqual(pixels),"Saved opaque physical pixels resume exactly");
                        game.TickBattlePresentation();restored.TickBattlePresentation();Check(game.Save()==restored.Save(),"Saved opaque physical public continuation matches");futures++;
                        if(battle.Presentation is null)break;
                    }
                }
                Check(!game.BattlePresentationActive&&PcBattleRenderer.Render(game,includeTerrain:true).SequenceEqual(idleField),"Retired physical owner restores the actual live field without retaining its backdrop");
                cases++;
            }
        }
        Check(cases==8&&arenas.SetEquals(new[]{0,4})&&directions.SetEquals(new[]{false,true}),"Both ordinary giant directions, two actual fields and miss/hit are covered");
        return new{Passed=true,Checks=checks,SourceCases=cases,RasterSamples=rasters,SavedFutures=futures,ActualWorldArenas=arenas.Order().ToArray(),ActualWorldContexts=worldContexts,Directions=2,OpaqueSourceProofs=new[]{forwardProof,reverseProof},MediaReexported=false,OriginalCpuExecuted=false,CampaignComplete=false};
    }
}
