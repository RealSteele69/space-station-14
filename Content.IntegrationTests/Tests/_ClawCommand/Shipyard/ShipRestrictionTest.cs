#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Shipyard;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - player ships stay civilian: no armament or stronger-than-reinforced walls, and nothing
/// restricted kept aboard. Tools that can hit things are not weapons.
/// </summary>
[TestFixture]
public sealed class ShipRestrictionTest : GameTest
{
    private static readonly (string Id, ShipRestriction Expected)[] Cases =
    {
        ("WeaponPistolMk58", ShipRestriction.Weapon),
        ("MagazinePistol", ShipRestriction.Weapon),
        ("Spear", ShipRestriction.Weapon),
        ("PassengerIDCard", ShipRestriction.Identity),
        ("PassengerPDA", ShipRestriction.Identity),
        ("ClothingHeadsetGrey", ShipRestriction.Comms),
        ("HandHeldMassScanner", ShipRestriction.Listed),
        ("HandheldCrewMonitor", ShipRestriction.Listed),
        ("Hypospray", ShipRestriction.Medical),
        ("WallPlastitanium", ShipRestriction.StrongWall),
        ("CVWeaponTurretReaper", ShipRestriction.Armament),
        ("ShieldGenerator", ShipRestriction.Armament),
        ("L1PhalanxWeaponBoard", ShipRestriction.Armament),
        ("Telecrystal", ShipRestriction.Antag),
        ("BaseUplinkRadio", ShipRestriction.Antag),
        ("WizardsGrimoire", ShipRestriction.Antag),
        ("RitualDaggerCult", ShipRestriction.Antag),
        ("Supermatter", ShipRestriction.Hazard),
        ("SingularityGenerator", ShipRestriction.Hazard),
        ("TeslaCoil", ShipRestriction.Hazard),
        ("Handcuffs", ShipRestriction.Security),
        ("LandMineExplosive", ShipRestriction.Weapon),
        ("GrenadeFlashBang", ShipRestriction.Weapon),
        ("ThrowingStar", ShipRestriction.Weapon),
        ("MeleeDebug100", ShipRestriction.Admin),
        ("EncryptionKeyCommon", ShipRestriction.Comms),
        ("PresentRandom", ShipRestriction.Listed),
        ("CrateCoffin", ShipRestriction.Listed),
        ("AltarNanotrasen", ShipRestriction.Listed),
        ("ExplosionRune", ShipRestriction.Antag),
        ("RunedMetal", ShipRestriction.Antag),
        ("ResearchDisk", ShipRestriction.Science),
        ("TechnologyDiskT2", ShipRestriction.Science),
        ("AnomalyCorePyroclastic", ShipRestriction.Science),
        ("WeaponGrapplingGun", ShipRestriction.None),
        ("Lamp", ShipRestriction.None),
        ("BorgModuleTool", ShipRestriction.Listed),
        ("EmergencyMedipen", ShipRestriction.Medical),
        ("Brutepack", ShipRestriction.Medical),
        ("CryoPod", ShipRestriction.Medical),
        ("CloningPod", ShipRestriction.Medical),
        ("MobMedibot", ShipRestriction.Listed),
        ("MobSecurityBot", ShipRestriction.Listed),
        ("WeaponTurretSyndicate", ShipRestriction.Armament),
        ("Beaker", ShipRestriction.None),
        ("JugBicaridine", ShipRestriction.Chemical),
        ("DrinkColaCan", ShipRestriction.None),
        ("FireExtinguisher", ShipRestriction.None),
        ("AnomalyPyroclastic", ShipRestriction.Science),
        ("IngotGold", ShipRestriction.Valuable),
        ("SheetPlasma", ShipRestriction.Valuable),
        ("GoldOre", ShipRestriction.Valuable),
        ("PlasmaCanister", ShipRestriction.Valuable),
        ("PlasmaTankFilled", ShipRestriction.Valuable),
        ("OxygenTankFilled", ShipRestriction.None),
        ("SheetSteel", ShipRestriction.None),
        ("GasMinerPlasma", ShipRestriction.BannedFixture),
        ("ComputerComms", ShipRestriction.BannedFixture),
        ("ComputerCrewMonitoring", ShipRestriction.BannedFixture),
        ("ComputerSurveillanceCameraMonitor", ShipRestriction.BannedFixture),
        ("ComputerStationRecords", ShipRestriction.BannedFixture),
        ("ComputerTelevision", ShipRestriction.None),
        ("Thruster", ShipRestriction.None),
        ("Gyroscope", ShipRestriction.None),
        ("GravityGeneratorMini", ShipRestriction.None),
        ("CableApcStack", ShipRestriction.None),
        ("CommsComputerCircuitboard", ShipRestriction.Contraband),
        // Armour, tools and working gear.
        ("ClothingHeadHelmetBasic", ShipRestriction.Armor),
        ("ClothingOuterArmorBasic", ShipRestriction.Armor),
        ("ClothingOuterHardsuitEngineering", ShipRestriction.Science),
        ("Crowbar", ShipRestriction.Tool),
        ("Welder", ShipRestriction.Tool),
        ("Screwdriver", ShipRestriction.Tool),
        ("Wrench", ShipRestriction.Tool),
        ("Multitool", ShipRestriction.Tool),
        ("Wirecutter", ShipRestriction.Tool),
        ("Pickaxe", ShipRestriction.Tool),
        ("ClothingHeadHatWelding", ShipRestriction.Tool),
        ("FlashlightSeclite", ShipRestriction.Gear),
        ("FlashlightLantern", ShipRestriction.Gear),
        ("ClothingShoesBootsMag", ShipRestriction.Gear),
        ("ClothingShoesBootsSpeed", ShipRestriction.Science),
        ("JetpackBlue", ShipRestriction.Gear),
        ("ClothingHandsGlovesColorYellow", ShipRestriction.Gear),
        ("ClothingEyesHudMedical", ShipRestriction.Gear),
        ("RCD", ShipRestriction.Gear),
        ("AccessConfigurator", ShipRestriction.Gear),
        ("ClothingEyesGlassesMeson", ShipRestriction.Listed),
        // Fabricators, chemistry, mechs, science and botany.
        ("Autolathe", ShipRestriction.BannedFixture),
        ("AutolatheHyperConvection", ShipRestriction.BannedFixture),
        ("Protolathe", ShipRestriction.BannedFixture),
        ("CircuitImprinter", ShipRestriction.BannedFixture),
        ("SecurityTechFab", ShipRestriction.BannedFixture),
        ("MedicalTechFab", ShipRestriction.BannedFixture),
        ("ChemDispenser", ShipRestriction.BannedFixture),
        ("ChemMaster", ShipRestriction.BannedFixture),
        ("MechRipley", ShipRestriction.BannedFixture),
        ("VehicleTank", ShipRestriction.BannedFixture),
        ("ComputerResearchAndDevelopment", ShipRestriction.BannedFixture),
        ("ResearchAndDevelopmentServer", ShipRestriction.BannedFixture),
        ("HydroponicsTray", ShipRestriction.BannedFixture),
        ("SeedExtractor", ShipRestriction.BannedFixture),
        ("MechEquipmentGrabber", ShipRestriction.Mech),
        ("AnomalyScanner", ShipRestriction.Science),
        ("NodeScanner", ShipRestriction.Science),
        ("TomatoSeeds", ShipRestriction.Botany),
        ("PlantAnalyzer", ShipRestriction.Botany),
        ("HydroponicsToolClippers", ShipRestriction.Botany),
        // Allowed: aids, toys, drinks, everyday clothes, ordinary walls and the stations' entertainment.
        ("ToolboxMechanical", ShipRestriction.None),
        ("BikeHorn", ShipRestriction.None),
        ("RubberStampClown", ShipRestriction.None),
        ("ClothingHeadHatTophat", ShipRestriction.None),
        ("ClothingHeadHatCowboyBrown", ShipRestriction.None),
        ("ClothingUniformJumpsuitColorGrey", ShipRestriction.None),
        ("ClothingEyesGlassesSunglasses", ShipRestriction.None),
        ("ClothingNeckScarfStripedRed", ShipRestriction.None),
        ("ClothingHandsGlovesLeather", ShipRestriction.None),
        ("ClothingBackpack", ShipRestriction.None),
        ("ShipPinpointer", ShipRestriction.None),
        // Power: generators, storage and wiring are fine; the supermatter, singularity and their emitters are not.
        ("PortableGeneratorPacman", ShipRestriction.None),
        ("PortableGeneratorSuperPacman", ShipRestriction.None),
        ("PortableGeneratorJrPacman", ShipRestriction.None),
        ("PortableGeneratorPacmanMachineCircuitboard", ShipRestriction.None),
        ("GeneratorBasic", ShipRestriction.None),
        ("GeneratorWallmountBasic", ShipRestriction.None),
        ("SolarPanel", ShipRestriction.None),
        ("SolarAssembly", ShipRestriction.None),
        ("SMESBasic", ShipRestriction.None),
        ("SMESMachineCircuitboard", ShipRestriction.None),
        ("SubstationBasic", ShipRestriction.None),
        ("SubstationMachineCircuitboard", ShipRestriction.None),
        ("APCBasic", ShipRestriction.None),
        ("APCHighCapacity", ShipRestriction.None),
        ("CableApcStack", ShipRestriction.None),
        ("CableMVStack", ShipRestriction.None),
        ("CableHVStack", ShipRestriction.None),
        ("TegCenter", ShipRestriction.None),
        ("TegCirculator", ShipRestriction.None),
        ("AmeController", ShipRestriction.None),
        ("AmePartFlatpack", ShipRestriction.None),
        ("AmeJar", ShipRestriction.None),
        ("PowerCageSmall", ShipRestriction.None),
        ("RadiationCollector", ShipRestriction.None),
        ("Emitter", ShipRestriction.BannedFixture),
        ("KitchenKnife", ShipRestriction.None),
        ("Cane", ShipRestriction.None),
        ("WallReinforced", ShipRestriction.None),
        ("WallShuttle", ShipRestriction.None),
        ("WallSolid", ShipRestriction.None),
        ("WallMarble", ShipRestriction.None),
    };

