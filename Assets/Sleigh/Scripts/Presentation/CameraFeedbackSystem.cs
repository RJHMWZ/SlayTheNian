using UnityEngine;

namespace Sleigh
{
    // The authored combat plane is a 640 x 360 overlay, independent of the
    // orthographic camera. Only the world and the battlefield mesh follow it.
    public sealed class CameraFeedbackSystem
    {
        public enum Shot { Home, Light, Heavy, Skill, Wide, Entrance, Phase, FinalBlow, Release, Victory }
        static readonly Vector2 Pivot = new Vector2(320, -180);
        public Shot Current { get; private set; }
        public float Zoom { get; private set; }
        public Vector2 Offset { get; private set; }
        public float Parallax => Mathf.Clamp(Offset.x / 12, -1, 1);

        float goal, lens, hitZoom, kick, direction, age;
        Vector2 goalPan, pan;

        public void Focus(Shot shot, Vector2 centre = default)
        {
            Current = shot;
            switch (shot)
            {
                case Shot.Light: goal = .016f; break;
                case Shot.Heavy: goal = .044f; break;
                case Shot.Skill: goal = .037f; break;
                case Shot.Wide: goal = -.053f; break;
                case Shot.Entrance: goal = .068f; break;
                case Shot.Phase: goal = .075f; break;
                case Shot.FinalBlow: goal = .061f; break;
                case Shot.Release: goal = -.037f; break;
                case Shot.Victory: goal = .038f; break;
                default: goal = 0; break;
            }
            // Anchor zoom to the subject, allowing only a small pan. No lateral
            // bias on wide shots, including when a foe disappears mid-sweep.
            goalPan = goal <= 0 ? Vector2.zero : new Vector2(
                Mathf.Clamp((320 - centre.x) * goal * 1.33f, -12, 12),
                Mathf.Clamp((centre.y - 180) * goal, -4, 4));
        }
        public void Impact(float strength, float punch, float side)
        {
            if (strength >= kick * .65f)
            {
                age = 0;
                direction = Mathf.Sign(side);
                kick = Mathf.Clamp(Mathf.Max(strength, kick), 0, 10);
            }
            if (Current != Shot.Wide) hitZoom = Mathf.Max(hitZoom, Mathf.Clamp(punch, 0, .037f));
        }
        public void Reset()
        {
            Focus(Shot.Home);
            Zoom = lens = hitZoom = kick = age = 0;
            Offset = pan = Vector2.zero;
        }

        // Integrate unquantized values, then sample once at the display boundary.
        // Never feed the rounded position back into the spring.
        public void Step(float dt, float pixelsPerUnit, float motion, float shake, bool reduced)
        {
            if (reduced || motion <= 0) { Reset(); return; }
            if (Current == Shot.Home && kick == 0 && hitZoom == 0 && Zoom == 0 && Offset == Vector2.zero)
            {
                lens = 0;
                pan = Vector2.zero;
                return;
            }
            dt = Mathf.Max(0, dt);
            float response = Current == Shot.Home ? 12 : Current == Shot.Light ? 19 : 14;
            float blend = 1 - Mathf.Exp(-dt * response);
            lens = Mathf.Lerp(lens, goal, blend);
            pan = Vector2.Lerp(pan, goalPan, blend);
            float grid = Mathf.Max(.25f, pixelsPerUnit);
            // Step zoom by one output pixel across a quarter of the design width.
            // At 1080p this gives 1/480 increments with a fixed, centred rest frame.
            float steps = 160 * grid;
            Zoom = Mathf.Round((lens * motion + hitZoom * motion * shake) * steps) / steps;
            var drift = kick == 0 ? Vector2.zero : new Vector2(direction * Mathf.Cos(age * 65), .36f * Mathf.Sin(age * 49)) * (shake * kick);
            Vector2 origin = (pan + drift) * motion - Pivot * Zoom;
            origin.x = Mathf.Round(origin.x * grid) / grid;
            origin.y = Mathf.Round(origin.y * grid) / grid;
            Offset = origin + Pivot * Zoom;
            kick *= Mathf.Exp(-dt * 16); hitZoom *= Mathf.Exp(-dt * 14); age += dt;
            if (kick < .07f) kick = 0;
            if (hitZoom < .00025f) hitZoom = 0;
        }
        public void Apply(RectTransform world)
        {
            if (!world) return;
            world.anchoredPosition = Pivot + Offset;
            world.localScale = new Vector3(1 + Zoom, 1 + Zoom, 1);
        }

        public static int LastBlow(BattleCue[] events)
        {
            bool ending = false;
            for (int i = events.Length - 1; i >= 0; i--)
            {
                var cue = events[i];
                if (cue.kind == "victory" || cue.kind == "defeat") ending = true;
                if (!ending) continue;
                if (cue.kind == "transform" || cue.kind == "charm" || cue.kind == "flee") return -1;
                if (cue.kind == "hit" && cue.n > 0 && cue.frame != null && cue.frame.Hp <= 0) return i;
            }
            return -1;
        }
    }
}
