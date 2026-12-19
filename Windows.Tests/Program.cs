using ChatGPTUsage.Windows;

LauncherTests.Run();
await ProviderTests.RunAsync();
var checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception(description);
    checks++;
}
void RejectChecksum(string text, UpdateAssetInfo asset)
{
    try { UpdateInstaller.VerifyChecksumFile(text, asset); }
    catch (InvalidDataException) { checks++; return; }
    throw new Exception("Accepted invalid checksum: " + text);
}

const string name = "LLMUsage-Setup-1.0.25.exe";
var digest = new string('a', 64);
UpdateAssetInfo Asset(string file) => new(file,
    "https://github.com/bradjfitz/llm-usage-widget/releases/download/v1.0.25/" + file, 90, "sha256:" + digest);
var installer = Asset(name);
var checksum = Asset(name + ".sha256");
var release = new UpdateCheckService.GitHubRelease("v1.0.25",
    "https://github.com/bradjfitz/llm-usage-widget/releases/tag/v1.0.25", [installer, checksum]);
AvailableUpdateInfo? Parse(UpdateCheckService.GitHubRelease value) => UpdateCheckService.AvailableUpdate(value, new Version(1, 0, 24));

Check(Parse(release)?.Package?.Installer == installer, "Valid release did not offer installation");
Check(UpdateCheckService.AvailableUpdate(release, new Version(1, 0, 25)) is null, "Offered current version");
Check(UpdateCheckService.AvailableUpdate(release, new Version(1, 0, 26)) is null, "Offered older version");
Check(Parse(release with { Assets = null }) is { Package: null }, "Missing assets must retain manual release link");
Check(Parse(release with { Assets = [installer] }) is { Package: null }, "Accepted missing checksum");
Check(Parse(release with { Assets = [installer, installer, checksum] }) is { Package: null }, "Accepted duplicate installer");
foreach (var value in new[] {
    installer with { DownloadUrl = "https://example.com/" + name },
    installer with { DownloadUrl = installer.DownloadUrl.Replace("bradjfitz", "other") },
    installer with { DownloadUrl = installer.DownloadUrl + "?download=1" },
    installer with { Digest = null }, installer with { Digest = "sha256:" + new string('g', 64) },
    installer with { Size = 0 }, installer with { Size = 600L * 1024 * 1024 }
}) Check(Parse(release with { Assets = [value, checksum] }) is { Package: null }, "Accepted invalid installer metadata");
foreach (var value in new[] {
    release with { HtmlUrl = release.HtmlUrl.Replace("bradjfitz", "other") },
    release with { HtmlUrl = release.HtmlUrl.Replace("github.com", "github.com:444") },
    release with { Draft = true }, release with { Prerelease = true }, release with { TagName = "v+1.0.25" }
}) Check(Parse(value) is null, "Accepted invalid release");
UpdateInstaller.VerifyChecksumFile($"{digest}  {name}\n", installer);
UpdateInstaller.VerifyChecksumFile($"{digest.ToUpperInvariant()} *{name}\n", installer);
checks += 2;
RejectChecksum($"{digest}  wrong.exe", installer);
RejectChecksum($"{new string('b', 64)}  {name}", installer);
RejectChecksum($"{digest}  {name}\nextra", installer);
RejectChecksum("invalid", installer);
foreach (var url in new[] { "https://github.com/file", "https://release-assets.githubusercontent.com/file?signature=example", "https://objects.githubusercontent.com/file" })
    Check(UpdateInstaller.IsAllowedDownloadUri(new Uri(url)), "Rejected GitHub download host");
foreach (var url in new[] { "http://github.com/file", "https://github.com:444/file", "https://user@github.com/file", "https://github.com.example.com/file", "file:///tmp/package.exe" })
    Check(!UpdateInstaller.IsAllowedDownloadUri(new Uri(url)), "Accepted unsafe redirect");
Check(Parse(release with { HtmlUrl = release.HtmlUrl.Replace("bradjfitz/llm-usage-widget", "asetho/ChatGPT-Usage") }) is null, "Accepted upstream release");
Check(Parse(release with { Assets = [installer with { DownloadUrl = installer.DownloadUrl.Replace("bradjfitz/llm-usage-widget", "asetho/ChatGPT-Usage") }, checksum] }) is { Package: null }, "Accepted upstream asset");
Console.WriteLine($"PASS: {checks} update checks");

var checksBeforeCodexCli = checks;
Check(CodexCliUpdateService.ParseVersion("codex-cli 0.174.0\r\n") == new Version(0, 174, 0), "Stable installed Codex version not recognized");
Check(CodexCliUpdateService.ParseVersion("codex-cli 0.175.0-alpha.1") is null, "Prerelease install treated as stable");
Check(CodexCliUpdateService.ParseVersionText("codex-cli 0.174.0-alpha.17\r\n") == "0.174.0-alpha.17",
    "Bundled prerelease version was not recognized for display");
Check(CodexCliUpdateService.ParseVersionText("codex-cli 0.174.0\r\nunexpected output") is null,
    "Extra output was accepted as a version label");
Check(CodexCliUpdateService.ParseRelease("""{"tag_name":"rust-v0.174.0","draft":false,"prerelease":false}""")?.Version
    == new Version(0, 174, 0), "Stable Codex release not recognized");
Check(CodexCliUpdateService.ParseRelease("""{"tag_name":"rust-v0.175.0-alpha.1","draft":false,"prerelease":true}""") is null,
    "Codex prerelease was offered");
Console.WriteLine($"PASS: {checks - checksBeforeCodexCli} Codex CLI release checks");

