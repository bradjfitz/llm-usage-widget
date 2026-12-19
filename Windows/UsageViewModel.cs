using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace ChatGPTUsage.Windows;

public sealed partial class UsageViewModel : INotifyPropertyChanged
{
    private bool isRefreshing;
    private readonly RefreshSchedule chatGptSchedule = new();
    private readonly RefreshSchedule claudeSchedule = new();
    private bool lastRefreshFailed;
    private DateTimeOffset? lastSuccessfulRefresh;
    private UsageSnapshot? lastSnapshot;
    private readonly Func<Task<UsageSnapshot>>? fetchSnapshot;
    private readonly UsageCache? cache;
    private bool showingSavedQuota;
    private readonly Func<Task<AvailableUpdateInfo?>> fetchUpdate;
    private string weeklyRemaining = "—";
    private string resetTitle = "";
    private string resetExpiration = "";
    private string creditBalance = "";
    private string cycleCreditsUsed = "";
    private string totalPeriodCredits = "";
    private string errorMessage = "";
    private string refreshStatus = "";
    private string updateDescription = "";
    private string updateCheckStatus = "";
    private string? updateUrl;
    private Visibility additionalLimitsVisibility = Visibility.Collapsed;
    private Visibility updateAvailableVisibility = Visibility.Collapsed;
    private Visibility resetVisibility = Visibility.Collapsed;
    private Visibility creditVisibility = Visibility.Collapsed;
    private bool creditsMayBeUsed;
    private bool isCheckingForUpdates;
    private bool isUpToDate;
    private AvailableUpdateInfo? availableUpdate;
    private bool isInstallingUpdate;
    private string updateInstallStatus = "";
    private string updateInstallError = UpdateInstaller.TakePreviousError() ?? "";
    private CodexCliRelease? latestCodexRelease;
    private CodexCliRelease? availableCodexUpdate;
    private CodexCliRelease? attemptedCodexUpdate;
    private string? installedCodexVersion;
    private string? codexUpdatePath;
    private string codexUpdateStatus = "";
    private bool isCheckingCodexUpdate;
    private bool isInstallingCodexUpdate;
    private bool codexSupportsUpdate;
    private bool isCodexBundled;
    private bool codexNeedsSignIn;
    private bool isChangingCodexAccount;
    private string? chatGptAccount;
    internal Func<Task> SignOutOfCodex { get; init; } = () => CodexUsageService.SignOutAsync(CodexExecutable() ?? throw new System.IO.FileNotFoundException());
    internal Func<Task> SignInToCodex { get; init; } = () => CodexUsageService.SignInAsync(CodexExecutable() ?? throw new System.IO.FileNotFoundException());
    private string codexSignInMessage = "";
    private int codexSelectionGeneration;
    private DateTimeOffset? nextCodexReleaseRetry;

    public event PropertyChangedEventHandler? PropertyChanged;
    internal event Action<string>? CodexUpdateAvailable;

    public UsageViewModel() : this(null, cache: UsageCache.Local,
        showChatGPT: AppSettings.ShowChatGPT, showClaude: AppSettings.ShowClaude) { }

    internal UsageViewModel(Func<Task<UsageSnapshot>>? fetchSnapshot,
        Func<Task<AvailableUpdateInfo?>>? fetchUpdate = null, UsageCache? cache = null,
        bool showChatGPT = true, bool showClaude = true)
    {
        this.fetchSnapshot = fetchSnapshot;
        this.fetchUpdate = fetchUpdate ?? (() => UpdateCheckService.FetchAvailableUpdateAsync(UpdateCheckService.CurrentVersion));
        this.cache = cache;
        ShowChatGPT = showChatGPT || !showClaude;
        ShowClaude = showClaude || !showChatGPT;
        if (ShowChatGPT && cache is not null) RestoreDashboard(cache);
    }

    public ObservableCollection<LimitDisplay> AdditionalLimits { get; } = [];

