# 本阵营撤离启用与原生 O 列表同步（2026-11-30）

## 已确认的原因

当前 48982 Streets 战局原生列表只有 5 条缓存记录，模组面板的 18 条去重地图记录不等同于本玩家可撤离列表。院子 E8_yard（Chance=40）已被权限覆盖标为“强制”，但原生状态仍为 NotPresent，触发物体和 _root 都未激活。用户实际进入无反应，与该运行状态一致。

此前撤离查询崩溃修复改为安全读取已加载数组，保留了权限覆盖，却没有补齐原生启用及列表缓存。此次不恢复曾崩溃的 EligiblePoints/Profile 或 SecretEligiblePoints 原生数组调用和返回数组 detour。

## 修复范围

- 未分配的本阵营出口继续通过原生 EligibleEntryPoints 和 InfiltrationMatch 获得本地权限。
- 已加载、Chance>0、无定时与机关限制的 NotPresent 普通出口，调用游戏 SetInitialStatus 完成实际启动；由原生状态 setter 激活触发物体、根物体和正常撤离事件。
- 本阵营 Scav 的 EligibleIds 通过原生 AssignScavIdToPoint 分配，同时正确处理 Pending 状态；不增加跨阵营控制。
- Chance=0、无效 Chance 不获得“强制”权限；Streets E6 是当前地图禁用点，不打开场景中未注册的旧重复触发器。
- 为本玩家安全分配集合中缺失的出口创建原生 ExitTimerPanel，加入当前 TimerPanel 的字典；同时覆盖原本已分配但缓存遗漏的出口。保留原有行，避免重跑 SetTime、重置战局时间或替换原生返回数组。
- 仅移除模组创建且仍持有所有权的行。关闭强制或热卸载时恢复本模组启动的状态；不覆盖游戏后续状态变化、不打断已进入的本地正常撤离。
- 付款、列车、秘密撤离、机关和定时启动流程保留。用户明确放弃跨阵营功能；旧配置的遗留键不重新接入。

## 验证

- 48558、48982 Release 构建通过；各 25 项撤离权限、生命周期与全程序集危险查询检查通过，各 11 项编辑器/尸体/高亮回归通过。
- 在 Win11-GPU 原战局热更新成功；没有重启游戏。
- 实测 E8_yard 从 NotPresent 变为 RegularMode，触发物体与 _root 都为 active，InfiltrationMatch=true。受损房屋、污水河、倒塌吊车、展览馆检查站同步进入原生列表。
- 用户再次测试院子后反馈“好了”。该反馈是实际触发验证；其他地图、所有特殊撤离条件以及 Scav 战局尚未逐个实测。
- 可复用只读运行检查保存在 exfil-runtime-checks，使用现有 UniversalModHost；读取分配、原生列表、物体状态、Entered 与原生 extraction scenario，不自动移动或撤离玩家。检查后禁用临时模块。

最终部署 SHA-256：B4B4433F3493BE15C5F5803A00DC26F706A0B753BC6EF9FCAA1C978D3C2E6A09。宿主 generation=4，ready=true、error=null、rollback=false、cleanupUnsafe=false。2026-11-30 08:27:56 UTC 的最终局内采样确认原生列表 11 条（含尚未发现的秘密撤离缓存），包括补齐的 E9_sniper；院子保持 RegularMode 与 active。后续退出局内时列表为空属于当前界面状态，不作为局内回归失败。临时诊断模块已停用。
