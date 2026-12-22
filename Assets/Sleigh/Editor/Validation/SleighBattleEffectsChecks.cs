#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Sleigh.Editor
{
    public static class SleighBattleEffectsChecks
    {
        static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("Battle effects: " + message); }
        static void VerifyCamera()
        {
            var lens = new CameraFeedbackSystem();
            var subject = new Vector2(510, 145);
            var pivot = new Vector2(320, -180);
            foreach (float scale in new[] { 1, 2, 2.5f, 3, 4 })
            foreach (CameraFeedbackSystem.Shot shot in Enum.GetValues(typeof(CameraFeedbackSystem.Shot)))
            {
                lens.Focus(shot, subject);
                for (int i = 0; i < 20; i++)
                {
                    lens.Step(1f / 60, scale, 1, 1, false);
                    Vector2 topLeft = (lens.Offset - pivot * lens.Zoom) * scale;
                    Require((topLeft - (Vector2)Vector2Int.RoundToInt(topLeft)).sqrMagnitude < .00001f,
                        "world origin is display-pixel aligned during " + shot);
                }
                if (shot != CameraFeedbackSystem.Shot.Home)
                {
                    bool wide = shot == CameraFeedbackSystem.Shot.Wide || shot == CameraFeedbackSystem.Shot.Release;
                    Require(wide ? lens.Zoom < 0 && Mathf.Abs(lens.Offset.x) < .01f : lens.Zoom > 0 && lens.Offset.x < 0,
                        "shot direction " + shot);
                }
                lens.Focus(CameraFeedbackSystem.Shot.Home);
                for (int i = 0; i < 60; i++) lens.Step(1f / 60, scale, 1, 1, false);
                Require(lens.Zoom == 0 && lens.Offset == Vector2.zero, "no accumulated camera drift");
            }
            foreach (float direction in new[] { -1f, 1f })
            {
                lens.Impact(8, .025f, direction);
                lens.Step(.016f, 2, 1, 1, false);
                Require(lens.Offset.x * direction >= 7, "directional impulse");
                lens.Step(.016f, 2, 1, 1, true);
                Require(lens.Zoom == 0 && lens.Offset == Vector2.zero, "reduced motion clears an active impulse");
            }
            var hit = new BattleCue("hit", new Unit(), 20) { frame = new Unit { Hp = 0 } };
            Require(CameraFeedbackSystem.LastBlow(new[] { hit, new BattleCue("death"), new BattleCue("victory") }) == 0 &&
                CameraFeedbackSystem.LastBlow(new[] { hit, new BattleCue("transform") }) == -1 &&
                CameraFeedbackSystem.LastBlow(new[] { hit, new BattleCue("charm"), new BattleCue("victory") }) == -1,
                "finishers require an actual lethal contact ending the battle");
            Debug.Log("CAMERA_FEEDBACK_PASS: shot direction, five display scales, return, finishing blow and reduced motion.");
        }

        static void VerifyElements(FestivalBattleEffects field, MethodInfo populate)
        {
            var fx = new CombatEffectSystem().Bind(field, false);
            var centre = new Vector2(430, 166);
            var lamp = new BattleCue("attack") { frame = new Unit { Id = "lights", Move = "zap" } };
            var snake = new BattleCue("attack") { frame = new Unit { Id = "viper", Move = "fangs" } };
            Require(CombatEffectSystem.AttackInk(lamp, null, null) == FestivalBattleEffects.Style.Lightning &&
                CombatEffectSystem.AttackInk(snake, null, null) == FestivalBattleEffects.Style.Venom &&
                CombatEffectSystem.DamageInk("candles") == FestivalBattleEffects.Style.Flame &&
                CombatEffectSystem.DamageInk("frostbite") == FestivalBattleEffects.Style.Frost,
                "element cues resolved independently of current status");
            fx.Footfall(new Vector2(430, 224), true);
            fx.Status(new BattleCue("debuff") { effectKey = "soggy" }, centre);
            fx.Status(new BattleCue("buff") { effectKey = "might" }, centre);
            Require(field.ActiveCount == 4, "impact, fissure and status accents can coexist");
            foreach (FestivalBattleEffects.Style style in Enum.GetValues(typeof(FestivalBattleEffects.Style)))
            foreach (bool travel in new[] { false, true })
            {
                fx.Clear();
                for (int i = 0; i < 32; i++)
                    fx.Play(style, new Vector2(55, 212), new Vector2(596, 99), travel);
                using (var mesh = new VertexHelper())
                {
                    for (int i = 0; i < 6; i++)
                    {
                        field.Advance(travel ? .019f : .045f);
                        populate.Invoke(field, new object[] { mesh });
                        Require(mesh.currentVertCount > 0 && mesh.currentVertCount < 65000, style + " full pool mesh budget");
                    }
                }
            }
            fx.Clear();
        }

        static void VerifyImpacts()
        {
            var hero = new Unit { IsPlayer = true };
            var foe = new Unit { Hp = 25, MaxHp = 42, Block = 4 };
            BattleCue Swing(int wave = -1) => new BattleCue("attack", hero, target: foe) { frame = hero, wave = wave };
            BattleCue Contact(int loss, int shield) => new BattleCue(loss == 0 ? "blocked" : "hit", foe, loss)
                { frame = foe.Snapshot(), absorbed = shield };
            var full = Contact(0, 5);
            foe.Block = 0;
            var partial = Contact(8, 4);
            var cues = new[] { Swing(), new BattleCue("ready"), full, Swing(), partial, new BattleCue("wrapBreak"),
                Swing(), Contact(9, 0), new BattleCue("turn"), Swing(), Contact(1, 0) };
            var fx = FestivalBattleEffects.Style.Pierce;
            var first = ImpactBeat.Read(cues, 0, default, fx, false);
            var middle = ImpactBeat.Read(cues, 3, first, fx, false);
            var final = ImpactBeat.Read(cues, 6, middle, fx, false);
            Require(first.blocked && !first.broken && first.contactIndex == 2 && first.absorbed == 5, "full block across an intervening ready cue");
            Require(middle.broken && !middle.blocked && middle.absorbed == 4 && middle.loss == 8, "partial block with a shield break");
            Require(middle.Pace < first.Pace && middle.Pitch > first.Pitch && final.final && final.heavy &&
                    final.Hold > middle.Hold && final.Pitch < middle.Pitch && final.nextIndex == -1, "cadence, final accent and turn boundary");
            var wave = new[] { Swing(0), full, Swing(0), partial, Swing(1), partial };
            first = ImpactBeat.Read(wave, 0, default, fx, false);
            middle = ImpactBeat.Read(wave, 2, first, fx, false);
            final = ImpactBeat.Read(wave, 4, middle, fx, false);
            Require(first.first && first.ContinueWave && !middle.first && middle.last && final.first && final.final,
                "area rows share one windup per wave");
            Debug.Log("IMPACT_BEAT_PASS: cadence, absorption, staggered waves, finisher and cue boundaries.");
        }
        [MenuItem("Sleigh/Verify Battle Effects")]
        public static void Verify()
        {
            var owner = new GameObject("Battle effect verification", typeof(RectTransform));
            owner.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var field = owner.AddComponent<FestivalBattleEffects>(); field.raycastTarget = false;
                var populate = typeof(FestivalBattleEffects).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
                var random = UnityEngine.Random.state;
                foreach (FestivalBattleEffects.Style style in Enum.GetValues(typeof(FestivalBattleEffects.Style)))
                {
                    foreach (bool flight in new[] { false, true })
                    {
                        field.ClearEffects(); field.Play(style, new Vector2(150, 180), new Vector2(450, 180), flight);
                        field.Advance(.06f);
                        using (var vertices = new VertexHelper())
                        {
                            populate.Invoke(field, new object[] { vertices });
                            var mesh = new Mesh(); vertices.FillMesh(mesh);
                            try
                            {
                                Require(mesh.vertexCount > 0 && mesh.vertexCount < 5000, style + " visible bounded geometry");
                                Require(mesh.vertices.All(v => v.x >= 4 && v.x <= 636 && v.y >= -239 && v.y <= -48), style + " keeps HUD and hand clear");
                            }
                            finally { UnityEngine.Object.DestroyImmediate(mesh); }
                        }
                        field.Advance(1); Require(field.ActiveCount == 0, style + " expires fully after a slow frame");
                    }
                }
                var centre = new Vector2(353, 185);
                for (int i = 0; i < 32; i++) field.Remains(centre, ActorStyle.Beast, true, 1);
                field.Advance(.36f);
                using (var vertices = new VertexHelper())
                {
                    populate.Invoke(field, new object[] { vertices });
                    Require(vertices.currentVertCount > 0 && vertices.currentVertCount < 65000, "simultaneous finales fit the mesh");
                }
                field.ClearEffects();
                field.Across(FestivalBattleEffects.Style.Sweep, new Vector2(200, 191), centre, .14f);
                field.Across(FestivalBattleEffects.Style.Blessing, new Vector2(242, 60), centre, .14f);
                field.Ward(centre, 1, true, false, 1); field.Ward(centre, -1, false, true, 1);
                field.Advance(.07f);
                Require(field.ActiveCount == 4, "sweeps, stars, shield formation and break can overlap");
                field.Advance(1); Require(field.ActiveCount == 0, "all accents release their slots");
                VerifyImpacts();
                VerifyCamera();
                VerifyElements(field, populate);
                Require(random.Equals(UnityEngine.Random.state), "effects cannot advance the random generator");
                for (int i = 0; i < 120; i++) field.Play(FestivalBattleEffects.Style.Slash, Vector2.zero, new Vector2(450, 180));
                Require(field.ActiveCount == 32, "rapid multi-hit effects stay in the fixed pool");
                using (var vertices = new VertexHelper())
                { populate.Invoke(field, new object[] { vertices }); Require(vertices.currentVertCount < 65000, "worst-case pool stays below 16-bit vertex budget"); }
                field.reduced = true; field.Advance(.01f); Require(field.ActiveCount == 0, "reduced motion clears existing effects");
                field.Play(FestivalBattleEffects.Style.Firecracker, Vector2.zero, Vector2.one);
                Require(field.ActiveCount == 0, "reduced motion blocks new effects");
                field.reduced = false; field.Play(FestivalBattleEffects.Style.Heal, Vector2.zero, Vector2.one);
                owner.SetActive(false); Require(field.ActiveCount == 0, "disabled fields release all effect state");
                Require(FestivalBattleEffects.ForGift("sock", "atk") != FestivalBattleEffects.ForGift("icicle", "atk")
                    && FestivalBattleEffects.ForGift("mitten", "skl") != FestivalBattleEffects.ForGift("fireplace", "skl"), "different card families have distinct feedback");
                Debug.Log("BATTLE_EFFECTS_CHECKS_PASS: all effect styles, geometry bounds, fixed pool, lifetime, random isolation and reduced motion.");
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }
    }
}
#endif
