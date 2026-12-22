using System;
using UnityEngine;

namespace Sleigh
{
    // The illustration, title and button skins are authored and saved in the scene.
    // Only player data and non-serialized event handlers are bound at runtime.
    public sealed class SpringFestivalTitleView : MonoBehaviour
    {
        [SerializeField] Hotspot[] buttons;
        [SerializeField] PixelLabel continueCaption;
        public bool IsReady => buttons != null && buttons.Length == 5 &&
            Array.TrueForAll(buttons, button => button) && continueCaption;

        public void SetAuthoredButtons(Hotspot[] value)
        {
            buttons = value;
            continueCaption = buttons[1].transform.parent.GetComponentInChildren<PixelLabel>(true);
        }

        public void Bind(Action start, Action resume, Action help, Action settings, Action ledger)
        {
            Action[] actions = { start, resume, help, settings, ledger };
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                var frame = (RectTransform)button.transform.parent;
                frame.gameObject.SetActive(true);
                // One clear primary firecracker, a jade resume scroll and
                // three compact lacquer keys. Refit legacy baked views too.
                var art = frame.GetComponentInChildren<FirecrackerButtonBackground>(true);
                var caption = frame.GetComponentInChildren<PixelLabel>(true);
                float w = i == 0 ? 194 : i == 1 ? 174 : 80;
                float h = i == 0 ? 32 : i == 1 ? 28 : 25;
                float cx = i < 2 ? 313 : i == 2 ? 228 : i == 3 ? 412 : 320;
                float cy = i == 0 ? 207 : i == 1 ? 247 : 289;
                frame.sizeDelta = art.rectTransform.sizeDelta = new Vector2(w, h);
                frame.anchoredPosition = new Vector2(cx, -cy);
                art.tier = i;
                float scale = i == 0 ? 1.5f : i == 1 ? 1.18f : 1;
                caption.fontScale = scale;
                caption.rectTransform.anchoredPosition = new Vector2(12, -Mathf.Round((h - 12 * scale) / 2));
                caption.rectTransform.sizeDelta = new Vector2(w - 24, h);
                caption.SetVerticesDirty();
                var hit = (RectTransform)button.transform;
                hit.sizeDelta = new Vector2(w + (i < 2 ? 24 : 0), h + 2);
                hit.anchoredPosition = new Vector2(i < 2 ? -4 : 0, 1);
                var action = actions[i];
                button.ClearBindings(); art.ResetInteraction();
                button.click = () => { SleighAudio.Instance?.Play("click"); action?.Invoke(); };
                button.enter = () => { art.SetHovered(true); SleighAudio.Instance?.Play("hover"); };
                button.exit = () => art.SetHovered(false);
                button.press = art.SetPressed;
            }
            continueCaption.Set("继续冒险");
        }
    }
}
