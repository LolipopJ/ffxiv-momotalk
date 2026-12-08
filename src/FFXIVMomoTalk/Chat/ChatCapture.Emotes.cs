using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class ChatCapture
{
    internal bool TryResolveObservedEmote(
        ReadOnlySeString sender,
        ReadOnlySeString message,
        string body,
        PlayerIdentity? localPlayer,
        out TellPeer peer,
        out bool outgoing
    )
    {
        if (localPlayer is null)
        {
            peer = default;
            outgoing = false;
            return false;
        }

        var senderCandidates = CollectValidPlayerLinks(sender, localPlayer);
        var messageCandidates = CollectValidPlayerLinks(message, localPlayer);
        var allCandidates = new List<TellPeer>(senderCandidates.Count + messageCandidates.Count);
        foreach (var candidate in senderCandidates)
            AddUniquePeer(allCandidates, candidate);
        foreach (var candidate in messageCandidates)
            AddUniquePeer(allCandidates, candidate);

        if (allCandidates.Count > 0)
        {
            foreach (var candidate in allCandidates)
            {
                if (
                    TryConsumeObservedLog(
                        entry =>
                            entry.Category == SystemLogCategory.StandardEmote
                            && TryResolveLocalPeerPair(
                                entry.SourcePlayer,
                                entry.TargetPlayer,
                                localPlayer,
                                out var observedPeer,
                                out _
                            )
                            && (
                                observedPeer.WorldId == 0
                                || candidate.WorldId == 0
                                || observedPeer.WorldId == candidate.WorldId
                            )
                            && SocialSnapshot.MatchesCharacterName(
                                observedPeer.Name,
                                candidate.Name,
                                allowAbbreviation: false
                            ),
                        fallbackMatch: null,
                        out var observed
                    )
                    && observed is not null
                    && TryResolveLocalPeerPair(
                        observed.SourcePlayer,
                        observed.TargetPlayer,
                        localPlayer,
                        out var matchedPeer,
                        out outgoing
                    )
                )
                {
                    peer =
                        candidate.WorldId != 0
                            ? candidate
                            : new TellPeer(candidate.Name, matchedPeer.WorldId, null, HasPlayerPayload: true);
                    return true;
                }
            }

            peer = default;
            outgoing = false;
            return false;
        }

        if (
            TryConsumeObservedLog(
                entry =>
                    entry.Category == SystemLogCategory.StandardEmote
                    && TryResolveLocalPeerPair(
                        entry.SourcePlayer,
                        entry.TargetPlayer,
                        localPlayer,
                        out var observedPeer,
                        out _
                    )
                    && BodyContainsPlayerName(body, observedPeer.Name),
                entry =>
                    entry.Category == SystemLogCategory.StandardEmote
                    && TryResolveLocalPeerPair(entry.SourcePlayer, entry.TargetPlayer, localPlayer, out _, out _),
                out var fallbackObserved
            )
            && fallbackObserved is not null
            && TryResolveLocalPeerPair(
                fallbackObserved.SourcePlayer,
                fallbackObserved.TargetPlayer,
                localPlayer,
                out var resolvedPeer,
                out outgoing
            )
        )
        {
            peer = resolvedPeer;
            return true;
        }

        peer = default;
        outgoing = false;
        return false;
    }

    private static List<TellPeer> CollectValidPlayerLinks(ReadOnlySeString seString, PlayerIdentity? localPlayer)
    {
        var candidates = new List<TellPeer>();
        foreach (var payload in seString)
        {
            if (
                payload.Type != ReadOnlySePayloadType.Macro
                || payload.MacroCode != MacroCode.Link
                || !payload.TryGetExpression(out var linkTypeExpr, out _, out var worldExpr, out _, out var nameExpr)
                || !linkTypeExpr.TryGetUInt(out var linkType)
                || linkType != (uint)LinkMacroPayloadType.Character
                || !worldExpr.TryGetUInt(out var worldId)
                || !nameExpr.TryGetString(out var nameSe)
            )
            {
                continue;
            }

            var name = nameSe.ExtractText().Trim();
            if (!IsValidGlobalPlayerName(name) || IsLocalPlayerIdentity(name, worldId, localPlayer))
                continue;

            AddUniquePeer(candidates, new TellPeer(name, worldId, null, HasPlayerPayload: true));
        }

        return candidates;
    }

    private static void AddUniquePeer(List<TellPeer> peers, TellPeer candidate)
    {
        foreach (var existing in peers)
        {
            if (
                existing.WorldId == candidate.WorldId
                && StringComparer.OrdinalIgnoreCase.Equals(existing.Name, candidate.Name)
            )
            {
                return;
            }
        }

        peers.Add(candidate);
    }

    private static bool IsLocalPlayerIdentity(string name, uint worldId, PlayerIdentity? localPlayer) =>
        localPlayer is not null
        && worldId == localPlayer.WorldId
        && StringComparer.OrdinalIgnoreCase.Equals(name, localPlayer.Name.Trim());
}
