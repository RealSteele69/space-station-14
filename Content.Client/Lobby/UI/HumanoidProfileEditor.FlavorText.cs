using Content.Shared._ClawCommand.CCVar;
using Content.Shared.CCVar;

namespace Content.Client.Lobby.UI;

public sealed partial class HumanoidProfileEditor
{
    private bool _allowFlavorText;

    private FlavorText.FlavorText? _flavorText;

    /// <summary>
    /// Refreshes the flavor text editor status.
    /// Claw Command - the tab holds three descriptions: physical appearance, lore/personality and sexual interests.
    /// </summary>
    public void RefreshFlavorText()
    {
        // Read the CVar here so toggling it at runtime (LobbyUIController) actually takes effect.
        _allowFlavorText = _cfgManager.GetCVar(CCVars.FlavorText);

        if (_allowFlavorText)
        {
            if (_flavorText == null)
            {
                _flavorText = new FlavorText.FlavorText();
                TabContainer.AddChild(_flavorText);
                TabContainer.SetTabTitle(TabContainer.ChildCount - 1, Loc.GetString("humanoid-profile-editor-flavortext-tab"));

                _flavorText.OnFlavorTextChanged += OnFlavorTextChange;
                _flavorText.OnBackgroundChanged += OnBackgroundChange;
                _flavorText.OnSexualInterestsChanged += OnSexualInterestsChange;
                HookReferenceImages(_flavorText);

                UpdateFlavorTextEdit();
            }

            _flavorText.SetLimits(
                _cfgManager.GetCVar(CCVars.MaxFlavorTextLength),
                _cfgManager.GetCVar(ClawCCVars.MaxCharacterBackgroundLength),
                _cfgManager.GetCVar(ClawCCVars.MaxSexualInterestsLength));
            _flavorText.SetSexualInterestsVisible(_cfgManager.GetCVar(ClawCCVars.SexualInterestsEnabled));
            UpdateReferenceImageUi();
        }
        else
        {
            if (_flavorText == null)
                return;

            TabContainer.RemoveChild(_flavorText);
            _flavorText.OnFlavorTextChanged -= OnFlavorTextChange;
            _flavorText.OnBackgroundChanged -= OnBackgroundChange;
            _flavorText.OnSexualInterestsChanged -= OnSexualInterestsChange;
            _flavorText.Dispose();
            _flavorText = null;
        }
    }

    private void OnFlavorTextChange(string content)
    {
        if (Profile is null)
            return;

        Profile = Profile.WithFlavorText(content);
        SetDirty();
    }

    // Claw Command
    private void OnBackgroundChange(string content)
    {
        if (Profile is null)
            return;

        Profile = Profile.WithCharacterBackground(content);
        SetDirty();
    }

    // Claw Command
    private void OnSexualInterestsChange(string content)
    {
        if (Profile is null)
            return;

        Profile = Profile.WithSexualInterests(content);
        SetDirty();
    }

    private void UpdateFlavorTextEdit()
    {
        _flavorText?.SetTexts(
            Profile?.FlavorText ?? "",
            Profile?.CharacterBackground ?? "",
            Profile?.SexualInterests ?? "");

        RefreshReferenceImages();
    }
}
