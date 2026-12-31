# Inertia

**English** | [简体中文](Inertia-zh-CN)

## URDF Quantities

Each Link `<inertial>` contains:

- `mass`: kilograms;
- `origin xyz`: COM position in the Link frame, meters;
- `origin rpy`: inertia-frame orientation relative to the Link;
- `ixx ixy ixz iyy iyz izz`: symmetric inertia tensor about COM, `kg*m^2`.

URDF stores the tensor about COM. A solver combines COM position, Link/Joint transforms, and the
parallel-axis theorem when another point is needed. Do not write a tensor about the Joint origin
directly into URDF.

## Link Frame

- The root Link uses `Origin_global` or another explicitly selected root frame.
- A non-root Link normally uses its child-Joint coordinate system as Link frame.
- Users must create engineering frames in SolidWorks; the exporter does not infer them from shape.
- The selector lists coordinate systems that actually exist in the active model.

Changing the Link frame recomputes and persists:

- COM coordinates in the new Link frame;
- the COM tensor rotated into the new frame orientation;
- adjacent Joint-origin relationships.

Mass and principal moments must remain invariant under a pure frame change.

Manual COM/tensor values and their source baseline are transformed during preview/export preparation.
Repeated saves do not apply the conversion twice. If the previous frame is unavailable, the draft
is retained and the reference must be repaired before continuing.

## SolidWorks API Path

The maintained implementation enables system units and separates two reads:

1. `IMassProperty2.SelectedItems` scopes effective mass and COM reads to components, including SW overrides;
2. an independent object reads the COM inertia tensor;
3. both results follow one document-to-Link-frame conversion route.

Separate objects work around a read-order failure observed during SolidWorks 2023 Live API testing,
where reading tensor and COM from one cached object can invalidate one result. This is an observed
engineering workaround, not a claim about every SolidWorks version's internals. A whole-subassembly
override must belong to one Link; the exporter cannot infer its distribution across several Links.

## Measured Mass

Enable **Calibrate inertia with measured mass** to multiply the full tensor by measured/source mass.
This preserves COM, principal directions, and equivalent cuboid dimensions only under the assumption
that the source relative mass distribution remains valid. Correct actual material and ballast
distribution in SW when that assumption is wrong.

The measured value is the total mass of the whole Link, which may contain several parts. It affects
only exporter configuration, preview, and output, never SW part or assembly mass, materials, density,
or override settings.

Enter mass and enable calibration directly, without resetting first. Legacy values, manual tensors,
and SW inertia overrides remain unchanged until calibration is explicitly confirmed. Confirmation
uses SW inertia as the source while retaining entered mass and COM; declining preserves the values.
**Clear Link calibration and edits** discards exporter edits and rereads effective SW properties.
An open preview refreshes; the page, preview, and export share final values. Calibration choices persist.

## Sign Convention

Changing the tensor notation in SolidWorks does not change the model's mass distribution.
It can change the signs of `ixy`, `ixz`, and `iyz` returned by `GetMomentOfInertia`.
The diagonal entries stay the same.

[v20261211](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/tag/v20261211)
uses the API values as returned. With positive notation, this can lead to an inertia validation
error. If you see one, include the document's tensor notation and the affected Link in your
[report](https://github.com/osrbot/solidworks_urdf_exporter_pro/issues/1). Do not flip signs
in the exported file by hand.

The fix in [PR #15](https://github.com/osrbot/solidworks_urdf_exporter_pro/pull/15) checks the
document setting **before** rotating the tensor into the Link frame. With positive notation,
it negates the off-diagonal entries once. With negative notation, it leaves them unchanged.
This conversion applies only to raw SolidWorks readings, not to manually entered tensors.

Concept reference: Winter,
[掌握 URDF 中的惯性张量：从 SolidWorks 到强化学习机器人的关键一步](https://zhuanlan.zhihu.com/p/1887859297221845818).
The article explains COM-relative tensors, output frames, and notation traps. The actual API path,
implementation, and tests define this exporter's mapping.

## Frame Conversion

The COM tensor is rotated only:

```text
I_link = R * I_document * R^T
```

COM receives a rigid point transform. Because the tensor remains about COM, moving the Link-frame
origin alone does not apply a parallel-axis offset to `I_link`.

## Pre-export Validation

The exporter checks:

- finite values and positive mass;
- tensor symmetry;
- positive principal moments and rigid-body triangle inequalities;
- unedited values matching SW effective properties, with measured mass and explicit edits resolved according to their source;
- COM inside the selected components' Link-local bounds, warning when outside.

The last check detects wrong component selection and frame transforms. A valid COM of concave or
hollow geometry can lie in an empty cavity; “inside bounds” does not mean “inside material.”

Any physical or numerical failure stops export before formal URDF/mesh output and identifies the
affected Link and failed check.

## Inertia Preview

The preview shows COM, an equivalent-inertia cuboid, and principal-axis directions. Temporary bodies
use SolidWorks Modeler/Display3 and require a valid visible display host.

A preview failure does not prove that mass properties are wrong; a visible preview also does not
prove that the tensor is physically valid. Use `inertial_validation.csv` and the final URDF.
