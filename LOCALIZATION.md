# 汉化是怎么做的（技术说明）

本分支不重编译源码，只改二进制里的字符串字面量。原因与做法如下。

## 为什么不是源码重编译

上游的发布包与仓库并不对应：

- `1.7.2-debugging` 这个 tag 的源码编译出来的程序集，比实际发布的 DLL 少 286 条字符串；
  发布包里有的功能（陷阱回收日志、掉落容器重生、工作台诊断）在 tag 源码里根本不存在。
- 按 tag 重编译会得到一个"看起来像 1.7.2、实际是另一个版本"的程序集，配置项、行为都会漂移。

所以本分支以**已发布的 `amione.DarkwoodCustomizer.dll`（v1.7.2）**为输入，用 Mono.Cecil 逐条替换 `ldstr` 操作数。
IL、方法体、Harmony patch、元数据、类型结构全部不动，只换字符串常量。

## 目录

```
localization/
  translations.tsv        原文<TAB>译文，829 条
  sections.txt / keys.txt 上游的配置分区名与键名（用于区分"键"和"说明"）
  patcher/                zhpatch：dump 列字面量 / apply 打补丁 / cfg 译配置文件
  lib/Mono.Cecil.dll      打补丁用的 Cecil
  apply-zh.ps1            一步到位：备份、补 DLL、补 cfg、写回
  package-release.ps1     打发布包（与上游同名 DarkwoodCustomizer.zip，只含 DLL）
dist/                  成品 DLL 与已译好的 cfg
```

## 必须保持英文的字符串

被代码当成标识符读回来的不能译，`translations.tsv` 里也没有它们：

| 字符串 | 用途 |
| --- | --- |
| `damage` `requirements` `items` 等 | 自定义 JSON 的属性名，译文会找不到字段 |
| `Empty` | 战利品 JSON 的空位哨兵值，写读两侧都会比较 |
| `Close` | `transform.Find("Close")` 查找的 GameObject 名 |
| `Items` | `Language.Get(key, "Items")` 的语言表名 |
| `[Items]` `[MISC]` | 旧配置迁移时的标记，需与老 cfg 字面相同 |
| `F0` `box` `?` `X` | 格式串、GUIStyle 名、按钮字符 |
| 物品 / 角色 / 预制体 ID | 资源路径 |

注：配置**分区名** `Items` 也保持英文（同一字符串兼任语言表名）；其余分区都是中文。

## 维护

- 新增或修改译文：直接编辑 `translations.tsv`，`\n` 表示换行、`\\` 表示反斜杠。
- 上游改文案：`apply-zh.ps1` 结尾的 `UNUSED` 就是失配项，配上新原文即可；
  同一行若被上游删掉，也可安全保留（会继续报 UNUSED，便于清理）。
- `zhpatch apply` 校验通过时 `unused=0`；有未命中会返回非 0 退出码。
- 想核对某条字面量出现在哪：`dotnet run --project localization/patcher -- dump <dll> out.tsv`。

## 质量检查清单

打补丁后发布前，逐项确认：

1. `apply-zh.ps1` 输出 `unused=0`，且 `cfg` 模式 `unmapped=0`。
2. `package-release.ps1 -UpstreamDll <同版本上游 DLL>` 哈希校验通过（拒绝旧成品）。
3. 原目录里的 DLL / cfg 备份仍在，取值未被改动（只改键名与注释）。
4. 进游戏逐窗口目检：主设置、物品生成器、敌人生成器、效果管理器、自定义数据、界面管理器、背包编辑器。
5. 中文有字形（无豆腐块）、长说明按 CJK 规则换行、窄按钮不截字。
6. 保存设置后重启，确认取值与键名仍正确对应、没有回默认。

## 界面几个取舍

- 效果管理器行内三个 24px 宽窄列用单字「时 / 强 / 隔」，两字会裁切；完整说法在旁边的 `?` 里。
- 关闭按钮沿用 `X`，`?` 沿用 `?`。
- 属性列表里的字段名保留 JSON 原名，方便对照自定义 JSON。
