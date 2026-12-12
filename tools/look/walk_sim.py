#!/usr/bin/env python3
"""
房间走路离线模拟（〔2026-12-12 Claude 新建〕）。
和 GreyboxController 的走路、寻路是同一套算法：地板 / 挡路多边形来自 room_main.json，
猫脚下框 = 门高 / 1.6 × (0.4, 0.2)，地板切成边长 = 脚下框半高的小格，A* 找路再合并拐点。
用法：python3 tools/look/walk_sim.py [room_main.json] [--draw out.jpg]
  打印：每个交互点（hotspots）的站位能不能站、从几处起点走过去能不能走到；随便点地板 300 次走不到几次。
  --draw 把能站的格子、交互点、几条路线画在房间图上。
改了 room_main.json 的地板、挡路或 hotspots 后跑一遍。
"""
import json, math, os, sys, random

class Path:
    def __init__(self,pts): self.pts=pts
    def contains_point(self,p):
        x,y=p; inside=False; n=len(self.pts); j=n-1
        for i in range(n):
            xi,yi=self.pts[i]; xj,yj=self.pts[j]
            if (yi>y)!=(yj>y) and x<(xj-xi)*(y-yi)/(yj-yi)+xi: inside=not inside
            j=i
        return inside
ROOT=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
JSON=sys.argv[1] if len(sys.argv)>1 and not sys.argv[1].startswith('-') else os.path.join(ROOT,'Assets/Art/Room/room_main.json')
d=json.load(open(JSON,encoding='utf-8'))
P=lambda f: Path([(f[i],f[i+1]) for i in range(0,len(f),2)])
floor=P(d['floor']); blk=[P(d['fireplace'])]+[P(b['points']) for b in d['blockers']]
blkpts=[[(f[i],f[i+1]) for i in range(0,len(f),2)] for f in [d['fireplace']]+[b['points'] for b in d['blockers']]]
catH=d['doorHeightPx']/1.6; hx,hy=0.2*catH,0.1*catH; off=-0.1*catH
def pen(x,y):
    cx,cy=x,y+off; c=0
    for ix in range(-2,3):
        for iy in range(-1,2):
            p=(cx+ix*hx*0.5, cy+iy*hy)
            if not floor.contains_point(p): c+=1
            c+=sum(b.contains_point(p) for b in blk)
    for pts in blkpts:
        for v in pts:
            if abs(v[0]-cx)<hx and abs(v[1]-cy)<hy: c+=1
    return c
def walk(start,target,speed_px=None):
    pos=list(start); xs=[q[0] for q in floor.pts]; fx=[min(xs),max(xs)]
    speed=(fx[1]-fx[0])/1.6; dt=1/60; stepLen=max(1,hy)
    for frame in range(400):
        total=speed*dt; steps=max(1,math.ceil(total/stepLen)); moved=False
        for k in range(steps):
            dx,dy=target[0]-pos[0],target[1]-pos[1]; dist=math.hypot(dx,dy); s=total/steps
            nxt=(target[0],target[1]) if dist<=s else (pos[0]+dx/dist*s,pos[1]+dy/dist*s)
            here=pen(*pos); ok=False
            for t in [nxt,(nxt[0],pos[1]),(pos[0],nxt[1])]:
                if (t[0]-pos[0])**2+(t[1]-pos[1])**2<1e-6: continue
                th=pen(*t)
                if th==0 or (here>0 and th<=here): pos=list(t); ok=True; break
            if not ok: break
            moved=True
        if not moved or math.hypot(target[0]-pos[0],target[1]-pos[1])<2: return pos,frame
    return pos,frame
xs=[q[0] for q in floor.pts]; ys=[q[1] for q in floor.pts]
cell=hy*1.0
g0=(min(xs),min(ys)); gw=int(math.ceil((max(xs)-min(xs))/cell))+1; gh=int(math.ceil((max(ys)-min(ys))/cell))+1
C=lambda i,j:(g0[0]+i*cell,g0[1]+j*cell)
walkable=[[pen(*C(i,j))==0 for j in range(gh)] for i in range(gw)]
def W(i,j): return 0<=i<gw and 0<=j<gh and walkable[i][j]
def cellOf(p): return (round((p[0]-g0[0])/cell), round((p[1]-g0[1])/cell))
def clear(a,b):
    d=math.hypot(b[0]-a[0],b[1]-a[1]); n=max(1,math.ceil(d/(cell*0.5)))
    for k in range(1,n+1):
        p=(a[0]+(b[0]-a[0])*k/n, a[1]+(b[1]-a[1])*k/n)
        if not W(*cellOf(p)) and pen(*p)>0: return False
    return True
def nearest(p):
    c=cellOf(p); best=None;bd=1e9
    for r in range(0,max(gw,gh)):
        for i in range(c[0]-r,c[0]+r+1):
            for j in range(c[1]-r,c[1]+r+1):
                if max(abs(i-c[0]),abs(j-c[1]))!=r: continue
                if W(i,j):
                    q=C(i,j); dd=(q[0]-p[0])**2+(q[1]-p[1])**2
                    if dd<bd: bd=dd;best=(i,j)
        if best: return best
