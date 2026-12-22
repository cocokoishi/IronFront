# IronFront 素材与来源

## 美术

封面和新闻图均使用内置图像生成工具制作，是为本项目设计的原创插画。新闻图片用于模拟年代氛围，不是档案照片。下列相对路径及英文提示词记录素材制作过程。

## 字体

[Google Fonts](https://github.com/google/fonts/tree/main/ofl) 提供 Noto Sans SC、Barlow Condensed、Cinzel 和 IBM Plex Mono。原始字体及 SIL Open Font License 1.1 许可保存在 Assets/Type。未将这些字体改作 GPL 授权。

## 数值

Data/Nations.psv 中人口、工厂、部队和资源是为模拟设定的初值与抽象单位，不是统计年鉴。地区的可操作性不代表对其主权或政权的认可。殖民地和交战各方的民众代价在推演里单独记录。

### Assets/Art/Valley.png

Use case: historical-scene
Asset type: a single original, full-bleed ultra-wide landscape 16:9 key painting for the title screen of a sophisticated 1936–1945 grand strategy game. No typography or interface at all.
Aerial overcast dawn over a vast eastern European river valley at the beginning of winter. Seen from a high ravine. At RIGHT foreground, a weary adult field officer from behind in a heavy charcoal greatcoat and a plain broad steel helmet, field glasses hanging from his hand, another radio operator crouched below, overlooking an entire theater of war below. In the mid distance on the right and center a line of distinct low silhouette period tanks with restrained small scale, army lorries on a curved muddy road, a crucial railway bridge across a broad steel-blue river, pale traces of snow and diffuse flotillas of smoke rising over a distant industrial city under siege. At upper center and right a small formation of three period twin-engine propeller bombers banking toward the hazy golden break in the clouds. The story is logistics and uncertainty at a colossal scale. The LEFT 38 percent is deliberately dark atmospheric open space in deep muted Prussian blue slate clouds, fading hills with few details for later addition of title and menu text. Left and bottom edges in shadow. No text anywhere. 
Hand-painted realism of a vintage 1940s historical book plate, contemporary masterful cinematic concept art, visible painterly brush grain, beautifully composed dramatic chiaroscuro, deep cool oil-indigo shadows contrasted with a shaft of amber daylight and warm smoke, desaturated olive and rusty ochre. Intricately researched machinery. Restrained, somber, nuanced. No logos, no slogans, no banners, no readable insignia or flags, no identifiable public figures, no fantasy, no modern aircraft, no gore, no interface, no border.

### Assets/Art/Press.png

Use case: historical-scene
Asset type: sprite sheet of 12 original black and white documentary news illustrations for a 1936-45 strategy game. Overall horizontal aspect ratio 3:2. Lay out EXACTLY 3 COLUMNS AND 4 ROWS, all 12 frames exactly equal size, tightly edge-to-edge like a contact sheet without any gaps, without borders. Each single frame is a wide landscape photograph of aspect ratio 2:1. Do not print any text or labels anywhere. No images cross any grid lines. 
Row 1 (left to right): period diplomats in business suits negotiating at a long polished table; industrial arsenal interior with furnace, sparks, adult workers; a column of advancing tanks in the dust of the farmlands with a soldier close by. 
Row 2: 1930s winter steam train pushing through the snow seen diagonally; a naval convoy of 1940 destroyers on the ocean; authentic WWII fighter propeller aircraft in formation in the clouds. 
Row 3: urban battle among ruined tenement streets with silhouettes of soldiers, no graphic content; adult civilian refugees walking with bags on the roadside; an East Asian city under siege seen from the air with plumes of smoke. 
Row 4: adult scientists at a 1930s radio laboratory; a crowd of adult civilians waving in a big European city at peace celebrations with paper falling through the air; oil derricks at a large old oilfield with a refinery smoking in the background.
All 12 have varied intentional compositions, photoreal vintage 35mm period press photography, consistent black and white silver gelatin, classic newspaper ink dots and slight film grain, bold tonal contrast. Historically grounded generic adults only, no identifiable public figures, no text, no dates, no watermarks, no insignia, no banners or symbols. Keep exactly twelve separate rectangular images.

## 地图资料

Tools/atlas.py 使用下列开放数据构造约 1936 年的世界底图。仅运行游戏时不需要下载原始 GIS 文件。

* [Natural Earth](https://www.naturalearthdata.com/about/terms-of-use/) 的 [1:50M 地形栅格](https://www.naturalearthdata.com/downloads/50m-raster-data/) 和 [v5.1.2 矢量数据](https://github.com/nvkelso/natural-earth-vector/tree/v5.1.2) 属于公有领域。使用海岸、地貌、海底、河湖、地名和现代行政区几何，现代城市规模仅用于筛选次级地名。
* [André Ourednik 等人的 Historical Basemaps](https://github.com/aourednik/historical-basemaps/tree/2bc211ee968eef5706857a171e68c199ae47c80f) 采用 GNU GPL v3。改编了 1938 年图层中德国、捷克斯洛伐克、波兰、罗马尼亚、芬兰、立陶宛的部分几何。修改包括恢复独立奥地利、调整边境、在更细的海岸线上栅格化，另按游戏尺度近似东亚与非洲的控制区。修改后的地图与生成程序同样按 GPL v3 提供。
* 投影为纬度 84°N 至 60°S、经线等间距的矩形图。极地、殖民地、部分争议区、微型岛屿与军阀边界有简化，港口或交通枢纽会取代过小的地块。省区由城市种子和扰动的最近点剖分生成，不是法定省界。少数历史地名可能使用现代译名。

使用 Python 3.12、NumPy 1.26、SciPy 1.11 与 Pillow 10.2，从仓库根目录执行 `python3 Tools/atlas.py`。脚本在 .cache 内下载并核对源数据，生成 Data/Atlas.json 与 Assets/Map 中两份 GZip 压缩的 8192 × 4608 双字节栅格。Territory 为小端序省区号，Surface 两字节分别表示地形明暗和环境色。渲染器在运行中根据控制权动态重绘。

### 三维地形

[NOAA ETOPO1 Ice Surface](https://www.ngdc.noaa.gov/mgg/global/relief/ETOPO1/tiled/) 采用格网点配准的 1 弧分双字节公开高程数据。[NOAA 对公有领域数据的说明](https://www.ngdc.noaa.gov/mgg/global/dem_faq.html)适用于本数据集。原始资料请参见 Amante & Eakins (2009), ETOPO1 1 Arc-Minute Global Relief Model, [doi:10.7289/V5C8276M](https://doi.org/10.7289/V5C8276M)。

运行 `python3 Tools/elevation.py` 可单独重建 Assets/Map/Height.bin。对每个顶点周围 5 × 5 个高程样本取平均并用 25 米为单位量化。地形纵向夸张便于用户在战略尺度分辨山脉。亚海平面地表按海平面处理，沿海的极小地块受战略地图分辨率限制。

## 音乐和音效

配乐《站台夜班》（Night Platform）和来电、按钮、时钟音效使用 Tools/score.py 中的原创旋律和合成器生成，不依赖任何采样库。安装 NumPy、SciPy 和含 libvorbis 的 FFmpeg 后执行 `python3 Tools/score.py` 可重建 Assets/Audio 目录内的声音。

## 桌面发行包

随附 [Godot 4.8 stable](https://godotengine.org/download/archive/4.8-stable/) 引擎的 [MIT 许可](Licenses/Godot.txt)和[第三方声明](Licenses/GodotThirdParty.txt)，以及 .NET 10 运行时的[许可](Licenses/Dotnet.txt)和[第三方声明](Licenses/DotnetThirdParty.txt)。生成发行包时复制这些文本及全部字体许可。Godot 提供了[引擎许可说明](https://godotengine.org/license/)。

## 海区与航路

`Data/Waters.psv` 包含 53 个游戏海区的中心、97 条连接和海峡通行权节点。重新生成 `Assets/Map/Territory.bin` 后可用 `python3 Tools/waters.py` 构建 `Data/Shipping.json` 和 `Assets/Map/Oceans.bin`。前者按水域网格搜索通航路径，再简化折线。极窄的海峡和运河使用人工控制点。后者保存最近海区编号及边界距离，供地形着色器绘制。这些航路是游戏用的抽象网络。
