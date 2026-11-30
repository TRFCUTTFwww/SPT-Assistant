# EFT 48982 模组迁移修复（2026-11-29）

当前安装为 `D:/build`，服务端为 `D:/build/SPT_Runtime`。本轮修改 48982 兼容源码和当前安装；旧版安装与原主仓库保持原状。

## AI 生成与编辑界面

- 生成、解除空中固定、导演行走、场景恢复、分散命令和传送落点统一使用原生 `SamplePositionFilter` / `CalculatePathFilterInternal`，查询已注册的角色导航类型，并拒绝无效坐标、超出半径和跨楼层候选。
- 准星探测显式加入 Terrain、HighPolyCollider、LowPolyCollider。生成服务先检查实际选点，再小幅向下投射，避免先从选点上方 1.8 米投射到楼板或屋顶。
- 创建失败时，面板底部保留具体错误原因；重试时清除旧错误。缺少导航网格时会明确指出原因。
- 主 OnGUI 在 finally 中统一绘制通知，覆盖编辑窗口、库存编辑、物品创建和跳蚤编辑的提前返回。通知位于界面上方，绘制后恢复 GUI 深度和启用状态；保留通知开关及隐藏 HUD 设置。

## 迁移遗漏

- 恢复 48982 的入场卡保护挂钩，保留原生 `TryFindSatisfiedRequirement` 校验。缺少、耗尽或不满足条件的卡不会被错误放行。
- 根据 48982 原生 ComplexLateUpdate 的依赖链，对初始化和销毁阶段缺少动画事件分发器、移动上下文或延迟控制器的角色增加保护。正常角色继续原生更新，缺少延迟控制器时不消费待处理请求。保护挂钩跨热更新保持生效。
- 将当前安装的 2 个旧容器模型副本补齐为 59 个 Unity 6000.5.7f1 / EFT 48982 模型包，并保证网格 CPU 可读。
- 修正流式纹理和网格地址为 `archive:/CAB.../资源名`，避免引擎错误地到 EscapeFromTarkov_Data 根目录寻找资源。核对 1,261 个内嵌流的字节哈希，资源字节保持一致。
- 将 Unity 2022 的旧阔剑模型包替换为从 48982 原生数据重新生成的包。使用 Unity 6 可读取的序列化格式 22，保留没有公开原生类型树哈希的脚本数据；未伪造脚本类型树哈希。组件布局由当前安装提取，并通过构建器的原始字节一致性校验。
- 此兼容源码副本的默认 GameRoot/EftBuild 改为 `D:/build` / `48982`，防止后续普通构建意外引用旧版。

## 验证和部署

- 核心 Release 构建：0 错误、7 个现有警告，涉及可空性和 Windows API 平台提示。
- migration-tests：17 项通过，覆盖导航类型、半径和楼层边界、无效坐标、同类型寻路、角色生命周期，以及编译后的入场卡挂钩。
- feature-toast-tests：16 项通过，覆盖窗口提前返回、队列消费、绘制失败后的 GUI 恢复及关闭通知的行为。
- container-editor-tests：既有配置、库存复制、原生注册、队列及暂停和移除隔离检查通过。
- 9 个启用的通用热模块纳入清单。审计 23 个程序集（含候选核心）和 11,161 处兼容引用，未发现缺失。
- 59 个容器包和 1 个阔剑包已部署，安装目录内的包哈希与目录一致，并已重新加载模型目录和缓存。
- 核心热更新 generation 6，ready=true、error=null、rollback=false。核心各部署副本及 last-good 的 SHA-256 一致。
- 最后一次热更新后的观察日志没有再次出现 ComplexLateUpdate 空引用，也没有新增错误日志。日志观察不代表全部游戏功能通过实机验收。

核心 SHA-256：`12B7B8B225D5EF860B21D19FC9ADE8A9C15644E517878D299CE6AEC90F74A6F3`。

备份位于 `D:/SPT_Install_48982/before-mod-repair-20261129`。完整部署、审计和启用模块清单分别为同级目录中的 `mod-repair-deployment.json`、`client-api-audit.json`、`mod-repair-active-modules.json`。

游戏内画面、右键实际生成 AI 的效果，以及战局功能验收由用户自行完成。本轮编译、回归检查、资源校验和热更新状态不能替代该验收。

## 本机复现

使用 `D:/SPT_Mod_Staging_20261027/dotnet-sdk/dotnet.exe` 编译 `esp-cover/Esp.csproj -c Release`。运行 `migration-tests/Tests.csproj` 和 `feature-toast-tests/Tests.csproj` 时，将核心 DLL 路径作为第一个参数。

资源构建工具为 `scripts/Build-ContainerLibrary-48982.py`，需要 UnityPy 和本机 `D:/SPT_Install_48982/native-schema-sources.json`。流式资源修正工具为 `scripts/Repair-LibraryStreams.py`，支持 `--modules`、`--input`、`--output`。游戏资源只在本机生成使用，不进入源码仓库和分发包。
