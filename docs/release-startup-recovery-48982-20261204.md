# 48982 启动恢复与原生赛季/活动改动撤回

在原生角色区域路由下，尚未完成角色创建的空赛季账号被直接送入 `GameStart` 的存档修复流程，而 `ProfileFixerService.FixOrphanedInsurance` 假定存档已是完整角色，导致空引用报错并阻断启动。

为彻底恢复稳定的 PVE 启动行为，将客户端与服务端源码回退至 `7b91667f8b72c39a5257014d56c55eea29575e58` 对应的状态，撤回原生区域切换、赛季侧边栏、活动热切换及黑狐实验室联动改动，同时保留无关的工作区修改与已有存档数据。

## 验证范围

- 部署回退后的客户端与服务端管理模块并核验 SHA-256，确认双方热加载状态均为 `ready=true` 且无错误。
- 验证服务端的 `/singleplayer/bundles` GET/POST、`/client/game/mode`（PVE）、`/client/game/start`、`/client/game/config` 与 `/client/game/profile/list`（完整 PMC 与 Scav 数据）均正常返回。
- 客户端与管理模块隔离编译均为 0 错误。
