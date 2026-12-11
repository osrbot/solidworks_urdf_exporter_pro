# Release Process

**简体中文** | [English](Release-Process)

本流程适用于 OSRBot 维护分支。它把“源码提交”“本地专有 API 构建”“CI 检查”“人工 Live
验证”“公开发布”分开，避免把未经人工测试的候选包直接发布。

## 1. 准备源码

1. 更新 `CHANGELOG.md`，只记录实际完成内容。
2. 新增 `.github/release-notes/<tag>.md`，并人工校对 `## English` 与
   `## 简体中文` 两部分。
3. 运行相关 pure tests、布局/序列化/导出测试和可用的 Live SolidWorks 测试。
4. 提交源码。
5. 除 `INSTALL/OUTPUT` 产物外，源码工作树必须干净。

## 2. 构建安装包

```powershell
.\scripts\BuildInstaller.ps1 -Configuration Release -Platform x64 `
  -SolidWorksInstallDir "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS" `
  -DotNetPath "C:\Path\To\dotnet-sdk-8.0.424\dotnet.exe" `
  -InnoCompilerPath "C:\Path\To\Inno Setup 6.3.3\ISCC.exe"
```

硬性条件：

- `Release|x64`；
- 精确的 .NET SDK 8.0.424；
- Inno Setup 6.3.0–6.3.3；
- 匹配本机 SolidWorks 的 API 输入；
- 锁定的 NuGet CLI、source、SDK package lock 和 legacy 测试包归档哈希；
- 固定且已校验哈希的 OpenUSD 与 MuJoCo 官方运行时输入；
- 可解析的源码 commit、tree 和 commit time。

脚本在 detached 临时 worktree 中恢复依赖、暂存 SolidWorks API 输入、清空 Release 中间目录、
构建生产 DLL，并拒绝 Python bytecode/cache 产物和构建期间的源码变化。provenance 表示构建过程
可追溯，不声称安装包具备 bit-for-bit reproducibility。

## 3. 产物

```text
sw2urdfSetup_YYYYMMDD_<source-commit>.exe
sw2urdfSetup_YYYYMMDD_<source-commit>.exe.sha256
sw2urdfSetup_YYYYMMDD_<source-commit>.exe.provenance.json
```

provenance 包含源码 commit/tree、构建模式、工具和依赖哈希、SolidWorks API 输入及安装 payload
哈希。它用于可追溯性，但不是：

- Authenticode 代码签名；
- GitHub Hosted Runner 从源码重建二进制的证明；
- 对所有 SolidWorks 版本的兼容认证。

## 4. 产物提交

- 安装包提交只能包含 `.exe`、`.sha256`、`.provenance.json`；
- 文件名中的 commit 必须是安装包真实源码父提交；
- 不覆盖已有不可变候选；
- 不把无关 CAD、日志、PDB、测试程序集或旧安装包删除混入提交。

## 5. CI 检查

Workflow 检查：

- 文件名和源码 commit 关系；
- SHA-256 与 provenance；
- 锁定依赖与工具；
- Inno 安装包解包清单；
- 每个 payload 文件哈希；
- 工作流运行使用的 Git 引用中含有经过校对的双语 Release Notes；
- 标签、发布类别与发布说明格式。

Hosted CI 不拥有专有 SolidWorks API 构建环境，因此验证并提升可信维护者构建，而不是重新编译
插件。

## 6. 发布页面

从[发布说明模板](../../.github/release-notes/template.md)创建 `.github/release-notes/<tag>.md`，
提交到运行工作流时选择的 Git 引用。可在实测后完成说明，安装包标签仍指向实际构建的源码提交。
工作流使用说明和已校验的产物数据生成页面。
正文先放 Windows x64 安装包、SHA-256 与构建溯源链接，再放事实一致的英文和简体中文。

按需用新增、调整、修复分组。每项修复链接对应 PR 和 Issue，注明贡献者。列入前核对标签源码确实包含修复，
未解决的报告注明当前状态。验证部分记录 SolidWorks 版本和 Service Pack、该安装包实际通过的测试及限制。
公开说明使用通用样件称呼，省略本地路径和专有模型名称。详细证据及分发材料在适用时放到下载链接下方。

工作流检查模板栏目、下载链接和构建占位符。公开前由维护者核对措辞、验证证据和双语事实。

## 7. 人工门禁

触发发布 workflow 前，维护者必须先对同一份候选安装包至少完成以下验证。随后 CI 只负责校验该已
提交候选并创建 Draft Release：

- 安装/升级/卸载和 COM 注册；
- Link Tree 保存、关闭恢复和重新打开；
- 每 Link frame、COM、惯性张量与主惯量；
- Collision 策略选择、预览、正式导出和 fallback 报告；
- ROS1/ROS2 URDF 与 meshes 完整；
- OpenUSD 目标文件与内置运行时重开报告通过；
- MJCF 目标文件与 MuJoCo 官方编译/保存/重载/一步报告通过；
- 导出进度置顶与完成摘要；
- 深层/隐藏 Link 的惯性和 Collision 预览通过 Live SolidWorks 验证；
- 生产模型在目标 Viewer/仿真器中的基本加载，并与生成能力、自动化运行时检查分开记录。

除非确实执行并记录了对应应用测试，Release Notes 不得声称已运行 Isaac Sim/Isaac Lab。同理，
MJCF 一步检查不等于控制器、接触调参、长时间运行、任务、性能或强化学习验证。

workflow 中的确认只表示候选包已通过上述人工门禁，不代表允许公开。该 workflow 只创建 Draft，
没有公开发布步骤；公开操作必须由维护者通过此 workflow 之外的独立流程完成。测试完成之前不得因
代码中写了“fixed”就提前发布。

## 8. 发布类别和标签

| 类别 | 标签 | 公开状态 |
| --- | --- | --- |
| 稳定版 | `vYYYYMMDD` | 通过正式发布门禁后才设为 Latest。 |
| Beta 测试版 | `vYYYYMMDD-beta.N` | 标为 Pre-release，用于功能或修复测试。 |
| RC 候选版 | `vYYYYMMDD-rc.N` | 标为 Pre-release，用于正式版验收。 |
| 诊断版 | `vYYYYMMDD-diagnostic.N` | 标为 Pre-release，注明对应 Issue、采集步骤和恢复方法。 |

标签日期使用计划发布日期，预发布序号从 1 开始。安装包文件名保留实际构建日期和源码哈希。
同一天的多个候选使用不同标签。公开标题统一为 `SW2URDF <标签> · <英文类别> / <中文类别>`。

运行 **Create draft installer release candidate** 时填写标签和通过验证的安装包。公开前核对草稿里的
下载链接、附件摘要、标签指向和 Pre-release 状态，公开后再检查发布页和 Latest。草稿有待补步骤时，
在原草稿继续处理。工作流会拒绝复用已有发布或标签。

## 9. 维护已公开的版本

标题、措辞和链接可原地修正。被取代的版本标明历史状态，并链接推荐版本。保留公开标签、附件文件名和
哈希。安装包内容变化时使用新标签。历史命名沿用现有 URL。误发或需要撤回的版本，检查外部引用并记录
替代入口后按需移除。
