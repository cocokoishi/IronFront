"""1936 campaign control and provincial groupings in the China theater.

Starting points are Natural Earth's public-domain polygons. The historical
adjustments below follow river valleys, towns and contemporary divisions at
game scale. They model effective control, not sovereignty or modern borders.
"""
from PIL import Image, ImageDraw
import json
import numpy as np
from scipy.ndimage import distance_transform_edt

# Municipalities formed later are folded back into the surrounding province.
# Province labels and political authority are independent fields.
NAMES = {
    "XJ":"新疆","XZ":"西藏","NM":"绥远","GS":"甘肃","YN":"云南","HL":"黑龙江",
    "JL":"吉林","LN":"辽宁","GX":"广西","GD":"广东","HI":"广东","FJ":"福建",
    "ZJ":"浙江","SH":"上海","JS":"江苏","SD":"山东","HE":"河北","TJ":"河北",
    "BJ":"河北","SC":"四川","CQ":"四川","GZ":"贵州","HN":"湖南","NX":"宁夏",
    "SN":"陕西","QH":"青海","SX":"山西","JX":"江西","HA":"河南","HB":"湖北",
    "AH":"安徽"
}

def rebuild(country, original, ids, source, project):
    x0,y0=project(70,56)
    x1,y1=project(139,16)
    coordinates=(slice(y0,y1),slice(x0,x1))
    base=original[coordinates]
    data=country[coordinates]
    mainland=(base==ids['CHI'])
    def xy(a,b,*extra):
        x,y=project(a,b)
        return (x-x0,y-y0)
    w,h=x1-x0,y1-y0
    names=['']+list(dict.fromkeys(NAMES.values()))+['热河','察哈尔','西康地区','关东州','广州湾','兴安','海南']
    provinces=Image.new('L',(w,h))
    draw=ImageDraw.Draw(provinces)
    for f in json.loads(source.read_text())['features']:
        pr=f['properties']
        if pr.get('adm0_a3')!='CHN':continue
        code=pr['iso_3166_2'][3:]
        if code not in NAMES:continue
        geom=f['geometry']
        polygons=geom['coordinates'] if geom['type']=='MultiPolygon' else [geom['coordinates']]
        for poly in polygons:
            if len(poly[0])>=3:draw.polygon([xy(*p) for p in poly[0]],fill=names.index(NAMES[code]))
    districts=np.array(provinces)
    # Fill shoreline slivers caused by the different chart scales.
    if (mainland & (districts==0)).any():
        nearest=distance_transform_edt(districts==0,return_distances=False,return_indices=True)
        missing=mainland & (districts==0)
        districts[missing]=districts[tuple(nearest[:,missing])]
    districts[~mainland]=0
    def province(*choices):return np.isin(districts,[names.index(x) for x in choices])
    def inside(poly):
        m=Image.new('L',(w,h))
        ImageDraw.Draw(m).polygon([xy(*pt) for pt in poly],fill=1)
        return np.array(m,dtype=bool) & mainland
    def set_area(mask,tag=None,province_name=None):
        if tag:data[mask]=ids[tag]
        if province_name:districts[mask]=names.index(province_name)
    def polygon(poly,tag=None,province_name=None,limit=None):
        mask=inside(poly)
        if limit is not None:mask &= limit
        set_area(mask,tag,province_name)
    longitude=(np.arange(x0,x1)[None,:]*360/original.shape[1]-180)
    latitude=(84-np.arange(y0,y1)[:,None]/32)
    data[mainland]=ids['CHI']
    inner=province('绥远')
    # A strip of the old Ningxia province extended across the Alxa plateau.
    alxa=inner & ((longitude<105.6) | ((longitude<106.8)&(latitude<40.4)))
    set_area(alxa,'NIN','宁夏')
    chahar=inside([(112.2,47),(112.4,43.5),(113.48,41.8),(113.68,40.75),
        (113.98,39.93),(114.38,39.72),(114.93,39.58),(115.57,40.21),
        (116.02,40.57),(116.25,41.05),(116.52,42.23),(116.84,43.24),(118.1,47)])
    set_area(chahar & province('河北','绥远'),'CHI','察哈尔')
    # Rehe included the northern passes above the old Wall and Chifeng.
    rehe=inside([(116.05,40.97),(116.76,40.69),(117.32,40.62),(117.77,40.34),
        (118.38,40.32),(118.76,40.48),(119.62,40.14),(120.23,40.84),
        (120.65,41.12),(120.11,42.07),(119.63,42.85),(119.9,43.81),
        (118.03,44.77),(116.85,43.8),(116.5,42.35)])
    set_area(rehe,'MAN','热河')
    set_area(province('辽宁','吉林','黑龙江'),'MAN')
    east=province('绥远') & ((longitude>116.84)|((latitude>44.92)&(longitude>115.7)))
    set_area(east & (latitude>=48),'MAN','黑龙江')
    set_area(east & (latitude<48),'MAN','兴安')
    # Tongzhou and Tangshan, excluding Beiping, Tianjin and the railway west
    # of the demilitarized zone. Japan held the leased tip at Dalian directly.
    polygon([(116.45,40.53),(116.59,40.08),(116.55,39.79),(116.83,39.57),
        (117.15,39.53),(117.41,39.33),(117.75,39.15),(118.14,38.76),
        (119.08,38.72),(119.97,39.15),(119.85,39.92),(119.76,40.1),(119.28,40.25),
        (118.87,40.44),(118.41,40.27),(117.84,40.31),(117.43,40.53),
        (117.07,40.62),(116.65,40.69)],'EHB','河北')
    polygon([(120.86,39.12),(121.53,39.58),(122.14,39.46),
        (122.5,39.22),(122.58,38.61),(120.98,38.56)],'JAP','关东州')
    set_area(province('山西','绥远'),'SHX')
    set_area(province('新疆'),'SIK')
    set_area(province('宁夏'),'NIN')
    set_area(province('青海'),'XSM')
    set_area(province('甘肃') & (longitude<104.14) & (latitude>37.5),'XSM')
    set_area(province('西藏'),'TIB')
    set_area(province('云南'),'YUN')
    set_area(province('广西'),'GXC')
    set_area(province('广东'),'YUE')
    set_area(province('四川'),'SIC')
    # The western Sichuan highlands were governed separately from the basin.
    # The provincial organization here was still being prepared in 1936.
    polygon([(97.7,33.8),(100.55,33.28),(101.22,31.6),(102.64,30.49),
        (103.58,29.86),(102.85,28.86),(103.15,27.65),(102.0,26.35),
        (97.6,26.1)],'SIC','西康地区',province('四川'))
    # Coastal Qinzhou and Hepu then belonged to Guangdong.
    polygon([(107.27,21.3),(107.95,22.21),(108.49,22.33),(109.22,22.42),
        (109.84,22.16),(110.55,21.20),(109.77,20.76)],'YUE','广东',province('广西'))
    polygon([(110.16,21.4),(110.56,21.42),(110.69,21.25),(110.56,20.90),
        (110.29,20.86),(110.13,21.10)],'FRA','广州湾')
    # Rural Shaanxi-Gansu bases. The seat on the start date was Wayaobu.
    # The Yan'an county center was still outside the enclave.
    polygon([(107.45,37.04),(107.9,37.28),(108.55,37.19),(108.91,37.46),
        (109.48,37.47),(109.75,37.31),(110.18,37.23),(110.47,36.94),
        (110.31,36.65),(109.78,36.68),(109.44,36.77),(109.23,36.55),
        (109.25,36.18),(108.97,35.96),(108.59,36.09),(108.18,35.9),
        (107.86,36.32),(107.54,36.48)],'PRC',limit=province('陕西','甘肃'))
    return districts,names,x0,y0
