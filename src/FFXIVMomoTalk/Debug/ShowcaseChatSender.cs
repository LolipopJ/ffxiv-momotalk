#if DEBUG
using FFXIVMomoTalk.Chat;

namespace FFXIVMomoTalk.Debug;

internal sealed class ShowcaseChatSender(ISocialDirectory directory, MessageStore messages, CacheStore cache)
    : IChatSender
{
    public bool TrySubmit(
        PlayerSession session,
        SendTarget target,
        string draft,
        out Task<bool> submission,
        out string error
    )
    {
        if (!ChatSender.TryBuildCommand(target, draft, out var body, out _, out error))
        {
            submission = Task.FromResult(false);
            return false;
        }

        submission = WriteSandboxMessageAsync(session, target.Key, body);
        return true;
    }

    public SendWarning? TakeWarning() => null;

    public void InvalidateConversation(PlayerSession session, ConversationKey conversation)
    {
        _ = session;
        _ = conversation;
    }

    private async Task<bool> WriteSandboxMessageAsync(PlayerSession session, ConversationKey key, string body)
    {
        var snapshot = directory.Current;
        var descriptor = ResolveDescriptor(snapshot, key);
        if (descriptor is null)
            return false;

        var captured = new CapturedMessage(
            session,
            descriptor,
            session.Player,
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Outgoing: true,
            body
        );
        await messages.RecordAsync(captured, updateDisplayName: true).ConfigureAwait(false);
        await cache.UnhideConversationAsync(session.ContentId, key).ConfigureAwait(false);
        return true;
    }

    private static ConversationDescriptor? ResolveDescriptor(SocialSnapshot snapshot, ConversationKey key)
    {
        switch (key.Kind)
        {
            case ConversationKind.Tell:
                return
                    key.TryGetTellContentId(out var cid)
                    && snapshot.Friends is not null
                    && snapshot.Friends.TryGetValue(cid, out var friend)
                    ? ConversationDescriptor.FromFriend(friend)
                    : null;
            case ConversationKind.FreeCompany:
                return snapshot.FreeCompany?.Key == key ? snapshot.FreeCompany.ToDescriptor() : null;
            case ConversationKind.Linkshell:
                return snapshot.Linkshells.Values.FirstOrDefault(item => item.Key == key)?.ToDescriptor();
            case ConversationKind.CrossWorldLinkshell:
                return snapshot.CrossWorldLinkshells.Values.FirstOrDefault(item => item.Key == key)?.ToDescriptor();
            case ConversationKind.Static:
                return snapshot.Statics is not null && snapshot.Statics.TryGetValue(key.StableKey, out var group)
                    ? group.ToDescriptor()
                    : null;
            default:
                return null;
        }
    }
}
#endif
