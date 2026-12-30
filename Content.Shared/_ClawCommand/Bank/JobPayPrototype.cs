// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Bank;

/// <summary>
/// How much a job is paid into the worker's personal bank account every pay interval
/// (bank.pay_interval_minutes). Jobs without one get bank.pay_default.
/// </summary>
[Prototype]
public sealed partial class JobPayPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ProtoId<JobPrototype> Job;

    /// <summary>
    /// Money paid per pay interval.
    /// </summary>
    [DataField(required: true)]
    public int Pay;
}
