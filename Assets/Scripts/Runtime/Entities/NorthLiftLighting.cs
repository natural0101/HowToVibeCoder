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
        GameObject gradeZone;
        VolumeProfile gradeProfile;
        InteractableStation cabinPanel;
        MeshRenderer cabinDisplay;
        Light cabinGuide;
        int displaySlot;
        MaterialPropertyBlock authoredDisplay;
        MaterialPropertyBlock signalDisplay;
        float signalLevel = -1f; // -1: authored material, 0: standby amber, 1: escape teal.
        void CreateGrade(){
            gradeZone=new GameObject("North lift camera grade");
            gradeZone.transform.SetParent(transform,false);
            gradeZone.transform.position=new Vector3(0,3,-14.8f);
            var bounds=gradeZone.AddComponent<BoxCollider>();
            bounds.isTrigger=true; bounds.size=new Vector3(14,8,16);
            grade=gradeZone.AddComponent<Volume>();
            // The main camera evaluates Default volumes. Ignore triggers in projectile queries.
            gradeZone.layer=0;
            grade.isGlobal=false; grade.priority=8; grade.blendDistance=2;
            gradeProfile=grade.profile;
            var exposure=gradeProfile.Add<ColorAdjustments>();
            exposure.postExposure.Override(-.92f);
            exposure.contrast.Override(22);
            var split=gradeProfile.Add<SplitToning>();
            split.shadows.Override(new Color32(94,131,155,255));
            split.highlights.Override(new Color32(137,130,121,255));
            split.balance.Override(12);
        }
        void Start(){
            BindCabinDisplay();
            Sample(0,0);
        }

        void BindCabinDisplay()
        {
            foreach (var station in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
            {
                if (station.Kind != StationKind.NorthElevatorCabinEscape || station.gameObject.scene != gameObject.scene) continue;
                foreach (var surface in station.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var materials = surface.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var material = materials[i];
                        if (!material || material.name != "mat_cabin_teal") continue;
                        cabinPanel = station;
                        // Soft bounce on the jamb, visible before turning to face the switch.
                        cabinGuide = new GameObject("Panel courtesy light").AddComponent<Light>();
                        cabinGuide.transform.SetParent(station.transform, false);
                        cabinGuide.transform.position = station.transform.position + new Vector3(-.14f, .09f, .32f);
                        cabinGuide.type = LightType.Point;
                        cabinGuide.shadows = LightShadows.None;
                        cabinGuide.range = 1.24f;
                        cabinGuide.color = new Color(.20f, 1f, .85f);
                        cabinGuide.enabled = false;
                        cabinDisplay = surface;
                        displaySlot = i;
                        authoredDisplay = new MaterialPropertyBlock();
                        surface.GetPropertyBlock(authoredDisplay, i);
                        signalDisplay = new MaterialPropertyBlock();
                        surface.GetPropertyBlock(signalDisplay, i);
                        return;
                    }
                }
            }
        }

        void RestoreCabinDisplay()
        {
            if (cabinDisplay && signalLevel >= 0f)
                cabinDisplay.SetPropertyBlock(authoredDisplay.isEmpty ? null : authoredDisplay, displaySlot);
            if (cabinGuide) cabinGuide.enabled = false;
            signalLevel = -1f;
        }

        // Match the HUD's post-damage sample, even when the player is still outside the lift.
        void LateUpdate()
        {
            if (!cabinPanel || !cabinDisplay) return;
            var boss = ElevatorBossController.Instance;
            if ((!boss || !boss.IsInCombat) && cabinPanel.CanInteract())
            {
                RestoreCabinDisplay();
                return;
            }
            bool open = cabinPanel.isActiveAndEnabled && boss && boss.ShowCabinEscapeCue;
            float next = Mathf.MoveTowards(Mathf.Max(0f, signalLevel), open ? 1f : 0f,
                Time.unscaledDeltaTime * (open ? 9f : 6f));
            if (next == signalLevel) return;
            signalLevel = next;
            if (cabinGuide)
            {
                cabinGuide.enabled = next > 0;
                cabinGuide.intensity = .65f * next;
            }
            var amber = new Color(.52f, .22f, .035f);
            var teal = new Color(.09f, .9f, .72f);
            var tint = Color.Lerp(amber, teal, next);
            var emission = Color.Lerp(amber * .45f, teal * 2.4f, next);
            signalDisplay.SetColor("baseColorFactor", tint);
            signalDisplay.SetColor("_BaseColor", tint);
            signalDisplay.SetColor("emissiveFactor", emission);
            signalDisplay.SetColor("_EmissionColor", emission);
            cabinDisplay.SetPropertyBlock(signalDisplay, displaySlot);
        }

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
        public void Sample(float amount, float time)
        {
            if (!isActiveAndEnabled || float.IsNaN(amount) || !float.IsFinite(time)) return;
            ApplyLighting(Mathf.Clamp01(amount), time, 0f);
        }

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
            if (grade) grade.weight=.67f+.33f*amount;
            // Only the amber key and crimson flank signal an attack. Keep the cool silhouette readable.
            float breath = .5f + .5f * Mathf.Sin(time * 2.6f);
            for (int i = 0; i < fixtures.Length; i++)
            {
                var lamp = fixtures[i];
                var beam = beams[i];
                bool lampOn = lamp && lamp.enabled;
                if (beam && beam.enabled != lampOn) beam.enabled = lampOn;
                if (!lamp) continue;
                var tint = lamp.color;
                bool warm = tint.r > tint.b;
                float combatGain = warm ? .18f + .20f * breath : .28f;
                lamp.intensity = baseline[i] * (1f + amount * combatGain + (warm ? .65f * warning : 0f));
                tint.a = warm ? .22f + .14f * warning : .22f;
                if (beam) beam.startColor = beam.endColor = tint;
            }
            for(int i=0;i<office.Length;i++)if(office[i])office[i].intensity=officeBase[i]*(1-.48f*amount);
        }

        void OnDisable()
        {
            RestoreCabinDisplay();
            blend = attackBlend = 0f;
            if (fixtures == null) return;
            for (int i = 0; i < fixtures.Length; i++)
            {
                if (fixtures[i]) fixtures[i].intensity = baseline[i];
                if (beams[i]) beams[i].enabled = false;
            }
            for (int i = 0; i < office.Length; i++)
                if (office[i]) office[i].intensity = officeBase[i];
            if (gradeZone) gradeZone.SetActive(false);
        }

        void OnEnable()
        {
            if (fixtures == null) return;
            if (gradeZone) gradeZone.SetActive(true);
            Sample(0f, 0f);
        }

        void OnDestroy()
        {
            if (beams != null)
                foreach (var beam in beams) CoreUtils.Destroy(beam);
            // The beams borrow BossOrdnance's shared material; only the instances below are ours.
            if (cabinGuide) CoreUtils.Destroy(cabinGuide.gameObject);
            CoreUtils.Destroy(gradeZone);
            if (gradeProfile)
            {
                foreach (var component in gradeProfile.components) CoreUtils.Destroy(component);
                CoreUtils.Destroy(gradeProfile);
            }
        }
    }
}
