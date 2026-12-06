# 48982：大量 AI 的远距视野扫描降频（2026-12-01）

## 范围与原因

当前安装目录为 `D:/build`。本次检查时客户端没有运行，因此没有本轮 CPU/FPS 实测，无法把此前所有卡顿归因于某个函数。客户端未安装 AILimit；主辅助中的 AiLimitCompatibility 只有兼容逻辑，不提供独立数量限流。

SPT 的 AI 决策、寻路与视野检查消耗客户端 CPU；装备、模型、动画及角色状态也占内存。大量 AI 可能同时增加两者压力。内存不足引发换页时会产生额外停顿。

核对 48982 原生逻辑：`BotOwner.UpdateManual()` 同时运行移动、开火、医疗、记忆和其他状态更新，不能为优化视野而整体跳过。`LookSensor.UpdateLook(float)` 运行视距、敌人可视性与报告逻辑；原生 `IAITaskUpdatable.AIPeriodicUpdate` 直接调用它。此次只给后者增加调度，不暂停人物、不改刷新设置、不删除 AI。

## 默认行为

- 少于或等于 16 名活动 AI 时，沿用原生扫描频率。
- AI 更多时，距离任意存活人类玩家最近的 16 名 AI 继续原频率。
- 距离任意存活人类玩家 180 米以内的 AI 始终保持原频率；该保护优先于数量预算。
- 原生狙击手、BTR 射手、与人类玩家同组的 AI 保持原频率。
- 新发现的 AI 有 10 秒宽限期；可见或可射击的目标触发立即恢复，并在之后保持 12 秒原频率。
- 其余 AI 在 180～350 米间最多每 0.2 秒进行一次视野扫描，350 米及以外最多每 0.5 秒一次。原生频率若更低，模块不会加速或额外调用扫描。
- 按 AI 身份分散时间槽；跳过的扫描时间累计传入下次扫描，最多保留 2 秒，避免集中补跑和无限时间债务。
- 移动、开火、听觉、寻路和角色更新继续由游戏运行。远处未交战 AI 的首次视觉发现可能延迟，默认上限约 0.5 秒，另外还有游戏自身的调度延迟。

这是一项针对视野扫描的 CPU 优化，**不是活动 AI 总数硬上限**，不会减少模型与装备内存，也不能保证解决寻路、资源加载、GPU 或换页造成的停顿。保护范围内有很多 AI、或很多 AI 同时交战时，降频收益会减少。

## 安装与设置

使用现有通用热更新宿主发布独立模块 `ai-performance`，入口 `Local.AiPerformance.AiPerformanceModule`，版本 1.0.0。48982 项目与测试位于 `source/ai-performance` 和 `source/ai-performance-tests`。没有覆盖旧 48558 主仓库或主辅助核心模块。

配置路径：

`D:/build/BepInEx/plugins/UniversalModHost/state/ai-performance/data/settings.json`

`Enabled=false` 关闭降频。配置每两秒检查一次；非法配置保留上一份有效配置，并节流记录警告。也可把 `modules/ai-performance/module.json` 的 `enabled` 设为 false 完全卸载模块。卸载与热更新无需恢复人物状态，因为模块不修改人物或原生配置。

游戏运行后可查看 `state/ai-performance/status.json` 确认宿主是否加载成功；`data/sensing-status.json` 每 30 秒记录当前进程、UTC 时间、跟踪 AI 数和扫描放行/跳过计数。历史 ready 状态不能证明本轮游戏加载正常，扫描计数也不代表 FPS。

## 验证

- 按 `D:/build` 的 48982 interop 和当前宿主 SDK 进行 Release 构建。
- 23 项策略与调度检查：小规模不降频、最近预算、保护半径边界、远距分段、特殊 AI、战斗与新生宽限、非法配置、累计 delta、恢复原频率、时钟回退、时间槽分散和 16/40/80 AI 的模拟调度。
- 人工 60 次扫描机会/秒、10 秒、全部远距且无交战的纯调度模拟：16 AI 放行 9600/9600；40 AI 放行 10080/24000；80 AI 放行 10879/48000。该模拟仅验证调度行为，原生扫描机会不一定为 60 Hz，不能据此推算帧率或总 CPU 降幅。
- 游戏内加载、远距敌人发现、战斗及帧率验收由用户完成。静态检查、原生逻辑核对和编译通过不等于实机验收。

构建与策略检查：

```powershell
& D:/SPT_Mod_Staging_20261027/dotnet-sdk/dotnet.exe build ai-performance/AiPerformance.csproj -c Release
& D:/SPT_Mod_Staging_20261027/dotnet-sdk/dotnet.exe run --project ai-performance-tests/Tests.csproj -c Release
```
