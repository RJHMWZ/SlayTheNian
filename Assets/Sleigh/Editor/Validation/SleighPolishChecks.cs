#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sleigh.Editor
{
    public static class SleighPolishChecks
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException("Presentation regression: " + message); }

        [MenuItem("Sleigh/Verify Interaction and Presentation")]
        public static void Verify()
        {
            var owner = new GameObject("Presentation regression fixture", typeof(RectTransform));
            owner.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var hot = owner.AddComponent<Hotspot>(); bool held = false; int clicks = 0;
                hot.press = value => held = value; hot.click = () => clicks++;
                var first = new PointerEventData(null) { pointerId = 1, button = PointerEventData.InputButton.Left };
                var second = new PointerEventData(null) { pointerId = 2, button = PointerEventData.InputButton.Left };
                hot.OnPointerDown(first); Require(held, "press feedback is immediate");
                hot.OnPointerUp(second); Require(held, "another finger cannot release the active press");
                // Ordinary MonoBehaviour lifecycle callbacks are not dispatched in Edit Mode.
                typeof(Hotspot).GetMethod("OnDisable", Private).Invoke(hot, null);
                Require(!held, "disabled controls release their visual state");
                hot.OnPointerDown(first); hot.OnBeginDrag(first); hot.OnPointerUp(first); hot.OnPointerClick(first);
                Require(clicks == 0, "drag release must not also click");
                hot.OnPointerDown(first); hot.OnPointerUp(first); hot.OnPointerClick(first);
                Require(clicks == 1 && !held, "a fresh touch clicks once after a drag");
                hot.enabledAction = false; hot.OnPointerEnter(first); hot.OnPointerDown(first); hot.OnPointerClick(first);
                Require(!held && !hot.hovered && clicks == 1, "disabled controls have no hover, press or click");

                var particles = owner.AddComponent<PixelParticleField>();
                particles.Burst(Vector2.zero, 2000, Color.white);
                Require(particles.ActiveCount == 768, "particle bursts stay within the fixed pool");
                particles.reduced = true;
                typeof(PixelParticleField).GetMethod("Update", Private).Invoke(particles, null);
                Require(particles.ActiveCount == 0, "reduced motion clears particles already in flight");
                particles.Burst(Vector2.zero, 10, Color.white);
                Require(particles.ActiveCount == 0, "reduced motion suppresses new particles");

                var rect = (RectTransform)owner.transform; rect.anchoredPosition = new Vector2(12, 24);
                var motion = owner.AddComponent<SleighMotion>(); motion.Configure(SleighMotion.Style.Float);
                rect.anchoredPosition += Vector2.up * 3; motion.reduceMotion = true;
                typeof(SleighMotion).GetMethod("LateUpdate", Private).Invoke(motion, null);
                Require(rect.anchoredPosition == new Vector2(12, 24), "reduced motion restores the resting position");
                Debug.Log("POLISH_REGRESSION_PASS: press lifecycle, touch ownership, drag/click separation, bounded particles and reduced-motion restoration.");
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        static void VerifyCardLayouts(GameRoot root)
        {
            var fixture = new GameObject("Card layout fixture", typeof(RectTransform));
            var full = typeof(GameRoot).GetMethod("FullCard", Private);
            var small = typeof(GameRoot).GetMethod("Card", Private);
            int samples = 0;
            try
            {
                foreach (var def in DB.All.gifts)
                {
                    var gift = new Gift { Id = def.id, Uid = -1 };
                    int versions = gift.CanUpgrade ? 2 : 1;
                    for (int level = 0; level < versions; level++)
                    {
                        gift.Upgrade = level == 1;
                        var card = (RectTransform)full.Invoke(root, new object[] { fixture.transform, gift, 0f, 0f, null });
                        var body = card.GetComponentsInChildren<PixelLabel>().Single(l => l.wrap);
                        var lines = PixelLabel.Lines(body.text, body.rectTransform.rect.width, body.fontScale, true);
                        float bottom = -body.rectTransform.anchoredPosition.y + lines.Count * (12 * body.fontScale + body.lineGap);
                        Require(bottom <= card.rect.height - 9 && !body.text.Contains("{"), def.id + " description fits its paper field");
                        Require(card.GetComponentsInChildren<Image>().Any(im => im.sprite && !im.raycastTarget),
                            def.id + " full illustration and non-interactive layers");
                        PixelUI.Release(card);
                        var compact = (RectTransform)small.Invoke(root, new object[] { fixture.transform, gift, 0f, 0f, 1f, null });
                        var cost = compact.Find("Gift cost");
                        Require(def.flags.Contains("u") || cost && cost.gameObject.activeSelf &&
                            cost.GetComponent<PixelLabel>().text == gift.Cost.ToString(), def.id + " displayed cost");
                        Require(compact.Find("Festival card illustration") && compact.sizeDelta == new Vector2(66, 88),
                            def.id + " compact artwork and input footprint");
                        PixelUI.Release(compact);
                        samples++;
                    }
                }
            }
            finally { UnityEngine.Object.Destroy(fixture); }
            var controls = (RectTransform)typeof(GameRoot).GetField("battleControls", Private).GetValue(root);
            var piles = controls.GetComponentsInChildren<FestivalInlay>().Where(i => i.style == FestivalInlay.Style.Pile).ToArray();
            Require(piles.Length == 3 && piles.Select(i => i.rank).Distinct().Count() == 3 &&
                piles.All(i => i.GetComponentInChildren<Hotspot>().click != null), "three independent deck browsers");
            Debug.Log("FESTIVAL_CARDS_PASS: " + samples + " compact and full card pairs, descriptions, artwork, costs and deck browsers.");
        }

        static void VerifyAudio(SleighAudio audio)
        {
            bool muted = audio.mute;
            float master = audio.master, sfx = audio.effectsVolume;
            var rng = UnityEngine.Random.state;
            try
            {
                audio.mute = true; audio.Apply();
                audio.mute = false; audio.master = .7f; audio.effectsVolume = 1; audio.Apply();
                foreach (var cue in new[] { "hover", "type", "seat", "draw", "pick", "discard", "pop",
                    "whiff", "whoosh", "windup", "blockHit", "shatter", "hurt", "crit" }) audio.Play(cue);
                var pool = audio.effectVoices;
                Require(pool.Skip(SleighAudio.MaxEffects).All(s => !s.isPlaying), "bounded voice pool");
                foreach (string id in new[] { "shatter", "hurt", "crit" })
                    Require(pool.Take(SleighAudio.MaxEffects).Any(s => s.clip && s.clip.name.StartsWith(id + "_")),
                        "impact priority for " + id);
                Require(rng.Equals(UnityEngine.Random.state), "audio must not consume global random values");
                var voice = pool.First(s => s.clip && s.clip.name.StartsWith("crit_"));
                float gain = voice.volume;
                audio.effectsVolume = .5f; audio.Apply();
                Require(gain > 0 && Mathf.Abs(voice.volume - gain * .5f) < .001f, "retain playing take gain on slider edit");
                audio.mute = true; audio.Apply();
                Require(pool.All(s => !s.isPlaying) && audio.musicSources.All(s => s.volume == 0), "silence on mute");
                Debug.Log("AUDIO_VOICES_PASS: priority, bounded voices, variation isolation, live gain and mute.");
            }
            finally
            {
                audio.master = master; audio.effectsVolume = sfx; audio.mute = muted; audio.Apply();
            }
        }

        // Runs only inside the existing isolated Play Mode smoke test, before ending turn one.
        public static void VerifyCombatInput(GameRoot root)
        {
            VerifyAudio(root.Stage.audioPlayer);
            VerifyCardLayouts(root);
            var hand = (RectTransform)typeof(GameRoot).GetField("handRoot", Private).GetValue(root);
            var playable = new List<Hotspot>();
            foreach (var gift in root.battle.Hand.Where(root.battle.Playable))
            {
                var card = hand.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Gift " + gift.Uid + ":"));
                if (card) playable.Add(card.GetComponentInChildren<Hotspot>());
            }
            Require(playable.Count >= 2, "smoke test requires two playable cards");
            foreach (var button in playable)
            {
                var illustration = button.transform.parent.Find("Festival card illustration");
                Require(illustration && illustration.GetComponent<Image>().sprite && !illustration.GetComponent<Image>().raycastTarget,
                    "Spring Festival card artwork is bound and never blocks card input");
            }
            var point = RectTransformUtility.WorldToScreenPoint(null, playable[0].transform.position);
            var first = new PointerEventData(EventSystem.current) { pointerId = 1, position = point };
            var second = new PointerEventData(EventSystem.current) { pointerId = 2, position = point + Vector2.right * 60 };
            var ghostField = typeof(GameRoot).GetField("dragGhost", Private);
            playable[0].beginDrag(first);
            var ghost = (RectTransform)ghostField.GetValue(root);
            Require(ghost && !ghost.GetComponent<CanvasGroup>().blocksRaycasts, "drag preview never intercepts a drop target");
            Vector2 original = ghost.anchoredPosition;
            var stage = root.Stage;
            var camera = stage.CameraFeedback;
            Vector3 ghostScreen = ghost.position;
            camera.Focus(CameraFeedbackSystem.Shot.Heavy, new Vector2(460, 160));
            camera.Impact(10, .037f, -1);
            camera.Step(.045f, stage.viewport.localScale.x, 1, 1, false);
            camera.Apply(stage.worldLayer);
            Require(stage.worldLayer.localScale.x > 1 && stage.battleEffects.transform.parent == stage.worldLayer
                && !stage.battleEffects.raycastTarget, "only actors and battlefield effects follow the combat lens");
            Require(Vector3.Distance(ghost.position, ghostScreen) < .01f &&
                Vector2.Distance(point, RectTransformUtility.WorldToScreenPoint(null, playable[0].transform.position)) < .01f,
                "a maximum impact cannot displace a dragged card or its input slot");
            playable[1].beginDrag(second); playable[1].drag(second); playable[1].endDrag(second);
            Require((RectTransform)ghostField.GetValue(root) == ghost && ghost.anchoredPosition == original,
                "another finger cannot move or discard an active drag");
            typeof(GameRoot).GetMethod("OnApplicationFocus", Private).Invoke(root, new object[] { false });
            Require(!(RectTransform)ghostField.GetValue(root) && typeof(GameRoot).GetField("selectedGift", Private).GetValue(root) == null,
                "losing focus clears drag and targeting state");

            // A rejected drop and an oversized hover must leave both the model and the input slots intact.
            var tickHand = typeof(GameRoot).GetMethod("TickHand", Private);
            int energy = root.battle.Energy;
            var beforeHand = root.battle.Hand.ToArray();
            foreach (var button in playable)
            {
                tickHand.Invoke(root, new object[] { 1f });
                var center = button.transform.position;
                button.enter();
                tickHand.Invoke(root, new object[] { 1f });
                Require(Vector3.Distance(center, button.transform.position) < .01f, "lifting a card never moves its hit slot");
                button.exit();
                var cancel = new PointerEventData(EventSystem.current)
                    { pointerId = 4, position = RectTransformUtility.WorldToScreenPoint(null, center) };
                button.beginDrag(cancel); button.endDrag(cancel);
                Require(root.battle.Hand.SequenceEqual(beforeHand) && root.battle.Energy == energy &&
                    !(RectTransform)ghostField.GetValue(root), "releasing over the hand cancels without spending");
            }
            tickHand.Invoke(root, new object[] { 1f });

            var targetMethod = typeof(GameRoot).GetMethod("TargetAt", Private);
            var targetAt = (Func<Vector2, Unit>)Delegate.CreateDelegate(typeof(Func<Vector2, Unit>), root, targetMethod);
            var actors = (System.Collections.IDictionary)typeof(GameRoot).GetField("actors", Private).GetValue(root);
            for (int x = 0; x < 640; x += 16)
                for (int y = 80; y < 260; y += 20)
                {
                    var pointInGame = new Vector2(x, y);
                    var expected = root.battle.Foes().Where(u => !u.Pending).LastOrDefault(u =>
                    {
                        var actor = actors[u]; if (actor == null) return false;
                        var type = actor.GetType(); float actorX = (float)type.GetField("x").GetValue(actor);
                        float width = (float)type.GetProperty("Width").GetValue(actor), height = (float)type.GetProperty("Height").GetValue(actor);
                        return Mathf.Abs(x - actorX) < Mathf.Max(32, width / 2) && y >= 220 - height && y <= 253;
                    });
                    Require(targetAt(pointInGame) == expected, "optimized target selection preserves the original hit regions and priority");
                }
            targetAt(new Vector2(450, 180));
            camera.Reset();
            camera.Apply(stage.worldLayer);
            Debug.Log("CAMERA_INPUT_PASS: full impulse during drag, fixed hit slots and target regions, shared world and effect plane.");
            // Some Unity Mono builds return zero even with a known allocation.
            long start = GC.GetAllocatedBytesForCurrentThread();
            var control = new byte[65536];
            bool supported = GC.GetAllocatedBytesForCurrentThread() - start >= control.Length;
            GC.KeepAlive(control);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) targetAt(new Vector2(450, 180));
            if (supported)
                Require(GC.GetAllocatedBytesForCurrentThread() == before, "target lookup allocates no managed memory");
            else
                Debug.Log("TARGET_GC_UNVERIFIED: thread allocation counter did not detect the control. Check Profiler GC.Alloc samples.");
            Debug.Log("POLISH_COMBAT_INPUT_PASS: multi-touch drag isolation, focus cleanup and equivalent hit regions.");
        }
    }
}
#endif
