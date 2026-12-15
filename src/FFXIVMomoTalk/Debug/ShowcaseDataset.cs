#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal static partial class ShowcaseDataset
{
    public const ulong SelfContentId = 0x5C00_0000_0000_0001UL;

    public static string NormalizeLanguage(string? languageCode)
    {
        var normalized = Loc.NormalizeLanguageCode(languageCode);
        return normalized switch
        {
            "zh-Hans" => "zh-Hans",
            "zh-Hant" => "zh-Hant",
            _ => "en",
        };
    }

    public static IReadOnlyList<PlayerIdentity> AllPlayers
    {
        get
        {
            var list = new PlayerIdentity[1 + FriendSeeds.Length];
            list[0] = SelfPlayer;
            for (var i = 0; i < FriendSeeds.Length; i++)
                list[i + 1] = FriendSeeds[i].Player;
            return list;
        }
    }

    public static string? ResolveAvatarSlotName(ulong contentId)
    {
        if (contentId == SelfContentId)
            return "self";

        for (var i = 0; i < FriendSeeds.Length; i++)
        {
            if (FriendSeeds[i].Player.ContentId == contentId)
                return $"friend-{i + 1}";
        }

        return null;
    }

    public static IEnumerable<string> EnumerateChineseGlyphSources()
    {
        foreach (var group in GroupSeeds)
        {
            yield return group.Note.ZhHans;
            yield return group.Note.ZhHant;
        }

        foreach (var friend in FriendSeeds)
        {
            if (friend.Note is { } note)
            {
                yield return note.ZhHans;
                yield return note.ZhHant;
            }
            foreach (var tag in friend.Tags.ZhHans)
                yield return tag;
            foreach (var tag in friend.Tags.ZhHant)
                yield return tag;
        }

        foreach (var bundle in AllReplyBundles)
        {
            foreach (var reply in bundle)
            {
                yield return reply.ZhHans;
                yield return reply.ZhHant;
            }
        }

        foreach (var conv in ConversationTemplates)
        {
            foreach (var msg in conv.Messages)
            {
                yield return msg.Body.ZhHans;
                yield return msg.Body.ZhHant;
                if (msg.Translation is { } tr)
                {
                    yield return tr.ZhHans;
                    yield return tr.ZhHant;
                }
                if (msg.Detail is { } detail)
                {
                    yield return detail.ZhHans;
                    yield return detail.ZhHant;
                }
            }
        }
    }

    public static string EnumerateExtraDebugGlyphs()
    {
        var set = new HashSet<char>();
        foreach (var text in EnumerateAllShowcaseTexts())
        {
            foreach (var ch in text)
            {
                if (ch >= '\u0080')
                    set.Add(ch);
            }
        }

        return new string([.. set]);
    }

    private static IEnumerable<string> EnumerateAllShowcaseTexts()
    {
        foreach (var src in EnumerateChineseGlyphSources())
            yield return src;

        foreach (var bundle in AllReplyBundles)
        {
            foreach (var reply in bundle)
            {
                yield return reply.En;
                yield return reply.Ja;
                yield return reply.De;
                yield return reply.Fr;
            }
        }

        foreach (var conv in ConversationTemplates)
        {
            foreach (var msg in conv.Messages)
            {
                yield return msg.Body.En;
                if (msg.Translation is { } tr)
                    yield return tr.En;
                if (msg.Detail is { } detail)
                    yield return detail.En;
            }
        }
    }

    public static ShowcaseData Build(string? languageCode, DateTime now)
    {
        var lang = NormalizeLanguage(languageCode);
        var today = DateOnly.FromDateTime(now);
        var session = new PlayerSession(SelfContentId, SelfPlayer);

        var friendsDict = new Dictionary<ulong, PlayerIdentity>(FriendSeeds.Length);
        var friendAddedAt = new Dictionary<ulong, long>(FriendSeeds.Length);
        var cachedFriends = new List<CachedFriend>(FriendSeeds.Length);
        var tagsByFriend = new Dictionary<ulong, IReadOnlyList<string>>(FriendSeeds.Length);
        var colorsByFriend = new Dictionary<ulong, uint>();

        for (var i = 0; i < FriendSeeds.Length; i++)
        {
            var seed = FriendSeeds[i];
            var friend = seed.Player;
            friendsDict[friend.ContentId] = friend;

            var addedTs = i switch
            {
                1 => ComputeAnniversaryUnixSeconds(today, daysOffset: 0, yearsAgo: 2),
                9 => ComputeAnniversaryUnixSeconds(today, daysOffset: 2, yearsAgo: 1),
                17 => ComputeAnniversaryUnixSeconds(today, daysOffset: 5, yearsAgo: 3),
                _ => ComputeNonAnniversaryUnixSeconds(today, daysAgo: 35 + ((i * 19) % 300)),
            };

            friendAddedAt[friend.ContentId] = addedTs;
            cachedFriends.Add(new CachedFriend(friend, addedTs));
            tagsByFriend[friend.ContentId] = seed.Tags.For(lang);
            if (seed.NameColorRgb is { } color)
                colorsByFriend[friend.ContentId] = color;
        }

        ChannelInfo? fcInfo = null;
        var linkshells = new Dictionary<int, ChannelInfo>();
        var cwls = new Dictionary<int, ChannelInfo>();
        var lsList = new List<ChannelInfo>();
        var cwlsList = new List<ChannelInfo>();
        StaticGroup? staticGroup = null;
        var groupDescriptors = new Dictionary<ShowcaseTarget, ConversationDescriptor>();
        var notes = new Dictionary<ConversationKey, string>();
        var groupStyles = new Dictionary<ConversationKey, GroupStyleSeed>();

        foreach (var g in GroupSeeds)
        {
            ConversationKey key;
            ConversationDescriptor desc;

            if (g.Kind == ConversationKind.FreeCompany)
            {
                key = ConversationKey.FreeCompany(g.NumericId);
                fcInfo = new ChannelInfo(key, g.Name, Slot: null, HasRealName: true);
                desc = fcInfo.ToDescriptor();
            }
            else if (g.Kind == ConversationKind.Linkshell)
            {
                key = ConversationKey.Linkshell(g.NumericId);
                var info = new ChannelInfo(key, g.Name, Slot: g.Slot, HasRealName: true);
                linkshells[g.Slot] = info;
                lsList.Add(info);
                desc = info.ToDescriptor();
            }
            else if (g.Kind == ConversationKind.CrossWorldLinkshell)
            {
                key = ConversationKey.CrossWorldLinkshell((uint)g.NumericId);
                var info = new ChannelInfo(key, g.Name, Slot: g.Slot, HasRealName: true);
                cwls[g.Slot] = info;
                cwlsList.Add(info);
                desc = info.ToDescriptor();
            }
            else
            {
                var staticMembers = StaticMemberIndices
                    .Select(idx => idx < 0 ? SelfPlayer : FriendSeeds[idx].Player)
                    .OrderBy(m => m.ContentId == SelfContentId ? 0 : 1)
                    .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(m => m.ContentId)
                    .ToArray();
                var staticRosterKey = ConversationKey.BuildStaticRosterKey(staticMembers.Select(m => m.ContentId));
                var staticCreatedAt = ComputeNonAnniversaryUnixSeconds(today, daysAgo: 185) * 1000L;
                staticGroup = new StaticGroup(staticRosterKey, g.Name, staticCreatedAt, staticMembers);
                key = staticGroup.Key;
                desc = staticGroup.ToDescriptor();
            }

            groupDescriptors[g.Target] = desc;
            notes[key] = g.Note.For(lang);
            groupStyles[key] = g.Style;
        }

        var activeParty = new ActiveParty(staticGroup!.StableKey, staticGroup.Members);
        var snapshot = new SocialSnapshot(
            session,
            friendsDict,
            fcInfo,
            linkshells,
            cwls,
            new Dictionary<string, StaticGroup>(StringComparer.Ordinal) { [staticGroup.StableKey] = staticGroup },
            activeParty,
            ChannelAvailability.FreeCompany | ChannelAvailability.Linkshells | ChannelAvailability.CrossWorldLinkshells,
            friendAddedAt,
            PartyUnresolved: false
        );

        foreach (var seed in FriendSeeds)
        {
            if (seed.Note is { } note)
                notes[ConversationKey.Tell(seed.Player.ContentId)] = note.For(lang);
        }

        var pinned = new PinKey[]
        {
            new(PinScope.Chat, ConversationKey.Tell(FriendSeeds[0].Player.ContentId)),
            new(PinScope.Chat, staticGroup.Key),
        };

        var hiddenConversation = ConversationKey.Tell(FriendSeeds[4].Player.ContentId);

        var messages = new List<ShowcaseMessageSeed>();
        var translationsByBody = new Dictionary<(ConversationKey Key, string Body), string>();
        var conversationLanguages = new Dictionary<ConversationKey, string>();
        var repliesByConversation = new Dictionary<ConversationKey, SixLangText[]>();
        var nowUtc = new DateTimeOffset(now.ToUniversalTime());

        foreach (var template in ConversationTemplates)
        {
            var descriptor = template.FriendIndex is { } fIdx
                ? ConversationDescriptor.FromFriend(FriendSeeds[fIdx].Player)
                : groupDescriptors[template.GroupTarget!.Value];

            conversationLanguages[descriptor.Key] = template.NativeLanguage;
            repliesByConversation[descriptor.Key] = template.Replies;

            foreach (var msg in template.Messages)
            {
                var sender =
                    msg.Outgoing ? SelfPlayer
                    : msg.Kind == MessageKind.System
                        ? (
                            msg.SenderIndex is int si
                                ? FriendSeeds[si].Player
                                : new PlayerIdentity(0, string.Empty, 0, string.Empty)
                        )
                    : FriendSeeds[msg.SenderIndex ?? template.FriendIndex ?? 0].Player;
                var sentAt = ResolveMessageTimestampMs(nowUtc, msg.DaysAgo, msg.Hour, msg.Minute, msg.Second);
                var body = msg.Body.For(lang);
                var detail = msg.Detail?.For(lang);

                messages.Add(
                    new ShowcaseMessageSeed(
                        new CapturedMessage(session, descriptor, sender, sentAt, msg.Outgoing, body, msg.Kind, detail)
                    )
                );

                if (msg.Translation is { } tr)
                {
                    var trText = tr.For(lang);
                    if (!string.Equals(trText, body, StringComparison.Ordinal))
                        translationsByBody[(descriptor.Key, body)] = trText;
                }
            }
        }

        messages.Sort((a, b) => a.Captured.SentAt.CompareTo(b.Captured.SentAt));

        return new ShowcaseData(
            lang,
            session,
            snapshot,
            cachedFriends,
            fcInfo!,
            lsList,
            cwlsList,
            [staticGroup],
            notes,
            tagsByFriend,
            colorsByFriend,
            groupStyles,
            pinned,
            [hiddenConversation],
            messages,
            translationsByBody,
            conversationLanguages,
            repliesByConversation,
            ZhRaidPresetReplies
        );
    }

    public static IReadOnlyList<AiReplyOption> GetPresetReplies(
        ShowcaseData data,
        ConversationKey key,
        string? forcedLanguageCode
    )
    {
        var templates = data.RepliesByConversation.GetValueOrDefault(key, data.DefaultReplies);
        var defaultLang = data.ConversationLanguages.GetValueOrDefault(key, data.Language);
        var uiLang = NormalizeLanguage(Loc.Culture.Name);

        var replyCode = string.IsNullOrWhiteSpace(forcedLanguageCode)
            ? defaultLang
            : Loc.NormalizeLanguageCode(forcedLanguageCode);

        var resolvedReplyLang = NormalizeSixLanguage(replyCode, uiLang);
        var includeTranslation = !IsSameReplyAndUiLanguage(resolvedReplyLang, uiLang);

        var options = new AiReplyOption[templates.Length];
        for (var i = 0; i < templates.Length; i++)
        {
            var text = templates[i].For(resolvedReplyLang);
            var translation = includeTranslation ? templates[i].For(uiLang) : null;
            options[i] = new AiReplyOption(text, translation);
        }

        return options;
    }

    private static string NormalizeSixLanguage(string code, string uiLang) =>
        code switch
        {
            "en" => "en",
            "ja" => "ja",
            "de" => "de",
            "fr" => "fr",
            "vi" => "vi",
            "zh" => uiLang == "zh-Hant" ? "zh-Hant" : "zh-Hans",
            "zh-Hans" => "zh-Hans",
            "zh-Hant" => "zh-Hant",
            _ => "en",
        };

    private static bool IsSameReplyAndUiLanguage(string replyLang, string uiLang) =>
        (replyLang == uiLang)
        || (replyLang.StartsWith("zh", StringComparison.Ordinal) && uiLang.StartsWith("zh", StringComparison.Ordinal));

    private static long ComputeAnniversaryUnixSeconds(DateOnly today, int daysOffset, int yearsAgo)
    {
        var target = today.AddDays(daysOffset);
        var isLeapDay = target.Month == 2 && target.Day == 29;
        var addedDate = isLeapDay ? target.AddYears(-4) : target.AddYears(-yearsAgo);
        var dt = addedDate.ToDateTime(new TimeOnly(12, 0));
        return new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt)).ToUnixTimeSeconds();
    }

    private static long ComputeNonAnniversaryUnixSeconds(DateOnly today, int daysAgo)
    {
        var past = today.AddDays(-daysAgo);
        var dt = past.ToDateTime(new TimeOnly(12, 0));
        return new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt)).ToUnixTimeSeconds();
    }

    private static long ResolveMessageTimestampMs(DateTimeOffset nowUtc, int daysAgo, int hour, int minute, int second)
    {
        var localNow = nowUtc.ToLocalTime();
        var targetDate = DateOnly.FromDateTime(localNow.DateTime).AddDays(-daysAgo);
        var dt = targetDate.ToDateTime(new TimeOnly(hour, minute, second));
        var candidate = new DateTimeOffset(dt, TimeZoneInfo.Local.GetUtcOffset(dt));
        if (daysAgo == 0 && candidate > nowUtc.AddMinutes(-1))
            candidate = nowUtc.AddMinutes(-(10 - Math.Min(9, minute % 10)));

        return candidate.ToUnixTimeMilliseconds();
    }

    internal readonly record struct TrilingualText(string En, string ZhHans, string ZhHant)
    {
        public string For(string normalizedLanguage) =>
            normalizedLanguage switch
            {
                "zh-Hans" => ZhHans,
                "zh-Hant" => ZhHant,
                _ => En,
            };
    }

    internal readonly record struct SixLangText(
        string En,
        string Ja,
        string De,
        string Fr,
        string ZhHans,
        string ZhHant,
        string? Vi = null
    )
    {
        public string For(string code) =>
            code switch
            {
                "ja" => Ja,
                "de" => De,
                "fr" => Fr,
                "vi" => Vi ?? En,
                "zh-Hans" => ZhHans,
                "zh-Hant" => ZhHant,
                _ => En,
            };
    }

    private readonly record struct TrilingualTags(string[] En, string[] ZhHans, string[] ZhHant)
    {
        public string[] For(string normalizedLanguage) =>
            normalizedLanguage switch
            {
                "zh-Hans" => ZhHans,
                "zh-Hant" => ZhHant,
                _ => En,
            };
    }

    private sealed record FriendSeed(
        PlayerIdentity Player,
        TrilingualTags Tags,
        uint? NameColorRgb,
        TrilingualText? Note
    );

    private enum ShowcaseTarget
    {
        FreeCompany,
        Cwls1,
        Cwls2,
        Cwls3,
        Cwls4,
        Linkshell1,
        Linkshell2,
        Static,
    }

    private sealed record GroupSeed(
        ShowcaseTarget Target,
        ConversationKind Kind,
        ulong NumericId,
        int Slot,
        string Name,
        TrilingualText Note,
        GroupStyleSeed Style
    );

    private sealed record ShowcaseMessageTemplate(
        int? SenderIndex,
        bool Outgoing,
        int DaysAgo,
        int Hour,
        int Minute,
        int Second,
        TrilingualText Body,
        MessageKind Kind = MessageKind.Chat,
        TrilingualText? Detail = null,
        TrilingualText? Translation = null
    );

    private sealed record ShowcaseConversationTemplate(
        int? FriendIndex,
        ShowcaseTarget? GroupTarget,
        string NativeLanguage,
        SixLangText[] Replies,
        ShowcaseMessageTemplate[] Messages
    );

    internal readonly record struct GroupStyleSeed(
        uint? NameColorRgb,
        uint? AvatarColorRgb,
        GroupAvatarIcon? AvatarIcon,
        uint? AvatarIconColorRgb
    );

    internal sealed record ShowcaseMessageSeed(CapturedMessage Captured);

    internal sealed record ShowcaseData(
        string Language,
        PlayerSession Session,
        SocialSnapshot Snapshot,
        IReadOnlyList<CachedFriend> CachedFriends,
        ChannelInfo FreeCompany,
        IReadOnlyList<ChannelInfo> Linkshells,
        IReadOnlyList<ChannelInfo> CrossWorldLinkshells,
        IReadOnlyList<StaticGroup> Statics,
        IReadOnlyDictionary<ConversationKey, string> Notes,
        IReadOnlyDictionary<ulong, IReadOnlyList<string>> FriendTags,
        IReadOnlyDictionary<ulong, uint> FriendColors,
        IReadOnlyDictionary<ConversationKey, GroupStyleSeed> GroupStyles,
        IReadOnlyList<PinKey> Pinned,
        IReadOnlyList<ConversationKey> Hidden,
        IReadOnlyList<ShowcaseMessageSeed> Messages,
        IReadOnlyDictionary<(ConversationKey Key, string Body), string> PresetTranslations,
        IReadOnlyDictionary<ConversationKey, string> ConversationLanguages,
        IReadOnlyDictionary<ConversationKey, SixLangText[]> RepliesByConversation,
        SixLangText[] DefaultReplies
    );
}
#endif
