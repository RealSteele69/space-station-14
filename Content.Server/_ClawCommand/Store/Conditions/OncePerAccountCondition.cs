// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Store;

namespace Content.Server._ClawCommand.Store.Conditions;

/// <summary>
/// Claw Command - a listing that one player account may buy once per round, from any store. Listings sharing a
/// <see cref="Group"/> count as one: buying one of them uses it up for the rest.
/// The round-long record is kept by <see cref="StoreAccountLimitSystem"/>, per account (not per character or per
/// uplink), so a second uplink, another character or someone else's uplink doesn't give another go.
/// </summary>
public sealed partial class OncePerAccountCondition : ListingCondition
{
    /// <summary>
    /// What is limited, e.g. "spesos". Every listing with the same group shares the one purchase.
    /// </summary>
    [DataField(required: true)]
    public string Group = string.Empty;

    public override bool Condition(ListingConditionArgs args)
    {
        return !args.EntityManager.System<StoreAccountLimitSystem>().HasBought(args.Buyer, Group);
    }
}
