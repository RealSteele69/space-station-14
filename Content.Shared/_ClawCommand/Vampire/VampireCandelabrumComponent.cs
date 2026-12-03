// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Mood;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Vampire;

/// <summary>
/// A crypt fixture: while lit, it unsettles any living crew nearby who aren't bound to its owner.
/// Click it to toggle the light. It is inert until a vampire claims it by using it, so a candelabrum
/// built by ordinary crew is just decoration and never gives anyone the unease moodlet.
/// </summary>
[RegisterComponent]
public sealed partial class VampireCandelabrumComponent : Component
{
    [DataField]
    public bool Lit = true;

    [DataField]
    public float Range = 5f;

    [DataField]
    public ProtoId<MoodEffectPrototype> Moodlet = "VampireCandelabrumUnease";

    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextTick;

    /// <summary>
    /// The vampire this candelabrum is bound to. Null (or no longer a vampire) means it has no effect.
    /// </summary>
    [ViewVariables]
    public EntityUid? BoundTo;
}
