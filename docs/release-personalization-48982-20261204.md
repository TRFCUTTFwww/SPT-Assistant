# 48982 个性化、匹配文字与开发者商人头像

侧边栏新增“个性化”，集中提供“主题与布局”“匹配文字”“左下角文字”“JavaScript”“事件通知”。原配置键和值继续使用，旧页面导航和搜索结果转到新位置。

在“个性化 → 匹配文字”中，每项分别编辑、应用或恢复原始文字。顶部 PVE 区域模式文字、加载进度各阶段和入场倒计时提示分别保存。留空使用游戏原文；百分比、耗时和倒计时数字继续由游戏更新。自定义内容按普通文字显示，没有另设字符数上限。

匹配阶段通过当前客户端的 `EMatchingStage` 枚举生成，共 19 项：`None`、`GameWorldCreating`、`BundlesLoading`、`PoolsCreating`、`MapLoading`、`DataCaching`、`PlayersSearching`、`ServerSearching`、`ServerStartAwaiting`、`GamePreparing`、`ServerConnecting`、`ServerResponseAwaiting`、`LootBundlesLoading`、`LootPoolsCreating`、`SessionStartAwaiting`、`LocalGameStarting`、`PlayersAwaiting`、`SynchronizationWithOtherPlayers`、`GameLeaving`。每个阶段都有独立配置，不使用统一替换文字。

倒计时提供四个独立提示项，对应原生 `GET READY!`、`Deploying in:`、`The Time has Come` 和 `DEPLOYING ON LOCATION`；实际显示哪些提示取决于游戏当前使用的界面。修改仅作用于匹配与倒计时界面的对应标签。清空配置或卸载模块时恢复原文和原始富文本设置。

开发者商人克隆猎人数据时继承了头像地址。现在固定使用独立地址 `/files/trader/avatar/local-developer.png`，保留用户现有的蓝白图标，并保留旧自定义头像地址的路由别名。注册图片路由时匹配 SPT 原生的去扩展名查询规则。服务端主模块内嵌默认图片，仅在用户图片缺失时补齐，不覆盖现有图片。管理热模块支持在运行中的服务器补注册图片路由。

## 验证与安装

- 48982 客户端 Release 编译通过，0 错误，7 个已有警告；现有版本检查 41 项及本地化检查通过。
- 服务端主模块和管理模块 Release 编译通过，0 警告、0 错误；开发者商人检查 17 项通过，测试项目有既有 nullable 警告。
- 生产服务器 6969 与独立测试服务器 6970 的新旧两个头像地址均返回 HTTP 200、`image/png`。返回数据与现有图片完全一致：1,124,137 字节，SHA-256 `816346f6fac368db979f52bc4112cec34a4227e15e25efd8e1dc9c844c5cde6e`。原生商人设置接口返回新头像地址，商品接口仍有 32 件商品。
- 安装服务端两个组件并热加载管理模块，保留替换前文件；生产服务端未因本次修改重启。独立测试服务器在验证后停止。
- 客户端核心同步到三处模块路径，校验一致并通过现有宿主热加载；就绪，无回滚或错误。没有给用户预填测试文案。
- 编译、接口验证和热加载就绪不代表实机画面验收。各加载阶段、入场倒计时及商人头像的游戏内显示由用户确认。已打开的游戏可能缓存商人资料和旧头像，重新进入游戏后刷新。

本地安装、备份及验证记录位于 `D:/SPT_Install_48982/personalization-20261204`，不提交游戏文件、存档或运行日志。
