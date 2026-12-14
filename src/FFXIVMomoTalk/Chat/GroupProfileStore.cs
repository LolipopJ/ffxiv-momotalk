using FFXIVMomoTalk.Migrations.GroupProfiles;
using Microsoft.Data.Sqlite;

namespace FFXIVMomoTalk.Chat;

internal sealed class GroupProfileStore(string charactersDirectory, Action<string>? onInfo = null)
    : CharacterSqliteStore(
        charactersDirectory,
        "group_profiles.sqlite3",
        "group profiles",
        SchemaVersion,
        Schema,
        migrations: [V1ToV2.Migration],
        onInfo: onInfo
    )
{
    private const int SchemaVersion = 2;
    private const float DarkForegroundLuminanceThreshold = 0.30f;

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS group_styles (
            kind INTEGER NOT NULL,
            stable_key TEXT NOT NULL,
            name_color_rgb INTEGER NULL,
            avatar_color_rgb INTEGER NULL,
            avatar_icon TEXT NULL,
            avatar_icon_color_rgb INTEGER NULL,
            PRIMARY KEY (kind, stable_key)
        );
        """;

    private const string PruneEmptyRowSql = """
        DELETE FROM group_styles
        WHERE kind = $kind AND stable_key = $stableKey
          AND name_color_rgb IS NULL
          AND avatar_color_rgb IS NULL
          AND avatar_icon IS NULL
          AND avatar_icon_color_rgb IS NULL
        """;

    private static readonly GroupAvatarIcon[] AllIcons = Enum.GetValues<GroupAvatarIcon>();
    private static readonly Dictionary<GroupAvatarIcon, string> KeysByIcon = BuildIconKeys();
    private static readonly Dictionary<string, GroupAvatarIcon> IconsByKey = BuildIconsByKey();

    private long revision;

    public static IReadOnlyList<GroupAvatarIcon> SelectableIcons => AllIcons;

    public long Revision => Interlocked.Read(ref revision);

    public static GroupAvatarIcon GetDefaultIcon(ConversationKind kind) =>
        kind switch
        {
            ConversationKind.FreeCompany => GroupAvatarIcon.Shield,
            ConversationKind.CrossWorldLinkshell => GroupAvatarIcon.CrossWorld,
            ConversationKind.Linkshell => GroupAvatarIcon.Linkshell,
            ConversationKind.Static => GroupAvatarIcon.Groups,
            _ => GroupAvatarIcon.Groups,
        };

    public static string FormatIconKey(GroupAvatarIcon icon) =>
        KeysByIcon.TryGetValue(icon, out var key)
            ? key
            : throw new ArgumentOutOfRangeException(nameof(icon), icon, "Unknown group avatar icon.");

    public static bool TryParseIconKey(string? value, out GroupAvatarIcon icon)
    {
        if (!string.IsNullOrWhiteSpace(value))
            return IconsByKey.TryGetValue(value.Trim(), out icon);

        icon = default;
        return false;
    }

    private static Dictionary<GroupAvatarIcon, string> BuildIconKeys()
    {
        var map = new Dictionary<GroupAvatarIcon, string>(AllIcons.Length);
        foreach (var icon in AllIcons)
        {
            map[icon] = icon == GroupAvatarIcon.CrossWorld ? "cross_world" : icon.ToString().ToLowerInvariant();
        }

        return map;
    }

    private static Dictionary<string, GroupAvatarIcon> BuildIconsByKey()
    {
        var map = new Dictionary<string, GroupAvatarIcon>(KeysByIcon.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var (icon, key) in KeysByIcon)
            map[key] = icon;

        return map;
    }

    public static uint GenerateAvatarColorRgb(string? groupName, ConversationKind kind)
    {
        var trimmed = groupName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return GetDefaultKindColorRgb(kind);

        // Deterministic FNV-1a 32-bit hash over UTF-16 code units with Murmur3 fmix32 finalizer.
        uint hash = 2166136261u;
        foreach (var ch in trimmed)
        {
            hash ^= ch;
            hash *= 16777619u;
        }

        hash ^= hash >> 16;
        hash *= 0x85EBCA6Bu;
        hash ^= hash >> 13;
        hash *= 0xC2B2AE35u;
        hash ^= hash >> 16;

        var hue = (hash % 360u);
        var sat = 0.46f + ((hash >> 9) & 0xFFu) / 255f * 0.18f;
        var light = 0.46f + ((hash >> 17) & 0xFFu) / 255f * 0.14f;
        return HslToRgb(hue, sat, light);
    }

    public static float RelativeLuminance(float r, float g, float b) =>
        0.2126f * LinearizeSrgb(r) + 0.7152f * LinearizeSrgb(g) + 0.0722f * LinearizeSrgb(b);

    public static bool ShouldUseDarkForeground(uint rgb)
    {
        var r = ((rgb >> 16) & 0xFF) / 255f;
        var g = ((rgb >> 8) & 0xFF) / 255f;
        var b = (rgb & 0xFF) / 255f;
        return RelativeLuminance(r, g, b) > DarkForegroundLuminanceThreshold;
    }

    public Task<GroupCustomizations> ReadAllAsync(ulong owner) => Enqueue(owner, connection =>
        {
            var nameColors = new Dictionary<ConversationKey, uint>();
            var avatarColors = new Dictionary<ConversationKey, uint>();
            var avatarIcons = new Dictionary<ConversationKey, GroupAvatarIcon>();
            var avatarIconColors = new Dictionary<ConversationKey, uint>();
            using var cmd = connection.CreateCommand();
            cmd.CommandText =
                "SELECT kind, stable_key, name_color_rgb, avatar_color_rgb, avatar_icon, avatar_icon_color_rgb FROM group_styles";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var key = new ConversationKey((ConversationKind)reader.GetInt32(0), reader.GetString(1));
                if (!reader.IsDBNull(2))
                    nameColors[key] = (uint)(reader.GetInt64(2) & 0xFFFFFF);
                if (!reader.IsDBNull(3))
                    avatarColors[key] = (uint)(reader.GetInt64(3) & 0xFFFFFF);
                if (!reader.IsDBNull(4) && TryParseIconKey(reader.GetString(4), out var parsedIcon))
                    avatarIcons[key] = parsedIcon;
                if (!reader.IsDBNull(5))
                    avatarIconColors[key] = (uint)(reader.GetInt64(5) & 0xFFFFFF);
            }

            return new GroupCustomizations(nameColors, avatarColors, avatarIcons, avatarIconColors);
        });

    public Task SaveNameColorAsync(ulong owner, ConversationKey key, uint? colorRgb) =>
        SaveColumnColorAsync(owner, key, "name_color_rgb", colorRgb);

    public Task SaveAvatarColorAsync(ulong owner, ConversationKey key, uint? colorRgb) =>
        SaveColumnColorAsync(owner, key, "avatar_color_rgb", colorRgb);

    public Task SaveAvatarIconColorAsync(ulong owner, ConversationKey key, uint? colorRgb) =>
        SaveColumnColorAsync(owner, key, "avatar_icon_color_rgb", colorRgb);

    public Task SaveAvatarIconAsync(ulong owner, ConversationKey key, GroupAvatarIcon? icon)
    {
        if (!key.IsGroup)
            throw new ArgumentException("Group profiles require a group conversation key.", nameof(key));

        return Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            int changed;
            if (icon is not { } value)
            {
                using var clearCmd = connection.CreateCommand();
                clearCmd.Transaction = transaction;
                clearCmd.CommandText = """
                    UPDATE group_styles
                    SET avatar_icon = NULL
                    WHERE kind = $kind AND stable_key = $stableKey AND avatar_icon IS NOT NULL
                    """;
                BindConversationKey(clearCmd, key);
                changed = clearCmd.ExecuteNonQuery();

                if (changed != 0)
                {
                    using var pruneCmd = connection.CreateCommand();
                    pruneCmd.Transaction = transaction;
                    pruneCmd.CommandText = PruneEmptyRowSql;
                    BindConversationKey(pruneCmd, key);
                    pruneCmd.ExecuteNonQuery();
                }
            }
            else
            {
                var iconKey = FormatIconKey(value);
                using var upsertCmd = connection.CreateCommand();
                upsertCmd.Transaction = transaction;
                upsertCmd.CommandText = """
                    INSERT INTO group_styles (kind, stable_key, avatar_icon)
                    VALUES ($kind, $stableKey, $icon)
                    ON CONFLICT (kind, stable_key) DO UPDATE SET avatar_icon = excluded.avatar_icon
                    """;
                BindConversationKey(upsertCmd, key);
                upsertCmd.Parameters.AddWithValue("$icon", iconKey);
                changed = upsertCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            if (changed != 0)
                Interlocked.Increment(ref revision);

            return true;
        });
    }

    private Task<bool> SaveColumnColorAsync(ulong owner, ConversationKey key, string columnName, uint? colorRgb)
    {
        if (!key.IsGroup)
            throw new ArgumentException("Group profiles require a group conversation key.", nameof(key));

        return Enqueue(owner, connection =>
        {
            using var transaction = connection.BeginTransaction();
            int changed;
            if (colorRgb is not { } rgb)
            {
                using var clearCmd = connection.CreateCommand();
                clearCmd.Transaction = transaction;
                clearCmd.CommandText = $"""
                    UPDATE group_styles
                    SET {columnName} = NULL
                    WHERE kind = $kind AND stable_key = $stableKey AND {columnName} IS NOT NULL
                    """;
                BindConversationKey(clearCmd, key);
                changed = clearCmd.ExecuteNonQuery();

                if (changed != 0)
                {
                    using var pruneCmd = connection.CreateCommand();
                    pruneCmd.Transaction = transaction;
                    pruneCmd.CommandText = PruneEmptyRowSql;
                    BindConversationKey(pruneCmd, key);
                    pruneCmd.ExecuteNonQuery();
                }
            }
            else
            {
                var normalized = (long)(rgb & 0xFFFFFF);
                using var upsertCmd = connection.CreateCommand();
                upsertCmd.Transaction = transaction;
                upsertCmd.CommandText = $"""
                    INSERT INTO group_styles (kind, stable_key, {columnName})
                    VALUES ($kind, $stableKey, $rgb)
                    ON CONFLICT (kind, stable_key) DO UPDATE SET {columnName} = excluded.{columnName}
                    """;
                BindConversationKey(upsertCmd, key);
                upsertCmd.Parameters.AddWithValue("$rgb", normalized);
                changed = upsertCmd.ExecuteNonQuery();
            }

            transaction.Commit();
            if (changed != 0)
                Interlocked.Increment(ref revision);

            return true;
        });
    }

    private static uint GetDefaultKindColorRgb(ConversationKind kind) =>
        kind switch
        {
            ConversationKind.FreeCompany => 0xE09258,
            ConversationKind.CrossWorldLinkshell => 0x4AA3A8,
            ConversationKind.Linkshell => 0x5EA47C,
            ConversationKind.Static => 0x4A8AC6,
            _ => 0xD5DEE6,
        };

    private static float LinearizeSrgb(float channel)
    {
        var clamped = Math.Clamp(channel, 0f, 1f);
        return clamped <= 0.04045f ? clamped / 12.92f : MathF.Pow((clamped + 0.055f) / 1.055f, 2.4f);
    }

    private static uint HslToRgb(float hueDegrees, float saturation, float lightness)
    {
        var c = (1f - MathF.Abs(2f * lightness - 1f)) * saturation;
        var hPrime = hueDegrees / 60f;
        var x = c * (1f - MathF.Abs(hPrime % 2f - 1f));
        var m = lightness - c * 0.5f;

        var (r1, g1, b1) = hPrime switch
        {
            < 1f => (c, x, 0f),
            < 2f => (x, c, 0f),
            < 3f => (0f, c, x),
            < 4f => (0f, x, c),
            < 5f => (x, 0f, c),
            _ => (c, 0f, x),
        };

        var r = (uint)Math.Clamp((int)MathF.Round((r1 + m) * 255f), 0, 255);
        var g = (uint)Math.Clamp((int)MathF.Round((g1 + m) * 255f), 0, 255);
        var b = (uint)Math.Clamp((int)MathF.Round((b1 + m) * 255f), 0, 255);
        return (r << 16) | (g << 8) | b;
    }
}
