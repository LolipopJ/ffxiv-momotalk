#!/usr/bin/env dotnet
// dotnet run --file tests/TimelineAnimations.cs
#:property PublishAot=false
#:package Microsoft.Data.Sqlite@10.0.8
#:package SQLitePCLRaw.bundle_e_sqlite3@3.0.3
#:include ../src/FFXIVMomoTalk/Chat/ChatModels.cs
#:include ../src/FFXIVMomoTalk/Chat/CharacterSqliteStore.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V1ToV2.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V2ToV3.cs
#:include ../src/FFXIVMomoTalk/Migrations/Messages/V3ToV4.cs
#:include ../src/FFXIVMomoTalk/Chat/MessageStore.cs
#:include ../src/FFXIVMomoTalk/Windows/ConversationHistory.cs
#:include ../src/FFXIVMomoTalk/Windows/TimelineAnimations.cs

using FFXIVMomoTalk.Chat;
using FFXIVMomoTalk.Windows;

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var convA = ConversationKey.Tell(2);
var convB = ConversationKey.Tell(3);
var animations = new TimelineAnimations();

// First frame establishes baseline without animating
animations.BeginFrame(10.0, convA, showTyping: false, snapHideTyping: false, canAnimateIncoming: true, [], 1f);
Assert(!animations.TypingVisual.IsVisible, "Typing bubble should start hidden.");
Assert(!animations.HasActiveLayoutAnimation, "No layout animation should be active initially.");

// Typing starts -> height smoothly expands from >0 to 1 over multiple frames
animations.BeginFrame(10.016, convA, showTyping: true, snapHideTyping: false, canAnimateIncoming: true, [], 1f);
var typingStart = animations.TypingVisual;
Assert(
    typingStart.IsVisible && typingStart.HeightFactor > 0f && typingStart.HeightFactor < 0.5f,
    "Typing bubble should begin expanding smoothly instead of snapping to full height."
);
Assert(animations.HasActiveLayoutAnimation, "Layout animation should stay active while typing bubble expands.");

// Complete typing enter
var t = 10.016;
for (var i = 0; i < 20; i++)
{
    t += 0.016;
    animations.BeginFrame(t, convA, showTyping: true, snapHideTyping: false, canAnimateIncoming: true, [], 1f);
}
Assert(animations.TypingVisual.HeightFactor >= 0.999f, "Typing bubble should reach full height.");
Assert(!animations.HasActiveLayoutAnimation, "Layout animation should finish once typing bubble settles.");

// Typing stops (blur/clear) -> smooth retract instead of instant disappearance
t += 0.016;
animations.BeginFrame(t, convA, showTyping: false, snapHideTyping: false, canAnimateIncoming: true, [], 1f);
Assert(
    animations.TypingVisual.IsVisible
        && animations.TypingVisual.HeightFactor < 1f
        && animations.TypingVisual.HeightFactor > 0f,
    "Typing bubble should retract smoothly when input is cleared or unfocused."
);

// Snap hide when outgoing message arrives
t += 0.016;
animations.BeginFrame(t, convA, showTyping: false, snapHideTyping: true, canAnimateIncoming: true, [], 1f);
Assert(!animations.TypingVisual.IsVisible, "Typing bubble should hide immediately when outgoing message arrives.");

// Incoming message burst with stagger
t += 0.016;
animations.BeginFrame(t, convA, showTyping: false, snapHideTyping: false, canAnimateIncoming: true, [101, 102], 1f);
Assert(animations.HasActiveLayoutAnimation, "Incoming messages should activate layout animation.");
Assert(
    animations.TryGetMessageVisual(101, 1f, out var firstMsg)
        && firstMsg.HeightFactor > 0f
        && firstMsg.HeightFactor < 1f,
    "First incoming message should start expanding immediately."
);
Assert(
    animations.TryGetMessageVisual(102, 1f, out var secondMsg) && !secondMsg.IsVisible,
    "Second incoming message should wait for stagger delay."
);

// Switching conversation clears active animations
t += 0.016;
animations.BeginFrame(t, convB, showTyping: false, snapHideTyping: false, canAnimateIncoming: true, [201], 1f);
Assert(!animations.HasActiveLayoutAnimation, "Conversation switch should clear stale animations.");
Assert(
    !animations.TryGetMessageVisual(201, 1f, out _),
    "Messages arriving on non-continuous frame should not animate."
);

// Verify ConversationHistory tracks live incoming messages separately from initial load and outgoing messages
var directory = Directory.CreateTempSubdirectory("momotalk-anim-");
try
{
    await using var store = new MessageStore(directory.FullName);
    var owner = new PlayerSession(1, new PlayerIdentity(1, "Owner", 1, "World"));
    var peer = new PlayerIdentity(2, "Friend", 1, "World");
    var conversation = ConversationDescriptor.FromFriend(peer);

    await store.RecordAsync(new(owner, conversation, peer, 1_000, false, "Historical"));
    var history = new ConversationHistory(store, owner.ContentId, conversation.Key);
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();
    Assert(history.ArrivedIncomingIds.Count == 0, "Initial history load must not mark incoming animation IDs.");
    history.ClearScrollRequests();

    var liveIncomingId = await store.RecordAsync(new(owner, conversation, peer, 5_000, false, "Hello!"));
    history.Update();
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();
    Assert(
        history.ArrivedIncomingIds.Count == 1 && history.ArrivedIncomingIds[0] == liveIncomingId,
        "Live incoming message should be queued for pop-in animation."
    );
    Assert(!history.AddedOutgoingMessages, "Incoming message should not set AddedOutgoingMessages.");
    history.ClearScrollRequests();
    Assert(history.ArrivedIncomingIds.Count == 0, "ClearScrollRequests should clear arrived incoming IDs.");

    await store.RecordAsync(new(owner, conversation, owner.Player, 6_000, true, "Hi back!"));
    history.Update();
    await store.ReadPageAsync(owner.ContentId, conversation.Key);
    history.Update();
    Assert(history.AddedOutgoingMessages, "Outgoing message should set AddedOutgoingMessages.");
    Assert(history.ArrivedIncomingIds.Count == 0, "Outgoing message should not be queued as incoming pop-in.");
}
finally
{
    directory.Delete(recursive: true);
}

Console.WriteLine("Timeline animation and live arrival tracking checks passed.");