var culture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
var checksBeforeCreditFormatting = checks;
Check(CreditBalanceFormatter.Format("60473.9179850000", culture) == "60,474", "Fractional credit balance did not round up");
Check(CreditBalanceFormatter.Format("60473.001", culture) == "60,474", "Fraction below half a credit did not round up");
Check(CreditBalanceFormatter.Format("60473", culture) == "60,473", "Whole credit balance changed");
Check(CreditBalanceFormatter.Format("0.001", culture) == "1", "Positive balance below one credit did not round up to one");
Check(CreditBalanceFormatter.Format("0", culture) == "0", "Zero credit balance did not display");
Check(CreditBalanceFormatter.Format("-1.25", culture) == "0", "Negative credit balance did not display as zero");
Check(CreditBalanceFormatter.Format("invalid", culture) is null, "Invalid credit balance was displayed");
Console.WriteLine($"PASS: {checks - checksBeforeCreditFormatting} credit formatting checks");

var billingEnd = new DateTimeOffset(2027, 1, 19, 19, 0, 0, TimeSpan.FromHours(-5));
var beforeReset = billingEnd.AddSeconds(-1);
var cycleLimit = System.Text.Json.JsonSerializer.Deserialize<IndividualUsageLimit>(
    $$"""{"unit":"credit","limit":"10250","used":"1234.567","remainingPercent":88,"resetsAt":{{billingEnd.ToUnixTimeSeconds()}}}""",
    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
Check(CreditBalanceFormatter.CycleUsed(cycleLimit, beforeReset, culture) == "1,234.57",
    "Use reported spend, not the rounded allowance percentage");
Check(CreditBalanceFormatter.CycleTotal(cycleLimit, beforeReset, culture) == "10,250",
    "Use the reported period limit independently of rounded percentages or balance");
Check(CreditBalanceFormatter.CycleTotal(cycleLimit, billingEnd, culture) is null, "Expired cap shown");
Check(CreditBalanceFormatter.CycleTotal(new() { Limit = "42.75", ResetsAt = billingEnd.ToUnixTimeSeconds() },
    beforeReset, culture) == "42.75", "Fractional credit cap lost");
foreach (var (unit, cap) in new[] { ("usd", "100"), ("credit", "unlimited"), ("credit", "-3"), ("credit", "bad") })
    Check(CreditBalanceFormatter.CycleTotal(new() { Unit = unit, Limit = cap, ResetsAt = billingEnd.ToUnixTimeSeconds() },
        beforeReset) is null, "Invalid or non-credit period total displayed");
Check(CreditBalanceFormatter.CycleUsed(cycleLimit, billingEnd, culture) is null, "Expired billing cycle shown");
Check(CreditBalanceFormatter.CycleUsed(new() { Used = "0", ResetsAt = billingEnd.ToUnixTimeSeconds() },
    beforeReset, culture) == "0.00", "Legacy zero spend disappeared");
Check(CreditBalanceFormatter.CycleUsed(new() { Used = "5" }, beforeReset) is null, "Missing reset treated as current");
foreach (var (unit, amount) in new[] { ("usd", "100"), ("unknown", "1"), ("credit", "-1"), ("credit", "bad") })
    Check(CreditBalanceFormatter.CycleUsed(new() { Unit = unit, Used = amount, ResetsAt = billingEnd.ToUnixTimeSeconds() },
        beforeReset) is null, "Invalid amount or non-credit allowance shown as credits");

var nextReset = DateTimeOffset.UtcNow.AddDays(2);
UsageSnapshot CreditReading(string? used, long end, string? cap = null) => new(new RateLimitSnapshot
{
    IndividualLimit = new() { Unit = "credit", Used = used, Limit = cap, ResetsAt = end },
    Credits = new() { HasCredits = true, Balance = "2345.4321" }
}, [], null, null, true);
var reading = CreditReading("1234.567", nextReset.ToUnixTimeSeconds(), "9000");
var creditModel = new UsageViewModel(() => Task.FromResult(reading));
await creditModel.RefreshAsync();
Check(creditModel.CycleCreditsUsed == 1234.57m.ToString("N2") && creditModel.CreditBalance == 2345.43m.ToString("N2"),
    "Dashboard must display usage and remaining balance independently");
Check(creditModel.TotalPeriodCredits == 9000m.ToString("N0"), "Missing period cap in allowance card");
creditModel.ExpireCycleCredits(nextReset);
Check(creditModel.CycleCreditVisibility == System.Windows.Visibility.Collapsed, "Old usage survived a delayed refresh");
Check(creditModel.TotalPeriodCreditVisibility == System.Windows.Visibility.Collapsed, "Expired period total remained visible");
reading = CreditReading(null, nextReset.AddMonths(1).ToUnixTimeSeconds(), "11000");
await creditModel.RefreshAsync();
Check(creditModel.TotalPeriodCredits == 11000m.ToString("N0") && creditModel.CycleCreditsUsed == "",
    "New limit without usage must still display");
reading = CreditReading("0", nextReset.AddMonths(1).ToUnixTimeSeconds());
await creditModel.RefreshAsync();
Check(creditModel.CycleCreditsUsed == 0m.ToString("N2"), "New cycle did not start with reported zero");
reading = CreditReading(null, nextReset.AddMonths(1).ToUnixTimeSeconds());
await creditModel.RefreshAsync();
Check(creditModel.TotalPeriodCredits == "" && creditModel.CycleCreditsUsed == "" && creditModel.CreditBalance == 2346m.ToString("N0"),
    "Balance-only account inherited the previous cycle usage");
Console.WriteLine("PASS: billing cycle credits, reset, currency and missing usage");

Check(!CreditUseIndicator.MayUseCredits(true, true, false, "12"), "Warning appeared while included usage was allowed");
Check(!CreditUseIndicator.MayUseCredits(null, true, false, "12"), "Warning inferred from missing permission data");
Check(CreditUseIndicator.MayUseCredits(false, true, false, "12.5"), "Missing warning when credits may be used");
Check(!CreditUseIndicator.MayUseCredits(false, true, false, "0"), "Warning appeared with no credit balance");
Check(!CreditUseIndicator.MayUseCredits(false, true, false, "-1"), "Warning appeared with negative balance");
Check(!CreditUseIndicator.MayUseCredits(false, true, false, "invalid"), "Warning appeared with invalid balance");
Check(!CreditUseIndicator.MayUseCredits(false, false, false, "12"), "Warning appeared without credits");
Check(!CreditUseIndicator.MayUseCredits(false, true, true, "12"), "Warning appeared for unlimited credits");
Console.WriteLine("PASS: 8 credit warning checks");

var dashboardChecks = checks;
foreach (var (tokens, label) in new (long?, string)[]
{
    (0, "0"), (null, "—"), (950, "950"), (1_500, "1.5K"), (2_000_000, "2M"),
    (978_400_000, "978M"), (77_550_000, "77.6M"), (1_290_000_000, "1.29B"),
    (2_750_000_000, "2.75B"), (11_400_000_000, "11.4B"),
    (999_500, "1M"), (999_499_999, "999M"), (999_500_000, "1B"),
})
    Check(DashboardUsage.TokenCount(tokens) == label, $"Expected {tokens} tokens to display as {label}");
var utcNow = new DateTimeOffset(2026, 12, 6, 18, 0, 0, TimeSpan.Zero);
Check(DashboardUsage.Remaining(int.MinValue) == 100 && DashboardUsage.Remaining(80) == 20,
    "Weekly usage did not clamp and convert to remaining");
Check(DashboardUsage.DayLabel(utcNow) == "sun" && DashboardUsage.DayLabel(utcNow.AddDays(-3)) == "thur",
    "Reset day labels did not match macOS");
Check(DashboardUsage.Clock(utcNow, uses24Hours: false) == "6:00 pm" &&
    DashboardUsage.Clock(utcNow, uses24Hours: true) == "18:00", "Clock format did not honor the selected preference");
var weeklyReset = utcNow.AddDays(4);
Check(DashboardUsage.ProjectedExhaustion(49, weeklyReset, utcNow, TimeSpan.FromDays(7)) is { } projection &&
    projection > utcNow && projection < weeklyReset, "Missing projected exhaustion for fast usage");
Check(DashboardUsage.ProjectedExhaustion(80, weeklyReset, utcNow, TimeSpan.FromDays(7)) is null &&
    DashboardUsage.ProjectedExhaustion(0, weeklyReset, utcNow, TimeSpan.FromDays(7)) is null,
    "Projection appeared for slow or exhausted usage");
Check(DashboardUsage.SegmentCounts([new(.99, 1), new(.01, .65)], 42, distribution: true).SequenceEqual([41, 1]) &&
    DashboardUsage.SegmentCounts([new(.98, 1), new(.01, .65), new(.01, .48)], 2, distribution: true).SequenceEqual([1, 1, 0]),
    "Model distribution lost a small share or exceeded the available segments");
Check(DashboardUsage.SegmentCounts([new(.49, 1)], 40, distribution: false).SequenceEqual([20]),
    "Weekly progress did not retain an unfilled track");
var log = new LocalCodexActivity.SessionLog();
var logDay = DateOnly.FromDateTime(utcNow.UtcDateTime);
foreach (var line in """
    {"timestamp":"2026-12-06T17:00:00Z","type":"turn_context","payload":{"model":"gpt-6.2-sol"}}
    {"timestamp":"2026-12-06T17:01:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":100},"last_token_usage":{"total_tokens":100,"input_tokens":75,"cached_input_tokens":15,"output_tokens":25}}}}
    {"timestamp":"2026-12-06T17:02:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":100},"last_token_usage":{"total_tokens":100}}}}
    {"timestamp":"2026-12-06T17:03:00Z","type":"turn_context","payload":{"model":"gpt-6.1-sol"}}
    {"timestamp":"2026-12-06T17:04:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":101},"last_token_usage":{"total_tokens":1,"input_tokens":1,"cached_input_tokens":0,"output_tokens":0}}}}
    {"timestamp":"2026-12-06T17:05:00Z","type":"turn_context","payload":{"model":"gpt-6-sol"}}
    {"timestamp":"2026-12-06T17:06:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":221},"last_token_usage":{"total_tokens":120,"input_tokens":100,"cached_input_tokens":50,"output_tokens":20}}}}
    {"timestamp":"2026-12-06T17:07:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":310221},"last_token_usage":{"total_tokens":310000,"input_tokens":300000,"cached_input_tokens":200000,"output_tokens":10000}}}}
    {"timestamp":"2026-12-07T17:04:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":310320},"last_token_usage":{"total_tokens":99}}}}
    """.Split('\n'))
    log.Ingest(System.Text.Encoding.UTF8.GetBytes(line), logDay, utcNow, TimeZoneInfo.Utc);
var activity = log.Days[logDay];
Check(activity.Requests == 4 && activity.NewestModel == "gpt-6-sol" &&
    activity.Models.Select(model => model.Tokens).SequenceEqual([310120L, 100L, 1L]),
    "Local activity did not group models or drop duplicate and future events");
Check(activity.EstimatedCost is { } cost && Math.Abs(cost - .6306835) < .0000001,
    "The mixed-model estimate did not use GPT-6 Sol's short and long context cache rates");
foreach (var line in """
    {"timestamp":"2026-12-06T17:08:00Z","type":"turn_context","payload":{"model":"gpt-6.3-astra"}}
    {"timestamp":"2026-12-06T17:09:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":310341},"last_token_usage":{"total_tokens":120,"input_tokens":100,"cached_input_tokens":50,"output_tokens":20}}}}
    {"timestamp":"2026-12-06T17:10:00Z","type":"event_msg","payload":{"type":"token_count","info":{"total_token_usage":{"total_tokens":620341},"last_token_usage":{"total_tokens":310000,"input_tokens":300000,"cached_input_tokens":200000,"output_tokens":10000}}}}
    """.Split('\n'))
    log.Ingest(System.Text.Encoding.UTF8.GetBytes(line), logDay, utcNow, TimeZoneInfo.Utc);
Check(log.Days[logDay] is { Requests: 6, EstimatedCost: { } astraCost } &&
    Math.Abs(astraCost - (.6306835 + .00122 + 2.36)) < .0000001,
    "The mixed-model estimate did not use GPT-6.3 Astra's short and long context rates");

var historyNow = new DateTimeOffset(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);
var eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
var localHistoryHome = Path.Combine(Path.GetTempPath(), "ChatGPTUsage-local-test-" + Guid.NewGuid().ToString("N"));
try
{
    var activeDirectory = Directory.CreateDirectory(Path.Combine(localHistoryHome, "sessions", "2026", "11", "20"));
    var archive = Directory.CreateDirectory(Path.Combine(localHistoryHome, "archived_sessions"));
    var rolloutName = $"rollout-2026-11-20T12-00-00-{Guid.NewGuid():D}.jsonl";
    var active = Path.Combine(activeDirectory.FullName, rolloutName);
    var duplicate = Path.Combine(archive.FullName, rolloutName);
    var archived = Path.Combine(archive.FullName, $"rollout-2026-11-19T12-00-00-{Guid.NewGuid():D}.jsonl");
    const string context = """{"timestamp":"2026-12-09T23:59:00Z","type":"turn_context","payload":{"model":"gpt-6.2-sol"}}""";
    static string Tokens(string timestamp, long total, long last) => System.Text.Json.JsonSerializer.Serialize(new
    {
        timestamp,
        type = "event_msg",
        payload = new
        {
            type = "token_count",
            info = new { total_token_usage = new { total_tokens = total }, last_token_usage = new { total_tokens = last } },
        },
    });
    // Thursday in UTC is still Wednesday in New York at this event's timestamp.
    var wed = Tokens("2026-12-10T01:00:00Z", 100, 100);
    var thu = Tokens("2026-12-10T12:00:00Z", 170, 70);
    var fri = Tokens("2026-12-11T12:00:00Z", 210, 40);
    var contents = string.Join('\n', context, wed, thu, fri);
    File.WriteAllText(active, contents);
    File.WriteAllText(duplicate, contents);
    File.WriteAllText(archived, Tokens("2026-12-10T16:00:00Z", 20, 20) + "\n");
    foreach (var file in new[] { active, duplicate, archived }) File.SetLastWriteTimeUtc(file, historyNow.UtcDateTime);

    var index = new LocalCodexLogIndex();
    var initial = index.Read(localHistoryHome, historyNow, eastern);
    Check(initial is { IsPartial: false } && initial.Days.Select(day => day.Tokens).SequenceEqual(new long?[] { 0, 0, 0, 0, 100, 90, 0 }),
        "Local history missed older sessions, double-counted a duplicate, put an event on the wrong date, or read an incomplete line");
    File.AppendAllText(active, "\n" + fri + "\n");
    var updated = index.Read(localHistoryHome, historyNow, eastern);
    Check(updated?.Today is { Requests: 1, Tokens: 40 } today && today.Models.SequenceEqual([new("gpt-6.2-sol", 40)]) &&
        updated.Days.Select(day => day.Tokens).SequenceEqual(new long?[] { 0, 0, 0, 0, 100, 90, 40 }),
        "Incremental history did not resume the last record, retain its model, or exclude the repeated total");
    var cachePath = Path.Combine(localHistoryHome, "cache");
    var usageCache = new UsageCache(cachePath);
    usageCache.Write(updated!, "activity", "test-source", DateTimeOffset.UtcNow);
    var restored = new UsageCache(cachePath).Read<LocalCodexHistory>("activity", "test-source")?.Value;
    Check(restored is not null && restored.CanRestore() && restored.Today?.Tokens == 40 && restored.Days.SequenceEqual(updated!.Days) &&
        restored.Today.Models.SequenceEqual(updated.Today!.Models), "Cached dashboard did not survive reopening");
    var malformed = restored! with { Today = restored.Today! with { Models = [null!] } };
    usageCache.Write(malformed, "activity", "test-source", DateTimeOffset.UtcNow);
    Check(usageCache.Read<LocalCodexHistory>("activity", "test-source") is { } invalid && !invalid.Value.CanRestore(),
        "Dashboard restored a null model entry");
    Check(DashboardUsage.LocalResetTime(long.MaxValue) is null &&
        DashboardUsage.LocalResetTime(0)?.ToUnixTimeSeconds() == 0,
        "Invalid cached reset time was accepted or a valid timestamp was dropped");
    Check(usageCache.Read<LocalCodexHistory>("activity", "other-source") is null,
        "Cached dashboard crossed data sources");
    File.WriteAllText(Path.Combine(cachePath, "activity-v1.json"), "{");
    Check(usageCache.Read<LocalCodexHistory>("activity", "test-source") is null,
        "Malformed dashboard cache was accepted");
}
finally { Directory.Delete(localHistoryHome, recursive: true); }
Console.WriteLine($"PASS: {checks - dashboardChecks} dashboard checks");

// Optional network integration check against the repository's actual public assets.
if (args.Contains("--download-latest"))
{
    var update = await UpdateCheckService.FetchAvailableUpdateAsync(new Version(0, 0, 0));
    var package = update?.Package ?? throw new Exception("Latest release has no verified update package");
    var temporary = Path.Combine(Path.GetTempPath(), "ChatGPTUsage-update-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(temporary);
    try
    {
        await UpdateInstaller.DownloadAsync(package.Installer, temporary);
        var file = await UpdateInstaller.DownloadAsync(package.Checksum, temporary);
        UpdateInstaller.VerifyChecksumFile(await File.ReadAllTextAsync(file), package.Installer);
        Console.WriteLine($"PASS: public Windows v{update!.Version} download, redirects, size and SHA256");
    }
    finally { Directory.Delete(temporary, recursive: true); }
}
var businessLimit = System.Text.Json.JsonSerializer.Deserialize<IndividualUsageLimit>(
    """{"remainingPercent":31,"resetsAt":1797724800}""",
    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
Check(businessLimit?.Percentage == 31 && businessLimit.ResetsAt == 1797724800, "Business allowance payload was not preserved");
Check(new IndividualUsageLimit().Percentage is null, "Missing Business percentage must remain unknown");
Check(new IndividualUsageLimit { RemainingPercent = 0 }.Percentage == 0, "Exhausted Business allowance must show zero");
Check(new IndividualUsageLimit { RemainingPercent = 150 }.Percentage == 100, "Business percentage must be bounded");
var accountDays = AccountTokenDay.Read([
    new() { StartDate = "2026-12-16", Tokens = 100 },
    new() { StartDate = "2026-12-17", Tokens = 0 },
    new() { StartDate = "invalid", Tokens = 50 },
    new() { StartDate = "2026-12-15", Tokens = -1 }]);
Check(accountDays.Count == 2 && accountDays[new DateOnly(2026,12,17)] == 0, "Account daily buckets did not preserve valid zero or reject invalid data");
Check(!accountDays.ContainsKey(new DateOnly(2026,12,15)), "Missing or invalid account day became zero");
Check(AccountTokenDay.Read(null).Count == 0, "Unavailable account data must remain unavailable");
Console.WriteLine("PASS: Business allowance and account daily token checks");
var claudeLimits = ClaudeUsageService.Parse("""{"five_hour":{"utilization":25.5,"resets_at":"2026-12-18T01:00:00Z"},"seven_day":{"utilization":100,"resets_at":null},"seven_day_sonnet":null}""");
Check(claudeLimits.Count == 2 && claudeLimits[0].Remaining == 74.5 && claudeLimits[1].Remaining == 0, "Claude used percent was not converted to remaining");
Check(claudeLimits[0].Reset?.UtcDateTime.Hour == 1 && claudeLimits[1].Reset is null, "Claude reset parsing failed");
Check(ClaudeUsageService.Parse("{}").Count == 0, "Missing Claude limits must remain unavailable");
Console.WriteLine("PASS: Claude usage parsing checks");
var sessionFile = Path.GetTempFileName();
try
{
    const string expiredSession = """{"claudeAiOauth":{"accessToken":"old","expiresAt":1}}""";
    File.WriteAllText(sessionFile, expiredSession);
    var renewals = 0;
    Task RenewTestSession()
    {
        renewals++;
        return File.WriteAllTextAsync(sessionFile, """{"claudeAiOauth":{"accessToken":"new","expiresAt":4102444800000}}""");
    }
    Check(await ClaudeUsageService.ReadAccessTokenAsync(sessionFile, RenewTestSession) == "new", "Expired session was reused");
    Check(await ClaudeUsageService.ReadAccessTokenAsync(sessionFile, RenewTestSession) == "new" && renewals == 1,
        "Valid session triggered unnecessary renewal");
    File.WriteAllText(sessionFile, expiredSession);
    try
    {
        await ClaudeUsageService.ReadAccessTokenAsync(sessionFile, () => { renewals++; return Task.CompletedTask; });
        throw new Exception("Expired token returned after unsuccessful renewal");
    }
    catch (ClaudeSignInRequiredException)
    {
        Check(renewals == 2, "Repeated failed renewal in a single refresh");
    }
}
finally { File.Delete(sessionFile); }
Console.WriteLine("PASS: Claude idle expiry, session renewal and sign-in fallback");
var allowanceHistory = new ClaudeAllowanceHistory();
var observation = new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026,12,17)));
var cycleReset = observation.AddDays(5);
var dayKey = observation.ToLocalTime().ToString("yyyy-MM-dd");
allowanceHistory.Record(observation, 20, cycleReset);
Check(allowanceHistory.Days[dayKey].Consumed == 0 && allowanceHistory.Days[dayKey].Intervals == 0, "First observation counted existing usage");
allowanceHistory.Record(observation.AddMinutes(5), 22.5, cycleReset);
Check(allowanceHistory.Days[dayKey].Consumed == 2.5, "Allowance delta incorrect");
allowanceHistory.Record(observation.AddMinutes(10), 1, cycleReset.AddDays(7));
Check(allowanceHistory.Days[dayKey].Consumed == 2.5 && allowanceHistory.Days[dayKey].Partial, "Reset counted as consumption");
allowanceHistory.Record(observation.AddMinutes(40), 2, cycleReset.AddDays(7));
Check(allowanceHistory.Days[dayKey].Consumed == 3.5, "Same-day gap lost observed delta");
allowanceHistory.Record(observation.AddDays(1), 7, cycleReset.AddDays(7));
Check(allowanceHistory.Days[observation.AddDays(1).ToLocalTime().ToString("yyyy-MM-dd")].Consumed == 0, "Cross-midnight gap assigned to wrong day");
var historyRoundTrip = System.Text.Json.JsonSerializer.Deserialize<ClaudeAllowanceHistory>(System.Text.Json.JsonSerializer.Serialize(allowanceHistory))!;
Check(historyRoundTrip.LastUsed == 7 && historyRoundTrip.Days[dayKey].Consumed == 3.5, "History did not survive serialization");
Console.WriteLine("PASS: Claude allowance baseline, deltas, resets, gaps, and persistence");
var streakDay = observation.LocalDateTime.Date;
Check(historyRoundTrip.EstimatedStreak(streakDay.AddDays(1)) == "1 day · through yesterday", "Midnight baseline extended the streak");
historyRoundTrip.Record(observation.AddDays(1).AddMinutes(5), 8, cycleReset.AddDays(7));
Check(historyRoundTrip.EstimatedStreak(streakDay.AddDays(1)) == "2 days · including today", "Observed allowance on consecutive days did not extend the streak");
Check(historyRoundTrip.EstimatedStreak(streakDay.AddDays(3)).Contains("coverage unknown"), "Missing observations implied confirmed inactivity");
historyRoundTrip.Record(observation.AddDays(3), 0, cycleReset.AddDays(14));
Check(historyRoundTrip.EstimatedStreak(streakDay.AddDays(3)).Contains("coverage unknown"), "Allowance reset counted as activity");
historyRoundTrip.Record(observation.AddDays(3).AddMinutes(5), 1, cycleReset.AddDays(14));
Check(historyRoundTrip.EstimatedStreak(streakDay.AddDays(3)) == "1 day · including today", "Streak bridged an unobserved day");
Console.WriteLine("PASS: Claude estimated activity streak from persisted allowance history");
var bottomTaskbar = WidgetPlacement.OnTaskbar(0,0,1920,1080,0,0,1920,1032,250,36);
Check(bottomTaskbar.Y == 1038 && bottomTaskbar.Y + 36 <= 1080, "Widget was not centered inside bottom taskbar");
var upperTaskbar = WidgetPlacement.OnTaskbar(-1920,0,0,1080,-1920,48,0,1080,250,36);
Check(upperTaskbar.Y == 6 && upperTaskbar.X >= -1920 && upperTaskbar.X + 250 <= 0, "Top taskbar or secondary monitor placement incorrect");
var hiddenTaskbar = WidgetPlacement.OnTaskbar(0,0,1280,720,0,0,1280,720,250,36);
Check(hiddenTaskbar.Y + 36 <= 720, "Auto-hide fallback left screen");
Console.WriteLine("PASS: taskbar overlay placement");

