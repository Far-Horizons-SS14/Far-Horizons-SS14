using Content.Server.Antag;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules.Components;
using Content.Shared.Fax.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared._FarHorizons.Store.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Starlight.Paper;

public sealed partial class AntagOnSignSystem : EntitySystem
{

    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedMindSystem _mind = default!; // Far Horizons
    private ISawmill _sawmill = default!;


    private readonly EntProtoId _paradoxCloneRuleId = "ParadoxCloneSpawn";

    public override void Initialize()
    {
        base.Initialize();
        _sawmill = Logger.GetSawmill(this.SawmillName);
        SubscribeLocalEvent<AntagOnSignComponent, PaperSignedEvent>(OnPaperSigned, before: [typeof(ObjectiveOnSignSystem)]);
        SubscribeLocalEvent<AntagOnSignComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(EntityUid uid, AntagOnSignComponent comp, ref MapInitEvent init)
    {
        if (comp.KeepFaxable) 
            return;
        RemComp<FaxableObjectComponent>(uid); //cause this breaks shit like infinite antags
    }

    // Far Horizons start - on purchase, exclude the purchaser from being able to sign the paper and get antagged.
    [SubscribeLocalEvent]
    private void OnProductPurchased(Entity<AntagOnSignComponent> ent, ref StoreProductPurchasedEvent args)
    {
        if (!ent.Comp.ExcludePurchaser)
            return;

        if (!TryComp<ActorComponent>(args.Purchaser, out var actor))
        {
            _sawmill.Error($"Cannot exclude purchaser {ToPrettyString(args.Purchaser)} from {ToPrettyString(ent)}: no player session.");
            ent.Comp.ChargesRemaining = 0;
            return;
        }

        ent.Comp.ExcludedSignerUserIds.Add(actor.PlayerSession.UserId);
        if (_mind.TryGetMind(args.Purchaser, out var purchaserMind, out _))
            ent.Comp.ExcludedSignerMindIds.Add(purchaserMind);

        // Job-specific listings use the account owner, who may not be the person operating the uplink.
        if (args.AccountOwner is not { } owner)
            return;

        ent.Comp.ExcludedSignerMindIds.Add(owner);
        if (!TryComp<MindComponent>(owner, out var ownerMind))
            return;

        if (ownerMind.UserId is { } ownerUser)
            ent.Comp.ExcludedSignerUserIds.Add(ownerUser);
        if (ownerMind.OriginalOwnerUserId is { } originalOwner)
            ent.Comp.ExcludedSignerUserIds.Add(originalOwner);
    }
    // Far Horizons end

    private void OnPaperSigned(EntityUid uid, AntagOnSignComponent component, ref PaperSignedEvent args)
    {
        if (component.ChargesRemaining <= 0)
            return;
        var signer = args.Signer;
        if (!TryComp(signer, out ActorComponent? actor))
            return;
        // Far Horizons start - exclude the purchaser from being able to sign the paper and get antagged.
        if (component.ExcludedSignerUserIds.Contains(actor.PlayerSession.UserId)
            || (_mind.TryGetMind(signer, out var signerMind, out _)
                && component.ExcludedSignerMindIds.Contains(signerMind)))
            return;
        // Far Horizons end
        if (component.SignedEntityUids.Contains(signer))
            return;
        component.ChargesRemaining--;
        component.SignedEntityUids.Add(signer);

        if (_random.NextFloat() > component.Chance)
            return;


        var session = actor.PlayerSession;
        foreach (var antag in component.Antags)
        {
            _antag.ForceMakeAntag<GameRuleComponent>(session, antag);
        }

        if (component.ParadoxClone)
        {
            var ruleEnt = _gameTicker.AddGameRule(_paradoxCloneRuleId);

            if (!TryComp<ParadoxCloneRuleComponent>(ruleEnt, out var paradoxCloneRuleComp))
                return;

            paradoxCloneRuleComp.OriginalBody = args.Signer; // override the target player

            _gameTicker.StartGameRule(ruleEnt);
        }
    }
}
