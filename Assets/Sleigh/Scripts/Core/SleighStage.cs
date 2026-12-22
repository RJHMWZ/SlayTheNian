using System;
using UnityEngine;
using UnityEngine.UI;

namespace Sleigh
{
    public sealed partial class SleighStage : MonoBehaviour
    {
        [Serializable] public class View { public string name; public RectTransform background, world, ui; }
        public Canvas canvas;
        public Camera pixelCamera;
        public RectTransform viewport, backgroundLayer, worldLayer, uiLayer, effectLayer, popupLayer, effectPool, popupPool, snowRoot;
        public View[] views;
        public RectTransform[] snowParticles;
        public PixelParticleField particles;
        public FestivalBattleEffects battleEffects;
        public Image flashOverlay, transitionOverlay;
        public PixelIrisTransition irisTransition;
        [SerializeField, Min(.05f)] float irisCloseSeconds = .38f, irisOpenSeconds = .46f;
        [SerializeField, Range(0, 1), Tooltip("Screen shake strength. Set to 1 to restore the original presentation.")]
        float screenShakeIntensity = .75f;
        [SerializeField, Range(0, 1), Tooltip("Full-screen flash strength. Set to 1 to restore the original presentation.")]
        float screenFlashIntensity = .8f;
        enum IrisPhase { Idle, Closing, Covered, PreparingOpening, Opening }
        IrisPhase irisPhase;
        Action navigateAtCover;
        float irisElapsed;
        bool irisReduced;
        public bool IsTransitioning => irisPhase != IrisPhase.Idle;
        public SleighAudio audioPlayer;
        public Material[] actorFlashMaterials;
        public RectTransform arrowRoot, bannerRoot, bubbleRoot, lowHealthRoot;
        public Image[] arrowDots;
        public Image reactionIcon;
        public PixelLabel bannerTitle, bannerSubtitle, bubbleText;
        public int bakeVersion;
        float flashAlpha, flashFade = 5, transitionAlpha, shake, punch;
        Color flashColor;
        float impactAge, impactDirection, framing, desiredFrame;
        public void FrameBattle(float zoom)
        {
            float weight = GameRoot.Instance ? GameRoot.Instance.ShakeScale : 1;
            desiredFrame = Mathf.Clamp(zoom, -.055f, .06f) * weight;
        }
        void ApplyBattleCamera(float zoom, Vector2 offset)
        {
            // Actor plane and local effects share one transform. Input, cards,
            // target hotspots, text and the full-screen overlays stay in screen space.
            Vector3 scale = Vector3.one * (1 + zoom);
            var pivot = new Vector2(320, -180);
            worldLayer.anchoredPosition = pivot + offset;
            worldLayer.localScale = scale;
            if (battleEffects)
            {
                battleEffects.rectTransform.anchoredPosition = offset - pivot * zoom;
                battleEffects.rectTransform.localScale = scale;
            }
        }
        public View Show(string name)
        {
            View selected = null;
            foreach (var v in views)
            { bool active = v.name == name; v.background.gameObject.SetActive(active); v.world.gameObject.SetActive(active); v.ui.gameObject.SetActive(active); if (active) selected = v; }
            if (selected == null) throw new InvalidOperationException("Scene has no baked view: " + name);
            if (snowRoot) snowRoot.gameObject.SetActive(false);
            if (particles) particles.ClearParticles(); shake = punch = flashAlpha = 0;
            if (battleEffects) battleEffects.ClearEffects();
            if (arrowRoot) arrowRoot.gameObject.SetActive(false); if (reactionIcon) reactionIcon.gameObject.SetActive(false);
            if (bannerRoot) bannerRoot.gameObject.SetActive(false); if (bubbleRoot) bubbleRoot.gameObject.SetActive(false); if (lowHealthRoot) lowHealthRoot.gameObject.SetActive(false);
            framing = desiredFrame = 0; ApplyBattleCamera(0, Vector2.zero);
            return selected;
        }
        public void Flash(Color color, float alpha = .2f, float seconds = .2f)
        { flashColor = color; flashAlpha = Mathf.Clamp01(alpha) * screenFlashIntensity * (GameRoot.Instance ? GameRoot.Instance.FlashScale : 1); flashFade = flashAlpha / Mathf.Max(.01f, seconds); }
        public void Impact(float strength, float zoom = .025f, float direction = 1)
        {
            float weight = screenShakeIntensity * (GameRoot.Instance ? GameRoot.Instance.ShakeScale : 1);
            impactAge = 0; impactDirection = direction;
            shake = Mathf.Max(shake, strength * weight); punch = Mathf.Max(punch, zoom * weight);
        }
        public void Transition() { if (Application.isPlaying && !IsTransitioning) transitionAlpha = .85f; }

