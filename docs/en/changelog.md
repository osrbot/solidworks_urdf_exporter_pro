# Changelog

[Latest stable release](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/latest) · [All releases and pre-releases](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases)

## [v20261211](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20261211)

- Fixed a SolidWorks 2024 crash when reading limit mates. The exporter leaves mate selection and suppression unchanged. [Issue #2](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/2) · [PR #4](https://github.com/osrbot/solidworks_urdf_exporter_pro/pull/4)
- The export editor opens even when joint limits are missing. On first load, empty `effort` and `velocity` fields default to `1`. If you clear a field, enter a value before exporting. [Issue #3](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/3) · [PR #5](https://github.com/osrbot/solidworks_urdf_exporter_pro/pull/5)
- In older assemblies with mixed configurations, the exporter reads mass overrides from each component instance’s referenced configuration. It then restores the original active configuration.
- The exporter calculates the automatic base transform directly. This fixes a crash when previewing a linked STEP assembly.
- URDF now uses native geometry for boxes, cylinders, spheres, and component bounding boxes. The previous release, `v20260913`, stored these collision shapes in STL files.

**Verification**  [Afazeni](https://github.com/Afazeni) verified PRs #4 and #5 on SolidWorks 2024. On SolidWorks 2023 SP1, the same STEP assembly exported to ROS 1 with both automatic and manually selected base frames. After frame alignment, the meshes, mass, center of mass, and inertia tensor matched.

**Pending verification**  [Issue #1](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/1) reports an inertia validation error and a crash after dismissing the dialog. Both still need verification with the original assembly on SolidWorks 2025 SP5.

## [v20260913](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260913)

- The exporter restores Link and Joint settings from legacy XML and recalculates poses and inertia from the current assembly.
- You can compare file sizes after mesh reduction. The exporter keeps the original mesh if the result is invalid or no smaller.
- OpenUSD and MuJoCo share base and joint control settings. You can set drive gains separately for each format.

## [v20260906](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260906)

- The exporter reads SolidWorks overrides for mass, center of mass, and inertia.
- If one output format fails, the exporter keeps the files that other formats produced successfully.

## [v20260903](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260903)

- One model configuration supports ROS 1, ROS 2, OpenUSD, and MuJoCo MJCF exports.
- The exporter uses assembly paths to distinguish coordinate systems and axes with identical names in nested components.

## [v20260829](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260829)

- You can preview all eight collision strategies in SolidWorks and inspect the center of mass, principal axes, and equivalent inertia cuboid before export.
- Fixed an issue that pushed footer buttons off screen at 150% and 200% display scaling.

## [v20260629](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20260629)

This release preserves both original installers. The release notes list no feature changes.

---

[View the development history and test records](https://github.com/osrbot/solidworks_urdf_exporter_pro/blob/master/CHANGELOG.md)
