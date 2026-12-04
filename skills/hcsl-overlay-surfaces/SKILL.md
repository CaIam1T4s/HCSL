---
name: hcsl-overlay-surfaces
description: Keep HCSL floating layers consistent — overlays and pop-ups use the 80% material opacity, dialogs blur what is behind them, and glass materials stay exempt. Use when adding or reviewing a dialog, drawer, popover, menu, toast, tooltip or any other floating surface in HCSL.Host or HCSL.Client, or when a surface looks too solid, too transparent, or appears without the backdrop blur.
---

# 浮层与弹出界面

本技能约束 HCSL 中所有**浮层/弹出界面**的材质不透明度与弹窗背景模糊。规则由产品负责人在实现过程中确认，仓库里此前只在会话记录中存在，这里固定下来。

适用范围：`HCSL.Host` 与 `HCSL.Client` 里的所有 Dialog、Drawer、Popover、Menu、Toast、Tooltip，以及自绘的浮层容器（`Border.dialog-overlay` / `Border.dialog-surface`）。

## 规则

1. **浮层一律 80% 不透明度**（`0.8` alpha，等价 alpha 通道 `0xCC`）。
2. **弹窗出现时模糊背后的内容**，关闭后恢复；模糊半径用 Arc 的 `BackdropBlurDialog` token，不自选数值。
3. **玻璃材质不受规则 1 约束**：`arc:GlassCard`、`arc:GlassMenu`、`arc:GlassPane` 这类玻璃控件保持自身材质，不要再叠 0.8。
4. **只让"材质"半透明**：前景文字、图标、阴影层、遮罩（scrim）保持各自不透明度。不要给浮层子控件设 `Opacity`，也不要在模板根上设 `Opacity`（那会把文字一起淡化）。
5. **`Primary` 按钮用主题强调色**：浮层里的主操作必须是 `Variant="Primary"`，背景取 `{arc:ArcDesignTokenResource Accent}`、文字取 `{arc:ArcDesignTokenResource AccentForeground}`（即主题强调色），不要用中性色或白色填充。次操作保持 `Secondary`，其余 `Ghost`。
6. **浮层按钮尺寸统一**：同一个页脚里的按钮使用相同 `Size`/高度（服务端对话框的 `arc|Button` + `[Variant=Primary]` 样式就是基准），不要一边 32 px 一边 44 px。
7. **页面样式不得泄漏进浮层**：页面级 `arc|Button` 紧凑尺寸样式只服务页面工具栏；浮层按钮的尺寸与配色由共享样式（`Controls.axaml`）统一决定。

## 实现位置（不要另起一套）

| 规则 | 位置 | 现状 |
|---|---|---|
| 80% 材质颜色 | `src/HCSL.UI.Shared/Styles/Themes/ThemeCatalog.cs:51` → `FloatingSurfaceBackground` = `palette.Raised` + alpha `0.8` | 单一来源，随浅/深主题切换 |
| 浮层材质绑定 | `src/HCSL.UI.Shared/Styles/Controls.axaml:221-223`：选择器覆盖 Arc 的 DialogSurface / DrawerSurface / PopoverSurface / MenuSurface / Toast / Tooltip（均带 `arc` 前缀），统一 `Background={DynamicResource FloatingSurfaceBackground}` | 新浮层只要用这些 Arc surface 类型就自动合规 |
| 自绘浮层表面 | `src/HCSL.UI.Shared/Styles/Controls.axaml:285-289` → `Border.dialog-surface` 同上；`217-219` → `Border.dialog-overlay` 用 `Scrim` token | `MainWindow.axaml:67`、`PlayerWindow.axaml:62-64` 使用 |
| 弹窗背景模糊 | `src/HCSL.UI.Shared/Styles/Controls.axaml:42-44`：Arc 的 Dialog → `BackdropBlur={arc:ArcDesignTokenResource BackdropBlurDialog}`；`45-50`：`modal-open` 时对 `Border#PART_Root`、`Grid.modal-background`、TitleBar 施加 `BlurEffect` | `WindowModalLayer.cs:17` 负责切换 `modal-open` 类 |
| 其他已知浮层 | `Controls.axaml:68`（`Popover.launch-configuration`）、`273`（`ArcWindow.download-error`） | 同样绑定 `FloatingSurfaceBackground` |

## 新增一个浮层时

