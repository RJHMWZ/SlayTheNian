using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Sleigh
{
    // One UGUI graphic and one texture per puppet, with a shared, point-sampled atlas.
    // The original Sprite stays on Image so authored sizes, pivots and hit regions survive.
    public sealed class PixelActorImage : Image
    {
        [Serializable] public sealed class Part { public int kind,x,y,w,h,ax,ay,u,v; }
        [Serializable] public sealed class Rig { public string id; public int width,height; public Part[] parts; }
        [Serializable] public sealed class Library { public Rig[] rigs; }
        enum Bone { Back, Feet, Toe, Body, Face, Crest, Hand, Other, Jaw }
        static Texture2D atlas;
        static readonly Dictionary<string,Rig> cuts = new Dictionary<string,Rig>();
        [NonSerialized] Rig rig;
        [SerializeField, HideInInspector] string actor;
        Vector2 neck;
        int tick, key;
        float delay;
        bool playing, quiet;
        ActorPose pose;
        public ActorState State { get; private set; }
        public ActorStyle Style { get; private set; }
        public override Texture mainTexture => EnsureBinding() ? atlas : base.mainTexture;
        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureBinding();
        }

        static bool LoadLibrary()
        {
            if (!atlas) atlas = Resources.Load<Texture2D>("Sleigh/Art/Festival/ActorJoints");
            if (cuts.Count == 0)
            {
                var data = Resources.Load<TextAsset>("Sleigh/ActorJoints");
                if (!data) return false;
                foreach (var entry in JsonUtility.FromJson<Library>(data.text).rigs) cuts.Add(entry.id, entry);
            }
            return atlas;
        }
        public static Rig FindRig(string id)
        {
            if (!LoadLibrary()) throw new InvalidOperationException("Missing actor joints");
            return cuts[id];
        }
        // A scene can be open while scripts or the atlas are reimported. Both
        // material and geometry must resolve the same texture without queuing
        // another canvas rebuild from inside a rebuild.
        bool EnsureBinding()
        {
            if (rig != null && atlas) return true;
            string id = actor;
            if (string.IsNullOrEmpty(id))
            {
                // Older open scenes predate the saved key. PixelUI.Sprite names
                // these objects "Claus:<animation>" or "Enemy:<animation>".
                string label = name;
                if (!label.StartsWith("Claus:", StringComparison.Ordinal) &&
                    !label.StartsWith("Enemy:", StringComparison.Ordinal)) return false;
                id = label.Substring(6);
            }
            if (!LoadLibrary() || !cuts.TryGetValue(id, out var found)) return false;
            if (rig != found) Attach(found, rectTransform.anchoredPosition.x);
            return true;
        }
        void Attach(Rig found, float phase)
        {
            rig = found; actor = found.id; Style = ActorPose.Style(actor);
            foreach (var part in rig.parts)
                if ((Bone)part.kind == Bone.Face) neck = new Vector2(part.ax, part.ay);
            delay = Mathf.Repeat(phase * .073f, 3.75f);
        }
        public void Bind(string id, float phase)
        {
            Attach(FindRig(id), phase);
            Relax();
            if (Application.isPlaying) Tick();
            SetAllDirty();
        }
        public void Relax()
        {
            playing = false; State = ActorState.Idle; tick = -1; key = -1;
            pose = default;
            SetVerticesDirty();
        }
        ActorPose contact;
        public void Recover(float p)
        {
            if (!playing || quiet) return;
            if (p == 0) contact = pose;
            pose = contact;
            float hold = (1-p)*(1-p);
            pose.chest*=hold; pose.lift*=hold; pose.nod*=hold;
            pose.reach*=hold; pose.raise*=hold; pose.wrist*=hold;
            pose.guard*=hold; pose.flick*=hold; pose.jaw*=hold;
            pose.step*=hold; pose.foot*=hold; pose.wing*=hold; pose.bow*=hold;
            SetVerticesDirty();
        }
        public void Show(ActorState next, float progress)
        {
            if (rig == null || (GameRoot.Instance && GameRoot.Instance.ReduceMotion)) return;
            int sample = Mathf.RoundToInt(Mathf.Clamp01(progress) * 16);
            if (playing && next == State && key == sample) return;
            playing = true; key = sample; State = next;
            pose = ActorPose.Sample(actor, next, sample / 16f, Time.unscaledTime + delay);
            SetVerticesDirty();
        }
        void Update() { if (Application.isPlaying && rig != null) Tick(); }
        void Tick()
        {
            bool reduce = GameRoot.Instance && GameRoot.Instance.ReduceMotion;
            if (quiet != reduce) { quiet = reduce; Relax(); }
            if (quiet || playing) return;
            int frame = Mathf.FloorToInt((Time.unscaledTime + delay) * 12);
            if (frame == tick) return;
            tick = frame;
            float t = tick / 12f;
            State = Mathf.Sin(6.2831853f * t / ActorPose.Rhythm(Style)) > 0 ? ActorState.Breathe : ActorState.Idle;
            pose = ActorPose.Sample(actor, State, 0, t);
            SetVerticesDirty();
        }

        struct Joint
        {
            public Vector2 anchor, delta;
            public float c,s;
            public Joint(Vector2 pivot, Vector2 shift, float angle)
            {
                anchor = pivot; delta = shift;
                c = Mathf.Cos(angle * Mathf.Deg2Rad); s = Mathf.Sin(angle * Mathf.Deg2Rad);
            }
            public Vector2 Map(Vector2 p)
            {
                var a = p - anchor;
                return anchor + delta + new Vector2(a.x*c-a.y*s, a.y*c+a.x*s);
            }
        }
        Vector2 offset, scale;
        Color32 tint;
        Vector3 Point(Vector2 p)
        {
            return new Vector3(offset.x + Mathf.Round(p.x*scale.x),offset.y - Mathf.Round(p.y*scale.y),0);
        }
        void Piece(VertexHelper vh, Joint j, float x,float y,float w,float h, float u,float v,float tw,float th)
        {
            int n = vh.currentVertCount;
            float u0=u/atlas.width, u1=(u+tw)/atlas.width, v0=1-v/atlas.height, v1=1-(v+th)/atlas.height;
            vh.AddVert(Point(j.Map(new Vector2(x,y))),tint,new Vector2(u0,v0));
            vh.AddVert(Point(j.Map(new Vector2(x+w,y))),tint,new Vector2(u1,v0));
            vh.AddVert(Point(j.Map(new Vector2(x+w,y+h))),tint,new Vector2(u1,v1));
            vh.AddVert(Point(j.Map(new Vector2(x,y+h))),tint,new Vector2(u0,v1));
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
        // Shut a pupil by folding its top and bottom rows towards its narrow centre.
        void Lid(VertexHelper vh,Joint j,Part face,int x,int y,int w,int h)
        {
            float u=face.u+x-face.x, v=face.v+y-face.y;
            Piece(vh,j,x,y,w,h,u,v+h,w,1);
            Piece(vh,j,x,y+h-2,w,1,u,v+h/2,w,1);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!EnsureBinding())
            {
                // An Image without a sprite draws a solid white rectangle.
                if (overrideSprite && overrideSprite.texture) base.OnPopulateMesh(vh);
                return;
            }
            var r = rectTransform.rect;
            scale = new Vector2(r.width/rig.width,r.height/rig.height);
            offset = new Vector2(Mathf.Round(r.xMin),Mathf.Round(r.yMax));
            tint = color;
            float sign = actor.EndsWith("idle", StringComparison.Ordinal) ? 1 : -1;
            bool beast = Style == ActorStyle.Beast, flying = Style == ActorStyle.Wing;
            var torso = new Joint(new Vector2(rig.width*.5f,rig.height*.83f),
                new Vector2(sign*pose.chest*.31f,-pose.lift*.37f), sign*(pose.chest*.55f+pose.bow*.38f));
            var head = new Joint(neck, torso.Map(neck)-neck+new Vector2(sign*pose.chest*.24f,-pose.lift*.37f),
                sign*(pose.nod*.65f+pose.bow*.4f));
            foreach (var b in rig.parts)
            {
                var pivot = new Vector2(b.ax,b.ay);
                var shift = torso.Map(pivot)-pivot;
                Joint joint;
                var kind=(Bone)b.kind;
                switch (kind)
                {
                    case Bone.Feet:
                    case Bone.Toe:
                        bool leading=(kind==Bone.Toe)==(sign>0);
                        joint=new Joint(pivot,leading ? new Vector2(sign*pose.foot*.67f,-pose.step*.71f) : Vector2.zero,0);
                        break;
                    case Bone.Face: joint=head; break;
                    case Bone.Crest:
                        joint=new Joint(pivot,head.Map(pivot)-pivot,sign*(pose.flick*(actor=="naughtylist" ? .66f : .27f)+pose.nod*.65f+pose.bow*.4f));
                        break;
                    case Bone.Back:
                        float tail = flying ? pose.wing*.78f : pose.flick*(beast ? .73f : .54f);
                        joint=new Joint(pivot,shift,tail); break;
                    case Bone.Hand:
                        float swing = Style == ActorStyle.Blade ? 1 : beast || flying ? .32f : .50f;
                        if (actor == "witch" || actor == "fruitcake" || actor == "toysoldier") swing = .28f;
                        if (actor == "naughtylist") swing = .72f;
                        if (actor == "rudolph_idle") swing = .2f;
                        joint=new Joint(pivot,shift+new Vector2(sign*pose.reach*Mathf.Min(.62f,swing),-pose.raise*Mathf.Min(.64f,swing)),sign*pose.wrist*swing);
                        break;
                    case Bone.Other:
                        joint=new Joint(pivot,shift+new Vector2(0,-pose.raise*.42f),
                            flying ? -pose.wing*.78f : sign*pose.guard*.48f); break;
                    case Bone.Jaw:
                        joint=new Joint(pivot,head.Map(pivot)-pivot+new Vector2(0,pose.jaw*.30f),sign*(pose.nod*.65f+pose.jaw*.87f));break;
                    default: joint=torso;break;
                }
                Piece(vh,joint,b.x,b.y,b.w,b.h,b.u,b.v,b.w,b.h);
                if (kind==Bone.Face && pose.blink)
                {
                    if (actor=="idle") { Lid(vh,head,b,54,34,8,7); Lid(vh,head,b,67,34,3,6); }
                    if (actor=="tinsel_idle") { Lid(vh,head,b,47,30,8,7); Lid(vh,head,b,60,31,3,5); }
                }
            }
        }
    }
}
