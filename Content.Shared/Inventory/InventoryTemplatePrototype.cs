using System.Numerics;
using Content.Shared.Strip;
using Content.Shared.Whitelist;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared.Inventory;

[Prototype]
public sealed partial class InventoryTemplatePrototype : IPrototype, IInheritingPrototype // Claw Command - inheriting
{
    [IdDataField] public string ID { get; private set; } = string.Empty;

    // Claw Command - templates can inherit slots (e.g. the undergarment slots shared by every humanoid template).
    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<InventoryTemplatePrototype>))]
    public string[]? Parents { get; private set; }

    [NeverPushInheritance]
    [AbstractDataField]
    public bool Abstract { get; private set; }
    // Claw Command end

    [AlwaysPushInheritance] // Claw Command - a child template adds its slots to its parents' slots
    [DataField("slots")] public SlotDefinition[] Slots { get; private set; } = Array.Empty<SlotDefinition>();
}

[DataDefinition]
public sealed partial class SlotDefinition
{
    [DataField("name", required: true)] public string Name { get; private set; } = string.Empty;
    [DataField("slotTexture")] public string TextureName { get; private set; } = "pocket";
    /// <summary>
    /// The texture displayed in a slot when it has an item inside of it.
    /// </summary>
    [DataField] public string FullTextureName { get; private set; } = "SlotBackground";
    [DataField("slotFlags")] public SlotFlags SlotFlags { get; private set; } = SlotFlags.PREVENTEQUIP;
    [DataField("showInWindow")] public bool ShowInWindow { get; private set; } = true;
    [DataField("slotGroup")] public string SlotGroup { get; private set; } = "Default";
    [DataField("stripTime")] public TimeSpan StripTime { get; private set; } = TimeSpan.FromSeconds(4f);

    [DataField("uiWindowPos", required: true)]
    public Vector2i UIWindowPosition { get; private set; }

    [DataField("strippingWindowPos", required: true)]
    public Vector2i StrippingWindowPos { get; private set; }

    [DataField("dependsOn")] public string? DependsOn { get; private set; }

    [DataField("dependsOnComponents")] public ComponentRegistry? DependsOnComponents { get; private set; }

    [DataField("displayName", required: true)]
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>
    ///     Whether or not this slot will have its item hidden in the strip menu, and block interactions.
    ///     <seealso cref="SharedStrippableSystem.IsStripHidden"/>
    /// </summary>
    [DataField("stripHidden")] public bool StripHidden { get; private set; }

    // Claw Command start
    /// <summary>
    ///     If set, this slot is hidden in the strip menu (like <see cref="StripHidden"/>) while the named slot is
    ///     occupied, e.g. underwear while a jumpsuit is worn.
    /// </summary>
    [DataField] public string? HiddenBySlot { get; private set; }

    /// <summary>
    ///     With <see cref="HiddenBySlot"/>: also hide the slot while it is empty, so others can't tell whether
    ///     anything is worn there.
    /// </summary>
    [DataField] public bool HiddenWhenEmpty { get; private set; }
    // Claw Command end

    /// <summary>
    ///     Offset for the clothing sprites.
    /// </summary>
    [DataField("offset")] public Vector2 Offset { get; private set; } = Vector2.Zero;

    /// <summary>
    ///     Entity whitelist for CanEquip checks.
    /// </summary>
    [DataField("whitelist")] public EntityWhitelist? Whitelist = null;

    /// <summary>
    ///     Entity blacklist for CanEquip checks.
    /// </summary>
    [DataField("blacklist")] public EntityWhitelist? Blacklist = null;
}
