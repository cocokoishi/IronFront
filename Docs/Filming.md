# 实机录制与镜头

在游戏内按 G 从战略图进入透视近景，第二次按 G 回到远景。滚轮保持指针指向的地面位置，按住 Alt，用 Z 和 C 环视，Q 和 E 控制俯仰角。按住 Shift 拖动中键可以同时改变这两个角度。按 Alt + R 回到本国首都并恢复默认方向。

按 **F11** 或右键点地图右下方的眼睛按钮，收起军牌、地名和面板，地形、地面部队和海空行动仍可见。左键或中键拖动视野，Shift 加中键环视，滚轮缩放，空格暂停。按 F11、Esc 或右键回到选择的编组。拍摄波兰战役可以这样启动。

```sh
./play --opening poland --country GER --cmd 'operation 1,2 run;step 18h' \
  --focus 波兹南 --zoom 15.7 --tilt 37 --yaw -15 --field-view --dismiss
```

游戏可以把同一个渲染窗口逐帧写为无损 PNG。录制时请使用空目录。引擎完成实际渲染后才写入下一帧，因此没有独立显卡也可以录制。视频帧率与实时运行帧率可以不同。录制时自动保存关闭。

```sh
./play --country GER --zoom 11.8 --tilt 39 --yaw -21 --focus 柏林 \
  --cmd 'move 1 马格德堡' --run --rate 1.2 --record /tmp/ironfront-march \
  --frames 112 --fps 20 --sweep 58 --zoom-to 8.2 --tilt-to 46
ffmpeg -framerate 20 -i /tmp/ironfront-march/field-%05d.png -an \
  -c:v libx264 -crf 17 -pix_fmt yuv420p -movflags +faststart march.mp4
```

| 参数 | 含义 |
| --- | --- |
| `--tactical` | 从近景开始 |
| `--field-view`、`--atlas` | 前者保留活动模型并隐藏指挥界面，后者只看地图 |
| `--flat` | 强制使用正交镜头 |
| `--focus` | 起始地点或地块编号 |
| `--yaw`、`--tilt`、`--zoom` | 初始方位、俯仰角和倍率 |
| `--record`、`--frames`、`--fps` | 目录、总帧数和每秒帧数 |
| `--run --rate 1.2` | 录制时每秒模拟 1.2 天，省略 `--run` 时维持暂停 |
| `--sweep`、`--tilt-to`、`--zoom-to` | 录制期间的相对旋转角、结束俯仰角和结束倍率 |

动画独立于战局随机数。行军在相邻地块间按出发、抵达日期插值。炮塔转向、步兵骨骼、视野内战机和港外舰影是部队或任务的示意，代表的是军级编队或海空兵力。画面里模型的个数不等于模拟中的装备数量。暂停时日期和行军进度冻结，风、炊烟和待机动作仍会播放。

### 大西洋运兵

下面的控制台参数在新战局中接管美国，创建可通行的盟约，再发出三道跨海调令。它仅用于再现演示画面。

```sh
./play --country USA --cmd 'ai off;allowdiplo on;ally ENG;tp 48 纽约;tp 49 波士顿;tp 50 诺福克;move 48 利物浦;move 49 普利茅斯;move 50 朴次茅斯;step 9' --dismiss --voyages 48 --aboard --run --rate .15 --record /tmp/convoy --fps 20 --frames 100 --no-save
```

`--voyages` 可以跟军号，省略军号则打开第一个航次。`--aboard` 启用近景跟踪。去掉该参数可以录制完整运输路线。
