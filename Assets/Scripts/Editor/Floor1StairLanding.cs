#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HowToVibeCoder.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    // Fit the return stair in place. Never replace a mesh, material or lightmap binding.
    public static class Floor1StairLanding
    {
        const float Rise = 1.9f, Start = 3.8f, End = 1.6f, Run = Start - End;
        const float Center = -4.1f, Inner = -4.84f, Outer = -3.38f;
        const float Tread = Run / 9f; // 10 rises, nine treads plus the landing
        const float Depth = .35f, Portal = .605f - .105f * Depth;
        const string PathF1 = "Assets/Scenes/Floor1_Entropic.unity";

        static Transform Hall(Scene s) => s.GetRootGameObjects()
            .Single(o => o.name == "Floor1_Props_And_Stations").transform
            .Find("Floor1_GroundHallAndTechStairs");
        static Transform Core(Scene s) => s.GetRootGameObjects()
            .Single(o => o.name == "Floor1_Architecture").transform.Find("CentralElevatorCore");
        static Transform South(Transform core, string name) =>
            core.Cast<Transform>().Single(t => t.name == name && t.localPosition.z > 0);
        static void SetZ(Transform t, float z)
        {
            var p = t.localPosition;
            t.localPosition = new Vector3(p.x, p.y, z);
            if (PrefabUtility.IsPartOfPrefabInstance(t))
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        static void FitPortal(Transform core)
        {
            var facade = South(core, "elevator_lobby_facade");
            if (Mathf.Abs(facade.forward.z - 1f) > .001f)
                throw new InvalidDataException("South lift facade orientation changed.");
            // Migrate old generated scenes. A second sparking box without an E
            // action taught players to wait on the wrong side of the shaft.
            var dummy = core.Cast<Transform>().SingleOrDefault(t =>
                t.name == "ElevatorCallStation" && t.localPosition.z > 0);
            if (dummy)
            {
                var swap = dummy.GetComponent<FloorFixtureState>();
                if (dummy.GetComponent<InteractableStation>() || !swap || !swap.Before || !swap.After ||
                    swap.Before == swap.After || swap.Before.transform.parent != core ||
                    swap.After.transform.parent != core || swap.Before.transform.localPosition.z <= 0 ||
                    swap.After.transform.localPosition.z <= 0 ||
                    !swap.Before.name.StartsWith("prop_elevator_panel_broken", StringComparison.Ordinal) ||
                    !swap.After.name.StartsWith("prop_elevator_panel_fixed", StringComparison.Ordinal))
                    throw new InvalidDataException("Unexpected legacy lift panel.");
                UnityEngine.Object.DestroyImmediate(swap.Before);
                UnityEngine.Object.DestroyImmediate(swap.After);
                UnityEngine.Object.DestroyImmediate(dummy.gameObject);
            }
            // Pivot about the leaf centre plane, not the shaft origin.
            facade.localScale = new Vector3(1f, 1f, Depth);
            SetZ(facade, Portal);

            // The western pilaster used to extend past the shaft collider. Give the
            // pilaster its own solid return, not a blocking plane over the leaf or panel.
            var jamb = core.Find("ElevatorCoreWall_7_portal_jamb");
            if (!jamb || Mathf.Abs(jamb.position.z - .4f) > .002f)
                throw new InvalidDataException("Unexpected stair-side lift jamb.");
            Fill("StairSidePilasterSolid", -3.05f, -2.58f, .895f);
            Fill("StairSideWallSolid", -4.56f, -3.05f, .848f);
            void Fill(string name, float x0, float x1, float front)
            {
                var solid = core.Find(name);
                if (!solid)
                {
                    solid = new GameObject(name).transform;
                    solid.SetParent(core, false);
                    solid.gameObject.AddComponent<BoxCollider>();
                }
                solid.localPosition = new Vector3((x0 + x1) / 2f, 1.54f, (.6f + front) / 2f);
                solid.GetComponent<BoxCollider>().size = new Vector3(x1 - x0, 3.08f, front - .6f);
            }
        }

        static void FitRun(Transform h)
        {
            // The broad old sign starts inside the jamb; retain its face and two mounting
            // rods above the side exit. The original generator's plate is wider than the
            // finished sign, so centre by its actual width.
            var sign = h.Find("floor1_stair_exit");
            if (sign)
                SetZ(sign, sign.Find("ExitSignFrame") ? 1.70f : 1.95f);
            for (int i = 0; i < 10; ++i)
            {
                float front = Start - i * Tread;
                float back = i == 9 ? .60f : front - Tread;
                var step = h.Find("Flight2_Step_" + i);
                // The last tread bridges the former 9 cm opening to the east slab.
                step.localPosition = new Vector3(i == 9 ? -4.055f : Center,
                    -Rise + (i + .5f) * .19f, (front + back) * .5f);
                step.localScale = new Vector3(i == 9 ? 1.71f : 1.62f, .19f, front - back);
                SetZ(h.Find("Flight2_Nose_" + i), front - .024f);
                if (i == 9 && !step.GetComponent<BoxCollider>())
                    step.gameObject.AddComponent<BoxCollider>().size = Vector3.one;
            }
            var angle = Quaternion.Euler(Mathf.Atan2(Rise, Run) * Mathf.Rad2Deg, 0, 0);
            float length = Mathf.Sqrt(Rise * Rise + Run * Run);
            var midpoint = new Vector3(Center, -Rise / 2, (Start + End) / 2);
            var ramp = h.Find("Flight2_SmoothRampCollider");
            // Exact top-plane endpoints: no lip above the landing, no stair-shaped collision.
            ramp.SetLocalPositionAndRotation(midpoint - angle * (Vector3.up * .07f), angle);
            ramp.GetComponent<BoxCollider>().size = new Vector3(1.62f, .14f, length);
            foreach (Transform t in h)
            {
                var p = t.localPosition;
                if (p.x < -5f || (t.name != "CastConcreteWaist" && t.name != "FoldedEdgeStringer"))
                    continue;
                t.SetLocalPositionAndRotation(new Vector3(p.x, p.y, midpoint.z), angle);
                t.localScale = new Vector3(t.localScale.x, t.localScale.y, length);
            }
        }

        static void Tube(Transform t, Vector3 a, Vector3 b)
        {
            t.SetLocalPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
            t.localScale = new Vector3(t.localScale.x, (b - a).magnitude * .5f, t.localScale.z);
        }

        static void FitRails(Transform h)
        {
            // Both the original builder and the later visual pass use these same cylinders,
            // but allocate different numbers of wall brackets and floor flanges.
            Transform[] Group(string name, bool inside = false) => h.Cast<Transform>()
                .Where(t => t.name == name && t.localPosition.x > -5f &&
                    (inside ? t.localPosition.x < -4f : t.localPosition.x > -4f))
                .OrderByDescending(t => t.localPosition.z).ToArray();
            var bars = Group("GuardRail", true).OrderBy(t => t.localPosition.y).ToArray();
            var posts = Group("GuardPost", true);
            var feet = Group("PostFlange", true);
            var rail = Group("WallHandrail").Single();
            var brackets = Group("WallBracket");
            var necks = Group("BracketNeck");
            var supports = Group("ExitRailSupport");
            var flanges = Group("PostFlange");
            if (bars.Length != 3 || posts.Length != 4 || feet.Length != 4 ||
                brackets.Length + supports.Length != 4 ||
                (necks.Length != brackets.Length && necks.Length != 4) ||
                (flanges.Length != 0 && flanges.Length != supports.Length))
                throw new InvalidDataException("Unexpected return stair rail hardware.");

            float SlopeY(float z) => (End - z) * Rise / Run;
            float Surface(float z) => -Rise + .19f * (1 + Mathf.FloorToInt((Start - z) / Tread));
            // Continue the inner guard onto the landing, ending at parapet height.
            // The first end meets LandingReturn, the last is 34 cm from the wall.
            const float guardEnd = 1.20f;
            Vector3 InnerAt(float z, float height) => new Vector3(Inner,
                Mathf.Lerp(-Rise, .15f, (Start - z) / (Start - guardEnd)) + height, z);
            float[] heights = { .45f, .69f, .98f };
            for (int i = 0; i < bars.Length; ++i)
                Tube(bars[i], InnerAt(Start, heights[i]), InnerAt(guardEnd, heights[i]));
            float[] at = { Start - .5f * Tread, Start - 3.5f * Tread, Start - 6.5f * Tread, guardEnd };
            for (int i = 0; i < posts.Length; ++i)
            {
                float z = at[i];
                var foot = new Vector3(Inner, i == 3 ? 0f : Surface(z), z);
                Tube(feet[i], foot, foot + Vector3.up * .02f);
                Tube(posts[i], foot, InnerAt(z, .98f));
            }
            // Stop the outside grip against the parapet. Nothing crosses the walk-out.
            Vector3 Grip(float z) => new Vector3(Outer, SlopeY(z) + .92f, z);
            float[] mounts = { Start - .5f * Tread, Start - 2.5f * Tread,
                Start - 4.5f * Tread, Start - 6.5f * Tread };
            Tube(rail, Grip(mounts[0]), Grip(mounts[3]));
            for (int i = 0; i < mounts.Length; ++i)
            {
                float z = mounts[i];
                var top = Grip(z);
                var basePoint = top - Vector3.up * .10f;
                if (i < necks.Length) Tube(necks[i], basePoint, top);
                if (i < brackets.Length)
                {
                    Tube(brackets[i], basePoint + Vector3.right * .14f, basePoint);
                    continue;
                }
                int j = i - brackets.Length;
                var bottom = new Vector3(Outer, Surface(z), z);
                Tube(supports[j], bottom, i < necks.Length ? basePoint : top);
                if (flanges.Length > 0) Tube(flanges[j], bottom, bottom + Vector3.up * .02f);
            }
        }

        // The first flight is behind the lintel. Its five physical wall lamps
        // throw shallow pools onto the treads, not into the visitor's eyes.
        internal static void LightApproach(Transform hall)
        {
            foreach (Transform fixture in hall)
            {
                if (fixture.name == "StepMarker")
                {
                    if (!fixture.TryGetComponent<Light>(out var lamp))
                        lamp = fixture.gameObject.AddComponent<Light>();
                    lamp.type = LightType.Point;
                    lamp.lightmapBakeType = LightmapBakeType.Realtime;
                    lamp.shadows = LightShadows.None;
                    lamp.intensity = .115f;
                    lamp.range = 1.24f;
                    lamp.useColorTemperature = true;
                    lamp.colorTemperature = 3750f;
                }
                else if (fixture.name == "RecessedDownlight" &&
                    Mathf.Abs(fixture.localPosition.x + 5.94f) < .02f && fixture.localPosition.z > -1f)
                {
                    var lamp = fixture.GetComponent<Light>();
                    fixture.LookAt(hall.TransformPoint(-5.45f, -3.1f, 1.06f));
                    lamp.spotAngle = 84f;
                    lamp.innerSpotAngle = 55f;
                    lamp.intensity = 4.65f;
                    lamp.range = 5.1f;
                }
            }
        }

        internal static void Fit(Scene scene)
        {
            var hall = Hall(scene);
            // Migrate old generated scenes in place. The call now fails on
            // demand, so its public entrance must be clear before the attempt.
            foreach (var t in hall.Cast<Transform>().ToArray())
            {
                switch (t.name)
                {
                    case "f1_prop_stanchion_belt": case "f1_prop_safety_cone":
                    case "f1_prop_aframe_repair": case "f1_prop_toolbox":
                    case "CautionBelt": case "BeltStripe": case "CoiledServiceLead": case "StairLintel":
                        UnityEngine.Object.DestroyImmediate(t.gameObject);
                        break;
                }
            }
            Floor1LobbyPortal.Fit(hall);
            FitPortal(Core(scene));
            FitRun(hall);
            FitRails(hall);
            LightApproach(hall);
            Floor1SceneBuilder.FitShiftBoard(hall);
            Floor1SceneBuilder.FitReceptionCounter(scene.GetRootGameObjects().Single(o => o.name == "HR_Veronika_TarotBooth"));
            Verify(scene);
        }

        static void Verify(Scene scene)
        {
            var h = Hall(scene);
            Floor1LobbyPortal.Verify(h);
            Floor1SceneBuilder.VerifyShiftBoard(h);
            var core = Core(scene);
            var landing = h.Find("Flight2_Step_9");
            var ramp = h.Find("Flight2_SmoothRampCollider").GetComponent<BoxCollider>();
            Vector3 tip = ramp.transform.TransformPoint(new Vector3(0, ramp.size.y, -ramp.size.z) * .5f);
            var south = South(core, "elevator_lobby_facade");
            var station = core.Cast<Transform>().Single(t => t.name == "ElevatorCallStation");
            if (station.localPosition.z >= 0 || !station.TryGetComponent<InteractableStation>(out var action) ||
                action.Kind != StationKind.NorthElevatorPanel || !station.TryGetComponent<FloorFixtureState>(out var panel) ||
                !panel.Before || !panel.After || panel.Before.transform.position.z >= 0 || panel.After.transform.position.z >= 0)
                throw new InvalidDataException("Only the north lift may have a service panel.");
            var boxes = scene.GetRootGameObjects().Single(o => o.name == "HR_Veronika_TarotBooth").GetComponents<BoxCollider>();
            if (boxes.Length != 2 || boxes[0].center.z > 0f || boxes[1].size.y > 1.13f)
                throw new InvalidDataException("Reception counter does not expose its shelf.");
            if ((tip - new Vector3(Center, 0, End)).sqrMagnitude > .000001f ||
                !landing.GetComponent<BoxCollider>() ||
                Mathf.Abs(landing.position.y + landing.localScale.y * .5f) > .001f ||
                Mathf.Abs(south.localScale.z - Depth) > .001f ||
                Mathf.Abs(south.position.z - Portal) > .001f ||
                !core.Find("StairSidePilasterSolid") || !core.Find("StairSideWallSolid"))
                throw new InvalidDataException("Stair or south facade fit was not persisted.");
        }

        public static void Refresh()
        {
            if (!Application.isBatchMode || Application.isPlaying ||
                Environment.GetEnvironmentVariable("HTVC_AGENT_REVIEW") != "1")
                throw new InvalidOperationException("Run in a muted review batch.");
            AudioListener.volume = 0;
            var scene = EditorSceneManager.OpenScene(PathF1);
            Fit(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, PathF1)) throw new IOException(PathF1);
            Verify(EditorSceneManager.OpenScene(PathF1));
            Debug.Log("[F1] Stair landing and south facade fitted, saved and read back. Ground lift and notice board verified.");
        }
    }
}
#endif
