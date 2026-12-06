# 48982 编辑模式跨地图容器加载修复（2026-12-06）

本机日志显示，第一个容器模型加载后，抽屉柜等后续模型反复加载失败，Unity 报错：

```text
another AssetBundle with the same files is already loaded
```

检查发现，各容器的 CAB 名称及资源文件名没有重复，但 59 个本机容器包中有 58 个把资源流排在 UnityFS 目录首项、CAB 序列化主文件排在最后。原生模型包以标记为 serialized file 的 CAB 主文件开头。本次恢复该目录布局，保留原来的 CAB 名称、资源路径和文件标记；不修改资源哈希算法。

`scripts/ContainerBundleLayout.py` 为两个本机模型生成脚本提供共同的封包和重新解析检查，确保 CAB 主文件位于首项。`scripts/Repair-ContainerLibrary.py` 可把现有本机库修复到独立空目录：先核对原目录清单的 SHA-256 与文件长度，按原始字节封包，再验证所有内嵌数据、模板索引和跨包文件名。工具不修改来源库；生成的游戏资源不得提交或分发。

```powershell
python scripts/Repair-ContainerLibrary.py --library <现有模型库> --output <独立空目录> --modules <UnityPy所在目录>
python scripts/tests/test_container_bundle_layout.py --modules <UnityPy所在目录> -v
```

本机验证与安装记录：

- 7 项二进制回归通过：资源首项拒绝、CAB 首项压缩往返、多数据块内容与文件标记保留、重复封包稳定、无资源流模型，以及缺失／多个／无 CAB 名称的主文件拒绝。
- 完整检查 59 个容器包，修复其中 58 个的文件顺序；其余包无需重排。全部 5,756 个原生对象和 1,261 段资源流的内嵌数据逐字节保留，1,261 处资源流引用的 CAB 路径与偏移范围有效，跨包内部文件名无重复。
- 从当前 48982 安装重新生成 `578f87b7245977356274f2cd` 抽屉柜（来源 `level391`），生成和重新解析通过。生成器不加载或运行来源地图场景。
- 备份并替换 `D:/build/BepInEx/plugins/LocalSpt5ESP/container-library` 的本机资源与清单；原库、暂存资源和验证记录保存在仓库之外的 `D:/SPT_Install_48982/container-cross-map-20261205`。本次不需要更新客户端核心模块或服务端组件。

上述验证检查封包结构和数据完整性，尚未代替游戏内验收。用户可在编辑模式中连续选择多个不同来源地图的容器，检查模型加载、预览、放置、交互，以及切换战局后再次加载的效果。
