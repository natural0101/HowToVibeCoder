using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.VFX
{
    // Presentation only. Keep the world target independent of clipping and camera motion.
    internal static class OfficeWarningStroke
    {
        internal static LineRenderer Create(Transform owner, string label)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(owner, false);
            line.sharedMaterial = AttackWindupCue.Material;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal static void Display(LineRenderer line, Vector3 start, Vector3 end, Color color, float progress)
        {
            // A billboard cutting the eye plane expands to cover the screen. Stop
            // the stroke before the player, with a narrow, translucent tip.
            var camera = PlayerFPSController.Instance?.PlayerCamera;
            if (camera)
            {
                var eye = camera.transform;
                float clearance = Mathf.Max(.82f, camera.nearClipPlane + .12f);
                float from = Vector3.Dot(start - eye.position, eye.forward) - clearance;
                float to = Vector3.Dot(end - eye.position, eye.forward) - clearance;
                if (Mathf.Max(from, to) <= 0f)
                {
                    line.enabled = false;
                    return;
                }
                if (from < 0f) start = Vector3.Lerp(start, end, from / (from - to));
                else if (to < 0f) end = Vector3.Lerp(end, start, to / (to - from));
            }
            line.enabled = true;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = Mathf.Lerp(.027f, .059f, progress);
            line.endWidth = Mathf.Lerp(.006f, .013f, progress);
            line.startColor = color;
            line.endColor = new Color(color.r, color.g, color.b, .47f);
        }
    }
}
