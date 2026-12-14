# 更新日志

[下载最新稳定版](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/latest) · [查看所有版本（含预发布版）](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases)

## [v20261211](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20261211)

- 修复 SolidWorks 2024 读取限位配合时的崩溃。读取关节限位时，配合的选择和压缩状态保持不变。[Issue #2](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/2) · [PR #4](https://github.com/osrbot/solidworks_urdf_exporter_pro/pull/4)
- 关节限位缺失时仍可打开导出编辑器。首次打开时，缺失的 `effort` 和 `velocity` 默认填入 `1`。手动清空后，必须补填才能导出。[Issue #3](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/3) · [PR #5](https://github.com/osrbot/solidworks_urdf_exporter_pro/pull/5)
- 旧装配体混用多个配置时，导出器按每个组件实例引用的配置读取质量覆盖值，随后恢复原先的活动配置。
- 自动生成基座坐标系时直接计算坐标变换，修复预览外部链接的 STEP 装配体时发生的崩溃。
- URDF 中的长方体、圆柱体、球体和组件包围盒改用原生几何体。上一版 `v20260913` 以 STL 文件表示这些碰撞形状。

**实机验证**　[Afazeni](https://github.com/Afazeni) 在 SolidWorks 2024 上验证了 PR #4 和 #5。在 SolidWorks 2023 SP1 上，同一 STEP 装配体分别用自动生成和手选的基座坐标系完成了 ROS 1 导出。对齐坐标系后，两次导出的网格、质量、质心和惯量张量一致。

**待验证**　[Issue #1](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/1) 中报告的惯量校验报错和关闭弹窗后的崩溃，仍需在 SolidWorks 2025 SP5 上用原装配体验证。

## [v20260913](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260913)

- 支持恢复旧版 XML 中的 Link 和 Joint 设置，并从当前装配体重新计算位姿和惯量。
- 网格精简后可对比文件大小。若结果无效或文件没有变小，导出器保留原网格。
- OpenUSD 和 MuJoCo 共用基座和关节控制设置，驱动增益可分别填写。

## [v20260906](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260906)

- 导出器会读取 SolidWorks 中手动覆盖的质量、质心和惯量。
- 同时导出多种格式时，若某一格式单独失败，其他格式已成功导出的文件会保留。

## [v20260903](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260903)

- 同一套模型配置可导出 ROS 1、ROS 2、OpenUSD 和 MuJoCo MJCF。
- 导出器按装配路径查找参考几何体，可区分嵌套组件中的同名坐标系和轴。

## [v20260829](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260829)

- 导出前可在 SolidWorks 中预览八种碰撞形状生成方式的结果，还可检查质心、惯量主轴和等效惯性长方体。
- 修复高分辨率屏幕上使用 150% 或 200% 缩放时，底部按钮超出屏幕的问题。

## [v20260629](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260629)

此版本保留了两个原始安装包。发布说明未列出功能变更。

---

[查看工程开发记录和测试详情](https://github.com/osrbot/solidworks_urdf_exporter_pro/blob/master/CHANGELOG.md)
