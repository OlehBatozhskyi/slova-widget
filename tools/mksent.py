# Собирает sent.txt: все предложения и какие карточки в них встречаются (номер карточки : номера слов)
from link import *
X=[l.rstrip('\n').split('|') for l in open('ex.txt')]; inf={l.split('|')[0]:l.rstrip('\n').split('|') for l in open('info.txt')}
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
            if ' = ' in p: a,b=p.split(' = ',1); add('de',a,b,i)
for q in [*open('dense.txt'),*open('dense2.txt')]:
    d,e,r=q.rstrip('\n').split(' = '); add('de',d,r); add('en',e,r)
keys=[(c[0]+'|'+c[1]+'|'+('' if c[0] or c[1] else c[2])).lower() for c in W]
with open('sent.txt','w') as f:
    f.write('\t'.join(keys)+'\n')
    for (l,t),(ru,m) in S.items():
        if m: assert '|' not in t+ru; f.write('|'.join([l,t,ru,';'.join(f"{a}:{'.'.join(map(str,sorted(b)))}" for a,b in sorted(m.items()))])+'\n')
import statistics
co=collections.defaultdict(set)
for (l,t),(ru,m) in S.items():
    if l=='de':
        for a in m: co[a]|=set(m)-{a}
n=[i for i,c in enumerate(W) if c[6]!='f']; print(len(S),'sentences, neighbours median',statistics.median(len(co[i]) for i in n),'without',[W[i][0] for i in n if not co[i]])
import random; random.seed(3)
for (l,t),(ru,m) in random.sample([x for x in S.items() if x[0][0]=='de' and len(x[1][1])>2],14): T=[a for a,_ in toks(t)]; print(' ',t,'<-',{W[a][0]:[T[z] for z in b] for a,b in m.items()})
