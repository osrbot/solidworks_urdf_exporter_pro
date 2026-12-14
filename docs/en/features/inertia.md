# Inertia

The Inertia page shows the current Link's mass, center of mass, and inertia matrix in the selected coordinate system.

## What should you check?

- **Link coordinate system**: the frame in which inertia and center of mass are expressed.
- **Origin**: the center of mass position and orientation relative to the Link frame.
- **Mass**: measured in kg and must be greater than 0.
- **Inertia matrix**: measured in kg·m² and containing `ixx`, `iyy`, `izz`, `ixy`, `ixz`, and `iyz`.

Symmetric matrix terms are shown explicitly as `iyx = ixy`, `izx = ixz`, and `izy = iyz` to make clear that they are not separate inputs.

Select a link on the left. Check its frame, mass and inertia tensor. Use the equivalent inertia cuboid to inspect how the mass is distributed.

[![Inertia tab with the base frame, center of mass, inertia tensor and mass calibration](/screenshots/arm-inertia.png)](/screenshots/arm-inertia.png)

## Use measured mass

Set materials, density, or **Override Mass Properties** in SolidWorks first. The exporter reads
effective mass, COM, and inertia for the selected components. A subassembly with a whole-subassembly
override must belong to one Link; its aggregate override cannot be guessed for several Links.

You can also enter the weighed mass here. With **Calibrate inertia with measured mass** enabled,
the full matrix scales by `measured mass / source mass`. Changing 2 kg to 3 kg multiplies every
tensor entry by 1.5 while preserving COM, principal directions, and equivalent cuboid dimensions.

This assumes the source model's relative mass distribution is credible. Fix material distribution,
ballast, and component placement in SolidWorks when that assumption is wrong.

Enter the measured total mass of the whole Link, which may contain several parts. Calibration is
stored only in the exporter configuration; it never writes back part or assembly mass, materials,
density, or SolidWorks override settings.

Enter mass and enable calibration directly; no reset is required. Legacy values, manual tensors,
and explicit SW inertia overrides stay unchanged by default. Enabling calibration asks for confirmation
before using SW inertia as the source, retaining the entered mass and COM. Declining keeps existing values.

**Clear Link calibration and edits** discards the Link's mass, COM, and inertia edits and rereads SW
effective properties. Valid mass edits and calibration changes refresh an open preview. Preview and
all targets use the same final values; proportional calibration correctly keeps cuboid dimensions
unchanged. Non-positive mass and physically invalid inertia still block export.

## Change the Link frame

After a frame change, manual COM and inertia values are transformed into the new frame during preview or export preparation. Repeated saves do not repeat the transformation. If the previous frame cannot be resolved, the draft is retained and an error is shown rather than assuming it matches the assembly frame. Resolve the reference, then check the transformed values and preview. Switching Links clears inertia and collision previews while retaining the entered mass.

## Show the equivalent inertia body

Click **Show Equivalent Inertia Box** to inspect its position and orientation in SolidWorks. This preview helps reveal obvious coordinate or unit errors; it does not replace the original geometry.

## Common problems

- Mass is 0: check part materials, density, and excluded components.
- Center of mass is far outside the model: check the Link coordinate system and component transforms.
- Inertia validation fails: check units, coordinate directions, and whether mass properties came from the correct configuration.
- Preview fails while values look correct: inspect the error details first. Preview display and numeric export are separate validation paths.

Do not use Collision geometry as a substitute for mass properties. Collision geometry handles contact; inertia handles dynamics.
