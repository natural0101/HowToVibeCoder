using UnityEngine;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;

namespace HowToVibeCoder.Entities
{
    internal static class Floor1ProjectileBounds
    {
        // Floor1_Layout's 76 m square and ceiling, plus the ground hall below the atrium.
        private const float HalfWidth = 38f, GroundHallY = -3.8f, CeilingY = 11.2f;
        internal static bool Contains(Vector3 point) =>
            Mathf.Abs(point.x) <= HalfWidth && Mathf.Abs(point.z) <= HalfWidth &&
            point.y >= GroundHallY && point.y <= CeilingY;
    }

    // One reusable, depth-tested world-space warning per attacker. No hitboxes or timers here:
    // the attack state supplies its own origin, locked direction and remaining wind-up.
    internal sealed class AttackWindupCue
    {
        private static Material _material;
        private LineRenderer _line;
        public static Material Material
        {
            get
            {
                // Keep the vertex tint (including the HR director's locked lanes) visible without scene lighting.
                if (!_material) _material = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(1.8f, 1.8f, 1.8f, 1f));
                return _material;
            }
        }

        private void Prepare(Transform owner, int count, bool loop, float progress)
        {
            if (!_line)
            {
                var cue = new GameObject("Attack wind-up");
                cue.transform.SetParent(owner, false);
                _line = cue.AddComponent<LineRenderer>();
                _line.sharedMaterial = Material;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.receiveShadows = false;
                _line.useWorldSpace = true;
            }
            _line.enabled = true;
            _line.loop = loop;
            _line.positionCount = count;
            _line.startWidth = _line.endWidth = Mathf.Lerp(.055f, .14f, progress);
            _line.startColor = _line.endColor = Color.Lerp(new Color(1f, .36f, .06f), new Color(1f, .8f, .42f), progress);
        }

        public void Aim(Transform owner, Vector3 start, Vector3 end, float progress)
        {
            Prepare(owner, 2, false, progress);
            _line.SetPosition(0, start);
            _line.SetPosition(1, end);
        }

        public void Radius(Transform owner, float radius, float progress)
        {
            RadiusAt(owner, owner.position + Vector3.up * .09f, radius, progress);
        }

        public void RadiusAt(Transform owner, Vector3 center, float radius, float progress)
        {
            const int segments = 48;
            Prepare(owner, segments, true, progress);
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                _line.SetPosition(i, center + radius * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            }
        }

