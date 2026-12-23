// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using Content.Client._ClawCommand.ReferenceImages;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.ReferenceImages;
using Robust.Client.UserInterface;

namespace Content.Client.Lobby.UI;

/// <summary>
/// Claw Command - reference image slots in the Description tab. Images belong to the saved character
/// slot and are stored by the server immediately (no Save needed); the server re-checks everything.
/// </summary>
public sealed partial class HumanoidProfileEditor
{
    private static readonly Color NoticeInfo = Color.FromHex("#9fa3ab");
    private static readonly Color NoticeWarning = Color.FromHex("#e0c050");
    private static readonly Color NoticeError = Color.FromHex("#e05050");

    private ClientReferenceImageManager? _refImages;

    private readonly string[] _imageHashes = new string[CharacterReferenceImages.SlotCount];
    private readonly bool[] _imageBusy = new bool[CharacterReferenceImages.SlotCount];
    private int _imagesUsed;
    private string? _detailImagesError;
    private string? _nsfwImagesError;

    private void HookReferenceImages(FlavorText.FlavorText control)
    {
        if (_refImages == null)
        {
            _refImages = IoCManager.Resolve<ClientReferenceImageManager>();
            _refImages.SlotStateReceived += OnReferenceSlotState;
        }

        control.OnImageUpload += OnImageUpload;
        control.OnImageRemove += OnImageRemove;
    }

    private void UnhookReferenceImages()
    {
        if (_refImages != null)
            _refImages.SlotStateReceived -= OnReferenceSlotState;

        _refImages = null;
    }

    /// <summary>
    /// Forgets the previous character's images and asks the server for this one's.
    /// </summary>
    private void RefreshReferenceImages()
    {
        Array.Fill(_imageHashes, string.Empty);
        Array.Fill(_imageBusy, false);
        _detailImagesError = null;
        _nsfwImagesError = null;

        if (_refImages != null
            && _cfgManager.GetCVar(ClawCCVars.ReferenceImagesEnabled)
            && IsCharacterSlotSaved()
            && CharacterSlot is { } slot)
        {
            _refImages.RequestSlot(slot);
        }

        UpdateReferenceImageUi();
    }

    private bool IsCharacterSlotSaved()
    {
        return CharacterSlot is { } slot && _preferencesManager.Preferences?.Characters.ContainsKey(slot) == true;
    }

    private void UpdateReferenceImageUi()
    {
        if (_flavorText == null)
            return;

        var enabled = _cfgManager.GetCVar(ClawCCVars.ReferenceImagesEnabled);
        _flavorText.SetImagesVisible(enabled);
        if (!enabled)
            return;

        var required = TimeSpan.FromMinutes(Math.Max(0, _cfgManager.GetCVar(ClawCCVars.ReferenceImagesMinPlaytimeMinutes)));
        var playtime = _requirements.FetchOverallPlaytime();
        var unlocked = playtime >= required;
        var saved = IsCharacterSlotSaved();
        var maxImages = Math.Max(0, _cfgManager.GetCVar(ClawCCVars.ReferenceImagesMaxPerPlayer));

        for (var i = 0; i < CharacterReferenceImages.SlotCount; i++)
        {
            var hash = string.IsNullOrEmpty(_imageHashes[i]) ? null : _imageHashes[i];
            // Replacing an existing image never needs more quota; a new one does.
            var canUpload = unlocked && saved && (hash != null || _imagesUsed < maxImages);
            _flavorText.SetImageState(i, hash, _imageBusy[i], canUpload);
        }

        string notice;
        Color color;
        if (!unlocked)
        {
            notice = Loc.GetString("reference-images-locked",
                ("required", FormatPlaytime(required)),
                ("current", FormatPlaytime(playtime)));
            color = NoticeWarning;
        }
        else if (!saved)
        {
            notice = Loc.GetString("reference-images-save-first");
            color = NoticeWarning;
        }
        else
        {
            // Per character: every character has its own 4 slots.
            var onThisCharacter = 0;
            foreach (var hash in _imageHashes)
            {
                if (!string.IsNullOrEmpty(hash))
                    onThisCharacter++;
            }

            notice = Loc.GetString("reference-images-usage",
                ("used", onThisCharacter),
                ("max", CharacterReferenceImages.SlotCount));
            color = NoticeInfo;
        }

        _flavorText.SetImagesNotice(false, _detailImagesError ?? notice, _detailImagesError != null ? NoticeError : color);
        _flavorText.SetImagesNotice(true, _nsfwImagesError ?? notice, _nsfwImagesError != null ? NoticeError : color);
    }

