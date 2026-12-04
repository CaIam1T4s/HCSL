---
name: cs2-project-architecture
description: Maintain this repository's CS2 launcher architecture, directory layout, project dependencies, and feature placement when implementing or refactoring the host, player client, TUI, daemon, or authorization plugin.
---

# CS2 项目架构

项目全名为 `Hello_Counter_Strike_Launcher`，简称 `HCSL`；模块目录、工程和命名空间统一使用 `HCSL` 前缀。

本技能记录本仓库已经确认的结构与产品边界。修改相关模块前按本技能定位代码；用户的新要求优先于这里的设计。不要把规划目录当作已实现功能。

## 当前状态与落地方式

- 实例/配置预设 JSON 持久化和 TUI CRUD 已接入本机 Daemon，详见 `docs/instance-storage.md`；Core 已有实际工程。Linux 离线运行部署已有实际服务和 CLI（docs/deployment/offline-deployment.md）；Daemon 单实例生命周期和 CLI 已实现；GUI/TUI 已订阅宿主状态并在顶栏显示实例/预设/宿主报告的状态与具体地图名（退出时可选停服），F5 启动与 F8 管理页内的启动/停服/恢复按钮已接入（确认框 + 宿主原码），日志页已接入（增量分页 + 跟随/暂停 + 截断提示，不在日志页时不发日志请求）；启动被 `HCSL-SERVER-DEPLOYMENT`/`HCSL-SERVER-STALE` 拒绝时提供一次确认的“重新部署并启动”（`ServerCommand.AutoDeploy`，宿主在同一会话租约内部署，不自动写盘），真实 CS2 尚未验收（docs/server-lifecycle.md）。本机连接地址已改为自动识别、只读展示：目录/快照可选 `ConnectionAddresses` 报告宿主活动网卡 IPv4，GUI/TUI 不再编辑接入模式与绑定地址；旧实例 `Network` 仅兼容保留，不作为开服网卡归属门槛，CS2 不再传 `-ip`，端口预检用通配地址；接入提供者已抽成 `IServerAccessProvider`（`src/HCSL.Application/Abstractions/ServerAccess.cs`，当前只有 `DirectAccessProvider`，选择点是 `AccessProviders.For`）。实例创建/编辑只写名称、端口，本机 IP 由宿主识别并只读显示，不探测公网或玩家可达性；实例导入与他人分享的实例包仍未接入。组网、房间邀请、续接、中继和通用代理已取消；后续玩家客户端只支持 IP/域名与端口直连、保存服务器列表和密码，输入仅作格式校验，不预先探测可达性。见 `docs/plans/network-access.md` 与 `plans/remove-overlay-ip-connect.md`。服务器绑定地址与玩家目标地址是不同职责；公网传输策略仍未实现，不要把绑定地址与 `+sv_lan`、`-insecure` 混为一谈。局域网可加入**尚未双机实测**，步骤见 `docs/acceptance/lan-join.md`，通过前不得声称已验证。实测约束：CS2（build 26445667）的 SDR 套接字绑 `0.0.0.0`（`ss` 报 `*:27015`），`-ip` 不限制监听范围，隔离只能靠防火墙；端口预检因此绑通配地址。
- 当前 `src/HCSL.Host`、`src/HCSL.Tui`、`src/HCSL.Core`、`src/HCSL.Application`、`src/HCSL.Infrastructure`、`src/HCSL.Contracts`、`src/HCSL.Frontend`、`src/HCSL.Daemon` 有实际 .NET 工程；另有 `build/HCSL.Dev`（`hcsl` 开发/验证命令行，见 `docs/dev-cli.md`）、`build/HCSL.WorkspaceCheck`、`build/HCSL.SteamCmdCheck` 验收入口、`build/HCSL.FakeSteamCmd` 测试夹具和 `tests/HCSL.IntegrationTests`、`tests/HCSL.SteamCmdTests`、`tests/HCSL.IpcTests`、`tests/HCSL.BootstrapTests`。其余目录是后续实现位置，通过 `.gitkeep` 保留。
- 宿主基础已实现本地目录初始化、稳定身份与管理租约，详见 `docs/workspace-foundation.md`；已有独立 SteamCMD 工具/登录探测入口（`docs/steamcmd-session.md`），已通过最小 Daemon/IPC 接入 GUI/TUI 下载中心，两端启动时自动连接或启动随附宿主（`docs/local-daemon-ui.md`）；CS2 全局安装/更新/校验已接入，见 `docs/cs2-installation.md`；Linux 离线部署、Daemon 单实例生命周期及 CLI 已实现；GUI/TUI 服务器控制接入中（顶栏状态、F5 启动/停服/恢复与日志页已完成；网络接入只有绑定地址与局域网模式）。
- 现有技术为 .NET 10、Avalonia、TKCode.Arc，具体依赖以项目文件为准。变更版本前核实兼容关系。
- Host 与 TUI 的 SteamCMD 工具及 CS2 基础安装任务已接入实际宿主；其他服务器功能仍为骨架。TUI 使用 Terminal.Gui 1.19.0；不因目录存在而自动实现玩家端或网络后端。
- 当前 `Host/Services` 暂存主题等 UI 服务，共享工程建立后再迁入 `UI.Shared`，不为整理目录破坏现有编译。
- 引入实际共享工程时添加 `.csproj` 和 solution 引用；公共编译选项归 `Directory.Build.props`，集中包版本归 `Directory.Packages.props`。这些文件按需要创建，迁移集中包管理时同步移除项目中的重复版本。