        public void Hide() { if (_line) _line.enabled = false; }
    }

    // One depth-tested mesh per radial attack: the rim advertises reach, the disc advertises time.
    internal sealed class BossGroundWarning : MonoBehaviour
    {
        private const int Segments = 64;
        private const int Stride = 5; // Moving fill edge, two hot rim vertices, two dark keyline vertices.
        private const int Center = Segments * Stride;
        private readonly Vector2[] _circle = new Vector2[Segments];
        private readonly Vector3[] _vertices = new Vector3[Center + 1];
        private Mesh _mesh;
        private Material _surface;

        internal static BossGroundWarning Create(Transform parent, Color tint)
        {
            var go = new GameObject("Ground impact warning");
            go.transform.SetParent(parent, false);
            var warning = go.AddComponent<BossGroundWarning>();
            warning.Build(tint);
            warning.Hide();
            return warning;
        }

        private void Build(Color tint)
        {
            var colors = new Color[_vertices.Length];
            var uv = new Vector2[_vertices.Length];
            var triangles = new int[Segments * 21]; // Fill fan and three perimeter strips.
            colors[Center] = new Color(tint.r, tint.g, tint.b, .31f);
            Color rim = Color.Lerp(tint, Color.white, .22f) * 2.2f;
            rim.a = 1f;
            for (int i = 0, t = 0; i < Segments; i++)
            {
                float angle = i * (2f * Mathf.PI / Segments);
                _circle[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int current = i * Stride, next = (i + 1) % Segments * Stride;
                colors[current] = new Color(tint.r, tint.g, tint.b, .65f);
                colors[current + 1] = colors[current + 2] = rim;
                colors[current + 3] = colors[current + 4] = new Color(.035f, .012f, .008f, 1f);
                triangles[t++] = Center; triangles[t++] = next; triangles[t++] = current;
                for (int band = 1; band <= 3; band++)
                {
                    int a = current + band, b = next + band;
                    triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                    triangles[t++] = a + 1; triangles[t++] = b; triangles[t++] = b + 1;
                }
            }
            // Sample the solid center of the unlit ordnance profile; geometry supplies the edges.
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.5f, .5f);
            _mesh = new Mesh { name = "Impact footprint" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.colors = colors;
            _mesh.uv = uv;
            _mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _surface = new Material(BossOrdnance.Profile(1));
            _surface.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _surface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Show(Vector3 groundCenter, float radius, float progress)
        {
            transform.position = groundCenter + Vector3.up * .06f;
            // Work in world metres even when the owner leaps, rotates or has nonuniform scale.
            Vector3 right = transform.InverseTransformVector(Vector3.right * radius);
            Vector3 forward = transform.InverseTransformVector(Vector3.forward * radius);
            float fill = .96f * Mathf.Clamp01(progress);
            for (int i = 0; i < Segments; i++)
            {
                Vector3 edge = right * _circle[i].x + forward * _circle[i].y;
                int v = i * Stride;
                _vertices[v] = edge * fill;
                _vertices[v + 1] = edge * .96f;
                _vertices[v + 2] = edge * .98f;
                _vertices[v + 3] = edge * .985f;
                _vertices[v + 4] = edge;
            }
            _mesh.vertices = _vertices;
            _mesh.RecalculateBounds();
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        internal void Hide() { if (gameObject.activeSelf) gameObject.SetActive(false); }

        private void OnDestroy()
        {
            if (Application.isPlaying) { Destroy(_mesh); Destroy(_surface); }
            else { DestroyImmediate(_mesh); DestroyImmediate(_surface); }
        }
    }

    public static class BossOrdnance
    {
        static readonly Material[] Profiles = new Material[4];
        public static Material Profile(int index)
        {
            if (!Profiles[index])
            {
                Profiles[index] = new Material(Resources.Load<Shader>("Shaders/AtriumParticles"));
                Profiles[index].SetFloat("_Mode", index);
                if(index!=0) Profiles[index].SetFloat("_Dst",1);
            }
            return Profiles[index];
        }

        static ParticleSystem Layer(Transform parent, string name, int profile, Color tint,
            float life, float size, float speed, float rate, int burst, float growth, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = rate > 0;
            main.duration = main.loop ? 2 : .1f;
            main.startColor = tint;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(size*.75f,size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed*.55f,speed);
            main.startRotation = new ParticleSystem.MinMaxCurve(-3f,3f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = .012f;
            shape.angle = angle;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            if (burst > 0) emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)burst)});
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(profile == 0 ? Color.gray : Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(0,1)});
            fade.color = grad;
            var scale = ps.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0,1,1,growth));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Profile(profile);
            if (profile == 1 && speed > 3) {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .038f;
                renderer.lengthScale = 1.2f;
            }
            ps.Play();
            return ps;
        }

        static Material scorch;
        public static void Scorch(Vector3 point)
        {
            if(!Physics.Raycast(point+Vector3.up*.25f,Vector3.down,out var hit,4,~0,QueryTriggerInteraction.Ignore)) return;
            var mark=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var col=mark.GetComponent<Collider>(); col.enabled=false; Object.Destroy(col);
            mark.name="Blast scorch";
            mark.transform.SetPositionAndRotation(hit.point+hit.normal*.005f,Quaternion.FromToRotation(Vector3.up,hit.normal));
            mark.transform.localScale=new Vector3(.58f,.002f,.49f);
            if(!scorch) scorch=new Material(Shader.Find("Universal Render Pipeline/Lit")) {color=new Color(.065f,.06f,.055f)};
            mark.GetComponent<Renderer>().sharedMaterial=scorch;
            Object.Destroy(mark,24);
        }
        public static void PropImpact(Vector3 point,bool electric)
        {
            var go=new GameObject("Prop impact");
            go.transform.SetPositionAndRotation(point,Quaternion.LookRotation(Vector3.up));
            Layer(go.transform,"Dust",0,new Color(.46f,.42f,.38f,.5f),.7f,.075f,.8f,0,6,2,38);
            Layer(go.transform,"Fragments",1,electric?new Color(.1f,3,4):new Color(.9f,.59f,.32f),.43f,.035f,4,0,15,.2f,65);
            Object.Destroy(go,1);
        }

        public static void Exhaust(Transform rocket)
        {
            var nozzle = new GameObject("Motor exhaust").transform;
            nozzle.SetParent(rocket,false);
            nozzle.localPosition = Vector3.back*.31f;
            nozzle.localRotation = Quaternion.Euler(0,180,0);
            Layer(nozzle,"Turbulent wake",0,new Color(.63f,.66f,.69f,.83f),.78f,.22f,1,115,0,4,22);
            Layer(nozzle,"Incandescent grit",1,new Color(1,.38f,.06f),.32f,.036f,5,85,0,.2f,16);
            Layer(nozzle,"Motor flame",1,new Color(5,2,.28f),.09f,.16f,2,110,0,.22f,6);
            var light=nozzle.gameObject.AddComponent<Light>();
            light.color=new Color(1,.34f,.06f); light.intensity=3; light.range=3;
        }

        public static GameObject Impact(Vector3 pos, Vector3 outward)
        {
            if (!float.IsFinite(pos.sqrMagnitude)) return null;
            outward = outward.normalized;
            var go = new GameObject("Ordnance airburst");
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(outward.sqrMagnitude > 0f ? outward : Vector3.up));
            Layer(go.transform,"Rolling smoke",0,new Color(.39f,.32f,.29f,.9f),1.15f,.55f,2.6f,0,23,3,80);
            Layer(go.transform,"Hot fragments",1,new Color(1,.32f,.045f),.56f,.073f,9,0,68,.14f,78);
            Layer(go.transform,"Ignition",1,new Color(1,.58f,.19f),.19f,1.4f,.3f,0,3,1.4f,40);
            Layer(go.transform,"Pressure front",3,new Color(1.8f,.65f,.16f,.64f),.35f,.32f,0,0,1,12,0);
            // URP may attach UniversalAdditionalLightData, which requires Light.
            // Own the short flash on a child so its dependent components die together;
            // the smoke/fragment parent keeps its independent 1.4-second lifetime.
            var flashRoot=new GameObject("Ignition flash");flashRoot.transform.SetParent(go.transform,false);
            var flash=flashRoot.AddComponent<Light>();
            flash.range=6; flash.color=new Color(1,.38f,.09f); flash.intensity=6;
            if(Application.isPlaying) {Object.Destroy(flashRoot,.11f); Object.Destroy(go,1.4f);}
            return go;
        }
    }

    public sealed class BossHunterDrone : MonoBehaviour, IDamageable
    {
        private const float LockWarningSeconds = 0.85f;
        private static readonly Color TrackingColor = new Color(.8f, .09f, .05f, .48f);
        private static readonly Color LockColor = new Color(1f, .29f, .05f);
        private static readonly Color FiringColor = new Color(1f, .88f, .55f);
        ElevatorBossController owner;
        bool warned;
        float phase, age, cooldown, health=28;
        LineRenderer laser;
        public static BossHunterDrone Deploy(ElevatorBossController boss,float offset,Vector3 aim)
        {
            var go = new GameObject("Hunter drone");
            var drone=go.AddComponent<BossHunterDrone>();
            drone.owner=boss; drone.phase=offset; drone.cooldown=2.1f+offset*.2f;
            Instantiate(boss.DronePrefab,go.transform,false);
            go.AddComponent<BoxCollider>().size=new Vector3(.54f,.18f,.38f);
            drone.laser=go.AddComponent<LineRenderer>();
            drone.laser.sharedMaterial=AttackWindupCue.Material;
            drone.laser.positionCount=2;
            drone.laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drone.laser.receiveShadows = false;
            drone.laser.useWorldSpace = true;
            bool aimed = drone.Track(aim, Mathf.Infinity);
            drone.UpdateSight(aimed ? Mathf.Min(HunterPulse.Range, Vector3.Distance(drone.Muzzle, aim)) : 0f);
            return drone;
        }

        private Vector3 Muzzle => transform.position + transform.forward * .33f;

        private void UpdateSight(float distance)
        {
            // Thin searching beam; solid amber at target lock, then a short bright firing cue.
            float lockProgress = 1f - Mathf.Clamp01(cooldown / LockWarningSeconds);
            float firingCue = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.7f, 1f, lockProgress));
            Color color = warned ? Color.Lerp(LockColor, FiringColor, firingCue) : TrackingColor;
            laser.startColor = laser.endColor = color;
            laser.startWidth = warned ? Mathf.Lerp(.052f, .095f, firingCue) : .016f;
            laser.endWidth = warned ? laser.startWidth : .01f;
            Vector3 muzzle = Muzzle;
            Vector3 direction = transform.forward;
            Vector3 end = Physics.Raycast(muzzle, direction, out var hit, distance, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point : muzzle + direction * distance;
            laser.SetPosition(0, muzzle);
            laser.SetPosition(1, end);
        }

        bool Track(Vector3 aim, float maxTravel)
        {
            float arc=age*.74f+phase;
            Vector3 perch=owner.transform.position+new Vector3(1.85f*Mathf.Cos(arc),2.05f+.34f*Mathf.Sin(arc*2+.3f),-1+.73f*Mathf.Sin(arc));
            transform.position = Vector3.MoveTowards(transform.position, perch, maxTravel);
            Vector3 direction = (aim - transform.position).normalized;
            if (!(direction.sqrMagnitude > 0f)) return false;
            transform.rotation = Quaternion.LookRotation(direction);
            return true;
        }
        void Update()
        {
            if(!owner || !owner.IsInCombat){Destroy(gameObject);return;}
            var state = GameStateManager.Instance;
            if (state && state.CurrentScreen != GameScreen.Playing) return;
            var player=PlayerFPSController.Instance;
            if(!player)return;
            cooldown -= Time.deltaTime;
            float sightDistance = HunterPulse.Range;
            if (!warned)
            {
                age += Time.deltaTime;
                var aim = player.transform.position + Vector3.up + Vector3.right * Mathf.Sin(age * 3 + phase) * Mathf.Clamp01(cooldown - .2f);
                if (!Track(aim, 6f * Time.deltaTime))
                {
                    // No firing lane yet. Allow the full warning when a target is reacquired.
                    cooldown = Mathf.Max(cooldown, LockWarningSeconds);
                    UpdateSight(0f);
                    return;
                }
                if (cooldown <= LockWarningSeconds)
                {
                    // Hover through release: moving the muzzle would sweep the advertised dodge lane.
                    warned = true;
                    HowToVibeCoder.Audio.StudioAudioSystem.Instance?.PlaySfxAtPoint("solder_zap",transform.position,.35f,1.8f);
                }
                else sightDistance = Mathf.Min(sightDistance, Vector3.Distance(Muzzle, aim));
            }
            UpdateSight(sightDistance);
            if(cooldown<=0){
                HunterPulse.Fire(Muzzle, transform.forward);
                warned=false; cooldown=4.5f;
            }
        }
        public bool ApplyDamage(DamageInfo info){
            if(health<=0)return false;
            health-=info.Amount;
            if(health<=0){BossOrdnance.Impact(transform.position,Vector3.up);Destroy(gameObject);}
            return true;
        }
    }

    public sealed class HunterPulse : MonoBehaviour
    {
        private const float Speed = 14f;
        private const float Lifetime = 2f;
        internal const float Range = Speed * Lifetime;
        float age;
        public static void Fire(Vector3 pos,Vector3 dir){
            dir = dir.normalized;
            if (!Floor1ProjectileBounds.Contains(pos) || !(dir.sqrMagnitude > 0f)) return;
            var go=new GameObject("Hunter plasma bolt");
            go.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(dir));
            var line=go.AddComponent<LineRenderer>();
            line.useWorldSpace=false;line.positionCount=2;line.sharedMaterial=BossOrdnance.Profile(1);
            line.startColor=line.endColor=new Color(4,.07f,.19f);
            line.startWidth=.075f;line.endWidth=.025f;
            line.SetPosition(0,Vector3.zero);line.SetPosition(1,Vector3.back*.32f);
            go.AddComponent<HunterPulse>();
        }
        void Update(){
            var state = GameStateManager.Instance;
            if (state && state.CurrentScreen != GameScreen.Playing) return;
            float flightTime = Mathf.Min(Time.deltaTime, Lifetime - age);
            float step = Speed * flightTime;
            age += flightTime;
            Vector3 position = transform.position;
            if (!Floor1ProjectileBounds.Contains(position)) { Destroy(gameObject); return; }
            if(Physics.Raycast(position,transform.forward,out var hit,step,~0,QueryTriggerInteraction.Ignore)){
                if (Floor1ProjectileBounds.Contains(hit.point))
                    hit.collider.GetComponentInParent<PlayerFPSController>()?.TakeDamage(20,position);
                Destroy(gameObject);return;
            }
            Vector3 next = position + transform.forward * step;
            if (age >= Lifetime || !Floor1ProjectileBounds.Contains(next)) { Destroy(gameObject); return; }
            transform.position = next;
        }
    }
}
