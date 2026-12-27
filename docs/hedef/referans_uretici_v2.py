"""Yandan kesit denemesi: cevreye bakarak buyuyen tesis (2B referans, oyun kodu DEGIL)
ayak(): tasiyici dev saft; ayakalan(): galerinin alani..
Calistir: python referans_uretici.py 69      (Pillow gerekir)
KOM: alan -> (hedef, yon, agirlik), d=asagi u=yukari s=yan. sec(): yalnizlik/kalabalik/komsuluk kurallari.
step(): bir kapi acilinca -> once geri baglan, sonra cikmaz olasiligi, sonra yeni dal."""
import random,sys,collections
from PIL import Image,ImageDraw,ImageFont
COL=dict(ayak='#404040',halka='#ff7f27',personel='#880015',lojistik='#ed1c24',yonetici='#3f48cc',gizli='#22b14c',eski='#a349a4')
AD=dict(ayak='TAŞIYICI AYAK (dev şaft)',halka='HALKA AÇIK',personel='PERSONEL',lojistik='LOJİSTİK KANALLARI',yonetici='ÜST DÜZEY PERSONEL',gizli='GİZLİ / YETİMHANE',eski='ESKİ TESİS (mühürlü)')
class G:
 def __init__(s,seed):
  s.r=random.Random(seed);s.P=[];s.S=[];s.stat=dict(dal=0,geri=0,cikmaz=0);s.old=False;s.links=[]
 def n(s,a):return sum(p['a']==a for p in s.P)
 def free(s,x,y,w,h,m=2.5,ign=()):
  return all(p['i'] in ign or x+w+m<=p['x'] or p['x']+p['w']+m<=x or y+h+m<=p['y'] or p['y']+p['h']+m<=y for p in s.P)
 def add(s,a,t,x,y,w,h,par=None):
  p=dict(i=len(s.P),a=a,t=t,x=x,y=y,w=w,h=h);s.P.append(p);return p
 def sock(s,p,side,y):s.S.append(dict(p=p,side=side,y=y,x=p['x'] if side=='L' else p['x']+p['w']))
 def place(s,so,w,h,off):
  x=so['x'] if so['side']=='R' else so['x']-w
  return x,so['y']-off,w,h
 def tryp(s,so,a,t,w,h,off):
  if s.n(a)>=MAXN[a]:return None
  x,y,w,h=s.place(so,w,h,off)
  if y<0 and a!='halka':return None
  if a!='halka' and y<34 and x+w>-10 and x<100 and a!='personel':return None
  if not s.free(x,y,w,h,ign=(so['p']['i'],)):return None
  return s.add(a,t,x,y,w,h)
def draw(g,fn,sc=4.2):
 x0=min(p['x'] for p in g.P)-15;x1=max(p['x']+p['w'] for p in g.P)+15
 y0=min(p['y'] for p in g.P)-30;y1=max(p['y']+p['h'] for p in g.P)+15
 im=Image.new('RGB',(int((x1-x0)*sc),int((y1-y0)*sc)),'white');d=ImageDraw.Draw(im)
 f=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf',20)
 for p in g.P:
  c=COL[p['a']];b=[(p['x']-x0)*sc,(p['y']-y0)*sc,(p['x']+p['w']-x0)*sc,(p['y']+p['h']-y0)*sc]
  t=tuple(int(int(c[i:i+2],16)*.16+255*.84) for i in(1,3,5))
  d.rectangle(b,outline=c,width=4,fill=t if p['t']!='saft' else tuple(int(int(c[i:i+2],16)*.4+255*.6) for i in(1,3,5)))
 for p in g.P:
  if p['t']!='ayak':continue
  y=p['y']+8;i=0
  while y+12<p['y']+p['h']:
   a_,b_=(p['x']+3,p['x']+p['w']-3) if i%2==0 else (p['x']+p['w']-3,p['x']+3)
   d.line([(a_-x0)*sc,(y-y0)*sc,(b_-x0)*sc,(y+12-y0)*sc],fill='#808080',width=5);y+=12;i+=1
 for so in g.S:
  X=(so['x']-x0)*sc;Y=(so['y']+2.5-y0)*sc;d.ellipse([X-6,Y-6,X+6,Y+6],fill='black')
 for i,a in enumerate(COL):
  d.rectangle([20+i*0,14+i*26,44,34+i*26],fill=COL[a]);d.text((52,12+i*26),AD[a],fill='black',font=f)
 im.save(fn);return im.size
