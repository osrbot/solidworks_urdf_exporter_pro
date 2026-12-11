# Release Process

**English** | [简体中文](Release-Process-zh-CN)

This process separates source commits, proprietary local API builds, CI verification, manual
SolidWorks validation, and public publication. It prevents untested candidates from becoming public
releases.

## 1. Prepare Source

1. Update `CHANGELOG.md` with completed work only.
2. Add `.github/release-notes/<tag>.md` with reviewed `## English` and `## 简体中文` sections.
3. Run relevant pure, serialization, export, layout, and available Live SolidWorks tests.
4. Commit source.
5. Except for ignored/generated `INSTALL/OUTPUT` files, the source worktree must be clean.

## 2. Build the Installer

```powershell
.\scripts\BuildInstaller.ps1 -Configuration Release -Platform x64 `
  -SolidWorksInstallDir "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS" `
  -DotNetPath "C:\Path\To\dotnet-sdk-8.0.424\dotnet.exe" `
  -InnoCompilerPath "C:\Path\To\Inno Setup 6.3.3\ISCC.exe"
```

Hard requirements:

- `Release|x64`;
- exact .NET SDK 8.0.424;
- Inno Setup 6.3.0-6.3.3;
- API inputs matching the local SolidWorks installation;
- locked NuGet CLI, source, SDK package locks, and legacy test-package archive hashes;
- pinned OpenUSD and official MuJoCo runtime inputs with verified hashes;
- resolvable source commit, tree, and commit time.

The script restores dependencies in a detached temporary worktree, stages SolidWorks API inputs,
cleans Release intermediates, builds the production DLL, rejects Python bytecode/cache artifacts,
and rejects source changes during build. The resulting provenance is traceable build evidence; the
process does not claim bit-for-bit reproducibility.

## 3. Artifacts

```text
sw2urdfSetup_YYYYMMDD_<source-commit>.exe
sw2urdfSetup_YYYYMMDD_<source-commit>.exe.sha256
sw2urdfSetup_YYYYMMDD_<source-commit>.exe.provenance.json
```

Provenance records source commit/tree, build mode, tool/dependency hashes, SolidWorks API inputs, and
installed-payload hashes. It is traceability metadata, not:

- an Authenticode signature;
- proof that a GitHub-hosted runner rebuilt against proprietary SolidWorks assemblies;
- certification for every SolidWorks version.

## 4. Artifact Commit

- The artifact commit may contain only `.exe`, `.sha256`, and `.provenance.json`.
- The filename commit must identify the installer's actual source parent.
- Never overwrite an existing immutable candidate.
- Do not mix unrelated CAD files, logs, PDBs, test assemblies, or old-installer deletions into it.

## 5. CI Checks

The workflow validates:

- installer filename to source-commit relationship;
- SHA-256 and provenance;
- locked dependencies and tools;
- extracted Inno payload list and every payload hash;
- existence of reviewed bilingual Release Notes on the dispatch ref;
- tag, channel, and release-note format.

Hosted CI does not have proprietary SolidWorks API build inputs. It verifies and promotes a trusted
maintainer build instead of rebuilding the plug-in.

## 6. Public release page

Copy [the release-notes template](../../.github/release-notes/template.md) to
`.github/release-notes/<tag>.md` on the ref used to dispatch the workflow. Commit the final
notes after testing if needed. The installer tag still points to its compiled source commit. The
workflow renders the page from the notes and the verified artifact metadata. Keep the shared Windows x64 download links first,
followed by English and Simplified Chinese with matching facts.

Under Changes, group shipped items as Added, Changed, and Fixed as applicable. Link the relevant
PR and issue for each fix and credit contributors. Verify that the tagged source contains the fix
before listing it, and give unresolved reports their current status. Document the SolidWorks version
and service pack, the tests run on this exact installer, and limitations. Describe test assemblies
generically and omit local paths and private model names. Link detailed evidence or distribution
materials below the installer links when applicable.

The workflow checks the template headings, shared download links, and build placeholders. A
maintainer reviews the wording, evidence, and equivalence of the two languages before publishing.

## 7. Manual Gate

Before invoking the release workflow, the maintainer must validate the exact candidate installer at
least as follows. CI may then verify that committed candidate and create a Draft Release only:

- install/upgrade/uninstall and COM registration;
- Link Tree save, close recovery, and reopen;
- per-Link frame, COM, inertia tensor, and principal moments;
- Collision selection, preview, formal output, and fallback reports;
- complete ROS1/ROS2 URDF and meshes;
- OpenUSD target files plus a passed bundled-runtime reopen report;
- MJCF target files plus a passed official MuJoCo compile/save/reload/one-step report;
- topmost export progress and completion summary;
- deep/hidden Link inertia and Collision previews in live SolidWorks;
- basic production-model loading in the intended viewer/simulator, recorded separately from
  generation and automated runtime checks.

The Release Notes must not claim Isaac Sim/Isaac Lab execution unless that exact application test
was run and recorded. Likewise, the one-step MJCF check is not controller, contact-tuning,
long-horizon, task, performance, or reinforcement-learning validation.

The workflow confirmation means the candidate passed this manual gate; it is not permission to make
the Draft public. This workflow can only create a Draft and contains no publication step. Publishing
requires a separate maintainer-controlled process outside this workflow. A commit message containing
“fixed” is not publication approval.

## 8. Channels and tags

| Channel | Tag | Public listing |
| --- | --- | --- |
| Stable | `vYYYYMMDD` | Set Latest only after the normal release gates pass. |
| Beta | `vYYYYMMDD-beta.N` | Pre-release for feature or fix testing. |
| RC | `vYYYYMMDD-rc.N` | Pre-release for release acceptance. |
| Diagnostic | `vYYYYMMDD-diagnostic.N` | Issue-specific pre-release. Explain how to collect evidence and revert. |

Use the intended release date in the tag and a positive sequence number for pre-releases. The
installer filename retains its actual build date and source hash. Multiple candidates on the same
day get distinct tags. Public titles use `SW2URDF <tag> · <channel> / <中文类别>`.

Dispatch **Create draft installer release candidate** with that tag and the verified installer.
Check the draft's download links, asset digests, tag target, and pre-release flag before publishing.
Check the public page and Latest pointer after publishing. Use the draft to finish incomplete
publication steps. The workflow refuses a reused tag or release.

## 9. Maintaining published releases

Correct titles, wording, and links in place. Label superseded builds and link the recommended
replacement. Preserve public tags and asset filenames and hashes. Use a new tag for a changed
installer. Older naming schemes remain valid at their existing URLs. Remove accidentally published
or withdrawn releases when necessary after checking references and recording where users should go.
