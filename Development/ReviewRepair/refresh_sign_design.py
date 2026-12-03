from pathlib import Path
from datetime import datetime
import shutil
p=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scripts\Editor\Floor1SceneBuilder.Parity.cs')
s=p.read_text(encoding='utf-8-sig')
old='''            // A single machined 6 mm plate. No picture-frame border, wooden backing or light bar.
            var plate=PlaceModel'''
new='''            // Folded enamel cassette on a concealed rail: physical edge, no luminous border.
            bool identity=name.StartsWith("arch_entropic_office");
            if(identity)
            {
                var carrier=PlaceModel(parent,"plaque_bezel",face+q*Vector3.back*.005f,0,"Floor1_AAA/Arch_Detail");
                carrier.name=name+"FoldedBronzeReturn";carrier.transform.rotation=q;
                carrier.transform.localScale=new Vector3(w,h/.40f,.020f/.032f);
                var edge=SaveGeneratedMat("SignBrushedBronzeReturn",RuntimeModelLoader.CreateUrpLitMaterial(new Color32(155,132,91,255),.72f,.32f));
                foreach(var renderer in carrier.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=edge;
            }
            var plate=PlaceModel'''
assert s.count(old)==1;s=s.replace(old,new)
s=s.replace('plate.transform.SetPositionAndRotation(face,q);\n            plate.transform.localScale=new Vector3(w,h/.40f,.006f/.032f);','plate.transform.SetPositionAndRotation(face+q*Vector3.back*(identity?.017f:0),q);\n            plate.transform.localScale=new Vector3(w-(identity?.008f:0),(h-(identity?.008f:0))/.40f,(identity?.003f:.006f)/.032f);')
old='''            var surface=SaveGeneratedMat(exit?"SignSafetyGreen":"SignSatinChampagne",
                RuntimeModelLoader.CreateUrpLitMaterial(exit?new Color32(16,75,48,255):new Color32(192,174,139,255),exit ? .05f : .64f,.27f));'''
new='''            var surface=SaveGeneratedMat(exit?"SignSafetyGreen":identity?"SignIdentityEnamel":"SignSatinChampagne",
                RuntimeModelLoader.CreateUrpLitMaterial(exit?new Color32(16,75,48,255):identity?new Color32(35,47,45,255):new Color32(192,174,139,255),identity?.05f:exit?.05f:.64f,identity?.36f:.27f));'''
assert s.count(old)==1;s=s.replace(old,new)
s=s.replace('foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})\n            {\n                var screw=PlaceModel','if(!identity) foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1})\n            {\n                var screw=PlaceModel')
s=s.replace('text.transform.SetPositionAndRotation(face+q*Vector3.back*.004f,q);','text.transform.SetPositionAndRotation(face+q*Vector3.back*(identity?.019f:.004f),q);')
s=s.replace('text.color=exit?new Color32(245,248,238,255):new Color32(37,39,35,255);','text.color=(exit||identity)?new Color32(245,238,214,255):new Color32(37,39,35,255);')
s=s.replace('text.transform.forward*(thin ? .004f : .023f);','text.transform.forward*(old.Find(old.name+"FoldedBronzeReturn") ? .019f : thin ? .004f : .023f);')
backup=Path(__file__).parent/'signage_cassette'/datetime.now().strftime('%Y%m%d_%H%M%S');backup.mkdir(parents=True)
shutil.copy2(p,backup/p.name)
scene=p.parents[2]/'Scenes/Floor1_Entropic.unity';shutil.copy2(scene,backup/scene.name)
p.write_text(s,encoding='utf-8')
print('Backed up builder and scene; identity cassette source updated.')
