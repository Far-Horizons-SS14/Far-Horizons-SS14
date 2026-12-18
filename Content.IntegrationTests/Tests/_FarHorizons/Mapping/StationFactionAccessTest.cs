using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Utility;
using Content.Server._FarHorizons.Factions;
using Content.Server._FarHorizons.Maps.FactionalAccess;
using Content.Server.GameTicking;
using Content.Server.Station.Components;
using Content.Server.Starlight.FactionClothingBlockerSystem;
using Content.Shared._Starlight.Access;
using Content.Shared._Starlight.Cargo.TamperSeal.Components;
using Content.Shared._Starlight.Railroading;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Emag.Components;
using Content.Shared.Maps;
using Content.Shared.Turrets;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._FarHorizons.Mapping;

[TestFixture]
public sealed partial class StationFactionAccessTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        InLobby = true,
        ServerSeed = 12345,
        ClientSeed = 12345,
    };

    // We pull access list equivalence data from this proto.
    private static readonly EntProtoId NSStationProto = new("StandardNeosolStation");

    private static IEnumerable<string> StationMaps()
        => GameDataScrounger.MapsInPool("FarHorizonsNanotrasenMapPool")
            .Concat(GameDataScrounger.MapsInPool("FarHorizonsNeoSolMapPool"))
            .Distinct()
            .Order();

    // This test has a file next to it, StationFactionAccessTest.Exceptions.cs, which lists
    // exceptions to the test. At the time of writing, they're baselines for existing issues,
    // but if you have a case where you intentionally want to have opposing-faction access on
    // a station, you'd add an exception there.
    [Test, TestCaseSource(nameof(StationMaps))]
    public async Task StationUsesItsFactionsAccess(string mapId)
    {
        var prototypes = Server.ResolveDependency<IPrototypeManager>();
        var map = prototypes.Index<GameMapPrototype>(mapId);
        var faction = map.Faction?.Id ?? "FactionNT";
        Assert.That(faction, Is.AnyOf("FactionNT", "FactionSyndicate"),
            $"{mapId} is in an NT/NS map pool but has an unexpected faction.");

        await WithStationCleanup(() =>
        {
            var components = Server.ResolveDependency<IComponentFactory>();
            var entities = Server.EntMan;
            Assert.That(Server.ResolveDependency<IServerFactionManager>().SetCurrentFaction(faction), Is.True);

            // The FactionalAccessSystem uses an equivalents list on BaseNeosolStation which maps the access
            // levels from NT to NS. We can use that (or just flip it) to determine what each faction's access
            // list is, including ones that aren't universally available in all tools, like CentCom.
            Assert.That(prototypes.Index(NSStationProto)
                .TryComp<FactionalAccessComponent>(out var equivalents, components), Is.True);

            var accessPairs = equivalents!.EquivalentAccessList;
            var opposing = faction == "FactionSyndicate"
                ? accessPairs
                : accessPairs.ToDictionary(pair => pair.Value, pair => pair.Key);

            // Round startup creates the station (and runs FactionalAccessSystem access conversions)
            // before MapInit runs. This is why the access conversions don't hit container fills and
            // spawner-marker-spawned entities.
            var grids = Server.System<GameTicker>().LoadGameMap(map, out var loadedMapId,
                    DeserializationOptions.Default with { InitializeMaps = false }, rot: Angle.Zero)
            // The BecomesStation check is here specifically because Core has a mapped wrecked shuttle
            // floating around, and FactionalAccessSystem, because it only runs on BecomesStation grids,
            // doesn't change the access on that wreck's sole APC.
                .Where(grid => entities.HasComponent<BecomesStationComponent>(grid)).ToHashSet();
            Assert.That(grids, Is.Not.Empty, $"No BecomesStation grids loaded for {mapId}.");

            var mapSystem = Server.System<SharedMapSystem>();
            Assert.That(mapSystem.IsInitialized(loadedMapId), Is.False);
            mapSystem.InitializeMap(loadedMapId);
            Assert.That(mapSystem.IsInitialized(loadedMapId), Is.True);

            // Check all entities on the station grids for opposing-faction access, and add them to a list if found.
            var transforms = Server.System<SharedTransformSystem>();
            var findings = new Dictionary<(string Prototype, string Field, string Accesses), List<string>>();
            var checkedEntities = 0;
            var query = entities.EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var metadata, out var transform))
            {
                if (transform.GridUid is not { } grid || !grids.Contains(grid))
                    continue;

                var fields = AccessFields(uid, entities, prototypes, opposing).ToArray();
                if (fields.Length == 0)
                    continue;

                checkedEntities++;
                foreach (var (field, levels) in fields)
                {
                    var invalid = UnpairedAccesses(levels, opposing).Select(level => level.Id).Order().ToArray();
                    if (invalid.Length == 0)
                        continue;

                    var key = (metadata.EntityPrototype?.ID ?? "<no prototype>", field, string.Join(",", invalid));
                    if (!findings.TryGetValue(key, out var locations))
                        findings[key] = locations = new List<string>();

                    // The records by which we enumerate these entries are printed as descriptive text for mappers
                    // so that they can find the offending entity and fix it.
                    var gridName = entities.GetComponent<MetaDataComponent>(grid).EntityName;
                    var position = transforms.GetMoverCoordinates(uid, transform).Position;
                    var tile = transforms.GetGridOrMapTilePosition(uid, transform);
                    var parent = entities.GetComponent<MetaDataComponent>(transform.ParentUid).EntityPrototype?.ID;
                    locations.Add($"{gridName}: grid-local {position}, tile {tile} " +
                                  $"(parent: {parent ?? "<no prototype>"})");
                }
            }

            Assert.That(checkedEntities, Is.GreaterThan(0), $"No access-bearing entities checked on {mapId}.");
            var exceptions = Exceptions.GetValueOrDefault(mapId) ?? Array.Empty<AccessException>();
            Assert.That(exceptions.Select(exception => exception.Key).Distinct().Count(), Is.EqualTo(exceptions.Length),
                $"Duplicate exception keys for {mapId}: {string.Join(", ", exceptions.GroupBy(exception => exception.Key).Where(group => group.Count() > 1).Select(group => group.Key))}");
            Assert.That(exceptions.All(exception => exception.Count > 0 && !string.IsNullOrWhiteSpace(exception.Reason)),
                Is.True, $"Exceptions for {mapId} need a positive count and a reason.");

            // Display all of the findings nicely, and give mappers instructions as to how to add or remove
            // exceptions as desired.
            var failures = new List<string>();
            foreach (var key in findings.Keys.Concat(exceptions.Select(exception => exception.Key)).Distinct().Order())
            {
                var locations = findings.GetValueOrDefault(key) ?? [];
                var exception = exceptions.SingleOrDefault(exception => exception.Key == key);
                if (exception != null && locations.Count == exception.Count)
                    continue;

                var suggestion = locations.Count == 0
                    ? $"Remove the exception for {key.Prototype} {key.Field}: [{key.Accesses}]."
                    : $"{(exception == null ? "Add" : "Replace the existing entry with")}:\n" +
                      $"new(\"{key.Prototype}\", \"{key.Field}\", \"{key.Accesses}\", {locations.Count}, " +
                      "\"TODO: explain why this exception is intentional\"),";
                failures.Add($"{key.Prototype} {key.Field}: [{key.Accesses}], found {locations.Count}, " +
                             $"expected {exception?.Count ?? 0}; at {string.Join("; ", locations)}\n{suggestion}");
            }

            Assert.That(failures, Is.Empty,
                $"{mapId} ({faction}) has access associated with the opposing faction that isn't accounted for " +
                $"in the exceptions list. Fix the entity/fill, update counts (remove exceptions with zero findings), " +
                $"or add a scoped exception with a reason for intentional content.\n" +
                "Exception file: " +
                $"Content.IntegrationTests/Tests/_FarHorizons/Mapping/StationFactionAccessTest.Exceptions.cs\n" +
                $"Map section: [\"{mapId}\"]\n" +
                string.Join("\n\n", failures));
        });
    }

    /// <summary>
    /// Wrap a lambda with a context to handle cleanup, because not needing a new pair cuts like half a minute off
    /// checking each station.
    /// <summary>
    private async Task WithStationCleanup(Action action)
    {
        await Server.WaitPost(() =>
        {
            var entities = Server.EntMan;
            var originalEntities = entities.GetEntities().ToHashSet();
            var factions = Server.ResolveDependency<IServerFactionManager>();
            var originalFaction = factions.GetCurrentFaction();
            try
            {
                action();
            }
            finally
            {
                // Stations and some spawned contents live in nullspace, outside the loaded map's hierarchy.
                foreach (var uid in entities.GetEntities().Where(uid => !originalEntities.Contains(uid)).ToArray())
                {
                    if (!entities.Deleted(uid))
                        entities.DeleteEntity(uid);
                }

                Assert.That(factions.SetCurrentFaction(originalFaction == null ? null : originalFaction.ID), Is.True);
            }

            Assert.That(entities.GetEntities().ToHashSet(), Is.EquivalentTo(originalEntities),
                "Station loading/cleanup must not leak entities or delete pre-existing entities from a pooled pair.");
        });
    }

    /// <summary>
    /// Given a list of access levels and the mapping of equivalence, find all levels where the counterpart isn't present.
    /// </summary>
    /// <remarks>
    /// We're checking for unpaired accesses because some objects intentionally have both NT and NS access,
    /// and we don't want to flag those every time they're used.
    /// </remarks>
    private static IEnumerable<ProtoId<AccessLevelPrototype>> UnpairedAccesses(
        IEnumerable<ProtoId<AccessLevelPrototype>> levels,
        IReadOnlyDictionary<ProtoId<AccessLevelPrototype>, ProtoId<AccessLevelPrototype>> opposing)
    {
        var tags = levels.ToHashSet();
        return tags.Where(level => opposing.TryGetValue(level, out var counterpart) && !tags.Contains(counterpart));
    }

    /// <summary>
    /// Given a list of and-ed access levels (where you need all within a group to pass) and the mapping of equivalence,
    /// find all levels where the counterpart isn't present.
    /// </summary>
    private static IEnumerable<ProtoId<AccessLevelPrototype>> UnpairedReaderAccesses(
        List<HashSet<ProtoId<AccessLevelPrototype>>> lists,
        IReadOnlyDictionary<ProtoId<AccessLevelPrototype>, ProtoId<AccessLevelPrototype>> opposing)
    {
        var own = opposing.Values.ToHashSet();
        foreach (var list in lists)
        {
            // Match whole OR alternatives before flattening; if for some reason a set requires both factions' access,
            // we'll have to adjust this, but I don't know what that'd be for.
            if (!list.Any(own.Contains) &&
                lists.Any(other => other.SetEquals(list.Select(level => opposing.GetValueOrDefault(level, level)))))
                continue;

            foreach (var level in list.Where(opposing.ContainsKey))
                yield return level;
        }
    }

    /// <summary>
    /// Get all Access-y things from a given entity
    /// </summary>
    /// <remarks>
    /// This is a lot of hard-coding in an attempt to avoid nasty reflection. It's possible that I missed something,
    /// but in a quick scan this seemed to be all of the components that cared about AccessLevels. Since we run this
    /// post-mapinit, groups are generally already expanded into levels (e.g. Access.Tags has Access.Groups data).
    /// </remarks>
    private static IEnumerable<(string Field, IEnumerable<ProtoId<AccessLevelPrototype>> Levels)> AccessFields(
        EntityUid uid, IEntityManager entities, IPrototypeManager prototypes,
        IReadOnlyDictionary<ProtoId<AccessLevelPrototype>, ProtoId<AccessLevelPrototype>> opposing)
    {
        IEnumerable<ProtoId<AccessLevelPrototype>> Groups(IEnumerable<ProtoId<AccessGroupPrototype>> groups)
            => groups.SelectMany(group => prototypes.Index(group).Tags);

        if (entities.TryGetComponent<AccessComponent>(uid, out var access))
            yield return ("Access.Tags", access.Tags);

        if (entities.TryGetComponent<AccessReaderComponent>(uid, out var reader))
        {
            // AccessListsOriginal is just tracking data.
            yield return ("AccessReader.AccessLists", UnpairedReaderAccesses(reader.AccessLists, opposing));
            yield return ("AccessReader.DenyTags", reader.DenyTags);
        }

        // Programmer UIs (ID consoles, door electronics, access overriders, and turret controllers)
        // deliberately offer both factions' groups.
        if (entities.TryGetComponent<TurretTargetSettingsComponent>(uid, out var turret))
            yield return ("TurretTargetSettings.ExemptAccessLevels", turret.ExemptAccessLevels);

        if (entities.TryGetComponent<CargoOrderConsoleComponent>(uid, out var cargo))
            yield return ("CargoOrderConsole.RemoveLimitAccess", cargo.RemoveLimitAccess);

        if (entities.TryGetComponent<ExpireIdCardComponent>(uid, out var expiry))
            yield return ("ExpireIdCard.ExpiredAccess", expiry.ExpiredAccess);

        // I don't think anyone is _likely_ to map an emag, but...
        if (entities.TryGetComponent<EmagComponent>(uid, out var emag))
            yield return ("Emag.AccessGroups", Groups(emag.AccessGroups));

        if (entities.TryGetComponent<IdClothingBlockerComponent>(uid, out var clothing) && clothing.AllowedJobs != null)
            yield return ("IdClothingBlocker.AllowedJobs", clothing.AllowedJobs);

        if (entities.TryGetComponent<AccessClothingBlockerComponent>(uid, out var blocker) && blocker.Access != null)
            yield return ("AccessClothingBlocker.Access", new ProtoId<AccessLevelPrototype>[] { blocker.Access });

        if (entities.TryGetComponent<TamperSealComponent>(uid, out var seal))
        {
            yield return ("TamperSeal.AllOf", seal.Accesses.SelectMany(pattern => pattern.AllOf ?? []));
            yield return ("TamperSeal.NoneOf", seal.Accesses.SelectMany(pattern => pattern.NoneOf ?? []));
        }

        // Added here because I saw the component has them but... this is only on the railroading
        // effect entity as far as I can tell, to make someone a criminal if they use the criminal
        // card. If this shows up in a map somehow, I'm very curious as to how.
        if (entities.TryGetComponent<RailroadModifyIdCardComponent>(uid, out var modify))
        {
            yield return ("RailroadModifyIdCard.AccessAdd", modify.AccessAdd);
            yield return ("RailroadModifyIdCard.AccessRemove", modify.AccessRemove);
        }
    }
}