## 本机服主通用控制台

调试与验证优先走 `build/HCSL.Dev` 的 `hcsl status/plan/deploy/start/stop/exec/logs/doctor/plugins/gc`：自动解析工作区、实例与 RunId，复制模式自动探测，`HCSL-*` 错误码统一映射到下一步；`HCSL.DeploymentCheck`/`HCSL.ServerCheck` 保留给脚本与验收。GUI/TUI 的写入门禁只允许来自 Frontend 客户端（`CanWrite`/`CanEditX`），页面不得复制条件。

本机 ServerConsole IPC → ServerOperations → Runtime → gate → PTY；Core ServerConsoleRules 只校验单行传输、4096 字符/16384 UTF-8 字节和控制字符，不维护命令白名单，不逐条确认。exec、alias、命令链、换图、quit 交由 CS2 解析，不交给 OS Shell；不是沙箱，命令本身可能写文件。Runtime 从实际输出重置/重建地图就绪证据，不能凭输入猜测。GUI/TUI 默认内存历史 50 条（可关闭/清空），RunId 改变清除；输入 `> ` 标记经宿主脱敏仅显示在当前前端，未知安全显示时用占位。向上滚动自动停止跟随，稳定行锚点保持阅读，淘汰提示不弹窗。回执不表示引擎已经应用。gate 启动后须区分查询与 STOP，不能把任意输入当停服；EOF/宿主死亡仍清理控制组。回执区分 Written/Rejected/Unknown，Written 仅表示 PTY 写入，不代表执行成功。未知结果不自动重发，RunId 变化清除前端草稿与历史；停服不排在查询队列后。详见 `docs/server-console.md`，真实 CS2 尚需人工验收。

在线玩家名单是独立能力（`docs/player-roster.md`）：`status` 不打印 SteamID，因此名单分两个源——RCON `status` 负责“在场”（userid、BOT、地址、状态），服务器日志的 `Accepting Steam Net connection … steamid:<64>@ip:port` 与 `STEAM USERID validated` 行负责身份，宿主按地址优先、userid 兜底在内存中关联（有界 256、随 run 丢弃、不落盘）。RCON 客户端在 `Infrastructure/Server/RconClient.cs`，密码每次 run 随机生成、只存在宿主内存、不下发前端也不进日志；实测 CS2 把 RCON 监听在游戏端口的 LAN 地址（不可只绑回环）、应答为单包且不进控制台日志，所以轮询不污染日志，但安全边界等同“本机可信网络 + 防火墙”。Core `PlayerRosterRules` 跳过伪客户端行（`65535 [NoChan] … challenging`）、不把 `state` 当在场判据；出口是 `ServerAction.Players` + 快照可选 `PlayerRoster` + `hcsl players`。真实客户端进服已验证 SteamID 关联（MV-33），踢人走 `ServerKickRules` + `ServerAction.Kick`（先重读名单锁定 userid/SteamID，BOT 与已回收 userid 拒绝，回执只表示已写入）并已真实验证（MV-34）；注意 CS2 的 `kickid` 只接受 **userid**，传 SteamID64 会被引擎当作 userid 解析而失败，SteamID 仅作身份钉子；管理员写入与 GUI 页面尚未实现。

