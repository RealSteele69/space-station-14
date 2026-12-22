// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.CCVar;
using Content.Shared.DetailExaminable;
using Robust.Shared.Configuration;

namespace Content.Client._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - opens the character details window when a player picks "Detail" or "NSFW Detail".
/// One window per (character, kind); picking it again brings the open one to the front.
/// </summary>
public sealed partial class CharacterDetailsSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;

    private readonly Dictionary<(EntityUid Target, bool Nsfw), CharacterDetailsWindow> _windows = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetailExaminableComponent, OpenCharacterDetailsEvent>(OnOpenDetails);
        SubscribeLocalEvent<DetailExaminableComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        foreach (var window in new List<CharacterDetailsWindow>(_windows.Values))
        {
            window.Close();
        }

        _windows.Clear();
    }

    private void OnOpenDetails(Entity<DetailExaminableComponent> ent, ref OpenCharacterDetailsEvent args)
    {
        var key = (ent.Owner, args.Nsfw);
        if (_windows.TryGetValue(key, out var existing))
        {
            existing.MoveToFront();
            return;
        }

        var comp = ent.Comp;
        var name = Name(ent);
        var imagesEnabled = _cfg.GetCVar(ClawCCVars.ReferenceImagesEnabled);

        var window = new CharacterDetailsWindow();
        if (args.Nsfw)
        {
            window.Populate(name,
                Loc.GetString("character-details-title-nsfw", ("name", name)),
                new[] { (Loc.GetString("character-details-section-sexual-interests"), comp.SexualInterests) },
                imagesEnabled ? comp.NsfwImages : Array.Empty<string>());
        }
        else
        {
            window.Populate(name,
                Loc.GetString("character-details-title", ("name", name)),
                new[]
                {
                    (Loc.GetString("character-details-section-appearance"), comp.Content),
                    (Loc.GetString("character-details-section-background"), comp.Background),
                },
                imagesEnabled ? comp.DetailImages : Array.Empty<string>());
        }

        window.OnClose += () => _windows.Remove(key);

        _windows[key] = window;
        window.OpenCentered();
    }

    private void OnShutdown(Entity<DetailExaminableComponent> ent, ref ComponentShutdown args)
    {
        // The character's description went away (deleted, identity scrambled...): close its windows.
        foreach (var nsfw in new[] { false, true })
        {
            if (_windows.TryGetValue((ent.Owner, nsfw), out var window))
                window.Close();
        }
    }
}
