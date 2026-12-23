"""Rebuild the 1936 campaign's terrain, political index and land graph.

Python 3.12, Pillow, NumPy and SciPy. Run at repo root. The game and CLI use
the compiled results without Python, network access or processing GIS data.
"""
from collections import defaultdict
from pathlib import Path
from hashlib import sha256
from urllib.request import urlretrieve
from zipfile import ZipFile
from io import BytesIO
import argparse
from china import rebuild as china_1936
from fields import build as subdivide
import gzip
import json
import math
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt, map_coordinates, label
from scipy.spatial import cKDTree

W, H = 8192, 4608
Y0 = 84
parser = argparse.ArgumentParser()
parser.add_argument('--cache', type=Path, default=Path('.cache'))
parser.add_argument('--regions-only', action='store_true', help='Fast test build without relief')
opt = parser.parse_args()
opt.cache.mkdir(exist_ok=True)
RNG = np.random.default_rng(19360101)
NE = 'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/'
HIST = 'https://raw.githubusercontent.com/aourednik/historical-basemaps/2bc211ee968eef5706857a171e68c199ae47c80f/geojson/'
SR = 'https://naturalearth.s3.amazonaws.com/50m_raster/'
checksums = {
    'ne_10m_admin_1_states_provinces.geojson': '22d0e3ad85eb3e27f17cabf8ba2d50e554fbc27a87796ff891d958185da62fb5',
    'world1938.json': '89cb863333cada55264e2963d0075d5fc6bc4569a2b0964f05d6b978f5fce519',
    'NE2_50M_SR.zip': '0e9838cb3acb10ce4674b74a8f79bd5aae02e4b715185d54f018afaf4d9451f4',
    'OB_50M.zip': '7339ee90615232596bbfd67f20c09bbefaef596ab0fdddc45dcb56edc3b98710',
    'SR_50M.zip': 'ff810f5f2747463fd8ffa612b23e5f5e5d593a345218976872b6749610976ab7',
    'ne_50m_admin_0_countries.geojson': '3e458fc036ad0a66411f2c1e6cac49c5d7bfb81cb1123bc513b22511a2b7fdeb',
    'ne_50m_lakes.geojson': 'd350b75978b26fe839b797c2c529b2fb8f47fb3983c03f4964e36d5df9378a52',
    'ne_10m_populated_places.geojson': '9b8e3de09048ef00dfc70357dbb9fa324493f214b5e0ae4daf1aa79a8d10116b',
    'ne_50m_rivers_lake_centerlines.geojson': 'f286e0ce978fde999ca2d7a78c764be08542e19b63cded52b05c12d5173ccc51',
}

def fetch(name):
    url = HIST+'world_1938.geojson' if name=='world1938.json' else (NE if name.endswith('.geojson') else SR)+name
    path = opt.cache/name
    if not path.exists():
        urlretrieve(url, path)
    if sha256(path.read_bytes()).hexdigest()!=checksums[name]:
        raise RuntimeError('Unexpected input file '+name)
    return path

def features(name):
    return json.loads(fetch('ne_50m_'+name+'.geojson').read_text())['features']

def records(name):
    for line in Path('Data/'+name+'.psv').read_text().splitlines():
        if line and not line.startswith('#'):
            yield line.split('|')

def project(lon,lat,*_):
    return (round((lon+180)*W/360),round((Y0-lat)*32))

def lines(geometry):
    return geometry['coordinates'] if geometry['type'].startswith('Multi') else [geometry['coordinates']]

def fill(draw, geom, val):
    for poly in lines(geom):
        if len(poly[0])>2:
            draw.polygon([project(*p) for p in poly[0]],fill=val)

