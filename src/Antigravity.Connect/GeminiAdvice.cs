namespace Antigravity.Connect;

public record GeminiAdvice(string Title, string Detail, string Badge, bool Warn = false)
{
    public static GeminiAdvice From(GeminiDiagnostic d)
    {
        var log = d.Login;
        bool enabled = d.Config.Preference == GeminiPreference.Enabled;
        if (!d.Config.Installed)
            return new("未找到 Windows 版 Gemini", "请先安装并打开一次 Google 的 Gemini 桌面客户端。此功能不适用于网页版、Gemini CLI 或 IDE 插件。", "未检测到应用", true);
        if (d.Config.Preference == GeminiPreference.Unreadable)
            return new("无法安全读取配置", "配置或备份格式异常、受保护或被占用。请先检查文件，工具已停止写入。", "保留原文件", true);
        if (d.Config.Backup == GeminiBackup.Conflict)
            return new("修复后的配置有新改动", "为了保留后续修改，已暂停覆盖和撤销。可对照原始备份手动检查代理解析开关。", "需要核对", true);
        if (log.Phase == GeminiPhase.SignedIn && d.Windows.State != GeminiReach.Ok && d.Direct.State != GeminiReach.Ok)
            return new("此前登录成功，当前网络异常", "最近一次登录已建立会话，但这次测试未连通 Google。请先检查网络，再重新检测。", "检查网络", true);
        if (log.Phase == GeminiPhase.SignedIn)
            return new("最近一次登录已完成", (log.FixedProxy ? "Gemini 已通过 Windows 代理换取凭证，并建立了客户端会话。" : "Gemini 已建立客户端会话。")
                + $"完成时间 {log.Completed?.LocalDateTime:MM-dd HH:mm:ss}，无需重复修复。", "登录成功");
        if (log.Phase == GeminiPhase.ExchangeTimeout && !enabled && d.CanRepair)
            return new("浏览器已回传，换取凭证超时",
                d.Direct.State == GeminiReach.Timeout
                ? "直连 Google 登录接口超时，Windows 代理可达。启用代理解析后，Gemini 将跟随现有系统代理。"
                : "系统代理可以访问登录接口。如果反复回到登录页，可让 Gemini 跟随 Windows 代理再试一次。",
                "可以修复", true);
        if (log.Phase == GeminiPhase.Waiting)
            return new("等待浏览器返回授权结果", "请完成浏览器里的账号确认。若页面已经提示成功，请检查本机回调是否被拦截，再从客户端发起新登录。", "等待回调");
        if (log.Phase == GeminiPhase.Exchanging)
            return new("正在核对凭证交换结果", "当前记录还没有最终结果。完成登录后，本页会自动更新。", "等待结果");
        if (log.Phase == GeminiPhase.Authorized)
            return new("授权成功，等待客户端会话", "凭证已换取成功。等 Gemini 完成会话初始化后，再确认是否进入聊天页。", "等待会话");
        if (log.Phase == GeminiPhase.SessionFailed)
            return new("授权成功，建立会话失败", "请检查 Gemini 客户端的错误提示和网络状态。换取凭证这一步已经完成。", "会话异常", true);
        if (log.Phase == GeminiPhase.Failed)
            return new("这次登录未完成", "没有发现回调后换取凭证超时的完整记录。请先核对浏览器授权和客户端报错，重新发起登录。", "需要核对", true);
        if (enabled && !d.Loaded)
            return new("配置已启用，等待客户端加载", "请在任务栏托盘右键 Gemini，选择「退出」，再启动客户端。本页会根据新的启动和登录记录更新结果。", "等待重启");
        if (log.Phase == GeminiPhase.ExchangeTimeout && log.FixedProxy)
            return new("使用代理后仍然超时", "客户端已使用代理，请先恢复代理到 Google 的连接，再重新登录。", "检查网络", true);
        if (d.Windows.State != GeminiReach.Ok && d.Direct.State != GeminiReach.Ok)
            return new("登录接口暂时不可达", "请先检查网络和现有代理，确保 Windows 系统代理已开启并可访问 Google，再点「重新检测」。", "检查网络", true);
        if (enabled && log.Phase == GeminiPhase.ExchangeTimeout)
            return new("已加载配置，凭证交换仍超时", "检查 Windows 代理的分流规则与客户端版本。当前设置已开启，重复写入不会改变连接。", "需要核对", true);
        if (enabled)
            return new("代理解析已加载", "请在 Gemini 中点「登录」，用浏览器完成账号确认。此页会自动显示本次登录进度。", "等待登录");
        if (d.Windows.State != GeminiReach.Ok)
            return new("直连可用，请先尝试登录", "当前没有检测到可用于登录接口的系统代理。请在 Gemini 中登录，遇到问题后再检查本页。", "直连可达");
        return new("尚未看到新的登录记录",
            d.Direct.State == GeminiReach.Ok ? "两条路径均可达。建议先正常登录，反复回到登录页时再启用代理解析。"
            : "系统代理可达，直连未通过。先在 Gemini 中尝试登录，若授权后仍回到登录页，可启用代理解析。", "待验证");
    }
}
