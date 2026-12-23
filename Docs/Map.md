# 1936 地图与中国战场

主分支使用两种可以直接查询的地理层级。选择一块地会显示它的地形、交通、驻军和实际控制者。点击底部的区域总览按钮可以分辨附近哪些地块仍在己方手里。

![江苏地块总览](Screenshots/district.png)

## 在一条路上试试

```sh
./ironfront --country CHI -c 'district 河北' -c 'neighbors 卢沟桥' -c 'path 上海 南京'
./ironfront --country CHI -c 'tiles 江苏' -c 'border CHI EHB'
./play --country CHI --focus 北平 --zoom 5.5
```

城市名指向它所在的地块。编队按邻接边走到下一块，作战、驻防、设施、控制权和补给各自结算。在上海与南京之间有多条可行路线，控制沿途的城市不能自动占领其余地块。编号可以作为命令参数，例如 `tile 1`。用 `catchment 南京` 查询以南京为最近枢纽的一组地块，用 `district 江苏` 统计整个区域内不同控制方的地块与胜利点。

地图远景优先绘制不同控制方的分界与区域轮廓。放大后逐渐显出地块细线。粗线随控制权实时变化，地块的行政分组保持不变。全图有 21,952 个可独立控制的陆地地块和 1,577 个命名据点。地名中带「·西北」「·北2」的地块按相对位置编号，不代表实际村镇名称。

## 中国战场

按开局日期与游戏尺度近似各地的实际军事控制。色块和标签不表示主权立场。国内地方力量有独立的编队和预算。对青海、宁夏、河西走廊和四川各军的辖区只做战略范围上的分组，缺乏精确资料的边界保留简化。1936 年的行政区划和军政控制线不完全重合。

- 北平与天津留在中国方面。通县、唐山、秦皇岛等地按冀东伪政权处理，联系日本。参考[北京市密云区地方志](https://www.bjmy.gov.cn/stmy/zjmy/szzz/202307/P020231219413292408428.pdf#page=97)和[1935 年外交档案](https://history.state.gov/historicaldocuments/frus1935v03/d393)。
- 东北包含热河的战略区域。大连、旅顺与东北腹地分列。参考[吉林省地方志有关伪满洲国行政区划的记录](https://dfz.jl.gov.cn/zsjl/201606/t20160615_5216385.html)。
- 1936 年初中共根据地总部在瓦窑堡。延安与瓦窑堡分别建点。参见[陕北驻地变动记录](https://www.qinfeng.gov.cn/info/3632/151086.htm)。
- 广东、广西有各自的军事指挥，海南按当时的广东辖区分组。参见[两广事变相关记录](https://www.yantian.gov.cn/ytdayszxxw/lsjt/content/post_11735638.html)。河西走廊军队分布参考[张掖大辞典的军事组织条目](https://www.zhangye.gov.cn/szb/dzdt/njbz/201508/t20150824_51866.html)。

## 数据构造

`Tools/china.py` 采用 Natural Earth 的[公开省级基础几何](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_admin_1_states_provinces.geojson)，再按上述资料和城镇位置调整历史区划。1936 年的热河、绥远、察哈尔、宁夏等以近似界线重建。中国以外的大多数次级行政区采用据点附近的游戏分区。现有资料不能精确重建每一个县、飞地、租界或前哨。狭窄海峡与小岛仍受 8,192 × 4,608 地图分辨率限制。

`Data/China.psv` 与 `Data/Hubs.psv` 记录据点位置。运行 `python3 Tools/atlas.py` 构建底图，`Tools/fields.py` 根据战区密度细分可通行地块。然后运行 `python3 Tools/boundaries.py` 与 `python3 Tools/waters.py`，刷新边界距离、海区和航线。用 `dotnet run -c Release --project Tests` 检查城市位置、邻接的双向性与局部控制变化。更多来源见[素材清单](Assets.md)。

## 近景与移动

按右下方的 3D 按钮推进到部队附近，按住中键平移，Z 和 C 环绕目标。近景投影会随俯角和高度改变。地形、模型与屏幕拾取沿用同一套三角形高度。国界在地块交界处按双方控制权计算，攻占地块后随控制权变更。河道从 Natural Earth 的河流中心线生成，沿高程网格绘成带状网格。缩放时只保留当前尺度可辨认的支流。小河和渡口经过简化，战斗中的涉水修正以战报为准。

在软件渲染器下，拖动透视镜头时地表会暂时降低采样，仪表和命令按钮保留原分辨率。停稳后恢复设置中指定的画质。录像和截图禁用这项缩放，也可以用 `--fixed-raster` 手动禁用。测量示例为 `./play --bench --map --country CHI --focus 北平 --pan 17 --zoom 8 --quality 1`，终端分别输出移动与静止时的帧率和地表分辨率。

`python3 Tools/watercourses.py` 下载并核对 Natural Earth v5.1.2 的河流中心线矢量数据，按游戏投影生成 `Assets/Map/Rivers.bin`。原始数据与许可见[素材清单](Assets.md)。

## 海区与港口

海区编号独立于陆地地块。运行 `python3 Tools/harbours.py` 可在更新 `Tools/waters.py` 的产物之后重建 `Data/Harbours.json` 和 `Data/Coasting.json`。工具使用海岸栅格，在海面上查找通往海区航路的最短路径。同一海区的两港之间，在该海区的水面网格内查找近岸航路，排除受政治控制的狭窄水道。

相邻海区间还有 6,127 对双向水路，保存在 `Data/CoastalLinks.json`。每条航迹只穿越一次公共边界，保留边界两侧紧邻的海面坐标。船队按实际经过的水面距离切换所在海区，途中撤回会沿出发后经过的那段水路折返。核算油耗、时间和货运航程时，同区及相邻海区直达运输取水上航程和两港地理距离中的较大值。

穿越多个海区、受管制海峡以及需要改道的船团仍由港口出海段、海区间航段和进港段组成，按基础路程及绕航里程折算。直达线路不能绕过海峡控制权。

- 汉堡经易北河口进入北海。河道只有少数像素宽，出海点从河口开始。[汉堡港的航道说明](https://www.hafen-hamburg.de/en/portofhamburg/fairway-adjustment/)
- [欧洲航天局对里海的说明](https://www.esa.int/nb/articles/about-us/directorates/earth-observation-programmes/the-caspian-sea)将其列为内陆水体。巴库保留油田，通过陆路转运。游戏目前只模拟远洋运输，没有单独建模里海航运。
- 亚速海与黑海的航路设有刻赤海峡控制点。马里乌波尔的运输船需要先进入亚速海。[美国国家航空航天局对该海峡的说明](https://esrs.jsc.nasa.gov/Collections/EarthFromSpace/photoinfo.pl?PHOTO=STS060-85-BT)

港口是所属地块的运输设施。部分地块的命名城镇离海岸有一定距离，靠泊点取滨海水域。海岸解析度和海区中心点还会造成局部航迹偏差。
