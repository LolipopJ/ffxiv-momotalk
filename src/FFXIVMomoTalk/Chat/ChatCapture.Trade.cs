using System.Text;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class ChatCapture
{
    private static readonly TimeSpan TradePartnerTtl = TimeSpan.FromMinutes(10);
    private PendingTrade? activeTrade;

    internal static string? ExtractLongestLiteralAnchor(ReadOnlySeString template)
    {
        string? best = null;
        foreach (var payload in template)
        {
            if (payload.Type != ReadOnlySePayloadType.Text)
                continue;

            var text = Encoding.UTF8.GetString(payload.Body.Span).Trim();
            if (text.Length >= 2 && (best is null || text.Length > best.Length))
                best = text;
        }

        return best;
    }

    private bool TryObserveTradeLog(ILogMessage message, XivChatType logKind, uint logId, long now)
    {
        if (logKind == XivChatType.SystemError)
        {
            if (logId is 39 or 40 or 42 or 43 or 46 or 47 or 54)
            {
                lock (observedLogGate)
                    activeTrade = null;
                return true;
            }

            return false;
        }

        if (logKind != XivChatType.SystemMessage)
            return false;

        switch (logId)
        {
            case 32 or 34:
                if (TryReadPlayerEntity(message.TargetEntity, out var partner))
                {
                    lock (observedLogGate)
                        activeTrade = new PendingTrade(
                            partner,
                            Outgoing: logId == 32,
                            new TradeDetailBuffer(),
                            UpdatedAt: now
                        );
                }

                return true;

            case 33:
                if (TryReadPlayerEntity(message.TargetEntity, out var waitingPartner))
                {
                    lock (observedLogGate)
                    {
                        PruneObservedLogsLocked();
                        var outgoing =
                            activeTrade is { } existing
                            && (
                                existing.Partner.WorldId == waitingPartner.WorldId
                                || existing.Partner.WorldId == 0
                                || waitingPartner.WorldId == 0
                            )
                            && StringComparer.OrdinalIgnoreCase.Equals(existing.Partner.Name, waitingPartner.Name)
                            && existing.Outgoing;
                        activeTrade = new PendingTrade(waitingPartner, outgoing, new TradeDetailBuffer(), now);
                    }
                }

                return true;

            case 35
            or 37:
                lock (observedLogGate)
                {
                    PruneObservedLogsLocked();
                    if (activeTrade is { } existing)
                        activeTrade = existing with { Details = new TradeDetailBuffer(), UpdatedAt = now };
                }

                return true;

            case 36:
                lock (observedLogGate)
                    activeTrade = null;
                return true;

            case 10920
            or 10921
            or 10922
            or 10923:
                PendingTrade? detailTrade;
                lock (observedLogGate)
                {
                    PruneObservedLogsLocked();
                    detailTrade = activeTrade;
                    if (detailTrade is { } currentTrade)
                        activeTrade = currentTrade with { UpdatedAt = now };
                }

                if (detailTrade is { } activeDetailTrade)
                {
                    var anchor = message.GameData.ValueNullable is { } gd ? ExtractLongestLiteralAnchor(gd.Text) : null;
                    if (anchor is not null)
                    {
                        EnqueueObservedLog(
                            new ObservedLogEntry(
                                SystemLogCategory.FriendTradeDetail,
                                XivChatType.SystemMessage,
                                logId,
                                activeDetailTrade.Partner,
                                TargetPlayer: null,
                                ChannelName: null,
                                ExtraText: anchor,
                                Outgoing: activeDetailTrade.Outgoing,
                                Spec: default,
                                ObservedAt: now,
                                TradeDetails: activeDetailTrade.Details
                            )
                        );
                    }
                }

                return true;

            case 38:
                PendingTrade? completed;
                lock (observedLogGate)
                {
                    PruneObservedLogsLocked();
                    completed = activeTrade;
                    activeTrade = null;
                }

                if (completed is { } trade)
                {
                    var expectedBody = message.GameData.ValueNullable is { } gameData
                        ? ChatTextExtractor.ExtractText(gameData.Text, evaluator).Trim()
                        : null;
                    var spec = new SystemLogSpec(
                        SystemLogCategory.FriendTradeComplete,
                        ConversationKind.Tell,
                        MessageKind.System
                    );
                    EnqueueObservedLog(
                        new ObservedLogEntry(
                            SystemLogCategory.FriendTradeComplete,
                            XivChatType.SystemMessage,
                            logId,
                            trade.Partner,
                            TargetPlayer: null,
                            ChannelName: null,
                            ExtraText: string.IsNullOrEmpty(expectedBody) ? null : expectedBody,
                            Outgoing: trade.Outgoing,
                            Spec: spec,
                            ObservedAt: now,
                            TradeDetails: trade.Details
                        )
                    );
                }

                return true;

            default:
                return false;
        }
    }

    internal sealed class TradeDetailBuffer
    {
        private readonly Lock gate = new();
        private readonly List<string> received = new();
        private readonly List<string> handedOver = new();

        public void Add(bool isReceived, string line)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
                return;

            lock (gate)
            {
                if (isReceived)
                    received.Add(trimmed);
                else
                    handedOver.Add(trimmed);
            }
        }

        public string? Format()
        {
            lock (gate)
            {
                if (received.Count == 0 && handedOver.Count == 0)
                    return null;

                if (received.Count > 0 && handedOver.Count > 0)
                    return string.Join('\n', received) + "\n\n" + string.Join('\n', handedOver);

                return string.Join('\n', received.Count > 0 ? received : handedOver);
            }
        }
    }

    private readonly record struct PendingTrade(
        ObservedPlayer Partner,
        bool Outgoing,
        TradeDetailBuffer Details,
        long UpdatedAt
    );
}
