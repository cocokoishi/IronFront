# IronFront 指令索引

共有 295 条共享命令和 213 个别名。这里列出的示例用于说明参数，能否执行取决于当前政权、控制权、资源和战争状态。

在战局中按反引号或 / 打开控制台。左键条目填入命令，右键条目填入例子。Tab 循环补全，Shift + Tab 反向，方向键上、下调取历史，PageUp、PageDown 翻阅输出，Ctrl + L 清屏。

在终端试用 `./ironfront --country GER -c 'help tp' -c 'search 补给' -c 'catalog 指挥'`。脚本、存档与 AI 接口见 [CLI 手册](CLI.md)。

[入门](#入门) · [时间](#时间) · [地图](#地图) · [内政](#内政) · [贸易](#贸易) · [外交](#外交) · [军事](#军事) · [指挥](#指挥) · [海空](#海空) · [新闻](#新闻) · [沙盒](#沙盒) · [物资](#物资) · [研判](#研判) · [编辑](#编辑) · [政局](#政局)

## 入门

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `opening [list/status/战役代号] [国家] [manual]` | 列出或载入即时战役开局，manual 保留原有部署。status 查看目标与参谋部计划 | `opening poland GER` | `warstart` |
| `exercise [list/assault/defense/advance/channel/status] [种子]` | 列出演练、以独立演练替换当前战局或查看任务进展 | `exercise assault` | `drill`  `tutorial` |
| `help [命令或分类]` | 按命令名或别名查语法、作用、示例 | `help formation` | `?`  `commands` |
| `catalog [分类]` | 列出可用命令，JSON 包含每个参数格式和示例 | `catalog 军事` | `commandlist` |
| `search [关键词]` | 搜索用途、参数、命令名和别名 | `search 补给` | `findcmd` |
| `complete [部分命令]` | 获取当前战局可用的参数补全 | `complete tag CH` |  |
| `status [TAG]` | 查看本国、其他政权或观察局摘要 | `status CHI` | `info` |
| `nations [all]` | 列出当前活跃政权，all 包含已战败及潜在政权 | `nations all` | `countries` |
| `observe` | 切换至观察模式并交还原国决策权 | `observe` | `observer` |
| `tag TAG` | 接管一个仍在活动的政权 | `tag CHI` | `play` |
| `why [TAG]` | 查看政府当前目标、理由和外交压力 | `why JAP` | `explain` |
| `state` | 输出完整战局快照，适合程序处理 | `state` |  |
| `check` | 检查档案和战局状态一致性 | `check` | `validate` |

## 时间

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `step [天数或Nh]` | 按天推进，默认一天，step 6h 推进六小时 | `step 30` | `advance`  `tick`  `run`  `wait` |
| `hour [小时数]` | 按小时推进，默认一小时 | `hour 6` | `hours`  `tickhour` |
| `until YYYY-MM-DD [HH:00]` | 推演至指定整点，省略时间为零点 | `until 1939-09-01 06:00` |  |
| `next [重要度] [天数或Nh]` | 遇到达到重要度的新要闻时暂停 | `next 3 72h` |  |
| `new [种子] [TAG]` | 开始全新战局，替换当前进度 | `new 1936 GER` |  |
| `saves` | 列出可读的存档槽 | `saves` | `list_saves` |
| `save [名称]` | 保存至本地，省略名称时使用 quick | `save east` | `savegame` |
| `load [名称]` | 读取存档，替换当前战局 | `load east` | `loadgame` |
| `history [月数]` | 查看各国近期月报，最多 360 期 | `history 24` | `ledger` |

## 地图

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `map [TAG]` | 列出控制的全部地块，JSON 还返回邻接表 | `map PRC` |  |
| `find 关键词` | 按地名、省名或代号查地块编号 | `find 北平` | `locate` |
| `tile 地块` | 查看地块控制权、驻军、产出和天气 | `tile 卢沟桥` | `cell`  `province`  `region`  `show` |
| `neighbors 地块` | 查看所有相邻的可行军地块 | `neighbors 北平` | `adjacent`  `neighbours` |
| `nearby 地块 [公里]` | 列出一定距离内的据点 | `nearby 南京 170` |  |
| `distance 起点 终点` | 估算两个地块间的地表距离 | `distance 上海 南京` |  |
| `districts [TAG]` | 列出政权的上级行政区 | `districts CHI` |  |
| `district 省名或地块` | 查看行政区范围、控制分布和据点 | `district 河北` |  |
| `tiles 省名或地块` | 列出行政区内每一块可操作地块 | `tiles 江苏` | `cells` |
| `catchment 城市` | 列出城市和周边地块 | `catchment 延安` |  |
| `ports [TAG]` | 列出港口与所在海区 | `ports ENG` |  |
| `border TAG [TAG]` | 查两国接壤点和陆上通道 | `border CHI EHB` | `frontier` |
| `path 起点 终点` | 按通行权、道路与出击权限预览移动或连续进攻路线 | `path 上海 南京` | `route` |

## 内政

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `homefront [TAG/议题]` | 查看内需、正在实施的安排与内阁记录，输入议题代号提请审议 | `homefront GER` | `domestic` |
| `agenda` | 查看待决事项、成本、可行性、建议和截止日期 | `agenda` | `decisions` |
| `decide 编号 a/b` | 选择处理内阁议题的方案 | `decide 1 a` | `decision` |
| `cabinet` | 根据当前兵力、原料、航运与民生找出难题和实际可行的选项 | `cabinet` |  |
| `tech` | 列出研究状态和科技编号 | `tech` | `technologies` |
| `research [编号或 all]` | 安排研究项目，all 直接解锁全部科技 | `research logistics` |  |
| `hospitals [TAG]` | 查看战伤后送、候诊、病床、医疗专列占用及按日康复表 | `hospitals GER` | `wards`  `medical` |
| `mobilization [TAG]` | 查看后备、在训、待报到、超额服役和三十天人力估计 | `mobilization GER` | `muster`  `mobilisation` |
| `law draft/economy 等级` | 调整征兵法或经济动员 | `law economy 2` |  |
| `doctrine 学说` | 花费陆军经验更换军事学说 | `doctrine 纵深` |  |
| `ammo [TAG]` | 查看弹药产量、库存、实际开火与低库存编组 | `ammo GER` | `munitions`  `ordnance` |
| `ammoquota auto/占比` | 将军工产能的 0 到 60% 用于弹药，输入 auto 恢复自动调配 | `ammoquota 15` | `shellquota` |
| `procure [auto/apply/manual/works 百分比]` | 按前线缺额和损失建议配比，可单次采用、托管、固定或调拨剩余工时支援工程 | `procure` | `procurement` |
| `industry` | 查看工业、训练、资源、模板、建设和生产数据 | `industry` | `queue` |
| `production [枪 坦克 卡车 飞机 [运输船]]` | 按百分比分配军工并可同时设定运输船份额 | `production 40 25 15 20` | `produce` |
| `factoryplan [枪 坦克 卡车 飞机 [运输船]]` | 试算调厂后日产、30 天产量、装备需求与原料短缺 | `factoryplan 40 25 15 20 60` | `output` |
| `dockyards [运输船百分比]` | 查看船坞产量或在运输船与军舰之间分配船坞 | `dockyards 60` | `shipbuilding` |
| `motorize 地块 [连数]` | 试算运力，派出 1 至 3 个运输连，每连扣 120 辆卡车，0 为召回 | `motorize 柏林 1` | `haul` |
| `truckfleet [TAG]` | 查看增援车站、车况、到达时间与燃料负担 | `truckfleet GER` | `motorposts` |
| `warehouse 地块` | 建设补给仓库并自动补齐缺少的铁路等级 | `warehouse 2108` | `supplyhub` |
| `warehouses [TAG]` | 按线路拥堵与可缩短的运输距离推荐仓库位置 | `warehouses GER` | `depotplans` |
| `build 类型 地块 [数目]` | 在本国控制的地块安排工程 | `build rail 天津 2` | `construct` |
| `cancel 类别 编号` | 取消 train、build、research、deal 或 justify | `cancel build 1` |  |
| `prioritize 序号` | 将施工队列中的项目移到队首 | `prioritize 2` |  |
| `train 编制 [师数] [地块]` | 扣留人力和装备，开训新部队 | `train infantry 1 南京` | `recruit` |
| `partisans [TAG]` | 查阅占领区抵抗行动、空运和政府回迁条件 | `partisans` | `underground` |
| `airdrop TAG` | 向敌后组织空运 240 单位步兵装备，动用 12 架飞机与 12 政治点 | `airdrop YUG` |  |
| `restoregov TAG` | 交还已收复及守住的首都和相连地块，需 24 政治点 | `restoregov YUG` | `liberate` |
| `occupation [local/standard/guard]` | 查询或调整后方占领政策 | `occupation guard` |  |
| `roadmap research [preview/add/first/remove/clear] [项目]` | 查看、预览、追加、优先或移除科研目标，自动排入所需技术 | `roadmap research add jets` | `programqueue` |
| `refuges [TAG]` | 列出可选战时驻地、行程、车队位置和设备接收地 | `refuges CHI` | `seats` |
| `evacuate [地块]` | 战争时花费 20 政治点向后方转移政府和部分设备 | `evacuate 重庆` | `relocate` |

## 贸易

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `suppliers 原料` | 按交付能力列出原料供应国 | `suppliers oil` |  |
| `corridors [TAG或 all]` | 查看原料通道、转运量和损失 | `corridors GER` |  |
| `trade TAG 原料 数量` | 使用民用产能换取每日进口 | `trade ROM oil 3` | `buy` |
| `relays TAG [物资 数量]` | 试算常规运输及获准的中转线路、到货量和瓶颈 | `relays CHI guns 50` | `aidroutes` |
| `aid TAG 物资 数量 [线路]` | 从本国库存持续援助，线路代码用 relays 查看，默认常规运输 | `aid CHI guns 50` | `lendlease` |
| `freight [序号或 TAG 原料 数量]` | 核对货单、出入港、过境站、周转船只与预计瓶颈 | `freight` | `waybill`  `shipments` |
| `deals` | 查询条约和物资交付记录 | `deals` | `agreements` |

## 外交

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `talks [TAG或议题代码或history] [TAG]` | 列出外交照会、提交条件、条款、地块和答复记录 | `talks belgrade` | `crises` |
| `negotiate 议题代码` | 向对方送交照会，或把国内的军事选择提交内阁表决 | `negotiate sofia` |  |
| `coordinate 共同对手` | 协调中央与地方防务，在外部入侵时加入统一战线 | `coordinate JAP` | `unitedfront` |
| `assist 军号列表 受援国 共同对手 [地块]` | 派出部队协防盟友，沿可用陆路和海运航线前进 | `assist all CHI JAP 武汉` | `expedition` |
| `recall 军号列表` | 撤回本国派出的协防部队 | `recall all` | `recallforces` |
| `requestforces 盟友 共同对手 [地块]` | 花费 12 政治点请求盟军协防指定目标 | `requestforces AUS ITA 柏林` | `callforces` |
| `expeditions [TAG]` | 查派出和接收的援军、实际位置和抵达状态 | `expeditions CHI` | `relief` |
| `relations [TAG]` | 列出外交关系和约定 | `relations ENG` | `diplomacy` |
| `proposals 目标 [本国]` | 查看改善关系、结盟、禁运等行动的费用、意愿和限制 | `proposals POL GER` | `propose` |
| `improve TAG` | 消耗政治点改善双边关系 | `improve USA` |  |
| `ally TAG` | 邀请对方结盟 | `ally ITA` |  |
| `access TAG` | 寻求陆上双向军事通行权 | `access HUN` | `military_access` |
| `guarantee TAG` | 保障一国独立 | `guarantee POL` |  |
| `pact TAG` | 缔结互不侵犯条约 | `pact SOV` | `non_aggression` |
| `justify TAG` | 准备战争理由，完成后手动宣战 | `justify POL` |  |
| `declare TAG` | 使用已经准备好的理由开战 | `declare POL` | `war`  `declare_war` |
| `peace TAG` | 发起和平谈判 | `peace ITA` |  |
| `embargo TAG` | 停止和对方的贸易往来 | `embargo JAP` |  |
| `leave` | 在和平时期退出阵营 | `leave` | `leave_faction` |

## 军事

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `wars` | 列出活跃战争、交战方和损失 | `wars` |  |
| `pockets [TAG]` | 报告被围地块、退路和可供解围的相邻目标 | `pockets GER` | `encirclements` |
| `fallback 地块` | 令危险地块内的军撤向后方，交火时先脱离到相邻地块 | `fallback 2108` | `pullback` |
| `battles` | 查看进行中的地面战斗 | `battles` | `combats` |
| `armies [TAG]` | 列出现役军号、兵力、部署和命令 | `armies CHI` | `army`  `units` |
| `unit 军号` | 查看单支部队的指挥官、路线和状态 | `unit 1` |  |
| `move 军号 地块` | 沿逐块路线移动，对敌占地自动转为进攻 | `move 1 马格德堡` | `march` |
| `support 军号 地块` | 从相邻地块支援攻击，胜利后不移动 | `support 1 但泽` | `support_attack` |
| `attack 军号 地块` | 沿路线逐格夺取敌方地块，受阻时停下 | `attack 1 但泽` |  |
| `front 军号 地块` | 进驻指定防线或向敌方最近边境集结 | `front 1 汉堡` |  |
| `plan 军号 地块` | 准备攻势，待执行命令 | `plan 1 华沙` |  |
| `execute 军号` | 执行或暂停已编制的前线计划 | `execute 1` |  |
| `draftdesign 名称 步兵 炮兵 装甲 摩托 陆战 [支援连列表]` | 预览师编制、数据、军备成本和缺少的科技 | `draftdesign 机动预备队 3 0 3 4 0 radio` | `previewdivision` |
| `design 名称 步兵 炮兵 装甲 摩托 陆战 [支援连列表]` | 花费陆军经验保存方案，支援连用逗号分隔 | `design 摩托化步兵 4 0 0 5 0 radio` | `savedivision` |
| `designs [TAG]` | 列出自定义方案、火力、装备与补给消耗 | `designs GER` | `mytemplates` |
| `refit 军号列表 编制` | 将驻守编组改编为现有方案，按实际差额结算人力和装备 | `refit 1 d1` | `convertdivision` |
| `retiretemplate 编制` | 移除自定义方案，保留现役部队和在训队列的原有编制 | `retiretemplate d1` | `removedivision` |
| `deficits [TAG]` | 查各军人员、步兵装备、坦克和车辆的实际缺口 | `deficits GER` | `shortfalls` |
| `replacements 军号列表 first/standard/hold` | 让所选编组优先、正常或暂停接收补员和装备 | `replacements 1 first` | `replenish` |
| `land 军号 敌港` | 从己方港口开始登陆准备 | `land 4 多佛` |  |
| `hold 军号` | 停止行军和进攻，留守现地 | `hold 1` | `stop` |
| `auto 军号` | 交回参谋部调度，清除手动命令 | `auto 1` |  |
| `split 军号` | 拆分一个停止移动的军 | `split 1` |  |
| `merge 军号 军号` | 合并同地同类的军 | `merge 1 2` |  |
| `priority 地块或 off` | 指定或清除全军主攻方向 | `priority 华沙` |  |
| `posture rapid/balanced/hold/cautious` | 改为快速、均衡、坚守或谨慎 | `posture cautious` |  |
| `objectives 敌方代号 [我方代号]` | 查看战场目标和决策依据 | `objectives SOV GER` |  |
| `operations [TAG]` | 检查战役计划、阶段与准备情况 | `operations GER` |  |
| `delegate [on/off]` | 自动进攻，保留手动下达的命令 | `delegate on` |  |
| `ai [TAG] [on/off]` | 切换全局或单一政权的自动决策 | `ai JAP off` |  |

## 指挥

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `leaders [TAG]` | 列出 12 位军官及其下辖部队 | `leaders CHI` | `generals` |
| `leader 军官号 [TAG]` | 查询一名军官的专长、战功与能力 | `leader 1 GER` | `general` |
| `formarmy 军号列表` | 选择有余量的待命将领组建军团，按部队兵种和将领专长优先匹配，保留原计划和行军 | `formarmy 1,2` |  |
| `assign 军号列表 军官号` | 将一个或多个军编入同一指挥组 | `assign 1,2 1` |  |
| `unassign 军号列表` | 解除隶属关系 | `unassign 2` |  |
| `promote 军官号` | 消耗战功和指挥点晋升 | `promote 1` |  |
| `abilities` | 列出限时指令、花费、持续时间与代价 | `abilities` |  |
| `ability 军官号 能力` | 下令强行军、固守、突击或轮换 | `ability 1 march` |  |
| `group 军官号 指令 [地块]` | 向一位指挥官指挥的所有军下令 | `group 1 move 马格德堡` | `formation` |
| `orders [all/军号列表/@计划号] [waiting/moving/fighting/posted]` | 按行动状态筛选本国军令，列出下一站、目标、等待原因和预计剩余小时 | `orders all waiting` | `orderstatus` |
| `dispatch 军号列表 move/attack/support/hold/stop/auto [地块]` | 仅向可执行的部队下令，回报接令名单和其余部队保留原令的原因 | `dispatch 1,2 move 马格德堡` |  |
| `order 军号列表 指令 [地块]` | 批量下令，全部单位可执行时才生效 | `order 1,2 hold` |  |
| `delay 军号列表 小时数/dawn/now/日期时间` | 为待发的移动、进攻或支援约定同一时刻。dawn 取首军目标当地早六点，now 取消等待 | `delay 1 6` | `schedule` |
| `plans [TAG]` | 查看战役计划的兵力、集结进度和目标 | `plans GER` | `battleplans` |
| `deploy 军号列表 TAG/line 起点 [终点]` | 按实际师数铺开国境前线或友方防线，自动编组。后续可用 @计划号 代替军号列表 | `deploy 1,2 POL 2115` | `spread` |
| `detach 军号 [师数]` | 从驻地独立抽调一支部队，在原地待命并保留归队关系 | `detach 1 1` | `detachment` |
| `reshape 计划号 前线起点 [终点]` | 调整已有防区，保留进攻目标、参战部队和当前行军路段 | `reshape 1 2115 2158` |  |
| `fillline 计划号` | 从当前防线或全线进攻计划中分出部队补齐无人驻守的阵位，保留其他军令 | `fillline 1` |  |
| `borderplan 军号列表 TAG [起点] [终点]` | 沿相邻陆地国境部署，指定一处展开连通段，指定两处只部署中间一段 | `borderplan 1,2 POL` | `borderline` |
| `guardarea 军号列表 地块 [其他地块…]` | 分区保护本国城市、港口及受威胁的运输节点 | `guardarea 1,2 柏林 汉堡` | `areadefense` |
| `offensive 军号列表 目标起点 [终点]` | 标绘进攻目标线，保留已有的集结线 | `offensive 1,2 华沙 罗兹` | `offensive_line` |
| `axis 军号列表 出发格 目标 [终点]` | 从指定阵地集中突破，优先以机动部队领攻 | `axis 1,2 2115 华沙` | `breakthrough` |
| `thrust 军号列表 目标 [终点]` | 沿窄正面向纵深目标集中突破 | `thrust 1,2 华沙` | `spearhead` |
| `retarget 计划号 段号 新目标 [终点]` | 原地调整当前或后续进攻目标，保持军令、行军和正在进行的战斗 | `retarget 1 1 华沙` |  |
| `phase 计划号 目标 [终点] / undo` | 追加下一段进攻目标，或只撤回队尾一段。控制当前目标后再推进 | `phase 1 华沙` | `nextline` |
| `operation 计划号列表 run/dawn/pause/erase/toggle` | 用逗号分隔计划号，统一执行、约定各地黎明、暂停或撤销 | `operation 1 run` | `battleplan` |
| `rejoin 军号列表 [计划号]` | 让手操部队归队，指定计划号时可把新部队编入该计划 | `rejoin 1` | `joinplan` |
| `waypoint 军号列表 地块` | 追加行军路径点，或从队尾沿同一交战方的陆路逐格进攻 | `waypoint 1 马格德堡` | `via` |
| `line 军号列表 起点 终点` | 沿连续的陆地部署防线 | `line 1,2 柏林 马格德堡` | `frontline` |
| `stance 军号列表 rapid/balanced/cautious` | 调整指定部队的进攻姿态 | `stance 1,2 rapid` |  |
| `rename 军号 名称` | 重命名一支部队 | `rename 1 机动预备军` |  |

## 海空

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `airbases [TAG]` | 查看各基地的可用机位、独立联队配额和实际部署 | `airbases GER` | `airfields` |
| `airwings [TAG]` | 查看本国联队、任务和实际可用机群 | `airwings GER` | `wings` |
| `wing create/task/rebase/disband 参数` | 独立联队可执行支援、制空、轰炸、侦察 recon 及待命任务 | `wing create 柏林 100 support 华沙` | `airwing` |
| `aircover 地块 [TAG]` | 查询机场和航母在当前目标上的航空力量及任务构成 | `aircover 华沙 GER` | `airpower` |
| `sorties [TAG]` | 查过去六周的空战、拦截、损失与设施损害 | `sorties GER` | `airlog` |
| `air [任务] [地块]` | 查看航空兵或下达支援、制空、轰炸、待机任务 | `air superiority 上海` |  |
| `transports [TAG]` | 运兵船占用、集结地、航线、风险、损失与预计靠泊时间 | `transports USA` | `voyages`  `troopships` |
| `crossings [TAG]` | 列出两栖计划、装运进度、最薄弱航段和阻碍原因 | `crossings ENG` | `landings` |
| `blockade [TAG]` | 检查各港口海区的商运份额、拦截、护航和长期断运压力 | `blockade JAP` | `convoylosses` |
| `navy [任务] [海区或地块]` | 查询舰队，安排护航、袭击、制海或待机 | `navy escort BAL` |  |
| `seas [海区]` | 查看海区、航路、海峡和舰队估算 | `seas BAL` | `sea` |
| `searoute 起点 终点 [TAG]` | 查询受海峡和封锁影响的实际航路 | `searoute BAL NS ENG` |  |

## 新闻

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `journal [条数] [TAG]` | 查阅例行军政日志，战争迷雾下限本国相关动态 | `journal 12 GER` | `dispatches` |
| `news [条数] [TAG]` | 读取改变国际局势、战区控制或政府存续的要闻 | `news 10 CHI` |  |
| `archive [关键词...]` | 交叉搜索标题、日期、政权或 @地点 | `archive 1936 埃塞俄比亚` |  |
| `article 编号` | 读取单篇报道正文 | `article 1` |  |
| `clip 编号` | 保留一份剪报 | `clip 1` | `bookmark` |
| `unclip 编号` | 移除剪报 | `unclip 1` |  |
| `clips [关键词...]` | 查阅收藏的电讯 | `clips` |  |

## 沙盒

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `annex TAG或 all [接收国]` | 兼并指定政权或全部其他政权 | `annex LUX GER` |  |
| `release TAG` | 从本国控制范围内恢复被兼并国家 | `release LUX` |  |
| `setcontroller TAG 地块` | 只改变实际控制权 | `setcontroller CHI 通县` |  |
| `setowner TAG 地块` | 改变单一地块的归属和控制权 | `setowner CHI 通县` |  |
| `whitepeace TAG [TAG]` | 强制签署停战，可指定两个交战方 | `whitepeace ITA ETH` | `wp` |
| `allowdiplo [on/off]` | 放宽外交请求和战争理由限制 | `allowdiplo on` | `ad`  `nocb`  `yesman` |
| `instantconstruction [on/off]` | 加速本国建设、训练与科研 | `instantconstruction on` | `ic` |
| `fow [on/off]` | 切换军事情报限制 | `fow off` | `fog` |
| `godmode [on/off]` | 切换玩家陆上交战伤亡豁免，off 同时清除快速模式 | `godmode off` | `god` |
| `instanttraining [on/off]` | 加速玩家的训练队列 | `instanttraining on` | `it` |
| `research_on_icon_click [on/off]` | 在窗口点选或命令选择科技时立即掌握 | `research_on_icon_click on` | `roic` |
| `unlock 科技编号` | 直接解锁指定科技并终止其研究队列 | `unlock synthetic` | `unlock_tech` |
| `ai_invasion [on/off]` | 切换 AI 主动登陆 | `ai_invasion off` |  |
| `forced_ai TAG [on/off]` | 单独设置指定国家的决策权 | `forced_ai GER on` | `country_ai` |
| `tdebug [on/off]` | 开关地块与战区调试详情，窗口悬停可见 | `tdebug on` | `debug`  `debug_mode` |
| `cheats` | 列出当前启用的快速规则 | `cheats` | `rules` |

## 物资

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `add_equipment 数量 物资` | 增加指定库存，支持枪、坦克、卡车、飞机、舰艇等 | `ae 500 infantry_equipment_1` | `ae` |
| `add_latest_equipment [数量]` | 同时增加四类主力装备 | `ale 500` | `ale` |
| `manpower [数量]` | 调整后备人力 | `manpower 50000` | `mp` |
| `pp [数量]` | 调整政治点，范围 0 到 600 | `pp 50` | `political_power` |
| `xp [数量]` | 调整陆军经验 | `xp 20` | `army_experience` |
| `cp [数量]` | 调整指挥点，范围 0 到 100 | `cp 30` | `command_power` |
| `st [数量]` | 调整稳定度 | `st 5` | `stability` |
| `ws [数量]` | 调整战争支持度 | `ws 10` | `war_support` |
| `fuel [数量]` | 调整燃料储备 | `fuel 900` |  |
| `stock 物资 数量 [TAG]` | 指定政权增减物资，支持负数和上下限 | `stock guns 500 CHI` | `give` |
| `add_oil 数量` | 增加或减少每日基础石油供给 | `add_oil 10` |  |
| `add_coal 数量` | 增加或减少每日基础煤炭供给 | `add_coal 8` |  |
| `add_steel 数量` | 增加或减少每日基础钢铁供给 | `add_steel 12` |  |
| `add_rubber 数量` | 增加或减少每日基础橡胶供给 | `add_rubber 5` |  |
| `add_aircraft 数量` | 增减飞机库存，仍需机组与场站 | `add_aircraft 500` | `planes` |
| `add_ships 数量` | 增减舰艇并重算海区部署 | `add_ships 10` | `ships` |
| `add_convoys 数量` | 增减运输船 | `add_convoys 25` | `convoys` |
| `add_crew 数量` | 增减训练合格的飞行机组 | `add_crew 200` | `aircrew` |
| `add_civ 数量` | 调整国内民用工业基础 | `add_civ 4` |  |
| `add_mil 数量` | 调整国内军工基础 | `add_mil 3` |  |
| `add_dockyard 数量` | 增减船坞 | `add_dockyard 2` |  |
| `war_exhaustion 数值` | 调整战争疲劳 | `war_exhaustion -5` | `fatigue` |
| `set_political_power 数量` | 直接指定政治点余额 | `set_political_power 300` | `set_pp` |

## 研判

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `brief [TAG]` | 综合兵力、军备瓶颈、待办、接壤方与威胁 | `brief CHI` | `briefing` |
| `actions [分类]` | 依据当前局势给出可执行指令、用途与理由 | `actions` | `suggest`  `recommendations` |
| `preview 命令 参数...` | 在隔离的同一战局副本上试算一条命令 | `preview move 1 马格德堡` | `dryrun` |
| `rununtil 条件 [天数或Nh]` | 推演至决策、接敌、开战、停战、科研完成、要闻或终局，按小时检查 | `rununtil event 72h` | `autoplay` |
| `forecast 军号 地块` | 预览通行路线、里程、抵达和补给风险 | `forecast 1 马格德堡` | `eta` |
| `frontorders [TAG]` | 查看参谋部划定的战线、集结兵力、发起时刻、主攻和支援军号 | `frontorders GER` | `axes` |
| `fronts [TAG]` | 列出活跃陆地前线、接触长度和损失 | `fronts ITA` |  |
| `odds 军号列表 地块` | 按当前地形和实际兵力试算局部战斗，显示火力份额和投入宽度 | `odds 1 但泽` | `estimate` |
| `portexit 港口 [接收港]` | 估算守军海撤所需船数、燃料、天数和风险 | `portexit 纽约 波士顿` | `sealift` |
| `breakoff 交战地块 [退往地块]` | 撤回进攻，守军可退往相邻地块或指定海路接收港 | `breakoff 但泽` | `retreat` |
| `retreats [TAG]` | 查看陆路撤退选择、行军、整编、追击和被俘记录 | `retreats GER` | `withdrawals` |
| `combatlog [TAG或all] [数量]` | 查看已结束战斗、交战部队与战损 | `combatlog GER 10` | `afteraction` |
| `combatstats 兵种 [TAG]` | 显示每个师的火力、装甲、正面宽度和防御能力 | `combatstats armor GER` | `divisionstats` |
| `intel 目标TAG [本国TAG]` | 按接触、贸易、协定和近期航报评估可见部队及兵力范围 | `intel POL GER` | `dossier` |
| `recon [TAG]` | 查看过去两周空中侦察记录，标明日期、区域、识别师数和损失 | `recon GER` | `sightings` |
| `staging 目标TAG [本国TAG]` | 评估集结、补给、道路季节变化与作战后的可靠油料，给出暂缓理由 | `staging POL GER` | `campaigncheck` |
| `forceplan [TAG]` | 按战线、学说、人力、装备和用油查各兵种建议规模与下批训练方案 | `forceplan GER` | `armyplan` |
| `fueluse [TAG]` | 分列现役装甲车辆和卡车数量、各军种与运输车队的每日燃料需求 | `fueluse USA` | `burn` |
| `lineup 地块 [场次]` | 查交战双方逐师正面、集结时间、组织度与损失 | `lineup 但泽` | `frontage` |
| `rotation 军号 auto/priority/reserve/swap/lead [师序号]` | 指定本军参战顺序、轮换前线师，或让协攻部队接替主攻 | `rotation 1 priority` | `relieve` |
| `battleair 地块 [场次]` | 查看最近一次交火中基地分配、支援架次、损失与用油 | `battleair 但泽` | `cas`  `airbattle` |
| `combatdays 地块 [场次]` | 查询该地块的逐日交战记录，场次从最近的一场向前数 | `combatdays 但泽` | `daylog` |
| `tactics [地块]` | 查询全部战术，或列出指定战斗可下达的命令和不可用原因 | `tactics 但泽` | `maneuvers` |
| `tactic 地块 战术代号` | 在当前交战中消耗指挥点和随军储备，下个整点执行战术 | `tactic 但泽 probe` | `maneuver` |
| `battle 地块` | 查询一场地面战斗的交战双方、进度、天气和伤亡 | `battle 华沙` |  |
| `losses [TAG]` | 按战区统计陆海空消耗 | `losses ITA` | `casualties` |
| `depots [TAG]` | 查找占领区铁路转运站和改轨工期 | `depots GER` | `railheads` |
| `supplyline 地块 [TAG]` | 沿实际补给路径查询各站运量、额定运力与短缺 | `supplyline 卢沟桥 CHI` | `railroute` |
| `bottlenecks [TAG] [peak]` | 列出在用车站和港口，peak 按在途终点及满负荷试算 | `bottlenecks GER` | `traffic` |
| `supply 地块 [TAG]` | 估算从该国补给网到达目标的能力 | `supply 上海 CHI` | `logistics` |
| `weather 地块` | 读取地形、天气和行动系数 | `weather 列宁格勒` | `climate` |
| `inventory [TAG]` | 上日装备收支、军队损耗与补给缺额 | `inventory GER` | `equipmentlog`  `stockledger` |
| `stockpile [TAG]` | 查询各类物资与储备 | `stockpile CHI` | `stocks` |
| `resources [TAG]` | 查看原料的产出、需求和库存 | `resources JAP` |  |
| `construction [TAG]` | 查询施工次序和剩余工作量 | `construction GER` | `buildqueue` |
| `training [TAG]` | 查询训练队列、剩余天数和部署点 | `training CHI` |  |
| `templates` | 列出可训练编制和装备、人力、技术要求 | `templates` | `divisions` |
| `buildings [地块]` | 列出建设项目、造价与指定地块等级 | `buildings 南京` |  |
| `laws [TAG]` | 列出现行法案和可供选择的等级 | `laws ENG` |  |
| `factions` | 列出各阵营成员、现役兵力和工业规模 | `factions` | `blocs` |
| `peaceoffers [TAG]` | 列出交战方是否会同意停战及原因 | `peaceoffers ETH` |  |
| `rank [指标]` | 按师数、工业、燃料、海空力量或损失排序 | `rank industry` | `ranking` |
| `date` | 显示当前整点、已过小时与种子 | `date` | `time` |

## 编辑

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `set_state_owner TAG 省名或地块` | 批量改变对应行政区的控制权与归属 | `set_state_owner CHI 辽宁` | `setstateowner` |
| `set_state_controller TAG 省名或地块` | 仅改变行政区控制权 | `set_state_controller CHI 辽宁` | `setstatecontroller` |
| `setcapital 地块 [TAG]` | 将首都和本土补给中心迁至本国控制地块 | `setcapital 武汉 CHI` | `capital_move` |
| `add_core 地块 [TAG]` | 在地块增加一个政权的核心主张 | `add_core 通县 CHI` | `addcore` |
| `remove_core 地块 [TAG]` | 移除一项地块核心主张 | `remove_core 通县 EHB` | `removecore` |
| `cores 地块` | 查询该地块的所有核心主张 | `cores 唐山` |  |
| `damage 地块 百分比` | 设置设施损坏并重算工业和补给 | `damage 柏林 40` |  |
| `repair 地块` | 直接修复指定地块设施 | `repair 北平` |  |
| `setbuilding 类型 地块 等级` | 设置工厂、铁路、港口、要塞或防空等设施 | `setbuilding rail 北平 8` |  |
| `resistance 地块 百分比` | 调整当地抵抗强度 | `resistance 唐山 20` |  |
| `spawn 编制 地块 [师数] [TAG]` | 在本国控制地块直接生成一支部队 | `spawn infantry 北平 3 CHI` |  |
| `teleport 军号 地块` | 立即迁移指定部队到友方地块 | `tp 1 汉堡` | `tp` |
| `deleteallunits TAG` | 移除指定政权现役陆军，不返还装备 | `delall LUX` | `delall` |
| `deleteunit 军号` | 直接移除一支本国部队 | `deleteunit 1` |  |
| `disband 军号` | 解散已脱离战斗的部队并回收一部分装备 | `disband 1` |  |
| `setstrength 军号 百分比` | 调整部队现有兵力比例 | `setstrength 1 90` |  |
| `org 军号 百分比` | 调整部队组织度 | `org 1 100` | `organization` |
| `gain_xp 军官号 数量` | 增加将领战功 | `gain_xp 1 75` | `leader_xp` |
| `set_trait 军官号 专长` | 替换军官专长 | `set_trait 2 engineer` | `add_trait` |
| `traits` | 查看专长名称和适用条件 | `traits` |  |

## 政局

| 语法 | 用途 | 示例 | 别名 |
| --- | --- | --- | --- |
| `puppet 宗主国 附属国` | 建立宗主关系，检查现有盟约、交战和循环 | `puppet GER AUS` | `subject` |
| `free TAG` | 解除政权的附庸关系 | `free MAN` | `independence` |
| `add_autonomy TAG 数量` | 调整附庸自治度，到 100 时恢复独立 | `add_autonomy MAN 20` | `autonomy` |
| `add_opinion TAG [数值] [对象]` | 调整指定政权对目标的看法 | `add_opinion ITA 50 GER` | `opinion` |
| `create_faction 名称` | 创建并加入一个未使用的阵营 | `create_faction 太平洋协约` |  |
| `add_to_faction TAG [阵营成员]` | 使一个政权加入目标阵营 | `add_to_faction ITA GER` | `faction_join` |
| `remove_from_faction TAG` | 使一个政权退出阵营 | `remove_from_faction ITA` | `faction_kick` |
| `allowaccess TAG [TAG]` | 立即授予两国双向通行权 | `allowaccess GER ITA` |  |
| `revokeaccess TAG [TAG]` | 撤销两国通行权，撤回驻军 | `revokeaccess GER ITA` |  |
| `revoke_guarantee TAG [保证国]` | 撤销一项安全保证 | `revoke_guarantee BEL ENG` |  |
| `diplomatic_status TAG TAG` | 查看两国外交、阵营、敌对状态及条约 | `diplomatic_status ENG FRA` |  |
| `parties [TAG]` | 查看国内政治派别支持度、执政派和自治度 | `parties CHI` |  |
| `add_party_popularity 派别 数值 [TAG]` | 增减一派支持率，其他派别按比例变化 | `add_party_popularity democratic 10 CHI` | `add_popularity` |
| `set_ruling_party 派别 [TAG]` | 更换执政派并按民意结算交接代价 | `set_ruling_party democratic GER` | `ruling_party` |
| `threat 数值` | 增减世界紧张度 | `threat 15` | `tension`  `set_threat` |
| `declarewar 进攻国 防守国` | 跳过战争理由准备并按盟约处理参战 | `declarewar GER POL` | `forcewar` |
| `peaceall [TAG]` | 让一个政权与所有交战方停战 | `peaceall ITA` |  |
| `giveguarantee 保证国 受保障国` | 直接建立有效的独立保证 | `giveguarantee ENG POL` |  |
| `campaign 派别` | 花费 22 政治点开展政治活动，每月一次 | `campaign democratic` |  |
| `reform 派别` | 独立政权获得 51% 支持后花费 75 政治点和平改组 | `reform democratic` |  |

## 窗口专用

镜头和界面另有 `goto 卢沟桥`、`mapmode 补给`、`zoom 9`、`tilt 36`、`rotate 45`、`speed 2`、`pause`、`fps`、`clear` 和 `resetview`。单独执行 `tp` 可以开关选中部队后右键瞬移。

这份索引由 `python3 Tools/command_reference.py` 从 [Commands.psv](../Data/Commands.psv) 生成。
