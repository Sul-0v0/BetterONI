# BetterONI · 更顺手的缺氧

[下载安装包 v1.5.2](https://github.com/Sul-0v0/BetterONI/releases/download/v1.5.2/OxygenOptional-v1.5.2.zip) · [所有版本](https://github.com/Sul-0v0/BetterONI/releases) · [更新日志](CHANGELOG.md) · [SHA-256 校验](docs/SHA256SUMS.txt)

《缺氧》（Oxygen Not Included）模组，把常用操作和数值调整集中在模组选项里。可以只开启自己需要的功能。

当前版本为 **1.5.2**，模组 ID 为 `Hj341.OxygenOptional`，使用游戏构建号 **766861** 的程序集编译。升级后可沿用现有设置。

[反馈 Bug](https://github.com/Sul-0v0/BetterONI/issues/new?template=bug_report.md) · [查看已有问题](https://github.com/Sul-0v0/BetterONI/issues)

## 常用功能

| 设置位置 | 可以做什么 |
| --- | --- |
| 生活质量 → 通用 | 记住默认建材和建筑外观，按拼音或别名搜索建筑，批量清空液瓶，在沙、雪等方块坠落后按原优先级补挖。 |
| 生活质量 → 画面 | 调整夜间亮度、灯具眩光和镜头返回，选择每种液体的外观，给按件计数的物品补充重量。 |
| 生活质量 → 生产 | 在农业站、电控站安排微肥和微芯片订单，并核对可用库存。 |
| 生活质量 → 耕牧 | 选择自然植株、调整变异种子收获、按种类持续堆肥。 |
| 生活质量 → 复制人 | 设置空闲走动与归还气压服的等待时间，调整人员面板，在神经振荡完成后暂停并选择特质。 |
| 生活质量 → 概览、航天 | 查看房间类型变化原因和轨道运输方向，设置通知、星图与返航安排。 |
| 数值更改 | 按分类调整发电、储存、温控、运输、种植和生产等数值。点击参数下方的原版值或默认值，即可单独还原该项并取消勾选。 |

“通用”位于分类首位。取消和拆除工具沿用原版筛选。旧设置里的快捷切换开关会被忽略，下次主动保存后清除。

## 安装和设置

1. 下载 **OxygenOptional-v1.5.2.zip**。退出游戏，把压缩包里的 `OxygenOptional` 文件夹放到文档下的 `Klei/OxygenNotIncluded/mods/Local` 目录。相同模组 ID 只启用一份。
2. 在游戏的模组列表里启用“更顺手的缺氧”，重启游戏后点击该行的“选项”。
3. 输入关键词搜索设置，或点击“查看示意”了解效果。还原和重置只修改草稿。点击“保存设置”写入，点击“取消”放弃未保存的修改。大部分选项在重启后生效。

**自然植株**开启后，在耕牧菜单点毛刺花图标，选择种子或果实，再放置蓝图。复制人送达材料后直接种植。卸载模组前，请先完成或取消未完成的自然植株订单并保存游戏。

自然植株、坠落物补挖和神经振荡选择都可以独立使用。与 Wild Planting 一起启用时会出现两个种植入口。已启用 Falling Sand 时补挖由它处理。与 ChooseNeuralVacillator 一起使用时沿用它的选择窗口。

## 换台电脑继续开发

准备 Windows x64、Git、PowerShell 7.4 或更新版本、.NET Framework 4.x 的 C# 编译器以及本机安装的《缺氧》。在 PowerShell 中克隆仓库，把游戏目录改成本机实际路径。

```powershell
git clone https://github.com/Sul-0v0/BetterONI.git
Set-Location BetterONI
$game = 'E:\Steam\steamapps\common\OxygenNotIncluded'
./独立重建.ps1 -Game $game
```

脚本从游戏的 `OxygenNotIncluded_Data/Managed` 读取程序集，编译模组、运行五组测试，再打包到 `发布` 目录。它不会自动安装或启动游戏。重新编译产生的时间戳和模块标识可能使文件校验值与下载包不同。

- **修改代码** 进入 [src](src) 编辑。只编译时执行 `./build.ps1 -Game $game`。将输出的 `package/OxygenOptional` 文件夹放到本地模组目录即可试用。
- **维护资源** 三枚图标的 SVG、PNG 和重绘脚本均在 [assets/Colony](assets/Colony)。拼音字表已内嵌，日常编译无需 Node.js。如需更新字表，在根目录安装 `pinyin-pro@3.26.0` 后运行 `node ./work/integration/lexicon.cjs "$game"`。
- **发布更新** 在 [mod_info.yaml](package/OxygenOptional/mod_info.yaml) 修改版本号，保留 [mod.yaml](package/OxygenOptional/mod.yaml) 中的 `staticID`。重建并实机验证后，更新日志和安装包校验值，提交并推送源码，再以同名版本标签创建 GitHub Release，附上验证过的 ZIP。

换机前请把需要保留的改动提交并推送到 GitHub。下载玩家安装包只能安装模组。游戏、个人存档、偏好设置和其他模组需单独管理。

## 离线检查

构建完成后，可在同一终端里运行以下检查。每个测试使用独立的 PowerShell 进程，不启动游戏。

```powershell
pwsh -NoProfile -File ./tests/SettingsTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/InteractionTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/NavigationTests.ps1
pwsh -NoProfile -File ./tests/SearchTests.ps1
pwsh -NoProfile -File ./tests/MiningTests.ps1 -Game $game
```

另可运行 `./tests/planting/Check.ps1` 检查种植、补挖和神经振荡的程序集引用及轮询行为。脚本会尝试查找本机 Moono 附带的 Mono.Cecil，也可以使用 `-Cecil` 指定 `Mono.Cecil.dll` 路径。

[性能回归检查](tests/performance)使用模拟场景对照代码行为和内存分配。结果不能直接换算成游戏帧率。液体对照默认从 Git 历史读取 v1.5.1，只有源码压缩包时可用 `-Baseline` 指定解压后的 v1.5.1 源码根目录。重量检查需要本机已安装 Better Info Cards，可用 `-Mods` 指定包含 `1960947963` 子目录的 Steam 模组目录。

```powershell
pwsh -NoProfile -File ./tests/performance/Liquid.ps1
pwsh -NoProfile -File ./tests/performance/WeightsTests.ps1 -Game $game
pwsh -NoProfile -File ./tests/performance/CompostTests.ps1
pwsh -NoProfile -File ./tests/performance/Panels.ps1
```

## 反馈问题

欢迎通过 [GitHub Issues](https://github.com/Sul-0v0/BetterONI/issues) 提交问题。请附上游戏版本、启用的 DLC、相关设置和复现步骤。截图或日志中的账号和个人路径请先遮挡。

拼音搜索所用字表由 pinyin-pro 3.26.0 辅助生成，相关许可见 [LICENSE-pinyin-pro.txt](LICENSE-pinyin-pro.txt)。
