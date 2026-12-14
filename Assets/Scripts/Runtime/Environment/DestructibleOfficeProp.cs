using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using UnityEngine;

namespace HowToVibeCoder.EnvironmentFX
{
    public sealed class DestructibleOfficeProp : MonoBehaviour, IDamageable
    {
        const int MaxLooseDebris = 32;
        static readonly List<GameObject> LooseDebris = new List<GameObject>(MaxLooseDebris);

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
            // This chair is the permanent seat anchor of a playable workstation.
            if (n == "f1_ergo_chair" && t.GetComponentInParent<InteractableStation>() is { Kind: StationKind.GalleyWorkstation }) return;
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

        // Some authored chairs already have this component serialized on the
        // wrapper, before Bind sees the child mesh. Guard the actual detach path.
        bool FixedSeat => name == InteractableStation.WorkSeat || transform.Find("Desk form");

        bool SoloLobby => gameObject.scene.name == "Floor1_Entropic" &&
            (!Coop.LanCoopSession.Instance || !Coop.LanCoopSession.Instance.IsCoopActive);

        public bool ApplyDamage(DamageInfo hit)
        {
            if (hit.Amount <= 0f || (SoloLobby && (hit.Kind == DamageKind.Net || FixedSeat))) return false;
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
            Vector3 kick = (direction.normalized + Vector3.up * .35f) * speed;
            body.linearVelocity = Vector3.ClampMagnitude(body.linearVelocity + kick, 8f);
            Vector3 lever = Vector3.ClampMagnitude(point - body.worldCenterOfMass, .6f);
            Vector3 spin = Vector3.Cross(lever, kick) * 2f + Random.onUnitSphere * 2f;
            body.angularVelocity = Vector3.ClampMagnitude(body.angularVelocity + spin, 7f);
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
            LooseDebris.RemoveAll(item => !item);
            if (LooseDebris.Count >= MaxLooseDebris) return;
            // Dislodge the actual tabletop mug once, from its authored place.
            var desk = transform.parent;
            if (desk && (Electronic || name == "f1_keyboard_75" || name == "f1_mouse"))
            {
                var cup = desk.Find("porcelain_cup");
                if (cup && (cup.position - transform.position).sqrMagnitude <= 2.25f)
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
            var folder = bin && LooseDebris.Count < MaxLooseDebris
                ? GameAssetRegistry.Instance?.GetModel("Floor1_AAA", "intake_folders") : null;
            if (folder)
            {
                var packet = Instantiate(folder, top, transform.rotation);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(packet, gameObject.scene);
                Toss(packet, direction, speed, .18f, new Vector3(.23f, .043f, .32f));
            }
            ScatterSheets(gameObject, top, direction, speed, bin ? 3 : 2);
        }

        internal static bool IsLooseDebris(GameObject item) => LooseDebris.Contains(item);

        internal static void SpillFolderSheets(GameObject folder, Vector3 direction, float speed)
        {
            if (!Application.isPlaying || !folder) return;
            var support = folder.GetComponentInChildren<Collider>();
            if (!support) return;
            LooseDebris.RemoveAll(item => !item);
            var bounds = support.bounds;
            ScatterSheets(folder, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z), direction, speed, 3);
        }

        private static void ScatterSheets(GameObject source, Vector3 top, Vector3 direction, float speed, int count)
        {
            // A runtime primitive inherits the built-in Standard shader, not
            // the office's URP paper. Share a single matte stock across the pool.
            var stock = OfficePropChaos.EnsureInstance().Sheet;
            Vector3 forward = HorizontalTravel(direction);
            for (int i = 0; i < count && LooseDebris.Count < MaxLooseDebris; i++)
            {
                float fan = Mathf.Lerp(-40f, 40f, i / (count - 1f)) + Random.Range(-8f, 8f);
                Vector3 travel = Quaternion.Euler(0f, fan, 0f) * forward;
                var page = GameObject.CreatePrimitive(PrimitiveType.Cube);
                page.name = "Loose sheet";
                page.GetComponent<MeshRenderer>().sharedMaterial = stock;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(page, source.scene);
                page.transform.localScale = new Vector3(.21f, .002f, .297f);
                page.transform.SetPositionAndRotation(top + travel * .05f + Vector3.up * (.10f + i * .08f),
                    Quaternion.LookRotation(travel) * Quaternion.Euler(Random.Range(-12f, 12f), 0f, fan * .18f));
                Toss(page, travel, speed, .008f, Vector3.one);
            }
        }

        private static Vector3 HorizontalTravel(Vector3 direction)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
            return horizontal.sqrMagnitude > .0001f ? horizontal.normalized
                : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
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
            loose.useGravity = true;
            loose.mass = mass;
            loose.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            bool paper = mass < .02f;
            loose.linearDamping = paper ? 1.8f : .22f;
            loose.angularDamping = paper ? 1.25f : .35f;
            loose.maxAngularVelocity = 12f;
            Vector3 travel = HorizontalTravel(direction);
            Vector3 roll = Vector3.Cross(Vector3.up, travel);
            Vector3 kick = travel * Random.Range(.58f, .82f) + roll * Random.Range(-.15f, .15f)
                + Vector3.up * (paper ? Random.Range(.74f, 1f) : Random.Range(.42f, .65f));
            loose.linearVelocity = kick * Mathf.Clamp(speed, 1f, 6f);
            loose.angularVelocity = (roll + travel * Random.Range(-.55f, .55f)).normalized
                * Mathf.Clamp(speed / Mathf.Sqrt(mass), 4f, 11f);
            LooseDebris.Add(item);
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
                if (prop && seen.Add(prop) && !(prop.SoloLobby && prop.FixedSeat))
                    prop.Scatter(point, dir, Mathf.Lerp(6f, 2f, Vector3.Distance(point, center) / radius));
                if (glass && seen.Add(glass))
                    glass.Shatter(point, dir);
            }
        }
    }
}

