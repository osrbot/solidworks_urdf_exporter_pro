# 安装

## 安装步骤

1. 从[最新正式版页面](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/latest)
   下载 x64 安装包。
2. 关闭所有 SolidWorks 进程。
3. 以管理员身份运行安装包，并选择 English 或简体中文。
4. 重新启动 SolidWorks。
5. 从 `工具 > Export as URDF` 打开插件。

安装 OpenUSD 或 MuJoCo 输出支持时，不需要另外在这台 Windows 电脑上安装 Isaac Sim 或 MuJoCo。

## 升级

升级前完全退出 SolidWorks。先用装配体副本试用新版，版本变化见[更新日志](/changelog)。

插件可迁移存储格式为 1.0 至 1.5 的旧配置。打开**迁移旧版导出配置**窗口后，按以下步骤操作。

1. 先解决缺失的组件，再核对坐标系和轴。未匹配或有多个匹配项时，手动选择正确的对象。
2. 点击**确认迁移**，检查 Link 树、关节限值、质量、惯量和碰撞预览。
3. 保存导出配置。此时插件才会写入 2.0 格式的配置，并保留旧配置。取消迁移不会修改原配置。

旧格式中缺少的参数需要手动核对，详见[旧配置排查](/support/troubleshooting#检测到旧版导出配置)。

以三自由度机械臂为例，核对四个 Link 的七条引用。`prox_link` 的坐标系和轴应分别指向 `Origin_prox_joint` 和 `Axis_prox_joint`。

[![旧配置迁移窗口中四个 Link 的坐标系和轴匹配结果](/screenshots/arm-migration.png)](/screenshots/arm-migration.png)

## 当前使用环境

| 项目 | 说明 |
| --- | --- |
| 操作系统 | Windows x64 |
| 运行框架 | .NET Framework 4.8 |
| 当前主要实机测试 | SolidWorks 2023 |
| 社区原版历史最低版本 | SolidWorks 2018 SP5 |

历史最低版本不表示中间每个 SolidWorks 年份和 Service Pack 都经过测试。

## 安装后找不到菜单

1. 确认安装的是 x64 版本。
2. 完全退出并重新启动 SolidWorks。
3. 在 SolidWorks 插件列表中确认 SW2URDF 已启用。
4. 查看 `%USERPROFILE%\sw2urdf_logs\sw2urdf.log`。
5. 仍无法加载时，按[提问说明](/support/help-and-contribute)提交日志和版本信息。
