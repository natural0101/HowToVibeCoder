from pathlib import Path
code=(Path(__file__).parent/'fit_grip.py').read_text();code=code[:code.index('x=np.zeros(51)')];exec(compile(code,__file__,'exec'))
rows=[]
for z in [-.10,-.06,-.04,-.03,-.02,-.01,0,.01,.02,.03,.04,.06,.10]:
 x=np.zeros(51);x[2]=z;loss,m,signed=evalpose(x,True);rows.append({'z':z,'loss':loss,'inside':int(np.sum(signed<-.002)),'max':float(max(0,-min(signed)))})
print('SCAN',json.dumps(rows))
x=np.zeros(51);loss,m,signed=evalpose(x,True);bad=np.argsort(signed)[:10]
print('WORST',json.dumps([{'vertex':int(ids[i]),'depth':float(-signed[i]),'weights':{names[k]:float(weights[i,k]) for k in range(len(names)) if weights[i,k]>.001}} for i in bad]))
