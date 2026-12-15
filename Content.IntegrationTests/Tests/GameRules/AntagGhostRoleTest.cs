#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Utility;
using Content.Server.Antag;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Preferences.Managers;
using Content.Server.Station.Components;
using Content.Shared.Antag;
using Content.Shared.Players;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests.GameRules;

public sealed partial class AntagGhostRoleTest : AntagTest
{
    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        DummyTicker = false,
        Connected = true,
        Map = PoolManager.TestStation
    };

    [SidedDependency(Side.Server)] private IRobustRandom _random = default!;
    [SidedDependency(Side.Server)] private GhostRoleSystem _ghostRole = default!;
    [SidedDependency(Side.Server)] private IServerPreferencesManager _preferences = default!; // Far Horizons

    private static readonly string[] AntagGameRules = GameDataScrounger.EntitiesWithComponent("AntagSelection");

    [Test]
    [TestOf(typeof(GameTicker)), TestOf(typeof(AntagSelectionSystem)), TestOf(typeof(AntagSelectionComponent)), TestOf(typeof(GhostRoleSystem))]
    [TestCaseSource(nameof(AntagGameRules))]
    [Description($"Ensures all GameRule entities with {nameof(AntagSelectionComponent)} can properly spawn those roles and they can be taken.")]
    [RunOnSide(Side.Server)]
    public void TestAntagGhostRoles(string ruleId)
    {
        var rule = SProtoMan.Index<EntityPrototype>(ruleId);
        Assert.That(rule.TryGetComponent<AntagSelectionComponent>(out var antag, SEntMan.ComponentFactory), Is.True);

        Assert.That(STicker.StartGameRule(ruleId, out var gameRule), Is.True); // Far Horizons - actually assert that the rule started

        Dictionary<ProtoId<AntagSpecifierPrototype>, int> rules = [];

        foreach (var selector in antag!.Antags)
        {
            var specifier = SProtoMan.Index(selector.Proto);
            var count = selector.GetTargetAntagCount(_random, 1);
            // We should always spawn at least one antag if we add a GameRule
            Assert.That(count, Is.GreaterThan(0));

            if (specifier.SpawnerPrototype == null)
                continue;

            var value = rules.GetValueOrDefault(specifier);
            rules[selector.Proto] = value + count;
        }

        var roleEnumerator = SEntMan.EntityQueryEnumerator<GhostRoleAntagSpawnerComponent, GhostRoleComponent, TransformComponent>();
        while (roleEnumerator.MoveNext(out var spawner, out var role, out var xform))
        {
            // Ensure the ghost role spawner spawned correctly!
            Assert.That(spawner.Rule, Is.EqualTo(gameRule));
            Assert.That(spawner.Definition, Is.Not.Null);
            AssertGhostRoleTaken(spawner, role, xform);
            var value = rules[spawner.Definition.Value];
            rules[spawner.Definition.Value] = value - 1;
        }

        // Ensure all ghost roles spawned and were assigned!!!
        Assert.That(rules.Values, Is.All.Zero);

        // End all rules
        STicker.ClearGameRules();
        Assert.That(STicker.GetAddedGameRules(), Is.Empty);
    }

    [Test]
    [TestOf(typeof(GameTicker)), TestOf(typeof(AntagSelectionSystem)), TestOf(typeof(AntagSelectionComponent)), TestOf(typeof(GhostRoleSystem))]
    [Description("Ensures a player can take all antag ghost roles sequentially without transferring unwanted mind data.")]
    [RunOnSide(Side.Server)]
    public void TestAntagGhostRolesSequential()
    {
        // Far Horizons start
        // There's a few changes to this test overall, which boil down to two things:
        // 1. Improved test reliability - avoid starting rules on the wrong station, or with the wrong user
        // 2. Supporting downstream exclusive rules which mean that you can't just start all the rules at once and do a second pass for assignments
        // Since we want to test ghost roles, we want to explicitly exclude the default test session
        var profile = _preferences.GetPreferences(ServerSession!.UserId).Characters[0];
        _preferences.SetProfile(ServerSession.UserId, 0, profile.WithAntagPreferences([])).Wait();
        // keep a list of stations eligible for events - this is to avoid trying to schedule on e.g. nukie bases
        var stations = new HashSet<EntityUid>();
        var stationQuery = SEntMan.EntityQueryEnumerator<StationEventEligibleComponent>();
        while (stationQuery.MoveNext(out var station, out _))
        {
            stations.Add(station);
        }
        // Far Horizons end

        var mind = ServerSession!.GetMind();

        foreach (var ruleId in AntagGameRules)
        {
            // Far Horizons start - this block is largely rewritten
            var rule = SProtoMan.Index<EntityPrototype>(ruleId);
            Assert.That(rule.TryGetComponent<AntagSelectionComponent>(out var antag, SEntMan.ComponentFactory), Is.True);
            Assert.That(STicker.StartGameRule(ruleId, out var gameRule), Is.True); // Far Horizons edit - assert that the rule actually started

            // This is what WizDen had inside the parent block originally.
            var roleEnumerator = SEntMan.EntityQueryEnumerator<GhostRoleAntagSpawnerComponent, GhostRoleComponent, TransformComponent>();
            while (roleEnumerator.MoveNext(out var spawner, out var role, out var xform))
            {
                if (spawner.Rule != gameRule)
                    continue;

                AssertGhostRoleTaken(spawner, role, xform);
                var newMind = ServerSession!.GetMind();
                Assert.That(newMind, Is.Not.EqualTo(mind));
                mind = newMind;
            }
            // End of previous upstream code

            // SL and FH rules can deny one another, so end each rule before starting the next.
            STicker.ClearGameRules();
            Assert.That(STicker.GetAddedGameRules(), Is.Empty);

            // Loaded antag bases persist after their rules end; later station events must still target the test station.
            stationQuery = SEntMan.EntityQueryEnumerator<StationEventEligibleComponent>();
            while (stationQuery.MoveNext(out var eventStation, out _))
            {
                if (!stations.Contains(eventStation))
                    SEntMan.RemoveComponent<StationEventEligibleComponent>(eventStation);
            }
            // Far Horizons end
        }

        // End all rules
        STicker.ClearGameRules();
        Assert.That(STicker.GetAddedGameRules(), Is.Empty);
    }

    private void AssertGhostRoleTaken(GhostRoleAntagSpawnerComponent spawner, GhostRoleComponent role, TransformComponent xform)
    {
        // Ensure the ghost role spawner spawned correctly!
        Assert.That(spawner.Definition, Is.Not.Null);
        Assert.That(xform.MapUid, Is.Not.Null);
        Assert.That(xform.MapID, Is.Not.EqualTo(MapId.Nullspace));

        // Far Horizons start
        var antag = SProtoMan.Index(spawner.Definition);
        // If we want to take a role, we need it to be enabled on the profile.
        var profile = _preferences.GetPreferences(ServerSession!.UserId).Characters[0];
        _preferences.SetProfile(ServerSession!.UserId, 0,
            profile.WithAntagPreferences(antag!.PrefRoles.ToHashSet()).AsEnabled()).Wait();
        // Far Horizons end

        // Take the ghost role and ensure we take it!
        Assert.That(_ghostRole.Takeover(ServerSession!, role.Identifier), Is.True);
        Assert.That(ServerSession!.AttachedEntity, Is.Not.Null);
        //var antag = SProtoMan.Index(spawner.Definition); // Far Horizons - moved up
        SAssertAntagInitialized(antag, ServerSession);

        // Ensure we spawned in the correct location
        var sessionXform = SEntMan.GetComponent<TransformComponent>(ServerSession.AttachedEntity.Value);
        Assert.That(sessionXform.MapUid, Is.EqualTo(xform.MapUid));

        // We break it up like this cause otherwise it'll sometimes randomly fail
        // TODO: Engine IEquatable for EntityCoordinates
        Assert.That(sessionXform.Coordinates.EntityId, Is.EqualTo(xform.Coordinates.EntityId));

        // I will not get heisentest due to floating point errors
        Assert.That(MathHelper.CloseTo(sessionXform.Coordinates.X, xform.Coordinates.X, 0.001f), Is.True);
        Assert.That(MathHelper.CloseTo(sessionXform.Coordinates.Y, xform.Coordinates.Y, 0.001f), Is.True);
    }
}
