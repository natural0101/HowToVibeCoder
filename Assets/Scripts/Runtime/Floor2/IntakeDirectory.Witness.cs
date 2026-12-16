using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Narrative;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed partial class IntakeDirectory
    {
        private Transform _output, _deed, _sleeper;
        private FrogClockwork _witness;
        private bool _witnessBuilt, _withPaper;
        private float _drawTime;

        // A sheet runs from the bottom of the black output shelf, over
        // the rounded lip and down past the top drawer. No interaction
        // proxies: the same E, distance, reward and register as before.
        private void Witness()
        {
            _output = Node(transform, "Factory witness", Vector3.zero);
            _deed = Node(_output, "Factory deed", Vector3.zero);
            const float edge = -.136f, radius = .084f;
            const int bends = 12;
            var surface = new Mesh { name = "Folded deed" };
            _owned.Add(surface);
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            void Section(float y, float z)
            {
                int i = vertices.Count;
                vertices.Add(new(-.17f, y, z));
                vertices.Add(new(.17f, y, z));
                if (i > 0) faces.AddRange(new[] { i - 2, i - 1, i, i, i - 1, i + 1 });
            }
            Section(0, .135f);
            for (int i = 0; i <= bends; i++)
            {
                float a = i * Mathf.PI * .5f / bends;
                Section(radius * (Mathf.Cos(a) - 1f), edge - radius * Mathf.Sin(a));
            }
            Section(-.205f, edge - radius);
            surface.SetVertices(vertices);
            surface.SetTriangles(faces, 0);
            surface.RecalculateNormals();
            var paper = Finish(new Color32(255, 242, 207, 255), true);
            paper.SetFloat("_Metallic", 0);
            paper.SetFloat("_Smoothness", .16f);
            Render(_deed, surface, paper);

            var face = Node(_deed, "Four imprints", new(0, -.145f, edge - radius - .001f));
            Plate(face, new(-.099f, 0, 0), .119f, .081f, .001f, _ink);
            Letter(face, -.099f, .10f, .042f, Stop.Printer, "1998");
            MarkDeed(face);
            var correction = Finish(new Color32(178, 45, 28, 255), false);
            var strike = Plate(face, new(.131f, .002f, -.002f), .062f, .006f, .001f, correction);
            strike.localRotation = Quaternion.Euler(0, 0, -48f);
            _sleeper = Node(_output, "Sleeping witness", Vector3.up * .0024f, 168);
            _output.gameObject.SetActive(false);
        }

        // Four webbed prints. Their last one is crossed out, as on the
        // receipt. All toes and palms share a single print mesh and ink.
        private void MarkDeed(Transform face)
        {
            var stamp = new Mesh { name = "Paw signatures" };
            _owned.Add(stamp);
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            for (int i = 0; i < 4; ++i)
            {
                var origin = new Vector3(-.013f + i * .048f, i % 2 == 0 ? -.013f : -.004f, -.0006f);
                var twist = Quaternion.Euler(0, 0, i % 2 == 0 ? 13 : -11);
                void Print(Vector2 offset, float angle, float x, float y)
                {
                    int start = vertices.Count;
                    var turn = Quaternion.Euler(0, 0, angle);
                    for (int j = 0; j < 12; ++j)
                    {
                        float a = -j * Mathf.PI / 6f;
                        var v = new Vector3(Mathf.Cos(a) * x, Mathf.Sin(a) * y, 0);
                        vertices.Add(origin + twist * ((Vector3)offset + turn * v));
                        if (j >= 2) faces.AddRange(new[] { start, start + j - 1, start + j });
                    }
                }
                Print(Vector2.zero, 0, .012f, .0085f);
                for (int toe = -1; toe <= 1; ++toe)
                {
                    float tip = toe == 0 ? .022f : .015f;
                    Print(new(toe * .008f, tip * .45f), -toe * 38, .0029f, .011f);
                    Print(new(toe * .015f, tip), 0, .0045f, .0052f);
                }
            }
            stamp.SetVertices(vertices);
            stamp.SetTriangles(faces, 0);
            stamp.RecalculateNormals();
            Render(face, stamp, Finish(new Color32(19, 89, 72, 255), false));
        }

        private void MountWitness()
        {
            if (_witnessBuilt) return;
            _witnessBuilt = true;
            var shell = Node(_sleeper, "Witness casing", Vector3.zero);
            var toy = RuntimeModelLoader.TryInstantiateModel("Characters", "prop_bug_frog", shell);
            if (!toy) return;
            foreach (var hit in toy.GetComponentsInChildren<Collider>(true)) hit.enabled = false;
            toy.transform.localScale = Vector3.one * .75f;
            _witness = FrogClockwork.Fit(toy, BugFrogTier.Syntax2Dollar);
        }

        private void ShowWitness()
        {
            if (!_output) return;
            var game = GameStateManager.Instance;
            var printer = _floor.DeedPrinter;
            bool posted = game && game.CurrentFloor == 2 && !GameSaveSystem.IsLoadPending &&
                !GameSaveSystem.HostOwnsCheckpoint && printer && printer.isActiveAndEnabled &&
                printer.DetailCollider && printer.DetailCollider.enabled &&
                (_floor.CompletedNodes & 1) != 0 && _floor.FrogsDelivered == 3;
            if (!posted)
            {
                if (_output.gameObject.activeSelf) _output.gameObject.SetActive(false);
                return;
            }
            bool paper = !FactoryShare.HasCopy(game);
            bool arrived = !_output.gameObject.activeSelf;
            if (arrived)
            {
                var box = printer.DetailCollider.bounds;
                // This profile belongs to the archive MFD, never a generic
                // office printer or a substituted legacy prop.
                if (Mathf.Abs(box.size.y - 1.14f) > .005f || Mathf.Abs(box.size.z - .8865f) > .005f) return;
                _output.SetPositionAndRotation(box.center + new Vector3(0, .154f, -.207f), Quaternion.identity);
                _output.gameObject.SetActive(true);
                MountWitness();
            }
            if (arrived || _withPaper != paper)
            {
                bool drawn = !arrived && !paper;
                _withPaper = paper;
                _drawTime = drawn ? 0 : 2f;
                _deed.gameObject.SetActive(paper || drawn);
                _deed.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (drawn && _witness) _witness.Reply();
            }
            float dt = game.CurrentScreen == GameScreen.Playing ? Time.deltaTime : 0f;
            if (_drawTime < 2f) _drawTime = Mathf.Min(2f, _drawTime + dt);
            if (!paper && _deed.gameObject.activeSelf)
            {
                if (_drawTime >= .60f) _deed.gameObject.SetActive(false);
                else
                {
                    float pull = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.07f, .55f, _drawTime));
                    // Clear the last pair of feet before tipping the sheet.
                    float fall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.39f, .61f, _drawTime));
                    _deed.SetLocalPositionAndRotation(new(.08f * fall, -.27f * fall, -.43f * pull),
                        Quaternion.Euler(-32 * fall, 3 * fall, -14 * fall));
                }
            }
            if (!_witness) return;
            var visitor = Player.PlayerFPSController.Instance;
            if (!arrived && _drawTime >= 2f && (!visitor || (visitor.transform.position - _output.position).sqrMagnitude > 81f)) return;
            float wake = Mathf.SmoothStep(0, 1, _drawTime / .15f) *
                (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.34f, 2f, _drawTime)));
            bool onSheet = paper || _drawTime < .32f;
            _sleeper.localPosition = Vector3.up * (onSheet ? .0024f : .0004f);
            _witness.Animate(_sleeper, true, false, 0, 0, Mathf.Lerp(.31f, 1f, wake), 2, dt);
        }
    }
}