    public string WeeklyRemaining { get => weeklyRemaining; private set => Set(ref weeklyRemaining, value); }
    public string ResetTitle { get => resetTitle; private set => Set(ref resetTitle, value); }
    public string ResetExpiration { get => resetExpiration; private set => Set(ref resetExpiration, value); }
    public string CreditBalance { get => creditBalance; private set => Set(ref creditBalance, value); }
    public string CycleCreditsUsed { get => cycleCreditsUsed; private set => Set(ref cycleCreditsUsed, value); }
    public Visibility CycleCreditVisibility => VisibleWhen(CycleCreditsUsed.Length > 0);
    public string TotalPeriodCredits { get => totalPeriodCredits; private set => Set(ref totalPeriodCredits, value); }
    public Visibility TotalPeriodCreditVisibility => VisibleWhen(TotalPeriodCredits.Length > 0);
    public string ErrorMessage
    {
        get => errorMessage;
        private set
        {
            Set(ref errorMessage, value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ErrorBannerMessage)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ErrorBannerVisibility)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderFreshnessVisibility)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderStaleVisibility)));
        }
    }
    public string RefreshStatus
    {
        get => refreshStatus;
        private set
        {
            Set(ref refreshStatus, value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ErrorBannerMessage)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderFreshnessVisibility)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderStaleVisibility)));
        }
    }
    public string ErrorBannerMessage => string.IsNullOrEmpty(ErrorMessage) ? ""
        : lastSuccessfulRefresh is null ? ErrorMessage : $"{RefreshStatus}. {ErrorMessage}";
    public Visibility ErrorBannerVisibility => string.IsNullOrEmpty(ErrorMessage) ? Visibility.Collapsed : Visibility.Visible;
    public Visibility HeaderFreshnessVisibility => ShowChatGPT && string.IsNullOrEmpty(ErrorMessage) && !string.IsNullOrEmpty(RefreshStatus)
        ? Visibility.Visible : Visibility.Collapsed;
    public Visibility HeaderStaleVisibility => HeaderFreshnessVisibility == Visibility.Visible && IsStale
        ? Visibility.Visible : Visibility.Collapsed;
    public string UpdateDescription { get => updateDescription; private set => Set(ref updateDescription, value); }
    public string UpdateCheckStatus
    {
        get => updateCheckStatus;
        private set
        {
            Set(ref updateCheckStatus, value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UpdateCheckStatusVisibility)));
        }
    }
    public Visibility UpdateCheckStatusVisibility => string.IsNullOrEmpty(UpdateCheckStatus) ? Visibility.Collapsed : Visibility.Visible;
    public bool IsCheckingForUpdates => isCheckingForUpdates;
    public bool IsUpToDate { get => isUpToDate; private set => Set(ref isUpToDate, value); }
    public bool CanCheckForUpdates => !isCheckingForUpdates && !isInstallingUpdate;
    public string UpdateCheckAccessibilityStatus => isCheckingForUpdates ? "Checking" : IsUpToDate ? "Up to date" : UpdateCheckStatus;
    public string UpdateReleaseTitle => string.IsNullOrEmpty(UpdateDescription) ? "View release" : $"View {UpdateDescription.ToLowerInvariant()}";
    public string? UpdateUrl { get => updateUrl; private set => Set(ref updateUrl, value); }
    public string UpdateInstallStatus { get => updateInstallStatus; private set => Set(ref updateInstallStatus, value); }
    public string UpdateInstallError => updateInstallError;
    public bool CanInstallUpdate => availableUpdate?.Package is not null && !isInstallingUpdate && !isInstallingCodexUpdate && !isChangingCodexAccount && !isChangingClaudeAccount;
    public Visibility InstallUpdateVisibility => availableUpdate?.Package is not null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility UpdateProgressVisibility => isInstallingUpdate ? Visibility.Visible : Visibility.Collapsed;
    public Visibility UpdateInstallErrorVisibility => string.IsNullOrEmpty(updateInstallError) ? Visibility.Collapsed : Visibility.Visible;
    public Visibility AdditionalLimitsVisibility { get => additionalLimitsVisibility; private set => Set(ref additionalLimitsVisibility, value); }
    public Visibility UpdateAvailableVisibility { get => updateAvailableVisibility; private set => Set(ref updateAvailableVisibility, value); }
    public Visibility ResetVisibility { get => resetVisibility; private set => Set(ref resetVisibility, value); }
    public Visibility CreditVisibility { get => creditVisibility; private set => Set(ref creditVisibility, value); }
    public Visibility CreditWarningVisibility => ShowChatGPT && creditsMayBeUsed && !IsStale ? Visibility.Visible : Visibility.Collapsed;
    public Visibility WidgetRemainingVisibility => !ShowChatGPT || CreditWarningVisibility == Visibility.Visible
        ? Visibility.Collapsed : Visibility.Visible;
    public bool IsStale => lastSuccessfulRefresh is not null &&
        (showingSavedQuota || lastRefreshFailed || DateTimeOffset.Now - lastSuccessfulRefresh >= TimeSpan.FromMinutes(2));
    public string WidgetRemaining => $"{(RemainingPercentage is int left ? $"{100-left}%" : "—")}{(IsStale ? " !" : "")}";
    private string ChatGptTrayText => $"ChatGPT: {(RemainingPercentage is int left ? $"{100-left}% used" : "unavailable")}{(IsStale ? " (stale)" : "")}";
    public string TrayText => "LLM Usage" + (ShowChatGPT ? "\n" + ChatGptTrayText : "") + (ShowClaude ? "\n" + ClaudeTrayText : "");
    public string WidgetToolTip => $"{TrayText}." +
        (CreditWarningVisibility == Visibility.Visible ? " Included usage unavailable; eligible requests may use credits." : "") +
        (ShowChatGPT ? $" Resets: {WeeklyResetTooltip}. {RefreshStatus}." : "") + " Click to open usage. Drag to move.";
    public string CodexVersions => $"Installed: {InstalledCodexVersion}   Latest: {LatestCodexVersion}";
    public Visibility StandaloneCodexOptionsVisibility => isCodexBundled ? Visibility.Collapsed : Visibility.Visible;
    public string CodexUpdateStatus => codexUpdateStatus;
    public Visibility CodexUpdateStatusVisibility => string.IsNullOrEmpty(CodexUpdateStatus) ? Visibility.Collapsed : Visibility.Visible;
    public string CodexUpdateTitle => availableCodexUpdate is { } update ? $"Codex CLI {update.Version} is available" : "";
    public string CodexUpdateUrl => availableCodexUpdate?.Url ?? CodexCliUpdateService.Instructions;
    public Visibility CodexUpdateVisibility => availableCodexUpdate is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility InstallCodexVisibility => codexSupportsUpdate && availableCodexUpdate is not null ? Visibility.Visible : Visibility.Collapsed;
    public bool CanCheckCodexUpdate => ShowChatGPT && !isCheckingCodexUpdate && !isInstallingCodexUpdate && !isInstallingUpdate && !isChangingCodexAccount;
    public bool CanInstallCodexUpdate => CanCheckCodexUpdate && availableCodexUpdate is not null && codexSupportsUpdate;
    public string CodexUpdateLinkLabel => codexSupportsUpdate ? "View release" : "Update instructions";
    public Visibility CodexSignInVisibility => codexNeedsSignIn && !isChangingCodexAccount ? Visibility.Visible : Visibility.Collapsed;
    public string ChatGptAccount => codexNeedsSignIn ? "Signed out" : chatGptAccount ?? "Account unavailable";
    public Visibility ChatGptAccountVisibility => VisibleWhen(!codexNeedsSignIn && chatGptAccount is not null);
    public bool CanChangeChatGptAccount => ShowChatGPT && !isRefreshing && !isChangingCodexAccount && !isInstallingCodexUpdate && !isInstallingUpdate;
    public bool CanSignInToCodex => codexNeedsSignIn && CanChangeChatGptAccount;
    public bool CanChooseCodex => !isChangingCodexAccount;
    public string CodexSignInMessage => codexSignInMessage;
    public Visibility CodexSignInMessageVisibility => string.IsNullOrEmpty(CodexSignInMessage) ? Visibility.Collapsed : Visibility.Visible;

    public void UpdateFreshnessStatus()
    {
        ExpireCycleCredits(DateTimeOffset.UtcNow);
        if (lastSuccessfulRefresh is { } updated)
        {
            RefreshStatus = $"{(showingSavedQuota ? "Saved · updated" : IsStale ? "Stale · updated" : "Updated")} {AgeText(updated)}";
        }
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsStale)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WidgetRemaining)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TrayText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WidgetToolTip)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CreditWarningVisibility)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WidgetRemainingVisibility)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderStaleVisibility)));
        NotifyDashboardFreshness();
    }

    private static string AgeText(DateTimeOffset updated)
    {
        var age = DateTimeOffset.Now - updated;
        return age.TotalMinutes < 1 ? "just now"
            : age.TotalHours < 1 ? $"{(int)age.TotalMinutes}m ago"
            : age.TotalDays < 1 ? $"{(int)age.TotalHours}h ago"
            : $"{(int)age.TotalDays}d ago";
    }

    public Task RefreshAsync() => RefreshAsync(showErrors: true);

    public Task RefreshInBackgroundAsync() => RefreshAsync(showErrors: false);

    internal void RequestWakeRefresh()
    {
        chatGptSchedule.RequestRefresh();
        claudeSchedule.RequestRefresh();
    }

    internal Task RefreshDueAsync()
    {
        var now = DateTimeOffset.UtcNow;
        ExpireCycleCredits(now);
        var chatGpt = Task.CompletedTask;
        if (ShowChatGPT && chatGptSchedule.IsDue(now))
        {
            UpdateFreshnessStatus();
            chatGpt = RefreshInBackgroundAsync();
        }
        var claude = ShowClaude && claudeSchedule.IsDue(now) ? RefreshClaudeNowAsync() : Task.CompletedTask;
        return Task.WhenAll(chatGpt, claude);
    }

    internal async Task CodexExecutableDidChangeAsync()
    {
        codexSelectionGeneration++;
        ClearQuota();
        ErrorMessage = "";
        codexNeedsSignIn = false;
        codexSignInMessage = "";
        NotifyCodexSignInState();
        await RefreshAsync();
        await CheckCodexUpdatesAsync();
    }

    public async Task SignInToCodexAsync()
    {
        if (!CanSignInToCodex) return;
        isChangingCodexAccount = true;
        codexSignInMessage = "Finish signing in in your browser.";
        NotifyCodexSignInState();
        try
        {
            await SignInToCodex();
            codexNeedsSignIn = false;
            codexSignInMessage = "";
        }
        catch
        {
            codexSignInMessage = "Couldn’t complete sign-in. Try again.";
        }
        finally
        {
            isChangingCodexAccount = false;
            NotifyCodexSignInState();
        }
        if (!codexNeedsSignIn) await RefreshAsync();
    }

    internal async Task SignOutOfCodexAsync(bool switchAccount)
    {
        if (!CanChangeChatGptAccount || chatGptAccount is null) return;
        isChangingCodexAccount = true;
        codexSignInMessage = "Signing out…";
        NotifyCodexSignInState();
        try
        {
            await SignOutOfCodex();
            ClearQuota();
            codexNeedsSignIn = true;
            codexSignInMessage = "";
            ErrorMessage = "Sign in with ChatGPT in Settings to see your usage.";
            RefreshStatus = "";
            UpdateFreshnessStatus();
        }
        catch
        {
            codexSignInMessage = "Couldn’t sign out of Codex. Refresh and try again.";
            return;
        }
        finally
        {
            isChangingCodexAccount = false;
            NotifyCodexSignInState();
        }
        if (switchAccount) await SignInToCodexAsync();
    }

    private void NotifyCodexSignInState()
    {
        foreach (var name in new[] { nameof(CodexSignInVisibility), nameof(CanSignInToCodex), nameof(CanChooseCodex),
            nameof(ChatGptAccount), nameof(ChatGptAccountVisibility), nameof(CanChangeChatGptAccount),
            nameof(CodexSignInMessage), nameof(CodexSignInMessageVisibility), nameof(CanInstallUpdate),
            nameof(CanCheckCodexUpdate), nameof(CanInstallCodexUpdate) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public Task CheckForUpdatesAsync() => CheckForUpdatesAsync(isManual: false);

    internal async Task<bool> TryAutoUpdateAppAsync()
    {
        if (!AppSettings.AutoUpdateApp || !CanInstallUpdate || availableUpdate is not { } update ||
            AppSettings.LastAutomaticAppUpdateVersion == update.Version) return false;
        try
        {
            // The existing updater can reopen the old version on failure. Avoid a restart loop.
            AppSettings.LastAutomaticAppUpdateVersion = update.Version;
        }
        catch { return false; }
        return await PrepareAvailableUpdateAsync();
    }

    public async Task<bool> PrepareAvailableUpdateAsync()
    {
        if (!CanInstallUpdate || availableUpdate is not { } update) return false;
        isInstallingUpdate = true;
        updateInstallError = "";
        NotifyUpdateState();
        var prepared = false;
        try
        {
            await UpdateInstaller.PrepareAndLaunchAsync(update, value => UpdateInstallStatus = value);
            prepared = true;
            return true;
        }
        catch (Exception error)
        {
            updateInstallError = error.Message;
            UpdateInstallStatus = "";
            return false;
        }
        finally
        {
            if (!prepared) isInstallingUpdate = false;
            NotifyUpdateState();
        }
    }

    private static string? CodexExecutable() => CodexCliUpdateService.ResolveExecutable(CodexUsageService.FindExecutable());

    private void NotifyCodexUpdateState()
    {
        foreach (var name in new[] { nameof(CodexVersions), nameof(InstalledCodexVersion), nameof(LatestCodexVersion), nameof(CodexUpdateStatus), nameof(CodexUpdateStatusVisibility), nameof(CodexUpdateTitle),
            nameof(CodexUpdateUrl), nameof(CodexUpdateVisibility), nameof(InstallCodexVisibility), nameof(CanCheckCodexUpdate),
            nameof(CanSignInToCodex), nameof(CanChangeChatGptAccount),
            nameof(CanInstallCodexUpdate), nameof(CodexUpdateLinkLabel), nameof(CanInstallUpdate), nameof(StandaloneCodexOptionsVisibility) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public async Task CheckCodexUpdatesAsync(bool isManual = false)
    {
        if (!CanCheckCodexUpdate) return;
        isCheckingCodexUpdate = true;
        if (isManual) codexUpdateStatus = "Checking Codex CLI…";
        NotifyCodexUpdateState();
        try
        {
            var path = CodexExecutable();
            if (!string.Equals(path, codexUpdatePath, StringComparison.OrdinalIgnoreCase))
            {
                availableCodexUpdate = null;
                attemptedCodexUpdate = null;
                installedCodexVersion = null;
                codexSupportsUpdate = false;
                codexUpdatePath = path;
                if (!isManual) codexUpdateStatus = "";
            }
            isCodexBundled = path is not null && CodexCliUpdateService.IsBundled(path);
            if (path is null)
            {
                if (isManual) codexUpdateStatus = "Codex CLI was not found.";
                return;
            }
            if (isCodexBundled)
            {
                availableCodexUpdate = null;
                codexSupportsUpdate = false;
                codexUpdateStatus = "The desktop app manages this copy of Codex.";
                NotifyCodexUpdateState();
            }
            var latestRequest = CodexCliUpdateService.LatestReleaseAsync();
            string? versionText;
            try { versionText = await CodexCliUpdateService.InstalledVersionTextAsync(path); }
            catch (Exception error) when (error is System.IO.IOException or TimeoutException or System.ComponentModel.Win32Exception)
            {
                versionText = null;
            }
            if (string.Equals(path, CodexExecutable(), StringComparison.OrdinalIgnoreCase))
            {
                installedCodexVersion = versionText;
                NotifyCodexUpdateState();
            }
            var latest = await latestRequest ?? throw new System.IO.InvalidDataException("No stable Codex CLI release.");
            if (!ShowChatGPT || !string.Equals(path, CodexExecutable(), StringComparison.OrdinalIgnoreCase)) return;
            nextCodexReleaseRetry = null;
            latestCodexRelease = latest;
            cache?.Write(latest.Version.ToString(), "cli-release", "openai/codex", DateTimeOffset.Now);
            if (isCodexBundled) return;
            codexUpdateStatus = "";
            if (!Version.TryParse(versionText, out var version))
            {
                availableCodexUpdate = null;
                codexSupportsUpdate = false;
                if (isManual) codexUpdateStatus = "Update checks require a stable Codex CLI version.";
                return;
            }
            if (latest.Version <= version)
            {
                availableCodexUpdate = null;
                codexSupportsUpdate = false;
                codexUpdateStatus = isManual ? "Codex CLI is up to date." : "";
                return;
            }
            var supported = await CodexCliUpdateService.SupportsUpdateAsync(path);
            if (!ShowChatGPT || !string.Equals(path, CodexExecutable(), StringComparison.OrdinalIgnoreCase)) return;
            codexSupportsUpdate = supported;
            availableCodexUpdate = latest;
            if (supported && AppSettings.AutoUpdateCodex && attemptedCodexUpdate != latest)
                await InstallCodexUpdateAsync(automatically: true);
            if (ShowChatGPT && availableCodexUpdate == latest) CodexUpdateAvailable?.Invoke(latest.Version.ToString());
        }
        catch
        {
            nextCodexReleaseRetry = DateTimeOffset.Now.AddMinutes(5);
            codexUpdateStatus = "Couldn’t check the latest stable Codex CLI version.";
        }
        finally
        {
            isCheckingCodexUpdate = false;
            NotifyCodexUpdateState();
        }
    }

    public async Task InstallCodexUpdateAsync(bool automatically = false)
    {
        if (isInstallingCodexUpdate || isInstallingUpdate || isChangingCodexAccount || !codexSupportsUpdate ||
            availableCodexUpdate is not { } update || codexUpdatePath is not { } path) return;
        isInstallingCodexUpdate = true;
        codexUpdateStatus = "Updating Codex CLI…";
        NotifyCodexUpdateState();
        try
        {
            while (isRefreshing) await Task.Delay(100);
            if (!ShowChatGPT || !string.Equals(path, CodexExecutable(), StringComparison.OrdinalIgnoreCase) ||
                (automatically && !AppSettings.AutoUpdateCodex)) { codexUpdateStatus = ""; return; }
            if (automatically) attemptedCodexUpdate = update;
            if (await CodexCliUpdateService.InstalledVersionAsync(path) is { } current && current < update.Version)
            {
                if (!ShowChatGPT || !string.Equals(path, CodexExecutable(), StringComparison.OrdinalIgnoreCase) ||
                    (automatically && !AppSettings.AutoUpdateCodex)) { codexUpdateStatus = ""; return; }
                await CodexCliUpdateService.InstallAsync(path);
            }
            if (await CodexCliUpdateService.InstalledVersionAsync(path) is not { } installed || installed < update.Version)
                throw new InvalidOperationException("The installation did not report the new version.");
            installedCodexVersion = installed.ToString();
            availableCodexUpdate = null;
            codexUpdateStatus = $"Codex CLI {installed} is installed.";
        }
        catch
        {
            codexUpdateStatus = "Couldn’t update Codex CLI. Try again or use the update instructions.";
        }
        finally
        {
            isInstallingCodexUpdate = false;
            NotifyCodexUpdateState();
            _ = RefreshInBackgroundAsync();
        }
    }

    private void NotifyUpdateState()
    {
        NotifyDashboard(nameof(CanChangeClaudeAccount), nameof(CanChangeChatGptAccount), nameof(CanSignInToCodex));
        foreach (var name in new[] { nameof(CanSignInToClaude), nameof(CanInstallUpdate), nameof(InstallUpdateVisibility), nameof(UpdateProgressVisibility), nameof(UpdateInstallError), nameof(UpdateInstallErrorVisibility), nameof(CanCheckForUpdates), nameof(UpdateReleaseTitle), nameof(IsCheckingForUpdates), nameof(UpdateCheckAccessibilityStatus), nameof(CanCheckCodexUpdate), nameof(CanInstallCodexUpdate) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public Task CheckForUpdatesManuallyAsync()
    {
        if (!CanCheckForUpdates) return Task.CompletedTask;
        UpdateCheckStatus = "";
        return CheckForUpdatesAsync(isManual: true);
    }

    public void ClearUpdateCheckConfirmation()
    {
        IsUpToDate = false;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UpdateCheckAccessibilityStatus)));
    }

    private async Task CheckForUpdatesAsync(bool isManual)
    {
        if (isCheckingForUpdates || isInstallingUpdate) return;

        isCheckingForUpdates = true;
        IsUpToDate = false;
        NotifyUpdateState();
        try
        {
            var update = await fetchUpdate();
            availableUpdate = update;
            NotifyUpdateState();
            if (update is null)
            {
                updateInstallError = "";
                UpdateAvailableVisibility = Visibility.Collapsed;
                UpdateDescription = "";
                UpdateUrl = null;
                if (isManual)
                {
                    IsUpToDate = true;
                    UpdateCheckStatus = $"LLM Usage {UpdateCheckService.CurrentVersionText} is up to date.";
                }
                return;
            }

            UpdateDescription = $"Version {update.Version}";
            UpdateUrl = update.ReleaseUrl;
            UpdateAvailableVisibility = Visibility.Visible;
            if (isManual) UpdateCheckStatus = $"Version {update.Version} is available.";
        }
        catch
        {
            if (isManual) UpdateCheckStatus = "Unable to check for updates right now.";
            // Update checks never interfere with usage refreshes.
        }
        finally
        {
            isCheckingForUpdates = false;
            NotifyUpdateState();
        }
    }

    private async Task RefreshAsync(bool showErrors)
    {
        if (!ShowChatGPT || isRefreshing || isInstallingCodexUpdate || isChangingCodexAccount) return;
        chatGptSchedule.Started(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        _ = RefreshLocalHistoryAsync();
        if (nextCodexReleaseRetry is { } retry && retry <= DateTimeOffset.Now) _ = CheckCodexUpdatesAsync();

        var selection = codexSelectionGeneration;
        isRefreshing = true;
        DateTimeOffset? quotaFetchedAt = null;
        var source = cache is null ? null : QuotaCacheSource();
        NotifyCodexSignInState();
        NotifyDashboardFreshness();
        if (showErrors && lastSnapshot is null)
        {
            RefreshStatus = "Refreshing…";
        }
        try
        {
            var snapshot = fetchSnapshot is not null ? await fetchSnapshot() : await CodexUsageService.FetchAsync(onQuota: partial =>
            {
                if (selection != codexSelectionGeneration) return;
                quotaFetchedAt = DateTimeOffset.Now;
                AcceptQuota(partial, quotaFetchedAt.Value);
                UpdateFreshnessStatus();
            }, onAccount: label =>
            {
                if (selection != codexSelectionGeneration) return;
                if (chatGptAccount is not null && label is not null && label != chatGptAccount)
                {
                    ClearQuota();
                    UpdateFreshnessStatus();
                }
                chatGptAccount = label;
                codexNeedsSignIn = false;
                NotifyCodexSignInState();
            });
            if (selection != codexSelectionGeneration) return;
            var refreshedAt = quotaFetchedAt ?? DateTimeOffset.Now;
            AcceptQuota(snapshot, refreshedAt);
            chatGptSchedule.Succeeded();
            if (source is not null) cache?.Write(snapshot, "quota", source, refreshedAt);
        }
        catch (Exception error)
        {
            if (selection != codexSelectionGeneration) return;
            if (error is CodexSignInRequiredException)
            {
                codexNeedsSignIn = true;
                ClearQuota();
            }
            else if (!codexNeedsSignIn)
            {
                chatGptSchedule.RetryAfterFailure(DateTimeOffset.UtcNow);
            }
            if (!codexNeedsSignIn) codexSignInMessage = "";
            lastRefreshFailed = true;
            var detail = error is TimeoutException
                ? "Refresh timed out. It will retry automatically."
                : error.Message;
            ErrorMessage = lastSuccessfulRefresh is not null
                ? showErrors ? detail : "Retrying automatically."
                : detail;
            if (lastSuccessfulRefresh is null) RefreshStatus = "Unavailable";
        }
        finally
        {
            isRefreshing = false;
            NotifyCodexSignInState();
            UpdateFreshnessStatus();
            if (ShowChatGPT && selection != codexSelectionGeneration) _ = RefreshAsync(showErrors);
        }
    }

    private void AcceptQuota(UsageSnapshot snapshot, DateTimeOffset refreshedAt)
    {
        chatGptAccount ??= "Signed in · email unavailable";
        lastSnapshot = snapshot;

        lastSuccessfulRefresh = refreshedAt;
        lastRefreshFailed = false;
        showingSavedQuota = false;
        ErrorMessage = "";
        codexNeedsSignIn = false;
        codexSignInMessage = "";
        ApplySnapshot(snapshot);
    }

    private void ClearQuota()
    {
        chatGptAccount = null;
        lastSnapshot = null;
        lastSuccessfulRefresh = null;
        showingSavedQuota = false;
        cache?.Clear("quota");
        ApplySnapshot(null);
    }

    internal void ApplyTimeFormat()
    {
        if (lastSnapshot is { } snapshot) ApplySnapshot(snapshot);
    }

    internal void ExpireCycleCredits(DateTimeOffset now)
    {
        // An open dashboard can cross the reset while the next reading is delayed or offline.
        if ((CycleCreditsUsed.Length == 0 && TotalPeriodCredits.Length == 0) || IndividualLimit?.ResetsAt > now.ToUnixTimeSeconds()) return;
        CycleCreditsUsed = "";
        TotalPeriodCredits = "";
        NotifyDashboard(nameof(CycleCreditVisibility), nameof(TotalPeriodCreditVisibility));
    }

    private void ApplySnapshot(UsageSnapshot? snapshot)
    {
        var limits = snapshot?.CodexRateLimits;
        creditsMayBeUsed = CreditUseIndicator.MayUseCredits(snapshot?.OrdinaryUsageAllowed,
            limits?.Credits?.HasCredits == true, limits?.Credits?.Unlimited == true, limits?.Credits?.Balance);
        WeeklyRemaining = RemainingPercentage is int remaining ? $"{remaining}%" : "—";
        var count = snapshot?.RateLimitResetCredits?.AvailableCount ?? 0;
        var hasResets = count > 0;
        ResetVisibility = hasResets ? Visibility.Visible : Visibility.Collapsed;
        ResetTitle = hasResets ? (count == 1 ? "1 reset available" : $"{count} resets available") : "";
        ResetExpiration = hasResets && DashboardUsage.LocalResetTime(snapshot?.RateLimitResetCredits?.NextExpiration) is { } expiration
            ? $"Expires {FullDateTime(expiration)}"
            : "";

        var now = DateTimeOffset.UtcNow;
        CycleCreditsUsed = CreditBalanceFormatter.CycleUsed(limits?.IndividualLimit, now) ?? "";
        TotalPeriodCredits = CreditBalanceFormatter.CycleTotal(limits?.IndividualLimit, now) ?? "";
        CreditBalance = limits?.Credits is { Unlimited: true } ? "Unlimited"
            : limits?.Credits is { HasCredits: true, Balance: { } balance }
                ? CreditBalanceFormatter.Format(balance, showFraction: CycleCreditsUsed.Length > 0 || TotalPeriodCredits.Length > 0) ?? ""
                : "";
        CreditVisibility = string.IsNullOrEmpty(CreditBalance) ? Visibility.Collapsed : Visibility.Visible;

        AdditionalLimits.Clear();
        foreach (var limit in snapshot?.AdditionalRateLimits ?? [])
        {
            var fiveHour = limit.FiveHourWindow;
            var weekly = limit.WeeklyWindow;
            AdditionalLimits.Add(new LimitDisplay(
                limit.DisplayName,
                limit.IsLunaReserve ? Visibility.Visible : Visibility.Collapsed,
                fiveHour is null ? "" : ResetValue(fiveHour.ResetsAt, fullDate: false),
                fiveHour is null ? "" : Remaining(fiveHour),
                fiveHour is null ? Visibility.Collapsed : Visibility.Visible,
                weekly is null ? "" : ResetDetail(weekly.ResetsAt, fullDate: true),
                weekly is null ? "" : Remaining(weekly),
                weekly is null ? Visibility.Collapsed : Visibility.Visible));
        }
        AdditionalLimitsVisibility = AdditionalLimits.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        ApplyDashboardSnapshot();
    }

    private static string Remaining(RateLimitWindow? window) => window is null ? "—" : $"{Math.Clamp(window.UsedPercent, 0, 100)}% used";

    private static string ResetDetail(long? timestamp, bool fullDate)
    {
        if (timestamp is null) return "Reset date unavailable";
        return $"Resets {ResetValue(timestamp, fullDate)}";
    }

    private static string ResetValue(long? timestamp, bool fullDate)
    {
        if (DashboardUsage.LocalResetTime(timestamp) is not { } reset) return "—";
        var interval = reset - DateTimeOffset.Now;
        return !fullDate && (reset.Date == DateTimeOffset.Now.Date || (interval >= TimeSpan.Zero && interval < TimeSpan.FromDays(1)))
            ? reset.ToString(TimePattern)
            : FullDateTime(reset);
    }

    private static string TimePattern => AppSettings.Uses24HourTime ? "HH:mm" : "h:mm tt";

    private static string FullDateTime(DateTimeOffset reset) => reset.ToString($"MMM d, yyyy, {TimePattern}");

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (propertyName is nameof(WeeklyRemaining))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TrayText)));
        }
    }
}

public sealed record LimitDisplay(
    string Name,
    Visibility GuideVisibility,
    string FiveHourReset,
    string FiveHourRemaining,
    Visibility FiveHourVisibility,
    string WeeklyReset,
    string WeeklyRemaining,
    Visibility WeeklyVisibility);