var profileHome = Directory.CreateTempSubdirectory("usage-profile-test").FullName;
try
{
    var customDirectory = Directory.CreateDirectory(Path.Combine(profileHome, "second")).FullName;
    Check(ClaudeUsageService.FindLauncher(profileHome, profileHome, profileHome, customDirectory) is null, "Missing launcher");
    var shim = Path.Combine(customDirectory, "claude.cmd");
    File.WriteAllText(shim, "@echo off\r\nif \"%*\"==\"auth login\" exit /b 0\r\nexit /b 1\r\n");
    Check(ClaudeUsageService.FindLauncher(profileHome, profileHome, profileHome, customDirectory) == shim, "PATH launcher");
    await CliCommand.RunAsync(shim, "auth login", captureOutput: false, limit: TimeSpan.FromSeconds(10));
    var nativeBin = Directory.CreateDirectory(Path.Combine(profileHome, ".local", "bin")).FullName;
    var native = Path.Combine(nativeBin, "claude.exe");
    File.WriteAllText(native, "");
    Check(ClaudeUsageService.FindLauncher(profileHome, profileHome, profileHome, customDirectory) == native, "Native launcher priority");
    var primary = ClaudeUsageService.ProfilePaths(profileHome, null);
    var custom = ClaudeUsageService.ProfilePaths(profileHome, customDirectory);
    File.WriteAllText(primary.Identity, """{"oauthAccount":{"accountUuid":"first","organizationUuid":"org"}}""");
    Check(custom.Credentials == Path.Combine(customDirectory, ".credentials.json"), "Custom credentials path");
    Check(ClaudeAllowanceHistory.StoragePath(custom.Identity) is null, "Missing custom identity used another account");
    File.WriteAllText(custom.Identity, """{"oauthAccount":{"accountUuid":"second","organizationUuid":"org"}}""");
    Check(ClaudeAllowanceHistory.StoragePath(custom.Identity) is { } second &&
        second != ClaudeAllowanceHistory.StoragePath(primary.Identity), "Profiles shared history");
    File.WriteAllText(custom.Identity, """{"oauthAccount":{"accountUuid":"second","organizationUuid":"org","emailAddress":"b@example.com","organizationName":"Team B"}}""");
    var profile = ClaudeAllowanceHistory.ReadProfile(custom.Identity);
    Check(profile.Label == "b@example.com\nTeam B" && profile.HistoryPath == ClaudeAllowanceHistory.StoragePath(custom.Identity),
        "Claude label must use the active profile");
    File.WriteAllText(custom.Identity, "{}");
    Check(ClaudeAllowanceHistory.StoragePath(custom.Identity) is null, "Incomplete identity accepted");
}
finally { Directory.Delete(profileHome, true); }

