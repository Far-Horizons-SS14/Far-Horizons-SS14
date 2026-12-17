using Content.Shared.Construction;
using Content.Shared.Examine;
using Content.Shared.Nutrition.Components;
using JetBrains.Annotations;

namespace Content.Server._FarHorizons.Construction.Conditions;

[UsedImplicitly, DataDefinition]
public sealed partial class Open : IGraphCondition
{
    public bool Condition(EntityUid uid, IEntityManager entityManager)
    {
        return entityManager.TryGetComponent<OpenableComponent>(uid, out var openable) && openable.Opened;
    }

    public bool DoExamine(ExaminedEvent args)
    {
        if (Condition(args.Examined, IoCManager.Resolve<IEntityManager>()))
            return false;

        args.PushMarkup(Loc.GetString("construction-examine-condition-open"));
        return true;
    }

    public IEnumerable<ConstructionGuideEntry> GenerateGuideEntry()
    {
        yield return new ConstructionGuideEntry { Localization = "construction-step-condition-open" };
    }
}
