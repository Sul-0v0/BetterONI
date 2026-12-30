# BetterONI · 更顺手的缺氧

《缺氧》（Oxygen Not Included）模组，把常用操作和数值调整集中在模组选项里。可以只开启自己需要的功能。

当前源码为 **1.5.1**，模组 ID 为 `Hj341.OxygenOptional`。本版使用游戏构建号 **766861** 的程序集编译，已在本体和全 DLC 配置下检查设置菜单。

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
| 数值更改 | 按分类调整发电、储存、温控、运输、种植和生产等数值。 |

“通用”位于分类首位。取消和拆除工具沿用原版筛选。旧设置里的快捷切换开关会被忽略，下次主动保存后清除。

## 安装和设置

1. 从下方的构建步骤生成安装包。退出游戏，把压缩包里的 `OxygenOptional` 文件夹放到游戏的 `Klei/OxygenNotIncluded/mods/Local` 目录。相同模组 ID 只启用一份。
2. 在游戏的模组列表里启用“更顺手的缺氧”，重启游戏后点击该行的“选项”。
3. 输入关键词搜索设置，或点击“查看示意”了解效果。还原和重置只修改草稿。点击“保存设置”写入，点击“取消”放弃未保存的修改。大部分选项在重启后生效。

**自然植株**开启后，在耕牧菜单点毛刺花图标，选择种子或果实，再放置蓝图。复制人送达材料后直接种植。卸载模组前，请先完成或取消未完成的自然植株订单并保存游戏。

自然植株、坠落物补挖和神经振荡选择都可以独立使用。与 Wild Planting 一起启用时会出现两个种植入口。已启用 Falling Sand 时补挖由它处理。与 ChooseNeuralVacillator 一起使用时沿用它的选择窗口。

## 从源码构建

需要 Windows、PowerShell 7.4 或更新版本、.NET Framework 4.x 的 C# 编译器以及本机安装的《缺氧》。在仓库根目录执行以下命令，把游戏目录改成本机实际路径。

```powershell
$game = 'E:\Steam\steamapps\common\OxygenNotIncluded'
./build.ps1 -Game $game
./package.ps1
```

构建脚本从游戏的 `OxygenNotIncluded_Data/Managed` 读取程序集。输出目录为 `package/OxygenOptional`。打包脚本会在 `发布` 目录生成包含两个 YAML 和模组 DLL 的 ZIP。仓库不附带游戏程序集、存档或其他模组。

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

## 反馈问题

欢迎通过 [GitHub Issues](https://github.com/Sul-0v0/BetterONI/issues) 提交问题。请附上游戏版本、启用的 DLC、相关设置和复现步骤。截图或日志中的账号和个人路径请先遮挡。

拼音搜索所用字表由 pinyin-pro 3.26.0 辅助生成，相关许可见 [LICENSE-pinyin-pro.txt](LICENSE-pinyin-pro.txt)。
