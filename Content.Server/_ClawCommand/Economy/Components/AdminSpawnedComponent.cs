// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Server._ClawCommand.Economy.Components;

/// <summary>
/// Spawned in through the spawn menu or the spawn command (admins, or anyone in sandbox), not found or made in the
/// round. Worth nothing at a cargo pallet and can't fulfil a bounty, like round-start stock.
/// </summary>
[RegisterComponent, Access(typeof(MaterialProvenanceSystem))]
public sealed partial class AdminSpawnedComponent : Component;