管理员名单（`docs/admins.md`）：按预设已启用脚本框架自动选择源（CounterStrikeSharp / Source2Mod / SwiftlyS2，互斥）。Core `AdminRules` 负责身份归一（SteamID64 / STEAM_X:Y:Z / [U:1:N]）、组/flag 校验、分页窗口与保守默认组；`AdminSourceCapabilities` 声明每个源的 Key/Fields/组布局/生效方式。Infrastructure `LocalAdminStore` 分发到 CSSharp（`admins.json`+`admin_groups.json`）或 `Source2ModAdminFile`（JSONC 的 `permissions.json`，SteamID key、`Groups`/`Permissions`/`Immunity` 同文件）或 `SwiftlyS2AdminFile`（预设 `framework-data/swiftlys2/configs/permissions.jsonc`，玩家→组数组、组→权限/父组，仅组无 flags；`Reload=Restart`，原生侧启动时读取），写入前要求哈希匹配（`HCSL-ADMIN-CONFLICT`）、备份到 `framework-data/<framework>/admin-backups`、原子写；存储层**不取独占管理租约**也不检查会话标记（名单本就要在运行时改），因此不会出现 `HCSL-LOCK`/`HCSL-SERVER-RECOVERY`；编辑用 `JsonSpanEditor` 的区间替换（自写 JSONC 分词器，注释/缩进/成员顺序/BOM/CRLF 原样保留，写后重解析自检，失败即 `HCSL-ADMIN-WRITE`）。`RequestKind.Admin` + Frontend `AdminClient` + `hcsl admins list|find|grant|revoke|set-groups|init-groups|reload`；服务器运行中写入后由 Daemon 发该源的 reload 命令（`css_admins_reload` / `s2m admins reload`），未运行则提示下次启动生效。不隐式授最高权限（`--root` 才能写 `@css/root`/`*`），v1 不建组/删组。每个源用 `AdminSourceCapabilities` 声明形状（Key=DisplayName|SteamId64、Fields、Groups=SeparateFile|SameFile|None、Reload=Command|HotReload|Restart），快照自带能力供前端渲染；读取不设条目总量上限，改为分页（默认 100/最大 200，带 Total/HasMore）+ 按 SteamID/名字/组搜索，写入仍限单次 256 变更。真实游戏内生效因当前 CS2 build 上 Metamod+CSSharp 段错误尚未验证（MV-35）；大名单分页已用 300 条合成数据经真实 Daemon/CLI 验证（MV-36）。GUI 已有「在线玩家」与「管理员」入口（`MainWindow.Players.cs` / `MainWindow.Admins.cs`），逻辑在 `HostServerController.Players.cs`（`PlayersAsync`/`KickAsync`/`AdminsAsync`/`ApplyAdminAsync`/`ReloadAdminsAsync`，门禁 `CanQueryPlayers`/`CanEditAdmins`），页面不碰磁盘；控制器委派由 `host.controller.roster-kick-and-admin-delegation` 覆盖，真实点击未验收（MV-39）。

## 地图管理

Core `ServerMapRules` 统一普通地图标识/工坊单图 ID；预设可选 `MapKind` 缺省 Standard，保留旧 JSON。启动参数由同一规则生成 `+map` / `+host_workshop_map`，界面不拼 Shell。GUI/TUI 即时换图通过 Frontend `ServerMapClient` + 既有控制台 IPC，确认捕获实际实例/RunId、投递前复查，不修改预设，未知回执不重试。Runtime 只按实际日志清除/重建地图就绪；下载/失败观察与实际 ready 独立，可选 `MapProgress` 快照不升协议版本；LoadingMap 不回填旧地图缓存。不自动关闭工坊命令过滤，不扩展投票。详见 `docs/maps.md`；用户已反馈地图管理测试完成，开发自动化不等于真实工坊验证。预设独立地图池见 `docs/map-pools.md`：Core `PresetMapPool`/`MapPoolRules`，Application `IPresetMapPoolStore`，Infrastructure `LocalPresetMapPoolStore`，可选 MapPool IPC，Frontend `PresetMapPoolClient`/`MapPoolDraft`。GUI/TUI 添加/删除/排序/保存，maps.json 不放 CFG 目录；停服/租约/实例修订+文件修订及哈希/原子写，复制预设独立复制。保存不换图、不改变当前启动地图。全普通池且启动地图在池内时，部署只为该实例运行副本生成 `game/csgo/gamemodes_server.txt`（组名 `hcsl_<preset GUID N 前16位>`）并以 `+mapgroup` 启动；共享安装不改，基础安装已有非空文件时拒绝，池内容/顺序纳入回执哈希与陈旧判定。图池只含一个 `WorkshopCollection` 条目时改以 `+map de_dust2 +host_workshop_collection <id>` 启动，由合集原生提供地图/顺序，不生成地图组；内置种子地图用于让 CS2 初始化游戏服务器，其就绪不能被发布为最终地图，必须等真实 `workshop/...` 路径；合集必须独占，混排拒绝。纯单图工坊/混排不生成地图组。用户已在一个真实 build/模式中实测普通池顺序轮换，但投票选图、其他模式与工坊组合未验证；不能把池顺序或下一项冒充实际下一张，实际下一张只以日志为准。若日志先出现 `CHANGE LEVEL: <map>` 再出现空 `Changelevel ()`，Runtime 立即报告 `HCSL-SERVER-MAP-EMPTY`，约 750ms 后只投递一次 `ServerMapRecovery` 生成的显式换图命令；失败标记 `HCSL-SERVER-MAP-RECOVERY-FAILED`/Unconfirmed，不循环重试，成功仍只按后续真实日志就绪。

