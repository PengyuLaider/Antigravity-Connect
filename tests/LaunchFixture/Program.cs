using System.Text.Json;
var output=Environment.GetEnvironmentVariable("CONNECT_FIXTURE_REPORT");
if(string.IsNullOrEmpty(output))return;
File.WriteAllText(output,JsonSerializer.Serialize(new{arguments=args,http=Environment.GetEnvironmentVariable("HTTP_PROXY"),https=Environment.GetEnvironmentVariable("HTTPS_PROXY"),noProxy=Environment.GetEnvironmentVariable("NO_PROXY"),all=Environment.GetEnvironmentVariable("ALL_PROXY")}));
await Task.Delay(2500);
