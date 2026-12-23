// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.Clothing.WornExamine;

/// <summary>
/// Claw Command - clothing (pins, badges, cloaks...) that adds a line to its wearer's examine text, so what it says
/// is obvious at a glance.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(WearerGetsExamineTextSystem))]
public sealed partial class WearerGetsExamineTextComponent : Component
{
    /// <summary>
    /// What kind of thing this is, e.g. "pin" or "scarf".
    /// </summary>
    [DataField("thing")]
    public LocId Category = "obvious-thing-default";

    /// <summary>
    /// Which one of its kind, e.g. "lesbian pride".
    /// </summary>
    [DataField("thingType")]
    public LocId Specifier = "obvious-type-default";

    /// <summary>
    /// The line added to the wearer's examine text.
    /// </summary>
    [DataField("examineText", required: true)]
    public LocId ExamineOnWearer = "obvious-desc-default";

    [DataField]
    public LocId PrefixExamineOnWearer = "obvious-prefix-wearing";

    /// <summary>
    /// Also shows while only carried in a pocket.
    /// </summary>
    [DataField]
    public bool PocketEvident;

    /// <summary>
    /// The item's own examine says what others will see on the wearer (and warns about contraband).
    /// </summary>
    [DataField]
    public bool WarnExamine = true;

    [DataField, AutoNetworkedField]
    public EntityUid? Wearer;
}

/// <summary>
/// Claw Command - on someone wearing <see cref="WearerGetsExamineTextComponent"/> items: which ones.
/// Their lines are built when examined, so they follow identity changes (masks, voice changers).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(WearerGetsExamineTextSystem))]
public sealed partial class WornExamineTextComponent : Component
{
    [DataField, AutoNetworkedField]
    public HashSet<EntityUid> Sources = new();
}
