## Antigravity Connect 1.1.0

下载 **AntigravityConnect.exe**，双击运行。适用于 Windows 10 2004 及以上和 Windows 11 x64，无需额外安装 .NET。

### Gemini 登录修复

浏览器确认过账号，Gemini 仍回到登录页时，打开 **Gemini 登录**。若显示回调已收到、换取凭证超时且系统代理可达，请按以下步骤操作。

1. 点 **启用代理解析**，确认备份并保存。
2. 点 **启动 Gemini**。如果 Gemini 正在运行，从系统托盘退出，工具会等待最多两分钟并重新打开它。
3. 由本人完成登录，返回工具查看三步结果。需要回退时点 **撤销修复**。

[图文教程与手动恢复](https://github.com/PengyuLaider/Antigravity-Connect/blob/v1.1.0/docs/gemini-login.md)

### 全新工作台

- 六个独立页面，深浅两套液态玻璃主题，记住上次选择。
- 连接诊断显示五项服务实测延迟。网络路径可展开查看详情，手选的路径在启动前再次验证。
- 更新 IDE 服务探测地址，避免旧沙盒地址跳转登录页造成误判。
- 支持拖入截图、粘贴图片或文字、本机 OCR、复制脱敏摘要和导出 JSON。
- Antigravity 快捷方式与 Gemini 设置分别备份、分别撤销。

已在 Windows x64 上完成 60 项行为测试及 42 个界面渲染组合。Gemini 登录修复在 1.29.3 上验证，其他版本请以检测和实际登录为准。

**升级与校验**　已使用 1.0.0 快捷方式的用户，可在原启动器退出后，用新版重新配置一次。发行文件未使用商业代码签名。可用 `Get-FileHash .\AntigravityConnect.exe -Algorithm SHA256` 对照附件 `SHA256SUMS.txt`。

独立社区工具，需要已有的网络和账号。不会修改系统代理、代办账号授权或自动上传诊断数据。
