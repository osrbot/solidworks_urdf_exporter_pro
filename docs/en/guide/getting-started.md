<script setup>
import ArmGeometry from '../../.vitepress/theme/ArmGeometry.vue'
</script>

# Quick Start

Follow the [three-joint arm example](https://github.com/osrbot/solidworks_urdf_exporter_pro/tree/master/examples/3_DOF_ARM) to export a ROS 1 package. Copy the entire example folder, then open `3_DOF_ARM.SLDASM` so SolidWorks can find its parts. The screenshots use the Chinese interface. Select an image to open it at full size.

## 1. Prepare the assembly

- Use a saved assembly. For the first test, work on a copy.
- Resolve lightweight components so the exporter can access every body involved.
- Assign a material or density to each part, then check mass and center of mass in SolidWorks.
- Rebuild and save the assembly.

## 2. Build the Link tree

Open `Tools > Export as URDF`. Create the root Link, then assign components to each Link. A component should belong to only one Link, and the parent-child structure should match the real mechanism.

If the [migration dialog](/en/guide/installation#upgrade) opens, check the saved references. Select `base_link`. Only the base should turn blue. Expand the tree and follow `base_link`, `prox_link`, `dist_Link` and `effector_link` in order. Choose **Preview and Export**.

[![The selected base is blue and the tree shows all four arm links](/screenshots/arm-links.png)](/screenshots/arm-links.png)

[View the Link tree page](/en/features/link-tree)

## 3. Configure Joints

For every non-root Link, confirm the parent and child Links, Joint name, type, reference coordinate system, and axis of motion. Movable Joints also need a force or torque limit and a speed limit. Joints with bounded travel also need lower and upper position limits.

Select `prox_joint`. Check that `base_link` is the parent and `prox_link` is the child. This joint uses `Origin_prox_joint` and `Axis_prox_joint`. Check the remaining joints and choose **Next**.

[![The continuous joint prox_joint connects base_link to prox_link](/screenshots/arm-joint.png)](/screenshots/arm-joint.png)

[View the Joint properties page](/en/features/joint)

## 4. Check inertia

Confirm that mass, center of mass, inertia tensor units, and directions are correct. The equivalent inertia body can help with inspection, but the values and export report remain the final reference.

Select `base_link` on the **Inertia** tab and check that its frame is `Origin_global`. Keep the model mass for this first export and check the remaining links.

[![Inertia tab with the base frame, center of mass, inertia tensor and mass calibration](/screenshots/arm-inertia.png)](/screenshots/arm-inertia.png)

The exporter reads effective SolidWorks mass properties, including mass, center of mass, and inertia overrides. A whole-subassembly override cannot be split across Links; assign the complete subassembly to one Link to use it.

Enter measured mass in kg and enable **Calibrate inertia with measured mass** to scale the full tensor by `measured mass / source mass`, preserving COM, principal directions, and equivalent cuboid dimensions. This assumes the source model's relative mass distribution is credible. Manually entered tensors and explicit SolidWorks inertia overrides are not automatically scaled.

Enter the total measured mass of the whole Link; it is never written back to SolidWorks parts or assemblies. Enable calibration directly. Legacy values, manual tensors, and SW inertia overrides require confirmation before calibration from the SW source, keeping entered mass and COM. **Clear Link calibration and edits** discards exporter edits without changing SW overrides; it is not a prerequisite for calibration. An open preview refreshes and uses the same final values as all targets. Non-positive mass and physically invalid inertia still block export.

Initial **Preview and Export** preparation and pre-export inertia validation can still be slow. SolidWorks may temporarily stop responding during mass calculations. This remains a known limitation; temporary unresponsiveness alone does not establish that export has failed.

[View the inertia page](/en/features/inertia)

## 5. Set collision and appearance

Visual geometry is for display; Collision geometry is for contact. Prefer collision geometry that is simple while preserving important contact features. On the Appearance page, you can set RGBA values or color Links automatically by hierarchy.

STL target triangle reduction is shown as a percentage: 0% means no decimation, 50% targets removal of half the triangles, and 100% means maximum simplification within shape safeguards, not an empty mesh. Shape preservation may prevent reaching the target; use actual statistics in the export report.

Select **Show collision boxes** and look at the corners around the round base. A box extends beyond the physical part and can make contact early. This illustration colors each link separately and uses boxes to demonstrate an approximation. The original example URDF uses mesh collisions.

<ArmGeometry />

[View Visual and Collision](/en/features/collision) · [View Appearance](/en/features/appearance)

## 6. Select output

New export configurations select all four targets by default: ROS 1, ROS 2, OpenUSD, and MuJoCo MJCF. Existing explicit selections and the URDF-only legacy path retain their choices. Keep at least one target selected; clearing formats you do not need reduces export time and keeps the output directory uncluttered.

For this example, select only **ROS 1**, set the output name to `robot_3_dof_arm` and export the URDF with meshes. Look for `ROS1/robot_3_dof_arm` in the output directory.

[![Model and Export with only ROS 1 selected and the output named robot_3_dof_arm](/screenshots/arm-ros1.png)](/screenshots/arm-ros1.png)

[View the Model and Export page](/en/features/export-page)

## 7. Review the reports

Start with the completion summary. ROS packages contain `config/export_report.md`; OpenUSD and MJCF contain `export_report.json` inside their target directories. Review the corresponding name maps as well. Error messages identify the affected location and suggest the next step.

Multi-target export shows success or failure for each format. A failed format does not discard other successful outputs. Any retained old output for a failed target is marked as not updated in this run; do not count it as a new successful result. If recovery is required, inspect the directories as directed by the error details rather than assuming the old output is intact.

After a partial failure, the export form stays open so you can select only failed formats and retry. Assembly-reading or common model-validation failures still stop the whole export; cancellation or serious errors may also interrupt remaining targets. For inertia validation failures, use the path in the error message to locate the retained diagnostic CSV.

## 8. Verify in the target tool

Check appearance, collision geometry, inertia, axis directions, and motion ranges in the actual ROS, Isaac Sim, USD Viewer, or MuJoCo environment. A successful export means the files passed the plugin checks; it does not mean that controller and task parameters are already tuned.
