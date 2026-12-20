using System.Buffers.Binary;
using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private const int TrainerTool=11;

    private void EditTraining(int? x=null,int? y=null)
    {
        var existing=x==null ? CurrentEvent : null;
        if(existing?.Training==null && x==null)
        {
            mode.SelectedIndex=TrainerTool;
            Hint();
            return;
        }
        var data=content.CampaignData;
        var venues=PcOptionalTrainingRules.Venues.Select(d=>data.Rooms.Single(r=>r.Door==d)).Where(r=>r.Npcs.Any(n=>n.Id is 15 or 26 or 30)).ToArray();
        var venue=Pick(260,venues.Select(r=>$"Map {r.ExteriorMap}    /    Dojo {r.Door}").ToArray());
        var uses=Number(1,15,existing?.Training?.Sessions ?? 10);
        var name=Box(220,existing?.Id ?? NextId());
        name.ReadOnly=existing!=null;
        var enemies=Note("");enemies.AutoSize=false;enemies.Height=64;
        void Describe()
        {
            int door=venues[venue.SelectedIndex].Door;
            enemies.Text=string.Join(", ",Enumerable.Range(0,8).Select(i=>PcOptionalTrainingRules.Encounter(door,i))
                .Distinct().SelectMany(id=>data.Encounters.Single(c=>c.Id==id).Slots.OfType<int>()).Distinct().Select(i=>data.Actor(i).Name));
        }
        venue.SelectedIndex=Math.Max(0,Array.FindIndex(venues,r=>r.Door==existing?.Training?.Venue));
        venue.SelectedIndexChanged+=(_,_)=>Describe();
        Describe();
        using var form=Prompt("Training location",("Trainer ID",name),("Bounty course",venue),("Opponents",enemies),
            ("Sessions",uses),("Courses",Note("Bounty battles and KI training.")),("Rules",Note("Original fees and rewards apply.")));
        (PcModStory Project,string Id) ReadCourse()
        {
            var room=venues[venue.SelectedIndex];
            var sprite=room.Npcs.FirstOrDefault(n=>n.Image!=null)?.Image ?? data.Rooms.Single(r=>r.Door==7).Npcs.First(n=>n.Image!=null).Image!;
            var trainer=(existing ?? new PcModFieldEvent(name.Text.Trim(),Field?.Id ?? data.InitialSpawn.Map,x!.Value,y!.Value,sprite,[])
            {Location=Field==null ? Area.Id : null,Door=Door,Repeat=true}) with {Training=new(room.Door,(int)uses.Value)};
            var next=story with {Field=existing==null ? [..story.Field,trainer] : story.Field.Select(e=>e.Id==trainer.Id ? trainer : e).ToArray()};
            return (next,trainer.Id);
        }
        BeforeApply(form,name,()=>library.SaveStory(root,file,ReadCourse().Project,validateOnly:true));
        if(ShowChapter(form)!=DialogResult.OK)return;
        var course=ReadCourse();
        Commit(course.Project);
        mode.SelectedIndex=0;
        Navigate("@"+course.Id);
        Status.Text="Use Edit event to change the sprite. Double-click the trainer to edit the course.";
    }

    private void EditSound()
    {
        var targets=PcModSound.Targets(content.CampaignData,story).Distinct().ToList();
        var rows=story.Audio ?? [];
        foreach(var old in rows) if(!targets.Contains(old.Target))targets.Add(old.Target);
        var search=Box(270);
        var target=Pick(280,targets.ToArray());
        target.DropDownWidth=450;
        var tracks=PcAudioCues.RequiredMusic.Append("Silence").ToArray();
        var tracksShown=tracks.Select(t=>t switch
        {
            "music-0-03"=>"Outdoor   /   "+t, "music-0-04"=>"Interior   /   "+t,
            "music-0-07"=>"Outdoor (late)   /   "+t, "music-0-0A"=>"Interior (late)   /   "+t,
            "music-2-01"=>"Battle   /   "+t, "music-2-02"=>"Victory   /   "+t,
            "music-2-06"=>"Final battle   /   "+t,"music-2-07"=>"Training battle   /   "+t,_=>t
        });
        string[] labels=["Menu","Menu in battle","Light hit","Heavy hit","Healing tank","Arrival","Transformation","Final battle intro"];
        var samples=(story.Samples ?? []).ToList();
        var pending=new Dictionary<string,PcAudioImport>();
        var track=Options(tracksShown,null,"Use game music");
        var effect=Options(labels,null,"No extra sound");
        var songs=tracks.ToList();
        var effects=PcModSound.Effects.ToList();
        using var player=new System.Media.SoundPlayer();
        void Stop()
        {
            if(player.Stream==null)return;
            player.Stop();
            var stream=player.Stream;
            player.Stream=null;
            stream.Dispose();
        }
        void AddOption(PcModSample sample)
        {
            var picker=sample.Music ? track : effect;
            var ids=sample.Music ? songs : effects;
            ids.Add(sample.Id);
            var label="My audio   /   "+sample.Name;
            picker.Items.Add(picker.Items.Contains(label) ? label+"   "+sample.Hash[..6] : label);
        }
        foreach(var sample in samples)AddOption(sample);
        FlowLayoutPanel Tools(bool music,StudioPicker picker,List<string> ids)
        {
            var import=Tool(music ? "Import music" : "Import sound",()=>{
                using var dialog=new OpenFileDialog { Filter="Audio files|*.wav;*.mp3;*.ogg", RestoreDirectory=true };
                if(dialog.ShowDialog(picker.FindForm())!=DialogResult.OK)return;
                Stop();
                var clip=PcAudioImport.Decode(dialog.FileName,music);
                if(!ids.Contains(clip.Sample.Id))
                {
                    samples.Add(clip.Sample);
                    pending.Add(clip.Sample.Id,clip);
                    AddOption(clip.Sample);
                }
                picker.SelectedIndex=ids.IndexOf(clip.Sample.Id)+1;
            },Blue);
            var preview=Tool("Preview",()=>{
                Stop();
                var id=ids[picker.SelectedIndex-1];
                var sample=samples.First(s=>s.Id==id);
                var bytes=pending.TryGetValue(id,out var clip) ? clip.WaveBytes :
                    File.ReadAllBytes(PcModFiles.FileIn(root,sample.File));
                player.Stream=new MemoryStream(bytes,false);
                player.Play();
            });
            preview.Enabled=false;
            picker.SelectedIndexChanged+=(_,_)=>{
                Stop();
                preview.Enabled=picker.SelectedIndex>0 && samples.Any(s=>s.Id==ids[picker.SelectedIndex-1]);
            };
            var bar=new FlowLayoutPanel {Height=36,WrapContents=false};
            bar.Controls.AddRange([import,preview,Tool("Stop",Stop)]);
            return bar;
        }
        var musicTools=Tools(true,track,songs);
        var effectTools=Tools(false,effect,effects);
        var assigned=Options(rows.Select(a=>a.Target),null,"Jump to an assignment");
        assigned.SelectedIndexChanged+=(_,_)=>{if(assigned.SelectedIndex>0){search.Clear();target.SelectedItem=assigned.Text;}};
        void LoadCue()
        {
            var entry=rows.FirstOrDefault(r=>r.Target==target.Text);
            track.SelectedIndex=entry?.Music is {} song ? songs.IndexOf(song)+1 : 0;
            effect.SelectedIndex=entry?.Effect is {} sound ? effects.IndexOf(sound)+1 : 0;
        }
        target.SelectedIndexChanged+=(_,_)=>LoadCue();
        target.SelectedIndex=Math.Max(0,targets.IndexOf("Map / "+maps.Text));
        LoadCue();
        search.PlaceholderText="Filter maps, battles or films";
        search.TextChanged+=(_,_)=>{
            target.Items.Clear();
            target.Items.AddRange(targets.Where(t=>t.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray());
            if(target.Items.Count>0)target.SelectedIndex=0;
        };
        using var form=Prompt("Music and sound",("Assigned",assigned),("Find",search),("Play during",target),("Music",track),
            ("Loops",musicTools),("On entry",effect),("Plays once",effectTools),
            ("Import",Note("WAV, MP3 or OGG. Preview imported clips.")),
            ("Priority",Note("Event battle, encounter, then map battle.")),
            ("Reset",Note("Choose both defaults to clear a row.")));
        BeforeApply(form, target, () =>
        {
            if(target.SelectedIndex<0)throw new InvalidDataException("Choose a map, battle or film.");
        });
        using var pointer = Guide is { Guiding: true, Step: PcStudioTutorial.Lesson.Music }
            ? new StudioPointer(form, () =>
            {
                if (target.Text != "Map / first-map") return new(target, "Select Map / first-map");
                if (track.SelectedIndex <= 0) return new(track, "Choose the island music");
                if (effect.SelectedIndex <= 0) return new(effect, "Add an arrival sound");
                return new((Button)form.AcceptButton!, "Confirm the island sound");
            }) : null;
        try { if(ShowChapter(form)!=DialogResult.OK)return; }
        finally { Stop(); }
        var audio=rows.Where(r=>r.Target!=target.Text).ToList();
        if(track.SelectedIndex>0 || effect.SelectedIndex>0)
            audio.Add(new(target.Text,track.SelectedIndex<=0 ? null : songs[track.SelectedIndex-1],
                effect.SelectedIndex<=0 ? null : effects[effect.SelectedIndex-1]));
        SaveAudio(audio,samples,pending);
        Status.Text="Updated audio for "+target.Text+". Use Test here to listen.";
    }

    private void SaveAudio(List<PcModSound> audio,List<PcModSample> samples,Dictionary<string,PcAudioImport> pending)
    {
        // Keep only referenced clips in the exported project. Never overwrite
        // or delete files that another history entry may still need for undo.
        var used=audio.SelectMany(a=>new[]{a.Music,a.Effect}).ToHashSet();
        used.UnionWith(story.Films.SelectMany(f=>f.Shots).Select(c=>c.Stage?.Effect));
        var keep=samples.Where(s=>used.Contains(s.Id)).ToArray();
        long bytes=keep.Sum(s=>pending.TryGetValue(s.Id,out var clip) ? clip.WaveBytes.LongLength :
            new FileInfo(PcModFiles.FileIn(root,s.File)).Length);
        if(bytes>PcModSample.Budget)throw new InvalidDataException("Imported sounds exceed 120 MB. Shorten or remove a track.");
        foreach(var s in keep)
            if(pending.TryGetValue(s.Id,out var clip))clip.Store(root);
        Commit(story with {Audio=audio.Count>0 ? [..audio] : null,Samples=keep.Length>0 ? keep : null});
    }


    private static byte[] ImportTiles(string path)
    {
        Span<byte> header=stackalloc byte[24];
        using(var file=File.OpenRead(path))file.ReadExactly(header);
        int width=BinaryPrimitives.ReadInt32BigEndian(header[16..]);
        int height=BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        if(width is <16 or >4096 || height is <16 or >4096 || width%16!=0 || height%16!=0 || width*height>1024*256)
            throw new InvalidDataException("Use a PNG with up to 1024 whole 16 x 16 tiles.");
        var pixels=PcModTools.ReadPng(path,width,height);
        var cells=new byte[pixels.Length];
        for(int y=0;y<height;y++)
        for(int x=0;x<width;x+=16)
        {
            int tile=y/16*(width/16)+x/16;
            Buffer.BlockCopy(pixels,(y*width+x)*4,cells,tile*1024+y%16*64,64);
        }
        return cells;
    }

    private void EditTiles()
    {
        var available=story.Maps;
        if(available.Length==0) throw new InvalidDataException("Add a project map before importing a tileset.");
        var map=Pick(260,available.Select(m=>m.Id).ToArray());
        map.SelectedIndex=Field==null ? index : 0;
        var copy=Options(available.Where(m=>m.Tileset!=null).Select(m=>m.Id),null,"Use tiles from another map");
        var preview=new StudioCanvas{Height=154};
        var info=Note("");
        byte[]? cells=null;
        void UpdateCells(byte[]? value)
        {
            cells=value;
            info.Text=cells==null ? "Campaign palette" : $"{cells.Length/1024} tiles   /   16 x 16 pixels";
            preview.Invalidate();
        }
        preview.Paint+=(_,e)=>{
            e.Graphics.Clear(Ink);
            if(cells==null)return;
            int side=Math.Clamp((int)Math.Sqrt(S(288)*S(150)/(cells.Length/1024)),S(6),S(64));
            int cols=S(288)/side;
            for(int i=0;i<cells.Length/1024 && i/cols*side<S(154);i++)
            {
                using var tile=BitmapOf(cells.AsSpan(i*1024,1024).ToArray(),16,16);
                Pixels(e.Graphics);
                e.Graphics.DrawImage(tile,new Rectangle(i%cols*side,i/cols*side,side,side));
            }
        };
        map.SelectedIndexChanged+=(_,_)=>{copy.SelectedIndex=0;UpdateCells(available[map.SelectedIndex].Tileset);};
        copy.SelectedIndexChanged+=(_,_)=>{if(copy.SelectedIndex>0)UpdateCells(available.Single(m=>m.Id==copy.Text).Tileset);};
        var import=Tool("Import PNG",()=>{
            using var png=new OpenFileDialog{Title="Import a 16 x 16 tile grid",Filter="PNG image|*.png"};
            if(png.ShowDialog(preview.FindForm())==DialogResult.OK){copy.SelectedIndex=0;UpdateCells(ImportTiles(png.FileName));}
        },Blue);
        var controls=Bar(import,Tool("Campaign palette",()=>{copy.SelectedIndex=0;UpdateCells(null);}));
        controls.Dock=DockStyle.None;controls.AutoSize=false;controls.Height=40;
        var keep=Toggle("Keep matching tile numbers",true);
        UpdateCells(available[map.SelectedIndex].Tileset);
        using var form=Prompt("Project tileset",("Project map",map),("Copy palette",copy),("Source",controls),("Preview",preview),
            ("Grid",info),("Layout",keep),("Missing tiles",Note("Use tile 0. Walls and events stay put.")));
        if(ShowChapter(form)!=DialogResult.OK)return;
        var prior=available[map.SelectedIndex];
        int count=cells?.Length/1024 ?? content.CampaignData.Map(prior.Source).Width/16*(content.CampaignData.Map(prior.Source).Height/16);
        var next=prior with {Tileset=cells,Tiles=prior.Tiles.Select(t=>keep.Checked && t<count ? t : 0).ToArray()};
        Commit(story with {Maps=available.Select(m=>m.Id==prior.Id ? next : m).ToArray()});
        RefreshMaps(next.Id);
        mode.SelectedIndex=1;
        Status.Text="Choose a tile on the right, then paint. Use Block and Walkable for collision.";
    }
}
