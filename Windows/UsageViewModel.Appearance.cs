using System.Windows;
namespace ChatGPTUsage.Windows;
public sealed partial class UsageViewModel
{
    public double WidgetFontSize => AppSettings.WidgetFontPoints * 96d / 72d;
    public double WidgetLogoSize => AppSettings.WidgetLogoSize;
    public double WidgetHeight => Math.Max(36, Math.Max(WidgetFontSize * 1.5, WidgetLogoSize) + 10);
    public Visibility ClaudeChartVisibility => AppSettings.ShowClaudeChart ? Visibility.Visible : Visibility.Collapsed;
    public void ApplyAppearancePreferences() => NotifyDashboard(nameof(WidgetFontSize), nameof(WidgetLogoSize), nameof(WidgetHeight), nameof(ClaudeChartVisibility));
    public async Task RefreshClaudeNowAsync() { nextClaudeRefresh = default; await RefreshClaudeAsync(); }
}