## 网络认证就绪展示

地图就绪与 Steam 网络认证/SDR 配置是独立事实。`ServerNetworkReadiness` 放 Core，Runtime 在日志脱敏前解析，Daemon 通过可选快照字段发布；GUI/TUI 仅使用 Frontend 的共享中英文投影。未知不能推断为就绪；地图就绪满 120 秒仍等待只提示，不自动停服或关闭证书验证。认证成功不是玩家已入服，不替代密码/防火墙/双机测试。见 `docs/acceptance/server-network-readiness.md`。

## HOST GUI 服务器控制

HOST 已接入已有实例选择、真实状态、启动/停服/恢复确认、低内存二次确认、「部署（不启动，先显示只读预览）」「恢复部署」、独立进度/日志窗口与实例密码编辑；部署走 `ServerAction.Deploy`（Daemon 串行化、自动探测 reflink/全量复制、不启动 CS2），与 CLI `hcsl deploy` 语义一致；编排放 `HCSL.Frontend/HostServerController`，复用已有 `ServerController`/`InstanceClient`，不把平台或存储放进 GUI。退出可保留运行、等待停服确认再退出或取消；关闭日志/释放前端不停止服务器。GUI 实例列表已通过 HostServerController/InstanceClient 接入创建、编辑、删除（捕获 Id/Revision、运行/恢复保护、删除确认、本机 IP 只读）；预设 CRUD 与 CFG 管理已接入，真实 GUI 开服交互尚未验收，详见 `docs/gui-server-management.md`。

## 玩家客户端实现

`src/HCSL.Client` 已建立实际 Avalonia/Arc 工程并加入 solution，支持服务器列表 CRUD、IP/域名及端口格式校验、不做可达性预检、系统密码存储、Steam/CS2 连接请求与复制命令后备，详见 `docs/player-client.md`。Core 规则、Application 接口、Infrastructure 存储/启动与 Frontend `PlayerClientController` 分离；UI 仅组合及展示。Frontend 可引用 Application 的玩家用例接口，不能引入 Avalonia 或具体系统服务。密码服连接增加 `IGameRuntime`/`SteamGameRuntime` 本机进程检测与无参数启动：未运行先由用户启动，游戏就绪后再手动点击旧密码连接 URI；不附加或修改个人启动项，不自动延时连接，未知状态需明确确认；无密码继续 rungameid 单击连接。接口/平台实现/Frontend 状态/UI 分离。新密码服 UI 流程、Windows DPAPI 与 Linux 密钥环完整人工验收仍未完成；已验证的单独 URI 行为不等于全部平台流程已验证。

## 源码归属

| 目录 | 责任 |
|---|---|
| `src/HCSL.Host` | 服主管理桌面入口、组合服务、Views、ViewModels |
| `src/HCSL.Client` | 玩家桌面入口、邀请、连接与收藏界面 |
| `src/HCSL.Tui` | 无桌面服主管理入口 |
| `src/HCSL.UI.Shared` | 两个桌面端共享的 Arc 样式、控件、对话框及 UI 服务 |
| `src/HCSL.Core` | 实例、配置预设、插件、授权及诊断的模型与领域规则 |
| `src/HCSL.Application` | 创建实例、启动、更新、组网等用例；Abstractions 中定义所需服务接口 |
| `src/HCSL.Infrastructure` | 存储、SteamCMD、Steam 启动、直接连接、进程及平台适配 |
| `src/HCSL.Frontend` | 不依赖界面框架的本机 IPC 客户端与共享工具任务展示状态 |
| `src/HCSL.Contracts` | 前端与宿主间的版本化 IPC 请求、响应和事件；不含具体服务实现 |
| `src/HCSL.Daemon` | 本机宿主入口、IPC、进程生命周期和后台任务 |
| `plugins/HCSL.AccessControl` | 独立构建的 CounterStrikeSharp 参赛授权插件 |
| `services/HCSL.Identity` | 后续独立部署的 Steam 身份认证服务 |
| `tests` | 领域、应用和集成测试，按实际功能增加 |
| `docs/ui`、`build` | 界面设计文档、Windows/Linux 打包脚本 |

桌面项目内：`Assets` 保存授权素材，`Styles` 保存样式，`Views/Pages` 保存页面，`Views/Windows` 保存日志和管理窗口，`Views/Dialogs` 保存进度、错误和确认框。ViewModel 不直接运行 SteamCMD、CS2 或修改网络。

