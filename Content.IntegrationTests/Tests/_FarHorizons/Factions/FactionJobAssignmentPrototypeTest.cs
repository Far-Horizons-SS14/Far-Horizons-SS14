using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._FarHorizons.Factions;
using Content.Server.Access.Components;
using Content.Shared._FarHorizons.Factions;
using Content.Shared.PDA;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._FarHorizons.Factions;

[TestFixture]
public sealed class FactionJobAssignmentPrototypeTest : GameTest
{
    [Test]
    public async Task NeoSolCrewIdLoadoutsUseNeoSolPresets()
    {
        var prototypeManager = Server.ResolveDependency<IPrototypeManager>();
        var componentFactory = Server.ResolveDependency<IComponentFactory>();
        var factions = Server.ResolveDependency<IServerFactionManager>();

        await Server.WaitPost(() =>
        {
            var roleIds = prototypeManager.EnumeratePrototypes<FactionJobAssignmentPrototype>()
                .Where(assignment => assignment.Faction.Id == "FactionSyndicate")
                .Select(assignment => factions.OverrideJobLoadout(assignment))
                .ToHashSet();
            var checkedCards = 0;

            foreach (var role in prototypeManager.EnumeratePrototypes<RoleLoadoutPrototype>()
                         .Where(role => roleIds.Contains(role.ID)))
            {
                var loadouts = role.Groups
                    .SelectMany(group => prototypeManager.Index(group).Loadouts)
                    .Select(id => prototypeManager.Index(id))
                    .Where(loadout => loadout.Equipment.ContainsKey("id"));

                foreach (var loadout in loadouts)
                {
                    var cardPrototype = prototypeManager.Index(loadout.Equipment["id"]);
                    if (cardPrototype.TryComp<PdaComponent>(out var pda, componentFactory))
                    {
                        Assert.That(pda.IdCard, Is.Not.Null, loadout.ID);
                        cardPrototype = prototypeManager.Index<EntityPrototype>(pda.IdCard!);
                    }

                    Assert.That(cardPrototype.TryComp<PresetIdCardComponent>(out var preset, componentFactory), Is.True, loadout.ID);
                    Assert.That(preset!.Faction?.Id, Is.EqualTo("FactionSyndicate"), loadout.ID);
                    checkedCards++;
                }
            }

            Assert.That(checkedCards, Is.GreaterThan(0), "No NeoSol ID loadouts were checked.");
        });
    }

    [Test]
    public async Task AllJobsHaveFactionAssignments()
    {
        var server = Server;
        var prototypeManager = server.ResolveDependency<IPrototypeManager>();
        var unassignedJobs = new List<string>();

        await server.WaitPost(() =>
        {
            var assignments = prototypeManager.EnumeratePrototypes<FactionJobAssignmentPrototype>().ToList();
            foreach (var job in prototypeManager.EnumeratePrototypes<JobPrototype>())
            {
                if (!assignments.Any(assignment => assignment.Job == job.ID))
                    unassignedJobs.Add(job.ID);
            }
        });

        Assert.That(
            unassignedJobs,
            Is.Empty,
            $"Job prototypes without a faction assignment: {string.Join(", ", unassignedJobs)}");
    }
}
