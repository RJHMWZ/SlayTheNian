// Offline sprite rigging. Coordinates refer to the unscaled source frame, top left.
// The source art is read-only. Each opaque pixel has one visible owner at rest.
// Neighbouring texels are extended underneath the next joint to hide small seams.
using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Web.Script.Serialization;

public static class FestivalRig
{
    const string Root = "Assets/Sleigh/Resources/";
    const int Side = 1024;
    // Draw order. Back and Feet are under the trunk, Face pivots on the neck.
    public enum Bone { Back, Feet, Toe, Body, Face, Crest, Hand, Other, Jaw }
    public class Frame {
        public string type, anim, path;
        public int x,y,width,height;
    }
    public class Sheet { public Frame[] frames; }
    public class Part {
        public int kind, x,y,w,h, ax,ay, u,v;
        public Part(Bone bone,int jointX,int jointY) {kind=(int)bone;ax=jointX;ay=jointY;}
    }
    public class Rig {
        public string id; public int width,height; public List<Part> parts = new List<Part>();
    }
    class Mask {
        public Bone kind; public int x,y; public int[] edge;
        public bool Contains(int px,int py){
            bool inside=false;
            for(int i=0,j=edge.Length-2;i<edge.Length;j=i,i+=2){
                if ((edge[i+1]>py)!=(edge[j+1]>py) &&
                    px+.5 < (edge[j]-edge[i])*(py+.5-edge[i+1])/(edge[j+1]-edge[i+1])+edge[i]) inside=!inside;
            }
            return inside;
        }
    }
    static Mask Cut(Bone bone,int x,int y,params int[] border){
        return new Mask{kind=bone,x=x,y=y,edge=border};
    }
    static Mask Box(Bone bone,int x,int y,int l,int t,int r,int b) {
        return Cut(bone,x,y,l,t,r,t,r,b,l,b);
    }
    static Mask Palm(int x,int y,params int[] v){return Cut(Bone.Hand,x,y,v);}
    static Mask Tip(int x,int y,params int[] v){return Cut(Bone.Crest,x,y,v);}
    static Mask Tail(int x,int y,params int[] v){return Cut(Bone.Back,x,y,v);}
    static Mask Off(int x,int y,params int[] v){return Cut(Bone.Other,x,y,v);}
    static Mask Mouth(int x,int y,params int[] v){return Cut(Bone.Jaw,x,y,v);}
    static Mask Neck(int x,int y,params int[] edge){
        var v=new List<int>{-1,-1,140,-1,140,y};
        v.AddRange(edge);v.Add(-1);v.Add(y);
        return Cut(Bone.Face,x,y,v.ToArray());
    }
    static Dictionary<string,Frame> frames;
    static List<Rig> all;
    static Bitmap atlas;
    static void Skin(string id,int footLine,params Mask[] masks)
    {
        var f=frames[id]; int w=f.width,h=f.height;
        var result=new Rig{id=id,width=w,height=h};all.Add(result);
        var pixels=new Color[w,h]; var bone=new int[w,h];
        using(var src=new Bitmap(Root+f.path+".png")){
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                pixels[x,y]=src.GetPixel(f.x+x,f.y+y);
                bone[x,y]=-1;
                if(pixels[x,y].A==0)continue;
                int b=y<footLine?(int)Bone.Body:(int)(x<w/2?Bone.Feet:Bone.Toe);
                foreach(var mask in masks) if(mask.Contains(x,y)) b=(int)mask.kind;
                bone[x,y]=b;
            }
        }
        foreach(Bone b in Enum.GetValues(typeof(Bone))){
            var mask=masks.LastOrDefault(m=>m.kind==b);
            var part=new Part(b,mask==null?w/2:mask.x,mask==null?footLine:mask.y);
            int l=w,t=h,r=-1,d=-1;
            int[,] layer=new int[w,h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                if(bone[x,y]<(int)b)continue;
                int sx=x,sy=y;
                if(bone[x,y]!=(int)b){
                    // Extend only inside the original silhouette and only below higher layers.
                    int reach=(b==Bone.Body?6:b==Bone.Face?4:b==Bone.Back?3:2);
                    int best=reach*reach+1;
                    for(int j=Math.Max(0,y-reach);j<=Math.Min(h-1,y+reach);j++)
                    for(int i=Math.Max(0,x-reach);i<=Math.Min(w-1,x+reach);i++){
                        if(bone[i,j]!=(int)b)continue;
                        int dd=(x-i)*(x-i)+(y-j)*(y-j);
                        if(dd<best){sx=i;sy=j;best=dd;}
                    }
                    if(best>reach*reach)continue;
                }
                layer[x,y]=pixels[sx,sy].ToArgb();
                l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);d=Math.Max(d,y);
            }
            if(r<l)continue;
            part.x=l;part.y=t;part.w=r-l+1;part.h=d-t+1;
            result.parts.Add(part);
            var tile=new Bitmap(part.w,part.h,PixelFormat.Format32bppArgb);
            for(int y=t;y<=d;y++)for(int x=l;x<=r;x++)tile.SetPixel(x-l,y-t,Color.FromArgb(layer[x,y]));
            tiles.Add(part,tile);
        }
        if(!result.parts.Any(p=>p.kind==(int)Bone.Face)||result.parts.Count<4)throw new Exception(id+" missing joints");
    }
    static Dictionary<Part,Bitmap> tiles;
    public static void Bake(){
        var js=new JavaScriptSerializer();
        frames=new Dictionary<string,Frame>(); all=new List<Rig>(); tiles=new Dictionary<Part,Bitmap>();
        foreach(string file in new[]{"ArtIndex","FestivalInk"})
            foreach(var f in js.Deserialize<Sheet>(File.ReadAllText(Root+"Sleigh/"+file+".json")).frames)
                if(f.type=="Enemy"||f.type=="Claus")frames[f.anim]=f;
        Roster();
        int x=1,y=1,row=0;
        using(atlas=new Bitmap(Side,512,PixelFormat.Format32bppArgb)){
            foreach(var p in all.SelectMany(a=>a.parts).OrderByDescending(p=>p.h)){
                if(x+p.w+1>Side){x=1;y+=row+2;row=0;}
                if(y+p.h+1>512)throw new Exception("Rig atlas overflow");
                p.u=x;p.v=y;
                using(var tile=tiles[p]){
                    for(int j=0;j<p.h;j++)for(int i=0;i<p.w;i++)atlas.SetPixel(x+i,y+j,tile.GetPixel(i,j));
                }
                x+=p.w+2;row=Math.Max(row,p.h);
            }
            atlas.Save(Root+"Sleigh/Art/Festival/ActorJoints.png",ImageFormat.Png);
        }
        File.WriteAllText(Root+"Sleigh/ActorJoints.json",js.Serialize(new { rigs=all }).Replace("},{\"id\"","},\n{\"id\"")+"\n");
        Console.WriteLine("Packed "+all.Count+" rigs, "+tiles.Count+" parts, "+(y+row)+" rows.");
    }

    static void Roster(){
        // Neck outlines run clockwise, from the right shoulder to the left.
        // Lamp keeper. The lantern, sleeve, hair ornament and sash lag behind
        // the torso independently. Leave the tassel in the lantern mask.
        Skin("idle",89,Neck(55,46,71,47,63,47,55,47,43,50,26,46),
            Tip(31,19,1,13,24,12,31,19,24,26,27,43,8,45,1,36),
            Tail(43,50,0,44,28,46,40,50,46,50,37,56,25,64,19,79,3,81,0,68),
            Palm(68,51,63,48,73,49,81,44,96,44,96,91,77,91,74,72,69,69),
            Off(47,54,46,49,52,52,49,63,39,74,23,79,26,64,37,59));
        // Firework maker. Forearms and launcher recoil together.
        Skin("tinsel_idle",84,Neck(49,43,70,40,61,42,56,44,46,43,36,41,27,41),
            Tip(35,17,0,0,45,0,40,13,34,18,24,23,14,32,0,28),
            Tail(36,44,0,28,22,32,30,40,41,41,34,47,27,53,17,59,0,61),
            Palm(39,55,36,53,40,50,46,54,58,55,62,47,74,31,93,24,96,57,82,65,63,66,50,70,38,65),
            Off(29,63,14,58,30,59,37,66,35,79,20,80,14,72));
        // Lion guardian. The tail, ears, lower jaw and bell have separate pivots.
        Skin("rudolph_idle",81,Cut(Bone.Face,55,59,18,0,96,0,96,67,69,66,54,59,48,53,39,61,28,60,23,51,21,46),
            Tail(18,60,0,44,16,44,24,52,17,63,11,70,0,66),
            Tip(38,32,20,11,33,7,46,17,38,23,36,36,24,37,17,28),
            Mouth(65,57,59,58,69,54,82,50,88,49,86,59,79,66,67,68,61,64),
            Palm(68,66,64,65,76,65,79,74,74,79,63,78,61,69));
        Skin("gingerling",65,Neck(32,49,51,47,41,50,25,49,15,46),
            Tip(34,17,9,0,60,0,55,16,37,20,14,18),
            Palm(16,52,0,45,14,43,21,52,16,62,0,65),Off(49,54,47,48,66,45,68,61,50,63));
        Skin("snowman",76,Neck(36,54,59,49,49,55,30,56,17,53),
            Tip(42,29,6,0,75,0,75,34,51,30,26,30,7,33),
            Palm(22,59,0,53,19,50,29,61,22,74,0,73),Off(53,59,49,52,65,55,71,67,54,72,48,64));
        Skin("ornament",59,Neck(33,43,59,38,42,44,23,44,7,38),
            Box(Bone.Crest,33,18,0,0,68,15),Palm(32,50,20,57,43,57,42,79,22,79),
            Off(51,49,43,56,64,54,63,79,43,79));
        Skin("rat",64,Neck(45,41,62,35,54,40,31,43,23,38),
            Tip(58,21,48,0,82,0,78,28,57,25,52,18),
            Palm(33,46,5,37,27,37,37,40,38,57,18,61,4,56),
            Tail(62,61,65,26,91,26,91,72,65,69,62,59));
        Skin("lights",57,Neck(25,45,46,37,39,45,17,51,2,41),
            Tail(50,25,49,0,81,0,81,47,61,52,55,36,58,23),
            Off(41,33,36,0,50,0,59,22,58,64,42,63,40,40,33,16),
            Palm(24,54,13,51,35,51,33,72,14,72));
        Skin("penguin",57,Neck(29,39,44,35,34,39,17,39),
            Tip(26,22,6,0,57,0,57,19,32,22,16,20),
            Palm(19,44,0,36,18,36,24,51,16,61,0,59),Off(40,45,35,40,51,34,58,54,38,54));
        Skin("nutgrunt",72,Neck(40,45,57,40,49,45,31,46,23,41),
            Tip(41,27,19,0,65,0,65,30,34,27,19,30),
            Palm(25,50,0,0,21,0,21,26,18,30,19,43,27,46,29,54,20,60,18,90,0,90),
            Off(54,47,51,41,70,39,70,74,54,71,50,58));
        Skin("toysoldier",71,Neck(31,48,45,44,34,42,23,46,3,54),
            Tip(28,17,2,0,54,0,44,19,26,22,7,15),Palm(24,55,4,42,17,42,31,55,26,77,9,76),
            Tail(63,59,62,42,80,41,80,90,67,82,62,65));
        Skin("jack",68,Neck(43,35,80,33,59,30,37,33,4,32),
            Palm(18,48,0,36,16,37,23,53,18,84,0,85),Off(71,46,61,38,92,31,92,85,69,84,65,57),
            Mouth(45,42,19,29,62,30,59,46,41,50,19,45));
        Skin("fruitcake",60,Neck(34,39,58,34,44,34,32,31,13,41),
            Tip(43,14,28,0,65,0,62,24,44,20,35,10),Palm(39,41,20,36,44,34,50,44,42,51,18,50),
            Tail(55,49,49,38,73,31,73,61,54,60));
        Skin("angel",68,Neck(29,44,43,35,37,43,14,47),
            Tip(32,19,4,0,58,0,48,19,29,14,11,20),
            Palm(27,47,11,42,28,43,46,54,39,65,20,59),
            Tail(42,46,44,23,70,21,70,73,47,66,40,55,39,31));
        Skin("slime",55,Neck(43,36,64,31,55,37,32,37,19,34),
            Tip(58,15,47,0,82,0,75,22,58,18),
            Palm(32,42,5,31,29,33,38,41,33,54,10,53),Off(58,44,51,39,69,34,82,56,57,58));
        Skin("bat",61,Neck(52,44,69,36,60,42,43,44,32,36),
            Tail(38,35,0,0,27,0,28,18,31,29,39,40,38,57,25,67,0,61),
            Off(69,34,78,0,107,0,107,64,80,67,65,47,65,41,75,27),
            Palm(51,46,44,41,58,41,63,56,54,67,44,61));
        Skin("grumpkin",65,Neck(29,45,47,34,32,43,20,46,9,42),
            Tip(38,16,17,0,62,0,54,18,40,16,26,14),
            Palm(26,49,2,42,21,42,36,49,24,63,8,60),
            Tail(52,54,54,25,72,24,72,68,51,60));
        Skin("rogueelf",65,Neck(33,45,54,36,39,44,22,46,11,41),
            Tip(48,27,44,0,70,0,70,45,53,44,48,34),
            Palm(27,51,0,36,19,39,30,53,24,66,0,66),
            Tail(52,56,53,39,70,34,70,78,51,67));
        Skin("coalgolem",65,Neck(35,45,56,37,48,43,30,47,10,42),
            Tip(35,21,1,0,74,0,72,31,51,27,47,24,21,26,3,28),
            Palm(22,51,0,40,16,43,32,55,26,69,0,66),
            Off(51,53,47,43,70,41,72,72,51,63));
        Skin("viper",59,Neck(37,37,56,31,44,33,24,38),
            Mouth(31,26,0,26,25,26,43,22,39,31,24,35,0,35),
            Palm(38,46,24,37,40,36,55,42,53,54,25,54),
            Tail(54,56,56,28,91,36,91,74,51,68));
        Skin("creeper",79,Neck(32,57,59,43,36,50,18,59),
            Tip(49,21,26,0,81,0,81,38,62,36,40,25),
            Palm(26,59,8,50,22,51,36,60,26,79,10,75),
            Tail(62,59,69,42,81,39,81,77,61,72));
        Skin("krampimp",50,Neck(29,37,45,32,29,39,13,34),
            Tip(27,19,5,0,54,0,50,22,32,17,12,21),
            Palm(20,42,3,33,16,33,31,44,20,55,5,50),Tail(40,42,46,21,59,20,59,57,41,49));
        Skin("general",74,Neck(44,43,59,37,48,45,32,46,23,42),
            Tip(46,25,15,0,76,0,72,35,47,25,26,32),
            Palm(25,50,0,0,16,2,15,38,28,43,30,55,19,59,19,90,0,90),
            Off(62,50,56,39,84,40,84,89,68,81,59,63));
        Skin("yeti",67,Neck(38,44,62,36,44,44,29,45,15,42),
            Tip(38,14,9,0,72,0,65,17,36,13,11,19),
            Palm(25,50,0,43,20,42,32,51,25,67,0,66),
            Off(56,50,51,43,82,39,85,66,57,65));
        Skin("coalbaron",68,Neck(37,46,57,38,37,44,20,43),
            Tip(41,23,14,0,78,0,71,31,42,21,17,23),
            Palm(24,49,0,15,15,17,18,36,28,46,23,59,20,82,0,82),
            Off(59,53,54,43,79,40,79,75,60,69));
        Skin("alpha",86,Neck(42,55,65,46,51,54,35,58,16,56),
            Tip(42,29,5,0,94,0,88,36,59,32,40,24,14,31),
            Mouth(28,48,0,43,23,45,41,42,37,52,17,56,0,52),
            Palm(32,66,18,59,35,58,44,70,39,99,15,99),
            Tail(79,75,78,47,97,41,97,94,79,84));
        Skin("witch",83,Neck(45,52,72,46,58,51,32,54,16,49),
            Tip(59,24,29,0,86,0,86,49,68,42,52,28),
            Palm(39,60,0,45,21,45,36,52,43,65,30,78,0,74),
            Off(53,62,43,52,64,51,65,70,55,80,39,78));
        Skin("jackfrost",62,Neck(35,46,54,39,39,46,19,46),
            Tip(35,21,0,0,72,0,72,34,42,21,16,26,0,31),
            Palm(22,51,0,43,18,41,30,50,22,67,0,65),
            Off(49,48,44,41,72,33,72,72,51,65));
        Skin("santa",81,Neck(48,59,80,41,64,48,49,57,27,64,8,57),
            Tip(42,26,0,0,77,0,67,24,44,32,29,29,0,26),
            Mouth(27,52,2,46,20,53,38,51,47,46,43,59,33,65,8,59),
            Palm(49,66,45,57,58,51,68,65,56,96,31,96,39,81),
            Tail(96,57,83,0,118,0,118,62,101,61,94,49,83,41));
        Skin("krampus",91,Neck(47,66,74,38,62,54,48,63,35,72,10,68),
            Tip(45,26,0,0,82,0,64,22,40,33,16,30,0,25),
            Mouth(31,69,10,60,28,63,44,59,48,71,42,80,17,78),
            Palm(48,74,45,65,59,63,71,75,53,108,30,108,41,89),
            Tail(95,63,97,0,126,0,126,72,113,65,102,56,98,42));
        Skin("naughtylist",88,Neck(54,35,89,32,74,37,39,34,24,31),
            Box(Bone.Crest,57,19,19,0,110,23),
            Palm(24,35,0,0,19,0,27,19,32,35,20,51,30,65,0,72),
            Off(85,31,84,24,110,18,110,89,78,88,80,55),
            Tail(35,64,0,55,30,50,40,69,32,82,14,88,0,88));
    }
}
