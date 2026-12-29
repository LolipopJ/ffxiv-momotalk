using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace FFXIVMomoTalk.Chat;

internal sealed partial class DiscordSyncService
{
    public async Task<DiscordWebhookTestResult> TestWebhookAsync(
        string rawUrl,
        string testMessage,
        CancellationToken cancellationToken
    )
    {
        if (!DiscordWebhookUrlValidator.TryValidate(rawUrl, out var webhookUri, out var errorKey) || webhookUri is null)
            return new DiscordWebhookTestResult(false, null, $"ERR:INVALID|{errorKey ?? "DiscordWebhookUrlInvalid"}");

        var content = DiscordMarkdownEscaper.Escape(DiscordMarkdownEscaper.CleanGameText(testMessage));
        if (string.IsNullOrWhiteSpace(content))
            content = "FFXIV MomoTalk webhook test.";

        var payloadJson = DiscordMessageFormatter.BuildPayloadJson(
            content.Length > DiscordMessageFormatter.MaxContentLength
                ? content[..DiscordMessageFormatter.MaxContentLength]
                : content,
            username: null,
            avatarUrl: null
        );

        var safeHost = DiscordWebhookUrlValidator.FormatSafeHostSummary(webhookUri);
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token, cancellationToken);
            using var message = new HttpRequestMessage(HttpMethod.Post, webhookUri)
            {
                Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
            };

