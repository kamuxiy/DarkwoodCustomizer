# DarkwoodCustomizer — 简体中文汉化版

这是 [xamionex/DarkwoodCustomizer](https://github.com/xamionex/DarkwoodCustomizer) 的**非官方简体中文汉化分支**。
原模组的功能、代码与版权全部属于原作者 **amione**；本分支只做一件事：把模组自带的游戏内设置界面译成中文。

> 上游是英文项目，本分支的 README、配置、界面均为中文，二者内容不同。装机前请看下面的「与上游的区别」。

## 与上游的区别

| 项目 | 上游 | 本分支 |
| --- | --- | --- |
| 插件内置 UI | 英文 | 简体中文（窗口、页签、按钮、状态提示、说明全部） |
| 配置项与说明 | 英文 | 中文键名与中文注释 |
| 功能 / 版本号 / GUID | — | 与上游 **1.7.2** 完全一致，不改逻辑，不改存档 |
| 安装产物 | 官方发布包 | `dist/` 内的 DLL，另附一份已译好的 cfg |
| 仓库内容 | 源码为主 | 额外提供 `localization/` 汉化工具与译文表 |

译文里的**标识符保持英文**（JSON 属性名、物品/预制体 ID、语言表名 `Items`、`GameObject` 名 `Close`、哨兵值 `Empty`），因为它们会被代码读回来当键用。

## 版本对应

- 上游版本：**1.7.2**（Nexus / GitHub release `1.7.2-debugging` 的同一份二进制）
- 插件版本号、GUID、程序集名均未改动，与官方版可互换，存档与配置通用

## 安装

推荐直接用 [Releases](https://github.com/kamuxiy/DarkwoodCustomizer/releases) 里对应版本的 `DarkwoodCustomizer.zip`（压缩包内就是插件 DLL，和上游发布包格式一致）：

1. 先按上游方式装好 BepInEx 与模组本体，并至少运行过一次游戏（让 `BepInEx/config/amione.DarkwoodCustomizer.cfg` 生成）。
2. **退出游戏**。
3. 把压缩包里的 `amione.DarkwoodCustomizer.dll` 解压覆盖到 `BepInEx/plugins/`。
4. 配置文件二选一：
   - 用 `dist/amione.DarkwoodCustomizer.cfg` 覆盖到 `BepInEx/config/`（键名说明是中文，但**会把取值重置为默认**），或
   - 跑 `localization/apply-zh.ps1`（推荐，已经调过设置的人用这个，只改键名和注释，**取值一条不动**）。

进游戏按 `F2` 打开设置界面。

发布包只含 DLL、不含 cfg，这一点和上游一致：cfg 缺失时会自动生成，直接塞一份反而会覆盖玩家自己的设置。

## 上游更新后怎么办

汉化是打在二进制上的，上游出新版后中文会被覆盖。重新汉化：

```powershell
cd localization
.\apply-zh.ps1 -DllPath "…\BepInEx\plugins\amione.DarkwoodCustomizer.dll"
```

脚本会先编译补丁工具，再逐条替换字符串，遇到上游改过的文案会在结尾列出 `UNUSED`，按提示改 `translations.tsv` 即可。

## 发布新版本

每个版本都随包提供现成 DLL（`DarkwoodCustomizer.zip`，与上游同名同结构），步骤：

1. 下载上游对应版本的 release DLL。
2. `cd localization && .\apply-zh.ps1 -DllPath <上游 DLL 路径> -ConfigPath <对应 cfg>` 产出汉化 DLL，放进 `dist/`。
3. `.\package-release.ps1 -UpstreamDll <上游 DLL 路径>`：先按译文重打一遍并与 `dist/` 成品对比 SHA256，不一致就报错（防错发旧成品），通过后打出 zip 并打印 SHA256。
4. `gh release create v<上游版本>-zh-cn.N DarkwoodCustomizer.zip --title ... --notes ...`，把 SHA256 写进说明。
5. 同时提交 `dist/` 里的新成品与必要的译文补充。

## 已汉化范围

设置面板（分区页签、分组标题、按钮、状态栏、`?` 说明）、物品/角色/配方/随机背包/战利品属性说明、物品生成器、敌人生成器、效果管理器、自定义数据编辑器、界面管理器、背包编辑器、技能菜单状态文字，以及配置文件的键名与全部注释。

## 已知限制

- 汉化按 `1.7.2` 的文案制作；上游改文案后需补译，`apply-zh.ps1` 会报出未命中项。
- 只译界面与说明，不译游戏本身的文本、物品 ID。
- 上游发布包与仓库 tag 并不一致（见 [LOCALIZATION.md](LOCALIZATION.md)），所以无法保证"源码重编译"的结果等同于发布包，本分支选择直接补二进制。

## 反馈

只针对汉化问题（错字、漏译、截断、键名不一致）在本仓库提 issue。功能 bug 请先确认官方版是否同样存在，再到[上游仓库](https://github.com/xamionex/DarkwoodCustomizer)反馈。

## 致谢与许可

- 原作者：[xamione](https://github.com/xamionex)，模组与全部代码
- 许可证：沿用上游 [MIT](LICENSE)，版权声明归原作者，汉化部分同样以 MIT 发布

上游 Wiki、说明与安装指南：<https://github.com/xamionex/DarkwoodCustomizer/wiki>
