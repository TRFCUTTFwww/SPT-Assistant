# 48982 启动器引导与未认证路由修复

在原生角色区域路由中，未携带已知存档会话的请求（例如启动器在登录前拉取 `/singleplayer/bundles` 或残留旧 Cookie 的请求）不能调用会抛出异常的 `SaveServer.GetProfile`。

改为在进行角色映射和区域切换前先使用非抛异常的 `ProfileExists` 检查，将无对应存档的引导请求保留在原生的 HTTP 处理路径上。

## 验证范围

- 通过实际的 `SptHttpListener` 异步监听链路覆盖空会话、过期会话、尚无存档时的启动引导及未认证模式请求，共 93 项检查通过。
- 服务端管理模块热重载至 generation 10（`ready=true`，无错误）后，验证携带与不携带 Cookie 的 `/singleplayer/bundles` GET/POST 请求均返回 HTTP 200 与完整 JSON。
- 游戏启动流程与界面表现仍由用户实机验收。