var modelWeekly = new ClaudeLimit("Sonnet weekly", 5, null);
var sessionLimit = new ClaudeLimit("Session (5h)", 90, null);
var weeklyLimit = new ClaudeLimit("Weekly", 75, null);
Check(ClaudeUsageService.Compact([modelWeekly, weeklyLimit]) == "— / 25%", "Missing session slot");
Check(ClaudeUsageService.Compact([modelWeekly, sessionLimit]) == "10% / —", "Missing weekly slot");
Check(ClaudeUsageService.Compact([weeklyLimit, sessionLimit]) == "10% / 25%", "Reordered slots");
Check(ClaudeUsageService.Compact([modelWeekly]) == "— / —", "Model-specific limit filled general slot");

var sessionEnd = DateTimeOffset.UtcNow.AddHours(3);
var clockLimit = sessionLimit with { Remaining = 100 };
var clockReads = 0;
var clockModel = new UsageViewModel(null)
{
    FetchClaude = () =>
    {
        clockReads++;
        return Task.FromResult(new ClaudeUsageResult(
            [clockLimit, weeklyLimit with { Remaining = 100, Reset = sessionEnd }], null, "test@example.com"));
    }
};
await clockModel.RefreshClaudeNowAsync();
Check(clockModel.ClaudeUsedLimits[0].Reset == "No active session", "Idle Claude session needs a clear label");
clockLimit = sessionLimit;
await clockModel.RefreshClaudeNowAsync();
Check(clockModel.ClaudeUsedLimits[0].Reset == "Reset time unavailable", "Nonzero usage without a clock is not idle");
clockLimit = sessionLimit with { Remaining = 100, Reset = sessionEnd };
await clockModel.RefreshClaudeNowAsync();
var clockRow = clockModel.ClaudeUsedLimits[0];
var resetChanges = 0;
clockRow.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(UsedLimitDisplay.Reset)) resetChanges++; };
clockModel.UpdateClaudeCountdown(sessionEnd.AddHours(-1));
Check(clockRow.Reset == $"Resets {sessionEnd.ToLocalTime():ddd, MMM d · h:mm tt} · 1h 00m 00s left",
    "A reported deadline takes precedence over zero usage");
