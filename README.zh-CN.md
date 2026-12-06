# SPT Assistant

[English](README.md) · [简体中文](README.zh-CN.md)

为 **SPT 单机塔科夫**打造的游戏内控制面板、场景编辑器与客户端/服务端扩展工具集，基于 C#、Unity IMGUI/Harmony 与 .NET 10 构建。在一个统一界面中管理角色、战局、AI、物品、任务、剧情与服务端规则。

**当前版本：** `2.4.2` · **目标环境：** `SPT 5.0 BE / EFT 1.3.5.1.48982`（Windows x64，Unity 6 IL2CPP / .NET 10）


---

## 快速安装（推荐）

1. 前往 [Releases 发布页](https://github.com/TRFCUTTFwww/SPT-Assistant/releases)，在 **Assets / 资源** 中下载 **`SPT-Assistant-2.4.2-Setup.exe`**（不要下载 `Source code`，那是开发者源码）。
2. 双击安装程序，选择你平时使用的 **SPT 游戏目录中的 `EscapeFromTarkov.exe`**。
3. 关闭游戏客户端与 SPT 服务端，点击 **开始安装**。
4. 照常启动 SPT 服务端与游戏，进入游戏后按 **右 Shift** 打开辅助面板。

- **单人游戏 / Fika 房主：** 保持默认完整安装模式。
- **Fika 联机成员（加入朋友服务端）：** 选择 **仅安装客户端**。
- Setup EXE 为离线自包含安装包：自动校验目标版本与文件哈希，将覆盖文件备份至 `mod-backups/`，并保留现有配置与管理密钥，无需安装 `.NET SDK` 或手动复制文件。
- 安装程序未做数字签名。仅在确认下载自本项目官方 Releases 时处理 Windows 未知发布者提示；若目录拒绝写入，可点击安装界面中的 **管理员重试**。
- 安装界面同时显示中英双语，语言选择器仅设置游戏内辅助语言。Release 另提供 `Local.Spt5.ESP.Core.module`，同版本宿主安装可在「设置与热键 → 版本更新」中直接热加载；涉及服务端组件或宿主更新时请使用完整安装程序。

如需手动 ZIP / PowerShell 部署、故障排查与卸载说明，请见 [安装与故障排查](docs/INSTALL.md)。

---

## 架构与热更新支持

SPT Assistant 采用“常驻轻量宿主 + 可热更新功能模块”结构：

| 组件 | 职责 | 热更新支持 |
| --- | --- | --- |
| `esp-host`（`Local.Spt5.ESP.dll`） | BepInEx IL2CPP 客户端宿主、热更新生命周期与诊断 | 更新宿主需重启 |
| `esp-cover` (`Local.Spt5.ESP.Core.module`) | 主界面、ESP、战斗、场景编辑、聊天、JS 动态文字、内置趣味功能 | 支持（`Ctrl+F1` 或面板触发） |
| `gear-mail`（`LocalGearMail.dll`） | 服务端物品邮件、SQLite 备份与战局历史、TLS 1.3 聊天中继 | 需重启服务端 |
| `gear-admin-module` (`LocalGearAdmin.module`) | 可热替换服务端管理模块（角色数据、剧情、仪式圈、场景编辑） | 支持（面板或脚本触发） |
| `raid-controls-server` (`LocalRaidControls.dll`) | 服务端规则：保险、修理、容器嵌套、BTR、分地图 AI/战局参数方案 | 需重启服务端 |
| `universal-host` / `universal-sdk` | 通用客户端热更新加载器（`Ctrl+F9`），面向新独立客户端 MOD | 宿主 / 模块（`Ctrl+F9`） |

---

## 功能总览

游戏内按 **右 Shift** 打开主面板（`F12` 为原配置菜单，主菜单右上角 `中文 · English` 可随时切换语言）。功能分为三个工作区：

### 常用辅助
- **主页面**：展示当前 PMC 存档概览、资金、战绩、任务进度与常用功能快捷入口。
- **视觉**：人物/AI/骨骼/物资/容器/载具/空投/BTR 站点 ESP（各项人物显示支持独立普通视角与瞄准镜视角）、夜视控光与 NW11 预设、瞄准镜贴纸与超倍率变焦、三维立体弹道轨迹、脚步与枪声方位可视化、地雷与绊雷高亮、HUD 自定义图片图层、第三人称镜头及性能监测（`FPS` / `P99`）。
- **导航**：撤离点定位与强行撤离控制、无门槛地图进入与迷宫直选、地图过图工具、任务目标定位、路面导航与角色传送。
- **射击**：射击辅助、微自瞄、瞄准排除、后坐力与枪械手感优化、命中音效、击杀特效与投掷物轨迹。
- **人物**：无敌（`F8`）、AI 忽略（`F9`）、各部位血量/能量/水分编辑、全身枪弹跳弹、破门强开、穿墙飞行、Buff 管理与死亡保留。
- **战局**：昼夜时钟精确控制与暂停、滚动战局超时保护、战局内/结算页直接设定最终结算经验、战局内访问仓库、范围拾取、四栏容器与尸体自动拾取（含单品专属规则、随身数量上限拆堆、原生右键直达与收集箱自动归位）、调试战局保护，以及按地图持久化的 AI/战局参数方案。
- **历史战局**：基于 SQLite 记录每局入场装备、带出/保留/新增物品、游玩时长、撤离口与结算状态及击杀名单，支持批量清理与数据库压缩。
- **载具**：BTR 控制（免费乘车、免费/秒转移、10×100 扩展转移仓、消除敌意、叫车至最近站点）、装甲列车到发时刻控制与空投管理。
- **物品**：物品搜索与邮件发放、空格创建物品、玩家枪械预设、整套装备方案，以及修理与耐久规则（商人满上限修理、护甲保护、容器嵌套、无限钥匙/门卡/注射器/食品与饮料独立开关、容器秒搜索）。
- **跳蚤市场**：实时 PvE/PvP 市场行情同步、自定义挂单创建与实时编辑、挂单暂停过期与撤回控制。
- **趣味功能**：内置 **镭射眼**，以及通用模块导入、设置、热更新与卸载。
- **剧情**：主线章节进度、商人任务重做、互斥剧情分支切换、结局切换，以及跳过符合条件的任务等待时间。
- **数据**：技能编辑、逐款弹药参数与 SQLite 方案库、成就与钱包管理、PMC／Scav 装备管理（支持导入原生配装）、[SQLite 存档备份与跨角色恢复](docs/profile-backup.md)、角色与库存物品 JSON 编辑、邪教圈预览与立即完成。
- **服务端**：30 余项服务端配置（保险、修理、藏身处、交易、战局）、服务端 JSON 编辑及 PMC/Scav 业力、跳蚤市场信誉编辑。
- **杂项**：独立规则开关，包括 Scav **外交豁免权**、**供不应求**（新挂单立即售出）、商人/市场 **供大于求**、免手续费、开发者全物品商人、边界狙击免疫与趣味物品开关。

### 开发工具
- **AI 开发**：本局 AI 列表、换武器、暖池瞬时生成 AI、行为与朝向编辑、装备与 Buff 编辑、传送、AI 模板、尸体清理及服务端实时生成参数说明。
- **枪械编辑**：实时查看与调整当前手持或装备槽中的枪械与配件参数。
- **模型与镜头**：自由镜头、人物模型调节与动作锁定。
- **玩具枪开发**：玩具枪生成与模板、命中动作（传送/击杀/复活等）、弹药与射速及普通枪弹着点标记。
- **内存编辑**：数值/特征码扫描、指针地址表、硬件断点访问监控、反汇编改码与内存浏览。
- **开发工具**：
  - 默认关闭的[场景编辑模式](docs/world-editor.md)（`F6`）：准星右键菜单与 `Alt` 拖框多选，支持创建、移动、复制、克隆、锁定及编辑 AI、散落物品、尸体、空投箱、跨地图容器（半透明原贴图预览、表面/网格吸附、三轴旋转与抽屉独立配方）、门以及阔剑/氧气罐/灭火器等可引爆特殊道具。
  - [聊天与斜杠命令](docs/CHAT.md)（`T` / `/`）：可配置聊天窗与按参数位置的 Tab 补全、本地斜杠命令（含 Fika 权限范围控制），以及双方核验指纹的 **TLS 1.3** 会话级前向保密文字聊天。

### 设置与个性化
- **个性化**：主题与窗口布局、高分屏自动/手动 UI 缩放、匹配与准备阶段自定义文案、[左下角文字与 JavaScript 动态脚本](docs/corner-version-scripts.md)（内置 Jint 引擎）以及事件通知外观。
- **设置与热键**：可搜索的[全部热键设置](docs/hotkeys.md)（单键、组合键、鼠标按键）、配置方案、GitHub Releases 版本检测（支持 HTTP/HTTPS/SOCKS5 代理）以及脱敏诊断日志 ZIP 导出。

---

## 源码构建与文档索引

源码构建需要 **.NET 10 SDK** 与本机合法安装的 SPT 5.0 BE / EFT 48982 互操作程序集（仓库不包含游戏与服务端依赖）。详细构建、打包与独立模块开发流程见[安装与故障排查](docs/INSTALL.md)与[通用热更新加载器](docs/universal-mod-host.md)。

```powershell
dotnet build esp-cover/Esp.csproj -c Release -p:GameRoot="D:/YourSpt48982Path" -p:EftBuild=48982
dotnet build gear-admin-module/AdminModule.csproj -c Release -p:GameRoot="D:/YourSpt48982Path" -p:EftBuild=48982
dotnet build raid-controls-server/RaidControls.csproj -c Release -p:GameRoot="D:/YourSpt48982Path" -p:EftBuild=48982
dotnet build universal-host/Host.csproj -c Release -p:GameRoot="D:/YourSpt48982Path" -p:EftBuild=48982
```

### 文档导航
- [Releases 下载页](https://github.com/TRFCUTTFwww/SPT-Assistant/releases) · [2.4.2 发行说明](docs/release-2.4.2.zh-CN.md) · [2.4.1 发行说明](docs/release-2.4.1.zh-CN.md) · [更新记录 (Changelog)](CHANGELOG.md)
- [安装与故障排查](docs/INSTALL.md) · [热键说明](docs/hotkeys.md)
- [聊天与斜杠命令](docs/CHAT.md) · [详细命令参数](docs/COMMAND-OPTIONS.md)
- [场景编辑模式](docs/world-editor.md) · [SQLite 存档备份](docs/profile-backup.md)
- [左下角 JavaScript 脚本](docs/corner-version-scripts.md)
- [AI 与战局参数](docs/raid-parameters.md) · [通用热更新加载器](docs/universal-mod-host.md)

---

## 第三方素材声明与开源协议

本项目代码基于 [MIT License](LICENSE) 开源。第三方素材保留其原有权利与许可。

### 内嵌 JavaScript 库

[Jint](docs/licenses/Jint.txt) 与 [Acornima](docs/licenses/Acornima.txt) 保留各自的原始许可。
