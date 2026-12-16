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
        bool _selected;
        bool _pressed;
        float _currentTiltZ;
        float _currentTextX;

        Text label;
        Image img;
        RectTransform rt;
        Button btn;

        private bool IsInteractable => btn == null || (btn.isActiveAndEnabled && btn.IsInteractable());
        private bool UsesNativeTint => indieJuiceMode && btn && btn.transition == Selectable.Transition.ColorTint;

        private void Awake()
        {
            MenuFocusOutline.Attach(GetComponent<Button>());
        }

        private void OnEnable()
        {
            _selected = EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject;
        }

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
            _selected = false;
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
            float t = 1f - Mathf.Exp(-24f * dt);

            // Navigation gets a stable outline. Only the pointer lifts and tilts a sticker.
            bool activeHover = (_hovered || (_selected && !indieJuiceMode)) && IsInteractable;
            bool activePress = _pressed && IsInteractable;

            if (indieJuiceMode)
            {
                if (rt == null) return;

                Vector3 targetScale = activePress
                    ? baseScale * 0.975f
                    : (activeHover ? baseScale * 1.025f : baseScale);
                float targetTilt = activePress
                    ? baseTiltZ
                    : (activeHover ? baseTiltZ + Mathf.Sign(baseTiltZ) * 0.75f : baseTiltZ);

                rt.localScale = Vector3.Lerp(rt.localScale, targetScale, t);
                _currentTiltZ = Mathf.Lerp(_currentTiltZ, targetTilt, t);
                rt.localRotation = Quaternion.Euler(0f, 0f, _currentTiltZ);

                if (hasBasePos && allowPosOffset)
                {
                    Vector2 targetPos = activePress
                        ? baseAnchoredPos + new Vector2(2f, -2f)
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
            if (!IsInteractable || e.button != PointerEventData.InputButton.Left) return;
            _pressed = true;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) _pressed = false;
        }

        internal event System.Action PrimaryClick;

        public void OnPointerClick(PointerEventData e)
        {
            if (!IsInteractable || e.button != PointerEventData.InputButton.Left) return;
            PrimaryClick?.Invoke();
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.55f, 1.0f);
        }

        public void OnSelect(BaseEventData e)
        {
            _selected = true;
        }

        public void OnDeselect(BaseEventData e)
        {
            _selected = false;
        }
    }

    // Keep focus separate from the authored sticker, its ColorTint and its pointer hit area.
    internal sealed class MenuFocusOutline : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        private MenuFocusFrame frame;

        internal static void Attach(Selectable target)
        {
            if (target && !target.GetComponent<MenuFocusOutline>())
                target.gameObject.AddComponent<MenuFocusOutline>();
        }

        private void OnEnable()
        {
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == gameObject)
                ShowFocus();
        }

        public void OnSelect(BaseEventData e)
        {
            ShowFocus();
            if (e is AxisEventData) frame.RevealInVerticalScroll();
        }

        public void OnDeselect(BaseEventData e) => HideFocus();
        private void OnDisable() => HideFocus();

        private void HideFocus()
        {
            if (frame) frame.enabled = false;
        }

        private void ShowFocus()
        {
            if (!frame)
            {
                var child = new GameObject("FocusOutline", typeof(RectTransform), typeof(CanvasRenderer), typeof(MenuFocusFrame));
                child.layer = gameObject.layer;
                frame = child.GetComponent<MenuFocusFrame>();
                frame.raycastTarget = false;
                var rect = frame.rectTransform;
                rect.SetParent(transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                frame.Control = GetComponent<Selectable>();
            }
            frame.BeginFocus();
        }
    }

    internal sealed class MenuFocusFrame : MaskableGraphic, ILayoutIgnorer
    {
        private static readonly Vector3[] Corners = new Vector3[4];
        private const float EntryOpacity = 0.76f;
        private const float SettleSeconds = 0.07f;
        internal Selectable Control { get; set; }
        public bool ignoreLayout => true;

        internal void BeginFocus()
        {
            enabled = true;
            transform.SetAsLastSibling();
            canvasRenderer.SetAlpha(Control && Control.isActiveAndEnabled && Control.IsInteractable() ? EntryOpacity : 0f);
        }

        // Only the selected control has an active frame. CanvasGroup or interactable can change without a deselect.
        private void LateUpdate()
        {
            var cr = canvasRenderer;
            float alpha = cr.GetAlpha();
            float opacity = Control && Control.isActiveAndEnabled && Control.IsInteractable()
                ? Mathf.MoveTowards(Mathf.Max(alpha, EntryOpacity), 1f,
                    GameStateManager.UnscaledStep * (1f - EntryOpacity) / SettleSeconds)
                : 0f;
            if (alpha != opacity) cr.SetAlpha(opacity);
        }

        internal void RevealInVerticalScroll()
        {
            var scroll = GetComponentInParent<ScrollRect>();
            if (!scroll || !scroll.isActiveAndEnabled || !scroll.vertical || !scroll.content ||
                !rectTransform.IsChildOf(scroll.content)) return;
            var view = scroll.viewport ? scroll.viewport : (RectTransform)scroll.transform;
            Canvas.ForceUpdateCanvases();
            VerticalRange(rectTransform, view, out float bottom, out float top);
            // Leave a little paper around the ring without chasing a row taller than the viewport.
            float margin = Mathf.Clamp((view.rect.height - (top - bottom)) * 0.5f, 0f, 5f);
            float min = view.rect.yMin + margin;
            float max = view.rect.yMax - margin;
            if (bottom <= min && top >= max) return;
            float delta = bottom < min ? bottom - min : Mathf.Max(0f, top - max);
            if (Mathf.Abs(delta) < 0.01f) return;

            VerticalRange(scroll.content, view, out float contentBottom, out float contentTop);
            float travel = contentTop - contentBottom - view.rect.height;
            if (travel <= 0f) return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta / travel);
        }

        private static void VerticalRange(RectTransform rect, RectTransform view, out float bottom, out float top)
        {
            rect.GetWorldCorners(Corners);
            bottom = top = view.InverseTransformPoint(Corners[0]).y;
            for (int i = 1; i < Corners.Length; i++)
            {
                float y = view.InverseTransformPoint(Corners[i]).y;
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            float limit = Mathf.Min(rect.width, rect.height) * 0.25f;
            if (limit <= 0f) return;
            // Quantise the two strokes at CanvasScaler resolutions, including the 720p menu.
            float scale = canvas && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            float keyline = Mathf.Min(limit, Mathf.Max(1f, Mathf.Round(1.5f * scale)) / scale);
            float highlight = Mathf.Min(limit, Mathf.Max(2f, Mathf.Round(2.5f * scale)) / scale);
            // An unbroken outer ink line with a warm enamel inset. Follow the
            // sticker silhouette rather than drawing a square over its corners.
            float radius = Mathf.Min(limit * 1.8f, 15f);
            AddBand(mesh, rect, radius, keyline, ShellTheme.Ink);
            rect = Rect.MinMaxRect(rect.xMin + keyline, rect.yMin + keyline, rect.xMax - keyline, rect.yMax - keyline);
            AddBand(mesh, rect, radius - keyline, highlight, ShellTheme.Amber);
        }

        private static void AddBand(VertexHelper mesh, Rect rect, float radius, float width, Color32 color)
        {
            const int steps = 7, count = 4 * (steps + 1);
            int start = mesh.currentVertCount;
            for (int corner = 0; corner < 4; ++corner)
            {
                Vector2 center = new Vector2(corner < 2 ? rect.xMin + radius : rect.xMax - radius,
                    corner == 0 || corner == 3 ? rect.yMin + radius : rect.yMax - radius);
                for (int i = 0; i <= steps; ++i)
                {
                    float angle = (-1f - corner - i / (float)steps) * Mathf.PI * .5f;
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    mesh.AddVert(center + radius * dir, color, Vector2.zero);
                    mesh.AddVert(center + Mathf.Max(0, radius - width) * dir, color, Vector2.zero);
                }
            }
            for (int i = 0; i < count; i++)
            {
                int outer = start + i * 2;
                int next = start + ((i + 1) % count) * 2;
                mesh.AddTriangle(outer, next, next + 1);
                mesh.AddTriangle(outer, next + 1, outer + 1);
            }
        }
    }
}