## 依赖方向

- `Application → Core`；`Infrastructure → Application + Core`。
- UI 调用应用接口，通过入口组合具体实现；不得把平台逻辑写入 ViewModel。
- `Host`、`Client` 可引用 `UI.Shared`；TUI、Core、Application 不依赖 Avalonia。
- 前端与 Daemon 通过 Contracts 通信；Core 不引用 Contracts 或外部游戏框架。
- 授权插件不引用桌面程序，通过明确且经过认证的协议与宿主对接。
- Daemon 持有服务器进程，界面断开不能因输出管道关闭而意外终止服务器；同一实例的变更需串行化。

## 实例与服务端文件

CS2 服务端全局管理，始终以 Steam 当前公开分支最新可获取构建为目标。实例不绑定、下载或选择独立游戏版本，只管理配置、插件和实例数据。

设置、私有数据与内容库分别管理，统一布局见 `docs/directory-layout.md`。Linux 新内容库默认 `~/HCSL-Library`，Windows 默认 `%USERPROFILE%\HCSL-Library`；已有设置优先，不能因默认值改变移动旧库。实例及配置预设位于 `<data-root>/instances/`，大型基础安装、插件版本包和运行部署位于 `<library-root>/server/`、`plugin-packages/`、`runtime/`。

- 一个实例可有多个配置预设，一次运行一个；插件版本、配置、受管数据、地图、授权及启动设置随配置预设隔离。
- `home/`、`userdata/` 属于实例级服务器身份数据；预设只保留 `cfg/`、`addons/`、插件清单、地图池、授权和框架声明的持久目录（例如 ModSharp `framework/modsharp/configs`）。旧布局用 `InstanceAction.MigrateLayout`、GUI/TUI「迁移布局」或 `hcsl instances migrate` 显式迁移，不能静默移动或合并。
- 运行目录的可写文件必须独立；不要用可写硬链接让插件或配置编辑污染共享安装。
- 配置预设部署需可恢复，运行中先停服再切换；外部数据库隔离不能依赖目录隔离。
- 全局服务端更新前协调停止所有受影响实例。插件不兼容时暂停实例，不能为插件继续运行旧游戏版本。
- 密码、GSLT、网络密钥、登录令牌使用凭据存储，配置只保存引用；临时凭据也不进入日志或诊断。

## 已确认的行为边界

- Windows/Linux；不开发 macOS；先本机管理，预留远程接口但不默认开放远程管理端口。
- Host 使用 HMCL 风格侧栏与地图背景，VAC 快捷入口在启动按钮上方。启动有分阶段进度框，成功后打开独立日志和管理窗口。
- 外观保留 Arc 胶囊按钮，图标优先用 TKCode.Arc 自带图标；采用自绘标题栏，当前默认背景为随浅/深色切换的纯色渐变占位，另提供自定义图片入口。主题遮罩不能令深色背景失去内容。背景显示强度、侧栏着色和模糊分别控制；侧栏通过独立 BackgroundScene 副本与主背景共享图片源、显示强度和主题，按完整场景尺寸绘制后裁切与模糊；不依赖 VisualBrush 缓存，不模糊前景控件。
- 首页中央不放空状态卡片；无实例提示合并到右下角主操作，进入实例列表，主操作使用主题感知的柔和阴影。
- 浅色为暖米灰。配色与 Arc 预设集中于 `src/HCSL.UI.Shared/Styles/Themes/ThemeCatalog.cs`，所有应用控件格式集中于单文件 `src/HCSL.UI.Shared/Styles/Controls.axaml`，两端从共享程序集加载 `Styles/Shell.axaml`；背景组件也在 `src/HCSL.UI.Shared/Controls`，不得在 HOST/CLIENT 各复制一份。新增页面沿用角色 class，交互控件优先使用 Arc（Button/Input/PasswordField/Textarea/Checkbox/Select），按钮统一使用 Arc 胶囊；Grid/Border/StackPanel 等基础布局容器可使用 Avalonia，模板如需覆盖也集中在 Controls.axaml，不复制到页面。详见 `docs/ui/design-system.md`。
- 玩家客户端采用 IP/域名与端口直连；支持保存服务器列表、入服密码、启动 CS2/发送 connect 及手工连接后备。无组网邀请、内置 VPN 或会合服务。
- 不自动探测目标可达性；格式合法不代表能连接，也不能把命令已发送显示为已入服。
- 入服密码归属实例，每实例一个，不随配置预设切换。TUI 实例列表提供设置/替换/确认清除，Linux 私有 cfg（0700/0600）、本机 IPC 只返回是否设置、工作区租约要求先停服，下次启动由受管 servercfgfile 应用；不得把密码放入启动参数或普通 JSON。GUI HOST 密码编辑已接入，但 GUI 真实交互尚未验收，见 `docs/instance-password.md`。
- 保留 CS2 入服密码。宿主可经加密接口预验证，CS2 执行最终校验；自动传密码和已有 CS2 实例连接均需平台实测，并提供手动连接后备。
- 入服资格、参赛授权与管理权限独立。未授权只能旁观；身份不可靠时不授予权限。授权插件失败时阻止开放或停服。
- Metamod:Source、CounterStrikeSharp 加自研授权插件是受控参赛实例的必要依赖；框架本身不提供完整旁观限制。
- 插件明确要求禁用 VAC 时计算有效 VAC 为关闭，保留用户偏好；运行中变更重启生效。未知插件不猜测兼容要求。
- VAC 关闭不代表免除运营规则，不保证皮肤/库存插件安全；不注入玩家游戏、不读写游戏内存。
- 插件网页入口分别管理玩家和后台 URL；后台凭据不下发。未知插件地址需服主确认，不能自动打开日志中的网址。
- 错误提供稳定错误码、事件 ID、详情和脱敏 AI 诊断复制/导出；不自动上传给 LLM。