def plan(start,target):
    if clear(start,target): return [target]
    s=nearest(start); g=nearest(target)
    openl={s:0}; gs={s:0}; came={}; closed=set(); bestn=s; besth=1e9
    while openl:
        cur=min(openl,key=lambda n:openl[n]); del openl[cur]
        if cur in closed: continue
        closed.add(cur)
        h=math.hypot(cur[0]-g[0],cur[1]-g[1])
        if h<besth: besth=h;bestn=cur
        if cur==g: break
        for di in (-1,0,1):
            for dj in (-1,0,1):
                if di==0 and dj==0: continue
                n=(cur[0]+di,cur[1]+dj)
                if not W(*n) or n in closed: continue
                if di and dj and not (W(cur[0]+di,cur[1]) and W(cur[0],cur[1]+dj)): continue
                ng=gs[cur]+(1.4142 if di and dj else 1)
                if ng<gs.get(n,1e9):
                    gs[n]=ng; came[n]=cur
                    dx,dy=abs(n[0]-g[0]),abs(n[1]-g[1])
                    openl[n]=ng+max(dx,dy)+0.4142*min(dx,dy)
    end=g if g in closed else bestn
    cells=[end]
    while cells[-1]!=s: cells.append(came[cells[-1]])
    cells.reverse()
    pts=[C(*c) for c in cells]
    if end==g and pen(*target)==0: pts.append(tuple(target))
    out=[]; cur=tuple(start); i=0
    while i<len(pts):
        j=len(pts)-1
        while j>i and not clear(cur,pts[j]): j-=1
        out.append(pts[j]); cur=pts[j]; i=j+1
    return out
def walkpath(start,target):
    pos=list(start); path=plan(start,target); total_frames=0
    for wp in path:
        pos,fr=walk(pos,wp); total_frames+=fr
    return pos,total_frames,path

def walkpath(start,target):
    pos=list(start); path=plan(start,target)
    for wp in path: pos,_=walk(pos,wp)
    return pos,path

def main():
    reach_ok=True
    for h in d.get('hotspots',[]):
        st=h['stand']; reach=h.get('reachPx',165)
        print(f"{h['name']}: 站位 {st} {'能站' if pen(*st)==0 else '站不下（挡住了，改 stand）'}")
        starts={'出生点':d['playerStart'],'桌边':[600,700],'床边':[1450,650],'门边':[330,800]}
        for o in d.get('hotspots',[]):
            if o is not h: starts[o['name']+'站位']=o['stand']
        for sn,s in starts.items():
            end,_=walkpath(s,st); dd=math.hypot(end[0]-st[0],end[1]-st[1])
            ok=dd<=reach; reach_ok&=ok
            print(f"  从{sn:6s} 走过去：停在 ({end[0]:.0f},{end[1]:.0f})，差 {dd:.0f}px  {'OK' if ok else '走不到'}")
    random.seed(7); fails=0; N=300
    xs2=[q[0] for q in floor.pts]; ys2=[q[1] for q in floor.pts]
    def rnd():
        while True:
            p=(random.uniform(min(xs2),max(xs2)),random.uniform(min(ys2),max(ys2)))
            if pen(*p)==0: return p
    for k in range(N):
        a=rnd(); b=rnd(); end,_=walkpath(a,b)
        if math.hypot(end[0]-b[0],end[1]-b[1])>20: fails+=1
    print(f"随便点地板 {N} 次，走不到 {fails} 次")
    if '--draw' in sys.argv:
        draw(sys.argv[sys.argv.index('--draw')+1])
    return 0 if reach_ok else 1

def draw(out):
    from PIL import Image, ImageDraw
    im=Image.open(os.path.join(os.path.dirname(JSON),d['image'])).convert('RGBA')
    ov=Image.new('RGBA',im.size,(0,0,0,0)); dr=ImageDraw.Draw(ov)
    for i in range(gw):
        for j in range(gh):
            if walkable[i][j]:
                x,y=C(i,j); dr.rectangle([x-3,y-3,x+3,y+3],fill=(60,255,60,200))
    for h in d.get('hotspots',[]):
        a=h['area']; dr.polygon([(a[k],a[k+1]) for k in range(0,len(a),2)],outline=(255,220,60,255),width=4)
        sx,sy=h['stand']; r=h.get('reachPx',165)
        dr.ellipse([sx-r,sy-r,sx+r,sy+r],outline=(80,200,255,255),width=3)
        dr.ellipse([sx-8,sy-8,sx+8,sy+8],fill=(80,200,255,255))
        px,py=h['prompt']; dr.rectangle([px-60,py-22,px+60,py+22],fill=(28,20,18,200))
    im=Image.alpha_composite(im,ov); dr=ImageDraw.Draw(im)
    cols=[(255,80,80),(255,160,40),(200,90,255),(60,140,255)]
    starts=[[600,700],[330,800],[1450,650],d['playerStart']]
    hs=d.get('hotspots',[])
    for k,(c,s) in enumerate(zip(cols,starts)):
        if not hs: break
        t=hs[k%len(hs)]['stand']; path=[tuple(s)]+[tuple(p) for p in plan(s,t)]
        dr.line(path,fill=c,width=6); dr.ellipse([s[0]-10,s[1]-10,s[0]+10,s[1]+10],fill=c)
    im.convert('RGB').save(out,quality=88)
    print('画好了', out)

if __name__=='__main__':
    sys.exit(main())
