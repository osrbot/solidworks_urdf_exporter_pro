<script setup>
import ArmGeometry from '../../.vitepress/theme/ArmGeometry.vue'
</script>

# Appearance

The Appearance page controls display colors only. It does not affect Collision or Inertial calculations.

[![Link Appearance page](/screenshots/link-appearance.png)](/screenshots/link-appearance.png)

## Check component assignments with color

Give adjacent links different colors. Color boundaries should follow the joints. The base is gray, the two arm segments are blue and teal, and the end effector is orange. If a moving part takes the color of the wrong segment, check the [Link tree](/en/features/link-tree).

The illustration uses the [sample arm URDF and STL files](https://github.com/osrbot/solidworks_urdf_exporter_pro/tree/master/examples/3_DOF_ARM/3_DOF_ARM_description). Colors identify links and boxes illustrate a collision approximation. The original URDF uses mesh collisions.

<ArmGeometry />

## Fields

- **URDF material ID**: generated consistently from RGBA values so identical colors share a material. It normally does not need manual editing.
- **Red, Green, Blue, Alpha**: each value ranges from 0 to 1.
- **Choose Color**: sets RGBA values with a color picker.
- **Auto Color**: generates distinct colors based on Link depth.

## Recommendations

- To preserve design colors, first check the RGBA values read by the plugin.
- To distinguish a kinematic chain quickly, use Auto Color.
- Alpha 1 is opaque. Before lowering it, confirm that the target viewer supports transparent materials.
- Check colors again in the target viewer after export because lighting and material rendering differ between viewers.
