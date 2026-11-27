using System.Text.Json;

namespace Antigravity.Connect;

public record Installation(string Path, string Version, string Source);
public record Route(string? Proxy, string Source)
{
    public string Label => Proxy ?? "直连 / 当前网络";
}
public record Probe(string Name, string Host, bool Reachable, int? Status, long Milliseconds, string Detail);
public record RouteResult(Route Route, List<Probe> Probes)
{
    public bool Healthy => Probes.Count == NetworkProbe.Endpoints.Length && Probes.All(x => x.Reachable);
    public int Score => Probes.Count(x => x.Reachable);
    public long Latency => Probes.Sum(x => x.Milliseconds);
}
public record Finding(string Id, string Title, string Detail, string Action, string Url, string Evidence, string Level = "attention");
public class Diagnosis
{
    public DateTimeOffset CheckedAt { get; set; } = DateTimeOffset.Now;
    public string Platform { get; set; } = $"Windows {Environment.OSVersion.Version} / {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}";
    public List<Installation> Installations { get; set; } = [];
    public List<RouteResult> Routes { get; set; } = [];
    public RouteResult? Selected { get; set; }
    public List<Finding> Findings { get; set; } = [];
    public List<string> Notes { get; set; } = [];
    public bool CanConfigure => Installations.Count > 0 && Selected?.Healthy == true;
}
public static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public static T? Read<T>(string path) => File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) : default;
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(value, Options));
        File.Move(temp, path, true);
    }
}
public static class OfficialLinks
{
    public const string Faq = "https://antigravity.google/docs/faq";
    public const string Terms = "https://policies.google.com/terms";
    public const string Region = "https://policies.google.com/country-association-form";
    public const string Age = "https://myaccount.google.com/age-verification";
    public const string Download = "https://antigravity.google/download";
    public const string Support = "https://discuss.ai.google.dev/c/antigravity/";
}
