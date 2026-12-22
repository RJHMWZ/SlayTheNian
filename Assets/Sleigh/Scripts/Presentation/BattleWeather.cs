using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    // Atlas 3x2: plum, pine, bamboo / sky lantern, streamer, stone lamp.
    // Everything in this mesh is behind the actors. No hit regions or gameplay RNG.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BattleWeather : MaskableGraphic
    {
        BattleScenery scenery;
        Texture2D atlas;
        public override Texture mainTexture => atlas ? atlas : Texture2D.whiteTexture;
        int frame;
        bool still;
        static readonly Vector2 white = new Vector2(255.5f/256, .5f/128);
        public void Attach(BattleScenery active)
        {
            scenery = active;
            if (!atlas) atlas = Resources.Load<Texture2D>("Sleigh/Art/Festival/CourtPropsAtlas");
            if (!atlas) throw new System.InvalidOperationException("Missing court props");
            raycastTarget = false; frame = 0; still = true;
            SetAllDirty();
        }
        void Update()
        {
            if (!scenery) return;
            bool quiet = GameRoot.Instance && GameRoot.Instance.ReduceMotion;
            int next = quiet ? 0 : Mathf.FloorToInt(Time.unscaledTime * 12);
            scenery.Advance(Time.unscaledDeltaTime);
            if (frame == next && still == quiet) return;
            frame = next; still = quiet;
            scenery.Pose(frame / 12f, still);
            SetVerticesDirty();
        }
        static void Quad(VertexHelper v, float x, float y, float w, float h, Color32 c, Vector2 a, Vector2 b, float swing = 0)
        {
            int i = v.currentVertCount;
            v.AddVert(new Vector3(x,-y),c,a);
            v.AddVert(new Vector3(x+w,-y),c,new Vector2(b.x,a.y));
            v.AddVert(new Vector3(x+w+swing,-y-h),c,b);
            v.AddVert(new Vector3(x+swing,-y-h),c,new Vector2(a.x,b.y));
            v.AddTriangle(i,i+1,i+2); v.AddTriangle(i,i+2,i+3);
        }
        static void Bar(VertexHelper v, float x, float y, float w, float h, Color c)
        {
            Quad(v,Mathf.Round(x),Mathf.Round(y),w,h,c,white,white);
        }
        static void Prop(VertexHelper v, int index, float x, float y, int size, bool mirror, Color c, float sway=0)
        {
            int u=1+80*(index%3), t=1+64*(index/3);
            var a=new Vector2((mirror ? u+62 : u)/256f,1-t/128f);
            var b=new Vector2((mirror ? u : u+62)/256f,1-(t+62)/128f);
            Quad(v,Mathf.Round(x),Mathf.Round(y),size,size,c,a,b,Mathf.Round(sway));
        }
        static void Disc(VertexHelper v, float x, float y, int r, Color c, int step)
        {
            for(int h=-r;h<r;h+=step)
            {
                float cy=h+step*.5f;
                float half=Mathf.Round(Mathf.Sqrt(Mathf.Max(0,r*r-cy*cy)));
                Bar(v,x-half,y+h,2*half,step,c);
            }
        }
        static void Glow(VertexHelper v, float x, float y, int size, float opacity)
        {
            for(int r=size;r>0;r-=4) Disc(v,x,y,r,Hex(0xff9944,opacity),4);
        }
        static void Cloud(VertexHelper v, float x, float y, int tint)
        {
            Bar(v,x-37,y+1,74,1,Hex(tint,.13f)); Bar(v,x-24,y-1,54,2,Hex(tint,.18f));
            Bar(v,x-11,y-3,29,2,Hex(tint,.18f)); Bar(v,x-7,y-5,14,2,Hex(tint,.15f));
            Bar(v,x+19,y+4,26,1,Hex(tint,.12f));
        }
        static void Flock(VertexHelper v, float t, float y)
        {
            float p=Mathf.Repeat(t*.056f+.12f,1);
            if(p>.68f) return;
            for(int i=0;i<5;i++)
            {
                float x=710-p*1120+i*12;
                float h=y+(i%2==0?i*2:-i*2)+Mathf.Sin(t*2+i)*2;
                float wing=Mathf.Round(1.35f*Mathf.Sin(t*7+i*2));
                Color c=Hex(0x161125,.74f);
                Bar(v,x,h,3,1,c); Bar(v,x-2,h-1,2,1,c); Bar(v,x+3,h-1,2,1,c);
                Bar(v,x-4,h-1-wing,2,1,c); Bar(v,x+5,h-1-wing,2,1,c);
            }
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); if(!scenery || !atlas) return;
            bool snow=scenery.Place==BattleScenery.Location.SnowQuay, pass=scenery.AtGate;
            bool boss=scenery.Place==BattleScenery.Location.Nian;
            float t=frame/12f, far=scenery.FarShift, mid=scenery.MidShift, near=scenery.NearShift;
            // Keep the moon below the HUD when the background crops on wide displays.
            float cover=Mathf.Max(1, transform.parent.localScale.y);
            float crop=Mathf.Clamp01((cover-1)*3);
            float mx=156+far-(pass ? 18*crop : 0), my=Mathf.Round(Mathf.Min(103,226-160/cover));
            int radius=Mathf.Max(10,Mathf.RoundToInt((boss?26:18)/cover));
            int haze=snow?0x97bbea:pass?0xf49995:0xecaaa3;
            if(boss) Bar(v,0,0,640,360,Hex(0x660e23,.19f));
            // The highest values are reserved for the character silhouettes and intent text.
            for(int i=1;i<=4;i++)
                Disc(v,mx,my,radius+6*i,Hex(snow?0x93c9ff:boss?0xf54535:0xff9742,.043f),4);
            Disc(v,mx,my,radius,Hex(snow?0xbbdcff:boss?0xef6953:0xf5c085,.84f),1);
            Disc(v,mx-1,my-1,radius-2,Hex(snow?0xd3ecff:boss?0xff9870:0xffe3ad,.8f),1);
            if (boss && scenery.Eclipse > 0)
            {
                float phase = scenery.Eclipse;
                Disc(v,mx - Mathf.Round((1-phase)*radius),my-1,radius-3,Hex(0x46122a,phase*.95f),1);
                Bar(v,0,0,640,360,Hex(0x260928,phase*.22f));
            }
            Cloud(v,mx-14+Mathf.Sin(t*.26f)*13,my+7,snow?0x465277:0x7a3645);
            Cloud(v,86+Mathf.Sin(t*.14f)*24+far,82,haze);
            Cloud(v,500+Mathf.Sin(t*.19f)*21+far,78,haze);
            if(!pass) Flock(v,t,65);
            if(!snow)
            {
                for(int i=0;i<6;i++)
                {
                    float p=Mathf.Repeat(i*.318f+t*(.035f+i*.001f),1);
                    float x=82+i*94+Mathf.Sin(t*.58f+i)*6+p*12+far;
                    float y=116-94*p;
                    Prop(v,3,x,y,5+i%3*2,false,Hex(0xffdba2,.75f*Mathf.Sin(p*Mathf.PI)));
                }
            }
            for(int i=0;i<2;i++)
            {
                int sign=i==0?1:-1;
                float pulse=.88f+.095f*Mathf.Sin(t*4+i*3)+.03f*Mathf.Sin(t*9+i);
                float lampX=(snow?320-sign*297:pass?320-sign*284:320-sign*290)+mid;
                float lampY=snow?84:pass?196:91;
                Glow(v,lampX,lampY,24,pulse*.037f);
                if(pass)
                {
                    Bar(v,lampX-4,lampY-1,9,4,Hex(0xffc855,pulse*.78f));
                    for(int j=0;j<9;j++)
                    {
                        float f=Mathf.Repeat(t*(.45f+j*.04f)+j*.239f,1);
                        float x=lampX+Mathf.Sin(t*3+j*8)*6+sign*f*f*9;
                        Bar(v,x,lampY-f*48,1,2,Hex(0xffcb6c,1-f));
                    }
                    float flagX=(i==0?38:554)+near;
                    Prop(v,4,flagX,19,48,i==1,Hex(0xa67778),sign*(3+Mathf.Sin(t*2.2f+i)*4));
                    Glow(v,229-sign*45+mid,172,20,pulse*.029f);
                }
                else if(!snow)
                {
                    Glow(v,320-sign*42+mid,155,24,pulse*.035f);
                    Glow(v,320-sign*295+mid,178,24,pulse*.038f);
                }
                float edge=(i==0?-35:609)+near;
                if(snow) Prop(v,5,i==0?near-20:611+near,172,48,i==1,Hex(0xafa4ba));
                Prop(v,snow?1:pass?2:0,edge+sign*Mathf.Sin(t*1.45f+i),191,66,i==1,Hex(snow?0xb3b8ce:0xb796a2));
            }
            if(snow)
            {
                for(int i=0;i<27;i++)
                {
                    float a=Mathf.Sin(t*2.7f+i*7);
                    Bar(v,i*23+Mathf.Round(a*3),173+i*7%25,3+i%9,1,Hex(0xa2d3ef,.08f+.07f*a));
                }
            }
            // A fixed-size field, no particle objects. Flakes and petals fade before the hand.
            int count=snow?74:pass?21+Mathf.RoundToInt(26*scenery.Eclipse):32;
            for(int i=0;i<count;i++)
            {
                float f=Mathf.Repeat(i*.371f+t*(.082f+i%7*.011f),1);
                float x=Mathf.Repeat(i*173+f*(snow?44:25)+Mathf.Sin(f*7+i)*9+near,640);
                float y=pass?239-f*194:28+f*211;
                float opacity=Mathf.Sin(Mathf.PI*f)*(snow?.68f:.77f);
                if(y>100 && x>84 && x<605) opacity*=.36f;
                int tint=snow?0xdcecff:pass?0xffb453:i%3==0?0xffc6af:0xff766d;
                Bar(v,x,y,i%4==0?2:1,(i%4==0||!snow)?2:1,Hex(tint,opacity));
                if(!pass && !snow && i%4==0) Bar(v,x+2,y+Mathf.Round(Mathf.Sin(t*3+i)),1,1,Hex(tint,opacity));
            }
        }
    }
}
