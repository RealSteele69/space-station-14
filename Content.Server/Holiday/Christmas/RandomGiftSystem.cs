using System.Linq;
using Content.Server.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Dataset;
using Content.Server.Hands.Systems;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Whitelist;
using Robust.Server.Audio;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Holiday.Christmas;

/// <summary>
/// This handles granting players their gift.
/// </summary>
public sealed partial class RandomGiftSystem : EntitySystem
{
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private EntityWhitelistSystem _whitelistSystem = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<string> _possibleGiftsSafe = new();
    private readonly List<string> _possibleGiftsUnsafe = new();

    // ClawCommand - food, drinks and clothes outnumber everything else several times over, so the special ones (hard
    // to make, rare, or not on the loadout menu) get their own pools and a fixed share of the gifts; the ordinary ones
    // and plain filler (single cards, dice, seeds, tiles...) are left out. Both lists are written by
    // Tools/generate_present_tables.py into Resources/Prototypes/_ClawCommand/Seasonal/present_gift_tables.yml.
    private static readonly ProtoId<DatasetPrototype> SpecialGoodsDataset = "PresentGiftSpecialGoods";
    private static readonly ProtoId<DatasetPrototype> LeftOutDataset = "PresentGiftLeftOut";
    private const float SpecialGoodsChance = 0.3f;
    private readonly List<string> _goodsSafe = new();
    private readonly List<string> _goodsUnsafe = new();

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        SubscribeLocalEvent<RandomGiftComponent, MapInitEvent>(OnGiftMapInit);
        SubscribeLocalEvent<RandomGiftComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<RandomGiftComponent, ExaminedEvent>(OnExamined);
        BuildIndex();
    }

    private void OnExamined(EntityUid uid, RandomGiftComponent component, ExaminedEvent args)
    {
        if (_whitelistSystem.IsWhitelistFail(component.ContentsViewers, args.Examiner) || component.SelectedEntity is null)
            return;

        var name = ProtoMan.Index<EntityPrototype>(component.SelectedEntity).Name;
        args.PushText(Loc.GetString("gift-packin-contains", ("name", name)));
    }

    private void OnUseInHand(EntityUid uid, RandomGiftComponent component, UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (component.SelectedEntity is null)
            return;

        var coords = Transform(args.User).Coordinates;
        var handsEnt = Spawn(component.SelectedEntity, coords);
        _adminLogger.Add(LogType.EntitySpawn, LogImpact.Low, $"{ToPrettyString(args.User)} used {ToPrettyString(uid)} which spawned {ToPrettyString(handsEnt)}");
        Spawn(component.Wrapper, coords);

        _audio.PlayPvs(component.Sound, args.User);

        // Don't delete the entity in the event bus, so we queue it for deletion.
        // We need the free hand for the new item, so we send it to nullspace.
        _transform.DetachEntity(uid, Transform(uid));
        QueueDel(uid);

        _hands.PickupOrDrop(args.User, handsEnt);

        args.Handled = true;
    }

    private void OnGiftMapInit(EntityUid uid, RandomGiftComponent component, MapInitEvent args)
    {
        // ClawCommand - special food, drinks and clothes some of the time, anything else the rest.
        component.SelectedEntity = component.InsaneMode
            ? PickGift(_goodsUnsafe, _possibleGiftsUnsafe)
            : PickGift(_goodsSafe, _possibleGiftsSafe);
    }

    // ClawCommand
    private string? PickGift(List<string> goods, List<string> other)
    {
        if (goods.Count > 0 && (other.Count == 0 || _random.Prob(SpecialGoodsChance)))
            return _random.Pick(goods);

        return other.Count > 0 ? _random.Pick(other) : null;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs obj)
    {
        if (obj.WasModified<EntityPrototype>() || obj.WasModified<DatasetPrototype>()) // ClawCommand - datasets too
            BuildIndex();
    }

    // ClawCommand - see BuildIndex.
    private static readonly string[] DangerousGiftComponents =
    {
        "MegafaunaAi", "Supermatter", "BlobCore", "BlobTile", "Kudzu", "TimedSpawner", "VoidPortal", "CosmicCorrupting",
    };

    // ClawCommand - imported admin grenades far stronger than their upstream versions (900-tile foam, a 60 s whitehole).
    private static readonly HashSet<string> DangerousGiftIds = new() { "UltraCleanerGrenade", "WhiteholeNDA" };

    private void BuildIndex()
    {
        _possibleGiftsSafe.Clear();
        _possibleGiftsUnsafe.Clear();
        _goodsSafe.Clear(); // ClawCommand
        _goodsUnsafe.Clear(); // ClawCommand
        var itemCompName = Factory.GetComponentName<ItemComponent>();
        var mapGridCompName = Factory.GetComponentName<MapGridComponent>();
        var physicsCompName = Factory.GetComponentName<PhysicsComponent>();
        var organCompName = Factory.GetComponentName<OrganComponent>(); // ClawCommand - no organs in presents

        // ClawCommand - see SpecialGoodsDataset.
        var specialGoods = ProtoMan.TryIndex(SpecialGoodsDataset, out var goodsSet)
            ? new HashSet<string>(goodsSet.Values)
            : new HashSet<string>();
        var leftOut = ProtoMan.TryIndex(LeftOutDataset, out var leftOutSet)
            ? new HashSet<string>(leftOutSet.Values)
            : new HashSet<string>();

        // ClawCommand - bosses, antag structures, spreaders and endless spawners are never gifts, not even "insane"
        // ones: the Santa anomaly could hand out megafauna, the supermatter or blob cores.
        var dangerous = DangerousGiftComponents.Where(name => Factory.TryGetRegistration(name, out _)).ToArray();

        foreach (var proto in ProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.Abstract || proto.HideSpawnMenu || proto.Components.ContainsKey(mapGridCompName) || !proto.Components.ContainsKey(physicsCompName))
                continue;

            if (DangerousGiftIds.Contains(proto.ID) || dangerous.Any(proto.Components.ContainsKey)) // ClawCommand
                continue;

            // ClawCommand - hearts, lungs, limbs etc. are not gifts, even in the "any item"/"any entity" presents.
            if (proto.Components.ContainsKey(organCompName))
                continue;

            // ClawCommand - ordinary food, drinks and clothes, and filler, are left out; special goods get their own pool.
            if (leftOut.Contains(proto.ID))
                continue;

            var goods = specialGoods.Contains(proto.ID);
            (goods ? _goodsUnsafe : _possibleGiftsUnsafe).Add(proto.ID);

            if (!proto.Components.ContainsKey(itemCompName))
                continue;

            (goods ? _goodsSafe : _possibleGiftsSafe).Add(proto.ID);
        }
    }
}
