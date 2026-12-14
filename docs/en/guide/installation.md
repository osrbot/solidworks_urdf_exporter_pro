# Installation

## Install

1. Download the x64 installer from [the latest release](https://github.com/osrbot/solidworks_urdf_exporter_pro/releases/latest).
2. Close every SolidWorks process.
3. Run the installer as administrator and choose English or Simplified Chinese.
4. Restart SolidWorks.
5. Open the plugin from `Tools > Export as URDF`.

You do not need Isaac Sim or MuJoCo installed on the Windows computer to enable OpenUSD or MuJoCo export.

## Upgrade

Exit SolidWorks before upgrading. Test the new release on a copy of your assembly.
See the [changelog](/en/changelog) for changes in each release.

SW2URDF can migrate configurations stored in formats 1.0 through 1.5.
When **Migrate export configuration** opens, follow these steps.

1. Resolve any missing components. Check each coordinate system and axis. Select the correct object if a reference has no match or several matches.
2. Click **Migrate**. Check the Link tree, joint limits, mass, inertia, and collision preview.
3. Save the export configuration. Only this step writes the new 2.0 configuration. Saving or canceling migration leaves the original intact.

See [Troubleshooting](/en/support/troubleshooting#an-older-export-configuration-is-detected) for values that older formats omit.

For the sample arm, check seven references across four links. The frame and axis for `prox_link` should point to `Origin_prox_joint` and `Axis_prox_joint`.

[![The migration dialog matches frames and axes for four links](/screenshots/arm-migration.png)](/screenshots/arm-migration.png)

## Supported environment

| Item | Details |
| --- | --- |
| Operating system | Windows x64 |
| Runtime | .NET Framework 4.8 |
| Main hardware-tested version | SolidWorks 2023 |
| Historical minimum for the community edition | SolidWorks 2018 SP5 |

The historical minimum does not mean that every SolidWorks release and Service Pack in between has been tested.

## The menu is missing after installation

1. Confirm that you installed the x64 version.
2. Exit SolidWorks completely and restart it.
3. Confirm that SW2URDF is enabled in the SolidWorks Add-Ins list.
4. Check `%USERPROFILE%\sw2urdf_logs\sw2urdf.log`.
5. If the plugin still does not load, follow [How to ask for help](/en/support/help-and-contribute) and include the log and version information.
