using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace HowToVibeCoder.Entities
{
    public sealed class NorthLiftLighting : MonoBehaviour
    {
        Light[] fixtures;
        LineRenderer[] beams;
        float[] baseline;
        Light[] office;
        float[] officeBase;
        float blend;
        float attackBlend;
        Volume grade;
        void CreateGrade(){
            var zone=new GameObject("North lift camera grade");
            zone.transform.SetParent(transform,false);
            zone.transform.position=new Vector3(0,3,-14.8f);
            var bounds=zone.AddComponent<BoxCollider>();
            bounds.isTrigger=true; bounds.size=new Vector3(14,8,16);
            grade=zone.AddComponent<Volume>();
            // The main camera evaluates Default volumes. Ignore triggers in projectile queries.
            zone.layer=0;
            grade.isGlobal=false; grade.priority=8; grade.blendDistance=2;
            var profile=grade.profile;
            var exposure=profile.Add<ColorAdjustments>();
            exposure.postExposure.Override(-.92f);
            exposure.contrast.Override(22);
            var split=profile.Add<SplitToning>();
            split.shadows.Override(new Color32(94,131,155,255));
            split.highlights.Override(new Color32(137,130,121,255));
            split.balance.Override(12);
        }
        void Start(){Sample(0,0);}
        void Update(){
            var boss=ElevatorBossController.Instance;
            bool active=boss && boss.isActiveAndEnabled && (boss.IsInCombat || boss.State==ElevatorBossState.IntroSpeech);
            float target=active ? 1f : 0f;
            if (active && boss.State == ElevatorBossState.StunnedWallCrash) target = .25f;
            blend=Mathf.MoveTowards(blend,target,Time.deltaTime*.85f);
            bool winding = active && boss.IsWindingAttack;
            attackBlend = Mathf.MoveTowards(attackBlend, winding ? 1f : 0f, Time.deltaTime * (winding ? 5f : 3f));
            ApplyLighting(blend, Time.time, attackBlend);
        }

        // The showcase samples the ordinary combat look at a fixed time, independent of live attacks.
        public void Sample(float amount, float time) => ApplyLighting(Mathf.Clamp01(amount), time, 0f);

        void ApplyLighting(float amount, float time, float warning){
            if(fixtures==null){
                CreateGrade();
                fixtures=GetComponentsInChildren<Light>();
                baseline=new float[fixtures.Length];
                beams=new LineRenderer[fixtures.Length];
                for(int i=0;i<fixtures.Length;i++){
                    var l=fixtures[i]; baseline[i]=l.intensity;
                    var beam=l.gameObject.AddComponent<LineRenderer>();
                    beams[i]=beam;
                    beam.sharedMaterial=BossOrdnance.Profile(2);
                    beam.useWorldSpace=false;
                    beam.startWidth=.2f;beam.endWidth=2.4f;
                    beam.positionCount=2;beam.SetPosition(0,Vector3.zero);beam.SetPosition(1,Vector3.forward*4.6f);
                }
                office=System.Array.FindAll(FindObjectsByType<Light>(FindObjectsSortMode.None),l=>
                    !l.transform.IsChildOf(transform) && Mathf.Abs(l.transform.position.x)<9 && l.transform.position.z < -8 && l.transform.position.z > -22 && l.transform.position.y>2.6f);
                officeBase=new float[office.Length];
                for(int i=0;i<office.Length;i++)officeBase[i]=office[i].intensity;
            }
            grade.weight=.67f+.33f*amount;
            // Only the amber key and crimson flank signal an attack. Keep the cool silhouette readable.
            float breath = .5f + .5f * Mathf.Sin(time * 2.6f);
            for (int i = 0; i < fixtures.Length; i++)
            {
                var lamp = fixtures[i];
                if (!lamp) continue;
                var tint = lamp.color;
                bool warm = tint.r > tint.b;
                float combatGain = warm ? .18f + .20f * breath : .28f;
                lamp.intensity = baseline[i] * (1f + amount * combatGain + (warm ? .65f * warning : 0f));
                tint.a = warm ? .22f + .14f * warning : .22f;
                beams[i].startColor = beams[i].endColor = tint;
            }
            for(int i=0;i<office.Length;i++)if(office[i])office[i].intensity=officeBase[i]*(1-.48f*amount);
        }

        void OnDisable()
        {
            blend = attackBlend = 0f;
            if (fixtures == null) return;
            for (int i = 0; i < fixtures.Length; i++)
            {
                if (fixtures[i]) fixtures[i].intensity = baseline[i];
                if (beams[i]) beams[i].enabled = false;
            }
            for (int i = 0; i < office.Length; i++)
                if (office[i]) office[i].intensity = officeBase[i];
            if (grade) grade.enabled = false;
        }

        void OnEnable()
        {
            if (!grade) return;
            grade.enabled = true;
            foreach (var beam in beams) if (beam) beam.enabled = true;
            Sample(0f, 0f);
        }
    }
}
