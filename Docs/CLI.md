# 铁锋命令行与程序接口

终端与 Godot 共用一个状态机。打开控制台也能运行本文的战局指令。使用 [命令索引](Commands.md) 查阅分类、示例和别名。下载发行包后，在解压目录里使用 `./ironfront-cli`，Windows PowerShell 下用 `.\ironfront-cli.exe`。下文的 `./ironfront` 是源码目录里的启动脚本。

## 立即参战

```sh
./ironfront -c 'opening list'
./ironfront --opening poland --tag GER -c 'opening status' -c plans
./ironfront --opening north --tag CHI --manual -c armies
./ironfront --opening east --observe --days 30 -c wars
```

四场[进行中的战役](CampaignOpenings.md)都能从任一方接手。`--opening` 从推演存档读入日期和种子，不能同时传 `--start`、`--load` 或 `--seed`。默认采用参谋部拟定的计划，`--manual` 只接手现有部署。`opening status` 提供计划号、执行部队、预备队和城市控制权。`plans` 可查询各条前线的驻守、在途与空位。JSON 中的 `ready` 按师统计可用兵力，`fighting` 按军统计实际交战的编组，`advancing` 按军统计正在参与无抵抗推进的编组。以下命令可以对照格上的行动与每份计划的汇总。

```sh
./ironfront --opening poland --tag GER --json -c 'operation 1,2 run' -c 'step 18h' -c plans -c battles
```

## 第一次行军

```sh
./ironfront --country GER --seed 1936 \
  -c 'armies' -c 'leaders' -c 'forecast 1 马格德堡' \
  -c 'preview move 1 马格德堡' -c 'move 1 马格德堡' \
  -c 'step 6' -c 'unit 1' -c 'check'
```

`forecast` 使用当前通行权、道路、编制、补给与速度估算。结果中的 `date` 精确到小时，`legs` 逐段给出 `hours` 和 `crossing`。前线变化和断线会改变实走结果。进攻敌占区时预测只到接敌，不猜测战斗耗时。`preview` 复制当前完整状态和随机流，试算后丢弃副本。存读档命令和嵌套试算会被拒绝。

## 在整点执行命令

```sh
./ironfront --country GER --seed 1936 --hours 9 \
  -c 'move 1 马格德堡' -c 'delay 1 dawn' -c 'unit 1' \
  -c 'until 1936-01-02 05:00' -c 'unit 1' -c 'check'
```

开局 09:00 下令，马格德堡的游戏当地时间比统一时钟快一小时。推进到次日 05:00 时，当地正好 06:00，部队出发。目标的日夜和距下次拂晓的小时数可用 `tile 马格德堡` 查看。

| 操作 | 效果 |
| --- | --- |
| `hour`、`hour 6`、`step 6h` | 默认一小时，后两例都是六小时 |
| `step 1` | 连续走 24 小时，保留起始钟点 |
| `until 1939-09-01T06:00` | 走到目标整点。省略时间时取当日 00:00 |
| `delay 1,2 6` | 为两支待发部队指定同一时刻，整组先校验后下令 |
| `delay 1 1936-01-02T08:00` | 按统一时钟指定出发时间，最多提前 8760 小时 |
| `delay 1 now` | 取消等待，下个整点按原令行动 |
| `next 3 72h` | 等待重要度至少为 3 的新要闻，最多 72 小时 |
| `rununtil battle 12h` | 每小时检查接敌和中断条件，最多推进半天 |

先下达陆上移动、进攻或支援，再在出发前使用 `delay`。拂晓按所列第一支部队的目标地点计算，其他部队共用该时刻。出发前会再检查通行权、敌对关系和目标控制方。`--start 1936-01-02T05:00` 可在启动时推进至指定整点。日期使用统一游戏时钟，地图当地时间按经度折算。日夜不随季节调整。

## 指挥多个军

先执行 `armies` 查军号，`leaders` 查将领号。各政权的军官从 1 编号，军号则在全世界唯一。下面这些命令可以在德国 1936 年开局连续输入。

```text
assign 1,2 1
line 1,2 柏林 马格德堡
stance 1,2 cautious
ability 1 march
leader 1
step 4
unit 2
group 1 hold
```

