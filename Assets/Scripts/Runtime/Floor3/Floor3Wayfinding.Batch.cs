using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed partial class Floor3Wayfinding
    {
        private Transform _meter;
        private BoxCollider _mainHit;
        private Vector3 _originalCentre, _originalSize;
        private bool _usingControls;
        private readonly BatchControl[] _controls = new BatchControl[4];
        private readonly Transform[] _tubes = new Transform[3], _drums = new Transform[3];
        private readonly float[] _drumAngle = new float[3], _slide = new float[3];
        private readonly Material[] _frames = new Material[4];
        private int _priorDisplay = -1;
        private int _hovered = -1;

        private void BuildBatchMeter(Floor3Station station, Vector3 centre)
        {
            // Reuse the exact ceramic / copper / light mesh from the authored
            // pickup without cloning any pickup behaviour or physics.
            _mainHit = station.GetComponent<BoxCollider>();
            if (!_mainHit || !_mainHit.isTrigger) return;
            MeshFilter tube = null;
            foreach (var source in FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (source.Kind != Floor3StationKind.GpuFuse || source.gameObject.scene != gameObject.scene) continue;
                tube = source.GetComponentInChildren<MeshFilter>(true);
                if (tube && tube.sharedMesh && tube.sharedMesh.bounds.size.y > 0) break;
            }
            if (!tube || !tube.sharedMesh || !tube.TryGetComponent<MeshRenderer>(out var model)) return;
            _originalCentre = _mainHit.center;
            _originalSize = _mainHit.size;
            _meter = Node(transform, "Night shift counter", centre);
            var black = Finish(new Color32(9, 19, 24, 255), false);
            var nickel = Finish(new Color32(168, 186, 192, 255), true);
            var wheel = Finish(new Color32(25, 45, 50, 255), false);
            Plate(_meter, new(0, .899f, -.315f), .735f, .875f, .060f, nickel);
            Plate(_meter, new(0, .899f, -.345f), .716f, .856f, .016f, _ink);
            var stock = model.sharedMaterials;
            for (int i = 0; i < 3; ++i)
            {
                float x = .22f * (i - 1);
                _frames[i] = Finish(new Color32(105, 122, 129, 255), false);
                Plate(_meter, new(x, .905f, -.355f), .213f, .435f, .012f, _frames[i]);
                Plate(_meter, new(x, .905f, -.362f), .199f, .413f, .008f, black);
                foreach (int side in new[] { -1, 1 })
                {
                    Plate(_meter, new(x, .905f + side * .191f, -.407f), .179f, .029f, .115f, _trim);
                    Plate(_meter, new(x, .905f + side * .158f, -.373f), .183f, .062f, .019f, nickel);
                }
                var cartridge = _tubes[i] = Node(_meter, "Fuse " + NightBatch.Letter(i), new(x, .726f, -.457f), 180);
                var mesh = tube.sharedMesh;
                cartridge.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                cartridge.gameObject.AddComponent<MeshRenderer>().sharedMaterials = stock;
                cartridge.localScale = Vector3.one * (.358f / mesh.bounds.size.y);
                // Hexagonal split-flap drum: six faces, a sixty-degree step,
                // including a short wrap from five to zero.
                Plate(_meter, new(x, 1.218f, -.381f), .213f, .183f, .063f, _frames[i]);
                var drum = _drums[i] = Node(_meter, "Drum " + i, new(x, 1.218f, -.403f));
                for (int number = 0; number < 6; ++number)
                {
                    var q = Quaternion.Euler(-60f * number, 0, 0);
                    var facet = Node(drum, "Numeral " + number, q * (Vector3.back * .081f));
                    facet.localRotation = q;
                    Plate(facet, Vector3.zero, .173f, .094f, .007f, wheel);
                    Letter(Node(facet, "Print", Vector3.back * .0035f), 0, .133f, .085f, Stop.None, number.ToString());
                }
                foreach (int side in new[] { -1, 1 })
                {
                    Plate(_meter, new(x + side * .094f, 1.218f, -.451f), .024f, .181f, .107f, _shell);
                    Plate(_meter, new(x, 1.218f + side * .069f, -.495f), .191f, .037f, .022f, _ink);
                }
                Control(i, new(x, 1.006f, -.487f), new(.219f, .622f, .061f));
            }

            _frames[3] = Finish(Amber, false);
            // Same plane as the dials. At close range a recessed key would
            // send a downward ray through column B before it reached CHECK.
            Plate(_meter, new(0, .583f, -.406f), .659f, .161f, .113f, _frames[3]);
            Plate(_meter, new(0, .583f, -.485f), .628f, .131f, .052f, black);
            Letter(Node(_meter, "Test", new(0, .583f, -.512f)), 0, .544f, .094f, Stop.None,
                "ПРОВЕРКА", "CHECK", "确认");
            Control(3, new(0, .583f, -.499f), new(.657f, .195f, .041f));
            _floor.SyncMeter = SyncMeter;
            SyncMeter();
        }

        private void Control(int index, Vector3 at, Vector3 size)
        {
            var part = Node(_meter, "Control " + index, at);
            var touch = part.gameObject.AddComponent<BoxCollider>();
            touch.size = size;
            touch.isTrigger = true;
            touch.enabled = false;
            var input = _controls[index] = part.gameObject.AddComponent<BatchControl>();
            input.Index = index;
            input.Hit = touch;
        }

        private void UseBatchControls(bool active)
        {
            if (active == _usingControls) return;
            _usingControls = active;
            _priorDisplay = -1;
            // The one-press panel's trigger used to start 54 cm out from the
            // cabinet. Retain its idle border behind the four moving controls.
            if (_mainHit)
            {
                _mainHit.center = active ? _originalCentre + Vector3.forward * .149f : _originalCentre;
                _mainHit.size = active ? new(_originalSize.x, _originalSize.y, .052f) : _originalSize;
            }
            foreach (var c in _controls) if (c && c.Hit) c.Hit.enabled = active;
        }

        private void OnDisable() => UseBatchControls(false);

        private void SyncMeter()
        {
            UpdatePowerReadout(true);
            ShowBatchMeter(true);
        }

        private void SetAngle(int i, float angle)
        {
            if (_drumAngle[i] == angle) return;
            _drumAngle[i] = angle;
            _drums[i].localRotation = Quaternion.Euler(angle, 0, 0);
        }

        // Every click advances one facet. Finish the preceding stroke if the
        // next click arrives early. Shortest-arc interpolation can run backwards.
        internal static float Advance(float angle, float goal, float dt)
        {
            float left = goal - angle;
            if (left < 0f) left += 360f;
            left = System.Math.Min(60f, left) - dt * 585f;
            if (left <= 0f) return goal;
            return goal == 0f ? 360f - left : goal - left;
        }

        private void ShowBatchMeter(bool snap)
        {
            bool local = BatchNotes.Local(_floor);
            UseBatchControls(local && BatchNotes.Available(_floor) && _floor.FuseMask == 7);
            if (_meter.gameObject.activeSelf != local)
            {
                _meter.gameObject.SetActive(local);
                snap = true;
            }
            if (!local) return;
            var batch = _floor.Batch;
            bool powered = _floor.PowerOnline;
            if (powered && batch.Mismatch != -1) batch = NightBatch.Restore(batch.SaveCode, 7, true);
            int display = batch.SaveCode * 2 + (powered ? 1 : 0);
            var player = PlayerFPSController.Instance;
            int focus = player && player.CurrentInteractable is BatchControl c ? c.Index : -1;
            if (_priorDisplay != display || focus != _hovered || snap)
            {
                for (int i = 0; i < 4; ++i)
                {
                    Color ink = powered ? new Color(.07f, 1.1f, 1.27f) :
                        _usingControls && i == batch.Seated ? (Color)Amber :
                        i == focus ? (Color)Ivory :
                        i < batch.Seated ? new Color(.08f, .58f, .59f) : new Color(.27f, .34f, .37f);
                    _frames[i].SetColor("_BaseColor", ink);
                }
                _priorDisplay = display;
                _hovered = focus;
            }
            for (int i = 0; i < 3; ++i)
            {
                bool placed = i < batch.Seated;
                var tube = _tubes[i];
                if (tube.gameObject.activeSelf != placed) tube.gameObject.SetActive(placed);
                if (!placed) _slide[i] = 0f;
                else if (snap || _slide[i] < 1f)
                {
                    float t = _slide[i] = snap ? 1f : Mathf.Min(1f, _slide[i] + Time.deltaTime / .29f);
                    float lifted = 1f - Mathf.SmoothStep(0f, 1f, t);
                    tube.localPosition = new Vector3(.22f * (i - 1), .726f, -.457f - .18f * lifted);
                    tube.localRotation = Quaternion.Euler(0, 180f + lifted * 55f, 0);
                }
                float goal = batch.Dial(i) * 60f;
                if (_drumAngle[i] == goal) continue;
                SetAngle(i, snap ? goal : Advance(_drumAngle[i], goal, Time.deltaTime));
            }
        }
    }
}
