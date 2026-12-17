using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    // One controller for the office. Black out the rows in order from the server
    // feeds. The stairs, gates, lift cabin, wayfinding and service terminals stay lit.
    internal sealed class OutageCircuit : MonoBehaviour
    {
        private const int Feeds = 5;
        private sealed class Bank
        {
            public readonly List<(Light light, float intensity, Color colour, bool enabled, bool reserve)> lamps = new();
            public readonly List<(Renderer renderer, int slot, MaterialPropertyBlock original)> panels = new();
            public bool off;

            public void Switch(bool lost, MaterialPropertyBlock dark)
            {
                if (lost == off) return;
                off = lost;
                foreach (var panel in panels)
                    if (panel.renderer) panel.renderer.SetPropertyBlock(lost ? dark : panel.original, panel.slot);
                foreach (var lamp in lamps)
                {
                    if (!lamp.light) continue;
                    lamp.light.color = lost && lamp.reserve ? new Color(1f, .18f, .065f) : lamp.colour;
                    lamp.light.intensity = lost && lamp.reserve ? lamp.intensity * 3.8f : lamp.intensity;
                    lamp.light.enabled = lamp.enabled && (!lost || lamp.reserve);
                }
            }
        }

        private readonly Bank[] _feed = new Bank[Feeds];
        private readonly List<Light> _locator = new();
        private MaterialPropertyBlock _dark;
        private float _trip;
        private bool _ready;
        private readonly OfficeReaction _people = new();

        private static int Line(Vector3 pos)
        {
            int row = Mathf.FloorToInt(Mathf.Abs(pos.z - 1.4f) / 5.6f);
            return Mathf.Clamp(row + (pos.x > 0 ? 1 : 0), 0, Feeds - 1);
        }

        private IEnumerator<bool> _arm;

        // Advance the survey in small batches rather than walking every screen,
        // chair and lamp in the same frame. Does not advance while paused.
        private IEnumerator<bool> Bind()
        {
            for (int i = 0; i < Feeds; i++) _feed[i] = new Bank();
            _dark = new MaterialPropertyBlock();
            _dark.SetColor("emissiveFactor", Color.black);
            _dark.SetColor("_EmissionColor", Color.black);
            var unlit = new Color(.037f, .041f, .048f);
            _dark.SetColor("baseColorFactor", unlit);
            _dark.SetColor("_BaseColor", unlit);
            var scene = gameObject.scene;
            foreach (var lamp in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (lamp.gameObject.scene != scene || !lamp.enabled) continue;
                var pos = lamp.transform.position;
                if (Mathf.Abs(pos.x) < 9f || pos.y < .1f ||
                    lamp.bakingOutput.lightmapBakeType == LightmapBakeType.Baked) continue;
                string key = lamp.name;
                bool reserve = key == "WingWorkstationKey" || key == "Pendant aisle wash";
                if (!reserve && key != "ScreenBounce" && !key.StartsWith("OfficeFill_WestWing") &&
                    !key.StartsWith("OfficeFill_EastWing") && !key.StartsWith("PendantLight_") &&
                    !key.StartsWith("BankerLampPool") && key != "OpalLight") continue;
                _feed[Line(pos)].lamps.Add((lamp, lamp.intensity, lamp.color, lamp.enabled, reserve));
            }
            // Only indexed screen and lens slots, never an entire GLB or shared material.
            yield return true;
            var slots = new List<Material>();
            int remaining = 1200;
            foreach (var part in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (--remaining == 0)
                {
                    remaining = 1200;
                    yield return true;
                }
                if (!part || part.gameObject.scene != scene) continue;
                Vector3 pos = part.transform.position;
                if (Mathf.Abs(pos.x) < 9f || Mathf.Abs(pos.x) > 40f || pos.y < -.15f || pos.y > 12f) continue;
                var key = part.name;
                bool lens = key == "LinearDiffuser" || key == "LedFixture_Diffuser" || key == "Warm inner lens";
                if (!lens && key != "OLED assembly" && key != "prop_pendant_lamp" &&
                    !key.StartsWith("EastGallery_Desk_") && !key.StartsWith("SouthGallery_Desk_")) continue;
                part.GetSharedMaterials(slots);
                for (int i = 0; i < slots.Count; ++i)
                {
                    if (!slots[i]) continue;
                    string material = slots[i].name;
                    if (!lens && !material.StartsWith("Screen_") && !material.StartsWith("MonitorCode") &&
                        material != "Pendant_WarmDiffuser") continue;
                    MaterialPropertyBlock saved = null;
                    if (part.HasPropertyBlock())
                    {
                        saved = new MaterialPropertyBlock();
                        part.GetPropertyBlock(saved, i);
                        if (saved.isEmpty) saved = null;
                    }
                    _feed[Line(pos)].panels.Add((part, i, saved));
                }
            }
            yield return true;
            foreach (var station in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
            {
                if (station.gameObject.scene != scene ||
                    (station.Kind != StationKind.ServerRack && station.Kind != StationKind.BugTerminal)) continue;
                var signal = new GameObject("P1 service light").AddComponent<Light>();
                signal.enabled = false;
                signal.transform.SetParent(station.transform, false);
                signal.transform.position = station.transform.position + station.transform.forward * .97f +
                    Vector3.up * (station.Kind == StationKind.ServerRack ? 1.63f : 1.12f);
                signal.type = LightType.Point;
                signal.shadows = LightShadows.None;
                signal.color = new Color(1f, .13f, .035f);
                signal.range = 5.4f;
                _locator.Add(signal);
            }
            yield return true;
            _people.Bind(transform.Find("OfficeProps_347"));
        }

        private void LateUpdate()
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentFloor != 1 || game.CurrentScreen != GameScreen.Playing) return;
            bool failed = game.InOutage;
            // Do not pay a scene scan at startup. Arm before the threshold, also on Continue.
            if (!_ready && (_arm != null || failed || game.TechDebt >= 85f))
            {
                _arm ??= Bind();
                if (_arm.MoveNext()) return;
                _arm.Dispose();
                _arm = null;
                _ready = true;
            }
            if (!_ready || (!failed && _trip <= 0f)) return;
            _trip = Mathf.MoveTowards(_trip, failed ? 1f : 0f, Time.deltaTime * (failed ? 1.15f : .89f));
            for (int i = 0; i < Feeds; ++i) _feed[i].Switch(_trip > .008f + i * .19f, _dark);
            _people.Play(_trip, Time.time);
            float pulse = .5f + .5f * Mathf.Cos(Time.time * 4.1f);
            foreach (var signal in _locator)
            {
                if (!signal) continue;
                signal.enabled = _trip > 0f;
                signal.intensity = (2.9f + 4f * pulse) * Mathf.Min(1f, _trip * 3f);
            }
        }

        private void OnDisable()
        {
            _arm?.Dispose();
            _arm = null;
            foreach (var bank in _feed) bank?.Switch(false, _dark);
            foreach (var lamp in _locator) if (lamp) Destroy(lamp.gameObject);
            _locator.Clear();
            _people.Release();
            _trip = 0f;
            _ready = false;
        }
    }
}