nations = {line[0]:line for line in records('Nations') if float(line[8])>0}
ids = {tag:i+1 for i,tag in enumerate(nations)}
names = ['']+list(nations)
translation = {
    'ENG':'GBR SGS IOT SHN PCN AIA FLK CYM BMU VGB TCA MSR JEY GGY IMN ARE UGA TTO TON TGO TZA SWZ SDS SDN LKA SOL SLB SLE SYC VCT LCA KNA QAT NGA MUS MLT MDV MWI LSO KWT KIR KEN JOR JAM ISR PSX GUY GRD GMB GHA FJI DMA CYP CYN BRN BWA BLZ BHR BHS BRB ATG ZWE ZMB HKG VUT NAM',
    'FRA':'FRA VNM TUN SYR SEN NER MRT MLI MDG MAR LBN LAO GIN GAB SPM WLF MAF BLM PYF NCL ATF DZA CIV DJI TCD CAF COG CMR COM KHM BFA BEN MCO',
    'SOV':'RUS UZB UKR TKM TJK KGZ KAZ GEO BLR AZE ARM',
    'GER':'DEU','JAP':'JPN KOR PRK TWN PLW FSM MHL MNP','POL':'POL',
    'YUG':'SRB MNE SVN HRV BIH MKD KOS','CZE':'CZE SVK','AUS':'AUT',
    'USA':'USA VIR GUM ASM PRI','ITA':'ITA LBY ERI SOM VAT SMR',
    'POR':'PRT MOZ MAC GNB CPV AGO STP TLS','SPR':'ESP GNQ SAH AND',
    'BEL':'BEL COD BDI RWA','HOL':'NLD SUR CUW ABW SXM','NOR':'NOR',
    'SWE':'SWE','DEN':'DNK GRL FRO ISL','FIN':'FIN ALD','SWI':'CHE LIE',
    'ROM':'ROU MDA','BUL':'BGR','LIT':'LTU','LAT':'LVA','GRE':'GRC',
    'IRE':'IRL','OMA':'OMN','HAI':'HTI','RAJ':'IND BGD PAK MMR KAS','CHI':'CHN',
    'SIA':'THA','NEP':'NPL','BHU':'BTN','INS':'IDN','PHI':'PHL',
    'MAL':'MYS SGP','PER':'IRN','MON':'MNG','LIB':'LBR','SAF':'ZAF',
    'AST':'AUS ATC PNG HMD NFK NRU','NZL':'NZL WSM NIU COK','PRU':'PER',
    'URG':'URY','PAR':'PRY','GUA':'GTM','ELS':'SLV','HON':'HND','COS':'CRI',
}
# Namibia administered by South Africa. Togoland is here grouped with France.
translation['SAF'] += ' NAM'
translation['FRA'] += ' TGO'
worldmap = {code:key for key,codes in translation.items() for code in codes.split()}
base = Image.new('L',(W,H))
draw = ImageDraw.Draw(base)
countries = {x['properties']['ADM0_A3']:x['geometry'] for x in features('admin_0_countries')}
for code,geom in countries.items():
    if code in ('ATA','IOA','TUV'): continue
    tag = worldmap.get(code,code)
    if tag not in ids:
        raise KeyError('Unmapped country '+code)
    fill(draw,geom,ids[tag])
# Keep the more detailed Natural Earth coastline while rebuilding interwar borders.
original = np.array(base)
coast = original>0
hist = json.loads(fetch('world1938.json').read_text())['features']
for i,tag in [(125,'GER'),(123,'CZE'),(128,'POL'),(93,'ROM'),(135,'FIN'),(42,'LIT')]:
    fill(draw,hist[i]['geometry'],ids[tag])
for code in ('AUT','CZE','SVK','LUX','BEL','NLD','CHE','DNK','FRA','LVA','EST'):
    fill(draw,countries[code],ids[worldmap.get(code,code)])
# East Prussia, Lithuania and the Polish corridor.
fill(draw,hist[128]['geometry'],ids['POL'])
# Geographical generalizations for autonomous zones and contested frontiers.
def area(tag, coords):
    pts = [project(*p) for p in coords]
    chain=[]
    rng=np.random.default_rng(38000+ids[tag])
    for (x,y),(xx,yy) in zip(pts,pts[1:]+pts[:1]):
        n=max(1,int(math.hypot(xx-x,yy-y)/4))
        for k in range(n):
            roughness=0 if k==0 or y==yy else min(n/7,2.8)
            chain.append((int(x+(xx-x)*k/n+rng.normal()*roughness),int(y+(yy-y)*k/n+rng.normal()*roughness)))
    draw.polygon(chain,fill=ids[tag])
