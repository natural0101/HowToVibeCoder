using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private Mesh _accessPanel;
        private Material[] _backMaterials;
        private Material _occlusion;

        private void GroundContact(Transform parent, Vector3 at, float width, float depth)
        {
            if (!_occlusion)
            {
                var shade = transform.Find("OfficeProps_347/Prop_210_LeatherSofa/ContactShadowAO");
                if (!shade || !shade.TryGetComponent<MeshRenderer>(out var source) || !source.sharedMaterial) return;
                _occlusion = source.sharedMaterial;
            }
            var drop = Node(parent, "Soft contact", at);
            drop.localRotation = Quaternion.Euler(90, 0, 0);
            drop.localScale = new Vector3(width, depth, 1);
            drop.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = drop.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _occlusion;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void VentCabinet(Transform body, MeshRenderer unit)
        {
            GroundContact(body, Vector3.up * .0018f, 1.69f, 1.21f);
            var slots = unit.sharedMaterials;
            for (int i = 0; i < slots.Length; ++i)
            {
                if (!slots[i] || slots[i].name != "VendCabinet") continue;
                var coat = LocalFinish(slots[i]);
                coat.SetColor("baseColorFactor", new Color(2.14f, 2.11f, 2.03f));
                coat.SetFloat("metallicFactor", .29f);
                coat.SetFloat("roughnessFactor", .49f);
                slots[i] = coat;
                unit.sharedMaterials = slots;
                break;
            }
            if (!_accessPanel)
            {
                var alloy = Finish(new Color32(146, 142, 128, 255), true);
                alloy.SetFloat("_Metallic", .41f);
                var paint = Finish(new Color32(100, 111, 111, 255), true);
                paint.SetFloat("_Metallic", .26f);
                var access = new ArchitecturalProfiles();
                void Fold(Material m, float x, float y, float z, float w, float h, float d, float r) =>
                    access.Panel(m, new Vector3(x, y, z), new Vector3(w, h, d), r, .004f, default, 3, 2);
                // Folded back with a sealed upper service cover and a separate
                // removable louvre over the refrigeration unit at the bottom.
                Fold(alloy, 0, 1.097f, -.431f, 1.086f, 1.979f, .013f, .046f);
                Fold(_shell, 0, 1.272f, -.438f, 1.004f, 1.488f, .013f, .041f);
                Fold(paint, 0, 1.272f, -.442f, .981f, 1.466f, .018f, .032f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Fold(alloy, sign * .309f, 1.26f, -.455f, .065f, 1.21f, .022f, .029f);
                    Side(sign);
                }
                Fold(_ink, 0, .325f, -.44f, .919f, .272f, .012f, .023f);
                for (int i = 0; i < 6; ++i)
                    access.Panel(paint, new Vector3(0, .219f + i * .041f, -.451f),
                        new Vector3(.889f, .014f, .04f), .006f, .004f, Quaternion.Euler(-22, 0, 0), 3, 2);
                Fold(alloy, 0, .326f, -.463f, .026f, .294f, .017f, .009f);
                _accessPanel = access.CreateMesh("Folded service cover", out _backMaterials);
                _owned.Add(_accessPanel);

                void Side(int cheek)
                {
                    var q = Quaternion.Euler(0, cheek * 90, 0);
                    access.Panel(paint, new Vector3(.589f * cheek, 1.108f, -.018f),
                        new Vector3(.702f, 1.982f, .013f), .044f, .005f, q);
                    access.Panel(alloy, new Vector3(.596f * cheek, 1.107f, .314f),
                        new Vector3(.022f, 1.895f, .012f), .009f, .004f, q);
                }
            }
            var panel = Node(body, "Service hatch", Vector3.zero);
            panel.gameObject.AddComponent<MeshFilter>().sharedMesh = _accessPanel;
            panel.gameObject.AddComponent<MeshRenderer>().sharedMaterials = _backMaterials;
        }

        private void LightBooth(Transform booth)
        {
            var strip = Node(booth, "Call booth downlight", new Vector3(0, 2.111f, .032f));
            var spot = strip.gameObject.AddComponent<Light>();
            strip.localRotation = Quaternion.Euler(90, 0, 0);
            spot.type = LightType.Spot;
            spot.color = new Color(1f, .869f, .697f);
            spot.innerSpotAngle = 39;
            spot.spotAngle = 72;
            spot.range = 2.42f;
            spot.intensity = 1.3f;
            spot.shadows = LightShadows.None;
            GroundContact(booth, Vector3.up * .0018f, 1.69f, 1.56f);
            if (!booth.TryGetComponent<MeshRenderer>(out var renderer)) return;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; ++i)
            {
                var original = materials[i];
                if (!original || !original.HasProperty("baseColorFactor")) continue;
                float scale = original.name switch {
                    "Booth_CharcoalShell" => 1.52f,
                    "Booth_WalnutSlat" => 1.89f,
                    "Booth_DarkBronze" => 1.76f,
                    "Booth_AcousticFelt" => 1.48f,
                    "Booth_StoolLeather" => 1.54f,
                    _ => 1
                };
                if (scale == 1) continue;
                var finish = LocalFinish(original);
                Color tint = original.GetColor("baseColorFactor") * scale;
                tint.a = 1;
                finish.SetColor("baseColorFactor", tint);
                materials[i] = finish;
            }
            renderer.sharedMaterials = materials;
        }
    }
}
