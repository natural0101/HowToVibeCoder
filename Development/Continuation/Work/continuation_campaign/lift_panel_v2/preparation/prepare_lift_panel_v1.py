from pathlib import Path
import hashlib,json,difflib
B=Path(__file__).parent
R=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
S=B/'lift_panel_v1'
S.mkdir(exist_ok=True)
P=R/'Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs'
raw=P.read_bytes();assert hashlib.sha256(raw).hexdigest()=='08b6e90ca918f9aec2715035c04b69bc51bc0445c2450b046c8b644871f96006'
src=raw.decode('utf-8-sig').replace('\r\n','\n')
c=src.replace('        private TextMeshPro _indicator;','        private TextMeshPro _indicator;\n        private TMP_FontAsset _indicatorFont;\n        private Mesh _indicatorFrame;')
c=c.replace('            Model("prop_elevator_cabin_panel", new Vector3(1.52f, 1.38f, -4.166f));','            var controls = Model("prop_elevator_cabin_panel", new Vector3(1.52f, 1.38f, -4.166f));')
start=c.index('            var label = new GameObject("CabinFloorIndicator");')
end=c.index('            _motor = gameObject.AddComponent<AudioSource>();',start)
c=c[:start]+'            BuildFloorIndicator(facade, controls);\n'+c[end:]
methods=r'''        private void BuildFloorIndicator(GameObject facade, GameObject controls)
        {
            // A 720 x 200 mm fixture seated against the CAD door reveal, below the ceiling seam.
            // Its 32 mm housing reuses the control panel's finishes and the authored sign face.
            Mesh sourceFace = null;
            foreach (var filter in facade.GetComponentsInChildren<MeshFilter>(true))
                if (filter.name.EndsWith("_marquee", StringComparison.Ordinal)) { sourceFace = filter.sharedMesh; break; }
            if (!sourceFace) throw new InvalidOperationException("Missing CAD lift sign face");
            Material steel = null, brass = null, dark = null;
            foreach (var renderer in controls.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material) continue;
                    if (material.name.StartsWith("mat_cabin_steel", StringComparison.Ordinal)) steel = material;
                    else if (material.name.StartsWith("mat_cabin_brass", StringComparison.Ordinal)) brass = material;
                    else if (material.name.StartsWith("mat_cabin_dark", StringComparison.Ordinal)) dark = material;
                }
            if (!steel || !brass || !dark) throw new InvalidOperationException("Missing CAD lift panel finishes");
            var panel = new GameObject("CabinFloorDisplay"); panel.transform.SetParent(transform, false);
            panel.transform.localPosition = new Vector3(0, 2.66f, -4.358f);
            _indicatorFrame = BuildIndicatorFrame();
            panel.AddComponent<MeshFilter>().sharedMesh = _indicatorFrame;
            var frameRenderer = panel.AddComponent<MeshRenderer>();
            frameRenderer.sharedMaterials = new[] { steel, brass };
            frameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Mesh bounds remain available on non-readable imported meshes in a player build.
            var face = new GameObject("CabinFloorDisplayFace"); face.transform.SetParent(panel.transform, false);
            var bounds = sourceFace.bounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0) throw new InvalidOperationException("Invalid CAD lift sign bounds");
            var scale = new Vector3(.696f / bounds.size.x, .176f / bounds.size.y, 1);
            face.transform.localScale = scale;
            face.transform.localPosition = new Vector3(0, 0, .030f) - Vector3.Scale(bounds.center, scale);
            face.AddComponent<MeshFilter>().sharedMesh = sourceFace;
            var faceRenderer = face.AddComponent<MeshRenderer>(); faceRenderer.sharedMaterial = dark;
            faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var font = GameAssetRegistry.Instance ? GameAssetRegistry.Instance.GetFont("Onest-Bold.ttf") : null;
            if (!font) throw new InvalidOperationException("Missing registered Onest-Bold font");
            _indicatorFont = TMP_FontAsset.CreateFontAsset(font, 90, 9,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            if (!_indicatorFont || !_indicatorFont.TryAddCharacters("0123456789\u2191 ", out string missing))
                throw new InvalidOperationException("Lift font cannot supply all floor indicator glyphs");
            _indicatorFont.name = "Lift Onest Bold";
            _indicatorFont.atlasPopulationMode = AtlasPopulationMode.Static;
            var label = new GameObject("CabinFloorIndicator"); label.transform.SetParent(transform, false);
            label.transform.localPosition = new Vector3(0, 2.66f, -4.324f);
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            _indicator = label.AddComponent<TextMeshPro>(); _indicator.font = _indicatorFont;
            _indicator.isOrthographic = false; _indicator.fontSize = 1.4f; _indicator.enableAutoSizing = false;
            _indicator.alignment = TextAlignmentOptions.Midline;
            _indicator.color = new Color(1, .83f, .43f);
            _indicator.rectTransform.sizeDelta = new Vector2(.64f, .148f);
            _indicator.textWrappingMode = TextWrappingModes.NoWrap;
            _indicator.text = _departureFloor.ToString("00");
        }
        private static Mesh BuildIndicatorFrame()
        {
            // Bevelled, chamfer-cornered enclosure: structural sides and one continuous brass rim.
            var vertices = new List<Vector3>(); var sides = new List<int>(); var rim = new List<int>();
            Vector3[] Ring(float width, float height, float corner, float z)
            {
                float x = width * .5f, y = height * .5f;
                return new[] { new Vector3(-x + corner, -y, z), new Vector3(x - corner, -y, z),
                    new Vector3(x, -y + corner, z), new Vector3(x, y - corner, z),
                    new Vector3(x - corner, y, z), new Vector3(-x + corner, y, z),
                    new Vector3(-x, y - corner, z), new Vector3(-x, -y + corner, z) };
            }
            void Join(Vector3[] a, Vector3[] b, List<int> indices)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    int j = (i + 1) % a.Length, n = vertices.Count;
                    vertices.Add(a[i]); vertices.Add(a[j]); vertices.Add(b[j]); vertices.Add(b[i]);
                    indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
                    indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
                }
            }
            var rear = Ring(.72f, .20f, .012f, 0);
            var shoulder = Ring(.72f, .20f, .012f, .026f);
            var front = Ring(.712f, .192f, .010f, .032f);
            var aperture = Ring(.696f, .176f, .008f, .032f);
            Join(rear, shoulder, sides); Join(shoulder, front, sides); Join(front, aperture, rim);
            var mesh = new Mesh { name = "Lift indicator enclosure", subMeshCount = 2 };
            mesh.SetVertices(vertices); mesh.SetTriangles(sides, 0); mesh.SetTriangles(rim, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
'''
c=c.replace('        private void PlayDoor()\n',methods+'        private void PlayDoor()\n')
c=c.replace('        private void OnDestroy() { Cleanup(); if (_motorClip) Destroy(_motorClip); }',r'''        private void OnDestroy()
        {
            Cleanup(); if (_motorClip) Destroy(_motorClip);
            if (_indicatorFrame) Destroy(_indicatorFrame);
            if (_indicatorFont)
            {
                foreach (var atlas in _indicatorFont.atlasTextures) if (atlas) Destroy(atlas);
                if (_indicatorFont.material) Destroy(_indicatorFont.material);
                Destroy(_indicatorFont);
            }
        }''')
assert c!=src and c.count('BuildFloorIndicator(facade, controls);')==1
(S/'CampaignLiftTransition.before.cs.txt').write_bytes(raw)
(S/'CampaignLiftTransition.cs').write_text(c,encoding='utf-8',newline='\n')
(S/'candidate.diff').write_text(''.join(difflib.unified_diff(src.splitlines(True),c.splitlines(True),fromfile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs',tofile='Assets/Scripts/Runtime/Core/CampaignLiftTransition.cs')),encoding='utf-8',newline='\n')
compile_src=(B/'compile_staged.py').read_text(encoding='utf-8').replace('capture_output=True)','capture_output=True, timeout=120)')
compile_src=compile_src.replace('import subprocess','import subprocess, os\nos.environ["DOTNET_PROCESSOR_COUNT"] = "2"\nos.environ["OMP_NUM_THREADS"] = "2"')
(S/'compile_staged.py').write_text(compile_src,encoding='utf-8',newline='\n')
print(json.dumps({'status':'STAGED_NOT_INSTALLED','source_sha256':hashlib.sha256(raw).hexdigest(),'candidate_sha256':hashlib.sha256((S/'CampaignLiftTransition.cs').read_bytes()).hexdigest(),'path':str(S)},indent=2))
