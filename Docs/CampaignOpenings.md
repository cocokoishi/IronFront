# 立即参战

主菜单点「立即参战」，选一条战线，再点交战双方中的一面国旗。开局暂停，可以先看要地、检查部队或重画计划。

| 战局 | 可选双方 | 战区要地 | 一开始可以做什么 |
| --- | --- | --- | --- |
| 平津战局 `north` | 日本 JAP、中国 CHI | 北平、天津、保定 | 从北平查看退路，调一支预备队去守铁路交会处。留意冀东和满洲的参战关系 |
| 波兰战役 `poland` | 德国 GER、波兰 POL | 波兹南、罗兹、华沙 | 攻方用步兵控制正面，机动部队打通纵深道路。守方可以从突出部向罗兹逐次收缩 |
| 低地攻防 `lowlands` | 德国 GER、比利时 BEL | 列日、布鲁塞尔、安特卫普 | 检查渡河惩罚与侧翼道路。增援途中要给接收地留下守军 |
| 东线开战 `east` | 德国 GER、苏联 SOV | 明斯克、斯摩棱斯克、莫斯科 | 沿铁路接应前锋，给没有第二条退路的部队留出警戒兵力 |

![四场开局与参战双方](Screenshots/openings-v007.png)

## 第一小时

1. 使用默认的「采用参谋部署」进入战役。参谋部根据已有驻地和可走的陆路安排附近部队。现役部队的兵力、装备和弹药不变。战斗中、撤退中和已出发的部队保留任务。
2. 点右侧要地可定位城市。进攻方点「发起攻势」统一启动拟好的计划，或选一支部队，按 Enter 单独执行所属计划。**空格才会恢复时间。** 守方的前线部署会自行生效。出现「补齐防线」时，点击可从这条战线分出部队沿路接防，仍可手操预备队。
3. 「预备队」选择开局时留在原计划以外的部队。右键友方地块派人接防，Ctrl 加右键相邻敌格提供支援。按 Shift 加句号推进一小时。
4. 需要按自己的方式布阵时，在开局选择界面把「采用参谋部署」切换成「自主部署」。右侧简报可以折叠，切回常规战区栏。详细操作见[陆军选兵与下令](ArmyOrders.md)。

![波兰战役开局 18 小时后的军令、要地和战斗记录](Screenshots/poland-v007.png)

## 命令行和控制台

```sh
./ironfront -c "opening list"
./ironfront --opening poland --tag GER -c "opening status" -c "plans"
./ironfront --opening north --tag CHI --manual -c "armies" -c "pockets CHI"
./ironfront --opening east --observe --days 14 -c "wars"
```

游戏内通过 `opening poland GER` 切换战局，当前进度将被替换。先用 `save` 保留要继续游玩的存档。用 `opening poland GER manual` 可接手未经参谋部调整的原始部署。原有命令 `campaign` 仍用于国内政治活动。

AI 客户端可加 `--json`，从 `opening status` 获取要地、实际控制的城市、开局计划号、仍在执行这些计划的部队和预备队。具体编号因战局而异。给多份计划同时下令时按逗号分隔，例如 `operation 1,2 run`。

## 存档如何生成

每份开局来自同一个 1936 年观察局，在对应冲突爆发后的第一个零点保存。日期记录的是推演结果。玩家可以控制全国的部队、生产、建设、外交和其他战区。城市列表只用于定位和查看当前控制权。占领、和平和政权存续继续由正常规则判定。

开发者可以从仓库根目录重新推演一套候选开局。

```sh
./dotnet run --project Tests -c Release -- rebuild-openings /tmp/ironfront-openings 1936
./dotnet run --project Tests -c Release -- openings
```

第一条命令生成 Brotli 压缩的完整游戏存档和索引。第二条验证编译进程序的 `Data/Openings`，包括双方接管、发令、读档及继续运行。更换引擎版本或种子可能改变开战时间，甚至使某场战争不再发生。重建工具不会为凑齐目录强制宣战。

v0.0.7 收录的开局来自 [d0a1fab](https://github.com/cocokoishi/IronFront/tree/d0a1fab) 对应的模拟规则。可以查阅[开局对照记录](Experiments/README.md)，比较接管后立即进攻、暂缓进攻和继续观察的结果。
