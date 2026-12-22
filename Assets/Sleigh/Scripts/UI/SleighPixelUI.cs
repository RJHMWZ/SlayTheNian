using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sleigh
{
    public static class PixelUI
    {
        public static T Ensure<T>(Component owner) where T : Component
        { var component = owner.GetComponent<T>(); return component ? component : owner.gameObject.AddComponent<T>(); }
        public static readonly Color White = Hex(0xfff8ec), Gold = Hex(0xf6c94f), Muted = Hex(0xd0ad96), Pink = Hex(0xffa08f), Ice = Hex(0x7fd3ff), Green = Hex(0x7be08f), Red = Hex(0xe0443e), Panel = Hex(0x311d2e), Outline = Hex(0x211620);
        public static Color Hex(int c, float a = 1) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
        public static RectTransform Group(Transform parent, string name, float x = 0, float y = 0, float w = 640, float h = 360)
            => Acquire(parent, "Group", name, x, y, w, h);
        public static RectTransform Acquire(Transform parent, string kind, string name, float x = 0, float y = 0, float w = 640, float h = 360, GameObject prefab = null)
        {
            var r = PixelPoolBucket.On(parent).Take(kind, name, prefab);
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y); return r;
        }
        public static Image Rect(Transform p, float x, float y, float w, float h, Color c, bool raycast = false, string name = "Pixel")
        { var r = Acquire(p, "Rect", name, x, y, w, h); var im = PixelUI.Ensure<Image>(r); im.sprite = null; im.type = Image.Type.Simple; im.color = c; im.raycastTarget = raycast; return im; }
        public static Image Sprite(Transform p, string type, string anim, float x, float y, float scale = 1, bool originalPivot = true, float width = -1, float height = -1, bool portrait = false)
        {
            var f = DB.Frame(type, anim); var sp = DB.Sprite(type, anim); if (f == null || !sp) return null;
            float w = width > 0 ? width : f.width * scale, h = height > 0 ? height : f.height * scale;
            bool moving = !portrait && (type == "Claus" || type == "Enemy");
            var r = Acquire(p, moving ? "Articulated actor" : "Sprite", type + ":" + anim, x, y, w, h);
            if (originalPivot) r.pivot = new Vector2(f.pivotX, 1 - f.pivotY);
            var im = moving ? (Image)Ensure<PixelActorImage>(r) : Ensure<Image>(r);
            im.sprite = sp; im.type = Image.Type.Simple; im.color = f.tint == 0 ? Color.white : Hex(f.tint); im.raycastTarget = false;
            if (im is PixelActorImage body) body.Bind(anim, x);
            return im;
        }
        public static PixelLabel Label(Transform p, float x, float y, float w, string text, float scale = 1, Color? color = null, int align = 0, bool wrap = false)
        {
            text = Chinese.Text(text);
            var r = Acquire(p, "Label", "Text:" + (text ?? ""), x, y, w, 16 + PixelLabel.Lines(text, w, scale, wrap).Count * 12 * scale);
            var l = PixelUI.Ensure<PixelLabel>(r); l.text = text; l.fontScale = scale; l.color = color ?? White; l.align = align; l.wrap = wrap; l.shadow = true; l.outlined = false; l.lineGap = 0; l.numberInk = Color.clear; l.raycastTarget = false; l.SetVerticesDirty(); return l;
        }
        public static RectTransform PanelBox(Transform p, float x, float y, float w, float h, Color? trim = null)
        {
            var r = Acquire(p, "Panel", "Panel", x, y, w, h);
            FestivalInlay.Draw(r, FestivalInlay.Style.Panel, 0, 0, w, h, trim ?? Hex(0xe09852));
            return r;
        }
        public static Hotspot Hot(Transform p, float x, float y, float w, float h, Action click, Action enter = null, Action exit = null)
        {
            var r = Acquire(p, "Hotspot", "Hotspot", x, y, w, h);
            var im = PixelUI.Ensure<Image>(r); im.sprite = null; im.color = Color.clear; im.raycastTarget = true;
            var hsp = PixelUI.Ensure<Hotspot>(im); hsp.ClearBindings(); hsp.click = click; hsp.enter = enter; hsp.exit = exit; return hsp;
        }
        public static Hotspot Button(Transform p, float x, float y, float w, float h, string label, Action click, Color? c = null, bool enabled = true, float captionScale = 1)
        {
            var r = Acquire(p, "Button", "Button:" + label, x, y, w, h);
            var im = FestivalInlay.Draw(r, FestivalInlay.Style.Key, 0, 0, w, h, c ?? Hex(0x832c40));
            im.raycastTarget = true;
            float margin = w >= 80 ? 13 : 3;
            Label(r, margin, Mathf.Round((h - 12 * captionScale) / 2) - 1, w - margin * 2, label, captionScale, enabled ? White : Muted, 1);
            var hot = PixelUI.Ensure<Hotspot>(im); hot.ClearBindings(); hot.enabledAction = enabled; hot.click = () => { SleighAudio.Instance?.Play("click"); click?.Invoke(); };
            Color normal = im.color; if (!enabled) im.color = normal * new Color(.5f, .5f, .5f, 1);
            hot.enter = () => { if (enabled) { im.color = Color.Lerp(normal, Color.white, .18f); SleighAudio.Instance?.Play("hover"); } };
            hot.exit = () => { if (im && enabled) im.color = normal; };
            hot.press = held => { if (im && enabled) {
                r.anchoredPosition = new Vector2(x, -y - (held ? 1 : 0));
                im.color = held ? Color.Lerp(normal, Color.black, .18f) : hot.hovered ? Color.Lerp(normal, Color.white, .18f) : normal; } };
            return hot;
        }
        public static void Clear(Transform t)
        { if (t) PixelPoolBucket.On(t).ReleaseChildren(); }
        public static void Release(Component c)
        { if (!c) return; var slot = c.GetComponent<PixelPoolElement>(); if (slot) slot.Release(); else c.gameObject.SetActive(false); }
    }
}