`line` 使用友方相连的陆地，若两个端点都在边界则优先沿边界部署。多支部队一起下令前，游戏会逐支预检路线，任一支失败就保持整组原有命令。战时使用 `fronts`、`operations`、`battles` 和 `supply 地块` 判断局势。

军官专长会影响行军、补给、战斗与恢复。使用 `traits` 和 `abilities` 查看具体数值。限时指令消耗指挥点、持续一段时间，之后有冷却。指令生效期间不能换编。晋升需满足战功要求并消耗 20 指挥点。

## 让程序直接玩

```sh
./ironfront --country CHI --seed 1936 --jsonl <<'JSONL'
{"id":1,"command":"brief"}
{"id":2,"command":"actions 内政"}
{"id":3,"command":"district 河北"}
{"id":4,"command":"research logistics"}
{"id":5,"command":"rununtil decision 90"}
{"id":6,"command":"agenda"}
JSONL
```

保持一个进程，向标准输入逐行发送请求。每条非空指令对应一行 JSON。也可发送纯文本。以井号开头的行是脚本注释。使用 `quit` 或关闭标准输入结束进程。

| 字段 | 含义 |
| --- | --- |
| `id` | 原样返回请求提供的编号或字符串 |
| `ok` | 命令是否成功 |
| `day` / `date` | 自 1936 年 1 月 1 日起的日数与日期 |
| `hour` / `timestamp` | 0 至 23 的整点和完整的 `YYYY-MM-DD HH:00` |
| `tag` | 当前操作的政权，空串表示观察 |
| `message` | 中文摘要或失败原因 |
| `data` | 命令对应的结构化结果，可能为空 |

可以先读 `catalog` 获取语法，再用 `complete tag CH` 查询补全项。`actions` 提供按当前局势筛过的候选行动，各条建议以当前状态独立生成。做出一项消耗资源的选择后，请重新读取候选列表。

`cabinet` 返回按局势排序的建议。`command` 非空时可通过 `preview` 检查或作为普通命令执行。请签约后等待首次交付，再评估是否追加订货。`roadmap research` 只管理科研。旧的 `focus` 系列命令已退役。

`rununtil` 的条件有 `decision`、`event`、`battle`、`war`、`peace`、`tech`、`end`。遇到需要玩家决定的议题、战败或主要战事结束时也会停下。读取 `data.stopped`，若有待决议题则通过 `agenda` 读取方案，用 `decide 编号 a` 或 `decide 编号 b` 提交。等待上限不带单位时按天计算，加 `h` 按小时计算。读取 `data.elapsedHours` 获取实际经过的小时数，旧字段 `elapsed` 只计完整的 24 小时。普通 `step` 连续推进，超时议题走默认选项。

`news 10` 读取要闻，`journal 10 GER` 查看军政日志。`rununtil event` 在玩家自己的重要新闻或全球特刊出现时停止，观察模式按所有重要度至少为 3 的报道判断。战区筛选、证据字段及收藏见[电讯与军政日志](Newsroom.md)。

```sh
python3 Tools/agent.py --tag CHI --seed 1936 --months 24 --save /tmp/china.save.json
./play --load /tmp/china.save.json
python3 Tools/agent.py --opening poland --tag GER --months 1 --save /tmp/poland.save.json
./play --load /tmp/poland.save.json
```

`Tools/agent.py` 通过 JSONL 读取开局简报，按实时编号启动进攻方计划。接手守方时，若阵地有空位且可分兵，会尝试沿线派出补充部队。脚本按月检查内阁、研究、生产和物资，中途遇到决策会先答复再继续。加 `--verbose` 查看每条指令。发行包内也附有这个示例，运行示例需要 Python 3，游戏和命令行程序本身无需 Python。

## 指挥与归队

以下命令从 1936 年德国新局开始。第二条用目标线接续前线部署，新计划编号为 2。

```sh
./ironfront --country GER -c 'borderplan 1,2,3 POL 2115' -c 'offensive 1,2,3 华沙 罗兹' -c 'operation 2 dawn' -c 'order 1 hold' -c 'plans' -c 'rejoin 1' -c 'plans'
```

### 逐军检查执行情况

