"""Example offline policy. No display, network API or model credentials required."""
from pathlib import Path
from subprocess import Popen, PIPE
import argparse, json

root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--tag',default='CHI')
parser.add_argument('--months',type=int,default=24)
parser.add_argument('--seed',type=int,default=1936)
parser.add_argument('--save',type=Path)
args=parser.parse_args()
cmd=[str(root/'ironfront'),'--tag',args.tag,'--seed',str(args.seed),'--jsonl']
if args.save:cmd.extend(['--save',str(args.save)])
process=Popen(cmd,stdin=PIPE,stdout=PIPE,text=True,encoding='utf-8')
counter=0

def act(command):
    global counter
    counter+=1
    process.stdin.write(json.dumps({'id':counter,'command':command})+'\n')
    process.stdin.flush()
    packet=json.loads(process.stdout.readline())
    assert packet['id']==counter
    if not packet['ok']:
        raise RuntimeError(f"{command} — {packet['message']}")
    return packet['data']

try:
    act('delegate on')
    for month in range(args.months):
        nation=act('status')
        if not nation['active']:break
        for issue in act('agenda'):
            choice='a' if issue['key'] not in ('call','ration') else 'b'
            act(f"decide {issue['id']} {choice}")
        if not nation['focus'] and nation['pp']>12:
            options=[p for p in act('focus') if p['available']]
            if options:act('focus '+options[0]['id'])
        busy={p['id'] for p in nation['studies']}
        options=[x['id'] for x in act('tech') if x['available'] and x['id'] not in busy]
        for item in options[:nation['researchSlots']-len(busy)]:act('research '+item)
        if not nation['building']:
            loc=nation['capital']
            state=act('province '+str(loc))
            if state['arsenal']<10 and state['control']==nation['tag']:
                act(f'build arms {loc}')
        if nation['stock']['guns']>=4200 and nation['stock']['trucks']>150 and nation['manpower']>=15000:
            act('train infantry')
        turn=act('step 30')
        print(turn['date'],args.tag,'divisions',turn['player']['divisions'],'wars',turn['wars'])
        if turn['ending']:break
    act('check')
finally:
    process.stdin.close()
    process.wait()

