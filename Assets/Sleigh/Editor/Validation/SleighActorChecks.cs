#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sleigh.Editor
{
    public static class SleighActorChecks
    {
        static void Require(bool ok, string reason)
        {
            if (!ok) throw new InvalidOperationException("Actor motion: " + reason);
        }

        [MenuItem("Sleigh/Verify Actor Motion")]
        public static void Verify()
        {
            DB.Load();
            var owner = new GameObject("Actor probe", typeof(RectTransform));
            owner.hideFlags = HideFlags.HideAndDontSave;
            var render = typeof(PixelActorImage).GetMethod("OnPopulateMesh",
                BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
            var mesh = new Mesh();
            int forms=0, poses=0, maxVertices=0;
            try
            {
                // Simulate a title already open when the serialized actor key
                // was introduced. There is no runtime Bind call on these images.
                foreach (string label in new[] { "Claus:idle", "Enemy:santa", "Unbound" })
                {
                    var child = new GameObject(label, typeof(RectTransform));
                    child.transform.SetParent(owner.transform, false);
                    var image = child.AddComponent<PixelActorImage>();
                    using (var vertices = new VertexHelper())
                    {
                        render.Invoke(image, new object[] { vertices });
                        if (label == "Unbound")
                            Require(vertices.currentVertCount == 0, "unbound image must not render a white quad");
                        else
                            Require(image.mainTexture == Resources.Load<Texture2D>("Sleigh/Art/Festival/ActorJoints") &&
                                vertices.currentVertCount > 4, label + " restored from open scene");
                    }
                }
                var ids = new[] { "idle","rudolph_idle","tinsel_idle" }.Concat(DB.All.enemies.Select(e=>e.id));
                foreach (string id in ids)
                {
                    PixelUI.Clear(owner.transform);
                    string type = id.EndsWith("idle",StringComparison.Ordinal) ? "Claus" : "Enemy";
                    var body = (PixelActorImage)PixelUI.Sprite(owner.transform,type,id,100,226);
                    var frame = DB.Frame(type,id);
                    var rig = PixelActorImage.FindRig(id);
                    var tex = body.mainTexture;
                    Require(tex && tex.filterMode == FilterMode.Point && !body.raycastTarget,id + " pixel sampling and input");
                    Require(rig.width == frame.width && rig.height == frame.height, id + " dimensions");
                    Require(rig.parts.Length >= 4 && rig.parts.Any(b=>b.kind==3) && rig.parts.Any(b=>b.kind==4),id + " neck and chest");
                    foreach(var part in rig.parts)
                    {
                        Require(part.x >= 0 && part.y >= 0 && part.x+part.w <= rig.width && part.y+part.h <= rig.height,id+" source");
                        Require(part.u > 0 && part.v > 0 && part.u+part.w < tex.width && part.v+part.h < tex.height,id+" atlas");
                    }
                    using (var v = new VertexHelper())
                    {
                        body.Relax();
                        render.Invoke(body,new object[]{v}); v.FillMesh(mesh);
                        var rest = mesh.vertices;
                        foreach (ActorState state in Enum.GetValues(typeof(ActorState)))
                        {
                            bool articulated=false;
                            foreach(float time in new[]{ .25f, .5f, .8f, 1f })
                            {
                                body.Show(state,time);
                                render.Invoke(body,new object[]{v}); v.FillMesh(mesh);
                                maxVertices=Math.Max(maxVertices,v.currentVertCount);
                                Require(v.currentVertCount >= rig.parts.Length*4 && v.currentVertCount <= 60,id+" mesh budget");
                                var points=mesh.vertices;
                                var drift=points[0]-rest[0];
                                for(int i=0;i<rest.Length;i++)
                                {
                                    var delta=points[i]-rest[i];
                                    Require(delta.sqrMagnitude<100*100,id+" joint range "+state);
                                    if ((delta-drift).sqrMagnitude>=1) articulated=true;
                                }
                            }
                            // Idle can be sampled at a zero crossing in Edit mode.
                            if (state != ActorState.Idle && state != ActorState.Breathe)
                                Require(articulated,id+" articulated "+state);
                            poses++;
                        }
                        body.Relax(); render.Invoke(body,new object[]{v}); v.FillMesh(mesh);
                        Require(mesh.vertices.SequenceEqual(rest),id+" pooled reset");
                        var t=ActorPose.Rhythm(body.Style);
                        var up=ActorPose.Sample(id,ActorState.Breathe,.5f,t*.25f);
                        var down=ActorPose.Sample(id,ActorState.Idle,.5f,t*.75f);
                        Require(up.lift!=down.lift || up.nod!=down.nod || up.jaw!=down.jaw,id+" idle cycle");
                    }
                    forms++;
                }
                Require(forms==DB.All.enemies.Length+3,"full roster");
                Debug.Log("ACTOR_MOTION_PASS: "+forms+" forms, "+poses+" states, max "+maxVertices+" vertices per body");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); UnityEngine.Object.DestroyImmediate(owner); }
        }
    }
}
#endif