            var startedAt = Stopwatch.GetTimestamp();
            using var response = await httpClient
                .SendAsync(message, HttpCompletionOption.ResponseContentRead, linked.Token)
                .ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);
            var elapsedMs = (int)Math.Round(Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);

            if (response.IsSuccessStatusCode)
                return new DiscordWebhookTestResult(true, elapsedMs, null);

            var statusCode = (int)response.StatusCode;
            if (statusCode is >= 300 and < 400)
            {
                log.Warning(
                    "Discord webhook test blocked redirect (HTTP {StatusCode}) for {Host}.",
                    statusCode,
                    safeHost
                );
                return new DiscordWebhookTestResult(false, null, $"ERR:REDIRECT:{statusCode}");
            }

            var detail = ExtractRedactedErrorMessage(body, webhookUri.AbsoluteUri);
            log.Warning("Discord webhook test failed (HTTP {StatusCode}) for {Host}.", statusCode, safeHost);
            return new DiscordWebhookTestResult(
                false,
                null,
                detail is null ? $"ERR:HTTP:{statusCode}" : $"ERR:HTTP:{statusCode}|{detail}"
            );
        }
        catch (OperationCanceledException)
        {
            return new DiscordWebhookTestResult(false, null, "ERR:TIMEOUT");
        }
        catch (HttpRequestException exception)
        {
            log.Warning(
                "Discord webhook test network failure ({FailureType}) for {Host}.",
                exception.GetType().Name,
                safeHost
            );
            return new DiscordWebhookTestResult(false, null, "ERR:NETWORK");
        }
        catch (Exception exception)
        {
            var detail = DiscordWebhookUrlValidator.RedactAndTruncate(exception.Message, webhookUri.AbsoluteUri);
            log.Warning("Discord webhook test failed ({FailureType}) for {Host}.", exception.GetType().Name, safeHost);
            return new DiscordWebhookTestResult(false, null, detail is null ? "ERR:NETWORK" : $"ERR:NETWORK|{detail}");
        }
    }

    private void EnqueueChunks(
        PlayerSession session,
        long batchEpoch,
        ConversationKey key,
        Uri webhookUri,
        string content,
        string? username,
        string? avatarUrl,
        CancellationToken epochToken
    )
    {
        var chunks = DiscordMessageFormatter.SplitContent(content, DiscordMessageFormatter.MaxContentLength);
        if (chunks.Count == 0)
            return;

        var bucketKey = DiscordWebhookUrlValidator.BuildBucketKey(webhookUri);
        var safeHost = DiscordWebhookUrlValidator.FormatSafeHostSummary(webhookUri);
        var overflowed = false;
        var shouldLogOverflow = false;
        var droppedCount = 0;

        lock (gate)
        {
            if (
                disposed
                || !IsMasterEnabled
                || !ReferenceEquals(activeSession, session)
                || epochGeneration != batchEpoch
            )
                return;

            if (!buckets.TryGetValue(bucketKey, out var bucket) || bucket.Epoch != batchEpoch)
            {
                var channel = Channel.CreateBounded<DeliveryWorkItem>(
                    new BoundedChannelOptions(maxBucketQueueCapacity)
                    {
                        SingleReader = true,
                        SingleWriter = false,
                        FullMode = BoundedChannelFullMode.Wait,
                    }
                );
                bucket = new DeliveryBucket(bucketKey, channel, batchEpoch);
                buckets[bucketKey] = bucket;
                TrackBackgroundTask(Task.Run(() => ProcessBucketAsync(bucket, epochToken), epochToken));
            }

            foreach (var chunk in chunks)
            {
                var payloadJson = DiscordMessageFormatter.BuildPayloadJson(chunk, username, avatarUrl);
                var item = new DeliveryWorkItem(
                    session,
                    batchEpoch,
                    key,
                    webhookUri,
                    bucketKey,
                    payloadJson,
                    epochToken
                );
                if (!bucket.Channel.Writer.TryWrite(item))
                {
                    overflowed = true;
                    var status = GetOrCreateRuntimeStatusLocked(key);
                    status.DroppedCount++;
                    droppedCount = status.DroppedCount;
                    status.ErrorSummary = $"ERR:OVERFLOW:{droppedCount}";

                    var nowTick = Environment.TickCount64;
                    if (nowTick - status.LastOverflowLogTick >= 10_000)
                    {
                        status.LastOverflowLogTick = nowTick;
                        shouldLogOverflow = true;
                    }
                }
            }

            if (overflowed)
                Interlocked.Increment(ref revision);
        }

        if (shouldLogOverflow)
        {
            log.Warning(
                "Discord webhook queue overflow for {Host}; dropped message count={DroppedCount}.",
                safeHost,
                droppedCount
            );
        }
    }

    private async Task ProcessBucketAsync(DeliveryBucket bucket, CancellationToken epochToken)
    {
        try
        {
            await foreach (var item in bucket.Channel.Reader.ReadAllAsync(epochToken).ConfigureAwait(false))
            {
                if (!ShouldDeliver(item))
                    continue;

                var rateLimitDelay = await DeliverWithRetryAsync(item).ConfigureAwait(false);
                if (rateLimitDelay > TimeSpan.Zero)
                    await Task.Delay(rateLimitDelay, epochToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (epochToken.IsCancellationRequested || shutdown.IsCancellationRequested)
        {
            // Delivery cancelled by character switch, master toggle off, or plugin dispose.
        }
        finally
        {
            lock (gate)
            {
                if (buckets.TryGetValue(bucket.Key, out var current) && ReferenceEquals(current, bucket))
                    buckets.Remove(bucket.Key);
            }
        }
    }

    private bool ShouldDeliver(DeliveryWorkItem item)
    {
        lock (gate)
        {
            if (
                disposed
                || !IsMasterEnabled
                || !ReferenceEquals(activeSession, item.Session)
                || epochGeneration != item.Epoch
            )
                return false;

            if (!bindings.TryGetValue(item.Conversation, out var binding) || !binding.Enabled)
                return false;

            return DiscordWebhookUrlValidator.TryValidate(binding.WebhookUrl, out var liveUri, out _)
                && liveUri is not null
                && StringComparer.Ordinal.Equals(DiscordWebhookUrlValidator.BuildBucketKey(liveUri), item.BucketKey);
        }
    }

    private async Task<TimeSpan> DeliverWithRetryAsync(DeliveryWorkItem item)
    {
        var safeHost = DiscordWebhookUrlValidator.FormatSafeHostSummary(item.WebhookUri);
        for (var attempt = 0; attempt <= MaxRetries; attempt++)
        {
            if (!ShouldDeliver(item))
                return TimeSpan.Zero;

            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, item.WebhookUri)
                {
                    Content = new StringContent(item.PayloadJson, Encoding.UTF8, "application/json"),
                };
                using var response = await httpClient
                    .SendAsync(message, HttpCompletionOption.ResponseContentRead, item.EpochToken)
                    .ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(item.EpochToken).ConfigureAwait(false);
                var statusCode = (int)response.StatusCode;

                if (response.IsSuccessStatusCode)
                {
                    ClearRuntimeError(item.Session, item.Conversation);
                    return ParseRateLimitResetDelay(response);
                }

                if (statusCode is >= 300 and < 400)
                {
                    SetRuntimeError(item.Session, item.Conversation, $"ERR:REDIRECT:{statusCode}");
                    log.Warning(
                        "Discord webhook blocked redirect (HTTP {StatusCode}) for {Host}.",
                        statusCode,
                        safeHost
                    );
                    return TimeSpan.Zero;
                }

                if (statusCode is 401 or 404)
                {
                    var detail = ExtractRedactedErrorMessage(body, item.WebhookUri.AbsoluteUri);
                    var reason = detail is null
                        ? $"ERR:AUTOPAUSE:{statusCode}"
                        : $"ERR:AUTOPAUSE:{statusCode}|{detail}";
                    await AutoPauseBindingAsync(item.Session, item.Conversation, reason).ConfigureAwait(false);
                    log.Warning("Discord webhook auto-paused (HTTP {StatusCode}) for {Host}.", statusCode, safeHost);
                    return TimeSpan.Zero;
                }

                if (statusCode == 429)
                {
                    if (attempt < MaxRetries)
                    {
                        var delay = ParseRetryAfterDelay(response, body, attempt);
                        await Task.Delay(delay, item.EpochToken).ConfigureAwait(false);
                        continue;
                    }

                    SetRuntimeError(item.Session, item.Conversation, "ERR:RATELIMIT");
                    log.Warning("Discord webhook rate limited (HTTP 429) after retries for {Host}.", safeHost);
                    return TimeSpan.Zero;
                }

                if (statusCode >= 500)
                {
                    if (attempt < MaxRetries)
                    {
                        await Task.Delay(GetBackoffDelay(attempt), item.EpochToken).ConfigureAwait(false);
                        continue;
                    }

                    var detail = ExtractRedactedErrorMessage(body, item.WebhookUri.AbsoluteUri);
                    SetRuntimeError(
                        item.Session,
                        item.Conversation,
                        detail is null ? $"ERR:HTTP:{statusCode}" : $"ERR:HTTP:{statusCode}|{detail}"
                    );
                    log.Warning(
                        "Discord webhook failed (HTTP {StatusCode}) after retries for {Host}.",
                        statusCode,
                        safeHost
                    );
                    return TimeSpan.Zero;
                }

                var clientDetail = ExtractRedactedErrorMessage(body, item.WebhookUri.AbsoluteUri);
                SetRuntimeError(
                    item.Session,
                    item.Conversation,
                    clientDetail is null ? $"ERR:HTTP:{statusCode}" : $"ERR:HTTP:{statusCode}|{clientDetail}"
                );
                log.Warning("Discord webhook rejected message (HTTP {StatusCode}) for {Host}.", statusCode, safeHost);
                return TimeSpan.Zero;
            }
            catch (OperationCanceledException)
                when (item.EpochToken.IsCancellationRequested || shutdown.IsCancellationRequested)
            {
                return TimeSpan.Zero;
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or IOException)
            {
                if (attempt < MaxRetries)
                {
                    await Task.Delay(GetBackoffDelay(attempt), item.EpochToken).ConfigureAwait(false);
                    continue;
                }

                SetRuntimeError(item.Session, item.Conversation, "ERR:NETWORK");
                log.Warning(
                    "Discord webhook network error ({FailureType}) after retries for {Host}.",
                    exception.GetType().Name,
                    safeHost
                );
                return TimeSpan.Zero;
            }
        }

        return TimeSpan.Zero;
    }

    private async Task AutoPauseBindingAsync(PlayerSession session, ConversationKey key, string reason)
    {
        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, session))
                return;

            if (bindings.TryGetValue(key, out var existing))
                bindings[key] = existing with { Enabled = false, AutoPausedReason = reason };

            var status = GetOrCreateRuntimeStatusLocked(key);
            status.ErrorSummary = reason;
            CancelMergeBatchesLocked(key);
            Interlocked.Increment(ref revision);
        }

        try
        {
            if (!store.IsIncompatibleFor(session.ContentId))
                await store.AutoPauseAsync(session.ContentId, key, reason).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Warning("Failed to persist Discord webhook auto-pause ({FailureType}).", exception.GetType().Name);
        }
    }

    private void SetRuntimeError(PlayerSession session, ConversationKey key, string errorSummary)
    {
        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, session))
                return;

            if (!bindings.TryGetValue(key, out var binding) || !binding.Enabled)
                return;

            var status = GetOrCreateRuntimeStatusLocked(key);
            if (StringComparer.Ordinal.Equals(status.ErrorSummary, errorSummary))
                return;

            status.ErrorSummary = errorSummary;
            Interlocked.Increment(ref revision);
        }
    }

    private void ClearRuntimeError(PlayerSession session, ConversationKey key)
    {
        lock (gate)
        {
            if (disposed || !ReferenceEquals(activeSession, session))
                return;

            if (!runtimeStatuses.TryGetValue(key, out var status))
                return;

            if (status.ErrorSummary is null && status.DroppedCount == 0)
                return;

            runtimeStatuses.Remove(key);
            Interlocked.Increment(ref revision);
        }
    }

    private RuntimeStatus GetOrCreateRuntimeStatusLocked(ConversationKey key)
    {
        if (!runtimeStatuses.TryGetValue(key, out var status))
        {
            status = new RuntimeStatus();
            runtimeStatuses[key] = status;
        }

        return status;
    }

    private TimeSpan GetBackoffDelay(int attempt)
    {
        var multiplier = Math.Pow(2, attempt);
        var delayMs = Math.Min(30_000, retryBaseDelay.TotalMilliseconds * multiplier);
        return TimeSpan.FromMilliseconds(Math.Max(1, delayMs));
    }

    private TimeSpan ParseRetryAfterDelay(HttpResponseMessage response, string body, int attempt)
    {
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (
                    doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty("retry_after", out var retryEl)
                    && retryEl.ValueKind == JsonValueKind.Number
                    && retryEl.TryGetDouble(out var seconds)
                    && seconds > 0
                )
                {
                    return TimeSpan.FromSeconds(Math.Min(60, seconds));
                }
            }
            catch (JsonException) { }
        }

        if (response.Headers.RetryAfter is { } retryAfter)
        {
            if (retryAfter.Delta is { } delta && delta > TimeSpan.Zero)
                return delta > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : delta;
            if (retryAfter.Date is { } date)
            {
                var diff = date - DateTimeOffset.UtcNow;
                if (diff > TimeSpan.Zero)
                    return diff > TimeSpan.FromSeconds(60) ? TimeSpan.FromSeconds(60) : diff;
            }
        }

        var headerReset = ParseRateLimitHeaderSeconds(response, "X-RateLimit-Reset-After");
        if (headerReset > TimeSpan.Zero)
            return headerReset;

        return GetBackoffDelay(attempt);
    }

    private static TimeSpan ParseRateLimitResetDelay(HttpResponseMessage response)
    {
        if (
            response.Headers.TryGetValues("X-RateLimit-Remaining", out var remainingValues)
            && remainingValues.FirstOrDefault() is { } rawRemaining
            && int.TryParse(rawRemaining, NumberStyles.Integer, CultureInfo.InvariantCulture, out var remaining)
            && remaining <= 0
        )
        {
            return ParseRateLimitHeaderSeconds(response, "X-RateLimit-Reset-After");
        }

        return TimeSpan.Zero;
    }

    private static TimeSpan ParseRateLimitHeaderSeconds(HttpResponseMessage response, string headerName)
    {
        if (
            response.Headers.TryGetValues(headerName, out var values)
            && values.FirstOrDefault() is { } raw
            && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0
        )
        {
            return TimeSpan.FromSeconds(Math.Min(60, seconds));
        }

        return TimeSpan.Zero;
    }

    private static string? ExtractRedactedErrorMessage(string body, string webhookUrl)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        string? raw = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                    raw = msg.GetString();
                else if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
                    raw = err.GetString();
            }
        }
        catch (JsonException)
        {
            raw = body;
        }

        return DiscordWebhookUrlValidator.RedactAndTruncate(raw, webhookUrl);
    }
}