    private void OnReferenceSlotState(MsgReferenceImageSlotState msg)
    {
        if (msg.CharacterSlot != CharacterSlot)
            return;

        for (var i = 0; i < CharacterReferenceImages.SlotCount && i < msg.Hashes.Length; i++)
        {
            _imageHashes[i] = msg.Hashes[i];
        }

        _imagesUsed = msg.UsedCount;

        if (CharacterReferenceImages.IsValidSlot(msg.ResultIndex))
        {
            _imageBusy[msg.ResultIndex] = false;
            SetImageError(msg.ResultIndex, msg.Error == ReferenceImageError.None ? null : DescribeError(msg.Error));
        }

        UpdateReferenceImageUi();
    }

    private async void OnImageUpload(int index)
    {
        if (CharacterSlot is not { } slot || _refImages == null || _imageBusy[index])
            return;

        var filters = new FileDialogFilters(new FileDialogFilters.Group("png", "jpg", "jpeg", "webp"));
        await using var file = await _dialogManager.OpenFile(filters, FileAccess.Read);
        if (file == null || CharacterSlot != slot)
            return;

        _imageBusy[index] = true;
        SetImageError(index, null);
        UpdateReferenceImageUi();

        var (data, error) = await _refImages.PrepareUploadAsync(file);

        // The player switched characters while the image was being prepared.
        if (CharacterSlot != slot)
            return;

        if (data == null)
        {
            _imageBusy[index] = false;
            SetImageError(index, DescribeError(error));
            UpdateReferenceImageUi();
            return;
        }

        // Stays busy until the server answers with the new slot state.
        _refImages.Upload(slot, index, data);
    }

    private void OnImageRemove(int index)
    {
        if (CharacterSlot is not { } slot || _refImages == null || _imageBusy[index])
            return;

        _imageBusy[index] = true;
        SetImageError(index, null);
        UpdateReferenceImageUi();
        _refImages.Delete(slot, index);
    }

    private void SetImageError(int index, string? error)
    {
        if (CharacterReferenceImages.IsNsfwSlot(index))
            _nsfwImagesError = error;
        else
            _detailImagesError = error;
    }

    private string DescribeError(ReferenceImageError error)
    {
        return error switch
        {
            ReferenceImageError.Disabled => Loc.GetString("reference-image-error-disabled"),
            ReferenceImageError.NotEnoughPlaytime => Loc.GetString("reference-image-error-playtime"),
            ReferenceImageError.CharacterNotSaved => Loc.GetString("reference-images-save-first"),
            ReferenceImageError.InvalidSlot => Loc.GetString("reference-image-error-server"),
            ReferenceImageError.TooLarge => Loc.GetString("reference-image-error-too-large",
                ("file", _cfgManager.GetCVar(ClawCCVars.ReferenceImageMaxFileMb))),
            ReferenceImageError.UnsupportedFormat => Loc.GetString("reference-image-error-format"),
            ReferenceImageError.BadDimensions => Loc.GetString("reference-image-error-dimensions"),
            ReferenceImageError.RateLimited => Loc.GetString("reference-image-error-rate-limited"),
            ReferenceImageError.ServerBusy => Loc.GetString("reference-image-error-server-busy"), // Claw Command
            ReferenceImageError.Busy => Loc.GetString("reference-image-error-busy"),
            ReferenceImageError.QuotaExceeded => Loc.GetString("reference-image-error-quota",
                ("mb", Math.Max(1, _cfgManager.GetCVar(ClawCCVars.ReferenceImagesMaxStoredKbPerPlayer) / 1024))),
            _ => Loc.GetString("reference-image-error-server"),
        };
    }

    private static string FormatPlaytime(TimeSpan time)
    {
        return Loc.GetString("reference-images-playtime", ("hours", (int) time.TotalHours), ("minutes", time.Minutes));
    }
}