## 修改后的验证

有 SDK 时对实际 solution 执行还原与构建，并按功能验证导航、主题、进程或插件行为。自动化证明不了的项（真实渲染/输入设备、文件管理器、真实 CS2/插件、平台与文件系统矩阵、并发与崩溃恢复）按 `docs/manual-verification.md` 登记并执行，状态需写日期与环境。没有 SDK 时可检查 XML 与目录，但必须明确尚未编译运行，不能将静态检查当作构建成功。

部署、开服、停服的端到端验收不得由模拟服务代替：真实 CS2 使用 `build/validation/accept_real_cs2.py` 与
[docs/acceptance/real-cs2-single-instance.md](../../docs/acceptance/real-cs2-single-instance.md)
的清单（`--execute` 才会部署和开服；不加时只做只读预检）。脚本覆盖 Linux Direct LAN 基线的单实例（sv_lan=1、-insecure，Mode=Direct），不保证只监听回环；测试隔离依赖防火墙。加 `--with-plugins` 时允许非空插件清单，额外校验包可用、部署 addons 与日志 `[META]`；仍不涉及 SourceMod 行为、公网、VAC 开启或多实例并发。

## TUI 展示约定

TUI 使用单行五项一级导航：首页、实例管理、实例列表、下载中心、设置。
插件、配置预设、地图、参赛授权、管理员和启动设置归入实例管理二级菜单。其他二级菜单见 docs/ui/tui-review.md。首页隐藏左栏，使用按钮进入实例列表、日志、管理。
同级菜单 Tab/Shift+Tab 循环，方向键同样切换，选中立即显示页面；Enter 下钻，Esc 回上级。一级使用紧凑的固定宽度 [] 标签，不随窗口宽度拉伸。记忆每组二级页，普通说明正文不进入 Tab 顺序。
底部快捷键固定单行、组间至少三列空格；共享状态留在顶部。中文按显示列宽计算。实例列表不使用左侧操作菜单：中央选实例，底部选择/创建/入服密码/编辑/删除；右方向键或 Enter 从列表到按钮；列表内 Tab/Shift+Tab 不跳出，上下键首尾停止，按钮 Tab 越过首尾回列表，Enter 执行。无实例时禁用依赖选中实例的操作。
F5 启动、F6 VAC、F7 配置预设、F8 管理；顶栏状态必须来自宿主快照，不能显示假成功。启动/停服必须有确认框且失败原样显示宿主代码；启动一律带 `AutoDeploy`，宿主只在部署缺失或过期时用同一会话租约自行 reflink 重部署（不二次加锁、无需额外确认）。日志页必须用宿主 `AfterSequence` 分页增量累积，只保留有界行数并显式标注截断；跟随/暂停由界面控制，不得因轮询把阅读位置拉回末尾；不在日志页时不发日志请求。状态与日志文案复用 `src/HCSL.Frontend/ServerStatusText.cs`。
语言是设置页可切换项，只更新文本；固定深色与 Unicode，不提供主题/字符模式选项。
`TERM=linux` 初始默认英文，可通过 `--lang en|zh-CN` 覆盖。语言设置目前仅会话有效。
TUI 配色只用基础 8 色，普通背景黑色，焦点灰底黑字（ncurses 使用反显复用颜色对），避免 Terminal.Gui 1.19 ncurses 的扩展色和颜色对编号超限。普通/快捷字母同色，禁用按钮使用 A_DIM 低亮度（Linux terminfo ncv 限制下使用默认色对），正文不继承按钮禁用样式，普通白字在 ncurses 使用基础色对加 A_BOLD，焦点用背景强调；只读正文聚焦不改变背景。

