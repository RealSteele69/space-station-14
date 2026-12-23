// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Intimacy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - the intimacy panel, opened by the one looking at <see cref="BoundUserInterface.Owner"/>.
///     Closing it ends the moment for both.
/// </summary>
[UsedImplicitly]
public sealed class IntimacyBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private IntimacyWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<IntimacyWindow>();
        _window.SetPartner(Owner);

        _window.OnAct += (zone, action, firmness, intent) => SendMessage(new IntimacyActMessage(zone, action, firmness, intent));
        _window.OnProposePosition += (position, role) => SendMessage(new IntimacyProposePositionMessage(position, role));
        _window.OnProposeActivity += activity => SendMessage(new IntimacyProposeActivityMessage(activity));
        _window.OnRespond += accept => SendMessage(new IntimacyRespondMessage(accept));
        _window.OnSetPace += pace => SendMessage(new IntimacySetPaceMessage(pace));
        _window.OnStopActivity += () => SendMessage(new IntimacyStopActivityMessage());
        _window.OnLeavePosition += () => SendMessage(new IntimacyLeavePositionMessage());
        _window.OnTurnPartner += () => SendMessage(new IntimacyTurnPartnerMessage());
        _window.OnClimax += () => SendMessage(new IntimacyClimaxMessage());
        _window.OnSetStatus += (stance, mood) => SendMessage(new IntimacySetStatusMessage(stance, mood));
        _window.OnVoice += voice => SendMessage(new IntimacyVoiceMessage(voice));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        switch (message)
        {
            case IntimacyStateMessage state:
                _window?.UpdateState(state.State);
                break;
            case IntimacyLogMessage log:
                _window?.AddLog(log.Text);
                break;
        }
    }
}