在波兰战役里试一次定时进攻。先看 1 号计划中正在等待的军，再看实际有哪些部队开进或接敌。

```sh
./ironfront --opening poland --country GER --json \
  -c 'operation 1 dawn' -c 'orders @1 waiting' -c 'step 24h' \
  -c 'orders @1 moving' -c 'orders @1 fighting' -c 'orders @1'
```

`orders` 默认查本国全部部队。用 `orders 1,2,3` 选军，`orders @1` 查计划内现役军，`orders all waiting` 找等待中的部队。还可用 `posted` 筛选驻守或交给参谋部调度的部队。返回数组中保留军号、驻地、命令、计划号和手动接管前的计划号。

`task.phase` 和 `task.reason` 解释当前动作，`moving`、`fighting`、`waiting` 三者互斥。未接敌的开进计入移动，支援军留在原地。遇到守军后再查看，可见同一路行动转为交战。下一个实际行军或进攻地块在 `next`，本次调令的目的地在 `goal`，零表示尚未指定。有后续阶段时，当前阶段达成后会更换目标。

`hours` 是抵达下一站或当前等待结束的预计剩余小时，无法估计时为 -1。补给到货、交火和增援会使预计时间变化。`unit` 的文字简报也包含以上说明，原有 JSON 部队对象保持不变。

### 下令与收回

- `dispatch 1,2 support 2116` 只派能接令的部队，`retained` 说明哪些部队保留原令和原因。要让任何一支拒令时整个指令都不生效，使用 `order`。
- `reshape 2 2115 2158` 改变 2 号计划的出发战线。`retarget 2 1 罗兹` 改变第 1 段目标。`phase 2 华沙` 追加后续目标。后续阶段何时开始取决于地块控制权。
- `operation 2 run` 在条件具备的下一个整点接敌，`dawn` 约定目标线中央的当地黎明。下达计划不会自动宣战。
- `order 1 hold` 停止该军。手操期间 `plans` 的 `detached` 保留军号。`rejoin 1` 回到原计划，`rejoin 4,5 2` 将另外两个军编入计划 2。
- `waypoint` 可以在进攻中追加同一交战方的相邻敌格。当前战斗照常结算，部队攻克前一格后再整顿推进。
- `frontorders GER` 查看参谋部的实际调令。`fronts GER` 汇总战区，`operations GER` 说明主攻方向。观察模式下可同时查看不同国家。

## 数据与模式

`--load 文件` 和 `--save 文件` 操作具体文件。`save 名称`、`load 名称` 使用本地存档槽，`--saves 目录` 可在隔离目录运行自动测试。v0.0.6 继续使用 `saves/v2`。读取旧档时没有钟点的日期从 00:00 开始。要保留原档可用不同的输出文件名。两个进程不会实时同步，交接时先写档再读取。

控制权、核心主张与法理归属分别生效。`setowner` 和 `setcontroller` 操作一个地块，`set_state_owner` 和 `set_state_controller` 操作一个行政区。要替代另一政权的全部领土可明确指定 `annex TAG`。沙盒指令直接生效，建议在单独的存档中实验。`cheats` 列出当前开关。

派别支持率、各国工业和军事数值均为游戏估算。正常游玩可以用 `campaign` 开展政治活动，取得多数后用 `reform` 改组内阁。`set_ruling_party` 属于强制编辑。

## 前线铁路

- `depots GER` 列出占领区的主要铁路节点、改轨工期、连通状态和转运成本。观察者可以直接指定政权。
- `supply 华沙 GER` 显示当前补给率和按道路、轨距、天气、损坏等因素折算的距离。JSON 的 `depot` 仅在当地是可评估的外地枢纽时提供。
- 枢纽需有至少 4 点战略价值、3 级铁路，且损坏不超过 48%。同轨距接管至少需要 33 天。不同轨距需要 106 天，有轨道改造队可缩短到 59 天。设施损坏会延长工期。
- 转运要求己方连续控制首都至枢纽的陆路。通过敌后包围圈或单靠军事通行权无法启用这项加成。最后一段仍依赖当地铁路、天气和卡车。港口另算海运。
- 这是补给运力模型。铁路等级压缩了真实的线路、车辆和调度细节。转运成本按首都距离估算，后续路段逐地块寻路。