area('GER',[(19.32,54.46),(19.08,53.78),(19.94,53.18),(20.8,53.12),(22.0,53.46),(22.85,54.32),(22.7,55.08),(21.25,55.28),(20.48,55.17)])
area('POL',[(18.03,54.78),(19.13,54.46),(18.85,53.4),(17.45,53.22),(17.29,53.85)])
area('CZE',[(21.81,48.63),(22.7,48.82),(23.5,48.99),(24.4,48.18),(23.96,47.95),(22.85,48.02),(22.4,48.14)])
area('ENG',[(-59.58,47.82),(-59.32,51.68),(-55.57,51.83),(-51,49),(-51.98,46.28),(-57,46.98)])
for code in ('MNG','RUS','KAZ','IND','NPL','PAK','AFG','KGZ','BTN','MMR','VNM','LAO','PRK','KOR','TJK','HKG','MAC'):
    if code=='RUS':
        patch=Image.new('L',(W,H))
        fill(ImageDraw.Draw(patch),countries[code],255)
        base.paste(ids['SOV'],(project(75,84)[0],0,W,H),patch.crop((project(75,84)[0],0,W,H)))
    else:
        fill(draw,countries[code],ids[worldmap.get(code,code)])
area('TAN',[(88.7,50),(91,52.1),(95,52.8),(98.7,53.1),(99.4,50.5),(97,50.2),(91.8,50.4)])
area('JAP',[(141,50),(144.7,50),(144.7,45.5),(141,45.5)])

area('ENG',[(42.7,12.5),(44.5,13.82),(47,14.5),(49.9,16.2),(52.3,16.5),(52.3,12)])
area('SPR',[(-6.4,36.1),(-5.52,35),(-4.15,35.14),(-2.6,35),(-2,36.1)])
for lake in features('lakes'):
    if lake['properties']['scalerank']<=4:
        fill(draw,lake['geometry'],0)
country=np.array(base)
country[~coast]=0
# Erase slivers between independently digitized strips of border.
ghost=(country==ids['GER']) & ~np.isin(original,[ids[k] for k in ('GER','POL','SOV')])
country[ghost]=original[ghost]
country[(original==ids['SOV']) & (country==ids['SOV']) & (np.arange(W)[None,:]<project(22.9,0)[0]) & (np.arange(H)[:,None]>project(0,55.45)[1]) & (np.arange(H)[:,None]<project(0,53.8)[1])]=ids['GER']
# The lower-detail historical coastline leaves a modern Polish strip on
# Pomerania and the Oder estuary. Preserve the interwar Polish corridor.
pomerania=country[project(0,54.93)[1]:project(0,53.44)[1],project(13.78,0)[0]:project(17.61,0)[0]]
pomerania[pomerania==ids['POL']]=ids['GER']
# The interwar Ruthenian border was split between Poland, Romania and Czechoslovakia.
corner=country[1090:1168,4590:4677]
corner[(corner==ids['SOV'])&(np.arange(len(corner))[:,None]<59)]=ids['POL']
corner[corner==ids['SOV']]=ids['ROM']
china,names_china,cx,cy=china_1936(country,original,ids,fetch('ne_10m_admin_1_states_provinces.geojson'),project)
# Reapply water masks at lakes and estuaries. Correcting local control
# must not fill inland lakes or erase islands.
country[~coast]=0
for lake in features('lakes'):
    if lake['properties']['scalerank']<=4:
        fill(draw,lake['geometry'],0)
country[np.array(base)==0]=0
np.save(opt.cache/'control.npy',country)
np.save(opt.cache/'china.npy',china)
(opt.cache/'provnames.txt').write_text('\n'.join(names_china))
del original,ghost
del base,draw,coast,patch
seeds=defaultdict(list)
occupied=set()
china_tags={'CHI','PRC','EHB','MAN','SHX','YUE','SIC','XSM','NIN','GXC','YUN','SIK','TIB'}

