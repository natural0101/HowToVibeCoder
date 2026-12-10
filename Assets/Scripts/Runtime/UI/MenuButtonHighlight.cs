using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HowToVibeCoder.UI
{
    public class MenuButtonHighlight : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        ISelectHandler, IDeselectHandler
    {
        Color background, foreground, hoverBg, hoverFg;
        float restTextX;
        float hoverShiftX;
        bool indieJuiceMode;
        float baseTiltZ;
        Vector3 baseScale = Vector3.one;
        Vector2 baseAnchoredPos;
        bool hasBasePos;
        bool allowPosOffset;

        bool _hovered;
        bool _pressed;
        float _currentTiltZ;
        float _currentTextX;

        Text label;
        Image img;
        RectTransform rt;
        Button btn;

        private bool IsInteractable => btn == null || btn.IsInteractable();
        private bool UsesNativeTint => indieJuiceMode && btn && btn.transition == Selectable.Transition.ColorTint;

        public void ConfigureCalm(Color bg, Color fg)
        {
            indieJuiceMode = false;
            background = bg;
            foreground = fg;
            hoverBg = bg.a < .01f ? new Color(0.75f, 0.64f, 0.43f, .14f) : Color.Lerp(bg, ShellTheme.Brass, .22f);
            hoverFg = fg;
            hoverShiftX = 0f;
            rt = GetComponent<RectTransform>();
            if (rt) { rt.localRotation = Quaternion.identity; rt.localScale = Vector3.one; }
            img = GetComponent<Image>();
            label = GetComponentInChildren<Text>();
            btn = GetComponent<Button>();
            if (btn) btn.transition = Selectable.Transition.None;
            if (img) img.color = background;
            if (label) label.color = foreground;
        }

        public void Configure(Color bg, Color fg, bool frameless = false)
        {
            indieJuiceMode = false;
            background = bg;
            foreground = fg;
            hoverBg = frameless ? new Color(0.91f, 0.76f, 0.51f, 0.10f) : new Color32(246, 212, 152, 255);
            hoverFg = frameless ? new Color32(242, 206, 138, 255) : Color.black;
            hoverShiftX = frameless ? 8f : 0f;
            img = GetComponent<Image>();
            label = GetComponentInChildren<Text>();
            if (label != null)
            {
                restTextX = label.rectTransform.anchoredPosition.x;
                _currentTextX = restTextX;
            }
            btn = GetComponent<Button>();
            if (btn != null) btn.transition = Selectable.Transition.None;
        }

        public void ConfigureIndieJuice(float tiltDegrees = 0f)
        {
            indieJuiceMode = true;
            baseTiltZ = tiltDegrees;
            _currentTiltZ = tiltDegrees;
            rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                baseScale = rt.localScale;
                baseAnchoredPos = rt.anchoredPosition;
                hasBasePos = true;
                allowPosOffset = transform.parent == null || transform.parent.GetComponent<LayoutGroup>() == null;
                rt.localRotation = Quaternion.Euler(0f, 0f, baseTiltZ);
            }
            btn = GetComponent<Button>();
            if (btn != null) btn.transition = Selectable.Transition.None;
        }

        private void OnDisable()
        {
            _hovered = false;
            _pressed = false;
            if (UsesNativeTint) return;
            if (indieJuiceMode && rt != null)
            {
                rt.localScale = baseScale;
                _currentTiltZ = baseTiltZ;
                rt.localRotation = Quaternion.Euler(0f, 0f, baseTiltZ);
                if (hasBasePos && allowPosOffset)
                    rt.anchoredPosition = baseAnchoredPos;
            }
            else
            {
                if (img != null) img.color = background;
                if (label != null)
                {
                    label.color = foreground;
                    if (hoverShiftX > 0.01f)
                    {
                        _currentTextX = restTextX;
                        var p = label.rectTransform.anchoredPosition;
                        p.x = restTextX;
                        label.rectTransform.anchoredPosition = p;
                    }
                }
            }
        }

        private void Update()
        {
            // Dense panels use the Button's fade instead of moving the sticker or its hit area.
            if (UsesNativeTint) return;
            float dt = Mathf.Clamp(GameStateManager.UnscaledStep, 0.001f, 0.05f);
            float t = 1f - Mathf.Exp(-18f * dt);

            bool activeHover = _hovered && IsInteractable;
            bool activePress = _pressed && IsInteractable;

            if (indieJuiceMode)
            {
                if (rt == null) return;

                Vector3 targetScale = activePress
                    ? baseScale * 0.955f
                    : (activeHover ? baseScale * 1.045f : baseScale);
                float targetTilt = activePress
                    ? baseTiltZ
                    : (activeHover ? (baseTiltZ >= 0f ? baseTiltZ + 1.35f : baseTiltZ - 1.35f) : baseTiltZ);

                rt.localScale = Vector3.Lerp(rt.localScale, targetScale, t);
                _currentTiltZ = Mathf.Lerp(_currentTiltZ, targetTilt, t);
                rt.localRotation = Quaternion.Euler(0f, 0f, _currentTiltZ);

                if (hasBasePos && allowPosOffset)
                {
                    Vector2 targetPos = activePress
                        ? baseAnchoredPos + new Vector2(3f, -3f)
                        : baseAnchoredPos;
                    rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, targetPos, t);
                }
                return;
            }

            if (img != null)
            {
                Color targetBg = activeHover ? hoverBg : background;
                img.color = Color.Lerp(img.color, targetBg, t);
            }
            if (label != null)
            {
                Color targetFg = activeHover ? hoverFg : foreground;
                label.color = Color.Lerp(label.color, targetFg, t);
                if (hoverShiftX > 0.01f)
                {
                    float targetX = activeHover ? restTextX + hoverShiftX : restTextX;
                    _currentTextX = Mathf.Lerp(_currentTextX, targetX, t);
                    var p = label.rectTransform.anchoredPosition;
                    p.x = _currentTextX;
                    label.rectTransform.anchoredPosition = p;
                }
            }
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (!IsInteractable) return;
            if (!_hovered)
            {
                _hovered = true;
                StudioAudioSystem.Instance?.PlaySfx("ui_hover", 0.35f, 1.1f);
            }
        }

        public void OnPointerExit(PointerEventData e)
        {
            _hovered = false;
            _pressed = false;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!IsInteractable) return;
            _pressed = true;
        }

        public void OnPointerUp(PointerEventData e)
        {
            _pressed = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!IsInteractable) return;
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, 1.0f);
        }

        public void OnSelect(BaseEventData e)
        {
            if (!IsInteractable) return;
            _hovered = true;
        }

        public void OnDeselect(BaseEventData e)
        {
            _hovered = false;
        }
    }
}
