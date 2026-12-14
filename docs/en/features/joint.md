# Joint Properties

The Joint page has three tabs: Basic, Limits and Safety, and Mimic. Each tab edits only the Joint selected in the list on the left.

## Basic

Confirm the following:

- Parent Link and child Link.
- Joint name and type.
- SolidWorks reference coordinate system.
- Axis of motion.
- Joint origin position and orientation.

The coordinate system and axis selectors each use a full row so long component paths remain readable. Coordinate values come from SolidWorks reference geometry. If the direction does not match the mechanical design, correct the reference geometry in the model.

For `prox_joint`, check the parent and child links, then verify that the reference frame and axis belong to that joint.

[![The continuous joint prox_joint connects base_link to prox_link](/screenshots/arm-joint.png)](/screenshots/arm-joint.png)

## Limits and Safety

| Field | When to enter it |
| --- | --- |
| Lower and upper limits | Required for `revolute` and `prismatic`; not needed for position-unbounded `continuous` Joints |
| Torque or force | Every movable Joint needs a reasonable positive value |
| Speed | Every movable Joint needs a reasonable positive value |
| Friction and damping | Enter known values; leave blank when unknown |
| Calibration and safety controller | Enter only when downstream software uses these URDF fields |

For `revolute`, `continuous`, and `prismatic` joints, the editor fills in missing `effort` and `velocity` limits with `1` when it opens. Check both values against the joint specifications. If you clear either field, you must enter a positive value before export.

[![Joint limits and safety](/screenshots/joint-constraints.png)](/screenshots/joint-constraints.png)

## Mimic

Enable Mimic only when one Joint explicitly follows another. Select the source Joint and confirm the multiplier and offset. Do not enable Mimic for ordinary serial Joints.

## Check before export

- Confirm rotation and translation directions.
- Confirm units: radians, metres, newtons, or newton-metres.
- Distinguish correctly between `continuous` and bounded `revolute`.
- Confirm that limits match the real mechanical range.
