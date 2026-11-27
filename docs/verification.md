# v1.0.0 验证范围

验证环境：Windows 10 x64，构建 SDK 10.0.404。测试与本机诊断在 2026-11-28 完成。

| 项目 | 证据与结果 |
| --- | --- |
| 核心回归 | 36/36 通过，覆盖 16 类规则、优先级、负例、代理解析/选择、参数、环境变量、快捷方式恢复与冲突 |
| 本地 OCR | Windows OCR 实际识别生成的截图；另对三张 Google 支持论坛原图分类，3/3 通过 |
| 子进程启动 | 使用隔离的 `Antigravity.exe` 测试夹具，实际检查 HTTPS_PROXY、NO_PROXY 和中文空格参数，1/1 通过 |
| 合计 | 40/40 通过，不修改真实 Antigravity 快捷方式或账号 |
| 单文件 | 发布目录只有一个 EXE；复制到空目录，DOTNET_ROOT 指向不存在路径仍正常启动渲染，退出码 0 |
| 本机只读诊断 | 成功发现 Antigravity 2.36.0；直连超时，现有系统 HTTP 代理和本地 SOCKS5 完成 5/5 端点验证 |
| 视觉检查 | 实际原生窗口内容渲染，1160 与 940 DIP 宽度；检查主操作对比度、中文换行与地区页面；截图见 docs/images |
| 文字对比度 | 五组主要前景/背景配色通过 WCAG AA 文字门，最小 5.54:1；不将该计算等同于完整辅助功能认证 |
| 云端验证 | [最终代码的 Windows 构建与测试通过](https://github.com/PengyuLaider/Antigravity-Connect/actions/runs/46054963723) |
| 发布回验 | 从正式 Release 下载 EXE，大小 68,149,098 字节，SHA-256 与本地最终产物完全一致 |

测试使用独立临时目录构造快捷方式和启动夹具，不以用户已经修好的应用为可写测试目标。网络实测只证明当时这台机器的路径可达。

## 可复现测试

```powershell
dotnet build tests/Connect.Tests -c Release
dotnet run --project tests/Connect.Tests -c Release --no-build
```

测试程序可接收三个可选参数：JSON 输出路径、存放研究用原图的目录、编译后的 `tests/LaunchFixture` EXE 路径。第三方原图不随仓库分发；CI 运行核心回归和隔离子进程测试，不把未运行的原图测试计为 CI 已通过。

## 明确未验证的范围

- 未对任意 Windows 设备、所有代理软件或所有 Antigravity 版本作保证。
- 未在 Windows ARM64 原生设备、每种企业 PAC/认证网络上运行。
- 未使用真实账号测试地区更正、年龄验证或服务端申诉的审批结果。
- 可访问性窗口读取与 OCR 是尽力获取线索，权限/最小化/渲染差异可能使其不可用。
- 构建产物没有商业证书签名；提供 SHA-256，发布后验证下载内容与本地产物一致。

不要把截图演示数据、无凭据 HTTP 404 或绿色构建徽章解释为 Google 账号/模型验证成功。

正式 EXE 的 SHA-256：`d7c62f928285ebd2053230e56bb5827cebe0a328d2ed28133ace1d4936eb6c63`。

