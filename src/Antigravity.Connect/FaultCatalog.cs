using System.Text.RegularExpressions;

namespace Antigravity.Connect;

public static class FaultCatalog
{
    private record Rule(string Id, string Pattern, string Title, string Detail, string Action, string Url);
    private static readonly Rule[] Rules =
    [
        new("gemini-exchange", @"failed to exchange auth code\.?\s*transport error:\s*86\b|oauth_credential\.cc.{0,80}failed to exchange auth code.{0,100}deadline_exceeded", "登录凭证交换超时", "如果这是 Gemini 桌面端的提示，请打开 Gemini 登录页核对浏览器回调和代理。仅凭截图无法判断客户端是否已恢复。", "检查 Gemini 登录", "https://support.google.com/gemini/answer/18263854"),
        new("account-disabled", @"service has been disabled|violation of terms|account.{0,20}suspend|账号.{0,8}(停用|封禁)", "账号服务被停用", "这是服务端账号限制。代理配置无法解除，需通过官方支持或应用内申诉入口处理。", "官方支持", OfficialLinks.Support),
        new("region", @"not (currently )?available in your (location|country|region)|user location is not supported|unsupported.{0,12}(country|region|location)|地区.{0,8}(不支持|不可用)|所在.{0,8}(不可用|不支持)", "账号地区 / 服务地区待核对", "核对登录账号在 Google 条款页显示的所属国家，以及实际所在地是否受支持。若所属地区记录有误，可提交更正申请；代理连通不代表账号具备资格。", "申请更正所属地区", OfficialLinks.Region),
        new("location-unknown", @"unable to determine.{0,30}location|could not determine.{0,30}(location|country)|cannot determine.{0,30}location|无法确定.{0,12}(地区|位置)", "Google 无法确定账号地区", "先在 Google 条款页查看账号所属国家；地区记录错误时再申请更正。网络出口位置不能证明账号所属地区。", "查看账号所属地区", OfficialLinks.Terms),
        new("age", @"age.{0,12}(unverified|verification|required)|verify your age|under (the age of )?18|年龄.{0,8}(验证|未满)", "年龄资格需要验证", "Antigravity 对年龄有要求。符合条件的账号需要本人在 Google 页面完成验证，完成后重新登录。", "Google 年龄验证", OfficialLinks.Age),
        new("organization", @"workspace.{0,60}(not supported|not eligible|administrator)|organization.{0,40}(disabled|permission)|admin_policy_enforced|组织.{0,12}(禁止|管理员)", "组织账号或管理员策略限制", "工作/学校账号的支持方式与个人账号不同。确认所用产品版本，并联系组织管理员核对授权。", "官方账号说明", OfficialLinks.Faq),
        new("proxy-auth", @"proxy authentication required|http.{0,5}407|代理.{0,5}认证", "代理要求身份验证", "检测到了需要认证的代理。请在现有网络客户端中完成认证后重试，本工具不保存代理密码。", "网络配置说明", "https://antigravity.google/docs/enterprise"),
        new("tls", @"certificate.{0,30}(invalid|expired|verify|unknown)|CERT_[A-Z_]+|x509:|SSL_ERROR|证书.{0,8}(错误|过期|无效)", "TLS 证书校验失败", "检查电脑日期和企业网络证书链。工具保留 HTTPS 证书验证；不要通过关闭校验来掩盖问题。", "网络与企业配置", "https://antigravity.google/docs/enterprise"),
        new("timeout", @"context deadline exceeded|ETIMEDOUT|ERR_CONNECTION_TIMED_OUT|connect(ion)? timed out|token.{0,40}timeout|连接超时|请求超时", "连接或令牌交换超时", "浏览器授权成功后，客户端仍需连接 Google 服务。自动比较直连与已存在的代理，给客户端和子进程使用同一条可用路径。", "查看网络说明", "https://antigravity.google/docs/enterprise"),
        new("refused", @"ECONNREFUSED|ERR_PROXY_CONNECTION_FAILED|ERR_CONNECTION_REFUSED|connection refused|actively refused|连接被拒绝", "代理端口或连接被拒绝", "常见原因是旧端口或代理没有运行。重新扫描实际监听端口，不固定使用 7890。", "官方排障", OfficialLinks.Support),
        new("dns", @"ENOTFOUND|ERR_NAME_NOT_RESOLVED|no such host|name resolution|无法解析", "域名解析失败", "检查当前网络和代理的 DNS 可用性。程序会分别测试现有连接路径，不改写系统 DNS。", "网络配置说明", "https://antigravity.google/docs/enterprise"),
        new("quota", @"RESOURCE_EXHAUSTED|quota.{0,20}(exceeded|exhausted)|rate.limit|too many requests|HTTP.{0,5}429|额度.{0,8}(耗尽|不足)", "额度或请求频率限制", "网络配置无法增加额度。查看应用内用量和重置时间，稍后再试。", "官方计划说明", "https://antigravity.google/docs/plans"),
        new("server", @"HTTP.{0,5}50[234]|service unavailable|bad gateway|internal server error|服务.{0,6}暂不可用", "服务端暂时不可用", "保留当前配置，稍后重试；若持续出现，向官方提供脱敏诊断信息。", "官方支持", OfficialLinks.Support),
        new("oauth", @"invalid_grant|redirect_uri_mismatch|invalid_client|state mismatch|authorization code.{0,20}(expired|invalid)", "登录授权或回调失败", "使用应用新生成的登录链接，在同一账号完成授权；过期授权码无法通过更换代理修复。本地回调保持绕过代理。", "登录说明", "https://antigravity.google/docs/authenticate"),
        new("verification", @"verification required|verify your account|VALIDATION_REQUIRED|请验证.{0,8}账号", "账号验证尚未完成", "浏览器显示登录成功，不一定代表资格验证完成。先检查下方网络结果，再在 Antigravity 的 Verify 流程完成本人验证。", "账号与年龄说明", OfficialLinks.Faq),
        new("eligibility", @"ineligible|not eligible|不符合.{0,8}(资格|条件)|FAILED_PRECONDITION|PERMISSION_DENIED", "账号资格需要进一步核对", "此提示不能单独证明是地区问题。依次核对所属地区、年龄、账号类型及服务权限；只看到 403 或资格失败时不自动断言原因。", "核对账号资格", OfficialLinks.Faq),
        new("unknown-error", @"unexpected error|unknown error|发生意外错误", "未明确原因的错误", "现有提示不足以确定根因。结合网络结果与最近日志；也可导入报错截图或文字补充识别。", "官方支持", OfficialLinks.Support)
    ];

    public static List<Finding> Analyze(string text, string source)
    {
        if (text.Length > 1024 * 1024) text = text[^ (1024 * 1024)..];
        // OCR line breaks and wrapped UI text must not change the classification.
        text = Regex.Replace(text, @"\s+", " ");
        var hits = new List<Finding>();
        foreach (var rule in Rules)
            if (Regex.IsMatch(text, rule.Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(300)))
                hits.Add(new(rule.Id, rule.Title, rule.Detail, rule.Action, rule.Url, source));
        if (hits.Any(x => x.Id is "region" or "location-unknown" or "age" or "account-disabled" or "organization"))
            hits.RemoveAll(x => x.Id == "eligibility");
        return hits;
    }
}