后续宿主接入必须满足：
- GUI/TUI 使用同一应用用例，通过受操作系统权限保护的本机 IPC 连接独立 Daemon。
- Daemon 持有进程和输出管道，前端关闭或断开不导致服务器退出。
- 同一实例的安装、切换和启动由宿主串行执行，不能依赖每个前端各自加锁。
- 启动成功事件驱动 TUI 切换管理页；日志和管理使用分页。
- 无浏览器 Steam 登录使用短期配对网址/代码，支持取消、过期和本机轮询；尚未接入时不伪造代码。
- 运行时退出提供取消、停止服务器后退出、保留服务器运行并退出；停服失败应保留界面并报告错误。
- 宿主断开时标记状态未知，不能声称已停服或保留运行。当前仅退出前端，不发送停服命令。

## 配置预设命名与当前入口

服主 GUI/TUI、页面路由、快捷键和规划目录统一使用“配置预设”/Preset，TUI 路由为 `presets`。
不要将配置预设与 Arc 主题预设混淆。配置预设属于实例，编辑范围包含插件、CFG、地图、授权、启动设置和受管数据。
插件清单是独立能力：本地包位于 `<library-root>/plugin-packages/<id>/<version>/plugin.json + files/`，Core `PluginRules` 校验 ID/版本/游戏根路径（仅 `csgo`、`core`、`csgo_lv`、`sharp`），单包最多 4096 文件/512 MiB；预设 `plugins.json` 保存有序 `Id/Version/Enabled`，Application `IPluginStore`、Infrastructure `LocalPluginStore` 负责包发现、清单读写和哈希冲突（坏包以 `PluginResult.Rejected` 带错误码上报，不静默丢弃），Frontend `PresetPluginClient`/`PluginDraft` 供 GUI/TUI 共用（写入门禁只有 `PresetPluginClient.CanWrite` 与 `HostServerController.CanEditPlugins` 一处）。插件包可从解压发行目录导入（Application `IPluginImporter`、Infrastructure `LocalPluginImporter`）：接受 `addons/`、`csgo/`、`files/csgo/` 三种根，Metamod 自动生成 gameinfo 覆盖，经典 SourceMod 生成 `addons/metamod/metaplugins.ini`，Source2Mod 自带 `addons/metamod/source2mod.vdf` 由 Metamod 自动加载；平台二进制缺失只警告（Linux/Windows 双平台布局），保留路径/链接/上限仍拒绝。历史上误放框架目录的简单 managed 子插件由 Infrastructure `LocalPluginMigration` 在插件列表可用租约、保存或部署前自动迁移到 deps.json 对应的框架目录；Unknown/Ambiguous/目标冲突不猜测、不覆盖。部署时 `RuntimeDeploymentService.PluginSet` 将启用包哈希纳入回执 `PluginSetHash`/陈旧判定；`PlanPlugins` + `PluginAddonPlan` 把 `csgo/addons/...` 写入预设持久 addons、其他根写入运行副本，用 `.hcsl-plugin-ledger.json` 清理哈希仍匹配的旧文件；持久 addons 先备份后落地，运行目录发布失败即回滚；保留路径（`csgo/cfg`、`csgo/logs`、`csgo/recordings`、文件形式的 `csgo/addons`）按平台路径规则拒绝（`HCSL-DEPLOY-PLUGINS`），基础安装不改。包内容变化会改变部署哈希，保存清单不等于部署。校验/部署测试覆盖 26 组部署（含发布失败回滚、保留路径拒绝、`PluginsApplied` 中断恢复、框架冲突拒绝）与服务/`Rejected`/帧上限，但 GUI/TUI 只验证切换保存与活动时拒写；Metamod:Source 与 Source2Mod（CS2 的 SourceMod 实现，v1.0.46）基础加载已人工实测；第三方插件、授权、依赖和 VAC 兼容未验收（官方 `sp_sample` 已实测加载并通过换图，入口是 `s2m list`），见 `docs/plugins.md` 与 `docs/manual-verification.md`。框架安装单独收口：Core `FrameworkRules.Known` 是封闭目录（Metamod、CounterStrikeSharp、Source2Mod、SwiftlyS2、ModSharp 可自动安装），Application `IFrameworkManager`，Infrastructure `FrameworkManager` 只读 GitHub 官方 release、要求 `digest` SHA-256 并做主机白名单/大小上限，下载后仍交给 `LocalPluginImporter` 生成普通包；Contracts/Daemon 新增 `FrameworkCheck`/`FrameworkInstall`（安装请求 20 分钟 deadline），Frontend `FrameworkClient` 与 `hcsl frameworks` 接入。安装不自动启用、不自动部署。已启用包的框架归属由 `FrameworkRules.Resolve` 从 `csgo/addons/<框架>/` 推导（Metamod 要求 `addons/metamod/bin/`），再用 `FrameworkRules.IsFrameworkPayload` 区分框架本体与子插件（MatchZy 等只含 `addons/counterstrikesharp/plugins/...` 的包识别为独立 Id，不再占用框架版本）；保存清单与部署共用 `FrameworkRules.ValidateSelections`：一个预设只允许一个脚本框架（`HCSL-PLUGIN-FRAMEWORK-CONFLICT`），脚本框架/插件缺少框架包或 metamod 时报 `HCSL-PLUGIN-FRAMEWORK-MISSING`；禁用项与未知原生插件不参与。GUI 已拆成「框架安装页（只下载到库）」和「插件页（当前框架选择器 + 分类）」；分类顺序/标签集中在 Frontend `PluginPresentation`，GUI/TUI/CLI 共用，脚本框架本体不进入插件列表，Unknown/Ambiguous managed 导入由界面选择目标框架：两处共用 Frontend `FrameworkSelection.Apply`（禁用旧框架/插件、启用 metamod 与目标框架），不自动部署；框架页不修改预设。GUI 卡片/选择器已接入 Headless 测试，真实交互与 Windows 未验收。详见 `docs/frameworks.md`。

