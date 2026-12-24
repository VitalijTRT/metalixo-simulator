import json,struct,numpy as np
b=open('../../Assets/Metalixo/Art/World/Workshop.mxw','rb').read(); n=struct.unpack('<I',b[4:8])[0]; h=json.loads(b[8:8+n]); at=8+n; N=h['nodes']; kids={}
for i,x in enumerate(N): kids.setdefault(x['p'],[]).append(i)
def R(q):
  x,y,z,w=q; return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def W(i):
  M=np.eye(4)
  while i is not None and i>=0:
    x=N[i]; m=np.eye(4); m[:3,:3]=R(x.get('r',[0,0,0,1]))*np.array(x.get('s',[1,1,1])); m[:3,3]=x['t']; M=m@M; i=x['p']
  return M
def pts(i):
  out=[]; w=W(i)
  for mi,_ in N[i]['m']:
    m=h['meshes'][mi]; v=np.frombuffer(b,'<f4',m['v']*3,at+m['o']).reshape(-1,3); out.append(v@w[:3,:3].T+w[:3,3])
  for k in kids.get(i,[]): out+=pts(k)
  return out
H=json.load(open('host.json')); ids=json.load(open('/tmp/ids.json')); c=0
for k,(i,nm) in enumerate(ids):
  if H['boxes'][k] and min(H['boxes'][k][3:])>.02: continue
  if nm.startswith('npc_'): H['boxes'][k]=['npc']; continue
  P=np.concatenate(pts(i)); P=P*[1,1,-1]; a,z=P.min(0),P.max(0); s=np.maximum(z-a,.1); H['boxes'][k]=[round(float(x),3) for x in [*((a+z)/2),*s]]; c+=1; print(k,nm,H['boxes'][k])
json.dump(H,open('host.json','w'),ensure_ascii=False,separators=(',',':')); print(c)
