# Hot modules / 热更新模块

`universal-sdk` defines `Local.ModHost.IHotModule`. `universal-example` is a minimal implementation. Build the host and SDK with `scripts/Build.ps1`, then install `Local.UniversalModHost.dll` and `Local.ModHost.Contracts.dll` into `BepInEx/plugins/UniversalModHost` while the client is closed.

`universal-sdk` 提供 `Local.ModHost.IHotModule` 契约，`universal-example` 提供最小示例。使用构建脚本后，在客户端关闭时将宿主和契约 DLL 安装到 `BepInEx/plugins/UniversalModHost`。

```powershell
powershell -NoProfile -File scripts/Publish-HotModule.ps1 -HostRoot 'D:/YourSptPath/BepInEx/plugins/UniversalModHost' -Id example -Assembly universal-example/bin/Release/net10.0/Example.HotModule.dll -EntryType Example.ExampleModule -Version 1.0.0
```

Implement lifecycle methods on the module, release owned resources during shutdown, and return false from `CanReload` while an operation must finish. Keep the constructor free of game-side effects. Host, SDK, native library and IL2CPP type registration changes require restarting the client.

模块须实现生命周期方法，卸载时释放自己创建的资源；需要完成当前操作时让 `CanReload` 返回 false。构造函数不应修改游戏。宿主、SDK、原生库和 IL2CPP 类型注册更新仍需重启客户端。

The publishing script writes versioned module files, hashes and an atomic manifest. `-AssetsDirectory` supplies resources; `-PrivateLibraries` supplies private managed dependencies.

发布脚本生成版本目录、文件哈希和原子更新的清单。资源可通过 `-AssetsDirectory` 传入，私有托管依赖可通过 `-PrivateLibraries` 传入。
