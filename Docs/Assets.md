# IronFront 素材与来源

## 美术

封面和新闻图均使用内置图像生成工具制作，是为本项目设计的原创插画。新闻图片用于模拟年代氛围，不是档案照片。下列相对路径及英文提示词记录素材制作过程。

## 字体

[Google Fonts](https://github.com/google/fonts/tree/main/ofl) 提供 Noto Sans SC、Barlow Condensed、Cinzel 和 IBM Plex Mono。原始字体及 SIL Open Font License 1.1 许可保存在 Assets/Type。未将这些字体改作 GPL 授权。

## 数值

Data/Nations.psv 中人口、工厂、部队和资源是为模拟设定的初值与抽象单位，不是统计年鉴。地区的可操作性不代表对其主权或政权的认可。殖民地和交战各方的民众代价在推演里单独记录。

### 资源与煤炭

煤炭供应的相对规模参考[英国下议院 1937 年公布的欧美产量表](https://api.parliament.uk/historic-hansard/commons/1937/jul/05/coal-production-europe-and-america)和[耶鲁大学 Cowles Foundation 收录的国际煤炭生产资料](https://cowles.yale.edu/sites/default/files/2022-08/specpupb-schurr-marschak.pdf#page=89)。各国在 `Data/Nations.psv` 中的数值表示可供燃料合成与贸易使用的游戏单位。没有按实际吨数线性换算。焦炭、居民用煤与常规工厂消耗已在初始可用量中简化处理。

`Data/Sites.psv` 按地图上可操作的矿区、工业中心或集散地分配资源。地名标记代表一个供应区。个别地区使用邻近的铁路枢纽汇总产出。`Data/Corridors.psv` 给出对指定节点有依赖的份额。分区权重、通道份额、仓储容量和转化率都是游戏参数。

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

运行 `python3 Tools/boundaries.py` 可以从 Territory 重新构建 `Assets/Map/Boundaries.bin`。每个像素记录最近的另外两个地块的 16 位编号，距离以四分之一图格为单位保存在 Insets.bin。各图层在同一张立体地表上渲染，着色器根据当前控制方选择国界、海岸或省界线宽。地表与边界数据均由本仓库的制图工具生成。

### 三维地形

[NOAA ETOPO1 Ice Surface](https://www.ngdc.noaa.gov/mgg/global/relief/ETOPO1/tiled/) 采用格网点配准的 1 弧分双字节公开高程数据。[NOAA 对公有领域数据的说明](https://www.ngdc.noaa.gov/mgg/global/dem_faq.html)适用于本数据集。原始资料请参见 Amante & Eakins (2009), ETOPO1 1 Arc-Minute Global Relief Model, [doi:10.7289/V5C8276M](https://doi.org/10.7289/V5C8276M)。

运行 `python3 Tools/elevation.py` 可单独重建 Assets/Map/Height.bin。对每个顶点周围 5 × 5 个高程样本取平均并用 25 米为单位量化。地形纵向夸张便于用户在战略尺度分辨山脉。亚海平面地表按海平面处理，沿海的极小地块受战略地图分辨率限制。

## 音乐和音效

配乐《站台夜班》（Night Platform）和来电、按钮、时钟音效使用 Tools/score.py 中的原创旋律和合成器生成，不依赖任何采样库。安装 NumPy、SciPy 和含 libvorbis 的 FFmpeg 后执行 `python3 Tools/score.py` 可重建 Assets/Audio 目录内的声音。

## 桌面发行包

随附 [Godot 4.8 stable](https://godotengine.org/download/archive/4.8-stable/) 引擎的 [MIT 许可](Licenses/Godot.txt)和[第三方声明](Licenses/GodotThirdParty.txt)，以及 .NET 10 运行时的[许可](Licenses/Dotnet.txt)和[第三方声明](Licenses/DotnetThirdParty.txt)。生成发行包时复制这些文本及全部字体许可。Godot 提供了[引擎许可说明](https://godotengine.org/license/)。

## 海区与航路

`Data/Waters.psv` 包含 54 个游戏海区的中心、98 条连接和海峡通行权节点。重新生成 `Assets/Map/Territory.bin` 后可用 `python3 Tools/waters.py` 构建 `Data/Shipping.json` 和 `Assets/Map/Oceans.bin`。前者按水域网格搜索通航路径，再简化折线。极窄的海峡和运河使用人工控制点。后者保存最近海区编号及边界距离，供地形着色器绘制。再执行 `python3 Tools/harbours.py`，为 480 个远洋港口寻找可达的出海口，将出入港航迹写入 `Data/Harbours.json`，同区沿岸线路写入 `Data/Coasting.json`，相邻海区的直达航线与海区交界点写入 `Data/CoastalLinks.json`。这些航路用于游戏模拟。

### Assets/Art/Civic.png

Use case: historical-scene
Asset type: A 1536 x 1024 landscape rectangular sprite sheet of twelve original black-and-white newspaper photogravures for a 1936–1946 historical strategy game. This will be cut into equal cells by the game.
Layout is exact, not a freeform collage: THREE EQUAL COLUMNS and FOUR EQUAL ROWS, FULL BLEED, 12 edge-to-edge photos. Each cell is an independent wide 2:1 photograph 512x256. Dividing lines at one third and two thirds of width, and one quarter, one half and three quarters of height. No visible gutters, margins or printed lines, zero frames. Each photograph fills its area, no overlapping of subjects across the cell edges.
Subjects, exactly in reading order:
Row 1 left to right: An adult newspaper printer arranging lead type in a busy printing room, side angle; a group of adult women casually talking in line at a 1940s bakery, paper bag and coins, European city street; a farmer with a horse-drawn plough in a vast field at evening.
Row 2 left to right: Adult nurses in white uniforms working in a tidy civilian hospital, a fully clothed convalescent adult man in the foreground; a 1930s factory worker in goggles turning metal at a lathe with sunlight across his face; interior of a timbered trade union assembly hall during an animated discussion among adult workers.
Row 3 left to right: A woman radio announcer in headphones at a large vintage art-deco microphone; a street market in a 1930s Asian city, vendors with produce baskets and a covered rickshaw; a tram passing a line of commuters on a cobbled European boulevard.
Row 4 left to right: An adult young man in military clothing sitting at a desk writing a letter to family by lamplight; a fully clothed adult crowd at a 1930s stadium cheering on two male runners in modest athletic attire; a 1930s cinema interior with a visible projector beam over the seated adult audience.
Style: varied photojournalistic framing, period analog silver gelatin, subtly imperfect film grain, natural lighting, crisp legible silhouettes and clean faces, evocative contrasts and deep blacks, entirely grayscale. Realistic scenes from ordinary lives. No obvious famous individuals. Only adults. No colors, borders, labels, signs, numbers, logos, lettering, readable writing, modern equipment, modern vehicles, or watermark.

### Assets/Art/Routes.png

Use case: historical-scene
Asset type: A 1536 x 1024 landscape rectangular sprite sheet of twelve original black-and-white newspaper pictures for a 1936–1946 historical strategy game. This will be divided by the game into 12 separate wide photographs of equipment and landscapes of the era.
Layout is exact: THREE EQUAL COLUMNS and FOUR EQUAL ROWS, FULL BLEED, 12 edge-to-edge photos. Each cell is an independent wide 2:1 photograph 512x256. Dividing lines at one third and two thirds of width, and one quarter, one half and three quarters of height. No visible gutters, margins or printed lines, zero frames. Each photograph fills its area, no overlapping of subjects across the cell edges.
Subjects, exactly in reading order:
Row 1 (left to right): Muddy trucks and a line of adult soldiers carrying supplies along an autumn dirt road on the Eastern European plain; an armored column halted by snowdrifts and bare birches, seen from far away; dramatic view across a very broad river toward a winter industrial city, smoking chimneys and distant ruins.
Row 2: Perspective along a timber railway trestle being restored by a group of adult workers in 1940s East Asia; uniformed adult Chinese troops in cloth caps resting along a stone city wall with a traditional gate, 1937; an overloaded 1930s truck on a winding mountain road among steep rice terraces in south China.
Row 3: A supply convoy crossing North African desert sand dunes; cargo carried by adult men wearing simple cotton clothing at the docks of a colonial Southeast Asian shipping port with wooden cranes; wide tropical plantation with tall rubber trees growing in rows and worker tapping latex.
Row 4: Snowcapped Caucasus mountains with a cluster of oil derricks at their foot; period 1940s rail shunting yard and goods wagons seen elevated at dusk; an adult woman truck driver in overalls talking to a dispatcher at a convoy rest stop, fuel drums stacked nearby.
Style: varied photojournalistic framing, period analog silver gelatin film photographs, subtle film grain, natural lighting, clean legible faces, evocative contrasts, entirely grayscale. Original compositions. No injuries, no bodies, only adults. No obvious famous individuals. No colors, borders, labels, signs, numbers, flags, logos, lettering, readable writing, modern equipment, modern vehicles, or watermark.

### Assets/Art/Maritime.png

Use case: historical-scene
Asset type: Black-and-white illustrated newspaper sprite sheet of twelve different photographs for the naval, aviation and reconstruction pages of a historical strategy game. 1536 x 1024 landscape image, exactly THREE EQUAL COLUMNS and FOUR EQUAL ROWS, edge to edge rectangles, no margins, 12 unconnected images. One distinct 2:1 panorama per cell 512×256. Hard cuts at 1/3 and 2/3 of the width and at 1/4, 1/2 and 3/4 of the height of the sheet. No lines or gutters. All 12 subjects fill their own cells. Do not combine images.
Reading order:
Row 1: Authentic circa 1942 aircraft carrier flight deck with naval fighters lined up, seen from high on island superstructure; a merchantman and two escort destroyers on a rough North Atlantic sea, high seas breaking over the bows; a 1940s submarine moving on the surface in profile at sunset.
Row 2: Shipyard workers welding a large steel hull in slipway, sparks; adults in 1940s naval uniforms studying bearings and plotting on a large nautical chart; island harbor in the Pacific with palms, a pier and a small 1940s cargo ship.
Row 3: 1940s propeller bomber parked on a muddy airstrip and mechanics changing a radial engine; two adult young training pilots in leather helmets, standing on sunlit field by a biplane; searchlight beams crisscross a dark wartime city night sky, anti-aircraft silhouette.
Row 4: 1940s civilian adults sheltering in a crowded underground railway station; men and women sorting salvaged bricks together among the ruins of a town after the war; returning uniformed adult soldier embracing his adult wife on a station platform with white steam from locomotive.
A unified archival feel, realistic black and white silver gelatin film grain, broad tonal range, details accurate for the early 1940s. Documentary stories, unrecognized anonymous people. Only adults. No violence, no injuries, no flags, war insignia, writing, readable letters or numbers, logos, captions, framing, or watermarks.

### Assets/Art/Cadre.png

指挥栏专用的 24 幅虚构军官肖像，由内置图像生成工具制作，完整提示词如下。

Use case: game-assets
Asset type: One landscape 3:2 sprite atlas for an original historical strategy game. Exactly SIX COLUMNS by FOUR ROWS, a clean grid of 24 separate equal square portraits abutting seamlessly edge to edge. Each tile has its own nondescript brushed studio background. NO gutters, NO borders or frames, NO typography, stars or text. Each tile shows one individual upper-chest and head including all of the hair or hat inside the frame. All faces large, near the center of each tile, head at same scale, face never cut off. 
24 completely original, fictional adult senior officers, engineers and logistics planners, circa 1938, ages 34 to 66. This is not a depiction of any real person, no celebrities, no national leaders. Period uniform tunics with modest unmarked brass collar details and occasional ribbon bars. No faction emblems, no insignia of real regimes, no political symbols. Dignified, distinct, alert, thoughtful human faces with intense eyes. Vary frontal and left/right three quarter poses, build, facial hair, field caps, hair color, glasses and distinctive expressions. 
Row 1: Six central European army officers, charcoal gray and field-gray tunics, peaked cap, silver hair, receding hair, thin moustache, bald, brimmed cap respectively.
Row 2: Six British, French and American officers in tan khaki, olive uniforms, dark navy blue, air corps blue. A mix of bareheaded and gently shaded caps, moustaches, wire rim spectacles. One Black American officer in olive.
Row 3: Six eastern European officers in olive and khaki tunics with muted red collar trim, three with cloth caps. One female senior medical corps officer with pinned brown hair and a warm yet determined expression.
Row 4: Six East Asian military officers, three Chinese in blue gray tunics with simple cloth caps, two Japanese in ochre khaki tunics, one Chinese female field staff officer in gray.
Style: Exceptional painterly realism, a museum quality collection of hand-colored 1930s military portraits. Restrained oil painting brush marks, realistically lit faces catching a rich warm cream key light from upper left, crisp rim lighting and deep cool shadows, varied desaturated slate, moss, brown and burnt umber studio backgrounds. Clear iconic silhouettes legible at tiny sizes. The whole grid must fit the exact extent of the landscape canvas with 6 squares across and 4 down.

### Assets/Art/Brass.png

内置图像生成工具绘制的 24 枚透明指挥图标，分别用于内政、外交、部队、地图和物资。完整提示词如下。

Use case: game-assets
Asset type: a sprite sheet for a new original historical grand strategy PC game IronFront. Landscape 3:2 canvas, exactly SIX columns and FOUR rows, 24 perfectly aligned subjects. Every sprite occupies one equal square 256 by 256 cell of a 1536 by 1024 image. No cell frames, no grid lines, no labels, no text, no numbers. Transparent background. Separated icons, no touching. Consistent 12 percent empty outer padding INSIDE each square cell, all content contained within that square. The centers of the six columns are at x 128 384 640 896 1152 1408, and the centers of the four rows at y 128 384 640 896.
Art direction: highly readable miniature hand painted brass instrument and equipment icons, rich metallic highlights, pale satin brass and brushed steel, discreet accent colors of red enamel, slate blue, olive cloth and ivory, small brown leather touches. Plausible handmade objects from a 1930s field command cabinet. Front three-quarter view, bold recognizable silhouettes, bright rims on upper left, rich patina, bright at tiny sizes, dark beveled outlines. Each separate physical object is the whole icon. No enclosing plaques or pedestals. Consistent style, graphic shape language, distinctive colors per object. Absolutely original, no historical people or insignia or logos.
Row 1 from left to right: (1) a gold dome on a small parliament building with columns, (2) a 1930s optical microscope in brass inclined on a blue-gray base, (3) a brass globe on a stand with blue enamel oceans, (4) chunky brass claw hammer crossed with steel spanner, (5) factory with two smokestacks and a low red sawtooth roof, (6) green army helmet on a crossed pair of wooden rifles.
Row 2 from left to right: (1) brass anchor wrapped with a rope, (2) banked silver twin engine propeller aircraft from above, (3) ivory folded newspaper with two charcoal columns of lines but no lettering, (4) green and brass tank in three quarter view, (5) olive supply truck with a tan canvas canopy, (6) gray miniature battleship with two narrow plumes of smoke.
Row 3 left to right: (1) yellow brass sunburst service medal on a short red ribbon, (2) dark blue shield with gold edge and small raised star, (3) a fluttering red triangular command pennant on a diagonal brass pole, (4) two plain khaki uniformed busts wearing steel helmets, (5) warm amber metal fuel jerrycan with dark X indent, (6) stacked wooden cargo crates strapped in dark iron.
Row 4 left to right: (1) brass field binoculars with navy blue lenses, (2) a small round ivory-faced brass compass with a red needle, (3) blue gray shipping freighter with stacked crates, (4) a paper scroll tied with a red ribbon and a wax seal, (5) gilded gears interlocking with a silver cog, (6) a vintage desk radio with a round dial and short antenna.
No other objects, no cut off sprites.

### Assets/Art/StaffEast.png

供中国与日本战区使用的虚构军官肖像，使用内置图像生成工具绘制。完整提示词如下。

Use case: game-assets
Asset type: original portrait sprite atlas for IronFront, a historical strategy game about the 1930s and 1940s. Create one 1536 x 1024 landscape 3:2 image. Exactly SIX columns and FOUR rows of equal individual SQUARE painted portraits. All 24 cells fill the canvas edge to edge, with hard square cuts at x 256, 512, 768, 1024, 1280 and y 256, 512 and 768. No grid lines, no borders or gaps. Every tile is a full bleed dark painted background reaching the next tile. No captions, lettering, type, watermarks or logos. One individual per square. Each head is entirely INSIDE its cell from cap to upper chest. Center every face horizontally, shoulders cut at the bottom, minimize space above hats.
Subject: Twenty-four DISTINCT completely imaginary adult field commanders, staff officers, transportation commanders, doctors and engineers. No historical figures, no resemblance to any real or famous person. Original fictional designs. Each individual looks unique.
Row 1: 6 Chinese male senior army officers. Military tunics in 1936 Chinese army styles, high collar grayish blue, dark gray, slate blue, olive, slate and tan. From left: a clean shaven officer with round spectacles and a cloth cap; a thick-browed man about 42 with a side part and no cap; 60 year old very thin mustache and gray temples with peaked cap; younger strong-jawed stern man with very short hair, no cap; older officer with silver white hair and narrow eyeglasses; stocky bald man with fine mustache.
Row 2: 6 different Chinese men in navy blue, steel gray, pale brown khaki, blue gray, dark gray, olive-drab high collared Chinese regional military tunics. Diverse face shapes and ages between 33 and 60. Lightly weathered skin. Two cloth caps, one service hat, three bareheaded with distinct hairlines and strong facial features.
Row 3: Six different Japanese men wearing 1930s style ochre khaki and umber military tunics, low peaked service caps on two, one wears small spectacles, one in dark naval uniform. Japanese civilian staff style hairstyles on the bareheaded officers, dark or graying hair. Distinct faces.
Row 4: Six more Japanese male field officers in khaki, olive, tobacco brown uniforms with small red collar tabs. Three clean shaven, three mustaches. Two soft garrison caps and one peaked service cap. Different ages between 35 and 63.
Every portrait is a high-quality hand-painted oil portrait like a carefully colorized 1930s photograph. Painterly realism, natural skin tones and alert eyes, subtle but visible brush marks, sculptural high contrast warm window light from upper left, deep shadows on each right cheek. Dark textured charcoal, faded navy, umber backdrops. Alternate facing slightly left or slightly right. Accurate anatomy. No symbols, armbands, medals of real militaries or real flags. Functional aligned cutout atlas.

### Assets/Art/Foundry.png

Landscape 5:4 aspect ratio. Make one beautiful original production game SPRITE SHEET only. A perfectly regular 5 column x 4 row grid with exactly 20 distinct, evenly spaced individual high-contrast equipment miniatures, for a 1930s/40s military history strategy game's research screen. Each occupies one invisible square cell touching the next, the five centers along x at 10,30,50,70,90 percent, the four centers along y at 12.5,37.5,62.5,87.5 percent. Every cell has one centered object and a margin of empty background at least 14 percent around it. No text or separators anywhere. Entire sheet has a continuous, plain, very dark blue-gray background (#182328) that perfectly matches the dashboard. Unframed. Design as high contrast meticulously illustrated miniature engineering equipment: 3/4 perspective gouache rendered silhouettes, bright ivory edge light from upper left, sepia and brass mechanical detail with subtle, desaturated colors such as weathered green steel, rust-orange enamel paint, aged brass and steel gray. Crisp large strong shapes, restrained fine shading, readable at 64px. Like small original painted period engineering catalogue plates. No logos or characters, no symbols on weapons, no blueprint lines, no captions, no type, no labels, no smoke or scenery. Each item belongs to its own square, with nothing outside it.
ROW 1 in this precise order from left to right: (1) a large green metalworking lathe; (2) an angled industrial conveyor belt carrying metal crankcases; (3) silver calipers over two steel cogwheels; (4) a small compact factory with short chimneys under a roof of camouflage netting; (5) yellow overhead crane lifting a block.
ROW 2: (1) chemical refinery towers and brass pipes; (2) steaming bucket of orange molten iron tilting; (3) a 1940s olive portable radio with black headphones; (4) a large early rotating radar antenna; (5) electromechanical tabulating machine with spools, valves and cables.
ROW 3: (1) leather doctor's satchel with an ivory plus emblem; (2) an amber medication bottle and a small syringe; (3) close-up olive steel helmet on a bedroll; (4) military field cannon on wheels; (5) wooden pontoon bridge section.
ROW 4: (1) 1940s green tank with a long barrel; (2) green military cargo truck; (3) sturdy steam locomotive; (4) 1940s leather winter boots with fur trim; (5) a large steel spanner crossed over a metal piston and track link.
Check all FOUR rows, each with FIVE items. A compact square image grid, equal spacing.

### Assets/Art/Admiralty.png

Landscape 5:4 aspect ratio. Make one beautiful original production game SPRITE SHEET only. A perfectly regular 5 column x 4 row grid with exactly 20 distinct, evenly spaced individual high-contrast equipment miniatures, for a 1930s/40s military history strategy game's research screen. Each occupies one invisible square cell touching the next, the five centers along x at 10,30,50,70,90 percent, the four centers along y at 12.5,37.5,62.5,87.5 percent. Every cell has one centered object and a margin of empty background at least 14 percent around it. No text or separators anywhere. Entire sheet has a continuous, plain, very dark blue-gray background (#182328) that perfectly matches the dashboard. Unframed. Design as high contrast meticulously illustrated miniature engineering equipment: 3/4 perspective gouache rendered silhouettes, bright ivory edge light from upper left, sepia and brass mechanical detail with subtle, desaturated colors such as weathered green steel, rust-orange enamel paint, aged brass and steel gray. Crisp large strong shapes, restrained fine shading, readable at 64px. Like small original painted period engineering catalogue plates. No logos or characters, no symbols on weapons, no blueprint lines, no captions, no type, no labels, no smoke or scenery. Each item belongs to its own square, with nothing outside it.
ROW 1 in this precise order from left to right: (1) 1930s silver single engine fighter plane banking to the left, nose propeller clearly visible; (2) dark green twin engine fighter with two propellers; (3) low-wing small dive bomber with fixed landing gear; (4) silver heavy four-engine bomber; (5) 1940s steel gray early twin jet fighter.
ROW 2 from left to right: (1) green round sonar console with a glowing green scope and knobs; (2) a long dark-gray WW2 ocean submarine with conning tower; (3) an aircraft carrier with wood flight deck in high three-quarter view; (4) a small green landing craft with open ramp; (5) gray destroyer with two funnels, waves and foam minimal.
ROW 3 from left to right: (1) elegant black fountain pen on cream pages of an open leather notebook; (2) polished brass microscope in side view; (3) neoclassical administrative building with gold central cupola; (4) brass scales of justice; (5) stack of wooden ammunition crates.
ROW 4 from left to right: (1) 1930s dark peaked officer's cap, braided gold trim on a map; (2) concrete bunker with narrow viewing slit and sandbags; (3) a brass globe, green oceans; (4) 1930s dark red and brown brick city apartment block; (5) stack of large burlap sacks of grain with golden wheat sheaf.
Check all FOUR rows, each with FIVE items. Exactly twenty icons in total. All military vehicles unmarked, no national insignia. All objects fully visible, diagonally oriented to fit square cells including long ships. Matte dark navy slate background. Beautiful precision historical engraving illustration.

### Assets/Art/Acreage.png

Create a single high-quality seamless tileable square ground MATERIAL TEXTURE. Strict orthographic perfectly vertical plan view, looking directly 90 degrees down onto a lush but muted early-autumn patchwork of tiny irregular European farmlands, wild meadows, orchards, rolling grassy pasture and small copses of forest. This is a terrain texture to wrap onto a 3D miniature game landscape. No horizon, no perspective, no sky. Suggest about 7 km of rural countryside. A dense patchwork, about 25 to 35 very small fields across the width, over 500 individual fields, mostly quadrilateral with subtle curves. Crops of olive green, sage, wheat, dull golden ochre, chestnut brown, golden hay. Slender green hedgerows with irregular small trees and occasional faint dirt tracks divide the fields. Small disjoint dark olive woods with lush finely resolved foliage, feel deeply natural. There should be empty lower contrast areas too, exquisitely detailed natural mottling and variations, no focal point, no landmarks. Looks like highly detailed, naturalistic yet slightly painterly 1940s aerial color survey or oil-painted miniature terrain. NO visible towns, buildings, nothing industrial or modern, no rivers, lakes, ocean, mountains or clouds. Matte color, soft neutral diffuse light with no directional shadows baked in. Even brightness right to the edges. Full bleed seamless tile with equal detail and matching edges on all sides, no symbols, numbers, letters, borders, text, UI, black lines or white lines. High resolution crisp microdetail throughout.

### Assets/Art/Forgings.png

界面材质图集，分六块采样。画面中的衬底、按钮、边缘和提示层在 Godot 中合成。材质生成提示如下。

Original 2D GAME UI TEXTURE ATLAS for IronFront, a serious 1930s war-room strategy game. Landscape 3:2 image. This is a sheet of six EMPTY PHYSICAL MATERIAL TEXTURES for a professional game developer, orthographic front view, six equal 512px square material patches arranged precisely in THREE columns and TWO rows, rigid grid, with no separation, no margins, no padding, no labels or text anywhere. EACH of six squares filled edge to edge with flat material. No lettering, no symbols, no icons, no rivets, no screws, no motifs, no objects, no frames, no edges, no bevels or engraved borders, just texture across each patch. Actual widths 1/3, heights 1/2. Top left: muted dark field-green, worn enameled steel with tiny chips and rub marks like the skin of a historic field radio. Top middle: dark weathered gunmetal-gray steel with fine horizontal brushed grain and scattered short parallel scratches. Top right: muted antique champagne brass casting, realistic hairline scratches and tiny oxidation pits with warm lustrous light. Bottom left: deep shadowy charcoal-green, lightly pebbled old map case leather. Bottom middle: slightly faded olive drab canvas, fine close weave, scuffed, subtle natural variation. Bottom right: aged light cream buff paper card, tiny weathered grain and subtle darker flecks. Neutral broad even diffuse illumination, full texture fidelity at 1:1. NO cast shadows, no folds, no vignetting. Mature cinematic realism, authentic material depth, gentle low contrast suitable under small printed text, subtle but visible material variation. Not decorative. No background, no gaps.

### Assets/Art/Stations.png

报纸第二组民生现场插图。从上到下逐行使用，索引 48 到 59，依次为医疗列车、病房、车站调度、安置点、有轨电车、实验室、抢修线路、运输车队、焊接、参谋演练、防空炮阵地和冬季行军。全部为游戏美术。生成提示如下。

Create an original game asset sprite sheet of 12 different historical newspaper pictures on a landscape 1536 x 1024 canvas. It must be precisely THREE equal columns and FOUR equal rows with sharp seamless rectangular cuts, full bleed, no margins, no gutters. Each photo must be an independent 512 x 256 wide horizontal rectangle, all pictures equal size. Vertical boundaries at x=512 and 1024. Horizontal boundaries at y=256, 512, 768. Fill all twelve cells edge to edge.
The images are fictional 1936–1946 field and homefront news photographs. Classic vivid black-and-white silver gelatin photogravures with strong chiaroscuro, natural poses, tonal gradation, deep charcoal blacks, excellent readable specific human faces and hands, bright highlights, authentic 1930s machinery, entirely grayscale. These should tell a story with a very legible silhouette even at small size. No repeating subjects. Period civilians and soldiers are anonymous fully clothed adults, no public figures. Humane, restrained, no blood or graphic injuries.
Twelve distinct cells ordered left to right, top to bottom.
ROW ONE. Left: two medics load a covered stretcher onto a period steel hospital train, a uniformed adult patient lying under a blanket on the stretcher, steam. Middle: a convalescent adult soldier with walking cane and a nurse taking their first steps beside a sunny window in a 1940s recovery ward. Right: close view of two adult railway dispatchers with a Bakelite telephone and timetable, lever frame, in their signal box.
ROW TWO. Left: a group of adult civilian refugees with bundles at a wooden reception centre, adult woman handing a cup to another adult. Middle: side view of an adult woman tram conductor punching a passenger's ticket as a queue of adults behind her waits. Right: adult engineers inspect glass apparatus in a university testing laboratory.
ROW THREE. Left: a railway repair gang on damaged tracks, pickaxes and rails, elegant dramatic stripes of light. Middle: wide view of several canvas-covered vintage army trucks along a muddy road in rain, front lorry on the left. Right: a night factory lit by arc welding, heavy industrial shafts being machined by adult workers.
ROW FOUR. Left: two anonymous field officers lying on a grassy hill watching a distant training exercise through binoculars. Middle: four adult men in steel helmets operating a 1940s anti-aircraft gun with a round aimer against a cloudy sky. Right: two winter-uniformed adult infantry soldiers on a long snowy road making their way back from the front toward a village, powerful deep composition.
Absolutely no text, banners, graphic overlays, signs, flags, watermarks, badges, logos, numbers, letters or printed captions in any of the twelve images. No border.
