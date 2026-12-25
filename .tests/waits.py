import re,sys
from collections import Counter
L=[l.rstrip('\n')[34:] for l in open(sys.argv[1],encoding='utf-8-sig')]
live={};out=[];day='?'
for n,l in enumerate(L,1):
    m=re.match(r'\[orders\] (\w+ \d+)',l)
    if m: day=m[1]
    m=re.match(r'\[siege\] (.+?) \((.+?)\) besieged by (.+?) \((.+?)\) with (\d+) \| .*? = x([\d.]+)',l)
    if m: live[m[1]]=dict(p=m[1],by=m[3],day=day,line=n,b=[(0,int(m[5]))],r=[(0,float(m[6]))],h={},end=Counter(),early=[]);continue
    m=re.match(r'\[siege\] (.+?) sets out to help (.+?) with (\d+), (\d+) h away, (\d+) h after .*?besiegers (\d+) = x([\d.]+)',l)
    if m and m[2] in live:
        s=live[m[2]];t=int(m[5]);s['b'].append((t,int(m[6])));s['r'].append((t,float(m[7])));s['h'][m[1]]=(t,int(m[4]),int(m[3]));continue
    m=re.match(r'\[order\] (.+?) \| defend (.+?) -> (.+?) \| (.+?) after (\d+) h \| (.+)',l)
    if m and m[2] in live:
        s=live[m[2]];s['end'][m[6]]+=1
        if m[6]=='done': s['early'].append((n,m[1]))
        continue
    m=re.match(r'\[siege\] (.+?) (fell|held.*?) after (\d+) h \| (.*)',l)
    if m and m[1] in live:
        s=live.pop(m[1]);s['res']=m[2];s['hrs']=int(m[3]);s['tail']=m[4];out.append(s)
def bes(s,t):
    v=s['b'][0][1]
    for h,b in s['b']:
        if h<=t: v=b
    return v
print(f"{'place':22}{'result':8}{'hrs':>4}{'help':>6}{'max x by 24h':>14}{'strong at h':>12}{'waited':>8}  battle")
hi=held=0
for s in out:
    a=sorted((t+w,m) for t,w,m in s['h'].values());tot=0;strong=None
    for t,m in a:
        tot+=m
        if strong is None and tot>=1.2*bes(s,t): strong=t
    mx=max(r for h,r in s['r'] if h<=24)
    called=max(r for h,r in s['r'])>=1.3 and len(s['h'])>0
    if mx>=1.3 and s['h']:
        hi+=1;held+=s['res']!='fell'
    w=s['hrs']-strong if strong is not None and strong<s['hrs'] else None
    print(f"{s['p']:22}{s['res'][:7]:8}{s['hrs']:>4}{len(s['h']):>6}{mx:>14}{str(strong):>12}{str(w):>8}  {s['tail'].split('|')[1].strip()}")
print('x1.30+ within 24 h:',hi,'held',held)
