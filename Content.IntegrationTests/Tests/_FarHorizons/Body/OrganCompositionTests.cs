using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Tag;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._FarHorizons.Body;

[TestFixture]
public sealed class OrganCompositionTests : GameTest
{
    private static readonly ProtoId<ReagentPrototype> Protein = "UncookedAnimalProteins";

    [Test]
    public async Task OrganCompositionMatchesType()
    {
        var prototypes = Pair.Server.ResolveDependency<IPrototypeManager>();
        var factory = Pair.Server.ResolveDependency<IComponentFactory>();
        var errors = new List<string>();
        var checkedCount = 0;

        await Pair.Server.WaitPost(() =>
        {
            foreach (var prototype in prototypes.EnumeratePrototypes<EntityPrototype>().OrderBy(p => p.ID))
            {
                if (prototype.HideSpawnMenu ||  prototype.Abstract || Pair.IsTestPrototype(prototype))
                    continue;

                if (!prototype.HasComp<OrganComponent>(factory))
                    continue;

                var parents = prototypes.EnumerateAllParents<EntityPrototype>(prototype.ID, includeSelf: true)
                    .Select(p => p.id)
                    .ToHashSet();

                checkedCount++;

                if (!prototype.TryComp<TagComponent>(out var tags, factory))
                {
                    errors.Add($"{prototype.ID}: organ prototype is missing a TagComponent.");
                    continue;
                }

                // An organ is artificial if it descends from OrganCyber or is tagged as inorganic
                var artificial = tags.Tags.Any(tag => tag == "Inorganic");
                var organic = tags.Tags.Any(tag => tag == "Organic");

                if (artificial && organic)
                {
                    errors.Add($"{prototype.ID}: organ is both artificial and organic.");
                    continue;
                }

                if (!artificial && !organic)
                {
                    errors.Add($"{prototype.ID}: organ is neither artificial nor organic.");
                    continue;
                }

                // Organic organs should contain animal protein, while artificial organs should not.

                // Direct solution
                var quantity = FixedPoint2.Zero;
                if (prototype.TryComp<SolutionComponent>(out var direct, factory))
                    quantity += direct.Solution.GetTotalPrototypeQuantity(Protein);

                // Indirect solution via SolutionManagerComponent
                if (prototype.TryComp<SolutionManagerComponent>(out var manager, factory) &&
                    manager.SolutionEnts != null)
                {
                    foreach (var solutionId in manager.SolutionEnts)
                    {
                        var solutionPrototype = prototypes.Index<EntityPrototype>(solutionId);
                        if (solutionPrototype.TryComp<SolutionComponent>(out var solution, factory))
                            quantity += solution.Solution.GetTotalPrototypeQuantity(Protein);
                    }
                }

                if (artificial && quantity != FixedPoint2.Zero)
                    errors.Add($"{prototype.ID}: artificial organ contains {quantity}u of {Protein}.");
                else if (organic && quantity <= FixedPoint2.Zero)
                    errors.Add($"{prototype.ID}: organic organ contains no {Protein}.");
            }
        });

        using (Assert.EnterMultipleScope())
        {
            Assert.That(checkedCount, Is.GreaterThan(0), "No matching organ prototypes were checked.");
            Assert.That(errors, Is.Empty, string.Join('\n', errors));
        }
    }
}