def add(tag,name,lon,lat,weight,flags='',pinned=True):
    lon,lat=float(lon),float(lat)
    x,y=project(lon,lat)
    if x<0 or x>=W or y<0 or y>=H:return
    if country[y,x]!=ids[tag]:
        # Match port coordinates to nearby land. Tiny military islands are enlarged.
        x0,y0=max(0,x-10),max(0,y-10)
        yy,xx=np.where(country[y0:y+11,x0:x+11]==ids[tag])
        if len(xx):
            i=np.argmin((xx+x0-x)**2+(yy+y0-y)**2)
            x,y=int(xx[i])+x0,int(yy[i])+y0
        elif pinned:
            if country[y,x]!=0: print('Adjusted enclave',tag,name,names[country[y,x]])
            country[y-2:y+3,x-2:x+3]=ids[tag]
        else:return
    if (x,y) in occupied:
        if not pinned:return
        dist,x,y=min((dx*dx+dy*dy,x+dx,y+dy) for dx in range(-4,5) for dy in range(-4,5)
            if (x+dx,y+dy) not in occupied and country[y+dy,x+dx]==ids[tag])
        print('Adjacent centers',name,dist)
    if not pinned:
        gap=43 if -12<lon<48 and 34<lat<66 else (66 if 80<lon<145 and 10<lat<55 else 102)
        if any((x-c['X'])**2+(y-c['Y'])**2<gap**2 for c in seeds[tag]):return
    if any(name==c['Name'] for c in seeds[tag]):return
    occupied.add((x,y))
    seeds[tag].append(dict(Tag=tag,Name=name,X=x,Y=y,Value=int(weight),Flags=flags))
for tag,rec in nations.items():
    add(tag,rec[2],rec[3],rec[4],10,'cia'+('p' if tag in 'ENG JAP DEN NOR SWE FIN POR PHI CUB GRE NZL MAL INS URG ARG PRU OMA IRE EST LAT EGY YUE'.split() else ''))
for tag,*hubs in [*records('Hubs'),*records('China')]:
    for hub in hubs: add(tag,*hub.split(','))
for f in sorted(json.loads(fetch('ne_10m_populated_places.geojson').read_text())['features'],key=lambda f:-f['properties']['POP_MAX']):
    pr=f['properties']
    lon,lat=pr['LONGITUDE'],pr['LATITUDE']
    x,y=project(lon,lat)
    if not (0<=x<W and 0<=y<H):continue
    tag=names[country[y,x]]
    if not tag or tag in china_tags:continue
    if not pr['NAME_ZH']: continue
    name=pr['NAME_ZH']
    if not name or name in ['伏尔加格勒','圣彼得堡','加里宁格勒','胡志明市','叶卡捷琳堡','雅加达','内比都','巴西利亚','伊斯兰堡','深圳市','深圳','加格达奇','苏维埃港','东京都','哥本哈根市','雅穆苏克罗','阿布贾','努尔苏丹','阿斯塔纳','中央区','华盛顿哥伦比亚特区','大庆','第比利斯市','安卡拉市','东莞','首尔','深圳市','比什凯克','马普托','金夏沙','金沙萨','内比都','伏尔加格勒市','荷属安的列斯']:continue
    add(tag,name.split('(')[0].split('（')[0],lon,lat,2 if pr['POP_MAX']>500000 else 1,'',False)
