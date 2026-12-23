// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared.Preferences.Loadouts;

/// <summary>
/// Claw Command - the player's customisation of a loadout's item(s): a name, an examine description and a colour
/// tint, applied when they spawn. Values come pre-validated from <see cref="RoleLoadout.SanitizeCustomization"/>.
/// </summary>
public sealed record LoadoutItemCustomization(string? Name, string? Description, Color? Color)
{
    public static LoadoutItemCustomization? From(Loadout loadout)
    {
        var color = loadout.GetCustomColor();
        if (string.IsNullOrEmpty(loadout.CustomName) && string.IsNullOrEmpty(loadout.CustomDescription) && color == null)
            return null;

        return new LoadoutItemCustomization(loadout.CustomName, loadout.CustomDescription, color);
    }
}