clockModel.UpdateClaudeCountdown(sessionEnd.AddMinutes(-60).AddSeconds(1));
Check(clockRow.Reset.EndsWith("0h 59m 59s left") && resetChanges == 2, "Countdown updates the bound row each second");
clockModel.UpdateClaudeCountdown(sessionEnd.AddMilliseconds(-1));
Check(clockRow.Reset.EndsWith("0h 00m 01s left"), "Countdown expired early");
clockModel.UpdateClaudeCountdown(sessionEnd);
Check(clockRow.Reset == "No active session" && clockReads == 3, "Countdown expiration must not poll Claude");
Check(clockModel.ClaudeUsedLimits[1].Reset == $"Resets {sessionEnd.ToLocalTime():ddd, MMM d · h:mm tt}",
    "Weekly limit must retain its reset date");
clockLimit = sessionLimit with { Reset = sessionEnd };
await clockModel.RefreshClaudeNowAsync();
clockModel.UpdateClaudeCountdown(sessionEnd.AddHours(8));
Check(clockModel.ClaudeUsedLimits[0].Reset == "Session ended · awaiting refresh", "Resume showed an expired clock");

var authorization = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var attempts = 0;
var reads = 0;
var connected = false;
var claudeModel = new UsageViewModel(null)
{
    FetchClaude = () =>
    {
        reads++;
        if (!connected) throw new ClaudeSignInRequiredException("Sign in required");
        return Task.FromResult(new ClaudeUsageResult([sessionLimit, weeklyLimit], null, "team@example.com"));
    },
    SignInToClaude = () => (++attempts) switch
    {
        1 => throw new FileNotFoundException(),
        2 => throw new TimeoutException(),
        3 => throw new IOException("private CLI output"),
        _ => authorization.Task
    }
};
await claudeModel.RefreshClaudeNowAsync();
Check(claudeModel.CanSignInToClaude && claudeModel.ClaudeSignInVisibility == System.Windows.Visibility.Visible,
    "Missing Claude sign-in action");
