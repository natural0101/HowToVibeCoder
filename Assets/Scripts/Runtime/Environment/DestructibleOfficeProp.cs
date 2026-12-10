using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.EnvironmentFX
{
    public sealed class DestructibleOfficeProp : MonoBehaviour, IDamageable
    {
        Rigidbody body;
        bool fried;
        public bool Electronic => name.Contains("monitor") || name.Contains("pc_tower");

        public static void Bind(Transform t)
        {
            string n = t.name.ToLowerInvariant();
            if (!(n == "f1_monitor_38" || n == "f1_monitor_27_vert" || n == "f1_pc_tower" ||
                  n == "f1_keyboard_75" || n == "f1_mouse" || n == "f1_ergo_chair" ||
                  n.EndsWith("_trashbin") || n.EndsWith("_officechair") ||
                  n == "f1_prop_safety_cone" || n == "f1_prop_aframe_repair")) return;
            if (t.GetComponentInParent<DestructibleOfficeProp>() || t.GetComponentInChildren<DestructibleOfficeProp>()) return;
            var meshes = t.GetComponentsInChildren<MeshFilter>();
            if (meshes.Length == 0) return;
            if (!t.GetComponentInChildren<Collider>())
            {
                Bounds bounds = default;
                bool first = true;
                foreach (var mesh in meshes)
                {
                    if (!mesh.sharedMesh) continue;
                    var b = mesh.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z);
                        var p = t.InverseTransformPoint(mesh.transform.TransformPoint(corner));
                        if (first) { bounds = new Bounds(p,Vector3.zero); first=false; } else bounds.Encapsulate(p);
                    }
                }
                var box=t.gameObject.AddComponent<BoxCollider>();
                box.center=bounds.center; box.size=bounds.size;
            }
            t.gameObject.AddComponent<DestructibleOfficeProp>();
        }

        public bool ApplyDamage(DamageInfo hit)
        {
            if (hit.Amount <= 0f) return false;
            Scatter(hit.HitPoint,hit.HitDirection,3.5f);
            return true;
        }

        void Scatter(Vector3 point, Vector3 direction,float speed)
        {
            if (!body)
            {
                if (Application.isPlaying) SpillLooseClutter(direction, speed);
                transform.SetParent(null,true);
                foreach (var hull in GetComponentsInChildren<MeshCollider>()) hull.convex=true;
                if (!TryGetComponent(out body)) body=gameObject.AddComponent<Rigidbody>();
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            }
            body.isKinematic=false;
            body.AddForce((direction.normalized+Vector3.up*.35f)*speed,ForceMode.VelocityChange);
            body.AddTorque(Random.onUnitSphere*5,ForceMode.VelocityChange);
            CancelInvoke(nameof(Settle));
            Invoke(nameof(Settle),6);
            bool losesPower = Electronic && !fried;
            bool firstFloor = gameObject.scene.name == "Floor1_Entropic";
            if (losesPower)
            {
                fried=true;
                var block=new MaterialPropertyBlock();
                foreach(var r in GetComponentsInChildren<MeshRenderer>())
                {
                    if (firstFloor && name.Contains("monitor"))
                    {
                        // The OLED and its metal housing share a mesh, not a material slot.
                        var slots = r.sharedMaterials;
                        for (int i = 0; i < slots.Length; i++)
                        {
                            if (!slots[i] || !slots[i].name.StartsWith("Screen_", System.StringComparison.OrdinalIgnoreCase)) continue;
                            r.GetPropertyBlock(block, i);
                            block.SetColor("_EmissionColor", Color.black);
                            block.SetColor("emissiveFactor", Color.black);
                            block.SetColor("_BaseColor", Color.black);
                            block.SetColor("baseColorFactor", Color.black);
                            r.SetPropertyBlock(block, i);
                        }
                        continue;
                    }
                    r.GetPropertyBlock(block);
                    block.SetColor("_EmissionColor",Color.black);
                    if (firstFloor) block.SetColor("emissiveFactor", Color.black);
                    if(name.Contains("monitor")) block.SetColor("_BaseColor",new Color(.15f,.16f,.18f));
                    r.SetPropertyBlock(block);
                }
            }
            BossOrdnance.PropImpact(point,firstFloor ? losesPower : Electronic);
        }

        private void SpillLooseClutter(Vector3 direction, float speed)
        {
            // Dislodge the actual tabletop mug once, from its authored place.
            var desk = transform.parent;
            if (desk && (Electronic || name == "f1_keyboard_75" || name == "f1_mouse"))
            {
                var cup = desk.Find("porcelain_cup");
                if (cup)
                {
                    cup.SetParent(null, true);
                    Toss(cup.gameObject, direction, speed, .31f, new Vector3(.10f, .094f, .08f));
                }
            }

            bool bin = name.EndsWith("_TrashBin", System.StringComparison.OrdinalIgnoreCase);
            if (!bin && name != "f1_keyboard_75") return;
            var support = GetComponentInChildren<Collider>();
            if (!support) return;
            var bounds = support.bounds;
            var top = new Vector3(bounds.center.x, bounds.max.y + .04f, bounds.center.z);

            // The folder model includes a cover, its documents and a metal clip, in metres.
            var folder = bin ? GameAssetRegistry.Instance?.GetModel("Floor1_AAA", "intake_folders") : null;
            if (folder)
            {
                var packet = Instantiate(folder, top, transform.rotation);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(packet, gameObject.scene);
                Toss(packet, direction, speed, .18f, new Vector3(.23f, .043f, .32f));
            }
            int sheets = bin ? 3 : 2;
            for (int i = 0; i < sheets; i++)
            {
                var page = GameObject.CreatePrimitive(PrimitiveType.Cube);
                page.name = "Loose sheet";
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(page, gameObject.scene);
                page.transform.localScale = new Vector3(.21f, .002f, .297f);
                page.transform.SetPositionAndRotation(top + Vector3.up * (.09f + i * .06f),
                    transform.rotation * Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f));
                Toss(page, direction, speed, .008f, Vector3.one);
            }
        }

        private static void Toss(GameObject item, Vector3 direction, float speed, float mass, Vector3 colliderSize)
        {
            // Authored cup/folder origins are at their base; primitive sheets already have a box.
            if (!item.GetComponentInChildren<Collider>())
            {
                var box = item.AddComponent<BoxCollider>();
                box.size = colliderSize;
                box.center = Vector3.up * (colliderSize.y * .5f);
            }
            if (!item.TryGetComponent(out Rigidbody loose)) loose = item.AddComponent<Rigidbody>();
            loose.isKinematic = false;
            loose.mass = mass;
            loose.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Vector3 side = Vector3.Cross(Vector3.up, direction.normalized) * Random.Range(-.45f, .45f);
            Vector3 kick = direction.normalized * .65f + side + Vector3.up * Random.Range(.48f, .85f);
            loose.AddForce(kick * speed, ForceMode.VelocityChange);
            loose.AddTorque(Random.onUnitSphere * Random.Range(4f, 9f), ForceMode.VelocityChange);
            if (mass < .02f) loose.linearDamping = 1.6f;
            Destroy(item, Random.Range(4f, 5.5f));
        }

        void Settle()
        {
            body.linearVelocity=body.angularVelocity=Vector3.zero;
            body.Sleep(); body.isKinematic=true;
        }

        public static void Blast(Vector3 center, float radius)
        {
            if (!(radius > 0f) || float.IsInfinity(radius)) return;
            var seen = new HashSet<Component>();
            foreach (var col in Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var prop = col.GetComponentInParent<DestructibleOfficeProp>();
                var glass = col.GetComponentInParent<BreakableGlassPanel>();
                if (!prop && !glass) continue;

                // World AABBs include empty space around rotated panes and furniture.
                // ClosestPoint is supported only on primitives and convex meshes.
                bool supportsClosestPoint = col is BoxCollider || col is SphereCollider ||
                    col is CapsuleCollider || (col is MeshCollider mesh && mesh.convex);
                var point = supportsClosestPoint ? col.ClosestPoint(center) : col.bounds.ClosestPoint(center);
                var dir = (col.bounds.center - center).normalized;
                if (prop && seen.Add(prop))
                    prop.Scatter(point, dir, Mathf.Lerp(6f, 2f, Vector3.Distance(point, center) / radius));
                if (glass && seen.Add(glass))
                    glass.Shatter(point, dir);
            }
        }
    }
}

