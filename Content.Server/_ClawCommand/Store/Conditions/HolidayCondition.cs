// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Holiday;
using Content.Shared.Store;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Store.Conditions;

/// <summary>
/// Claw Command - only offers a store listing while one of these holidays is running (seasonal uplink items).
/// Holidays are decided at round start from the real date; with holidays disabled, the listing never shows.
/// </summary>
public sealed partial class HolidayCondition : ListingCondition
{
    [DataField(required: true)]
    public List<ProtoId<HolidayPrototype>> Holidays = new();

    public override bool Condition(ListingConditionArgs args)
    {
        var holiday = args.EntityManager.System<HolidaySystem>();
        foreach (var id in Holidays)
        {
            if (holiday.IsCurrentlyHoliday(id))
                return true;
        }

        return false;
    }
}
