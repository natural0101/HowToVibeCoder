from pathlib import Path
root=Path(__file__).parent
s=(root/'arrival-fitted-capture.cs').read_text()
start=s.index('var shots =');end=s.index('var priorPosition',start)
s=s[:start]+'''var shots = new[] {
 ("calathea",new Vector3(4.7f,1.25f,2.4f),new Vector3(6,.65f,1),55f),
 ("pachira",new Vector3(-4.6f,1.55f,4.6f),new Vector3(-6,.9f,3),55f),
 ("haworthia",new Vector3(-9.8f,1.55f,5.25f),new Vector3(-10.2f,1.13f,4.48f),45f)
};
'''+s[end:]
s=s.replace('shots.Where(s=>s.Item1=="f2_entry")','shots').replace('f2-arrival-fitted','f2-plants-close')
(root/'plants-close-capture.cs').write_text(s)
