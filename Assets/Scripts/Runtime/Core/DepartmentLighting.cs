using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Core
{
    // One static exposure per department. Keep the trade floor warm on the
    // operator side and cool across the server glass. At security the staffed
    // check-in is the pool of amber light, not another scanner.
    internal static class DepartmentLighting
    {
        internal static void Fit(MonoBehaviour owner, int floor, Transform boss)
        {
            if (!Application.isPlaying || floor is not (3 or 4)) return;
            var scene = owner.gameObject.scene;
            if (scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return;
            bool trading = floor == 3;
            RenderSettings.ambientSkyColor = trading ? new Color(.617f,.626f,.65f) : new Color(.574f,.597f,.619f);
            RenderSettings.ambientEquatorColor = trading ? new Color(.486f,.479f,.464f) : new Color(.46f,.461f,.47f);
            RenderSettings.ambientGroundColor = trading ? new Color(.378f,.325f,.295f) : new Color(.298f,.293f,.287f);

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Floor" + floor + "_Grade" && root.TryGetComponent<Volume>(out var volume))
                    Grade(volume.profile, trading);
                if (root.name == "Floor" + floor + "_Architecture") Polish(root.transform, floor);
                foreach (var lamp in root.GetComponentsInChildren<Light>())
                    Shape(lamp, trading);
            }
            if (boss) Dress(boss);
            Spill(owner.transform, trading);
            if (QualitySettings.realtimeReflectionProbes)
                owner.StartCoroutine(Glazing(owner.transform, trading));
        }

        // The glTF blue channel is close to 1 even on the warden's lining
        // and painted steel. Keep the packed map, but give the finish a diffuse lobe.
        // Clone once per source per rig (not per limb); the room owns these copies.
        static void Dress(Transform visual)
        {
            ProfileResources keep = null;
            var finishes = new Dictionary<Material, Material>();
            foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string rig = renderer.transform.parent.name;
                bool coat = rig == "f4_boss_nda_warden_Rig";
                if (!coat && rig != "f3_boss_leviathan_Rig") continue;
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; ++i)
                {
                    var src = slots[i];
                    if (!src || !src.HasProperty("metallicFactor") || !src.HasProperty("roughnessFactor") ||
                        !src.HasProperty("baseColorFactor") || !src.HasProperty("metallicRoughnessTexture") ||
                        !src.GetTexture("metallicRoughnessTexture")) continue;
                    if (!finishes.TryGetValue(src, out var finish))
                    {
                        if (!keep) keep = visual.gameObject.AddComponent<ProfileResources>();
                        finish = keep.Own(new Material(src) { name = src.name + (coat ? " / oxblood" : " / blued steel") });
                        finish.SetFloat("metallicFactor", coat ? .22f : .54f);
                        finish.SetFloat("roughnessFactor", coat ? 1.24f : 1.05f);
                        finish.SetVector("baseColorFactor", coat
                            ? new Vector4(1.46f, 1.48f, 1.53f, 1f)
                            : new Vector4(1.21f, 1.29f, 1.36f, 1f));
                        finishes.Add(src, finish);
                    }
                    slots[i] = finish;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
        }

        // Keep authored maps, tiling and mesh slots. One copy of each finish
        // belongs to the room, not 600 instances and not a shared asset edit.
        private static void Polish(Transform architecture, int floor)
        {
            var owned = architecture.gameObject.AddComponent<ProfileResources>();
            var finishes = new System.Collections.Generic.Dictionary<Material, Material>();
            string tile = floor == 3 ? "f3_floor" : "f4_floor";
            foreach (Transform slab in architecture)
            {
                if (slab.name != tile || !slab.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var source = renderer.sharedMaterial;
                if (!source) continue;
                if (!finishes.TryGetValue(source, out var surface))
                {
                    if (source.name is not ("Graphite service deck 3" or "Graphite service deck 4"
                        or "SecurityResin" or "SecurityStone")) continue;
                    if (source.HasProperty("baseColorTexture"))
                    {
                        // The imported service tile is a single albedo with
                        // uniform factors. Use URP's box-projected local atlas,
                        // not the default sky at the grazing angle of the floor.
                        surface = owned.Own(new Material(Shader.Find("Universal Render Pipeline/Lit")));
                        surface.name = source.name + " (satin)";
                        surface.SetTexture("_BaseMap", source.GetTexture("baseColorTexture"));
                        surface.SetColor("_BaseColor", floor == 3
                            ? new Color(1.20f,1.08f,.966f) : new Color(1.03f,1f,.971f));
                        surface.SetFloat("_Metallic", .075f);
                        surface.SetFloat("_Smoothness", floor == 3 ? .625f : .567f);
                    }
                    else
                    {
                        surface = owned.Own(new Material(source) { name = source.name + " (satin)" });
                        surface.SetFloat("_Smoothness", source.name == "SecurityStone" ? .685f : .595f);
                        surface.SetFloat("_Metallic", .089f);
                    }
                    finishes.Add(source, surface);
                }
                renderer.sharedMaterial = surface;
            }
        }

        private static void Spill(Transform root, bool trading)
        {
            void Lens(string name, Vector3 point, Vector3 lookAt, Color tint, float flux, float angle, float reach)
            {
                var lamp = new GameObject(name).AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.SetPositionAndRotation(point, Quaternion.LookRotation(lookAt - point));
                lamp.type = LightType.Spot;
                lamp.shadows = LightShadows.None;
                lamp.range = reach;
                lamp.spotAngle = angle;
                lamp.innerSpotAngle = .32f * angle;
                lamp.color = tint;
                lamp.intensity = flux;
            }
            Color warm = new(1f, .812f, .583f);
            Color cool = new(.518f, .813f, 1f);
            if (trading)
            {
                // Three physical task rails. Both edges give some indirect
                // light to the acoustic ceiling above the dealing desks.
                foreach (float z in new[] { 12.20f, 6.20f, .20f })
                    foreach (float x in new[] { -11.12f, -18.93f })
                        Lens("Rail uplight", new(x,3.012f,z), new(x,4.14f,z), warm, 1.68f, 151f, 4.65f);
            }
            else
            {
                foreach (float z in new[] { 16f, 8f, 0f, -8f })
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var origin = new Vector3(1.989f * side, 1.24f, z + .147f);
                        Lens("Portal spill", origin, new(1.76f * side, .013f,z + .36f), cool, 1.84f, 104f, 2.8f);
                    }
                Lens("Desk grazing light", new(-4.77f, 2.97f, 15.58f), new(-4.13f,.043f,14.40f), warm, 11f, 66f, 4.65f);
                Lens("Post return", new(-4.33f, 2.59f, 14.29f), new(-6.87f,1.51f,14.18f), warm, 11.6f, 83f, 4.51f);
            }
        }


        private static void Grade(VolumeProfile grade, bool trading)
        {
            if (grade.TryGet<ColorAdjustments>(out var colour))
            {
                colour.postExposure.Override(trading ? .283f : .198f);
                colour.contrast.Override(trading ? 4.7f : 6.3f);
                colour.saturation.Override(trading ? 6f : 3f);
            }
            if (grade.TryGet<Bloom>(out var bloom))
            {
                bloom.threshold.Override(1.39f);
                bloom.scatter.Override(.52f);
                bloom.intensity.Override(trading ? .155f : .116f);
                bloom.maxIterations.Override(6);
                bloom.tint.Override(trading ? new Color(1f,.88f,.76f) : new Color(.9f,.96f,1f));
            }
            if (!grade.TryGet<SplitToning>(out var split)) split = grade.Add<SplitToning>();
            split.shadows.Override(trading ? new Color(.481f,.505f,.515f) : new Color(.478f,.502f,.527f));
            split.highlights.Override(trading ? new Color(.57f,.515f,.452f) : new Color(.543f,.516f,.476f));
            split.balance.Override(4f);
            if (!grade.TryGet<LiftGammaGain>(out var curve)) curve = grade.Add<LiftGammaGain>();
            curve.gamma.Override(trading ? new Vector4(1.012f,1f,.993f,.064f) : new Vector4(1.008f,1f,.997f,.046f));
            curve.gain.Override(trading ? new Vector4(1.036f,1.015f,.971f,.012f) : new Vector4(1.026f,1.013f,.984f,.016f));
            if (!grade.TryGet<Vignette>(out var edge)) edge = grade.Add<Vignette>();
            edge.intensity.Override(.108f);
            edge.smoothness.Override(.47f);
            if (!grade.TryGet<FilmGrain>(out var grain)) grain = grade.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(trading ? .057f : .042f);
        }

        // One fixture per stage casts the moving penumbra; the other washes
        // stay unshadowed. In particular don't put a point shadow on the reactor.
        internal static void KeyLight(Light lamp, Color tint)
        {
            lamp.color = tint;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = .89f;
            lamp.shadowBias = .035f;
            lamp.shadowNormalBias = .15f;
            lamp.shadowCustomResolution = 512;
            lamp.GetUniversalAdditionalLightData().usePipelineSettings = false;
        }

        private static void Shape(Light lamp, bool trading)
        {
            string key = lamp.name;
            var position = lamp.transform.position;
            bool west = position.x < 0f;
            void Pool(Color colour, float intensity, float cone)
            {
                lamp.color = colour;
                lamp.intensity = intensity;
                lamp.spotAngle = cone;
                lamp.innerSpotAngle = .44f * cone;
            }
            var amber = new Color(1f,.766f,.527f);
            var paper = new Color(1f,.884f,.738f);
            var steel = new Color(.605f,.833f,1f);
            if (trading && key == "Inspection wash")
            {
                KeyLight(lamp, new Color(.715f, .875f, 1f));
                return;
            }
            if (!trading && key == "Gallery cross light" && west && position.z > -13f)
            {
                lamp.transform.rotation = Quaternion.LookRotation(new Vector3(.26f, 1.4f, -14.94f) - position);
                lamp.intensity = 147f;
                lamp.range = 14.5f;
                lamp.spotAngle = 65f;
                lamp.innerSpotAngle = 28f;
                KeyLight(lamp, new Color(.66f, .829f, 1f));
                return;
            }
            if (key == "CeilingLight")
            {
                Pool(west ? paper : steel, trading ? 5.2f : 9f, 85f);
                return;
            }
            if (trading)
            {
                if (key.StartsWith("ConcourseWash", System.StringComparison.Ordinal))
                    Pool(west ? amber : new Color(.87f,.951f,1f), west ? 54f : 31f, west ? 74f : 68f);
                else if (key == "TradingAisleCove") Pool(amber, 35f, 91f);
                else if (key == "TradingWestCove") Pool(paper, 14f, 96f);
                else if (key == "TradingAcousticWall") Pool(amber, 26f, 38f);
                else if (key == "TradingTask") Pool(paper, 45f, 64f);
                else if (key == "RackAisleFill")
                {
                    lamp.color = new Color(.61f,.847f,1f);
                    lamp.intensity = 5.38f;
                }
                else if (key == "EntryWayfinding") Pool(paper, 13f, 77f);
            }
            else
            {
                if (key == "SecurityRoute")
                    Pool(position.z > 15f ? paper : new Color(.864f,.966f,1f), 91f, 65f);
                else if (key == "PassageWallWash")
                    Pool(west ? amber : steel, west ? 14f : 9.5f, 97f);
                else if (key == "CheckpointDeskTask") Pool(paper, 20f, 66f);
                else if (key == "Visitor wash") Pool(amber, 28f, 81f);
                else if (key == "SecurityGateWash") Pool(west ? paper : steel, 65f, 54f);
                else if (key == "CounterRim") Pool(amber, 24f, 78f);
            }
        }

        // Resolve one room at a time, across multiple frames. These are local,
        // static reflections: no continuous camera feed or per-frame rebakes.
        private static IEnumerator Glazing(Transform owner, bool trading)
        {
            yield return null;
            var rooms = new (string id, Vector3 eye, Vector3 size)[]
            {
                ("Arrival", new Vector3(0, 1.94f, 13.4f), new Vector3(16f, 9f, 23f)),
                (trading ? "Exchange" : "Check-in", new Vector3(-12.4f, 1.92f, 9.4f), new Vector3(25f, 9f, 29f)),
                (trading ? "Cold aisle" : "Records", new Vector3(13.6f, 2.11f, 8.6f), new Vector3(25f, 9f, 31f)),
                ("Gallery", new Vector3(0, 2.16f, -10.6f), new Vector3(49f, 10f, 29f))
            };
            foreach (var room in rooms)
            {
                var node = new GameObject("Local reflection: " + room.id);
                node.SetActive(false);
                node.transform.SetParent(owner, false);
                node.transform.position = room.eye;
                var probe = node.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.size = room.size;
                probe.center = Vector3.up * (room.size.y * .5f - room.eye.y - .22f);
                probe.resolution = 128;
                probe.nearClipPlane = .36f;
                probe.farClipPlane = 35f;
                probe.cullingMask = 1; // Architecture, furniture and glass only. No UI or hand camera.
                probe.blendDistance = 2.26f;
                probe.boxProjection = true;
                probe.hdr = true;
                probe.intensity = 0f;
                node.SetActive(true);
                int pass = probe.RenderProbe();
                if (pass < 0) continue;
                while (probe && !probe.IsFinishedRendering(pass)) yield return null;
                if (!probe) continue;
                float age = 0f;
                while (age < 1f)
                {
                    age += Time.unscaledDeltaTime * 5f;
                    probe.intensity = Mathf.SmoothStep(0f, .86f, age);
                    yield return null;
                }
            }
        }
    }
}