await claudeModel.SignInToClaudeAsync();
Check(claudeModel.ClaudeStatus.Contains("installer"), "Missing Claude Code setup guidance");
await claudeModel.SignInToClaudeAsync();
Check(claudeModel.ClaudeStatus.Contains("timed out") && claudeModel.CanSignInToClaude, "Cannot retry sign-in");
await claudeModel.SignInToClaudeAsync();
Check(!claudeModel.ClaudeStatus.Contains("private CLI output"), "Exposed CLI output");
var pendingLogin = claudeModel.SignInToClaudeAsync();
Check(!claudeModel.CanSignInToClaude && !claudeModel.CanRefreshClaude && claudeModel.ClaudeStatus.Contains("browser"),
    "Sign-in state missing");
await claudeModel.SignInToClaudeAsync();
await claudeModel.RefreshClaudeNowAsync();
Check(attempts == 4 && reads == 1, "Overlapping Claude requests during browser sign-in");
connected = true;
authorization.SetResult();
await pendingLogin;
Check(reads == 2 && claudeModel.ClaudeCompact == "10% / 25%" && !claudeModel.CanSignInToClaude &&
    claudeModel.ClaudeSignInVisibility == System.Windows.Visibility.Collapsed, "No automatic refresh after sign-in");
connected = false;
await claudeModel.RefreshClaudeNowAsync();
Check(claudeModel.CanSignInToClaude && claudeModel.ClaudeUsedLimits.Count == 0, "Stale limits after sign-out");
Console.WriteLine("PASS: Claude login, recovery, duplicate prevention, automatic refresh and launcher detection");

