<p align="center"><img src="docs/images/banner.svg" alt="Antigravity Connect — 自动诊断 · 一键配置 · 地区提示" width="100%"></p>

<p align="center">
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/releases/latest"><img alt="下载最新版" src="https://img.shields.io/github/v/release/PengyuLaider/Antigravity-Connect?style=flat-square&color=3c9c88&label=下载"></a>
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/actions/workflows/build.yml"><img alt="Windows 构建" src="https://github.com/PengyuLaider/Antigravity-Connect/actions/workflows/build.yml/badge.svg"></a>
  <img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-456b80?style=flat-square">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/License-MIT-456b80?style=flat-square"></a>
</p>

<p align="center"><b>下载一个 EXE，让程序找到 Antigravity、选出可用网络，并解释真正需要处理的错误。</b></p>
<p align="center"><a href="https://github.com/PengyuLaider/Antigravity-Connect/releases/latest">下载 Windows 版</a> · <a href="#三步使用">三步使用</a> · <a href="docs/troubleshooting.md">故障对照表</a> · <a href="docs/design.md">工作原理</a></p>

---

## 为什么做它

浏览器已经提示授权成功，Antigravity 却一直转圈；换一台电脑，安装目录、代理软件、监听端口又变了。手工修改 `--proxy-server` 和代理环境变量能够解决一部分连接问题，但很容易漏掉子进程、旧快捷方式或本地回调。

**Antigravity Connect** 把这些步骤放进一个原生 Windows 工具。同时，它会区分网络超时与地区、年龄、账号资格、额度等故障，避免把所有提示都解释成“换个端口”。

这是独立社区工具，与 Google 无隶属关系。它使用你已有的网络或代理服务；**账号所属地区更正、年龄验证和服务端授权仍由本人通过 Google 官方流程完成**。自动配置网络并不保证账号获得资格。

## 界面预览

![连接诊断界面](docs/images/app-preview.png)

*由真实 WPF 程序渲染的界面，使用明确标注的演示数据；玻璃质感侧栏、薄荷色主操作、可展开的诊断细节。*

<details>
<summary>展开查看地区提示与处理入口</summary>

![地区与账号指导](docs/images/region-guide.png)

</details>

## 三步使用

