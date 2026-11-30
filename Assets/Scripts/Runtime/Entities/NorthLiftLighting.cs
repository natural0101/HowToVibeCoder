using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace HowToVibeCoder.Entities
{
    public sealed class NorthLiftLighting : MonoBehaviour
    {
        Light[] fixtures;
        float[] baseline;
        Light[] office;
        float[] officeBase;
        float blend;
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
            bool active=boss && (boss.IsInCombat || boss.State==ElevatorBossState.IntroSpeech);
            blend=Mathf.MoveTowards(blend,active?1:0,Time.deltaTime*.85f);
            Sample(blend,Time.time);
        }
        public void Sample(float amount,float time){
            if(fixtures==null){
                CreateGrade();
                fixtures=GetComponentsInChildren<Light>();
                baseline=new float[fixtures.Length];
                for(int i=0;i<fixtures.Length;i++){
                    var l=fixtures[i]; baseline[i]=l.intensity;
                    var beam=l.gameObject.AddComponent<LineRenderer>();
                    beam.sharedMaterial=BossOrdnance.Profile(2);
                    beam.startColor=beam.endColor=new Color(l.color.r,l.color.g,l.color.b,.22f);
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
            for(int i=0;i<fixtures.Length;i++)
                fixtures[i].intensity=baseline[i]*(1+amount*(i==0?.28f:.36f+.28f*Mathf.Sin(time*3+i)));
            for(int i=0;i<office.Length;i++)if(office[i])office[i].intensity=officeBase[i]*(1-.48f*amount);
        }
    }
}
