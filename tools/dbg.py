import urllib.request,urllib.parse,re,sys
for p in['get','get/translations','thorough']:
    r=urllib.request.Request('https://en.wiktionary.org/w/index.php?action=raw&title='+urllib.parse.quote(p),headers={'User-Agent':'SlovaWidget/1.8 (https://github.com/OlehBatozhskyi/slova-widget)'})
    t=urllib.request.urlopen(r).read().decode(); L=t.split('\n'); print('DBG',p,len(t))
    n=0
    for i,l in enumerate(L):
        if re.search(r'^==|trans-top|ranslation subpage|multitrans|Russian|IPA\|en',l) and n<45: print('DBG',i,ascii(l[:150])); n+=1
