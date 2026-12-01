#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared.Lathe;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests;

public sealed class ResearchTest : GameTest
{
    [SidedDependency(Side.Server)] private SharedLatheSystem _sLatheSystem = null!;

    [Test]
    [RunOnSide(Side.Server)]
    public async Task DisciplineValidTierPrerequisitesTest()
    {
        var allTechs = SProtoMan.EnumeratePrototypes<TechnologyPrototype>().ToList();
        var disciplines = SProtoMan.EnumeratePrototypes<TechDisciplinePrototype>().ToDictionary(p => p.ID, p => p);

        using var scope = Assert.EnterMultipleScope();

        foreach (var tech in allTechs)
        {
            var discipline = disciplines[tech.Discipline];

            // Tier 1 techs don't have prerequisites
            if (tech.Tier == 1)
                continue;

            Assert.That(tech.Tier, Is.GreaterThan(0), $"Technology {tech} has invalid tier {tech.Tier}.");
            Assert.That(discipline.TierPrerequisites.ContainsKey(tech.Tier),
                $"Discipline {discipline.ID} does not have a {nameof(TechDisciplinePrototype.TierPrerequisites)} definition for tier {tech.Tier}");
        }
    }

    [Test]
    public async Task ExperimentalTechnologiesHaveVisibleTreePositionsTest()
    {
        var pair = Pair;
        var protoManager = pair.Server.ResolveDependency<IPrototypeManager>();

        await pair.Server.WaitAssertion(() =>
        {
            var experimentalTechs = protoManager.EnumeratePrototypes<TechnologyPrototype>()
                .Where(tech => tech.Discipline == "Experimental")
                .ToList();

            Assert.That(experimentalTechs, Is.Not.Empty);
            Assert.That(experimentalTechs.All(tech => tech.Position.Y is >= 10 and <= 13), Is.True,
                "Experimental technologies should occupy their dedicated visible tree band.");
            Assert.That(experimentalTechs.Select(tech => tech.Position).Distinct().Count(),
                Is.EqualTo(experimentalTechs.Count),
                "Experimental technologies should not overlap each other.");
        });
    }

    [Test]
    public async Task ResearchTechnologiesHaveExpectedPrerequisitesTest()
    {
        var pair = Pair;
        var protoManager = pair.Server.ResolveDependency<IPrototypeManager>();
        (string Technology, string Prerequisite)[] expectedPrerequisites =
        {
            ("GravityManipulation", "MagnetsTech"),
            ("DeterrenceTechnologies", "MagnetsTech"),
            ("DeterrenceTechnologies", "PowerGeneration"),
            ("AbnormalArtifactManipulation", "BasicAnomalousResearch"),
            ("PsionicCountermeasures", "SpecialMeans"),
            ("QuantumLeaping", "BluespaceTimeManipulation"),
            ("TeleSci", "BluespaceTimeManipulation"),
            ("BluespaceTimeManipulation", "GravityManipulation"),
            ("BluespaceTimeManipulation", "AdvancedAnomalyResearch"),
            ("BluespaceStorage", "BluespaceTimeManipulation"),
        };

        await pair.Server.WaitAssertion(() =>
        {
            foreach (var (technologyId, prerequisiteId) in expectedPrerequisites)
            {
                var technology = protoManager.Index<TechnologyPrototype>(technologyId);
                Assert.That(technology.TechnologyPrerequisites.Select(prerequisite => prerequisite.Id),
                    Does.Contain(prerequisiteId),
                    $"Technology '{technologyId}' should require '{prerequisiteId}'.");
            }
        });
    }

    [Test]
    public async Task PortedTechnologiesUseTheirResearchDisciplineAndTierTest()
    {
        var pair = Pair;
        var protoManager = pair.Server.ResolveDependency<IPrototypeManager>();
        (string Technology, string Discipline, int Tier)[] expectedPlacements =
        {
            ("NightVisionTech", "Experimental", 3),
            ("RapidPartExchange", "Industrial", 2),
            ("ThermalVisionTech", "Industrial", 2),
            ("SuperParts", "Industrial", 3),
        };

        await pair.Server.WaitAssertion(() =>
        {
            foreach (var (technologyId, disciplineId, tier) in expectedPlacements)
            {
                var technology = protoManager.Index<TechnologyPrototype>(technologyId);
                Assert.That(technology.Discipline.Id, Is.EqualTo(disciplineId),
                    $"Technology '{technologyId}' should be in the '{disciplineId}' discipline.");
                Assert.That(technology.Tier, Is.EqualTo(tier),
                    $"Technology '{technologyId}' should be tier {tier}.");
            }
        });
    }

    [Test]
    [RunOnSide(Side.Server)]
    public async Task AllTechPrintableTest()
    {
        var lathes = Pair.GetPrototypesWithComponent<LatheComponent>();
        var latheTechs = new HashSet<ProtoId<LatheRecipePrototype>>();
        foreach (var (proto, latheComp) in lathes)
        {
            _sLatheSystem.AddRecipesFromPacks(latheTechs, latheComp.DynamicPacks);

            if (proto.TryComp<EmagLatheRecipesComponent>(out var emag, SEntMan.ComponentFactory))
                _sLatheSystem.AddRecipesFromPacks(latheTechs, emag.EmagDynamicPacks);
        }

        using (Assert.EnterMultipleScope())
        {
            // check that every recipe a tech adds can be made on some lathe
            var unlockedTechs = new HashSet<ProtoId<LatheRecipePrototype>>();
            foreach (var tech in SProtoMan.EnumeratePrototypes<TechnologyPrototype>())
            {
                unlockedTechs.UnionWith(tech.RecipeUnlocks);
                foreach (var recipe in tech.RecipeUnlocks)
                {
                    Assert.That(latheTechs, Does.Contain(recipe),
                        $"Recipe '{recipe}' from tech '{tech.ID}' cannot be unlocked on any lathes.");
                }
            }

            // now check that every dynamic recipe a lathe lists can be unlocked
            foreach (var recipe in latheTechs)
            {
                Assert.That(unlockedTechs, Does.Contain(recipe),
                    $"Recipe '{recipe}' is dynamic on a lathe but cannot be unlocked by research.");
            }
        }
    }
}
