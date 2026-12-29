# 资料与截图核验记录

## v1.1.0 核对记录

2026-12-29 在 Windows x64 环境验证。

- [Google Antigravity 网络文档](https://antigravity.google/docs/business/networking/) 列出个人版的 daily-cloudcode-pa.googleapis.com。旧的沙盒根地址实测返回 302 并指向内部登录，程序不跟随该重定向。
- [Google 桌面 OAuth 流程](https://developers.google.com/identity/protocols/oauth2/native-app) 区分浏览器回调与客户端换取令牌。[libcurl 错误表](https://curl.se/libcurl/c/libcurl-errors.html) 说明错误 28 为操作超时。
- [Gemini Windows 代理问题复现](https://support.google.com/gemini/thread/481986845/windows-app-v1-27-4-v1-29-2-oauth-login-loop-behind-windows-system-proxy-6s-timeout?hl=en) 和 [另一份社区复现](https://support.google.com/gemini/thread/481627442/gemini-for-windows-1-27-4-oauth-token-exchange-bypasses-windows-system-proxy-callback-4?hl=en-AU) 提供本地开关线索。已在 1.29.3 实机复核。这是社区记录，Google 后续版本可能调整配置。
- [FlClash](https://github.com/chen08209/FlClash) 及 [Microsoft Acrylic](https://learn.microsoft.com/en-us/windows/apps/design/style/acrylic) 提供桌面仪表盘、分区导航和透明层次的设计参考。界面代码、矢量背景、图标路径和演示画面由本项目实现。

## v1.0.0 核对记录

2026-11-28。以下资料用于解释已出现的错误，不代表 Google 对所有版本、所有账号的行为保证。软件没有在线下载执行“修复脚本”的功能。

## 官方依据

1. [Antigravity FAQ](https://antigravity.google/docs/faq)：个人账号、年龄、地区、组织账号条件；Google 条款页与所属地区更正入口。
2. [Google Terms](https://policies.google.com/terms) 与 [country association form](https://policies.google.com/country-association-form)：账号本人核对/更正所属地区。
3. [Antigravity Enterprise](https://antigravity.google/docs/enterprise)：企业网络与服务配置。公开端点探测不能代替带账号的实际模型请求。
4. [Chromium network settings](https://new.chromium.org/developers/design-documents/network-settings/)：客户端代理启动参数。
5. [Chromium SOCKS proxy](https://new.chromium.org/developers/design-documents/network-stack/socks-proxy/)：SOCKS5 URL 方案。
6. [Microsoft single-file deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/)：自包含单文件和原生库自动解压行为。
7. [Apple Materials](https://developer.apple.com/design/human-interface-guidelines/materials)：玻璃材质的层级、节制使用与可读性原则。本项目是 WPF 的视觉借鉴，并非 Apple Liquid Glass 原生实现。

## 真实错误样例

| 一手来源 | 核验内容 | 用于何处 |
| --- | --- | --- |
| [Google AI Forum: account verification / timeout](https://discuss.ai.google.dev/t/antigravity-account-verification-required-even-though-already-signed-in/184905) | 带截图的 `context deadline exceeded`，浏览器认证与客户端连通问题 | timeout / verification 规则；对原图做本地 OCR 回归 |
| [Google AI Forum: login eligibility](https://discuss.ai.google.dev/t/antigravity-login-issue-your-current-account-is-not-eligible-for-antigravity-try-signing-in-with-another/113498) | 泛化资格提示的截图，未必含地区原因 | eligibility 规则；对原图做本地 OCR 回归 |
| [Google One support: account location](https://support.google.com/googleone/thread/399104985) | 截图明确表示无法确定账号地区 | location-unknown 规则；对原图做本地 OCR 回归 |
| [Google AI Forum: cannot access](https://discuss.ai.google.dev/t/cannot-access-the-antigravity/204143) | 地区提示与官方论坛答复中的核对步骤 | region 与年龄指导 |
| [Google AI Forum: models HTTP 400 location](https://discuss.ai.google.dev/t/gemini-models-fail-with-http-400-location-error-in-antigravity-2-24-0/190955) | 认证成功后模型请求仍受地区/资格约束 | 不将网络可达等同于账号资格 |
| [Google AI Forum: verification loop](https://discuss.ai.google.dev/t/windows-app-2-29-0-verify-opens-authentication-successful-but-signing-in-again-still-returns-ineligible/198170) | 登录成功页面不一定完成资格验证 | verification 提示 |
| [Google AI Forum: HTTP 429](https://discuss.ai.google.dev/t/persistent-http-429-resource-exhausted-across-all-models/182741) | 额度显示与后端资源拒绝可能不一致 | quota 分类，不承诺网络配置可解决 |
| [Google AI Forum: country mismatch / suspension](https://discuss.ai.google.dev/t/antigravity-account-suspended-due-to-country-mismatch-need-clarification-on-regional-restrictions/202527) | 地区信息与账号停用属于不同处理流程 | account-disabled 分类 |

论坛用户报告用于确认症状，不能证明其猜测的根因。工具中的 TLS、DNS、代理认证、OAuth 和 HTTP 状态规则属于协议层诊断；不能单靠这些规则推断账号内部状态。

## 小红书与图片覆盖

项目需求特别提到了小红书。已尝试小红书站内页和站点限定检索，当前检索环境无法可靠读取相关笔记，因此没有将未核实的小红书内容写成事实或复现依据。改用可追溯的 Google 支持论坛原图，对三种报错实际执行 Windows OCR 与规则分类。后续提供公开可访问的笔记链接时，可继续扩充样例。

参考原图只在开发时用于本地研究，不随本仓库重新分发，也不复制第三方文章。仓库截图是本工具自己的原生界面，且明确标注演示数据。

## 维护原则

- 每条新规则附原始提示、来源和预期类别测试。
- 泛化资格提示与明确地区提示分开；裸 403 不直接匹配地区。
- 多个故障可同时存在，保留证据时间和来源。
- Google 条件可能变化；界面链接到官方当前说明，不内置永久不变的地区名单。
