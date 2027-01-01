// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Store.Conditions;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Store;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Store;

/// <summary>
/// Claw Command - remembers, for the whole round, which player accounts bought a once-per-account listing (see
/// <see cref="OncePerAccountCondition"/>). The record is per account, so it doesn't care which character, body or
/// uplink was used, and it only clears when the round restarts. A refund doesn't give the purchase back.
/// </summary>
public sealed partial class StoreAccountLimitSystem : EntitySystem
{
    [Dependency] private SharedMindSystem _mind = default!;

    private readonly Dictionary<string, HashSet<NetUserId>> _bought = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _bought.Clear());
    }

    /// <summary>
    /// Whether the account behind this entity (a mind, or a body with a mind or a player) already bought from this
    /// group this round.
    /// </summary>
    public bool HasBought(EntityUid entity, string group)
    {
        return TryGetAccount(entity, out var user) && _bought.TryGetValue(group, out var users) && users.Contains(user);
    }

    /// <summary>
    /// Whether a purchase of this listing may go ahead: neither the player pressing the button nor the store's owner
    /// has used up any of the listing's once-per-account groups.
    /// </summary>
    public bool CanBuy(EntityUid actor, EntityUid? owner, ListingData listing)
    {
        foreach (var group in Groups(listing))
        {
            if (HasBought(actor, group) || owner is { } o && HasBought(o, group))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Records a finished purchase for the player who made it and for the store's owner.
    /// </summary>
    public void RecordPurchase(EntityUid actor, EntityUid? owner, ListingData listing)
    {
        foreach (var group in Groups(listing))
        {
            if (!_bought.TryGetValue(group, out var users))
                _bought[group] = users = new HashSet<NetUserId>();

            if (TryGetAccount(actor, out var buyer))
                users.Add(buyer);

            if (owner is { } o && TryGetAccount(o, out var ownerUser))
                users.Add(ownerUser);
        }
    }

    private static IEnumerable<string> Groups(ListingData listing)
    {
        if (listing.Conditions == null)
            yield break;

        foreach (var condition in listing.Conditions)
        {
            if (condition is OncePerAccountCondition once && once.Group.Length > 0)
                yield return once.Group;
        }
    }

    /// <summary>
    /// The player account behind a mind, a player's body, or a body that has a mind.
    /// </summary>
    private bool TryGetAccount(EntityUid entity, out NetUserId user)
    {
        user = default;
        if (TryComp<ActorComponent>(entity, out var actor))
        {
            user = actor.PlayerSession.UserId;
            return true;
        }

        var mindComp = CompOrNull<MindComponent>(entity);
        if (mindComp == null && _mind.TryGetMind(entity, out _, out var bodyMind))
            mindComp = bodyMind;

        if ((mindComp?.UserId ?? mindComp?.OriginalOwnerUserId) is { } id)
        {
            user = id;
            return true;
        }

        return false;
    }
}
