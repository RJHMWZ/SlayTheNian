using System;
using UnityEngine;
using UnityEngine.UI;

namespace Sleigh
{
    [DisallowMultipleComponent]
    public sealed class PixelPoolElement : MonoBehaviour
    {
        [SerializeField] string kind;
        [NonSerialized] public bool inUse;
        [NonSerialized] public int generation;
        public string Kind { get => kind; set => kind = value; }
        public void ResetForUse()
        {
            generation++; inUse = true;
            var rect = (RectTransform)transform;
            rect.localRotation = Quaternion.identity; rect.localScale = Vector3.one;
            if (TryGetComponent(out CanvasGroup cg)) { cg.alpha = 1; cg.blocksRaycasts = true; cg.interactable = true; }
            if (TryGetComponent(out Hotspot hot)) hot.ClearBindings();
            if (TryGetComponent(out SleighMotion motion)) motion.ResetMotion();
            if (generation == 1 && TryGetComponent(out PixelPoolBucket bucket)) bucket.ReleaseChildren();
            gameObject.SetActive(true);
        }
        public void Release()
        {
            // Baked objects have generation zero. A returned subtree is already clean.
            if (!inUse && generation != 0 && !gameObject.activeSelf) return;
            generation++; inUse = false;
            if (TryGetComponent(out Hotspot hot)) hot.ClearBindings();
            if (TryGetComponent(out PixelPoolBucket bucket)) bucket.ReleaseChildren();
            gameObject.SetActive(false);
        }
    }
}
