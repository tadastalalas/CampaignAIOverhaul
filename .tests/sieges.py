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
for s in out+list(live.values()):
    arr=[(t+w,men) for t,w,men in s['h'].values() if t+w<=s.get('hrs',999)]
    print(f"\n{s['p']} | {s['day']} line {s['line']} | {s['by']} | {s.get('res','GOING ON')} {s.get('hrs','')} h | {s.get('tail','')}")
    print('  besiegers',' '.join(f'{t}h:{b}' for t,b in s['b']))
    print('  ratio',' '.join(f'{t}h:{r}' for t,r in s['r']))
    print(f"  helpers {len(s['h'])}, could have arrived {len(arr)} with {sum(m for _,m in arr)} | orders ended: {dict(s['end'])} | done while besieged: {s['early']}")
