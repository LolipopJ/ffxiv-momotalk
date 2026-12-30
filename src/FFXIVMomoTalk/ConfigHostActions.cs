namespace FFXIVMomoTalk;

internal readonly record struct ConfigResetResult(bool Succeeded, string? BackupPath, string? ErrorMessage);

internal sealed record ConfigHostActions(
    Action SaveImmediate,
    Action SaveDebounced,
    Action FlushPending,
    Action OnUiLanguageChanged,
    Action? OpenConfigFolder = null,
    Func<ConfigResetResult>? TryResetProtectedConfig = null
);
