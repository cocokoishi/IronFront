# 选择政权与辨认军牌

在选国地图按 F，或点击「全部政权」。输入中文名、开局首都、英文地图名或三字代号均可过滤。方向键移动，Enter 确认，Esc 返回。先选定政权，再在开局地图点击「开始战役」。外交面板的放大镜使用相同名录，查看目标不会移交自己的指挥权。

## 图案与史料

`Game/Flags.cs` 使用几何图形绘制开局各方和西班牙内战一方的缩略旗。比例、纹章与小字经过简化。它们用于辨认本局部队，不作为各政权法定国旗、疆界或实际驻军的证据。

- 德国沿用游戏的黑白红识别色。中国各地方部队使用共同旗面，军牌角标上的「晋」「桂」「滇」「青」「宁」「粤」「川」是游戏添加的指挥部标记。冀东采用五色识别图案，参考[五色旗使用情况](https://zh.wikipedia.org/wiki/五色旗_(中華民國))。伪满洲国的上角横条参照[相关历史旗帜资料](https://www.crwflags.com/FOTW/Flags/cn_j_mk.html)。
- 新疆采用[1934 年起使用的旗帜图案](https://commons.wikimedia.org/wiki/File:Cn_xinjiang1934-1944.png)。[蒙古旧旗](https://crwflags.com/FOTW/FLAGS/mn.html)与[图瓦旧旗](https://crwflags.com/FOTW/FLAGS/ru-ty_h.html)的复杂标志缩绘成中央徽记。不丹使用自拟的交叉纹识别牌，现存[早期国旗资料](https://www.crwflags.com/fotw/Flags/bt_his.html)晚于本作开局。
- 美国的星区采用 [48 星的时代样式](https://www.si.edu/object/nmah_461693)。[加拿大](https://www.canada.ca/en/canadian-heritage/services/flag-canada-history.html)、[澳大利亚](https://www.pmc.gov.au/resources/australian-symbols-booklet/national-symbols/australian-national-flag)及[新西兰](https://nzhistory.govt.nz/politics/flags-of-new-zealand)分别用红底盾徽、联邦星与南十字星、红白南十字星区分。
- 中东与亚洲的缩略旗参考[埃及王国](https://www.crwflags.com/FotW/FLAGS/eg-kingd.html)、[阿富汗](https://www.iranicaonline.org/articles/flags-ii/)、[也门王国](https://www.crwflags.com/Fotw/flags/ye_kingd.html)及[马来亚旗帜发展史](https://www.malaysiadesignarchive.org/documents/The%20History%20of%20Malaysian%20Flag%20Design.pdf)。部分殖民地借用当时宗主国或代行行政单位的识别色。

全部旗面均由游戏在本地绘制。引擎在首次渲染后将旗面缓存为一张含多级缩略图的材质，按军牌实际尺寸加外框和角标。命令行与无图形界面的模拟无需加载这些图案。

![开局政权一览与旗面](Screenshots/directory.png)
