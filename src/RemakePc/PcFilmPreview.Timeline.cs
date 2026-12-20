using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcFilmPreview
{
    private readonly string? animationFile;
    private void Timeline()=>EditTimeline(null);
    internal void EditTimeline(Action<Form>? capture)
    {
        if(films.SelectedIndex<0 || cuts.SelectedIndex<0)throw new InvalidOperationException("Choose a shot first.");
        timer.Stop();
        int n=cuts.SelectedIndex;
        var cut=Film.Shots[n];
        var tracks=cut.Actors.ToList();
        int tick=Math.Clamp(slider.Value-Film.Shots.Take(n).Sum(x=>x.Frames),0,cut.Frames-1);
        using var form=new StudioForm{Text="Shot timeline    /    "+Film.Id,ClientSize=new(860,610),MinimumSize=new(740,575),
            BackColor=Ink,ForeColor=TextColor,Font=Body,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var viewport=new StudioCanvas{Dock=DockStyle.Fill,AutoScroll=true};
        var scene=new StudioCanvas{Dock=DockStyle.Top,Height=260};
        var line=new StudioCanvas{Dock=DockStyle.Top,Height=40};
        var hint=Note("Drag a bar to move it. Drag the right edge to resize. Click anywhere to scrub.");
        using var clock=new System.Windows.Forms.Timer{Interval=16};
        int axis=S(190),row=S(30);
        int Scale()=>Math.Max(1,viewport.ClientSize.Width-axis-S(15));
        int X(int frame)=>axis+(int)((long)Scale()*frame/cut.Frames);
        int Frame(int x)=>Math.Clamp((int)Math.Round((x-axis)*(double)cut.Frames/Scale()),0,cut.Frames-1);
        PcModCut Current()=>cut with {Actors=tracks.ToArray()};
        int selected=-1,drag=-1,offset=0;
        bool resize=false;
        void Draw()
        {
            viewport.AutoScrollMinSize=new(0,row*(tracks.Count+2));
            viewport.Invalidate();scene.Invalidate();line.Invalidate();
        }
        scene.Paint+=(_,e)=>{
            var raw=session.PreviewCut(book,Film,n,Current(),tick);
            using var bmp=BitmapOf(raw,256,239);
            Pixels(e.Graphics);
            e.Graphics.DrawImage(bmp,new Rectangle((scene.Width-S(256))/2,S(10),S(256),S(239)));
            TextRenderer.DrawText(e.Graphics,$"Frame {tick+1} / {cut.Frames}",Body,new Point(S(16),S(18)),TextColor);
            TextRenderer.DrawText(e.Graphics,$"{tracks.Count} tracks",Body,new Point(S(16),S(46)),Muted);
        };
        line.Paint+=(_,e)=>{
            TextRenderer.DrawText(e.Graphics,"Camera / effects",Body,new Point(S(12),S(9)),TextColor);
            using var fill=new SolidBrush(Blue);
            e.Graphics.FillRectangle(fill,axis,S(12),Scale(),S(16));
            for(int i=0;i<cut.Frames;i+=Math.Max(1,cut.Frames/8))
                TextRenderer.DrawText(e.Graphics,(i+1).ToString(),Body,new Point(X(i),S(11)),Color.White);
            if(cut.Flash is int flash)e.Graphics.DrawLine(Pens.Yellow,X(flash),S(3),X(flash),S(34));
            if(cut.Stage?.Effect!=null)e.Graphics.DrawLine(Pens.Lime,X(cut.Stage.SoundFrame),S(3),X(cut.Stage.SoundFrame),S(34));
            e.Graphics.DrawLine(Pens.White,X(tick),0,X(tick),line.Height);
        };
        viewport.Paint+=(_,e)=>{
            int top=viewport.AutoScrollPosition.Y;
            using var color=new SolidBrush(Blue);using var active=new SolidBrush(Green);
            for(int i=0;i<tracks.Count;i++)
            {
                var a=tracks[i];int y=top+i*row;
                TextRenderer.DrawText(e.Graphics,a.Poses[0],Body,new Rectangle(S(10),y+S(6),axis-S(18),S(22)),TextColor,TextFormatFlags.EndEllipsis);
                int start=X(a.Start),end=X(a.Start+(a.Duration??cut.Frames-a.Start));
                e.Graphics.FillRectangle(selected==i?active:color,start,y+S(3),Math.Max(S(3),end-start),S(23));
                e.Graphics.DrawLine(Pens.White,end-S(2),y+S(5),end-S(2),y+S(23));
            }
            e.Graphics.DrawLine(Pens.Orange,X(tick),0,X(tick),viewport.Height);
        };
        clock.Tick+=(_,_)=>{tick=(tick+1)%cut.Frames;Draw();};
        line.MouseDown+=(_,e)=>{clock.Stop();tick=Frame(e.X);Draw();};
        viewport.MouseDown+=(_,e)=>{
            clock.Stop();
            selected=(e.Y-viewport.AutoScrollPosition.Y)/row;
            if(selected>=tracks.Count)selected=-1;
            tick=Frame(e.X);
            if(selected>=0)
            {
                var a=tracks[selected];
                int end=X(a.Start+(a.Duration??cut.Frames-a.Start));
                if(e.X>=X(a.Start) && e.X<=end){drag=selected;offset=tick-a.Start;resize=e.X>=end-S(8);}
                else if(e.X<axis)tick=a.Start;
            }
            Draw();
        };
        viewport.MouseMove+=(_,e)=>{
            if(e.Button!=MouseButtons.Left)return;
            tick=Frame(e.X);
            if(drag>=0)
            {
                var a=tracks[drag];
                int len=a.Duration??cut.Frames-a.Start;
                tracks[drag]=resize?a with {Duration=Math.Max(1,tick-a.Start+1)}:
                    a with {Start=Math.Clamp(tick-offset,0,cut.Frames-len),Duration=len};
            }
            Draw();
        };
        viewport.MouseUp+=(_,_)=>drag=-1;
        void InsertAttack()
        {
            if(animationFile==null)throw new InvalidOperationException("Create a fighter and attack first.");
            var moves=PcModFiles.Read<PcModAnimation[]>(root,animationFile);
            var ids=book.FighterSprites.ToHashSet();
            var actor=Pick(240,ids.Select(x=>x.Split('/')[1]).Distinct().Order().ToArray());
            var move=Pick(240,moves.Select(m=>m.Id).ToArray());
            var x=Number(0,16384,cut.X+100);var y=Number(0,16384,cut.Y+100);
            using var prompt=Prompt("Insert attack at cursor",("Fighter",actor),("Animation",move),("Origin X",x),("Origin Y",y));
            if(prompt.ShowDialog(form)!=DialogResult.OK)return;
            var added=new List<PcModTrack>();int cursor=tick;
            foreach(var k in moves[move.SelectedIndex].Keys)
            {
                void Add(string pose,int sx,int sy,int ex,int ey)
                {
                    var id="fighter/"+actor.Text+"/"+pose;
                    if(!ids.Contains(id))throw new InvalidDataException("This fighter has no "+pose+" pose.");
                    added.Add(new([id],(int)x.Value+sx,(int)y.Value+sy,(int)x.Value+ex,(int)y.Value+ey,cursor,k.Frames));
                }
                Add(k.Pose,k.X,k.Y,k.X,k.Y);
                if(k.Projectile is {} shot)Add(shot.Pose,shot.X,shot.Y,shot.ToX,shot.ToY);
                cursor+=k.Frames;
            }
            if(cursor>cut.Frames || tracks.Count+added.Count>32)throw new InvalidDataException("Allow enough frames and up to 32 tracks in this shot.");
            tracks.AddRange(added);Draw();
        }
        var buttons=Bar(Tool("Play / pause",()=>clock.Enabled=!clock.Enabled),Tool("Insert attack",InsertAttack),
            Tool("Split",()=>{
                if(selected<0 || tracks.Count>=32)return;
                var a=tracks[selected];int len=a.Duration??cut.Frames-a.Start,t=tick-a.Start;
                if(t<1 || t>=len)return;
                if(a.Path is {Length:>0})throw new InvalidDataException("Split straight tracks before adding waypoints.");
            int x=a.X+((a.ToX??a.X)-a.X)*t/Math.Max(1,len-1),y=a.Y+((a.ToY??a.Y)-a.Y)*t/Math.Max(1,len-1);
                tracks[selected]=a with {ToX=x,ToY=y,Duration=t};
                tracks.Insert(selected+1,a with {X=x,Y=y,Start=tick,Duration=len-t});Draw();
            }),Tool("Remove track",()=>{if(selected>=0){tracks.RemoveAt(selected);selected=-1;Draw();}}),
            Tool("Apply",()=>{var list=Film.Shots.ToArray();list[n]=Current();UpdateFilm(Film with{Shots=list},n);form.Close();},Blue),
            Tool("Cancel",form.Close));
        buttons.Dock=DockStyle.Bottom;
        var help=Bar(hint);help.Dock=DockStyle.Bottom;
        form.Controls.AddRange([viewport,line,scene,help,buttons]);Draw();
        if(capture!=null)capture(form);else form.ShowDialog(this);
    }
}
