# Unity 6 光源屏蔽修复与最高画质配置（2026-11-29）

源码：`D:/SPT_Install_48982/source`。当前安装：`D:/build`，48982 / Unity 6000.5.7f1。本轮基于最新兼容源码，保留已有 NW11、时分秒、AI 导航及编辑窗口通知修复。

## 光源屏蔽

“忽略场景光源”的启用条件仍依赖旧 `BSG.CameraEffects.NightVision` 组件租约。当前游戏使用 RenderStack 夜视，运行诊断确认主相机为 `FPS Camera RS`，全屏夜视启用时旧组件租约仍为空。因此开关可能无法启动光源屏蔽。

改为按全屏、镜内各自的夜视开关与屏蔽开关启动，并共用现有玩家存活、战局、当前相机、开镜与瞄具条件。保留逐相机的原始 Light 强度恢复，不反复启停光源组件。

同时补齐新版 RenderStack 的面光源、管灯、体积光渲染器。移除光照命令缓冲时同步更新原生 `OrderedBufferCollection`，防止其他渲染功能重建顺序时把缓冲重新挂回。恢复时沿用原注入点和原生优先级；体积光已被游戏关闭或缓冲已释放时不重新挂载。关闭通道、离开战局和卸载时执行恢复。

当前运行诊断已记录四个 RenderStack 光照缓冲源、无异常。采样时全屏夜视开启但全屏光源屏蔽关闭，镜内夜视关闭，因此没有实际屏蔽中的缓冲，未执行画面验收或代替用户切换战局开关。

## DLSS 与画质

硬件为 RTX 3060 12GB，游戏原生查询 `IsDLSSModeAllowed(Quality)` 返回 `true`。辅助配置 `Keep clear graphics = true` 每秒检查并强制关闭 DLSS/FSR、恢复原生 TAA 高；现有日志包含相应保存记录。这解释了 DLSS 无法保持开启。

按照用户选择，关闭并持久保存该自动覆盖开关，再通过游戏原生 Graphics provider 应用和保存最高画质。原生保存任务成功，运行值和 `SPT_Runtime/user/sptsettings/Graphics.ini` 回读一致：

| 项目 | 保存结果 |
| --- | --- |
| 分辨率、抗锯齿 | 1920×1080，TAA_High |
| 纹理、阴影 | TextureQuality 2，ShadowsQuality 3；派生 ShadowDistance 80 |
| 云、可视距离、LOD | High、3000、4 |
| 环境光遮蔽 | ColoredHighestQuality |
| 反射、体积光 | SSR Ultra、VolumetricLight Ultra |
| 高质量雾、草地阴影、完整色彩 | 全部开启 |
| 各向异性过滤 | Enable |
| 街区低清纹理 | 关闭 |
| DLSS、FSR2、FSR3、超采样 | 全部关闭，符合原生 TAA 选择 |
| 噪点、色差 | 关闭 |

应用过程中原生设置切换耗时约 30 秒，随后游戏恢复响应、保存完成。刷新率限制、锐化等沿用已有值。DLSS 兼容性检查为只读，没有为了验证而改变用户选择的渲染方式。

未来 2560×1440 比当前多约 78% 像素。12GB 显存有利于高纹理，但不能据此保证 RTX 3060 在所有地图与 AI 数量下全最高仍保持目标帧率；届时可按实际表现使用 DLSS Quality 或调低反射、阴影等开销较大的选项。

## 验证与部署

- 核心 Release 编译：0 错误，7 个既有警告。
- 夜视专项：114 项通过，涵盖设备参数、独立相机、光源恢复、旧组件缺失及新版原生缓冲迁移约束。
- 48982 / AI 迁移回归：16 项通过。
- 通知回归：16 项通过。
- 时分秒回归：17 项通过。
- 热更新 generation 10：`ready=true`、`error=null`、`rollback=false`，新增三个新版渲染器挂钩。
- 三个部署副本及 `last-good.module` SHA-256 一致，保留宿主管理的 `previous-good.module`。
- 热更新及画质保存后的近期日志没有发现本轮光源恢复或画质保存错误。

核心 SHA-256：`8B927FC3B660F3AA630C9D512573BECB070DF15A0BFF5A9A0ECFE8B50A07D821`。

备份：`D:/SPT_Install_48982/before-lighting-dlss-fix-20261129`。运行诊断与画质前后快照保存在该兼容安装目录中。游戏画面、实际光源屏蔽和帧率验收由用户完成；编译、回归检查与运行状态不等于实机画面验收。

## 后续：用户报告暗部色块（16:02 后）

用户说明没有开启夜视，并提供 `D:/aaa/clipboard_2026-11-29_16-03.png`。图片中的墙面和镜片有明显色阶断层；画面位于 Moonlight 客户端窗口中，不能仅凭该图区分原始游戏渲染与串流量化的贡献。图内“现实时间”为 15:51:21，用户随后确认图片拍摄于拉满画质之前，因此本图不能归因于本轮最高画质配置。

检查时游戏进程已退出，未将旧运行诊断当作当前开关状态。最初将 `Graphics.ini` 的 `Ssao` 从 `ColoredHighestQuality` 临时回退为 `HighQuality`；确认截图时点后，恢复 `ColoredHighestQuality`，保持用户请求的最高画质。本机辅助配置仍保存 `[16. Night vision] Enabled = true`；按用户当前不使用夜视的状态，将这一持久开关清为 `false`，避免下次启动自动启用辅助全屏夜视。原生 `PostFx.ini` 为 `EnablePostFx = false`。

夜视持久开关将在下次启动生效。本次没有改变渲染代码，也没有宣称已经修复色阶断层。备份位于 `D:/SPT_Install_48982/before-shadow-color-fix-20261129`。仍需游戏原始画面与 Moonlight 画面对照，以及当前实时辅助夜视状态，才能进一步定位来源。
