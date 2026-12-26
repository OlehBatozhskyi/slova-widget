# Собирает sent.txt: все предложения и какие карточки в них встречаются (номер карточки : номера слов)
from link import *
X=[l.rstrip('\n').split('|') for l in open(ROOT+'data/ex.txt')]; inf={l.split('|')[0]:l.rstrip('\n').split('|') for l in open(ROOT+'data/info.txt')}
S={}
def add(l,t,ru,own=None):
    t=t.strip(); ru=ru.strip()
    if not t or not ru: return
    m=match(t,l)
    if own is not None: m.setdefault(own,set())
    k=(l,t)
    if k in S:
        for a,b in m.items(): S[k][1].setdefault(a,set()).update(b)
    else: S[k]=[ru,m]
for i,x in enumerate(X):
    add('de',x[1],x[3],i); add('en',x[2],x[3],i)
    for src in (inf[x[0]][6] if x[0] in inf else '',x[4]):
        for p in src.split(' / '):
            q=p.split(' = ')
            if len(q)==2: add('de',q[0],q[1],i)
            if len(q)==3: add('de',q[0],q[2],i); add('en',q[1],q[2],i)
for q in [*open(ROOT+'tools/dense.txt'),*open(ROOT+'tools/dense2.txt'),*open(ROOT+'tools/dense5.txt')]:
    d,e,r=q.rstrip('\n').split(' = '); add('de',d,r); add('en',e,r)
for q in [*open(ROOT+'tools/dense3.txt'),*open(ROOT+'tools/dense4.txt')]:
    d,r=q.rstrip('\n').split(' = '); add('de',d,r)
# приставки и суффиксы живут в тех же предложениях
PV={'ver-':'ver','ent-':'ent','er-':'er','be-':'be'}; SEP={'ab-':'ablehnen,abwägen,abhängen von,abholen,sich abzeichnen','an-':'sich aneignen','auf-':'aufgeben,aufhören','aus-':'ausreichen,ausprobieren,ausloten,ausschöpfen,sich auswirken auf','ein-':'einräumen,einladen','um-':'umsetzen,umziehen','unter-':'unterstützen,unterbinden','über-':'überprüfen,überzeugen,überraschen','wider-':'widerlegen','durch-':'durchführen','nach-':'nachweisen','vor-':'vorbeugen','un-':'unerlässlich,unabdingbar,unumwunden','-heit, -keit':'die Gesundheit,die Krankheit,die Sicherheit,die Möglichkeit,die Fähigkeit,die Aufmerksamkeit,die Beschaffenheit,die Gelassenheit,die Gegebenheit,die Obliegenheit,die Gewohnheit','-schaft':'die Bereitschaft','-nis':'das Ergebnis,die Erkenntnis,das Missverständnis','-bar':'verfügbar,überschaubar,unabdingbar','-voll':'sinnvoll','-sam':'gemeinsam','miss-':'das Missverständnis','сложные слова':'das Bauvorhaben,der Kostenvoranschlag,der Grundriss,die Bestandsaufnahme,die Schlussfolgerung,der Anhaltspunkt','die Fugen-s':'die Bestandsaufnahme,das Vorstellungsgespräch,der Lebenslauf'}
ix={c[0]:i for i,c in enumerate(W)}; aff=collections.defaultdict(set)
for i,c in enumerate(W):
    if c[6]!='f': continue
    k=c[0]
    if k in PV: aff[i]|={j for j,d in enumerate(W) if d[6]=='w' and re.match(r'(sich )?'+PV[k]+r'[a-zäöü]+en( \w+)?$',d[0]) and d[0]!='essen'}
    if k=='-ung': aff[i]|={j for j,d in enumerate(W) if d[6]=='w' and re.match(r'die \w+ung$',d[0])}
    aff[i]|={ix[x] for x in SEP.get(k,'').split(',') if x in ix}
for (l,t),(ru,m) in S.items():
    if l!='de': continue
    for i,js in aff.items():
        for j in js:
            if j in m and i not in m: m[i]=set(m[j])
en=collections.defaultdict(set); [en[b].update(m) for (l,t),(r,m) in S.items() if l=='en' for b in m]
A=[i for i,c in enumerate(W) if (c[9] or c[5]) in('A1','A2','B1') and c[6]!='f']; print('EN basic',len(A),'median neighbours',sorted(len(en[i]) for i in A)[len(A)//2],'few',[W[i][1] for i in A if len(en[i])<3][:40])
keys=[(c[0]+'|'+c[1]+'|'+('' if c[0] or c[1] else c[2])).lower() for c in W]
with open(ROOT+'data/sent.txt','w') as f:
    f.write('\t'.join(keys)+'\n')
    for (l,t),(ru,m) in S.items():
        if m: assert '|' not in t+ru; f.write('|'.join([l,t,ru,';'.join(f"{a}:{'.'.join(map(str,sorted(b)))}" for a,b in sorted(m.items()))])+'\n')
import statistics
co=collections.defaultdict(set)
for (l,t),(ru,m) in S.items():
    if l=='de':
        for a in m: co[a]|=set(m)-{a}
n=[i for i,c in enumerate(W) if c[5] in('B2','C1','C2')]; print('fewest',sorted((len(co[i]),W[i][0]) for i in n)[:45]); print(len(S),'sentences, neighbours median',statistics.median(len(co[i]) for i in n),'without',[W[i][0] for i in n if not co[i]])
import random; random.seed(3)
for (l,t),(ru,m) in random.sample([x for x in S.items() if x[0][0]=='de' and len(x[1][1])>2],14): T=[a for a,_ in toks(t)]; print(' ',t,'<-',{W[a][0]:[T[z] for z in b] for a,b in m.items()})
