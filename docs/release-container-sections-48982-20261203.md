# 2.4.2 — 编辑模式容器分区重刷（48982，2026-12-03）

进入编辑模式，选中柜子或其他容器，打开右键菜单的“重新生成物品（自定义配置）”。四抽屉柜等具有多个独立交互库存的容器现在显示分区标签，按模型内从上到下、从左到右排序；同时选择多个容器时，标签带容器序号。分区列表支持滚动，数量不截断。

每个分区独立设置候选物品、抽取次数、概率权重和战局中找到标记。切换分区保留原始输入，包括尚未填写完整的数字。本局内关闭再打开窗口也保留各分区草稿；离开战局、玩家状态重置或模块卸载时清理，不保存为下一局地图配置。新容器放置使用原有独立配置草稿。

- “只生成当前分区”只替换当前抽屉或分区的库存；次数为 0 时显示“清空当前分区”。
- “按各自配置生成全部”先校验所有分区配置和目标，再逐个加入现有异步队列；无效配置提示对应分区，不在配置校验失败前提交部分队列。
- “当前配置复制到全部分区”可统一设置，复制后的候选项和权重彼此独立，仍可逐个调整。

实际生成继续受游戏原生容器容量限制；不新增候选项、分区、队列或可编辑数值的人为上限。队列保存独立配置快照，继续检查战局、玩家、容器身份、库存根身份及交互占用。服务端配置重刷、整柜移动、旋转、复制、删除和开关保持原有流程。

验证：48982 核心 Release 编译成功，0 错误，保留原有 7 条核心警告。容器编辑检查通过，包含独立设置、单区清空、深复制、排队快照、未完成输入、数值边界、明确分区队列路由、关闭和战局重置生命周期及已安装原生接口。近期英文回归（含新增分区界面）、13 项编辑器生命周期检查和 21 项功能数值/列表完整性检查通过。

本机三个核心模块位置均已备份并更新；SHA-256 为 `B2AF971407600A8A10F910FF342CBFAD6F706BBA80F52400815CACD5A45E2331`。宿主加载 generation 21，ready 为 true，error 为 null，未回滚。备份位于 `D:/SPT_Install_48982/container-sections-20261203/before-20261203-183641`。

以上编译、检查与加载状态不代表实机界面或战局验收。抽屉对应关系、窗口布局和实际重刷效果由用户在游戏中验收。版本保持 2.4.2。

World editor custom loot regeneration now keeps an independent draft for each native container compartment. Select a tab to configure its item pool, rolls, weights and found-in-raid flag; generate only that compartment, or queue all using their own settings. Copying the current settings to all compartments creates independent values. Drafts survive dialog reopening within the raid and are cleared on reset/unload. Release compilation, focused container/editor/localization and full-range checks passed; native gameplay and visual acceptance remain with the user.