AR=[a for a in COL if a!='ayak']
KOM=dict(halka=[('halka','s',3),('personel','d',3),('personel','s',2)],
 personel=[('personel','s',3),('personel','d',1),('personel','u',1),('lojistik','d',3),('halka','u',2),('halka','s',1)],
 lojistik=[('lojistik','s',2),('lojistik','d',1),('yonetici','s',3),('gizli','d',2),('personel','u',3)],
 yonetici=[('yonetici','s',3),('yonetici','d',2),('gizli','d',3),('lojistik','s',1)],
 gizli=[('gizli','s',3),('gizli','d',3),('gizli','u',1),('yonetici','u',1),('lojistik','u',1),('eski','d',1)],
 eski=[('eski','s',4),('eski','d',1)])
YASAK=dict(halka=('gizli','yonetici','eski'),eski=('halka','personel'),gizli=('halka',),yonetici=('halka',))
class W(G):
 def __init__(s,seed):
  super().__init__(seed);s.b=collections.defaultdict(list);s.kural=collections.Counter()
 def near(s,x0,x1):
  seen=set()
  for k in range(int(x0//50),int(x1//50)+1):
   for p in s.b[k]:
    if p['i'] not in seen:seen.add(p['i']);yield p
 def add(s,a,t,x,y,w,h,par=None):
  p=super().add(a,t,x,y,w,h)
  for k in range(int(x//50),int((x+w)//50)+1):s.b[k].append(p)
  return p
 def free(s,x,y,w,h,m=2.5,ign=()):
  return all(p['i'] in ign or x+w+m<=p['x'] or p['x']+p['w']+m<=x or y+h+m<=p['y'] or p['y']+p['h']+m<=y for p in s.near(x-5,x+w+5))
 def tryp(s,so,a,t,w,h,off):
  x,y,w,h=s.place(so,w,h,off)
  if y<0:return None
  return s.add(a,t,x,y,w,h) if s.free(x,y,w,h,ign=(so['p']['i'],)) else None
 def cevre(s,x,y,R=70,V=45):
  c=collections.Counter();A=0
  for p in s.near(x-R,x+R):
   ox=min(p['x']+p['w'],x+R)-max(p['x'],x-R);oy=min(p['y']+p['h'],y+V)-max(p['y'],y-V)
   if ox>0 and oy>0:
    A+=ox*oy
    if p['t']!='kor' or p['a']=='lojistik':c[p['a']]+=1
  return c,A/(2*R*(V+min(V,y)))
 def yakinkapi(s,so):return sum(abs(t['x']-so['x'])<150 and abs(t['y']-so['y'])<90 for t in s.S)
 def sec(s,a,x,y):
  c,D=s.cevre(x,y);ks=[];ws=[]
  for b,yon,w in KOM[a]:
   if any(c[z] for z in YASAK.get(b,())) and b!=a:continue
   if b==a:
    if c[b]<4:w*=3            # yalniz: kendi turunu buyut
    elif c[b]>=9:w*=.15       # kalabalik: baska ture gec
   else:
    if c[a]<4:w*=.25          # daha kume olmadan gecme
    if 1<=c[b]<=5:w*=2        # yakinda var: kumeye katil
    if c[b]>=9:w*=.2
    if b=='lojistik' and c[b]==0:w*=2
   if b=='eski' and c['gizli']<6:continue
   ks.append((b,yon));ws.append(w)
  if not ks:return a,'s',D
  k=s.r.choices(ks,ws)[0];return k[0],k[1],D
 AYAK_YUK,AYAK_R,AYAK_ARA=70,300,700
 def ayak(s,so):
  # tasiyici ayak: cevredeki yuk (parca) cok ve yakinda ayak yoksa; genis galeri + dev saft
  a=so['p']['a'];o=so['side'];r=s.r
  if a not in('lojistik','personel','gizli','yonetici') or so['p']['t']=='ayak':return False
  yk=sum(abs(p['x']+p['w']/2-so['x'])<s.AYAK_R and abs(p['y']-so['y'])<150 for p in s.near(so['x']-s.AYAK_R,so['x']+s.AYAK_R))
  if yk<s.AYAK_YUK or any(abs(p['x']+p['w']/2-so['x'])<s.AYAK_ARA for p in s.P if p['t']=='ayak'):return False
  for W_,ad in((192,32),(128,24)):
   for asagi in(18,14,10,7):
    for g in(150,110,80,50):
     yuk=r.randint(1,4)*ad;h=yuk+asagi*ad+14
     x0=so['x']+g if o=='R' else so['x']-g-W_;y0=so['y']-yuk-1
     if y0<0:yuk=0;y0=so['y']-1;h=asagi*ad+14
     gx=so['x'] if o=='R' else so['x']-g
     if not s.free(x0,y0,W_,h) or not s.free(gx,so['y'],g,7,ign=(so['p']['i'],)):continue
     s.add(a,'kor',gx,so['y'],g,7);k=s.add('ayak','ayak',x0,y0,W_,h);s.stat['ayak']=s.stat.get('ayak',0)+1
     y=y0+1;sd='L' if o=='R' else 'R'
     while y<y0+h-8:
      if abs(y-so['y'])>4:s.S.append(dict(p=k,side=sd,y=y,x=x0 if sd=='L' else x0+W_,gal=True))
      sd='R' if sd=='L' else 'L';y+=ad
     return True
  return False
 def ayakalan(s,so):
  # galerinin alani: ayagin yukaridaki en yakin acilmis kapisindan, asagi yonlu komsuluk zinciri
  c=[p for p in s.near(so['x']-160,so['x']+160) if p['a']!='ayak' and p['y']<=so['y']+4]
  if not c:return 'personel'
  p=max(c,key=lambda p:p['y']);a=p['a']
  if so['y']-p['y']<40:return a
  ks=[k for k in KOM[a] if k[1]=='d'] or [(a,'d',1)]
  return s.r.choices(ks,[k[2] for k in ks])[0][0]
 def step(s,so):
  if so.get('gal'):
   a=s.ayakalan(so);o=so['side']
   for g in(130,100,70,40):
    g*=s.r.uniform(.8,1.1);k=s.tryp(so,a,'kor',g,7,0)
    if k:s.sock(k,o,k['y']);s.stat['dal']+=1;return
   s.stat['cikmaz']+=1;return
  if so['p']['t']!='kor' and s.ayak(so):return
  p=so['p'];a=p['a'];r=s.r;o=so['side'];q='L' if o=='R' else 'R'
  if p['t']!='kor':
   c,D=s.cevre(so['x'],so['y'])
   for t in sorted((t for t in s.S if t['side']!=o and abs(t['y']-so['y'])<1),key=lambda t:abs(t['x']-so['x'])):
    if t['p'] is p or t['p']['t']=='kor':continue
    d=(t['x']-so['x'])*(1 if o=='R' else -1)
    if 8<d<150:
     x=min(t['x'],so['x'])
     if s.free(x,so['y'],d,5,ign=(p['i'],t['p']['i'])):
      s.add(a,'kor',x,so['y'],d,5);s.S.remove(t);s.stat['geri']+=1;return
   # farkli kattaki acilmamis kapiya: koridor + merdiven + koridor
   if p['t']!='kor' and D>.1:
    for t in sorted((t for t in s.S if t['side']!=o and t['p'] is not p and t['p']['t']!='kor' and 1<abs(t['y']-so['y'])<33),key=lambda t:abs(t['x']-so['x'])+abs(t['y']-so['y']))[:12]:
     d=(t['x']-so['x'])*(1 if o=='R' else -1)
     if not 26<d<150:continue
     x0=min(t['x'],so['x']);yl,yr=(so['y'],t['y']) if o=='R' else (t['y'],so['y']);ok=False
     for f in (.5,.3,.7):
      m=x0+d*f;top=min(yl,yr)-1;h=abs(yl-yr)+7;ig=(p['i'],t['p']['i'])
      if s.free(x0,yl,m-5-x0,5,ign=ig) and s.free(m+5,yr,x0+d-m-5,5,ign=ig) and s.free(m-5,top,10,h,ign=ig):
       s.add(a,'kor',x0,yl,m-5-x0,5);s.add(a,'saft',m-5,top,10,h);s.add(a,'kor',m+5,yr,x0+d-m-5,5);ok=True;break
     if ok:s.S.remove(t);s.stat['geri']+=1;return
   pd=.04 if D<.12 else .15 if D<.28 else .4
   if s.yakinkapi(so)>=3 and r.random()<pd:s.stat['cikmaz']+=1;return
   for _ in range(6):
    k=s.tryp(so,a,'kor',r.uniform(80,140) if a=='lojistik' else r.uniform(14,42),7 if a=='lojistik' else 5,0)
    if k:s.sock(k,o,k['y']);s.stat['dal']+=1;return
   s.stat['cikmaz']+=1;return
  az=s.yakinkapi(so)<3
  for dene in range(24):
   b,yon,D=s.sec(a,so['x'],so['y']);c=s.cevre(so['x'],so['y'])[0]
   ps=dict(halka=.2,personel=.35,lojistik=.8,yonetici=.35,gizli=.35,eski=.25)[a]
   if dene>12:yon=r.choice('du');b=a
   if b!=a or yon!='s' or r.random()<ps:
    k_=r.choice([2,3,4]) if yon!='s' else r.choice([1,2])
    if c[b]>=6:k_+=2
    if b=='lojistik':k_=max(k_,4)
    if b=='eski' and a!='eski':k_=8
    h=8*k_+6;w=r.uniform(16,24) if b=='lojistik' else r.uniform(9,13);tip='saft'
    off=dict(d=1,u=8*k_+1,s=r.choice([1,8*k_+1]))[yon]
   else:
    big=r.random()<dict(halka=.45,personel=.15,lojistik=.3,yonetici=.2,gizli=.3,eski=.5)[a]
    k_=r.choice([1,2,3]) if big else 0
    w=r.uniform(40,90) if big else r.uniform(12,30);h=8*k_+7;off=1+8*r.randint(0,k_);tip='salon' if big else 'oda'
   k=s.tryp(so,b,tip,w,h,off)
   if not k:continue
   n0=len(s.S);y0=k['y']+1;op=[]
   for i in range(k_+1):
    for sd in 'LR':
     if sd==q and abs(y0+8*i-so['y'])<4:continue
     op.append((sd,y0+8*i))
     uc=i==(0 if yon=='u' else k_)
     if r.random()<(.55 if tip=='oda' else .85 if uc else .3):s.sock(k,sd,y0+8*i)
   if az and len(s.S)-n0<2:       # yakinda kapi azsa bu parca en az 2 yeni kapi acar
    r.shuffle(op)
    for sd,y in op:
     if len(s.S)-n0>=2:break
     if not any(t['p'] is k and t['side']==sd and t['y']==y for t in s.S):s.sock(k,sd,y)
   s.stat['dal']+=1;return
  s.stat['cikmaz']+=1
 def run(s,n=400):
  h=s.add('halka','salon',0,7,60,23);s.sock(h,'L',24);s.sock(h,'R',8);s.sock(h,'R',24)
  while s.S and len(s.P)<n:
   # oyuncu gibi: merkeze yakin kapi once
   i=min(range(len(s.S)),key=lambda i:abs(s.S[i]['x'])*.45+s.S[i]['y']+s.r.random()*60)
   s.step(s.S.pop(i))
  return s
if __name__=='__main__':
 sd=int(sys.argv[1]) if len(sys.argv)>1 else 69
 g=W(sd).run(420);print(g.stat,len(g.S),'acilmamis kapi');draw(g,f'kesit_{sd}.png',2.6)