using (var account = System.Text.Json.JsonDocument.Parse("""{"account":{"email":"a@example.com","workspaceName":"Team A"}}"""))
    Check(CodexUsageService.ReadAccount(account.RootElement) == "a@example.com\nTeam A", "Codex workspace or email missing");
using (var account = System.Text.Json.JsonDocument.Parse("""{"account":null,"requiresOpenaiAuth":true}"""))
{
    try
    {
        CodexUsageService.ReadAccount(account.RootElement);
        throw new Exception("Signed-out Codex account accepted");
    }
    catch (CodexSignInRequiredException) { }
}

var claudeUser = "a@example.com";
var denyLogout = true;
var codexLogout = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var codexLogoutCount = 0;
var snapshot = new UsageSnapshot(new RateLimitSnapshot { IndividualLimit = new() { RemainingPercent = 30 } },
    [], null, new AccountUsageResponse(), true);
var accounts = new UsageViewModel(() => Task.FromResult(snapshot))
{
    FetchClaude = () => Task.FromResult(new ClaudeUsageResult([weeklyLimit], null, claudeUser)),
    SignOutOfClaude = () => denyLogout ? throw new IOException() : Task.CompletedTask,
    SignInToClaude = () => { claudeUser = "b@example.com"; return Task.CompletedTask; },
    SignOutOfCodex = () => { codexLogoutCount++; return codexLogout.Task; },
    SignInToCodex = () => throw new OperationCanceledException()
};
await accounts.RefreshClaudeNowAsync();
await accounts.RefreshAsync();
await accounts.SignOutOfClaudeAsync(switchAccount: true);
Check(accounts.ClaudeAccount == "a@example.com" && accounts.ClaudeUsedLimits.Count == 1, "Failed logout switched accounts");
denyLogout = false;
await accounts.SignOutOfClaudeAsync(switchAccount: true);
Check(accounts.ClaudeAccount == "b@example.com" && accounts.ClaudeUsedLimits.Count == 1, "Claude switch missed refresh");
var switching = accounts.SignOutOfCodexAsync(switchAccount: true);
await accounts.SignOutOfCodexAsync(switchAccount: false);
Check(codexLogoutCount == 1 && !accounts.CanChangeChatGptAccount, "Concurrent Codex logout");
codexLogout.SetResult();
await switching;
Check(accounts.CanSignInToCodex && accounts.ChatGptUsedLimits.Count == 0 && accounts.SevenDayTotal == "—" &&
    accounts.LifetimeVisibility == System.Windows.Visibility.Collapsed, "Canceled switch retained old ChatGPT data");
