using Content.Shared._ClawCommand.Radio;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._ClawCommand.Radio;

[UsedImplicitly]
public sealed class TunableRadioBoundUserInterface : BoundUserInterface
{
    [ViewVariables]
    private TunableRadioWindow? _window;

    public TunableRadioBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<TunableRadioWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.SetRadio(Owner);

        _window.OnMicPressed += enabled => SendMessage(new TunableRadioMicMessage(enabled));
        _window.OnSpeakerPressed += enabled => SendMessage(new TunableRadioSpeakerMessage(enabled));
        _window.OnFrequencyChosen += frequency => SendMessage(new TunableRadioFrequencyMessage(frequency));
    }
}
