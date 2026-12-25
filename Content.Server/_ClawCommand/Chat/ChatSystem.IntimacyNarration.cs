// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chat;
using Content.Shared.Ghost.Components;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    /// <summary>
    ///     Claw Command - sends a finished narration line (from the intimacy panel) on the subtle channel to the
    ///     players right next to <paramref name="source"/> with line of sight. Ghosts never get it: not observers, not
    ///     admin ghosts, not ghost-hearing mobs, not a ghost standing beside them with ghost hearing toggled off. It
    ///     isn't recorded for replays either (watched as a ghost); the admin log keeps the record.
    ///     Unlike a subtle message it isn't prefixed with a name, because the line already names everyone in it.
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

            if (data.Observer || HasComp<GhostComponent>(listener))
                continue;

            if (data.Range <= WhisperClearRange && _examineSystem.InRangeUnOccluded(source, listener, WhisperClearRange))
                _chatManager.ChatMessageToOne(ChatChannel.Subtle, message, wrappedMessage, source, false, session.Channel);
        }
    }
}
