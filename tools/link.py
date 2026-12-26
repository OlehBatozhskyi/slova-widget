import os,re,simplemma,collections
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))+'/'
W=[[t.strip() for t in l.split('|')] for l in open(ROOT+'data/words.txt',encoding='utf-8-sig') if l.strip() and l[0]!='#']
PRE=['ab','an','auf','aus','bei','durch','ein','fest','her','hin','mit','nach','nieder','um','unter','vor','voraus','weg','zu','zurück','zusammen','hervor','heraus','aufrecht','bereit','hinweis']
STOPDE={'werden','sein','haben','sich','auf','an','von','zu','in','um','mit','etwas','jemandem','jemand','die','der','das','den','dem','nicht','es','ich','dir','mir','für','eine','einen','einem','ein','und','vor','aus','mein','dein'}
def norm(w,l): 
    x=simplemma.lemmatize(w,lang=l); return x.lower().replace('ß','ss')
FIX={'de':{'fristen':'frist','kosten':'kosten','behörden':'behörde','schäden':'schaden','verträge':'vertrag','anträge':'antrag','vorwürfe':'vorwurf','entwürfe':'entwurf'},'en':{}}
def lem(w,l):
    k=w.lower()
    return FIX[l].get(k) or norm(w,l)
def toks(s): return [(m.group(),m.start()) for m in re.finditer(r"[^\W\d_]+(?:['’-][^\W\d_]+)*",s)]
def bare(w,l):
    w=re.sub(r'\(.*?\)','',w)
    if l=='de': w=re.sub(r'^(der|die|das|sich)\s+','',w); w=re.sub(r'\s+(an|auf|von|mit|für|zu|um|über|in|aus|bei|nach|vor|sein|werden)$','',w)
    else: w=re.sub(r'^(to|a|an|the)\s+','',w)
    return w.strip()
D={'de':collections.defaultdict(list),'en':collections.defaultdict(list)}; PH={'de':[],'en':[]}
for i,c in enumerate(W):
    if c[6]=='f': continue
    for l,j in(('de',0),('en',1)):
        for p in re.split(r'[,;/]',c[j]):
            b=bare(p,l)
            if not b or b in('it','be','for','of'): continue
            t=[x for x,_ in toks(b)]
            if len(t)==1: D[l][lem(t[0],l)].append(i); D[l][t[0].lower().replace('ß','ss')].append(i)
            else:
                k=[lem(x,l) for x in t if x.lower() not in STOPDE and x.lower() not in('to','be','someone','something',"someone's",'one',"one's",'the','a','of','in','for')]
                if len(k)>=2: PH[l].append((i,k))
STEM=[]
for i,c in enumerate(W):
    if c[6]=='f': continue
    b=bare(c[0],'de').lower().replace('ß','ss')
    if re.match(r'(der|die|das) ',c[0]) or ' ' in b: continue
    if b.endswith('en') and len(b)>6: STEM.append((i,re.compile('(?:ge)?'+re.escape(b[:-2])+'(?:e|st|t|et|en|end|te|ten|test|tet)?$')))
    elif len(b)>4: STEM.append((i,re.compile(re.escape(b)+'(?:e|en|er|es|em|ere|eren)?$')))
KW={'Lust haben auf':['lust'],'Schwein haben':['schwein'],'um den heißen Brei herumreden':['heissen','brei'],'auf dem Laufenden sein':['laufenden'],'jemandem reinen Wein einschenken':['reinen','wein'],'den Teufel an die Wand malen':['teufel','wand'],'das Pferd von hinten aufzäumen':['pferd','hinten'],'zu Wort kommen':['wort','zu'],'den Kürzeren ziehen':['kürzeren'],'auf der Hand liegen':['auf','der','hand'],'unter vier Augen':['vier','augen'],'die Obliegenheit':['obliegenheiten']}
KEYW=[(i,KW[c[0]]) for i,c in enumerate(W) if c[0] in KW]
def match(s,l):
    """карточка -> номера слов в предложении"""
    T=toks(s); L=[lem(w,l) for w,_ in T]; low=[w.lower().replace('ß','ss') for w,_ in T]; r={}
    for n,(a,b) in enumerate(zip(L,low)):
        for i in D[l].get(a,[])+D[l].get(b,[]):
            if l=='de' and re.match(r'(der|die|das) ',W[i][0]) and not T[n][0][0].isupper(): continue
            if l=='de' and not re.match(r'(der|die|das) ',W[i][0]) and T[n][0][0].isupper() and n>0: continue
            r.setdefault(i,set()).add(n)
    if l=='de':   # отделяемые приставки: ruft ... an
        for n,b in enumerate(low):
            if b in PRE and n>0:
                for m in range(n-1,-1,-1):
                    for i in D[l].get(b+L[m],[]): r.setdefault(i,set()).update((m,n))
    if l=='de':   # запасной путь: основа слова и обычные окончания
        for n,b in enumerate(low):
            for i,rx in STEM:
                if i not in r and rx.match(b): r.setdefault(i,set()).add(n)
        for i,k in KEYW:
            if i not in r and all(x in low for x in k): r[i]={low.index(x) for x in k}
    for i,k in PH[l]:
        if all(x in L for x in k): r.setdefault(i,set()).update(L.index(x) for x in k)
    return r