框架能力集中在 Core `FrameworkDefinition`：`ReadinessProfile` 决定日志 observer（`Standard`/`ModSharp`），`PersistentPaths` 声明需要跨部署保留的运行时目录，`PayloadRoots` 用于框架切换时识别用户文件，`MaterializedRoots` 用于 Swiftly 的 `game/csgo/addons` 真实目录物化，`PluginRoot`/`PluginDataRoot` 描述受管子插件的运行时目录和预设持久目录。`ServerMapTracker` 只维护通用地图状态，部署器只消费描述，不写 ModSharp/Swiftly 特化分支。框架持久路径默认只补缺失的包内默认文件，已有用户文件不覆盖；切换离开旧框架时，未由 ledger 追踪或哈希已变的用户插件/配置移入预设 `framework-data/<framework>/` 停放，切回恢复；Swiftly 的物化只在部署时发生，包文件用 reflink/显式复制，普通启动不重复复制。Swiftly / ModSharp C# 子插件导入为普通包，分别位于 `csgo/addons/swiftlys2/plugins/<PluginId>/...` 和 `sharp/modules/<PluginId>/...`；部署器用独立 `.hcsl-framework-plugin-ledger.json` 写入 `framework-data/<framework>/...`，不写预设 addons。Swiftly 的整个 `plugins` 目录链接到持久目录；ModSharp 仅把受管/用户模块子目录链接到 `framework-data/modsharp/modules/<Module>/`，内置模块保持真实目录。切换到其他框架前会从旧运行目录收集真实用户模块，内置模块按旧框架包文件清单排除；旧框架包不可读时拒绝切换，不猜测。插件必须与对应框架一起启用。

GUI/TUI 已接入实例与配置预设创建、复制、编辑、删除和选择，GUI 通过 Frontend/InstanceClient 复用原宿主用例；运行/恢复中拒绝修改，修订冲突保留原码。预设选择只持久保存下次启动选项，不执行即时 changelevel；运行部署预设使用宿主可选 ServerPresetIdentity，不得用当前选择冒充。GUI 打开 CFG 目录经 Application 接口与 Infrastructure 文件管理器实现，由 App 组合。CFG 现在是 **GUI/TUI 只读树浏览**：任意深度、只显示目录与 `.cfg`、按目录懒加载（每目录最多 512 项并返回 Truncated/Total），无保存/新建/改名/删除/内容预览；exec 仍保留，需选中文件、确认捕获的实例/预设/RunId，并由 Frontend 重新读取哈希后经控制台发送。仍有写入 API 供旧路径/兼容使用，但页面不再调用。插件包 `cfg/**` 存放在包根 `cfg/`（与 `files/` 并列），部署器不会复制；启用/导入时由 `LocalPluginCfgSync` 预览并复制到预设 cfg，冲突逐项勾选（默认不覆盖），来源写入预设 `.hcsl-cfg-ledger.json`；禁用时默认勾选清理哈希未变的文件到 `.cfg-trash`，用户修改过的永不自动删除。导入命令 `hcsl import --import-cfg` 只写新文件。见 docs/preset-cfg.md。VAC 偏好保留不编辑，工坊地图 ID/路径仍不属于普通 Map 编辑范围。真实 CS2、工坊下载及文件管理器交互不能由 Headless 测试代替，见 docs/gui-server-management.md。
