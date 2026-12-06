import json,glob,statistics as st,collections
def load(t): return [json.load(open(f)) for f in sorted(glob.glob(f'res_{t}_[1-6].json'))]
def avg(x): x=[v for v in x if v is not None]; return round(sum(x)/len(x),1) if x else None
for t in 'abc':
    R=load(t); print('=====',t,len(R))
    first=[r['stats']['firstMimic'] for r in R]; print('first mimic',first, 'avg',avg(first))
    att=[]; succ=[]; tf=[]
    reasons=collections.Counter(); outcome=collections.Counter()
    for r in R:
        A=r['stats'].get('attempts',[]); 
        # pre-completion only
        dead=r['stats'].get('deadTimeStart') or 1e9
        Ap=[a for a in A if a['t']<dead]
        att.append(len(Ap)); succ.append(sum(1 for a in Ap if a['out']=='success'))
        for a in Ap: outcome[(a['out'] or 'none')[:16]]+=1
        for f in r['stats']['forms']: reasons[f['why'][:18]]+=1
    print('attempts(pre-complete)',att,'succ',succ,'rate',round(sum(succ)/max(1,sum(att))*100,1),'%')
    print('per-run rate',[round(s/max(1,a)*100) for s,a in zip(succ,att)])
    print('outcomes',dict(outcome))
    print('form-end reasons',dict(reasons))
    durs=collections.defaultdict(list)
    for r in R:
        for f in r['stats']['forms']: durs[f['sp']].append(f['dur'])
    print('form durations', {k:(len(v),avg(v),max(v)) for k,v in durs.items()})
    print('hits',[r['stats']['hits'] for r in R],'dodges',[r['stats']['dodges'] for r in R])
    print('charges total',[len(r['stats']['charges']) for r in R])
    u3=[(r['stats']['undReach3'].get('mush',{}).get('t'),r['stats']['undReach3'].get('boar',{}).get('t')) for r in R]; print('und3 times (mush,boar)',u3)
    u3p=[(r['stats']['undReach3'].get('mush',{}).get('presses'),r['stats']['undReach3'].get('boar',{}).get('presses')) for r in R]; print('presses at und3',u3p)
    print('dead start',[r['stats'].get('deadTimeStart') for r in R])
    print('waitTotal',[round(r['stats']['waitTime']) for r in R],'waitMax',[round(r['stats']['waitMax']) for r in R])
    pt=collections.Counter()
    for r in R:
        for k,v in r['stats'].get('planTime',{}).items(): pt[k]+=v
    print('plan time share %',{k:round(v/ (400*len(R))*100,1) for k,v in pt.items()})
    print('boar stuck total',[round(r['stats']['boarStuckTotal']) for r in R],'first',[r['stats'].get('boarStuckFirst') for r in R])
    print('hideTotal mush',[[round(x) for x in r['stats']['hideTotal'][:2]] for r in R])
    print('energy min',[round(r['stats']['energyMin']) for r in R],'stuck input s',[round(r['stats']['stuckTime'],1) for r in R],'nan',[r['stats']['nanFrames'] for r in R],'console',[len([l for l in r['logs'] if l[0] in ('error','pageerror')]) for r in R])
    print('skill uses',[len(r['stats']['skillUses']) for r in R])
    # per-minute
    pm=collections.defaultdict(lambda: collections.defaultdict(float))
    for r in R:
        for k,v in r['stats']['pm'].items():
            for kk,vv in v.items(): pm[int(k)][kk]+=vv/len(R)
        for x in r['stats'].get('tfList',[]): pm[int(x['t']//60)]['tf']+=1/len(R)
        for c in r['stats']['charges']: pm[int(c['t']//60)]['ch']+=1/len(R)
        for c in r['stats']['charges']: pm[int(c['t']//60)]['hit']+= (1 if c['hit'] else 0)/len(R)
    print('per-minute avg: ', {m:{k:round(v,1) for k,v in d.items()} for m,d in sorted(pm.items())})
    # energy curve avg per 30s
    buck=collections.defaultdict(list)
    for r in R:
        for s in r['samples']: buck[int(s[0]//30)].append(s[1])
    print('energy mean per 30s',[round(sum(v)/len(v)) for k,v in sorted(buck.items())])
    # transformed fraction
    fr=[sum(1 for s in r['samples'] if s[2]!='s')/len(r['samples']) for r in R]; print('time transformed %',[round(f*100) for f in fr])
    # charge outcomes by form and rockOrEdge
    cc=collections.Counter()
    for r in R:
        for c in r['stats']['charges']: cc[(c['form'][:1],'hit' if c['hit'] else ('crash' if c['rockOrEdge'] else 'miss'))]+=1
    print('charge outcomes',dict(cc))
