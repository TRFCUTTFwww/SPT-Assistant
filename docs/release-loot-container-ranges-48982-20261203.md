# 48982 — 物品与容器独立显示范围（2026-12-03）

「视觉 → 物品显示」中的共享范围拆为「物品显示范围（米）」和「容器显示范围（米）」。地面物品扫描、标签与地面弹药详情使用物品范围；容器扫描、标记绘制和活动柜子提示使用容器范围。容器实时锚点更新后也会重新核对距离。

原配置 `[1. ESP] Loot range` 保留并用于物品范围，新增 `Container range`。首次升级且没有容器范围配置时，从当前已保存的物品范围初始化，之后两个设置独立保存、调整和热加载。现有尸体范围、物品详情范围及显示开关继续按各自设置工作。滑块行程沿用现有提示范围，手动输入保留有限 float 数值能力，不新增数值上限。

版本保持 2.4.2。48982 Release 编译成功，0 错误，保留现有 7 条核心和 1 条宿主警告。近期英文界面回归通过，另外检查新增中英文标签与帮助、容器扫描／绘制范围路由和旧值初始化。无需为此次设置拆分新增回归项目。

三个本机核心模块位置均备份后更新，SHA-256 为 `197F8265FF88300CEC3420B21708A1A7D2CDE950131CAB9BA25C5D2A0D29455F`。宿主 generation 27，ready=true、error=null、未回滚。本机配置检查确认原 `Loot range = 20.23` 被保留，新增 `Container range = 20.23`，完成首次初始化。备份与部署记录在 `D:/SPT_Install_48982/loot-container-ranges-20261203`。编译和加载状态不代表游戏内画面验收，显示效果由用户在游戏中验收。

Ground-item and container ESP distances are now independent on Visuals / Item ESP. A new container setting inherits the existing saved loot distance on first use and is saved independently thereafter. Container markers and event cabinet hints use the container distance; loose-item markers and ammunition details retain the item distance.
