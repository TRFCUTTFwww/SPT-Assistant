# DLSS／FSR 的 ESP 投影适配

## 改动

48982 使用 RenderStack 负责时间抖动与超分辨率。渲染结束后，该框架会恢复 Unity 相机的投影状态；只在 IMGUI 中读取相机，或只比较 Unity 的 jittered / non-jittered 投影，并不能确保取得该帧实际场景使用的镜头。

本次从当前主相机对应的 `CameraRenderer.CameraData` 读取同帧 shader 常量：`View` 与 `NonJitteredViewProjection`。投影先还原 GPU render-texture 的 Y 方向，再直接映射到显示输出的物理像素。内部输入尺寸只用于校验与诊断，不用固定 DLSS／FSR 质量倍率二次缩放坐标。所有使用 `OverlayProjection` 的人物、物品、撤离点等屏幕标记共用此路径。

相机回调覆盖 pre-render 和 post-render；后者可取得渲染器本帧最终缓存，不依赖回调订阅顺序。上一帧或输出分辨率变化前的缓存不再用于当前目标。物理输出尺寸明确读取 `UnityEngine.Screen`，避开菜单的逻辑缩放尺寸。缺少当前 RenderStack 数据时保留 Unity 相机回退；48558 继续使用既有 Unity 稳定投影路径。

倍镜中的世界几何方框与原生人物染色沿用各自的场景渲染路径；此次修改针对屏幕投影，不据此宣称它们已完成所有超分组合的画面验收。没有添加原生方法 detour，也没有修改渲染器、超分或游戏画质参数。

## 验证

两版 Release 构建通过（48558、48982）。通过 48558 的 28 项、48982 的 31 项投影检查，覆盖 GPU Y 方向、物理输出、屏幕外和相机后方目标、非法坐标、帧／分辨率过期缓存、同帧 RenderStack 数据源和模块回调卸载。两版各通过 9 项撤离逻辑安全检查；83 项弹药／配置／缩放回归检查通过。

当前客户端关闭时安装新版核心，保留旧核心备份。尚未完成 DLSS／FSR 的局内视觉验收。游戏内画面和战局功能由用户验收；静态检查、公式检查或构建成功不能替代实机画面对齐验证。

## 本机 SPT 升级

按用户要求安装 Win11-GPU 下载目录中最新的 `SPT-BLEEDINGEDGEMODS-5.0.0-48982-2ed6fc3-20261129.7z`。归档 SHA-256 为 `6F0490DC746E134518D3DF707BEFDF39CBBE0467D5E2AEF4EDA06841E61FE69C`。

安装前关闭游戏与启动器、停止服务端，对 SPT_Runtime、BepInEx、dotnet 与启动文件做完整备份。增量替换 32 个发生变化的包内文件，保留 3 份存档、现有 MOD、BepInEx 配置，以及 hideout/http/inraid/insurance/seasonalevents/weather 六份本机配置；安装前后检查存档哈希。新版服务端启动后确认 Commit 为 `2ed6fc3`，监听 127.0.0.1:6969，现有服务端 MOD 已加载。

游戏原生补丁和相关 IL2CPP 运行库与前包一致，不重新套用游戏补丁。完整备份和安装清单位于本机 `D:/SPT_Upgrade_48982_2ed6fc3_20261130`，不把游戏、存档或配置加入代码仓库。保留此前的中等细节和原生渲染设置，由用户选择 DLSS／FSR 模式进行画面对齐验收。
