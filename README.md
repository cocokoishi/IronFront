# IronFront · 铁锋

**用 Godot 4 和 C# 开发的开源二战大策略游戏。可以在三维地图上指挥，也可以从终端接管整场战役。**

![波兰战役开局后 18 小时，德军的两条进攻线与预备队](Docs/Screenshots/field-command.png)

从 1936 年元旦接掌一个政权，或让各国内阁自行决策。在前线调动军队，在后方争取油料、训练人员、修复铁路。一条运河被切断，可能先改变进口账单，再影响一次蓄谋几个月的进攻。时钟按小时推进，可以随时暂停。

当前为可玩的开源早期版本。地图、界面、规则、音乐和代码均在本仓库中。中文单人游戏，无需游戏服务器或在线模型。

[下载 v0.0.8](https://github.com/cocokoishi/IronFront/releases/tag/v0.0.8) · [更新说明与存档提示](Docs/Releases/v0.0.8.md) · [立即参战](Docs/CampaignOpenings.md) · [第一次指挥部队](Docs/FieldCommand.md) · [命令索引](Docs/Commands.md)

v0.0.8 调整了密集战线上的军牌位置、机动部队出发时的接防和战区燃油核算。按 **~** 输入 `orders all waiting` 可查看本国各军停留原因。详见[作战指挥](Docs/ArmyOrders.md)、[逐军检查](Docs/CLI.md#逐军检查执行情况)和[东线 240 天对照](Docs/Experiments/README.md)。

![南京、浦口与长江入海口的实机画面](Docs/Screenshots/nanjing-v005.png)

**86 个初始政权，21,952 个独立地块，1,577 个命名据点。** 在地块详情打开区域总览，或在终端执行 `district 河北`、`neighbors 卢沟桥`、`tiles 江苏`。详见[制图范围与校验](Docs/Map.md)。

内阁按照燃料、产线、伤员和战况提出建议。按 Q 查看政府事务，A、B 选择方案，Esc 暂缓。历史局势从资源、外交和战争推演中形成。没有国策树，也不保证某场战争必定按时开始或结束。

![根据实时库存提出合练计划](Docs/Screenshots/council.png)

## 立即参战

点主菜单的「立即参战」，从平津、波兰、低地、东线四场战争里选一边接手。开局默认暂停，军令不会自动恢复时间。选波兰战役的德国，点右侧「发起攻势」，按空格。选防守方时，检查「作战计划」里的空位，有可用兵力就能分队接防。

![四场战争可选择攻守任一方](Docs/Screenshots/openings-v007.png)

四份战局来自同一个 1936 年观察存档，日期和兵力取决于这次推演。接手后可以调动全国部队、管理生产、处理外交，或切换到其他国家。详见[开局指南](Docs/CampaignOpenings.md)和[陆军手册](Docs/ArmyOrders.md)。

## 从前线到出击

1. 框选军牌，按 **Z**。左键点邻国可展开整段相连的前线，按住右键拖动可以只守一段。
2. 按 **X** 从己方拖向目标，或沿对方境内拖出一条目标线。**Shift + X** 集中突破。看清目标和集结情况后按 **Enter** 执行，**Shift + Enter** 等到目标当地黎明出击。
3. 想亲自指挥一翼，选中它，右键进攻。**Shift + 右键** 追加途经点或纵深目标，**Ctrl + 右键** 让相邻部队支援。**H** 停止，**Ctrl + Enter** 回到原计划。

点「追加目标」安排下一段攻势。拖动地图上的数字可单独改令。用 Z 重画整份全线进攻计划的出发战线时，已经交火的部队会先打完当前一仗。地图上双箭头表示尚未接敌，圆标中心的数字表示当前火力占比，外圈是攻方推进行程。

按 **F6** 查看[参谋部战线](Docs/OperationsAI.md)。夜间拟定的协同攻势可以先集结，天亮前再核对攻方兵力和战场情况。观察模式下能同时查看双方战线。命令行用 `frontorders GER` 查阅每个方向的主攻、支援和发令时刻。

![观察模式下的东线，双方按当前控制区组织进攻和防御](Docs/Screenshots/fronts-v006.png)

## 拂晓行动

选中军牌，右键下达行军或进攻指令。在部队出发前点「拂晓」，命令会等到目标所在地的下一次 06:00 执行。沿河选路时留意提示里的河名。南京到浦口要渡长江，去句容则在同岸。战斗中，K 打开前线指挥，Shift + 句点可以逐小时查看结果。

![柏林的装甲军定于次日当地拂晓出发](Docs/Screenshots/dawn-v005.png)

- 世界地图有 10,551 块陆地包含河段，17,473 条相邻路线需要渡河。河道影响行军、进攻、转运和参谋部选路。查看[河网与工兵](Docs/Rivers.md)。
- 前线电讯只刊登影响战局的重要消息，日常事项进入军政日志。N 阅读最新一期，F9 浏览档案，Ctrl + F 搜索。查看[要闻判据与来源](Docs/Newsroom.md)。
- 五速下，后台线程推进世界，界面在整点接收结果。控制台输入 `fps` 同时观察帧率与实际推进速度。查看[性能与排查](Docs/Performance.md)。

## 战争与外交

在 **E → 谈判** 查看外交条件、提交照会或追踪历史答复。按 **~** 输入 `talks`、`talks history` 或 `agenda`，在输入框按 **F1** 查命令。观察员和 AI 终端读写同一份战局。

[华北、淞沪与战时内迁](Docs/ChinaCampaign.md) · [滇越铁路、驻军与石油制裁](Docs/Indochina.md) · [中欧边界与多方交涉](Docs/CentralEurope.md) · [西线、法国停战与海外抵抗](Docs/France.md) · [巴尔干的借道、协定、政变与驻防](Docs/Balkans.md) · [敌后联络与复国](Docs/Resistance.md) · [波兰东部交涉和逐格换防](Docs/EasternPoland.md) · [东线开战条件](Docs/EasternFront.md) · [波罗的海与芬兰](Docs/Baltic.md) · [北方矿运与丹麦海峡](Docs/NorthSea.md) · [埃及与苏伊士航路](Docs/Nile.md) · [全部 CLI 命令](Docs/Commands.md)

本版包含 81 项外交及内阁议题。想观察巴尔干局势，可以从 1936 年开始，按反引号打开控制台，依次输入 `observe`、`talks YUG`、`talks history YUG`。局势会随时间变化，观察模式下各方自行决策。需要接管仍在运作的国家时输入 `tag` 加三字代码。

![巴尔干战局与敌后联络](Docs/Screenshots/balkans-resistance.png)

**U → 守备 → 敌后联络** 可以查阅当地活动、安排空运或在收复首都后恢复政府。**E → 援助** 可以比较不同线路，**R → 合同** 可以追踪货单。

## 上手指南

点「战术演练」进入协同进攻、守城增援、标绘突破或敦刻尔克撤离的独立教学局。选军后左键点相邻敌格可先看攻防因素，右键进攻，Ctrl 加右键支援。按 K 查看交战部队、调集增援和检查战报。用 Z 标绘前线，X 画进攻目标，Shift + X 指定突破方向，Enter 执行或暂停计划。

按 Y 调配军工产线和船坞。点分段刻度，预览日生产量、30 天入库量和原料短缺日期。锁定一条线可以保留它的产能份额。

![生产、前线缺额与船坞调配](Docs/Screenshots/production.png)

退路受威胁时按 Alt + O，检查可通行的撤退路线、被围部队储备和可以打通的缺口。顶部「补给」里的车队可以分担超载车站的运量。

按 Alt + U 打开战区态势，直接在战区图上查看正在交火的地块。K 窗口的「逐日战况」可以对比推进、组织度与每天的损失。点顶部「补给」追踪运输拥堵并安排沿线施工。

[选国与军牌](Docs/Standards.md) · [从选军到战报](Docs/FieldCommand.md) · [内阁与战伤后送](Docs/HomeFront.md) · [完整命令表](Docs/Commands.md)

![在海面跟踪登陆船队](Docs/Screenshots/convoy.png)

## [下载 IronFront v0.0.8](https://github.com/cocokoishi/IronFront/releases/tag/v0.0.8)

| 平台 | 发行包 | 解压后运行 |
| --- | --- | --- |
| Windows x64 | [下载 ZIP](https://github.com/cocokoishi/IronFront/releases/download/v0.0.8/IronFront-win-x64.zip) | `IronFront.exe` |
| Linux x64 | [下载 ZIP](https://github.com/cocokoishi/IronFront/releases/download/v0.0.8/IronFront-linux-x64.zip) | `./IronFront` |
| Linux ARM64 | [下载 ZIP](https://github.com/cocokoishi/IronFront/releases/download/v0.0.8/IronFront-linux-arm64.zip) | `./IronFront` |

[更新说明与存档提示](Docs/Releases/v0.0.8.md)

请先完整解压。三个发行包都带有独立的 `ironfront-cli` 和运行时。Windows 下命令行程序的文件名为 `ironfront-cli.exe`。本版本为早期公开测试版，Windows 程序未经代码签名。解压目录中的 `开始游戏.txt` 和 `Docs/` 提供离线操作说明。

## 从源码运行

源码构建使用 [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) 和 [Godot 4.8 stable 的 .NET 版](https://godotengine.org/download/archive/4.8-stable/)。只玩命令行时仅需 SDK。首次构建会还原 NuGet 包，首次进入 3D 客户端会导入美术和声音。

```sh
git clone https://github.com/cocokoishi/IronFront.git
cd IronFront
./play
```

在 Linux 上，启动器依次检查 `GODOT` 环境变量、目录内的 `godot`、系统命令 `godot4` 和 `godot`。也可以在 Godot .NET 项目管理器中导入 `project.godot`，构建 C# 项目后按 F5。Windows 上可在 PowerShell 中用 `dotnet build IronFront.csproj` 构建。

```sh
./play --opening poland --country GER
./play --opening east --country SOV --manual
./play --country CHI
./play --atlas --focus 柏林 --zoom 1.9
./play --country GER --labels zh
./play --observe --seed 1936 --at 1941-06-01
LIBGL_ALWAYS_SOFTWARE=1 ./play --quality 0
```

没有独立显卡时可在有桌面的 Linux 机器上使用 Mesa llvmpipe。远景使用正交镜头，靠近时转为透视投影。高程网格与立体模型由 Godot 3D 渲染，软件渲染时会复用静止地形。没有显示服务器时可直接启动 CLI。

按 G 拉近部队，使用 Alt + Z / C 环视。车辆、步兵、战机和舰船用程序化网格组成。试用 `./play --country GER --focus 柏林 --tactical`，或按照[实机录制说明](Docs/Filming.md)导出一段行军镜头。

## 世界政区图

![欧洲政区图](Docs/Screenshots/europe-v004.png)

打开默认政区图，按 Ctrl + F9 可以隐藏界面、部队和命令箭头。按 Esc、再次按 Ctrl + F9 或选中一个省区都可以恢复。国名沿地势和疆域排列，用 Alt + L 切换中文和英文。星标标出首都，锚标出港口，圆点标出大城市。占领区的斜纹保留原属国的颜色。地图上的国名与边界依据实际控制范围更新。

## 第一次开局

1. 在「新建战局」选国，保持暂停。点击国旗，打开「局势」，按眼前的科研空位、建设能力和物资缺口作决定。也可以直接按空格开始推演。
2. 在「生产」检查军工配比与原料库存。进口合同同时显示路线和到货量。石油、钢铁、橡胶和煤炭会受地区控制权和运输线影响。燃料厂按收到的煤炭生产合成油和橡胶。
3. 点击部队标记，右键下达移动或攻击命令。可以先画定集结方向，再执行进攻计划，也可以在「陆军 → 指令」委托参谋部。占领区需要守备兵力。
4. 按空格启停时钟，用加减号调速。Shift + 句点推进一小时，句点推进一天。战报和内阁议题可从「电讯」及提示栏打开。

默认使用经典键位。可在「设置 → 经典键位」切回旧版，或以 `--keys legacy` 启动。经典布局参考了[常见战役计划操作](https://hoi4.parawikis.com/wiki/%E7%83%AD%E9%94%AE)，保留了本作的摄像机、后勤和战斗检查入口。

| 操作 | 按键或鼠标 |
| --- | --- |
| 选择、加选、同格单选 | 左键军牌或拖框，Shift 加选，Ctrl 点击轮换，S 半选 |
| 编组与调回 | Ctrl + 数字记组，数字调回，再按一次居中 |
| 移动、追加路径点 | 右键友方地块，Shift + 右键 |
| 战前评估、进攻、支援 | 左键相邻敌格，右键进攻，Ctrl + 右键支援 |
| 前线、进攻线、集中突破 | Z、X、Shift + X |
| 选一半、抽调一师 | 多选或单选时按 S |
| 组建军团、编入现有军团 | Shift + J、右键将领头像 |
| 调整目标、撤回最后一个后续目标 | 拖动目标编号、Backspace |
| 防御线、守备区 | C、V |
| 目标黎明进攻、返回原计划 | Shift + Enter、Ctrl + Enter |
| 选中计划、把所选部队编入计划 | 左键点战线、Ctrl + 左键点战线 |
| 执行或暂停计划、停止部队、删除计划 | Enter、H、Delete |
| 内阁、科研、外交、贸易 | Q、W、E、R |
| 建设、生产、招募、后勤 | T、Y、U、I |
| 陆军、舰队、空军、将领 | O、P、L、J |
| 战斗详情、战区态势、退路、补给线 | K、Alt + U、Alt + O、Ctrl + I |
| 平移与缩放 | 中键拖动、Alt 加左键拖动或方向键，滚轮缩放 |
| 近景、环视、俯仰、复位 | G、Alt + Z / C、Alt + Q / E、Alt + R。也能 Shift 加中键拖动 |
| 回到首都、地名搜索 | Home、F |
| 政区、海区、空域、补给图 | F1、F2、F3、F4 |
| 地形、战线、工业、资源、阵营图 | F5、F6、F7、F8、F10。Tab 轮换 |
| 只看立体部队与战场、回到指挥 | F11 切换，Esc 或右键返回 |
| 军牌、国名语言、纯地图、小地图 | M、Alt + L、Ctrl + F9、Alt + M |
| 暂停、走一小时、走一天、调速 | 空格、Shift + 句点、句点、加减号。未记组的 1 至 5 可调速 |
| 电讯、最新一期、搜索、翻页 | F9、N、Ctrl + F、左右方向键 |
| 帮助、返回或系统菜单 | F12、Esc |
| 快存、快读、控制台 | Ctrl + F5、Ctrl + L、反引号或 / |

![伏尔加河与高加索的油料转运线路](Docs/Screenshots/soviet.png)

在「海区」图层选择水域，可以查看舰队、海峡和近期交战。海峡的控制方一旦参战，航线可能绕道或中断。例如在 CLI 中输入 `seas NS` 查询北海，`navy escort NS` 把舰队调往北海护航。

![北海舰队与航线](Docs/Screenshots/naval.png)

## CLI 和 AI 接口

[全部命令与别名](Docs/Commands.md) · [终端接口、试算与联合作战](Docs/CLI.md)

![作战控制台，分类检索与实时补全](Docs/Screenshots/command-console.png)

命令行与游戏内控制台使用同一个 C# 指令处理器和存档格式。可以按小时或天推进，也可以在重要新闻或内阁议题出现时停下。GUI 与 CLI 支持相互读档。

```sh
./ironfront --country CHI
./ironfront --country GER --hours 9 -c 'move 1 马格德堡' -c 'delay 1 dawn' -c 'step 20h' -c 'unit 1'
./ironfront --observe -c 'until 1942-03-01 06:00' -c 'wars' -c 'operations GER' -c 'news 8'
./ironfront -c 'tag GER' -c 'suppliers oil' -c 'trade ROM oil 2' -c 'step 10' -c 'deals'
./ironfront --json
```

用 `help` 查询命令，`observe` 交回控制权，`tag CHI` 接管中国，`annex TAG` 是会改变版图的沙盒命令。JSONL 模式从标准输入接收纯文本或请求对象，每条非空指令输出一个 JSON 对象。将 `./ironfront` 替换为 `dotnet run -c Release --project Cli --` 也可以运行。

```jsonl
{"id":1,"command":"tag CHI"}
{"id":2,"command":"status"}
{"id":3,"command":"tech"}
{"id":4,"command":"step 7"}
```

[示例代理](Tools/agent.py)通过标准输入输出读取战役简报、下达军令和处理内阁议题。运行 `python3 Tools/agent.py --opening poland --tag GER --months 1 --save campaign.save`，再用 `./play --load campaign.save` 接管。`IRONFRONT_SAVE_DIR` 可为 GUI 与 CLI 指定同一个存档目录。

## 推演范围

- v0.0.8 有 86 个初始政权，21,952 个独立陆地地块。后期开局从 1936 年按种子推演生成，版图可能偏离史实。
- 陆上命令、行军、交火、撤退和限期答复能够在整点发生。经济、贸易、科研和补员等保留日结，空海任务和参谋评估各有工作周期。可用 `why GER`、`objectives SOV GER` 和 `corridors SOV` 追踪决策和物资。
- `news 12` 阅读要闻，`journal 12` 查看军政日志。新闻系统提供 60 幅插图，涵盖外交、占领、救援、工业和作战等主题。新闻在发行时写入战局快照，后续领土变化不会改写旧报纸。用 `archive 1941 GER @莫斯科` 查找德国在莫斯科的当年报道，多词同时匹配。`clip 1` 收藏第 1 期，`clips` 查看，`unclip 1` 移除。收藏的电讯随存档保留，不受普通旧报清理影响。
- 地图经过简化，政权的目标偏好、资源权重、兵力规模和决策阈值是场景假设。本项目不保证每局沿历史顺序发展，也不把模型输出当成历史事实。

[战局实验与原始数据](Docs/Experiments/README.md) · [素材、字体、地理数据与制作流程](Docs/Assets.md)

![前线电讯与战局档案](Docs/Screenshots/article.png)

## 测试

```sh
dotnet run -c Release --project Tests
dotnet run -c Release --project Tests -- commands
dotnet run -c Release --project Tests -- openings
dotnet run -c Release --project Tests -- trial poland 30
dotnet run -c Release --project Tests -- replay
dotnet run -c Release --project Tests -- campaign 1936 42 777
./play --smoke --no-save
```

最后一项需要图形会话。它会模拟选国、生产、军队移动、镜头控制、存读档和返回主菜单等操作。可在 Linux 上配合 Xvfb 运行。

## 许可

代码与项目采用 [GNU GPL 第 3 版](LICENSE)。随附的字体和第三方资料保留各自许可，详见[素材清单](Docs/Assets.md)。


## 制作桌面发行包

安装与编辑器匹配的 Godot 4.8 .NET 导出模板后，可以用 Python 3.10 或更高版本运行下列命令。每个平台都会在 `dist/` 生成含游戏、独立 CLI、使用说明和许可文件的 ZIP，以及对应的 SHA-256 校验文件。

```sh
python3 Tools/package.py linux-arm64 linux-x64 win-x64
```

可以只指定一个目标平台。导出模板的安装位置和导出选项见 [Godot 导出指南](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html)。
