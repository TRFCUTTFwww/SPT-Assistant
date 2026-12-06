# 48982 启动阶段区域模式查询修复

客户端启动时首先请求 `/client/game/mode`，此时原生 `GameModeRequestData.SessionMode` 为 `null`（仅查询当前绑定的区域与后端地址，而非请求切换区域）。

修复后将 `null`、缺省或空的 `sessionMode` 视为启动查询：直接返回主账号当前保存的区域与原生 `backendUrl`，不再误触发 `ChangeMode` 写入或创建副存档。

## 验证范围

- 通过已打补丁的 `SptHttpListener` 复现 `sessionMode: null` 请求链路，覆盖主账号与关联槽位的启动查询及显式区域切换，共 111 项隔离检查通过。
- 服务端管理模块热重载至 generation 11（`ready=true`，无错误）后，验证启动查询与启动器引导请求返回有效响应。
