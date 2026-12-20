using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private void WireReorder()
    {
        int source=-1;
        Point first=default;
        steps.MouseDown+=(_,e)=>{
            source=e.Button==MouseButtons.Left ? steps.IndexFromPoint(e.Location) : -1;
            first=e.Location;
        };
        steps.MouseMove+=(_,e)=>{
            if(source<0 || e.Button!=MouseButtons.Left || Math.Abs(first.Y-e.Y)<6)return;
            int dest=steps.IndexFromPoint(e.Location);
            if(dest>=0)steps.SelectedIndex=dest;
        };
        steps.MouseUp+=(_,e)=>{
            int from=source;source=-1;
            int dest=steps.IndexFromPoint(e.Location);
            if(from>=0 && dest>=0 && from!=dest)Guard(()=>Reorder(from,dest));
        };
    }

    private void Reorder(int from,int dest)
    {
        if(SelectedNpc is {Custom:false} || Hook?.Mode=="skip")return;
        var rows=Sequence.ToList();
        if((uint)from>=rows.Count || (uint)dest>=rows.Count)return;
        var moved=rows[from];rows.RemoveAt(from);rows.Insert(dest,moved);
        SaveSteps(rows.ToArray(),dest);
        Status.Text="Step moved. Check branch labels before saving. Ctrl+Z to undo.";
    }

    private PcModWorldOrigin? Landing(Form owner,PcModMap map,PcModWorldOrigin? current)
    {
        var selected=current??new PcModWorldOrigin(map.StartX,map.StartY);
        using var form=Workspace("Pick landing    /    "+map.Id);
        var view=new StudioCanvas{AutoScroll=true,Dock=DockStyle.Fill};
        var hint=Note("");
        int scale=S(2);
        void Locate()
        {
            hint.Text=$"X {selected.X}    Y {selected.Y}     Click an open tile.";
            view.AutoScrollMinSize=new(map.Width*16*scale,map.Height*16*scale);
            view.Invalidate();
        }
        view.Paint+=(_,e)=>{
            var scroll=view.AutoScrollPosition;
            int left=-scroll.X/scale,top=-scroll.Y/scale;
            int w=Math.Min(map.Width*16-left,view.ClientSize.Width/scale+1);
            int h=Math.Min(map.Height*16-top,view.ClientSize.Height/scale+1);
            if(w<=0 || h<=0)return;
            using var bmp=BitmapOf(map.Render(content,w,h,0,left,top),w,h);
            var g=e.Graphics;Pixels(g);
            g.DrawImage(bmp,new Rectangle(0,0,w*scale,h*scale));
            using var wall=new SolidBrush(Color.FromArgb(78,180,30,45));
            for(int y=top/16;y<map.Height && y*16<top+h;y++)
            for(int x=left/16;x<map.Width && x*16<left+w;x++)
                if(!map.Open(x*16+8,y*16+8))g.FillRectangle(wall,(x*16-left)*scale,(y*16-top)*scale,16*scale,16*scale);
            var box=new Rectangle((selected.X-left-8)*scale,(selected.Y-top-8)*scale,16*scale,16*scale);
            using var pen=new Pen(Color.White,3);g.DrawRectangle(pen,box);g.DrawRectangle(Pens.Black,box);
        };
        view.MouseDown+=(_,e)=>{
            int x=(e.X-view.AutoScrollPosition.X)/scale/16*16+8;
            int y=(e.Y-view.AutoScrollPosition.Y)/scale/16*16+8;
            if(!map.Open(x,y) || story.Field.Any(ev=>ev.Location==map.Id && ev.X==x && ev.Y==y))
            {hint.Text="Blocked or occupied. Pick another tile.";return;}
            selected=new(x,y);Locate();
        };
        var ok=Tool("Use landing",()=>form.DialogResult=DialogResult.OK,Blue);
        var cancel=Tool("Cancel",()=>form.DialogResult=DialogResult.Cancel);
        form.Controls.AddRange([view,Bar(ok,cancel,Tool("Map start",()=>form.DialogResult=DialogResult.Retry),
            Tool("Zoom",()=>{scale=scale==S(2)?S(1):S(2);Locate();}),hint)]);
        form.AcceptButton=ok;form.CancelButton=cancel;Locate();
        form.Shown+=(_,_)=>view.AutoScrollPosition=new(Math.Max(0,selected.X*scale-view.Width/2),Math.Max(0,selected.Y*scale-view.Height/2));
        return form.ShowDialog(owner) switch {DialogResult.OK=>selected, DialogResult.Retry=>null,_=>current};
    }

    private void ShowAttack(Form owner,PcModCharacter actor,int level)
    {
        var rank=actor.Levels.Single(l=>l.Level==level);
        var manifest=PcModFiles.Read<PcModManifest>(root,"mod.json");
        var moves=PcModFiles.Read<PcModAnimation[]>(root,manifest.Animations!);
        var picker=Pick(200,[rank.Attack,..rank.OtherAttacks??[]]);
        using var form=Workspace($"{actor.Name}    /    Level {level}     HP {rank.Hp}     KI {rank.Ki}     BP {rank.Bp}");
        var view=new StudioCanvas{Dock=DockStyle.Fill};
        PcModPreview Build()=>new(root,actor,moves.Single(m=>m.Id==picker.Text),PcModTools.ReadPng,false);
        var clip=Build();
        int tick=0;
        using var timer=new System.Windows.Forms.Timer{Interval=17};
        timer.Tick+=(_,_)=>{tick=(tick+1)%clip.Frames;view.Invalidate();};
        picker.SelectedIndexChanged+=(_,_)=>{clip=Build();tick=0;view.Invalidate();};
        view.Paint+=(_,e)=>{
            using var bmp=BitmapOf(clip.Render(content,tick),256,167);
            int k=Math.Max(1,Math.Min(view.Width/256,view.Height/167));
            Pixels(e.Graphics);
            e.Graphics.DrawImage(bmp,new Rectangle((view.Width-256*k)/2,(view.Height-167*k)/2,256*k,167*k));
        };
        form.Controls.AddRange([view,Bar(picker,Tool("Play / pause",()=>timer.Enabled=!timer.Enabled),
            Tool("Next frame",()=>{timer.Stop();tick=(tick+1)%clip.Frames;view.Invalidate();}),Tool("Done",form.Close))]);
        timer.Start();form.ShowDialog(owner);
    }
}
