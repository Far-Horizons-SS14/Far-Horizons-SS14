using Content.Shared._FarHorizons.Salvage;
using Content.Shared._FarHorizons.Salvage.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Mobs;
using Content.Shared.Random.Helpers;
using Content.Shared.Throwing;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._FarHorizons.Mobs;

public sealed partial class SharedMobSplittingSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ThrowingSystem _throw = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobSplittingComponent, MobStateChangedEvent>(OnStateChanged);
    }

    private void OnStateChanged(Entity<MobSplittingComponent> ent, ref MobStateChangedEvent args)
    {
        if (!(args.NewMobState == MobState.Dead && args.OldMobState != MobState.Dead) ||
            TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.FirePrevents &&
            TryComp<FlammableComponent>(ent, out var flammable) &&
            flammable.OnFire)
            return;
        
        ProtoId<SalvageMissionObjectivePrototype>? missionObjective = null;
        if (TryComp<SalvageMissionObjectiveTargetComponent>(ent, out var target))
            missionObjective = target.OwnedBy;

        _audio.PlayPredicted(ent.Comp.Sound, ent.Owner, ent.Owner);

        var rand = SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent));

        foreach (var (entProto, spawnCfg) in ent.Comp.SplitInto)
        {
            var spawnAmount = rand.Next(spawnCfg.Min, spawnCfg.Max + 1);

            for (var i = 0; i < spawnAmount; i++)
            {
                if (!PredictedTrySpawnNextTo(entProto, ent, out var spawned))
                    continue;
                
                if (missionObjective != null)
                    EnsureComp<SalvageMissionObjectiveTargetComponent>(spawned.Value).OwnedBy = missionObjective;
                
                var throwTarget = rand.NextAngle().ToWorldVec();

                _throw.TryThrow(spawned.Value, throwTarget);
            }
        }
    }
}