using System.Drawing;

namespace DbzLotss.RemakePc;

// The editor needs its first image before the game's image bank is open.
// Draw one small bitmap, then reuse it for every frame of the splash.
internal static class StudioIsland
{
    internal static Bitmap Paint()
    {
        const int width=320, height=140, horizon=92, sun=203;
        var scene=new Bitmap(width,height);
        var random=new Random(811);
        static Color Ink(int rgb)=>Color.FromArgb(255,Color.FromArgb(rgb));
        static Color Mix(Color a,Color b,double t)
        {
            t=Math.Clamp(t,0,1);
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
        void Pixel(int x,int y,int rgb)
        {
            if((uint)x<width && (uint)y<height)scene.SetPixel(x,y,Ink(rgb));
        }
        void Run(int x,int y,int length,int rgb)
        {
            for(int i=0;i<length;i++)Pixel(x+i,y,rgb);
        }

        for(int y=0;y<height;y++)
        {
            Color sky=y<35 ? Mix(Ink(0x1B245B),Ink(0x624294),y/35d) :
                y<68 ? Mix(Ink(0x624294),Ink(0xFE747D),(y-35)/33d) : Mix(Ink(0xFE747D),Ink(0xFFD87A),(y-68)/24d);
            int ripple=random.Next(-6,7);
            for(int x=0;x<width;x++)
            {
                double d=Math.Sqrt((x-sun)*(x-sun)+(y-69)*(y-69));
                Color color=Mix(sky,Ink(0xFFA351),1.2-d/65);
                if(d<23)color=Mix(Ink(0xFFFFCE),Ink(0xFFBB55),(y-47)/42d);
                if(y>horizon)
                {
                    int dy=y-horizon;
                    color=Mix(Ink(0xBF5588),Ink(0x101E4B),(dy+ripple*.5)/42);
                    double glow=1-Math.Abs(x-sun+ripple)/(42d+dy*.6);
                    color=Mix(color,Ink(0xFF7E63),glow*(1-dy/54d));
                    if(Math.Abs(x-sun+ripple)<18-dy*.27 && dy%3!=0)
                        color=Mix(Ink(0xFFF9A4),Ink(0xF78249),dy/23d);
                }
                scene.SetPixel(x,y,color);
            }
        }
        for(int i=0;i<70;i++)Pixel(random.Next(width),random.Next(38),i%3==0?0xFFF4BB:0xA080CC);
        for(int i=0;i<320;i++)
        {
            int y=random.Next(95,height),x=random.Next(width);
            Run(x,y,random.Next(1,9),Math.Abs(x-sun)<24 ? 0xFFCB75 : y<110 ? 0xF57D99 : 0x484178);
        }
        // Layered banks of sunset clouds, with a bright lower edge.
        void Cloud(int x,int y,int w,int shade,int rim)
        {
            for(int n=0;n<w;n++)
            {
                double a=(double)n/w;
                int h=(int)(w*.13*Math.Sin(a*Math.PI)*(1+.4*Math.Cos(a*19)))+random.Next(2);
                for(int j=0;j<h;j++)Pixel(x+n,y-j,j==0?rim:shade);
            }
            Run(x-5,y+2,w/2,rim);
        }
        Cloud(262,42,66,0x964793,0xFD8989);
        Cloud(109,49,61,0x9E4889,0xFF988B);
        Cloud(147,70,37,0xF76372,0xFFAD75);
        Cloud(215,63,38,0xFF8968,0xFFCA7D);
        Run(180,79,34,0xFFAC65);
        Run(199,83,34,0xFF9C61);
        for(int x=0;x<width;x++)
        {
            int hill=(int)(5+3*Math.Sin(.22*x)+5*Math.Cos(.09*x)+Math.Abs(x-sun)*.058)+random.Next(2);
            hill=Math.Min(hill,Math.Abs(x-sun)/4);
            for(int j=0;j<hill;j++)Pixel(x,horizon-j,j>hill*.45 ? 0xB34C79:0x763B75);
        }
        void Bird(int x,int y)
        {
            for(int i=-3;i<=3;i++)Pixel(x+i,y-Math.Min(2,Math.Abs(i)),0x4C2857);
        }
        Bird(170,55); Bird(181,50); Bird(174,61);

        // Beach, mirrored shoreline, small house and lit windows.
        const int shadow=0x1C1B46;
        for(int x=204;x<313;x++)
        {
            double t=(x-258)/54d;
            int rise=(int)((1-t*t)*11)+random.Next(2);
            for(int i=0;i<=rise;i++)Pixel(x,112-i,i<2?0xFD9465:i<4?0xBF5366:i==rise?0xF68B67:shadow);
            if(x%4!=0)Run(x+random.Next(-3,4),114+random.Next(4),4,0xF7957A);
            for(int y=0;y<rise;y++)if(random.Next(4)!=0)Pixel(x+random.Next(-4,5),116+y,0x392655);
        }
        for(int i=0;i<18;i++)
        {
            Run(239,85+i,30,shadow);
            Run(240,85+i,14,0xFFB084);
            Run(254,85+i,14,0xB05271);
        }
        for(int i=0;i<13;i++)
        {
            Run(235+i,87-i,39-2*i,shadow);
            if(i<11)Run(237+i,86-i,35-2*i,i%3==0?0xC93D55:0x9A2549);
            if(i<10)Run(238+i,86-i,19-2*i,0xFFCB97);
            Pixel(236+i,86-i,0xFFED9F);
        }
        for(int i=0;i<11;i++)Run(245,92+i,5,shadow);
        for(int i=0;i<4;i++)Run(246,82+i,3,shadow);
        for(int i=0;i<7;i++)
        {
            Run(257,90+i,9,shadow);
            if(i>0 && i<6 && i!=3){Run(258,90+i,3,0xFFF495);Run(262,90+i,3,0xFFBD54);}
        }
        Run(244,102,7,0xF38460);Run(242,104,10,0xD25658);
        void Palm(int x,int y,int size,int lean)
        {
            for(int i=0;i<size;i++)
            {
                double t=(double)i/size;
                int xx=x+(int)(lean*t*t);
                Run(xx,y+i,2+i*3/size,shadow);
                if(i%5!=0)Pixel(xx-1,y+i,0xB84C59);
            }
            foreach(var (dx,dy) in new[]{(-20,5),(-15,-6),(-6,-10),(10,-9),(21,1),(14,11),(-11,13)})
            {
                for(int i=0;i<22;i++)
                {
                    double t=i/21d,arc=Math.Sin(t*Math.PI);
                    int xx=x+(int)(dx*t*size/40),yy=y+(int)((dy*t-6*arc)*size/40);
                    for(int j=-1;j<1+arc*(i%4==0?2:5);j++)Run(xx,yy+j,2,j<0?0x4E2659:shadow);
                }
            }
        }
        Palm(223,64,42,9);Palm(286,55,49,-8);Palm(297,80,26,-6);
        for(int i=0;i<58;i++)
        {
            int x=random.Next(222,296);
            if(x is >=240 and <268)continue;
            int y=101+Math.Abs(x-259)/8;
            for(int n=0;n<random.Next(3,10);n++)Run(x+n/3,y-n,3,shadow);
        }
        // Deep blue behind the wordmark and the progress strip.
        for(int x=0;x<width;x++)
        for(int y=0;y<height;y++)
        {
            double fade=Math.Max(Math.Clamp((170-x)/125d,0,1)*.84,Math.Clamp((y-112)/27d,0,1));
            scene.SetPixel(x,y,Mix(scene.GetPixel(x,y),Ink(0x0D1420),fade));
        }
        return scene;
    }
}
