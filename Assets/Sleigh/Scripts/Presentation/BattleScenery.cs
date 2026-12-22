using UnityEngine;
using UnityEngine.UI;
using static Sleigh.PixelUI;

namespace Sleigh
{
    // One point-sampled 640x360 texture. Use full-pixel cuts at real depth boundaries
    // to keep the actors' paving still while distant and near surfaces travel separately.
    public sealed class BattleScenery : BaseMeshEffect
    {
        public enum Location { Courtyard, SnowQuay, YearPass, Nian }
        public Location Place { get; private set; }
        public bool AtGate => Place == Location.YearPass || Place == Location.Nian;
        public int NearShift { get; private set; }
        public int MidShift { get; private set; }
        public int FarShift { get; private set; }
        public float Eclipse { get; private set; }
        int ripple;
        float gaze, focus, kick, lensBias;
        public void CameraPan(float pan) => lensBias = pan * .38f;
        BattleWeather weather;

        public static Location Select(int night, bool boss)
        {
            if (boss) return Location.Nian;
            return night >= 16 ? Location.YearPass : night >= 8 ? Location.SnowQuay : Location.Courtyard;
        }
        public static string Plate(Location place) => place == Location.Courtyard ? "FestivalBattleBackground"
            : place == Location.SnowQuay ? "SnowQuay" : "YearPass";

        public static BattleScenery Mount(RectTransform bg, int night, bool boss)
        {
            Location place = Select(night, boss);
            string name = Plate(place);
            var image = Ensure<Image>(Acquire(bg, "Battle landscape", name, 0, 0, 640, 360));
            image.sprite = Resources.Load<Sprite>("Sleigh/Art/Backgrounds/" + name);
            if (!image.sprite) throw new System.InvalidOperationException("Missing battle art " + name);
            image.raycastTarget = false;
            image.type = Image.Type.Simple;
            image.color = Color.white;
            var stage = Ensure<BattleScenery>(image);
            stage.Place = place;
            stage.focus = stage.gaze = stage.kick = stage.lensBias = 0;
            stage.Eclipse = 0;
            stage.Pose(0, true);
            image.SetVerticesDirty();
            stage.weather = Ensure<BattleWeather>(Acquire(bg, "Court scenery", "Moving air and edge foliage"));
            stage.weather.Attach(stage);
            stage.AlignFloor(bg);
            return stage;
        }

        // The backdrop fills the display while combatants fit the safe area. Anchor
        // their common standing line even when the two scales differ.
        public void AlignFloor(RectTransform bg)
        {
            float cover = Mathf.Max(1, bg.localScale.y);
            float dy = Mathf.Clamp(226 - (226 + bg.anchoredPosition.y) / cover, 0, 46);
            var position = new Vector2(0, Mathf.Round(dy));
            graphic.rectTransform.anchoredPosition = position;
            if (weather)
            {
                weather.rectTransform.anchoredPosition = position;
                weather.SetVerticesDirty();
            }
        }

        public void LookAt(float x) => gaze = Mathf.Clamp((320 - x) / 265, -1, 1);
        public void SetEclipse(float phase)
        {
            Eclipse = Mathf.Clamp01(phase);
            if (weather) weather.SetVerticesDirty();
        }
        public void Strike(float sign, float strength) => kick = sign * Mathf.Clamp01(strength);
        public void Pose(float time, bool still)
        {
            if (still) kick = focus = 0;
            float sway = still ? 0 : .46f * Mathf.Sin(time * .57f) + .19f * Mathf.Sin(time * .91f);
            float travel = Mathf.Clamp(sway + focus + kick + (still ? 0 : lensBias), -1.5f, 1.5f);
            NearShift = Mathf.RoundToInt(travel * 5);
            int mid = Mathf.RoundToInt(travel * 2.25f), far = Mathf.RoundToInt(travel * .8f);
            int water = Place == Location.SnowQuay && !still ? Mathf.FloorToInt(time * 6) : 0;
            if (mid == MidShift && far == FarShift && ripple == water) return;
            MidShift = mid; FarShift = far; ripple = water;
            graphic.SetVerticesDirty();
        }
        public void Advance(float dt)
        {
            focus += (gaze - focus) * (1 - Mathf.Exp(-4 * dt));
            kick *= Mathf.Exp(-6 * dt);
        }

        // The source gutter around each roof is wider than the maximum relative travel.
        // The near edges use clamped UVs to avoid revealing the canvas at full displacement.
        static void Slice(VertexHelper v, int l, int t, int r, int b, int dx, Color32 ink, int bottomRow = -1)
        {
            int i = v.currentVertCount;
            float u = (l-dx)/640f, u1 = (r-dx)/640f, top = 1-t/360f, bottom = 1-(bottomRow < 0 ? b : bottomRow)/360f;
            v.AddVert(new Vector3(l,-t),ink,new Vector2(u,top));
            v.AddVert(new Vector3(r,-t),ink,new Vector2(u1,top));
            v.AddVert(new Vector3(r,-b),ink,new Vector2(u1,bottom));
            v.AddVert(new Vector3(l,-b),ink,new Vector2(u,bottom));
            v.AddTriangle(i,i+1,i+2); v.AddTriangle(i,i+2,i+3);
        }
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            vh.Clear();
            bool snow = Place == Location.SnowQuay;
            Color32 ink = Hex(Place == Location.Nian ? 0xc68898 : AtGate ? 0xc3aab9 : snow ? 0xb9c6e1 : 0xc4adbb);
            int horizon = snow ? 165 : AtGate ? 185 : 149;
            Slice(vh,0,0,640,horizon,FarShift,ink);
            if (snow)
            {
                Slice(vh,0,0,91,118,MidShift,ink);
                Slice(vh,534,0,640,117,MidShift,ink);
                Slice(vh,0,165,640,172,MidShift,ink);
                for (int y=172; y<200; y+=2)
                {
                    int shift = Mathf.RoundToInt(Mathf.Sin(ripple*.49f + y*2.31f) * (y%6 == 0 ? 2 : 1));
                    Slice(vh,0,y,640,y+2,MidShift+shift,ink);
                }
            }
            else
            {
                if (AtGate)
                {
                    Slice(vh,0,0,47,horizon,MidShift,ink);
                    Slice(vh,593,0,640,horizon,MidShift,ink);
                    Slice(vh,139,98,317,horizon,MidShift,ink);
                }
                else
                {
                    Slice(vh,0,0,48,horizon,MidShift,ink);
                    Slice(vh,591,0,640,horizon,MidShift,ink);
                    Slice(vh,244,85,396,horizon,MidShift,ink);
                }
                Slice(vh,0,horizon,640,AtGate?220:211,MidShift,ink);
            }
            int ground = snow ? 200 : AtGate ? 220 : 211;
            Slice(vh,0,ground,640,360,0,ink);
            // Reflect the last rows of paving into the overscan area on tall screens.
            Slice(vh,0,360,640,406,0,ink,314);
        }
    }
}