1. 优先用 Arc 的浮层组件：Dialog、Drawer、Popover、Menu、Toast、Tooltip（XAML 里一律带 `arc:` 前缀）。它们的 surface 背景已由共享样式统一成 80%，**页面里不要再写 `Opacity` 或背景色**。
2. 必须是自绘容器时，加 `Classes="dialog-overlay"`（遮罩）与 `Classes="dialog-surface"`（面板），让共享样式接管；把类写进 `Controls.axaml`，不要在 HOST/CLIENT 各复制一份。
3. 需要弹窗模糊：用 Arc 的 Dialog（自动带 `BackdropBlur`）；自绘弹层要给宿主窗口置 `modal-open`（`WindowModalLayer.IsOpen`）才会套用模糊，不要自己在 `Border` 上写 `BlurEffect`。
4. 玻璃控件（`arc:GlassCard` 等）**不要**再加 0.8 材质，也不要排除在"背景模糊"之外——它属于浮层内容，弹窗模糊照常生效。

## 消息与提示

所有用户可见的临时消息（操作结果、失败原因、状态变化、导出结果、连接异常）一律走 **ToastStack**，并且 **3 秒后自动消失**：

- 使用窗口自带的 `arc:ToastStack`，一次显示多条、按顺序排队；不要新建自定义提示条、不要在日志或页面正文里打印宿主消息。
- `ToastStack.Duration` 设为 `TimeSpan.FromSeconds(3)`；单条 `ToastOptions.Duration` 只在“必须停留更久”时有理由覆盖，并在代码注释里说明原因。
- 成功 → `Success`，进行中/中性说明 → `Info`，可继续但需注意 → `Warning`，失败 → `Error`；标题一句话，第二行补充细节，不要用感叹号。
- 持久化的问题不要用 Toast（会消失）；需要用状态徽标或页面内说明表达。
- Toast 属于浮层，自动套用 80% 材质规则，不要在页面里再设背景或透明度。

## 禁止

- 在页面或控件里写 `0.8` / `#CC......` / `Opacity="0.8"` 来表达浮层透明度（必须走 `FloatingSurfaceBackground`）。
- 给浮层模板根或子控件设 `Opacity` 来"变暗/半透明"（会把文字和图标一起淡化，违反规则 4）。
- 手写 `BlurEffect` 代替 `arc|Dialog` 的 `BackdropBlur` 与 `modal-open` 机制，或自选模糊半径。
- 给玻璃材质再叠一层 80% 材质，或把玻璃控件排除在模糊之外。
- 只改 Host 或只改 Client；两者共用 `src/HCSL.UI.Shared`，样式改动必须在共享层完成。

## 验证

1. 构建受影响项目：`dotnet build src/HCSL.Host --no-restore`（改 Client 时同理）。
2. 运行时用 Spyglass 读实际值（Debug 构建 + `UseSpyglass()`）：
   - 浮层表面：`spyglass_element_properties` 查 `Background`，应为 `#cc……`（alpha `0xCC` = 80%），来源 `DynamicResource FloatingSurfaceBackground`；
   - 弹窗：`spyglass_element_properties` 查 Dialog 的 `BackdropBlur`，应等于 `BackdropBlurDialog` token 而不是 `0`；
   - 遮罩：`Border.dialog-overlay` 的 `Background` 应为 `Scrim` token，且不受 80% 影响。
3. 浅色、深色、至少两种强调色下各看一次；玻璃控件在浮层内应保持原材质。
4. 关闭弹窗后确认窗口 `modal-open` 类被移除、模糊消失（`spyglass_element_properties` 查窗口 `Classes`）。

## 清单

- [ ] 所有临时消息都用 `ToastStack` 且 3 秒消失，没有用正文文本或自定义提示条代替。
- [ ] 新增/改动的浮层是 Arc 浮层组件（Dialog / Drawer / Popover / Menu / Toast / Tooltip），或使用了 `dialog-overlay` / `dialog-surface` 类。
- [ ] 没有任何页面级 `0.8`、`#CC……`、浮层 `Opacity` 设置。
- [ ] 前景文字、图标、阴影、scrim 的不透明度未被连带修改。
- [ ] 弹窗走 `BackdropBlur` + `modal-open`，没有手写 `BlurEffect`。
- [ ] 玻璃材质没有被叠加 80% 材质，也没有被排除在模糊之外。
- [ ] 样式只改在 `src/HCSL.UI.Shared`，HOST/CLIENT 没有各自的副本。
