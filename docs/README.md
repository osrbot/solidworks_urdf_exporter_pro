# 文档维护

`docs/` 同时保存普通用户手册和项目维护资料：

- `index.md`、`changelog.md`、`guide/`、`features/`、`exports/`、`support/`：VitePress 用户站点；
- `en/`：与中文页面路径一一对应的英文站点；
- `wiki/`：GitHub Wiki 的版本化内容，不参与 VitePress 构建；
- `architecture/`、`development/`、`legacy-configuration-migration.md`：架构、兼容性和维护资料，不进入用户站点；
- `planning/`、`reviews/`：历史设计记录，不进入用户站点。

## 本地预览

需要 Node.js 和 pnpm。当前文档构建使用 Node.js 24 与 pnpm 11。

```powershell
pnpm install --frozen-lockfile
pnpm docs:dev
```

发布前执行完整构建和死链检查：

```powershell
pnpm docs:build
pnpm docs:preview
```

VitePress 输出目录是 `docs/.vitepress/dist/`，该目录是生成物，不提交到 Git。

`.github/workflows/docs.yml` 提供手动 GitHub Pages 发布。先完成本地预览与内容审核，再手动触发；
文档提交本身不会自动公开站点。

## 内容规则

- 先说明为什么使用、页面怎么操作、最终得到什么。
- 普通用户页面不介绍内部数据结构、临时目录或维护流程。
- 只有在影响用户判断时，才说明自动检查与目标应用验收的区别。
- 截图必须来自当前 UI，不包含本机绝对路径、个人信息或失败弹窗。
- 修改用户可见功能时同步 README、Wiki 首页、对应功能页和 Changelog。
- 中英文页面必须保持相同层级；新增或删除页面时同时更新两种语言的导航。
- 发布正式版时，在[中文更新日志](changelog.md)和[英文更新日志](en/changelog.md)顶部补充版本号、用户可见的变化和对应的 GitHub Release 链接。预发布记录留在 GitHub Releases，工程细节写入[仓库变更记录](../CHANGELOG.md)。