Check(accounts.ClaudeAccount == "b@example.com", "Codex logout changed Claude");
await accounts.SignOutOfClaudeAsync(switchAccount: false);
Check(accounts.CanSignInToClaude && accounts.ClaudeUsedLimits.Count == 0 && accounts.ClaudeAllowanceDays.Count == 0 &&
    accounts.ClaudeCompact == "—" && accounts.ClaudeAccountVisibility == System.Windows.Visibility.Collapsed, "Claude data survived logout");
Console.WriteLine("PASS: account identity, switching, cancellation, failed logout, isolation and duplicate actions");

var schedule = new RefreshSchedule();
var interval = TimeSpan.FromMinutes(5);
schedule.Started(utcNow, interval);
schedule.RetryAfterFailure(utcNow);
Check(!schedule.IsDue(utcNow.AddSeconds(9)) && schedule.IsDue(utcNow.AddSeconds(10)), "First network retry");
schedule.Started(utcNow.AddSeconds(10), interval);
schedule.RetryAfterFailure(utcNow.AddSeconds(10));
Check(!schedule.IsDue(utcNow.AddSeconds(39)) && schedule.IsDue(utcNow.AddSeconds(40)), "Second network retry");
schedule.Started(utcNow.AddSeconds(40), interval);
schedule.RetryAfterFailure(utcNow.AddSeconds(40));
Check(!schedule.IsDue(utcNow.AddMinutes(5)), "Repeated failures bypassed normal polling interval");
schedule.RequestRefresh();
schedule.RetryAfterFailure(utcNow.AddMinutes(1));
Check(schedule.IsDue(utcNow.AddMinutes(1)), "In-flight failure swallowed wake request");

var offline = false;
var chatReads = 0;
var claudeReads = 0;
var wake = new UsageViewModel(() =>
{
    chatReads++;
    if (offline) throw new TimeoutException();
    return Task.FromResult(snapshot);
})
{
    FetchClaude = () =>
    {
        claudeReads++;
        if (offline) throw new System.Net.Http.HttpRequestException();
        var current = claudeReads == 1 ? sessionLimit : sessionLimit with { Remaining = 80 };
        return Task.FromResult(new ClaudeUsageResult([current, weeklyLimit], null, "test@example.com"));
    }
};
await wake.RefreshDueAsync();
Check(wake.ClaudeCompact == "10% / 25%" && wake.WidgetRemaining == "70%", "Initial overlay readings");
offline = true;
wake.RequestWakeRefresh();
await wake.RefreshDueAsync();
Check(wake.ClaudeCompact == "10% / 25% !" && wake.WidgetRemaining == "70% !" &&
    wake.ClaudeUsedLimits.Count == 2 && wake.ClaudeTrayText.Contains("stale"), "Offline wake lost last readings");
await wake.RefreshDueAsync();
Check(chatReads == 2 && claudeReads == 2, "Normal timer tick bypassed backoff");
offline = false;
wake.RequestWakeRefresh();
await wake.RefreshDueAsync();
Check(wake.ClaudeCompact == "20% / 25%" && wake.WidgetRemaining == "70%" &&
    !wake.TrayText.Contains("stale"), "Wake did not update both providers or clear stale flags");
Console.WriteLine("PASS: wake refresh, offline taskbar readings, bounded retries and recovery");

var upToDate = new UsageViewModel(null, () => Task.FromResult<AvailableUpdateInfo?>(null));
await upToDate.CheckForUpdatesManuallyAsync();
Check(upToDate.UpdateCheckStatus == $"LLM Usage {UpdateCheckService.CurrentVersionText} is up to date." &&
    upToDate.UpdateCheckStatusVisibility == System.Windows.Visibility.Visible, "Manual check did not show current version");
Console.WriteLine("PASS: profile isolation, named Claude limit slots and visible update confirmation");

Check(CodexUsageService.ExistingExecutable(Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".exe")) is null,
    "A missing saved executable prevented automatic rediscovery");
if (args.Contains("--verify-installed-codex"))
{
    Check(File.Exists(RegisteredCodex.Find()), "Could not resolve installed Codex via package registration");
    Console.WriteLine("PASS: resolved the current registered Codex executable");
}
