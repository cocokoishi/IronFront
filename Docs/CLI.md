# 铁锋命令行与程序接口

终端与 Godot 共用一个状态机。打开控制台也能运行本文的战局指令。使用 [命令索引](Commands.md) 查阅分类、示例和别名。下载发行包后，在解压目录里使用 `./ironfront-cli`，Windows PowerShell 下用 `.\ironfront-cli.exe`。下文的 `./ironfront` 是源码目录里的启动脚本。

## 第一次行军

```sh
./ironfront --country GER --seed 1936 \
  -c 'armies' -c 'leaders' -c 'forecast 1 马格德堡' \
  -c 'preview move 1 马格德堡' -c 'move 1 马格德堡' \
  -c 'step 6' -c 'unit 1' -c 'check'
```

`forecast` 使用当前通行权、道路、编制、补给与速度估算。这个开局预计 1 月 7 日到达。前线变化和断线会改变实走结果。进攻敌占区时预测只到接敌，不猜测战斗耗时。`preview` 复制当前完整状态和随机流，试算后丢弃副本。存读档命令和嵌套试算会被拒绝。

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
| `tag` | 当前操作的政权，空串表示观察 |
| `message` | 中文摘要或失败原因 |
| `data` | 命令对应的结构化结果，可能为空 |

可以先读 `catalog` 获取语法，再用 `complete tag CH` 查询补全项。`actions` 提供按当前局势筛过的候选行动，各条建议以当前状态独立生成。做出一项消耗资源的选择后，请重新读取候选列表。

`cabinet` 返回按局势排序的建议。`command` 非空时可通过 `preview` 检查或作为普通命令执行。请签约后等待首次交付，再评估是否追加订货。`roadmap research` 只管理科研。旧的 `focus` 系列命令已退役。

`rununtil` 的条件有 `decision`、`event`、`battle`、`war`、`peace`、`tech`、`end`。遇到需要玩家决定的议题、战败或主要战事结束时也会停下。读取 `data.stopped`，若有待决议题则通过 `agenda` 读取方案，用 `decide 编号 a` 或 `decide 编号 b` 提交。普通 `step` 则按给定天数连续推进，超时议题走默认选项。

```sh
python3 Tools/agent.py --tag CHI --seed 1936 --months 24 --save /tmp/china.save.json
./play --load /tmp/china.save.json
```

## 数据与模式

`--load 文件` 和 `--save 文件` 操作具体文件。`save 名称`、`load 名称` 使用本地存档槽，`--saves 目录` 可在隔离目录运行自动测试。v0.0.4 默认使用 `saves/v2`，与 v0.0.1 分开。两个进程不会实时同步，交接时先写档再读取。

控制权、核心主张与法理归属分别生效。`setowner` 和 `setcontroller` 操作一个地块，`set_state_owner` 和 `set_state_controller` 操作一个行政区。要替代另一政权的全部领土可明确指定 `annex TAG`。沙盒指令直接生效，建议在单独的存档中实验。`cheats` 列出当前开关。

派别支持率、各国工业和军事数值均为游戏估算。正常游玩可以用 `campaign` 开展政治活动，取得多数后用 `reform` 改组内阁。`set_ruling_party` 属于强制编辑。

## 前线铁路

- `depots GER` 列出占领区的主要铁路节点、改轨工期、连通状态和转运成本。观察者可以直接指定政权。
- `supply 华沙 GER` 显示当前补给率和按道路、轨距、天气、损坏等因素折算的距离。JSON 的 `depot` 仅在当地是可评估的外地枢纽时提供。
- 枢纽需有至少 4 点战略价值、3 级铁路，且损坏不超过 48%。同轨距接管至少需要 33 天。不同轨距需要 106 天，有轨道改造队可缩短到 59 天。设施损坏会延长工期。
- 转运要求己方连续控制首都至枢纽的陆路。通过敌后包围圈或单靠军事通行权无法启用这项加成。最后一段仍依赖当地铁路、天气和卡车。港口另算海运。
- 这是补给运力模型。铁路等级压缩了真实的线路、车辆和调度细节。转运成本按首都距离估算，后续路段逐地块寻路。
