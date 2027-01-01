# 更顺手的缺氧 | v1.8.0

[Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3867515019) · [下载 v1.8.0 正式版](https://github.com/Sul-0v0/BetterONI/releases/download/v1.8.0/OxygenOptional-v1.8.0.zip) · [安装和设置](#安装和设置) · [所有版本](https://github.com/Sul-0v0/BetterONI/releases) · [更新日志](CHANGELOG.md) · [SHA-256 校验](docs/SHA256SUMS.txt)

**GitHub 正式版 v1.8.0** 的设置窗口沿用「更顺手的缺氧 | v1.0」。可在 `mod_info.yaml` 中核对构建号 `1.8.0`。本次更新仅发布到 GitHub。

《更顺手的缺氧》是一款《缺氧》模组。想让拆除工具记住上次勾选的管线，或找出整条电路里藏着的那一截细线？下面按游戏菜单列出「生活质量」里的实用功能，挑自己需要的开启就好。

<details>
<summary>English · BetterONI | v1.8.0</summary>

[Download BetterONI v1.8.0](https://github.com/Sul-0v0/BetterONI/releases/download/v1.8.0/OxygenOptional-v1.8.0.zip). The options window still shows v1.0. Check `mod_info.yaml` for build 1.8.0. This release is available on GitHub only.

BetterONI brings building, colony management and troubleshooting tools to Oxygen Not Included. Pick the ones you want, from remembering your deconstruction filter to finding the one low-rated wire hidden in a circuit.

Open Mods, find BetterONI and select Options → Quality of Life. Search by name and open the example images or Details where available. Save your settings and restart the game.

### General

1. **Favorite buildings** Pin up to 10 buildings at the bottom of the build menu, five per page. Favorites carry over between saves.
2. **Preferred materials** Save a material for each building type and reuse it the next time you build.
3. **Default skins** Choose a default skin in the build preview. Copying an existing building keeps its look.
4. **Copy skins** Copy one bed’s settings across a barracks to give all beds of that type the same look.
5. **Copy rebuild orders** Queue a material change on one ladder, then copy the order to a whole row.
6. **Natural tiles** Choose a material in Base and drag to lay natural terrain you can dig up later.
7. **Natural backwalls** Fill gaps in the background while keeping the foreground clear. Set material per cell separately for tiles and backwalls.
8. **Build search** In Simplified Chinese, search by alias, English name, pinyin or initials. Try zndc for Smart Battery.
9. **Tool filters** Dig and Deconstruct keep separate filters across restarts. Temporary overlay choices leave them intact.
10. **Dig fallen material** When a Duplicant digs out a support, fallen sand or snow gets a new dig order at the original priority.
11. **Empty bottles in bulk** Pick one bottle as a sample, drag over the area and confirm the count and mass. Only matching liquids are selected.
12. **Hide icons in bulk** With both Bulk Settings Change and Suppress Notifications enabled, drag over several buildings to hide their icons together.
13. **Selection labels** Keep width, height and tile count on screen while dragging. Customize label size, text color and selection color.
14. **Usable room area** Plan a stable or farm with a count next to the cursor that excludes doors and solid tiles.
15. **Edge scrolling** Pan while dragging near the edge of the screen. Choose how close to the edge and how fast to scroll.
16. **Colony objectives** Scroll through all objectives and their progress in a fixed-height Printing Pod panel.
17. **Find the Printerceptor** After unlocking its passcode, jump to it from the Printing Pod selection screen.

### Graphics

18. **Night tint and glare** Soften dark nights and lamp halos separately. Compare the previews in Details. Actual light levels stay the same.
19. **Liquid styles** With Moono on Vulkan, OpenGL Core or Direct3D 11, pick U58 or current visuals per supported liquid. No old files needed.
20. **Jump to the Printing Pod** Use the home shortcut to return at bookmark speed.
21. **Return camera** Keep the return button available longer after the game moves your camera to an event.
22. **Mass per item** See count, total mass and mass per item together. Grouped info cards add up the actual items.
23. **Text corrections** Fill gaps in supported Simplified Chinese mod translations and correct selected game text and English tooltips.

### Production

24. **Station orders** Queue a fixed amount or continuous production of Micronutrient Fertilizer and Microchips. The Farm Station and Power Control Station need orders once enabled.
25. **Available stock** Check reachable, reserved and available quantities of both products when placing orders.
26. **Stop deliveries on red** A red signal stops Duplicants and Auto-Sweepers from delivering more to a Conveyor Loader. Existing stock stays inside.
27. **Refinery coolant** Preview outlet temperature and phase change risks for the next Metal Refinery batch. Mixed coolants show a range.

### Farming

28. **Wild planting** Choose the Bristle Blossom icon in Food and place a blueprint. A wild plant takes root when the seed or fruit arrives.
29. **Mutant seeds** Harvesting a mutant crop can yield an extra seed with the same mutation. Set the base chance and toggle the Agriculture bonus.
30. **Auto-compost** Select item types at a Compost. Matching items on the ground on that planetoid get marked now and as they drop.
31. **Critter Sensors** Count adults, young and eggs separately by species. You can count only the eggs of a single species.

### Duplicants

32. **Idle nearby** Idle Duplicants favor comfortable spots close to their last job.
33. **Suit return** With Idle Nearby, wait for another job before returning an Atmo Suit. Choose how long to wait.
34. **Panel height** Vitals and Consumables resize to the colony and scroll for longer lists.
35. **Food table position** Keep the current food column in view when the table refreshes.
36. **Pill animation** Play the pill-taking motion once without interruption. Medicine effects stay the same.
37. **Fewer radiation flinches** Raise the threshold so Duplicants flinch less often. Preview both reactions at the same absorption rate. Radiation dose and sickness stay the same.
38. **Neural Vacillator** Pause when the treatment finishes and choose a new trait or roll randomly.

### Overlays

39. **Nature Reserve checks** After placing a Park Sign, check missing requirements, Laboratory conflicts or room priority in the Room Overlay.
40. **Starving critter alerts** Optionally hide the sidebar notice. Critter status and Duplicant hunger alerts remain visible.
41. **Radbolt injuries** Click the alert to find the injured Duplicant. Repeated hits on the same person are grouped.
42. **Conveyor direction** Turn on Flow Direction in the Shipping Overlay. Green arrows show which way cargo can travel.
43. **Filter outputs** Select a gas or liquid filter in its pipe overlay to see what leaves each outlet.
44. **Find the weakest wire** Select a wire or bridge on a mixed circuit and cycle through its lowest-rated parts.
45. **High gas pressure** In the Oxygen Overlay, enable High Pressure. Green dashed lines follow gas above 4 kg per tile, keeping breathability colors visible.

### Rocketry

46. **Launch obstructions** In the base game, click the blocked flight path warning to jump to the obstructing tile, outlined in red.
47. **Rename planetoids** Right-click a discovered planetoid’s name in the list to rename it for this save.
48. **Engine icons** Identify each rocket’s engine by the icon under it on the starmap.
49. **Reclaim beds** Returning crew reclaim their original bed if it is free and reachable and they have no new bed.
50. **Unload artifacts** After landing, issue unload orders for several artifacts in one confirmation.
51. **Return payloads** Review unsent cargo and drop it beside the Interplanetary Launcher. Stored Radbolts stay put.
52. **Rocket loading diagnostics** Check ports, cargo filters and free space on the platform to see why loading or unloading has stopped.

### Before you play

In **Quality of Life → Graphics → Walls Hide Utilities**, choose which walls hide pipes, wires and conveyor rails. Enable only Glass Backwall to leave utilities visible behind regular drywall. The relevant overlay still shows the network.

Enable **Quality of Life → General → Dig Both Layers** and select both Tiles and Natural Backwall in the dig tool to mark both layers in one drag. All four switches are off by default.

If stalled cargo appears in front of rails or buildings after loading a save, enable **Quality of Life → Overlays → Fix Conveyor Cargo Visibility**. Save the settings and restart the game. This restores the normal draw order on load, even while paused. Timed releases and the Shipping Overlay keep working as usual. The option is off by default.

With Spaced Out! enabled, **Farming** has two options below **Mutant Seeds**. Restore the original colors of Exuberant crops and choose Original, Amber Tint, Peach Sparkles, Jade Sparkles, Peach Petals or Wisps independently. Jade Sparkles uses the same motion as Peach Sparkles with fresh green particles. Select the picture button to play a labeled preview on seedlings and mature plants. Click the preview to enlarge it. Both settings default to the game's appearance. Save and restart to apply.

Items 29, 41 and 47–52 require Spaced Out! Item 37 needs radiation enabled. Item 46 is for the base game.

Smart Drag Tool takes over drag selection when active. Before uninstalling, finish or cancel natural tile, backwall and wild planting blueprints and save your game.

Explore the Game Rules tab in-game at your own pace.

</details>

<img src="docs/Settings-v1.8.0.png" width="960" alt="更顺手的缺氧 v1.8.0 实机截图，通用分类下的自然建造和双层挖掘开关">

## 生活质量 · 功能清单

在「模组」里找到「更顺手的缺氧」，点「选项」进入「生活质量」。可用中文、英文或拼音搜索，点图片图标或「查看详细」看示例。保存设置后请重启游戏。

[通用](#通用) · [画面](#画面) · [生产](#生产) · [耕牧](#耕牧) · [复制人](#复制人) · [概览](#概览) · [航天](#航天)

### 通用

1. **常用建筑收藏**　选中建筑，点建造菜单左下角的「收藏」。收藏栏固定在列表下方，每页 5 个，最多 2 页，跨存档保留。
2. **记住默认建材**　选材后点「设为默认建材」，下次从菜单建造同类建筑时会自动选好。
3. **记住建筑外观**　在建造预览里选好默认外观，复制已有建筑时优先沿用它的外观。
4. **复制设置同步外观**　选一张床复制设置，再框选同类床，就能统一整间宿舍的床铺外观。
5. **复制安排重建**　给一段梯子安排换料重建，再复制给整排梯子，免去逐段选材。
6. **自然土块**　在「基地」选材并拖动连铺，完工后得到可以再挖开的天然地形。
7. **自然背景墙**　补上缺失的天然背景，前面仍可通行。土块和背景墙能分别设置每格用料。
8. **建造模糊搜索**　简体中文下可搜别名、英文、拼音和首字母。输入 zndc 就能找到智能蓄电池。
9. **记住工具筛选**　挖掘和拆除各记一套筛选，重启后保留。概览里的临时选择不会覆盖它们。
10. **坠落物补挖**　复制人挖掉支撑，沙子或雪落到下层时，自动按原优先级在落点补挖。
11. **批量清空地面液瓶**　选一瓶水作样本，点「框选同种液瓶」，核对瓶数和总重后下令清空，跳过其他液体。
12. **批量隐藏图标**　配合「批量操作工具」和「隐藏提示」两个模组，框选多座建筑，一次隐藏它们的图标。
13. **框选尺寸**　挖掘、拆除或取消时，让宽、高和总格数留在屏内。可改字号、文字和选框颜色。
14. **可用房间面积**　规划畜舍或农场时，鼠标旁直接显示扣除门和实心方块后的可用格数。
15. **贴边自动移镜**　框选时把鼠标移向屏幕边缘，镜头会跟着移动。可调整触发范围和速度。
16. **打印舱目标列表**　在固定高度的列表里滚动查看全部目标和进度。
17. **定位截能仪**　解锁密码后，可从打印舱的候选页直接跳到截能仪。

### 画面

18. **夜间亮度与灯光**　让夜晚看得更清楚，也能单独减弱灯具光晕。点「查看详细」对照效果，实际照度保持原样。
19. **液体外观**　用 Moono 启动后，可为支持的液体逐种选择 U58 或当前外观。支持 Vulkan、OpenGL Core 和 Direct3D 11，无需旧版文件。
20. **快速返回打印舱**　按返回打印舱快捷键时，用书签跳转的速度移回基地。
21. **镜头返回按钮**　游戏自动把镜头带到别处后，可延长返回按钮的保留时间，方便看完再回去。
22. **按件物品显示重量**　保留件数，同时查看总重和每件重量。合并的信息卡按实际物品合计。
23. **翻译修正**　补全已适配模组的简体中文，修正部分游戏说明和英文提示。

### 生产

24. **微肥与微芯片订单**　在农业站和电控站手动指定制作份数，或安排持续生产。启用后记得先下单。
25. **核对可用库存**　查看微肥和微芯片的可达库存，扣除已预留的部分，按实际可用量安排生产。
26. **运输装载器红灯停收**　收到红色信号时，复制人和机械臂停止送入新物料，已有库存保留。
27. **精炼器出液预估**　在金属精炼器配方里查看下一批冷却液的预计出口温度和相变风险，混液显示温度范围。

### 耕牧

28. **自然植株**　在耕牧菜单点毛刺花图标，选种后放置蓝图。种子或果实送到就能种下野生植株。
29. **变异种子收获**　收获变异作物时有机会得到同变异种子。可设基础几率，并选择是否计入农业属性加成。
30. **按种类持续堆肥**　在堆肥堆勾选种类，本星地面上已有和后来掉落的同类物品都会自动标记。
31. **小动物传感器筛选**　按物种分别勾选成体、幼体和蛋。例如只数某一种小动物的蛋。

### 复制人

32. **空闲时就近走动**　复制人暂时没活干时，优先在附近舒适的位置走动，减少来回跑。
33. **空闲时归还气压服**　配合就近走动，让复制人等一会儿，仍没新任务再归还气压服。
34. **人员面板自适应**　状态和饮食面板跟随人数调整高度，长名单可以滚动查看。
35. **饮食表记住位置**　表格刷新时尽量停在正在查看的食物列，少拖几次滚动条。
36. **服药动画修正**　复制人取药后连续完成一次服药动作，药效照旧。
37. **减少辐射不适动画**　调高触发门槛，减少复制人因辐射停下抬手的次数。图例能对比同一吸收速率下的动作，剂量与辐射病照常计算。
38. **神经振荡选择**　振荡完成后暂停，可指定一项尚未获得的特质，也可随机抽取。

### 概览

39. **自然保护区判定**　放好公园标识后，到房间概览查缺少的条件、与实验室的冲突或其他房型的优先级。
40. **去除小动物饥饿提醒**　默认关闭，开启后只隐藏左侧通知，小动物的饥饿状态和复制人的饥饿警报仍在。
41. **高能粒子击伤提醒**　点击提醒定位受伤的复制人，短时间内同一人的多次受伤会合并提示。
42. **轨道流向**　在运输概览选「管道流向」，沿绿色箭头检查轨道允许的运输方向。
43. **筛选器出口标注**　在通风或水管概览选中筛选器，两个出口旁会标明分别送走什么。
44. **定位电路薄弱处**　选中混接电路上的电线或桥，逐处跳转到额定功率最低的部件。
45. **高压气体概览**　在氧气概览勾选「高压气体」，绿色虚线随气体移动，圈出每格超过 4 千克的区域，底色仍显示能否呼吸。

### 航天

46. **定位发射阻挡**　本体火箭无法发射时，点通道受阻提示，镜头会移到挡路的格子并用红框标出。
47. **星球改名**　右键点击星球列表里的名称，给已发现的星球改名，随当前存档保存。
48. **星图显示火箭引擎**　看火箭下方的图标，就能分辨它装了哪种引擎。
49. **返航找回原床**　复制人还没分到新床，原床又空着且能到达时，返航后自动重新分配。
50. **集中卸下工艺品**　火箭落地后确认一次，就能给多件工艺品下达卸载命令。
51. **星际发射器退料**　发射前核对清单，确认后物料落在发射器旁，已储存的辐射粒子保留。
52. **火箭装卸诊断**　在火箭平台分别查看装货和卸货受阻的原因，核对端口、货舱筛选和剩余空间。

### 使用提示

想让玻璃挡住电线，同时让干板墙后的电线保持可见，可在「生活质量 → 画面 → 墙板遮挡管线」里只勾选「玻璃背景墙」。干板墙和变温板分别有自己的开关。打开电力、自动化、气体、液体或运输概览，就能看到对应管线。贴纸和充电中的电弧蛞蝓仍然可见。

开启「生活质量 → 通用 → 一次挖掉地块和背景墙」后，在挖掘工具中同时勾选格子和天然背景墙，一次框选就能标记同格的两层。只选一层时仍按原版处理，不会拆除人造墙。以上开关默认关闭，保存设置并重启游戏后生效。

读档后，停在轨道上的货物如果盖住了格栅或建筑，可开启「生活质量 → 概览 → 修复轨道货物穿墙显示」。保存设置并重启游戏，读档时就会恢复原来的遮挡，暂停时也生效。无需打开出口，定时放行和运输概览照常工作。此项默认关闭。

启用「眼冒金星！」后，「生活质量 → 耕牧 → 变异种子」下方有两个独立选项。打开「恢复旺盛作物原色」可去掉旺盛给收获部位加的染色。「旺盛变异特效」可用左右箭头切换原版、琥珀改色、蜜桃星芒、青桃星芒、桃花瓣和轻烟。青桃星芒沿用蜜桃星芒的动作，粒子为嫩绿色。点击图片按钮会播放幼苗、成株和密植的动态示例，点击画面放大后仍会显示效果名称。两项默认沿用原版，保存后重启游戏生效。

第 29、41、47～52 项需要「眼冒金星！」，第 37 项需要启用辐射机制。第 46 项供本体玩家使用。

已启用 Smart Drag Tool 时，框选功能由它接管。卸载模组前，请先完成或取消自然建造和自然植株的蓝图并保存游戏。

在「规则调整 → 畜牧」里点开动物名称，就能调整成年动物的食量和适用的转化率。多种食物用量不同的，按各自原版用量缩放。只有一种后代的动物不显示几率滑条。调整其中一种蛋或海牛的初始几率后，其他候选按剩余比例分配，合计 100%。点击几率旁的还原标记可重置整组几率。已有个体的已保存几率不重置，食物和环境仍会影响后续几率。

双击带开关的功能行即可切换，直接点开关一次也行。分组标题仍然单击展开或收起。「模组设置 → 双击间隔」默认 300 毫秒，可调至 150～600 毫秒。

## 安装和设置

1. 在 Steam 创意工坊订阅，或手动安装 GitHub 发布包。手动安装时请退出游戏，把压缩包里的 `OxygenOptional` 文件夹放到文档下的 `Klei/OxygenNotIncluded/mods/Local` 目录。相同模组 ID 只启用一份。
2. 在游戏的模组列表里启用“更顺手的缺氧”，重启游戏后点击该行的“选项”。
3. 输入关键词搜索设置，或点击“查看详细”了解效果。还原和重置只修改草稿。点击“保存设置”写入，点击“取消”放弃未保存的修改。大部分选项在重启后生效。

自然植株、坠落物补挖和神经振荡选择都可以独立使用。与 Wild Planting 一起启用时会出现两个种植入口。已启用 Falling Sand 时补挖由它处理。与 ChooseNeuralVacillator 一起使用时沿用它的选择窗口。

<details>
<summary>设置用法与模组兼容性</summary>

### 菜单与图例

设置页默认跟随游戏语言，也可以固定为简体中文或 English。两个板块均可选择是否允许同时展开多组、进入分类时是否展开首组，以及展开时是否播放动画。

「生活质量」里，标题和说明保持常规字色。右侧状态和组内修改数用绿色标出与默认值不同的设置，滑块表示实际开关状态。查看未保存的修改时，琥珀色表示与上次保存的差异。

点击示例图片可以放大，按 Esc 返回。查看「光线修改」示例时，点「采用数值」可将选中的效果写入草稿。

### 常见问题

- **旧版收藏超过 10 个怎么办？** 超出的收藏仍会保留。选中一项点「移除」，后面的可用建筑会按顺序补位。
- **如何区分自然土块和自然背景墙？** 在「基地」菜单找砂岩图标。右上角带砖块的是自然土块，带干板墙的是自然背景墙。两种蓝图分别记住当次使用的材料用量，直到退出游戏。已下单的工地会按原用量继续收料。
- **在哪里找批量隐藏图标需要的模组？** 在「通用 → 批量隐藏图标」中点击两个白色模组名，就能打开对应的 Steam 创意工坊页面。
- **液体外观为什么没有变化？** 先确认使用 Moono 和支持的图形接口启动，在「选择液体」中勾选想切换的液体。如果其他模组已接管水面网格或着色器，游戏会保留对方的效果。高分辨率下新旧液体相邻可能增加绘制开销，可选「跟随最新」降低开销。

### 框选辅助

在「生活质量 → 通用 → 框选辅助」中调整，或直接搜索「框选辅助」。

- 拖动挖掘、拆除、取消等矩形选框时，默认让尺寸读数留在屏幕内。数字沿用游戏计算的宽、高和覆盖格数。即使选框里只有几个待建蓝图，也会显示整个矩形的格数。
- 「显示可用房间面积」默认关闭。开启后，鼠标旁的工具提示会在「拖动 / 取消」下方用绿色显示 `「可用房间面积 92 格」`。这行字随原版提示一起显示或隐藏。点「查看详细」可看图例。
- 规划畜舍或农场时，框选 16×6 格，扣除一扇占两格的门、一块普通砖和一块网格砖，剩余 92 格。开门仍占格，实心地形也要扣除。梯子、种植箱和未建蓝图下的空格仍计入。遇到迷雾只计已探明部分，跨房间会合计框内格数。请用房间概览确认封闭情况与房间类型。
- 选框保留各工具原色，也可以点选色块或输入六位 RGB 色码，例如 `#36D5BB`。点「原版」只还原选框颜色。中央尺寸和总格数默认跟随选框变色，字号可调至 75%～200%。打开「锁定文字颜色」后默认白色，可另选色块或输入色码。关闭锁定时保留上次的颜色。鼠标旁的面积仍为绿色。
- 贴边自动移镜默认关闭。开启后，按住鼠标拖向边缘会逐渐加速，松手或取消后停止。触发范围为屏幕宽高的 1%～10%，默认 3%。速度以原版键盘移镜为基准，范围 25%～200%，默认 100%。
- 保存并重启游戏后生效。若已加载 Smart Drag Tool，本组功能会自动让位。第三方模组自带的拖拽工具仍由各自模组控制。

</details>

[反馈 Bug](https://github.com/Sul-0v0/BetterONI/issues/new?template=bug_report.md) · [查看已有问题](https://github.com/Sul-0v0/BetterONI/issues)

<details>
<summary>开发、构建与离线检查</summary>

## 换台电脑继续开发

设置窗口使用对外版本 **v1.0**，游戏读取的内部构建版本为 **1.8.0**。模组 ID 为 `Hj341.OxygenOptional`，使用游戏构建号 **766861** 的程序集编译。升级后可沿用现有设置。

准备 Windows x64、Git、PowerShell 7.4 或更新版本、.NET Framework 4.x 的 C# 编译器以及本机安装的《缺氧》。在 PowerShell 中克隆仓库，把游戏目录改成本机实际路径。

```powershell
git clone https://github.com/Sul-0v0/BetterONI.git
Set-Location BetterONI
$game = 'E:\Steam\steamapps\common\OxygenNotIncluded'
./独立重建.ps1 -Game $game
```

脚本从游戏的 `OxygenNotIncluded_Data/Managed` 读取程序集，编译模组、运行 15 组测试，再按内部版本号打包到 `发布` 目录。它不会自动安装或启动游戏。重新编译产生的时间戳和模块标识可能使文件校验值与下载包不同。

- **修改代码** 进入 [src](src) 编辑。只编译时执行 `./build.ps1 -Game $game`。将输出的 `package/OxygenOptional` 文件夹放到本地模组目录即可试用。
- **维护资源** 三枚图标的 SVG、PNG 和重绘脚本均在 [assets/Colony](assets/Colony)。拼音字表已内嵌，日常编译无需 Node.js。如需更新字表，在根目录安装 `pinyin-pro@3.26.0` 后运行 `node ./work/integration/lexicon.cjs "$game"`。
- **发布更新** 在 [mod_info.yaml](package/OxygenOptional/mod_info.yaml) 修改内部版本号，在 [SectionView.cs](src/SectionView.cs) 更新对外版本，保留 [mod.yaml](package/OxygenOptional/mod.yaml) 中的 `staticID`。重建并实机验证后，使用构建版本号命名 GitHub 安装包和标签，更新日志、下载链接和校验值，提交并推送源码，再创建 GitHub Release，附上验证过的 ZIP。

换机前请把需要保留的改动提交并推送到 GitHub。下载玩家安装包只能安装模组。游戏、个人存档、偏好设置和其他模组需单独管理。

## 离线检查

构建完成后，可在同一终端里运行以下检查。每个测试使用独立的 PowerShell 进程，不启动游戏。

```powershell
pwsh -NoProfile -File ./tests/SettingsTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/InteractionTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/NavigationTests.ps1
pwsh -NoProfile -File ./tests/SearchTests.ps1
pwsh -NoProfile -File ./tests/MiningTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/PressureOutlineTests.ps1
```

另可运行 `./tests/planting/Check.ps1` 检查种植、补挖和神经振荡的程序集引用及轮询行为。脚本会尝试查找本机 Moono 附带的 Mono.Cecil，也可以使用 `-Cecil` 指定 `Mono.Cecil.dll` 路径。

[性能回归检查](tests/performance)使用模拟场景对照代码行为和内存分配。结果不能直接换算成游戏帧率。液体测试默认与 [1.6.1 的源码](https://github.com/Sul-0v0/BetterONI/commit/503bbf2f7a571b6c1d90cb728428cdbe8203196e) 逐帧对照。没有 Git 历史时会核对固定校验值，也可用 `-Baseline` 指定该版源码根目录。重量检查需要本机已安装 Better Info Cards，可用 `-Mods` 指定包含 `1960947963` 子目录的 Steam 模组目录。

```powershell
pwsh -NoProfile -File ./tests/performance/Liquid.ps1
pwsh -NoProfile -File ./tests/performance/Overlay.ps1
pwsh -NoProfile -File ./tests/performance/LogisticsTests.ps1
pwsh -NoProfile -File ./tests/performance/LogisticsIL.ps1 -Game $game
pwsh -NoProfile -File ./tests/performance/Compatibility.ps1 -Game $game
pwsh -NoProfile -File ./tests/performance/WeightsTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/performance/CompostTests.ps1
pwsh -NoProfile -File ./tests/performance/Panels.ps1
pwsh -NoProfile -File ./tests/performance/Drag.ps1
pwsh -NoProfile -File ./tests/performance/DragRooms.ps1
```

</details>

## 反馈问题

欢迎通过 [GitHub Issues](https://github.com/Sul-0v0/BetterONI/issues) 提交问题。请附上游戏版本、启用的 DLC、相关设置和复现步骤。截图或日志中的账号和个人路径请先遮挡。

拼音搜索所用字表由 pinyin-pro 3.26.0 辅助生成，相关许可见 [LICENSE-pinyin-pro.txt](LICENSE-pinyin-pro.txt)。
