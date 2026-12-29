# Antigravity Connect · v1.1.0

- 六个页面已接入统一的 WPF 玻璃主题，支持明暗切换。
- Gemini 登录、代理解析、撤销与脱敏导出可独立运行。
- Antigravity 允许选择通过复检的临时路径，补充截图粘贴与拖放。
- 完成 60 项行为测试、42 次界面渲染及单文件双模式只读诊断。

[版本说明](docs/release-1.1.0.md) · [验证范围](docs/verification.md) · [登录教程](docs/gemini-login.md)

---

## 1.0.0 交付记录

目标：公开 GitHub 仓库 + 独立 Windows EXE + 自动环境探测/网络修复 + 地区与其他故障识别 + 液态玻璃风格界面。

- [x] 确认用户选择公开仓库
- [x] 核对原始代理教程及官方地区/年龄/组织账号说明
- [x] 收集并核对报错截图，建立有来源的故障规则
- [x] 原生诊断引擎：安装/代理/网络/日志/截图
- [x] 可恢复的快捷方式配置与每次启动重新探测
- [x] 原生 WPF 界面与辅助功能
- [x] 自动测试与真实机器只读验证（40/40）
- [x] 自包含单 EXE 打包
- [x] README、截图、诊断说明、许可证、自动构建
- [x] GitHub 发布及下载校验

完成：100%。

- 公开仓库：https://github.com/PengyuLaider/Antigravity-Connect
- 正式版本：https://github.com/PengyuLaider/Antigravity-Connect/releases/tag/v1.0.0
- 最终代码云端验证：https://github.com/PengyuLaider/Antigravity-Connect/actions/runs/46054963723
- Release EXE：68,149,098 字节，下载回验 SHA-256 一致。
- SHA-256：`d7c62f928285ebd2053230e56bb5827cebe0a328d2ed28133ace1d4936eb6c63`

约束：本机可自动判定并修复的配置自动完成；Google 的账号地区更正、年龄验证和服务端授权由账号持有人通过官方入口完成，程序准确提示，不声称能代办或保证成功。
