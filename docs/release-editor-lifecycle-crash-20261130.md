# 编辑器清理、高亮与撤离快照崩溃修复（2026-11-30）

## 已定位的崩溃

Win11-GPU 于 15:15 的 Windows Application 1026／1000 记录显示：
CornerVersionControl.Tick → StartScript → CornerGameSnapshot.ReadFrame/CaptureRaid/ReadExits → ExfiltrationController.EligiblePoints(Profile) → il2cpp_runtime_invoke，异常为 0xc0000005。

模组的撤离面板与角落脚本快照不再调用原生 EligiblePoints／SecretEligiblePoints 返回数组接口。PMC 从现有撤离数组、出生入口和 Chance 读取分配；Scav 读取 EligibleIds；暗号撤离读取 EligibleForPmc。保留本地强制撤离合并与原生撤离触发行为。读取过程不执行原生查询对未命名撤离点的重命名副作用，也不增加该原生接口的 detour。

## 尸体完整删除

对本机 48982 的原生代码检查确认：GameWorld.DestroyLoot 负责库存和世界注销，但 Corpse.Kill 仅调用 PlayerBody.Dispose，没有销毁 GameObject；这会留下可交互的碰撞壳。

新增共用 CorpseRemoval：核对当前战局与尸体登记，保护本机玩家和存活角色；注销仍登记的死亡人物；执行原生 DestroyLoot，再停用碰撞体并移除碰撞映射，停用并销毁尸体对象，刷新选择及显示缓存。面板清理、世界编辑器删除、尸体复活后的旧尸体清理和放置失败回收使用同一入口。删除撤销仍使用此前捕获的独立物品／外观／姿势快照。

## 准星目标高亮

移除额外复制的 SkinnedMeshRenderer／MeshRenderer。高亮直接覆盖目标原有 Renderer 的全部材质槽，动画、LOD、蒙皮和混合形状由原渲染器处理；不改共享材质资源。移开准星、切换目标和卸载时逐槽恢复仍由高亮占有的材质，保留外部替换的槽。

目标身上的武器／附件碰撞不再抢占整个人物目标；短暂空射线使用 0.10 秒容差，避免目标边缘的小幅命中变化造成高亮反复重建。红色选中材质优先显示完整目标。

## 验证与实际边界

- 48558、48982 Release 构建通过；两版各通过 11 项尸体清理及高亮生命周期检查。撤离检查覆盖入口规则和全程序集（含嵌套回调）禁用危险查询的扫描。
- 两版投影 46／50 项、HUD 各 79 项和瞄具贴图回归通过；最终输出坐标修正保留。
- 冷启动新核心成功，宿主 ready=true、error=null、rollback=false、cleanupUnsafe=false。
- 原生 Unity 材质检查 5 项通过：覆盖全部材质槽、不复制渲染器、正常材质恢复、保留外部槽更新、不破坏原对象。
- 当前新战局已连续完成 300 次撤离分配读取，无该调用路径的访问冲突。该检查只验证修复路径，不等同于保证所有来源的崩溃均已排除。
- 用户在修正版重启并再次进局后反馈“可以了”。自动临时副本检查曾在编辑器尚未激活时被前置条件拒绝，未执行删除，不计为自动验证通过；已为后续检查补充编辑器 Active 条件。
- 检查模块源代码位于 editor-lifecycle-runtime-checks，通过现有 UniversalModHost 运行；默认不随正常安装启用。corpse-check.request 仅测试临时副本，不删除源尸体。检查结束已禁用临时模块。

日志、转储、安装备份和本机验证报告保存在 Win11-GPU 的 D:/SPT_Install_48982/projection-upscaler-review-20261130，不加入仓库。