1. 在 [Releases](https://github.com/PengyuLaider/Antigravity-Connect/releases/latest) 下载 **AntigravityConnect.exe**。支持 Windows 10 2004 及以上 / Windows 11，x64。
2. 双击打开，程序自动检测。点击 **一键检测并修复**，完成快捷方式备份和网络启动配置。默认会尝试正常重启 Antigravity；应用要求保存文件时会等待，不强制结束进程。
3. 以后双击原来的 Antigravity 快捷方式，每次启动都会重新检查可用路径。端口变化后无需手改配置。需要撤销时，点 **恢复原配置**。

无需安装 Python、Node、.NET 或 WebView2，也不调用 PowerShell/CMD 脚本。运行时已打包在单一 EXE 中。首次配置会把该 EXE 复制到 `%LOCALAPPDATA%\AntigravityConnect`，因此原下载文件可以移动。

> 已有网络或代理服务必须本身可用。这个工具不会创建代理线路、自动登录网络服务，也不会提供账号。打开官方账号处理页面时会使用默认浏览器；本地诊断和修复本身不依赖浏览器运行。

## 自动完成什么

| 环节 | 程序的行为 |
| --- | --- |
| 找到应用 | 检查运行进程、注册表、标准安装目录、PATH、桌面及开始菜单快捷方式；兼容常见其他盘安装路径 |
| 发现代理 | 检查环境变量、Windows 系统代理/PAC，以及 Clash、Mihomo、V2Ray、Xray、sing-box 等进程的实际 TCP 监听端口 |
| 验证连接 | 并行比较直连、HTTP 和 SOCKS5；验证 Google 登录发现文档及四个 API/令牌端点的 HTTPS 可达性 |
| 选择路径 | 优先保留经过验证的系统/环境代理；否则优先健康直连，再从可用本地代理中选择 |
| 应用配置 | 通过原生进程 API 为 Antigravity 设置代理参数和进程级环境变量，绕过 localhost 回调 |
| 持久启动 | 将当前用户的相关快捷方式指向本工具，保留图标与原有非代理参数；每次启动重新检测 |
| 识别错误 | 对近期日志、可读取的 Antigravity 窗口文字/图像进行本地分类；支持手动导入截图和文字 |
| 恢复 | 保存原快捷方式字节；恢复时检查后续修改，有冲突则保留用户改动并提示 |

特殊的未注册便携安装可以用“选择其他安装位置”指定。代理密码认证、复杂 PAC 分流、缺少 Windows OCR 语言、无法读取的窗口等情况会给出提示，不伪装成成功。能力边界见 [设计说明](docs/design.md)。

## 地区与账号：先分清两件事

**网络出口与 Google 账号所属国家是两个不同信息。** 工具不能根据出口 IP 或一条泛化的 403 推断你的账号地区。

- 出现明确的地区/位置提示：先用同一个账号打开 [Google 条款页](https://policies.google.com/terms) 核对所属国家，并查看 [Antigravity 官方资格与地区说明](https://antigravity.google/docs/faq)。
- 若账号的地区记录有误：通过 [官方所属地区更正表单](https://policies.google.com/country-association-form) 申请，按真实情况填写。是否批准由 Google 决定。
- 只显示 `ineligible` 或验证要求：也可能涉及年龄、账号类型或服务权限，程序保留“需要进一步核对”的结论。
- 本人验证入口：[Google 年龄验证](https://myaccount.google.com/age-verification)。完成处理后，在 Antigravity 重新登录验证结果。

更多错误（超时、证书、回调、额度等）见 [故障对照与处理](docs/troubleshooting.md)。研究来源及截图核验记录见 [资料来源](docs/sources.md)。

## 隐私与恢复

- 本地分析近期日志和 Antigravity 窗口，不读取浏览器 Cookie、凭据库或 OAuth 令牌；窗口截图只在内存中处理。
- 网络检测只请求公开 Google 端点，无账号参数。没有遥测或自动上传诊断。
- 导出报告采用字段白名单，不包含用户名、安装路径、代理地址、截图或日志原文。
- 不改系统代理、不清除登录状态、不删除应用数据，不关闭 TLS 校验。
- 自动复制的启动器、配置和快捷方式备份存放在 `%LOCALAPPDATA%\AntigravityConnect`。卸载前先恢复快捷方式，再删除这个目录。

## 构建与验证

开发需要 **.NET 10 SDK** 和 Windows；最终用户不需要安装 SDK。

```powershell
dotnet build tests/Connect.Tests -c Release
dotnet run --project tests/Connect.Tests -c Release --no-build
dotnet publish src/Antigravity.Connect -c Release -r win-x64 --self-contained true -o dist/win-x64
```

输出 `dist/win-x64/AntigravityConnect.exe` 是自包含单文件。原生 .NET 库由运行时自动解压到用户临时目录，整个处理流程仍由 EXE 执行。

本地发布前验证了 **40 项测试**：包括三张真实支持论坛截图的 OCR 分类、代理路径选择、中文/空格参数、真实子进程环境变量、快捷方式重复配置和字节级恢复。另完成了 Windows 10 x64 的独立 EXE 启动及真实网络诊断。[验证范围](docs/verification.md)

GitHub Actions 重新构建并运行可复现的核心测试，然后上传独立 EXE。源码没有外部 UI 框架；使用 WPF、Windows 原生 API 和系统 OCR。发布物未使用商业代码签名证书，提供 SHA-256 校验文件。

## 项目结构

```text
src/Antigravity.Connect/   原生界面、诊断、识别与可恢复配置
tests/                    行为测试与子进程测试夹具
docs/                     原理、故障表、资料来源和界面预览
.github/workflows/        Windows 构建与验证
```

欢迎提供新的报错提示，建议只提交脱敏报告与裁剪后的错误区域。请勿公开账号邮箱、授权码、Token 或代理订阅。

**English:** A standalone Windows companion that discovers Antigravity installations and existing proxy listeners, verifies connectivity, configures reversible launch shortcuts, and explains network and account-eligibility errors. Local OCR; no Python or separately installed .NET runtime. Account verification and region corrections stay in Google's official user-driven flow.

MIT License · [PengyuLaider](https://github.com/PengyuLaider)

