using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Paper;
using Content.Shared.FixedPoint;
using Content.Shared.Implants;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Store;
using Content.Shared.Store.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

namespace Content.IntegrationTests.Tests._FarHorizons.Store;

[TestFixture]
public sealed class PsychologistRecruitmentLettersTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Connected = true,
        Dirty = true,
        DummyTicker = false,
        InLobby = true,
    };

    [Test]
    public async Task PurchaserAndOwnerCannotRecruitThemselvesButRecipientCan()
    {
        var map = await Pair.CreateTestMap();
        var sessions = await Server.AddDummySessions(2);
        await Pair.RunTicksSync(5);
        EntityUid recipientMind = default;
        await Server.WaitAssertion(() =>
        {
            var owner = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            var ownerMind = GiveMind(owner, ServerSession!, traitor: true);
            var purchaser = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            var purchaserMind = GiveMind(purchaser, sessions[0]);
            var storeUid = CreateStore(ownerMind);
            var store = SEntMan.GetComponent<StoreComponent>(storeUid);
            Buy(storeUid, purchaser, "Traitor");
            var letter = store.BoughtEntities.Single();
            var comp = SEntMan.GetComponent<AntagOnSignComponent>(letter);

            Sign(letter, purchaser);
            Sign(letter, owner);
            var replacementBody = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            SEntMan.System<SharedMindSystem>().TransferTo(ownerMind, replacementBody);
            Sign(letter, replacementBody);

            Assert.That(comp.ChargesRemaining, Is.EqualTo(1));
            Assert.That(comp.SignedEntityUids, Is.Empty);
            Assert.That(SEntMan.System<SharedRoleSystem>().MindIsAntagonist(purchaserMind), Is.False);
            Assert.That(SEntMan.EntityQuery<StoreComponent>()
                .Sum(x => x.Balance.TryGetValue("Telecrystal", out var balance) ? balance.Value : 0),
                Is.EqualTo(FixedPoint2.New(24).Value));

            var recipient = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            recipientMind = GiveMind(recipient, sessions[1]);
            Sign(letter, recipient);
            Assert.That(comp.ChargesRemaining, Is.Zero);
            Assert.That(comp.SignedEntityUids, Is.EqualTo(new[] { recipient }));
        });
        await Pair.RunTicksSync(10);
        await Server.WaitAssertion(() =>
        {
            var roles = SEntMan.System<SharedRoleSystem>();
            Assert.That(roles.MindHasRole<TraitorRoleComponent>(recipientMind), Is.True);
            Assert.That(roles.MindHasRole<ThiefRoleComponent>(recipientMind), Is.False);
        });
    }

    [Test]
    public async Task UplinkImplantsShareLetterStockAndBalance()
    {
        var map = await Pair.CreateTestMap();
        await Server.WaitAssertion(() =>
        {
            var owner = SEntMan.SpawnEntity("MobHuman", map.GridCoords);
            var mind = GiveMind(owner, ServerSession!, traitor: true);
            var storeUid = CreateStore(mind);
            var store = SEntMan.GetComponent<StoreComponent>(storeUid);
            var implants = SEntMan.System<SharedSubdermalImplantSystem>();
            var first = implants.AddImplant(owner, "UplinkImplant")!.Value;
            var second = implants.AddImplant(owner, "UplinkImplant")!.Value;
            Assert.That(SEntMan.GetComponent<RemoteStoreComponent>(first).Store, Is.EqualTo(storeUid));
            Assert.That(SEntMan.GetComponent<RemoteStoreComponent>(second).Store, Is.EqualTo(storeUid));

            Buy(first, owner, "Traitor");
            Buy(second, owner, "Traitor");
            Buy(first, owner, "Thief");
            Buy(second, owner, "Thief");
            Buy(first, owner, "Thief");

            Assert.That(store.FullListingsCatalog.Single(x => x.ID == "UplinkPsychologistTraitorLetter").PurchaseAmount,
                Is.EqualTo(1));
            Assert.That(store.FullListingsCatalog.Single(x => x.ID == "UplinkPsychologistThiefLetter").PurchaseAmount,
                Is.EqualTo(2));
            Assert.That(store.BoughtEntities, Has.Count.EqualTo(3));
            Assert.That(store.Balance["Telecrystal"], Is.EqualTo(FixedPoint2.New(16)));
        });
    }

    private EntityUid GiveMind(EntityUid body, ICommonSession session, bool traitor = false)
    {
        var minds = SEntMan.System<SharedMindSystem>();
        var mind = minds.CreateMind(session.UserId);
        minds.TransferTo(mind, body, mind: mind);
        var roles = SEntMan.System<SharedRoleSystem>();
        // Just make them all psychologists for the sake of making the test simpler
        roles.MindAddJobRole(mind, jobPrototype: "Psychologist", silent: true);
        if (traitor)
            roles.MindAddRole(mind, "MindRoleTraitor", silent: true);
        return mind;
    }

    private EntityUid CreateStore(EntityUid ownerMind)
    {
        var uid = SEntMan.SpawnEntity("StorePresetRemoteUplink", TestMap!.GridCoords);
        var store = SEntMan.GetComponent<StoreComponent>(uid);
        store.AccountOwner = ownerMind;
        store.Balance["Telecrystal"] = FixedPoint2.New(30);
        store.RequireStartingMap = false;
        return uid;
    }

    private void Buy(EntityUid store, EntityUid buyer, string antag)
    {
        var ev = new StoreBuyListingMessage($"UplinkPsychologist{antag}Letter", null) { Actor = buyer };
        SEntMan.EventBus.RaiseLocalEvent(store, ev);
    }

    private void Sign(EntityUid letter, EntityUid signer)
    {
        Assert.That(SEntMan.System<PaperSystem>().TrySign(
            (letter, SEntMan.GetComponent<PaperComponent>(letter)), signer), Is.True);
    }
}
