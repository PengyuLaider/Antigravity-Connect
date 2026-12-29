<p align="center"><img src="docs/images/banner.svg" alt="Antigravity Connect · Windows 连接诊断与 Gemini 登录修复" width="100%"></p>

<p align="center">
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/releases/latest"><img alt="最新版本" src="https://img.shields.io/github/v/release/PengyuLaider/Antigravity-Connect?style=flat-square&color=238879"></a>
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/actions/workflows/build.yml"><img alt="Windows 构建" src="https://github.com/PengyuLaider/Antigravity-Connect/actions/workflows/build.yml/badge.svg"></a>
  <img alt="Windows 10 / 11 x64" src="https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-456b80?style=flat-square">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/badge/License-MIT-456b80?style=flat-square"></a>
</p>

<p align="center"><b>在一个 Windows 工具里诊断 Antigravity 网络，解决 Gemini 浏览器授权后又回到登录页的问题。</b></p>
<p align="center">
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/releases/latest/download/AntigravityConnect.exe"><b>下载 Windows 单文件 EXE</b></a> ·
  <a href="https://github.com/PengyuLaider/Antigravity-Connect/releases/latest">版本说明与校验值</a> ·
  <a href="docs/gemini-login.md">Gemini 修复教程</a> ·
  <a href="docs/troubleshooting.md">错误对照表</a>
</p>

![新版深色工作台](docs/images/app-preview.png)

支持 Windows 10 2004 及以上、Windows 11 x64。下载后双击即可运行，无需额外安装 Python、Node、.NET 或 WebView2。独立社区项目，与 Google 无隶属关系。请使用自己已有的网络与账号。

## 从你遇到的问题开始

| 现象 | 在哪里操作 | 处理方式 |
| --- | --- | --- |
| 浏览器授权成功，Gemini 又回到登录页 | **Gemini 登录** | 查看回调、凭证交换和会话。系统代理可用时，可以启用客户端代理解析 |
| Antigravity 转圈或无法连接 | **连接诊断** | 检查五项服务和安装位置，配置可恢复的启动快捷方式 |
| 本机有多个代理，不知道该选哪个 | **网络路径** | 展开每条路径查看失败项和延迟，可为本次启动优先选择已验证的路径 |
| 有报错或截图，分不清原因 | **报错识别** | 粘贴文字、粘贴图片或拖入截图，使用 Windows OCR 本地识别 |
| 出现 location、ineligible 或年龄提示 | **地区与账号** | 区分地区、账号类型和验证要求，按需前往官方页面 |
| 想撤销改动 | **使用说明** | 两种应用各自备份，分别还原。后续修改有冲突时保留原文件 |

## 修复 Gemini 登录循环

![Gemini 诊断浅色界面](docs/images/gemini-login.png)

1. 选 **Gemini 登录**。只需要安装 Windows 版 Gemini。观察登录停在「浏览器回调」「换取凭证」还是「客户端会话」。
2. 若回调已收到、凭证交换超时，且系统代理测试可达，点 **启用代理解析** 并确认。工具会先复检再备份，只将 Gemini 的 `EnableProxyResolver` 设为 `true`。
3. 点 **启动 Gemini**。如果它还在运行，从 Windows 托盘右键退出 Gemini，工具可等待两分钟自动重开。随后由你在客户端重新发起登录，并在浏览器确认。
4. 保持诊断页打开，等待显示「最近一次登录已完成」。手动启用过的开关会保持原样。**撤销修复** 只处理本工具的修改。

该方法已在 Gemini 1.29.3 上验证。其他版本可能调整配置和日志格式。详见 [完整教程、手动配置与恢复](docs/gemini-login.md)。

## 配置 Antigravity

1. 在 **连接诊断** 查看安装路径和五项服务结果。未自动发现时，可指定 `Antigravity.exe`。
2. 可在 **网络路径** 选一条检测全部通过的路径。默认优先健康的系统或环境代理，再考虑直连和本地代理。手选仅在本次窗口中有效，失效时会恢复自动选择。
3. 点 **一键检测并修复** 备份并配置当前用户的快捷方式。可关闭「修复后正常重启」。若应用还有保存提示，工具会等待，不会强制结束进程。
4. 以后使用原快捷方式即可。每次启动都会重新检测，端口变化后无需手改配置。需要回退时，点 **恢复快捷方式**。

首次配置会把启动器复制到 `%LOCALAPPDATA%\AntigravityConnect`，此后可移动原下载文件。若从 v1.0.0 升级，运行新版并重新配置一次即可更新托管的启动器。请在原启动器退出后操作。GitHub 下载的 EXE 未使用商业代码签名，发布页提供 SHA-256。

## 更多界面

图中均为原生 WPF 界面与演示数据。右上角可以切换深浅主题。玻璃背景由应用内绘制，界面效果不需要采集桌面。

<details>
<summary>展开查看浅色首页、网络路径、登录成功、报错识别、地区与账号、使用说明</summary>

![浅色首页](docs/images/app-light.png)
![网络路径](docs/images/network-routes.png)
![登录成功示例](docs/images/gemini-success.png)
![报错识别](docs/images/identify.png)
![地区与账号](docs/images/region-guide.png)
![使用说明](docs/images/guide.png)

</details>

## 数据与边界

- 诊断使用已有网络和代理，不提供代理线路，不修改 Windows 代理、系统 DNS 或证书设置。认证代理和复杂 PAC 规则可能需要单独处理。
- Antigravity 可在本机分析近期日志及自身窗口的文字和截图。Gemini 登录页读取客户端配置和日志末尾，提取最近一次尝试的阶段与时间。无需提供邮箱、授权码或密码。
- Gemini 探测使用空参数，预期 OAuth 错误仅证明网络可达。网络可达不保证账号资格。工具不会代理用户完成登录、年龄验证、地区更正或申诉。
- 复制摘要和导出报告采用受限字段，不包含原始日志、截图、账号、安装路径和代理地址。备份可能含原始设置，请勿分享。卸载前请分别撤销需要还原的配置，再移除工具目录。
- 只有用户点击标有 ↗ 的外部链接才会打开官方网页。工具不自动上传诊断结果。

## 命令行

在 EXE 所在目录运行。导出时请选择新的文件名。

```powershell
.\AntigravityConnect.exe --gemini
.\AntigravityConnect.exe --diagnose-gemini --out gemini-report.json
.\AntigravityConnect.exe --diagnose --out antigravity-report.json
```

第一条直接进入 Gemini 登录页，后两条在后台运行只读诊断并写出 JSON。后台诊断不会启动或关闭目标应用，也不读取窗口。

## 构建与验证

在 Windows 上使用 .NET 10 SDK。仓库包含可复现的行为测试、独立启动夹具与离屏渲染测试。

```powershell
dotnet build tests/Connect.Tests -c Release
dotnet build tests/LaunchFixture -c Release
dotnet run --project tests/Connect.Tests -c Release --no-build -- test-results/core.json unused tests/LaunchFixture/bin/Release/net10.0/Antigravity.exe
dotnet run --project tests/Connect.Tests -c Release --no-build -- --render test-results/ui
dotnet publish src/Antigravity.Connect -c Release -r win-x64 --self-contained true -o dist/win-x64
```

[验证范围](docs/verification.md) · [实现说明](docs/design.md) · [参考资料](docs/sources.md) · [更新记录](CHANGELOG.md) · [MIT 许可证](LICENSE)

**English** — A standalone Windows companion for Antigravity connectivity and Gemini desktop sign-in diagnostics. Compares network paths, verifies sign-in stages, and offers reversible per-user configuration. No automatic sign-in or account changes.