        public bool Navigate(Action next)
        {
            if (IsTransitioning || next == null) return false;
            if (!irisTransition) { next(); return true; }
            navigateAtCover = next; irisElapsed = 0; irisPhase = IrisPhase.Closing;
            irisReduced = GameRoot.Instance && GameRoot.Instance.ReduceMotion;
            transitionAlpha = 0;
            if (transitionOverlay) { transitionOverlay.color = Color.clear; transitionOverlay.raycastTarget = false; }
            irisTransition.transform.SetAsLastSibling();
            irisTransition.raycastTarget = true;
            irisTransition.SetReveal(1, irisReduced);
            return true;
        }

        void TickIris(float dt)
        {
            if (!IsTransitioning) return;
            if (irisPhase == IrisPhase.PreparingOpening)
            {
                // Discard the screen-build frame's delta, including its deferred Canvas rebuild.
                irisPhase = IrisPhase.Opening; irisElapsed = 0;
                return;
            }
            irisElapsed += irisPhase == IrisPhase.Opening ? Mathf.Min(dt, 1f / 30) : dt;
            if (irisPhase == IrisPhase.Closing)
            {
                float p = Mathf.Clamp01(irisElapsed / (irisReduced ? .12f : irisCloseSeconds));
                irisTransition.SetReveal(1 - Mathf.SmoothStep(0, 1, p), irisReduced);
                if (p >= 1) { irisPhase = IrisPhase.Covered; irisElapsed = 0; }
            }
            else if (irisPhase == IrisPhase.Covered && irisElapsed >= .06f)
            {
                // The callback runs on a later frame, after a fully covered frame.
                var next = navigateAtCover; navigateAtCover = null;
                irisPhase = IrisPhase.PreparingOpening; irisElapsed = 0;
                try { next?.Invoke(); }
                catch (Exception ex) { Debug.LogException(ex, this); }
            }
            else if (irisPhase == IrisPhase.Opening)
            {
                float p = Mathf.Clamp01(irisElapsed / (irisReduced ? .12f : irisOpenSeconds));
                irisTransition.SetReveal(Mathf.SmoothStep(0, 1, p), irisReduced);
                if (p >= 1) ResetIris();
            }
        }

        void ResetIris()
        {
            irisPhase = IrisPhase.Idle; navigateAtCover = null; irisElapsed = 0;
            if (irisTransition) { irisTransition.SetReveal(1); irisTransition.raycastTarget = false; }
        }
        void OnDisable() { ResetIris(); }
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            TickIris(dt);
            bool reduced = GameRoot.Instance && GameRoot.Instance.ReduceMotion;
            if (particles) particles.reduced = reduced;
            if (battleEffects) battleEffects.reduced = reduced;
            flashAlpha = Mathf.Max(0, flashAlpha - dt * flashFade); transitionAlpha = Mathf.Max(0, transitionAlpha - dt * 5);
            if (flashOverlay) flashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, reduced ? 0 : flashAlpha);
            if (transitionOverlay) { transitionOverlay.color = new Color(0, 0, 0, transitionAlpha); transitionOverlay.raycastTarget = transitionAlpha > .12f; }
            shake = shake < .1f ? 0 : shake * Mathf.Exp(-15 * dt);
            punch = punch < .001f ? 0 : punch * Mathf.Exp(-12 * dt);
            if (worldLayer)
            {
                framing = reduced ? 0 : Mathf.Lerp(framing, desiredFrame, 1 - Mathf.Exp(-14 * dt));
                if (Mathf.Abs(framing) < .0005f && desiredFrame == 0) framing = 0;
                var offset = new Vector2(Mathf.Round(impactDirection * Mathf.Cos(impactAge * 67) * shake),
                    Mathf.Round(Mathf.Sin(impactAge * 52) * shake * .37f));
                ApplyBattleCamera(reduced ? 0 : framing + punch, reduced ? Vector2.zero : offset);
                impactAge += dt;
            }
        }
    }
}