    [Test]
    public async Task Classification()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var restrictions = entMan.System<ShipRestrictionSystem>();

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var (id, expected) in Cases)
                {
                    var proto = protoMan.Index<EntityPrototype>(id);
                    Assert.That(restrictions.GetRestriction(proto), Is.EqualTo(expected), id);
                }

                // What each rule catches, for reviewing by eye.
                var byRule = new Dictionary<ShipRestriction, List<string>>();
                foreach (var proto in protoMan.EnumeratePrototypes<EntityPrototype>())
                {
                    if (proto.Abstract)
                        continue;

                    var rule = restrictions.GetRestriction(proto);
                    if (rule == ShipRestriction.None)
                        continue;

                    if (!byRule.TryGetValue(rule, out var list))
                        byRule[rule] = list = new List<string>();
                    list.Add(proto.ID);
                }

                foreach (var (rule, list) in byRule)
                {
                    TestContext.Out.WriteLine($"{rule}: {list.Count}: {string.Join(", ", list.OrderBy(x => x).Take(400))}");
                }

                // Contraband: security armour and syndicate gear.
                Assert.That(restrictions.GetRestriction(protoMan.Index<EntityPrototype>("ClothingOuterArmorBasic")),
                    Is.Not.EqualTo(ShipRestriction.None));
                Assert.That(restrictions.GetRestriction(protoMan.Index<EntityPrototype>("CombatKnife")),
                    Is.Not.EqualTo(ShipRestriction.None));
            });
        });
    }

    [Test]
    public async Task EnforceCleansShip()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var restrictions = entMan.System<ShipRestrictionSystem>();
        var storage = entMan.System<SharedEntityStorageSystem>();

        await server.WaitAssertion(() =>
        {
            // The test grid is a single tile: everything goes on it.
            var coords = map.GridCoords;
            var wall = entMan.SpawnEntity("WallPlastitanium", coords);
            var turret = entMan.SpawnEntity("CVWeaponTurretReaper", coords);
            var locker = entMan.SpawnEntity("LockerSteel", coords);
            var pistol = entMan.SpawnEntity("WeaponPistolMk58", coords);
            var crowbar = entMan.SpawnEntity("Crowbar", coords);
            var horn = entMan.SpawnEntity("BikeHorn", coords);
            Assert.That(storage.Insert(pistol, locker), Is.True);
            Assert.That(storage.Insert(crowbar, locker), Is.True);

            restrictions.EnforceAll(map.Grid);

            Assert.That(entMan.Deleted(wall), Is.True, "the plastitanium wall should be replaced");
            Assert.That(entMan.Deleted(turret), Is.True, "the turret should be removed");
            Assert.That(entMan.Deleted(pistol), Is.True, "the pistol should be removed, even from a locker");
            Assert.That(entMan.Deleted(crowbar), Is.True, "tools are removed, even from a locker");
            Assert.That(entMan.Deleted(horn), Is.False, "toys stay");
            Assert.That(entMan.Deleted(locker), Is.False);

            var reinforced = 0;
            var query = entMan.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            while (query.MoveNext(out _, out var meta, out var xform))
            {
                if (meta.EntityPrototype?.ID == "WallReinforced" && xform.GridUid == map.Grid.Owner)
                    reinforced++;
            }

            Assert.That(reinforced, Is.EqualTo(1), "a reinforced wall should take the plastitanium wall's place");
        });
    }
}
