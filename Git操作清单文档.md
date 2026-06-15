# Git 操作清单文档

> **用途**：本文档为 C# WPF Git 可视化程序的功能设计参考，按功能模块分类列出所有可用的 Git 操作，每个操作均包含命令、说明、典型场景、UI 形态建议。
>
> **技术选型建议**：WPF 程序调用 Git 时推荐使用 [LibGit2Sharp](https://github.com/libgit2/libgit2sharp)（.NET 原生库，无需依赖本地 Git 安装）或 `Process.Start("git", ...)` 调用本地 Git CLI。本文档同时给出两种调用方式的映射关系。

---

## 目录

1. [仓库管理（Repository）](#1-仓库管理repository)
2. [配置（Config）](#2-配置config)
3. [工作区与暂存区（Working / Index）](#3-工作区与暂存区working--index)
4. [提交（Commit）](#4-提交commit)
5. [分支（Branch）](#5-分支branch)
6. [合并与变基（Merge / Rebase）](#6-合并与变基merge--rebase)
7. [远程仓库（Remote）](#7-远程仓库remote)
8. [抓取与拉取（Fetch / Pull）](#8-抓取与拉取fetch--pull)
9. [推送（Push）](#9-推送push)
10. [标签（Tag）](#10-标签tag)
11. [历史与日志（Log / History）](#11-历史与日志log--history)
12. [差异比较（Diff）](#12-差异比较diff)
13. [撤销与重置（Undo / Reset / Revert）](#13-撤销与重置undo--reset--revert)
14. [储藏（Stash）](#14-储藏stash)
15. [子模块（Submodule）](#15-子模块submodule)
16. [工作树（Worktree）](#16-工作树worktree)
17. [引用与引用日志（Reflog / Refs）](#17-引用与引用日志reflog--refs)
18. [文件追溯与查找（Blame / Grep）](#18-文件追溯与查找blame--grep)
19. [归档与导出（Archive）](#19-归档与导出archive)
20. [二分查找（Bisect）](#20-二分查找bisect)
21. [钩子（Hooks）](#21-钩子hooks)
22. [大文件与 LFS](#22-大文件与-lfs)
23. [底层命令（Plumbing）](#23-底层命令plumbing)
24. [可视化程序推荐 UI 形态](#24-可视化程序推荐-ui-形态)

---

## 1. 仓库管理（Repository）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 初始化新仓库 | `git init` | `Repository.Init(path)` | 在指定目录创建 `.git` |
| 初始化为裸仓库 | `git init --bare` | `Repository.Init(path, isBare: true)` | 无工作区，用于服务端 |
| 克隆远程仓库 | `git clone <url> [dir]` | `Repository.Clone(url, path)` | 完整下载远程仓库 |
| 浅克隆 | `git clone --depth=1 <url>` | `CloneOptions.FetchOptions.Depth=1` | 仅拉取最近一次提交 |
| 指定分支克隆 | `git clone -b <branch> <url>` | `CloneOptions.BranchName` | 克隆后切换到指定分支 |
| 递归子模块克隆 | `git clone --recurse-submodules <url>` | `CloneOptions.RecurseSubmodules=true` | 同时初始化子模块 |
| 打开已有仓库 | （内部）| `new Repository(path)` | 加载本地 `.git` |
| 检测是否为仓库 | `git rev-parse --is-inside-work-tree` | `Repository.IsValid(path)` | UI 判断目录状态 |

**UI 建议**：「文件 → 打开/克隆/初始化」菜单，三个入口清晰对应三种操作。

---

## 2. 配置（Config）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 查看全局配置 | `git config --global --list` | 列出用户级配置 |
| 查看仓库配置 | `git config --local --list` | 列出仓库级配置 |
| 设置用户名 | `git config user.name "..."` | 提交身份 |
| 设置邮箱 | `git config user.email "..."` | 提交身份 |
| 设置默认编辑器 | `git config core.editor "code -w"` | 默认编辑器 |
| 设置行尾符 | `git config core.autocrlf input` | 跨平台换行符处理 |
| 设置默认分支名 | `git config init.defaultBranch main` | 初始化默认分支 |
| 设置合并工具 | `git config merge.tool "..."` | 冲突合并工具 |
| 设置代理 | `git config http.proxy "..."` | 网络代理 |
| 移除配置项 | `git config --unset <key>` | 删除配置 |

**UI 建议**：「设置」面板分全局 / 仓库两级，常见项提供下拉/输入框，高级项提供原始 `key=value` 表格编辑。

---

## 3. 工作区与暂存区（Working / Index）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 查看状态 | `git status` | `repo.Index` + `repo.RetrieveStatus()` | 工作区状态摘要 |
| 紧凑状态 | `git status -s` | 同上（自定义渲染） | 简短输出 |
| 添加文件到暂存 | `git add <file>` | `repo.Index.Add(path)` | 暂存单文件 |
| 添加全部 | `git add .` / `git add -A` | `LibGit2Sharp.Commands.Stage(repo, "*")` | 暂存所有改动 |
| 交互式添加 | `git add -p` | （需自定义）| 分块暂存 |
| 移除文件 | `git rm <file>` | `repo.Index.Remove(path)` | 从工作区与暂存删除 |
| 仅从暂存删除 | `git rm --cached <file>` | `repo.Index.Remove(path, false)` | 保留本地文件 |
| 重命名 | `git mv <old> <new>` | `LibGit2Sharp.Commands.Move` | 移动/重命名 |
| 清理未跟踪文件 | `git clean -fd` | `repo.RemoveUntrackedFiles()` | 删除未跟踪文件 |
| 干跑清理 | `git clean -nd` | （需手动枚举）| 预览将删什么 |
| 忽略规则 | `.gitignore` | （文件操作）| 配置忽略模式 |
| 检查忽略来源 | `git check-ignore -v <file>` | （需 CLI）| 查询为何被忽略 |

**UI 建议**：左侧栏分「更改 / 暂存的更改 / 未跟踪」三组列表（参照 VS Code Source Control），每行支持 `+`（暂存）/`-`（取消暂存）/`×`（丢弃）操作。

---

## 4. 提交（Commit）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 普通提交 | `git commit -m "msg"` | `repo.Commit("msg", sig, sig)` | 创建提交 |
| 多行消息 | `git commit -m "title" -m "body"` | `Commit(message, author, committer)` | 标题+正文 |
| 跳过钩子 | `git commit --no-verify` | `CommitOptions.PrettifyMessage`/自定义 | 跳过 pre-commit |
| 修改上次提交 | `git commit --amend` | `repo.Commit(..., new CommitOptions { AmendPreviousCommit = true })` | 追加到上次提交 |
| 修改上次提交信息 | `git commit --amend -m "new"` | 同上 + 新消息 | 仅改 message |
| 允许空提交 | `git commit --allow-empty` | `CommitOptions.AllowEmptyCommit=true` | 无改动也提交 |
| 添加作者签名 | `git commit -S` | `CommitOptions.PrettifyMessage`（GPG 需 CLI）| GPG 签名提交 |
| 修改作者 | `git commit --author="..."` | 通过 `Signature` 传入 | 覆盖提交者 |
| 更改提交日期 | `git commit --date="..."` | 通过 `Signature.When` 传入 | 自定义日期 |
| 暂存并提交 | `git commit -am "msg"` | 先 Stage 再 Commit | 仅跟踪文件 |

**UI 建议**：底部输入框 + 提交按钮；提供「 Amend 上一提交」「 签名」复选框。

---

## 5. 分支（Branch）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 列出分支 | `git branch` | `repo.Branches` | 本地分支列表 |
| 列出远程分支 | `git branch -r` | 过滤 `IsRemote` | 远程分支 |
| 列出全部 | `git branch -a` | 全部枚举 | 所有分支 |
| 查看分支追踪关系 | `git branch -vv` | 检查 `TrackedBranch` | 上下游关系 |
| 创建分支 | `git branch <name>` | `repo.CreateBranch(name)` | 不切换 |
| 创建并切换 | `git switch -c <name>` / `git checkout -b <name>` | `LibGit2Sharp.Commands.Checkout(repo, branch)` | 新建并切换 |
| 切换分支 | `git switch <name>` / `git checkout <name>` | `Commands.Checkout` | 切换工作区 |
| 切换到远程分支（建立追踪）| `git switch <name>`（首次）| `CreateBranch(name, trackedRemote)` | 自动建立 upstream |
| 删除分支 | `git branch -d <name>` | `repo.Branches[name].Delete()` | 安全删除（已合并）|
| 强制删除 | `git branch -D <name>` | 删除并丢弃 | 未合并也删 |
| 重命名分支 | `git branch -m <new>` | 自定义：建新删旧 | 重命名 |
| 设置上游 | `git branch -u <remote/branch>` | `branch.TrackUpstream(...)` | 设置追踪关系 |
| 分离 HEAD | `git switch --detach <commit>` | `Commands.Checkout(repo, commit)` | 切到具体提交 |

**UI 建议**：左侧分支树（可折叠），双击切换；右键菜单含「新建 / 重命名 / 删除 / 合并到当前 / 设置上游」。

---

## 6. 合并与变基（Merge / Rebase）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 合并分支 | `git merge <branch>` | `repo.MergeBranch(branch, sig)` | 三方合并 |
| 快进合并 | `git merge --ff-only <branch>` | `MergeOptions.FastForwardStrategy=FastForwardOnly` | 仅快进 |
| 不快进 | `git merge --no-ff <branch>` | `FastForwardStrategy=NoFastForward` | 强制创建合并提交 |
| 压缩合并 | `git merge --squash <branch>` | `FastForwardStrategy=Squash`（语义略异）| 压缩为一次提交 |
| 中止合并 | `git merge --abort` | `repo.MergeCancelMerger()`（旧版）| 回到合并前 |
| 继续合并 | `git merge --continue` | （冲突解决后重新 commit）| 完成合并 |
| 变基 | `git rebase <branch>` | （LibGit2Sharp 支持有限，建议 CLI）| 重放提交 |
| 交互式变基 | `git rebase -i <commit>` | CLI | 编辑提交序列 |
| 中止变基 | `git rebase --abort` | CLI | 取消 |
| 继续变基 | `git rebase --continue` | CLI | 冲突解决后继续 |
| 跳过 | `git rebase --skip` | CLI | 跳过当前提交 |
| 合并工具 | `git mergetool` | CLI | 启动配置的合并工具 |
| Cherry-pick | `git cherry-pick <commit>` | （部分支持，建议 CLI）| 摘取单次提交 |
| Cherry-pick 中止 | `git cherry-pick --abort` | CLI | 取消 |
| Revert 提交 | `git revert <commit>` | `repo.Revert(commit, sig)` | 反向提交 |

**UI 建议**：分支右键「合并到当前」「变基到当前」「Cherry-pick」；冲突时弹出合并对话框显示三方差异。

---

## 7. 远程仓库（Remote）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 列出远程 | `git remote` | 名称列表 |
| 详细列表 | `git remote -v` | 名称 + URL |
| 添加远程 | `git remote add <name> <url>` | 新增远程 |
| 移除远程 | `git remote remove <name>` | 删除 |
| 重命名远程 | `git remote rename <old> <new>` | 重命名 |
| 修改远程 URL | `git remote set-url <name> <url>` | 修改地址 |
| 显示远程信息 | `git remote show <name>` | 分支追踪详情 |
| 设置远程追踪分支 | `git remote set-head <name> <branch>` | 设置默认分支 |

**UI 建议**：「远程管理」对话框，列表 + 增删改按钮，区分 HTTPS / SSH URL。

---

## 8. 抓取与拉取（Fetch / Pull）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 抓取所有 | `git fetch --all` | `LibGit2Sharp.Commands.Fetch(repo, name, specs, opts, log)` | 不合并 |
| 抓取并修剪 | `git fetch -p` | `FetchOptions.Prune=true` | 删除已消失的远程分支 |
| 抓取指定分支 | `git fetch <remote> <branch>` | `Fetch` 带引用规格 | 仅一个分支 |
| 拉取（默认合并）| `git pull` | `LibGit2Sharp.Commands.Pull(repo, sig, opts)` | 抓取+合并 |
| 拉取（变基）| `git pull --rebase` | `PullOptions.FetchOptions` 配合 | 抓取+变基 |
| 仅快进拉取 | `git pull --ff-only` | `MergeOptions.FastForwardStrategy` | 仅在可快进时 |

**UI 建议**：工具栏「同步」按钮下拉：抓取 / 拉取(merge) / 拉取(rebase) / 推送。

---

## 9. 推送（Push）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 推送当前分支 | `git push` | `repo.Branches[name].Push(repo.Network.Remotes[...])` | 推送到 upstream |
| 推送指定分支 | `git push <remote> <branch>` | `Commands.Push(repo, branch, opts)` | 推到指定远程 |
| 强制推送 | `git push -f` / `--force` | `PushOptions.Force=true` | 覆盖远程 |
| 安全强制 | `git push --force-with-lease` | 自定义（建议 CLI）| 远程被改动则拒绝 |
| 删除远程分支 | `git push <remote> --delete <branch>` | `Push` 删除引用 | 删除远程分支 |
| 推送所有分支 | `git push --all` | 多次调用 | 推所有本地分支 |
| 推送标签 | `git push --tags` | 推 tags 引用 | 推所有标签 |
| 设置上游推送 | `git push -u <remote> <branch>` | 推送时建立追踪 | 一次性配置 |
| 推送空提交 | `git push --force-with-lease`（CI 触发）| — | 触发流水线 |

**UI 建议**：推送按钮；首次推送自动建议设置 upstream；强制推送需二次确认对话框。

---

## 10. 标签（Tag）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 列出标签 | `git tag` | `repo.Tags` | 所有标签 |
| 按模式筛选 | `git tag -l "v*"` | LINQ 过滤 | 模式匹配 |
| 创建轻量标签 | `git tag <name>` | `repo.ApplyTag(name)` | 无说明 |
| 创建附注标签 | `git tag -a <name> -m "msg"` | `repo.ApplyTag(name, msg, sig)` | 带签名说明 |
| 在指定提交打标签 | `git tag <name> <commit>` | `ApplyTag(name, commit)` | 指定提交 |
| 删除标签 | `git tag -d <name>` | `repo.Tags[name].Delete()` | 删除本地 |
| 推送标签 | `git push <remote> <tag>` | `Push` tags 引用 | 推到远程 |
| 推送所有标签 | `git push <remote> --tags` | 多次推 | 全部推送 |
| 验证 GPG 标签 | `git tag -v <name>` | CLI | 校验签名 |

**UI 建议**：分支树下方独立「标签」节点，附注/轻量标签用图标区分，右键含「新建 / 删除 / 推送 / 检出」。

---

## 11. 历史与日志（Log / History）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 查看历史 | `git log` | `repo.Commits` | 默认当前分支 |
| 简洁一行 | `git log --oneline` | 自定义渲染 | 一条一行 |
| 图形化 | `git log --graph --oneline` | 自定义图布局算法 | 拓扑图 |
| 限制条数 | `git log -n 100` | `Commits.Take(100)` | 数量限制 |
| 时间范围 | `git log --since="..." --until="..."` | `CommitFilter` 的 `Since/Until` | 时间过滤 |
| 按作者 | `git log --author="..."` | LINQ 过滤 | 作者过滤 |
| 按提交信息 | `git log --grep="..."` | LINQ 过滤 `Message` | 信息过滤 |
| 按文件路径 | `git log -- <path>` | `Commits` + 路径过滤 | 该文件历史 |
| 显示差异统计 | `git log --stat` | 自定义 + `PatchStats` | 文件改动统计 |
| 显示每次差异 | `git log -p` | `repo.Diff.Compare` | 含 patch |
| 跨分支 | `git log A..B` | `CommitFilter { Include=B, Exclude=A }` | 范围差异 |
| 反向 | `git log --reverse` | 反序枚举 | 旧到新 |
| 显示引用 | `git log --decorate` | 关联 `Refs` | 显示标签/分支指向 |
| 自定义格式 | `git log --format="%H %an %s"` | 按字段拼接 | 格式化 |
| 引用日志 | `git reflog` | `repo.Refs.LogFor(refName)` | 本地操作历史 |
| 简化历史 | `git log --first-parent` | `CommitFilter.FirstParentOnly=true` | 主线视角 |

**UI 建议**：主区域为「图形化提交时间线」（借鉴 GitKraken / SourceTree），节点之间用贝塞尔曲线绘制分支合并图；右侧显示选中提交的详情（作者、日期、信息、文件改动列表、Patch）。

---

## 12. 差异比较（Diff）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 工作区 vs 暂存 | `git diff` | `repo.Diff.Compare<TreeChanges>()` | 未暂存的改动 |
| 暂存 vs HEAD | `git diff --cached` | `Diff.Compare(indexTree, headTree)` | 已暂存的改动 |
| 工作区 vs HEAD | `git diff HEAD` | `Diff.Compare(headTree, workTree)` | 全部改动 |
| 两提交间 | `git diff A B` | `Diff.Compare(treeA, treeB)` | 历史比较 |
| 两分支间 | `git diff branch1..branch2` | 同上 | 分支比较 |
| 两标签间 | `git diff tag1..tag2` | 同上 | 标签比较 |
| 单文件 diff | `git diff -- <path>` | 加 `paths` 参数 | 限定文件 |
| 仅文件名 | `git diff --name-only` | `TreeChanges` | 仅列出文件 |
| 文件状态 | `git diff --name-status` | `TreeChanges.Modified/Added/...` | 增删改 |
| 统计行数 | `git diff --stat` | `PatchStats` | 增删行统计 |
| 短统计 | `git diff --shortstat` | `PatchStats.Added/Deleted` | 总计 |
| 忽略空白 | `git diff -w` | `CompareOptions.IgnoreWhitespace` | 忽略空白 |
| 单词级 | `git diff --word-diff` | `CompareOptions` 类似 | 词汇差异 |
| 二进制判断 | `git diff --binary` | `PatchEntryChanges.IsBinary` | 二进制检测 |

**UI 建议**：双栏 Diff 视图（左原/右新），增删行着色，支持字符级 / 行级 / 并排 / 内联切换。

---

## 13. 撤销与重置（Undo / Reset / Revert）

| 操作 | Git 命令 | LibGit2Sharp 对应 API | 说明 |
|------|---------|----------------------|------|
| 软重置（保留索引与工作区）| `git reset --soft <commit>` | `repo.Reset(ResetMode.Soft, commit)` | 仅移动 HEAD |
| 混合重置（保留工作区）| `git reset --mixed <commit>` | `ResetMode.Mixed` | 重置索引 |
| 硬重置（丢弃所有改动）| `git reset --hard <commit>` | `ResetMode.Hard` | 危险 |
| 保持重置 | `git reset --keep <commit>` | `ResetMode.Keep` | 保留本地改动 |
| 单文件重置 | `git reset <file>` | `repo.Index.Remove` + 重新 stage | 取消暂存 |
| 单文件回到 HEAD | `git checkout HEAD -- <file>` | `Commands.Checkout` 路径模式 | 丢弃工作区改动 |
| 丢弃工作区改动 | `git checkout -- <file>` | `Commands.CheckoutPath` | 还原文件 |
| 丢弃所有改动 | `git checkout -- .` | 循环 checkout | 全部还原 |
| 反向提交 | `git revert <commit>` | `repo.Revert(commit, sig)` | 创建反向提交（安全）|
| 反向多个 | `git revert A..B` | 多次 Revert | 区间反转 |
| 修改上次提交信息 | `git commit --amend` | Amend | 见提交章节 |
| 删除未跟踪文件 | `git clean -f` | `repo.RemoveUntrackedFiles()` | 清理 |
| 删除忽略文件 | `git clean -x` | 自定义 | 连忽略文件一起 |

**UI 建议**：所有「重置 / 硬重置 / 清理 / 强制推送」等破坏性操作必须弹出确认对话框，明确列出影响范围。

---

## 14. 储藏（Stash）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 储藏当前改动 | `git stash` | 保存并恢复到干净状态 |
| 含未跟踪 | `git stash -u` | 包括未跟踪文件 |
| 含忽略 | `git stash -a` | 包括忽略文件 |
| 带消息 | `git stash push -m "msg"` | 命名储藏 |
| 储藏指定文件 | `git stash push -- <path>` | 局部储藏 |
| 储藏并保留索引 | `git stash --keep-index` | 保留已暂存 |
| 列出储藏 | `git stash list` | 储藏栈 |
| 应用储藏 | `git stash apply [n]` | 不删除 |
| 弹出储藏 | `git stash pop [n]` | 应用并删除 |
| 删除储藏 | `git stash drop [n]` | 移除 |
| 清空所有 | `git stash clear` | 全删 |
| 查看储藏内容 | `git stash show -p [n]` | 储藏 diff |
| 从储藏创建分支 | `git stash branch <name> [n]` | 在新分支恢复 |

**UI 建议**：左侧栏「STASHES」折叠节点，列表显示消息与索引，右键「应用 / 弹出 / 删除 / 创建分支」。

---

## 15. 子模块（Submodule）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 添加子模块 | `git submodule add <url> <path>` | 引入外部仓库 |
| 初始化 | `git submodule init` | 读 `.gitmodules` |
| 更新 | `git submodule update` | 拉取子模块提交 |
| 初始化并更新 | `git submodule update --init` | 一次性 |
| 递归 | `git submodule update --init --recursive` | 含嵌套 |
| 列出 | `git submodule status` | 状态摘要 |
| 同步 | `git submodule sync` | 同步 URL 配置 |
| 遍历执行 | `git submodule foreach 'git pull'` | 批量操作 |
| 删除子模块 | `git submodule deinit -f <path>` 然后 `rm` | 卸载 |

**UI 建议**：仓库节点下显示「子模块」节点，状态用颜色标识（已初始化/过期/未拉取）。

---

## 16. 工作树（Worktree）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 添加工作树 | `git worktree add <path> <branch>` | 同一仓库多工作目录 |
| 强制添加 | `git worktree add -f <path>` | 覆盖 |
| 新分支工作树 | `git worktree add -b <new> <path>` | 创建并检出 |
| 列出工作树 | `git worktree list` | 全部工作树 |
| 删除 | `git worktree remove <path>` | 移除 |
| 强制删除 | `git worktree remove -f <path>` | 强制 |
| 修剪 | `git worktree prune` | 清理元数据 |
| 锁定 | `git worktree lock <path>` | 防止自动清理 |
| 解锁 | `git worktree unlock <path>` | 解锁 |

**UI 建议**：可在「文件 → 工作树管理」中提供，列表显示路径/分支/状态，支持「新建 / 打开 / 删除」。

---

## 17. 引用与引用日志（Reflog / Refs）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 查看 HEAD 引用日志 | `git reflog` | 本地 HEAD 移动记录 |
| 查看分支引用日志 | `git reflog show <branch>` | 分支变更记录 |
| 引用日志过期 | `git reflog expire --expire=30.days` | 清理 |
| 列出引用 | `git show-ref` | 所有引用 |
| 列出 heads | `git show-ref --heads` | 仅分支 |
| 列出 tags | `git show-ref --tags` | 仅标签 |
| 更新引用 | `git update-ref <ref> <sha>` | 底层命令 |
| 删除引用 | `git update-ref -d <ref>` | 删除 |
| 符号引用 | `git symbolic-ref HEAD` | 显示当前指向 |

**UI 建议**：「引用日志」作为「撤销历史」入口，可双击恢复到任意历史 HEAD 位置（变相回滚）。

---

## 18. 文件追溯与查找（Blame / Grep）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 追溯每行作者 | `git blame <file>` | 每行最后修改者 |
| 仅指定范围 | `git blame -L 10,20 <file>` | 行范围 |
| 忽略空白 | `git blame -w` | 忽略空白改动 |
| 检测移动 | `git blame -M` | 检测代码块移动 |
| 检测复制 | `git blame -C` | 检测从其他文件复制 |
| 显示邮箱 | `git blame -e` | 显示邮箱而非姓名 |
| 增量 blame | `git blame --incremental` | 流式输出 |
| 全仓库搜索 | `git grep "pattern"` | 在跟踪文件搜索 |
| 按文件名 | `git grep -l "pattern"` | 仅文件名 |
| 正则搜索 | `git grep -E "regex"` | 扩展正则 |
| 跨历史搜索 | `git log -S "code"` | 何时引入/移除某段代码 |
| 正则跨历史 | `git log -G "regex"` | 同上正则 |

**UI 建议**：在文件查看器侧栏显示 Blame 列（每行作者头像+提交摘要），点击跳转到对应提交；提供全局搜索框调用 `git grep`。

---

## 19. 归档与导出（Archive）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 导出为 tar | `git archive --format=tar HEAD > out.tar` | 不含 `.git` |
| 导出为 zip | `git archive --format=zip -o out.zip HEAD` | Windows 友好 |
| 导出指定前缀 | `git archive --prefix=proj/ HEAD` | 加目录前缀 |
| 指定分支/标签 | `git archive v1.0` | 导出特定版本 |
| 导出指定路径 | `git archive HEAD -- src/` | 仅子目录 |

**UI 建议**：「文件 → 导出」支持选择 ref、格式（zip/tar.gz）、是否含前缀目录。

---

## 20. 二分查找（Bisect）

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 开始 | `git bisect start` | 进入二分模式 |
| 标记坏 | `git bisect bad [<commit>]` | 当前坏 |
| 标记好 | `git bisect good [<commit>]` | 已知好 |
| 自动二分 | `git bisect run <cmd>` | 自动跑测试定位 |
| 跳过 | `git bisect skip` | 跳过当前 |
| 重置 | `git bisect reset` | 退出二分 |
| 查看 | `git bisect view` | 看当前状态 |
| 日志 | `git bisect log` | 二分日志 |

**UI 建议**：可作为「高级」功能，向导式引导用户标好/坏直到定位回归提交。

---

## 21. 钩子（Hooks）

Git 钩子位于 `.git/hooks/`，可执行脚本，常用钩子：

| 钩子 | 触发时机 | 用途 |
|------|---------|------|
| `pre-commit` | 提交前 | 代码检查、格式化 |
| `prepare-commit-msg` | 编辑提交信息前 | 模板填充 |
| `commit-msg` | 提交信息编辑后 | 校验信息格式 |
| `post-commit` | 提交后 | 通知 |
| `pre-push` | 推送前 | 拦截危险推送 |
| `pre-rebase` | 变基前 | 检查 |
| `post-merge` | 合并后 | 依赖安装 |
| `pre-receive` / `update` / `post-receive` | 服务端 | 权限、CI |

**UI 建议**：在「设置 → 钩子」中提供模板编辑器，并允许「禁用钩子」开关（对应 `--no-verify`）。

---

## 22. 大文件与 LFS

| 操作 | Git 命令 | 说明 |
|------|---------|------|
| 初始化 LFS | `git lfs install` | 启用 LFS |
| 跟踪文件类型 | `git lfs track "*.psd"` | 配置 .gitattributes |
| 查看跟踪 | `git lfs track` | 当前规则 |
| 查看已跟踪文件 | `git lfs ls-files` | LFS 文件列表 |
| 拉取 LFS | `git lfs pull` | 下载大文件 |
| 推送 LFS | `git lfs push <remote>` | 上传大文件 |
| 移除 LFS | `git lfs uninstall` | 关闭 |

**UI 建议**：可选功能，识别仓库是否启用了 LFS，若启用则在状态栏提示并提供「拉取 LFS 文件」按钮。

---

## 23. 底层命令（Plumbing）

底层命令一般不直接暴露给最终用户，但在可视化工具内部常用：

| 命令 | 用途 |
|------|------|
| `git cat-file -p <sha>` | 读取对象内容 |
| `git cat-file -t <sha>` | 查询对象类型 |
| `git hash-object <file>` | 计算对象的哈希 |
| `git ls-files` | 列出索引文件 |
| `git ls-tree <tree>` | 列出树对象内容 |
| `git rev-parse HEAD` | 解析引用为 SHA |
| `git update-index` | 直接操作索引 |
| `git read-tree` | 把树读入索引 |
| `git write-tree` | 把索引写成树 |
| `git commit-tree` | 创建提交对象 |
| `git mktree` | 创建树对象 |
| `git pack-objects` | 打包对象 |
| `git unpack-objects` | 解包 |
| `git fsck` | 仓库完整性检查 |
| `git gc` | 垃圾回收 |
| `git count-objects -v` | 对象统计 |

**UI 建议**：归入「高级 → 仓库维护」面板，提供「GC 优化」「完整性检查」「对象统计」三个按钮。

---

## 24. 可视化程序推荐 UI 形态

### 整体布局（三栏式，参考 SourceTree / GitKraken）

```
┌─────────────────────────────────────────────────────────────┐
│  菜单栏：文件 / 仓库 / 分支 / 工具 / 视图 / 帮助                  │
├──────────────┬──────────────────────────┬────────────────────┤
│  左侧栏        │  中央主视图                  │  右侧详情栏            │
│              │                            │                    │
│ ▸ BRANCHES   │  ┌────────────────────┐   │ 选中提交的详情           │
│   * main     │  │  提交图形化时间线      │   │  - 作者/日期/Hash       │
│   feature/x  │  │  (节点 + 分支曲线)     │   │  - 完整消息             │
│ ▸ REMOTES    │  │                      │   │  - 文件改动列表         │
│   origin     │  │  ● abc123 feat: ...  │   │  - 双栏 Diff 视图       │
│     main     │  │  │                   │   │                    │
│ ▸ TAGS       │  │  ● def456 fix: ...   │   │                    │
│   v1.0       │  │  │  ╲                 │   │                    │
│ ▸ STASHES    │  │  │   ● ghi789 ...    │   │                    │
│ ▸ SUBMODULES │  │  │                   │   │                    │
│              │  └────────────────────┘   │                    │
├──────────────┴──────────────────────────┴────────────────────┤
│  底部：暂存区操作 (更改文件列表 + 暂存/取消 + 提交消息 + Commit)     │
└─────────────────────────────────────────────────────────────┘
```

### 核心功能模块对照

| 功能模块 | 包含操作 | UI 元素 |
|---------|---------|---------|
| **仓库管理** | init / clone / open | 启动页 + 文件菜单 |
| **文件状态** | status / add / rm / mv / clean | 底部「工作副本」面板 |
| **提交** | commit / amend | 底部提交区 |
| **分支** | branch / switch / delete / rename | 左侧栏 + 右键菜单 |
| **合并/变基** | merge / rebase / cherry-pick / revert | 工具栏 + 分支右键 |
| **远程** | remote / fetch / pull / push | 工具栏「同步」下拉 + 远程管理弹窗 |
| **历史浏览** | log / graph | 主区域时间线 |
| **差异比较** | diff / blame | 右侧详情区 |
| **撤销/重置** | reset / checkout / clean | 文件右键 + 提交右键 |
| **储藏** | stash | 左侧栏 STASHES |
| **标签** | tag | 左侧栏 TAGS |
| **子模块** | submodule | 左侧栏 SUBMODULES |
| **配置** | config | 设置窗口 |
| **高级** | bisect / worktree / reflog / gc | 工具菜单 |

### 推荐技术要点

1. **Git 后端**：首选 [LibGit2Sharp](https://github.com/libgit2/libgit2sharp)，纯 .NET、无需安装 Git、性能高；少数高级操作（rebase -i、LFS、mergetool）调用 `Process.Start("git", ...)` 兜底。
2. **图形化历史**：用 `IQueryable<Commit>` + 自定义拓扑排序算法，计算每个提交在屏幕的列位置；分支合并用贝塞尔曲线连接父子节点。
3. **Diff 渲染**：可用 [DiffPlex](https://github.com/mmanela/diffplex) 或 LibGit2Sharp 的 `Patch`；WPF 中用 `RichTextBox` 或自绘 `Canvas` 实现行级染色。
4. **后台执行**：所有耗时操作（fetch/push/clone）必须用 `async/await` + `IProgress<T>` 报告进度，避免 UI 卡死。
5. **凭据管理**：HTTPS 凭据用 `GitCredentialManager` 集成；SSH 用系统 agent。
6. **MVVM 框架**：推荐 [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/Mvvm) + [Microsoft.Xaml.Behaviors.Wpf](https://github.com/microsoft/XamlBehaviorsWpf)。
7. **主题**：支持亮色/暗色，跟随系统；高 DPI 适配。
8. **国际化**：用 `.resx` 资源文件支持中英文切换。

### 安全与防护

- 破坏性操作（hard reset、force push、clean -fd、branch -D）**必须**二次确认对话框
- 显示影响范围预览（如「将丢弃 N 个未提交改动」）
- 提供撤销入口（基于 reflog 恢复）
- 推送前可调用 `git push --force-with-lease` 而非 `--force`

---

## 附：操作分类速查表（按破坏性等级）

| 等级 | 操作 |
|------|------|
| 🟢 **安全**（可撤销） | status / add / commit / log / diff / fetch / pull(无冲突) / branch(create/switch) / tag / blame / archive |
| 🟡 **谨慎**（影响工作区） | merge / rebase / pull(有冲突) / cherry-pick / revert / stash pop / checkout -- file |
| 🔴 **破坏性**（不可逆或需二次确认） | reset --hard / clean -fd / branch -D / push -f / push --delete / stash clear / reflog expire |
| ⚫ **危险**（数据可能永久丢失） | gc --prune=now / 误 force push 后的远程覆盖 / 删除未推送的本地提交 |

---

## 文档版本

- **版本**：1.0
- **日期**：2026-06-15
- **用途**：C# WPF Git 可视化程序功能设计基础
- **下一步**：基于此文档进行 UI 原型设计与 LibGit2Sharp 封装层架构设计
