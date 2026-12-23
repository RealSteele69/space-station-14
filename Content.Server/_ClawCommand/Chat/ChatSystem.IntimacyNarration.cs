// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chat;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <summary>
    ///     Claw Command - sends a finished narration line (from the intimacy panel) on the subtle channel, to the same
    ///     people a subtle message from <paramref name="source"/> would reach: those right next to them with line of
    ///     sight, nearby ghosts and admin ghosts. Unlike a subtle message it isn't prefixed with a name, because the
    ///     line already names everyone in it.
    /// </summary>
    public void SendIntimacyNarration(EntityUid source, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        var wrappedMessage = Loc.GetString("intimacy-narration-wrap", ("message", FormattedMessage.EscapeText(message)));

        foreach (var (session, data) in GetRecipients(source, WhisperClearRange))
        {
            if (session.AttachedEntity is not { Valid: true } listener)
                continue;

            if (MessageRangeCheck(session, data, ChatTransmitRange.Normal) != MessageRangeCheckResult.Full)
                continue;

            if (data.Observer
                || data.Range <= WhisperClearRange && _examineSystem.InRangeUnOccluded(source, listener, WhisperClearRange))
            {
                _chatManager.ChatMessageToOne(ChatChannel.Subtle, message, wrappedMessage, source, false, session.Channel);
            }
        }

        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Subtle, message, wrappedMessage, GetNetEntity(source), null,
            MessageRangeHideChatForReplay(ChatTransmitRange.Normal)));
    }
}
