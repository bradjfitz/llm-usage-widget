using System.Text.Json;

namespace ChatGPTUsage.Windows;

internal static class AccountLabel
{
    internal static string? Read(JsonElement account, string emailField, string workspaceField)
    {
        string? Field(string name) =>
            account.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String
                ? field.GetString()?.Trim() : null;

        var email = Field(emailField);
        var workspace = Field(workspaceField);
        if (string.IsNullOrWhiteSpace(email)) return null;
        return string.IsNullOrWhiteSpace(workspace) || workspace == email ? email : $"{email}\n{workspace}";
    }
}
