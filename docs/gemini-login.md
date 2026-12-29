# Windows 版 Gemini 登录修复指南

**适用现象**　你已经在浏览器里选好 Google 账号并确认授权，回到 Gemini 桌面客户端，等几秒又看到了登录按钮。网页版、Gemini CLI 和 Antigravity IDE 使用各自的登录流程。

[下载 AntigravityConnect.exe](https://github.com/PengyuLaider/Antigravity-Connect/releases/download/v1.1.0/AntigravityConnect.exe) · [查看版本和校验文件](https://github.com/PengyuLaider/Antigravity-Connect/releases/tag/v1.1.0)

## 先看登录停在哪一步

打开工具，在左侧选 **Gemini 登录**。无需安装 Antigravity。检测通常需要几秒，可以先在 Gemini 里重试一次。保持这页打开，本地登录记录发生变化时，页面会自动更新。

![客户端收到回调后，凭证交换超时的示例](images/gemini-login.png)

| 页面显示 | 可以确认什么 | 怎么处理 |
| --- | --- | --- |
| 等待浏览器返回授权结果 | 客户端尚未记录收到回调 | 完成账号确认。若网页已完成，检查是否拦截 localhost 或 127.0.0.1，回到客户端重新点登录 |
| 浏览器已回传，换取凭证超时 | 客户端收到了回调，但没有及时从 Google 换到凭证 | 如果直连超时且系统代理可达，按下方步骤启用代理解析 |
| 此地址走直连、代理连接失败或两条路径都不通 | 当前没有通过检查的系统代理 | 检查已有代理是否在运行、Windows 是否已启用系统代理，再点「重新检测」 |
| 授权成功，等待客户端会话 | 已取得凭证，会话还在初始化 | 等待页面更新。若建立会话失败，核对客户端的具体报错 |
| 最近一次登录已完成 | 当前读取的最近一次尝试已有成功的会话记录 | 回到 Gemini 确认聊天页，无需重复改配置 |

## 让 Gemini 使用 Windows 现有代理

1. **确认前提。** 已有可用的 Windows 代理，页面显示「系统代理 · 可达」。仅开启某个浏览器的代理扩展时，Windows 桌面程序未必能使用它。
2. **启用代理解析。** 点「启用代理解析」，看清提示后确认。工具会复检，在本机保存原始备份，只将 `EnableProxyResolver` 设为布尔值 `true`。如果你已自行启用，工具会保留原状。
3. **完全退出并重开。** 点「启动 Gemini」。若 Gemini 正在运行，在两分钟内右键 Windows 任务栏右下角的 Gemini 图标，选「退出」。保持诊断页打开，工具检测到进程结束后会重新启动 Gemini。只点窗口的 × 可能会让它留在托盘。也可以先从托盘退出，再从开始菜单手动启动。
4. **本人确认。** 在重开的 Gemini 里点「登录」，在浏览器选择账号并确认。不要复用之前的授权链接。保留诊断页，观察「浏览器回调 → 换取凭证 → 客户端会话」。登录进度根据新日志更新，网络耗时要点「重新检测」才会刷新。

![授权完成且客户端会话已建立的示例](images/gemini-success.png)

**验证方法**　优先确认自己能否进入聊天界面。`已启用` 表示文件已保存，`已加载` 表示日志显示客户端启动时加载了代理解析。网络检测会用空参数访问登录接口，预期的 HTTP 400 和 OAuth 错误只说明接口有响应。工具不访问你的浏览器、登录凭据或账号内容。

## 为何这招有效

桌面登录分两段。浏览器把授权结果送回电脑之后，客户端还要自行连接 Google 换取凭证。某些 Windows 版本的 Gemini 在这一步没有沿用系统代理。已复现的场景中，浏览器回调正常，约 6 秒后出现 `Failed to exchange auth code` 和 `Transport error: 86`。设置进程代理变量未能改变这一结果。启用 Gemini 的代理解析后，客户端记录了 `Proxy type resolved to FIXED`，约 0.7 秒完成凭证交换，随后完成了会话初始化。

该配置来自 [Google Gemini 帮助社区的复现记录](https://support.google.com/gemini/thread/481986845/windows-app-v1-27-4-v1-29-2-oauth-login-loop-behind-windows-system-proxy-6s-timeout?hl=en)，本机在 Gemini 1.29.3 上验证。不同客户端版本可能更改开关或日志格式。查看 [Google 桌面 OAuth 登录流程](https://developers.google.com/identity/protocols/oauth2/native-app) 和 [Windows 客户端说明](https://support.google.com/gemini/answer/18263854)。账号被拒绝、地区或年龄要求、管理员限制需要分别处理。

## 手动操作与撤销

只想手动处理时，可跳过工具步骤，先从托盘退出 Gemini。按 `Win + R`，输入 `%LOCALAPPDATA%\Google\Gemini\Config`。如果没有 `sys_preferences.json`，用 UTF-8 创建这个文件，确保文件名没有多余的 `.txt` 后缀。

```json
{
  "EnableProxyResolver": true
}
```

如果已有文件，先另存一个原始副本，再在**现有 JSON 对象**中增加或修改这一个键，保留所有其他字段。发现重复键、格式错误或文件被占用时先停下。重新打开 Gemini 后再发起登录。

- 用工具启用的，在「Gemini 登录」页点 **撤销修复**。原来没有文件时，只移除由本工具新建且未被后续修改的那份文件。原来已有文件时，按字节恢复。撤销后需要从托盘退出并重开。
- 手动启用的，工具没有你的原始备份。要撤销时恢复手动备份，或只移除自己添加的键。不要删除整个 Config 目录。
- 若提示配置已被其他程序修改，先保留当前文件，并检查自己的备份。本工具的恢复记录在 `%LOCALAPPDATA%\AntigravityConnect\gemini-backup.json`，包括原配置内容，只保留在本机。不要上传它。

需要求助时可以点 **复制摘要** 或 **导出诊断**。只分享脱敏结果，不公开原始日志、完整回调链接、验证码或代理地址。
