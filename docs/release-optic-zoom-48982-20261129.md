# 修复 48982 光学瞄具超倍率失效

48982 的 RenderStack 瞄具管理器仍保留旧 `IOpticCameraManager.Updater` 接口，但原生实现直接返回空。迁移代码继续依赖这个接口并挂接旧 `OpticComponentUpdater.LateUpdate`，导致 Alt+滚轮无法取得当前瞄具更新器。

- 48982 从 `OpticCameraManagerRs._opticUpdater` 获取实际的 `OpticCameraUpdaterRs`，在它的 `LateUpdate` 前后处理输入及相机接受范围；从该更新器获取当前变倍控制器。
- 定倍镜使用 `OpticSettings.CameraModule.Discrete`，调用新版原生 `CopyComponentFromOptic` 应用 FOV，并立即恢复原始参数。变倍镜尚未初始化控制器时等待初始化，不使用其内置定倍默认值替代。
- 48558 保留原来的更新器与瞄具数据路径。保持 Alt+滚轮操作、原生倍率切换、灵敏度缩放、退出开镜、关闭开关与卸载恢复行为。

## 验证

- 修改前的 48982 代码在“旧 Updater 返回空”的回归场景中失败；修复后通过。
- 原生倍率流程测试：48558 共 41 项，48982 共 45 项通过，覆盖变倍镜、定倍镜、端点切换、灵敏度、相机限制、初始化等待、输入隔离及卸载恢复。
- 两版客户端核心 Release 构建通过；定向 Probe 的真实游戏程序集接口检查通过。
- Win11-GPU 当前运行目录为 `D:/build`，兼容源码为 `D:/SPT_Install_48982/source`。已同步修复、备份原模块并热更新；宿主确认新模块哈希、`ready=true`、`error=null`、`rollback=false`。
- 当前未进入战局；上述结果不代表游戏内画面和实际变倍效果已验收。请开镜按 Alt+滚轮，并检查原生倍率切换和重新开镜后的恢复。