# Index 0 is the open sea. A perturbation field breaks straight Voronoi seams
# without severing battlefronts that share a substantial boundary.
nodes = [dict(Tag='',Name='海域',X=0,Y=0,Value=0,Flags='')]
index=np.zeros((H,W),dtype=np.uint16)
# Use a single shared set of noise fields for all countries.
def noise_layers():
    return [(d,a,RNG.normal(size=(H//d+2,W//d+2)).astype(np.float32)) for d,a in [(40,5),(12,2.2),(4,1.2)]]
def jitter(layers,y,x):
    return sum(map_coordinates(grid,[y/d,x/d],order=1)*a for d,a,grid in layers)
noisex,noisey=noise_layers(),noise_layers()
for tag in nations:
    yy,xx=np.where(country==ids[tag])
    points=np.array([[p['X'],p['Y']] for p in seeds[tag]])
    tree=cKDTree(points)
    for k in range(0,len(yy),350000):
        y,x=yy[k:k+350000],xx[k:k+350000]
        coords=np.c_[x+jitter(noisex,y,x),y+jitter(noisey,y,x)]
        cells=tree.query(coords,workers=2)[1]
        index[y,x]=len(nodes)+cells
    for j,p in enumerate(seeds[tag]):
        index[p['Y'],p['X']]=len(nodes)+j
    nodes+=seeds[tag]
del country,noisex,noisey
print('Strategic centers',len(nodes)-1)
np.save(opt.cache/'hubs.npy',index)
(opt.cache/'hubs.json').write_text(json.dumps(nodes,ensure_ascii=False))
index=subdivide(index,nodes,ids,china,names_china,cx,cy)
print('Land cells',len(nodes)-1)
np.save(opt.cache/'index.npy',index)
# Exclude inland lakes from the automatic assignment of seagoing ports.
# Large straits may be only one cell across in the raster, so seed seas
# with ocean access explicitly and use diagonal water connectivity.
basin,_=label(index==0,structure=np.ones((3,3),np.uint8))
navigable=set()
for lon,lat in [(-35,35),(-160,13),(160,27),(18,37),(18,56),(35,43),(35,27),(90,5),(52,26)]:
    x,y=project(lon,lat)
    if basin[y,x]: navigable.add(basin[y,x])
ocean=np.isin(basin,list(navigable))
del basin
connected=defaultdict(set)
coast_count=defaultdict(int)
contacts=defaultdict(int)
for a,b,water_a,water_b in ((index[1:],index[:-1],ocean[1:],ocean[:-1]),
                            (index[:,1:],index[:,:-1],ocean[:,1:],ocean[:,:-1])):
    for land,water in ((a,water_b),(b,water_a)):
        for node,size in enumerate(np.bincount(land[water & (land!=0)])):
            if size:coast_count[node]+=int(size)
    change=a!=b
    left,right=a[change].astype('int64'),b[change].astype('int64')
    pairs,counts=np.unique(np.minimum(left,right)*65536+np.maximum(left,right),return_counts=True)
    for key,count in zip(pairs,counts):
        contacts[divmod(int(key),65536)]+=count
for (a,b),count in contacts.items():
    if a==0:
        if 'p' not in nodes[b]['Flags'] and coast_count[b]>15 and nodes[b]['Value']>=2:
            nodes[b]['Flags']+='p'
        continue
    p,q=nodes[a],nodes[b]
    if math.hypot(p['X']-q['X'],p['Y']-q['Y'])>570: continue
    if count>=2 and math.hypot(p['X']-q['X'],p['Y']-q['Y'])<=110:
        connected[a].add(b)
        connected[b].add(a)
# Intervening cells must be crossed. Do not install shortcuts between
# formerly adjacent regional hubs. Ferry links use the sea routing model.
for i,count in coast_count.items():
    if i>0 and count>=3:nodes[i]['Flags']+='b'
for i,node in enumerate(nodes):
    node['Adjacent']=sorted(connected[i])
    node['Area']=0
    if i and not connected[i] and 'p' not in node['Flags']:
        if coast_count[i]>0:node['Flags']+='p'
        else:
            local=[(k2 if i==k1 else k1) for (k1,k2),d in contacts.items() if k1 and i in (k1,k2)]
            if local:
                other=min(local,key=lambda v:math.hypot(node['X']-nodes[v]['X'],node['Y']-nodes[v]['Y']))
                connected[i].add(other);connected[other].add(i)
                node['Adjacent']=[other]
                if other<i:nodes[other]['Adjacent']=sorted(connected[other])
            else:
                # Very small islands in inland lakes have no access to ocean
                # shipping. Link only to the nearest bank of their own side.
                banks=[j for j,q in enumerate(nodes) if j!=i and q['Tag']==node['Tag'] and connected[j]]
                other=min(banks,key=lambda j:math.hypot(node['X']-nodes[j]['X'],node['Y']-nodes[j]['Y']))
                connected[i].add(other);connected[other].add(i)
                node['Adjacent']=[other]
                if other<i:nodes[other]['Adjacent']=sorted(connected[other])
                node['Flags']+='v'
del ocean,water_a,water_b,water
for i,val in enumerate(np.bincount(index.ravel())):
    nodes[i]['Area']=int(val)
for i,p in enumerate(nodes[1:],1):
    if index[p['Y'],p['X']]!=i:raise ValueError('Duplicated capital '+p['Name'])
if opt.regions_only:
    (opt.cache/'provinces.json').write_text(json.dumps(nodes,ensure_ascii=False))
    quit()


def grid(name):
    with ZipFile(fetch(name+'.zip')) as f:
        tif=next(s for s in f.namelist() if s.endswith('.tif'))
        data=np.asarray(Image.open(BytesIO(f.read(tif))))
    return data[np.ix_(((90-Y0)*30+np.arange(H)*30/32).astype(int),
                       (np.arange(W)*data.shape[1]/W).astype(int))]

# These two scalar fields drive hill shading, fertile/arid tinting, engraved
# shallow-water contours, and the combat terrain classification.
print('Sampling terrestrial and marine grids')
relief=grid('SR_50M')
earth=grid('NE2_50M_SR')
sea=grid('OB_50M')[:,:,1]
river=Image.new('L',(W,H))
pen=ImageDraw.Draw(river)
for shape in features('rivers_lake_centerlines'):
    rank=shape['properties']['scalerank']
    if rank>6:continue
    for line in lines(shape['geometry']):
        if len(line)>=2: pen.line([project(*pt) for pt in line],fill=1,width=1 if rank>1 else 2)
river=np.asarray(river)
for i,node in enumerate(nodes):
    if not i:continue
    x,y=node['X'],node['Y']
    radius=min(12,max(3,int(math.sqrt(node['Area'])/2)))
    sl=np.s_[max(y-radius,0):y+radius+1,max(x-radius,0):x+radius+1]
    rugged=relief[sl].std()
    arid=earth[sl][:,:,0].mean()-earth[sl][:,:,1].mean()
    f=node['Flags']
    if 'h' in f or rugged>=26: terrain='山地'
    elif 'w' in f or (y<920 and (x<3700 or x>4700) and 'i' not in f): terrain='森林'
    elif 'd' in f or arid>7: terrain='沙漠'
    elif rugged>=14: terrain='丘陵'
    elif arid<-26 and y>1900: terrain='丛林'
    else: terrain='平原'
    if 'v' not in f and river[sl].sum()>max(3,radius): node['Flags']+='v'
    node['Terrain']=terrain

out=Path('Assets/Map')
out.mkdir(exist_ok=True,parents=True)
def emit(name,array):
    path=out/(name+'.bin')
    path.write_bytes(gzip.compress(array.tobytes(),compresslevel=5,mtime=0))
    print(path,path.stat().st_size)
emit('Territory',index.astype('<u2'))
# Avoid storing a 4-channel photo in the distribution. The renderer tints
# every point by current controller and uses these scalars for surface detail.
d=distance_transform_edt(index==0).astype(np.float32)
bands=np.empty((H,W,2),dtype=np.uint8)
for start in range(0,H,128):
    sl=np.s_[start:start+128,:]
    water=index[sl]==0
    shade=relief[sl].astype('f')-206
    seabed=sea[sl].astype('f')-173
    depth=np.clip(158+seabed*2.1+57*np.exp(-d[sl]/12),32,252)
    tone=earth[sl][:,:,0].astype('f')-earth[sl][:,:,1]
    bands[sl][:,:,0]=np.where(water,depth,np.where(river[sl],3,np.clip(128+shade*1.55,14,246))).astype('uint8')
    bands[sl][:,:,1]=np.where(water,np.clip(255-5*d[sl],0,255),np.clip(155+tone*3,12,248)).astype('uint8')
bands[:,:,1]&=248
bands[:,:,0]=np.where(bands[:,:,0]==3,3,bands[:,:,0]&252)
emit('Surface',bands)
# The Durrës roadstead shares the capital's tile. Vlorë has a separate
# coastal tile. Preserve the numbering used by existing saves and orders.
for node in nodes:
    if node['Tag'] != 'ALB':
        continue
    if node['Name'] == '萨兰达·西北':
        node.update(Name='弗洛勒', X=4540, Y=1394)
    if node['Name'] in ('地拉那', '萨兰达', '弗洛勒') and 'p' not in node['Flags']:
        node['Flags'] += 'p'
# Distinguish the Italian Dodecanese from the Greek Cyclades on the
# original numbered cells. Amorgos kept a Rhodes catchment in the survey.
for node in nodes:
    if node['Name'] == '罗得·西' and node['X'] == 4688:
        node.update(Name='阿莫尔戈斯', Hub=998, Terrain='丘陵')
    elif node.get('Hub') == 1003:
        node['Tag'] = 'ITA'
        if node['Name'] == '罗得·西2':
            node.update(Name='阿斯蒂帕莱阿', Terrain='丘陵')
        if node['Name'] == '罗得' and 'p' not in node['Flags']:
            node['Flags'] += 'p'
Path('Data/Atlas.json').write_text('[\n'+',\n'.join(json.dumps(n,ensure_ascii=False,separators=(',',':')) for n in nodes)+'\n]\n')
