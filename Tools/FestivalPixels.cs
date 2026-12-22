// Offline sprite importer. Compile with the .NET Framework C# compiler, run from project root.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Collections.Generic;

public static class FestivalPixels
{
    const string Root = "Assets/Sleigh/Resources/Sleigh/Art/";
    const string Source = "ArtSource/Festival/";
    static readonly Color[] inks = (
        "281526 40192c 602039 922138 bc2c31 db4038 f85b38 ff8959 ffb482 " +
        "693122 9b4923 c06a23 e58a26 f6a936 ffc446 ffe182 fff3c2 " +
        "965551 c78068 e6ac8a f8cfa6 ffe5ca fff6e8 ffffff " +
        "371c3b 54233e 733051 934970 b96888 75516b 523440 443047 " +
        "303257 374988 5177be 6096d5 88c4ee b9e6ff ebf8ff " +
        "1f4949 33544b 52653c 678349 4c9281 78b9a0 bce0bb " +
        "5f3881 9965cb d7a9ff b6a4b8 e9e3fa").Split(' ').Select(Parse).ToArray();
    static Color Parse(string s) { return Color.FromArgb(Convert.ToInt32(s,16) | -16777216); }
    static int Distance(Color a, Color b)
    {
        int r = a.R - b.R, g = a.G - b.G, z = a.B - b.B;
        return 3*r*r + 4*g*g + 2*z*z;
    }
    static Color Nearest(Color source, Color[] palette)
    {
        int best = int.MaxValue; Color ink = palette[0];
        foreach (Color c in palette) {
            int distance = Distance(c, source);
            if (distance < best) { best = distance; ink = c; }
        }
        return ink;
    }

    // Transparent sheets have uneven gutters. Measure actual silhouettes inside each artboard.
    static void Tile(Bitmap source, Bitmap atlas, Rectangle area, Rectangle slot)
    {
        int x0=area.Right, y0=area.Bottom, x1=0, y1=0;
        for(int y=area.Top;y<area.Bottom;y++)
        for(int x=area.Left;x<area.Right;x++) {
            if (source.GetPixel(x,y).A < 150) continue;
            x0=Math.Min(x,x0); y0=Math.Min(y,y0); x1=Math.Max(x,x1); y1=Math.Max(y,y1);
        }
        if(x1<=x0 || y1<=y0 || x0<=area.Left || x1>=area.Right-1 || y0<=area.Top || y1>=area.Bottom-1)
            throw new InvalidDataException("Empty or clipped artboard " + area);
        int w=x1-x0+1, h=y1-y0+1;
        double scale=Math.Min((double)slot.Width/w,(double)slot.Height/h);
        int dw=(int)Math.Round(w*scale), dh=(int)Math.Round(h*scale);
        int dx=slot.X+(slot.Width-dw)/2, dy=slot.Y+slot.Height-dh;
        if(slot.Height<40) dy-=(slot.Height-dh)/2;
        for (int y=0;y<dh;y++)
        for (int x=0;x<dw;x++) {
            Color c=source.GetPixel(x0+(int)((x+.5)*w/dw),y0+(int)((y+.5)*h/dh));
            if (c.A>=128) atlas.SetPixel(dx+x,dy+y,Nearest(c,inks));
        }
    }

    // One 96-pixel square per playable rig. Retain the original RGBA sheet in ArtSource.
    public static void BakeGuardians()
    {
        const int cell=96;
        var palette=inks.Concat(new[]{"190f21","251f32","383148","18303e","bb7047","f9bb80","ffe7b5","931321","ea3323","faa51f"}.Select(Parse)).ToArray();
        using(var source=new Bitmap(Source+"Guardians.png"))
        using(var sheet=new Bitmap(3*cell,cell,PixelFormat.Format32bppArgb))
        {
            if(source.Width!=source.Height*3)throw new InvalidDataException("Expected three square portraits");
            double step=(double)source.Height/cell;
            for(int y=0;y<cell;y++)for(int x=0;x<3*cell;x++)
            {
                // A majority alpha test removes translucent edge pixels on transparent cutouts.
                int r=0,g=0,b=0,n=0;
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
                    Color p=source.GetPixel((int)((x+.5+i*.23)*step),(int)((y+.5+j*.23)*step));
                    if(p.A<128)continue;
                    r+=p.R; g+=p.G; b+=p.B; n++;
                }
                if(n>=5)sheet.SetPixel(x,y,Nearest(Color.FromArgb(r/n,g/n,b/n),palette));
            }
            sheet.Save(Root+"Characters/Guardians.png",ImageFormat.Png);
        }
    }

    // Median cut on the sampled scene, reserving colour resolution for small highlights.
    static void Scene(string input, string output)
    {
        using(var source=new Bitmap(Source+input+".png"))
        using(var scene=new Bitmap(640,360,PixelFormat.Format32bppArgb)) {
            var pixels = new Color[640*360];
            for (int y=0;y<360;y++) for (int x=0;x<640;x++)
                pixels[y*640+x]=source.GetPixel((int)((x+.5)*source.Width/640),(int)((y+.5)*source.Height/360));
            var buckets = new List<Color[]> { pixels.ToArray() };
            Func<Color,int>[] channels = { c=>c.R, c=>c.G, c=>c.B };
            while(buckets.Count<96) {
                double max=0; int index=-1; Func<Color,int> axis=null;
                for(int i=0;i<buckets.Count;i++) {
                    var part=buckets[i];
                    foreach(var channel in channels) {
                        double score=(part.Max(channel)-part.Min(channel))*Math.Pow(part.Length,.16);
                        if(score>max) { max=score; index=i; axis=channel; }
                    }
                }
                if(index<0) break;
                var sorted=buckets[index].OrderBy(axis).ToArray();
                int mid=(axis(sorted.First())+axis(sorted.Last()))/2;
                int split=Array.FindIndex(sorted,c=>axis(c)>mid);
                buckets[index]=sorted.Take(split).ToArray(); buckets.Add(sorted.Skip(split).ToArray());
            }
            var palette=buckets.Select(g=>Color.FromArgb((int)g.Average(c=>c.R),(int)g.Average(c=>c.G),(int)g.Average(c=>c.B))).ToArray();
            var lookup=new Dictionary<int,Color>();
            for (int i=0;i<pixels.Length;i++) {
                Color ink; int key=pixels[i].ToArgb();
                if(!lookup.TryGetValue(key,out ink)) lookup.Add(key,ink=Nearest(pixels[i],palette));
                scene.SetPixel(i%640,i/640,ink);
            }
            scene.Save(Root+"Backgrounds/"+output+".png",ImageFormat.Png);
        }
    }

    public static void Battle()
    {
        using(var props=new Bitmap(Source+"courtProps.png"))
        using(var atlas=new Bitmap(256,128,PixelFormat.Format32bppArgb)) {
            for(int i=0;i<6;i++) {
                int x=i%3, y=i/3;
                Tile(props,atlas,new Rectangle(x*512,y*512,512,512),
                     new Rectangle(1+80*x,1+64*y,62,62));
            }
            // A solid texel for glints, particle trails and other untextured quads.
            atlas.SetPixel(255,127,Color.White);
            atlas.Save(Root+"Festival/CourtPropsAtlas.png",ImageFormat.Png);
        }
        Scene("snowCourt","SnowQuay");
        Scene("passCourt","YearPass");
    }

    public static void Main()
    {
        using(var nian=new Bitmap(Source+"nian.png"))
        using(var items=new Bitmap(Source+"items.png"))
        using(var atlas=new Bitmap(256,256,PixelFormat.Format32bppArgb)) {
            Tile(nian,atlas,new Rectangle(0,0,887,887),new Rectangle(1,1,118,96));
            Tile(nian,atlas,new Rectangle(887,0,887,887),new Rectangle(129,1,126,108));
            int[] xs={0,300,566,838,1122,1402}, ys={0,299,582,838,1122};
            for(int row=0;row<4;row++) for(int col=0;col<5;col++)
                Tile(items,atlas,Rectangle.FromLTRB(xs[col],ys[row],xs[col+1],ys[row+1]),
                     new Rectangle(1+col*24,129+row*28,20,23));
            atlas.Save(Root+"Festival/FestivalInkAtlas.png",ImageFormat.Png);
        }
        Scene("court","FestivalBattleBackground");
        Scene("village","FestivalLanternStreet");
        Scene("map","FestivalMapBackground");
        Scene("stage","FestivalStage");
        Scene("hearth","FestivalHearth");
        Battle();
    }
}
