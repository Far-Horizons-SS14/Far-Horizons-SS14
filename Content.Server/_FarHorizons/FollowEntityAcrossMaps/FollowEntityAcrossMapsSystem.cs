using System.Numerics;
using Content.Shared.Follower;
using Content.Shared.Follower.Components;
using Robust.Shared.Map;

namespace Content.Server._FarHorizons.FollowEntityAcrossMaps;

public sealed partial class FollowEntityAcrossMapsSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private FollowerSystem _follower = default!;

    public void SetTarget(EntityUid uid, EntityUid? target, Vector2 targetOffset = default)
    {
        var follow = EnsureComp<FollowEntityAcrossMapsComponent>(uid);
        SetTarget((uid, follow), target, targetOffset);
    }

    public void SetTarget(Entity<FollowEntityAcrossMapsComponent> ent, EntityUid? target, Vector2 targetOffset = default)
    {
        if (target is {} uid && (uid == ent.Owner || TerminatingOrDeleted(uid)))
        {
            Log.Error($"Invalid cross-map following target {ToPrettyString(uid)} for {ToPrettyString(ent)}.");
            return;
        }

        Unlink(ent);
        ent.Comp.Target = target;
        ent.Comp.TargetOffset = targetOffset;

        if (target is not {} targetUid)
            return;

        var followed = EnsureComp<FollowedAcrossMapsComponent>(targetUid);
        followed.Followers.Add(ent);
        _metadata.AddFlag(targetUid, MetaDataFlags.ExtraTransformEvents);
        QueueLocalEvent(new FollowAcrossMapsEvent(targetUid));
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<FollowEntityAcrossMapsComponent> ent, ref ComponentStartup args)
    {
        // This is for if someone uses toolshed commands to directly inject the component; otherwise it's only
        // added through SetTarget's EnsureComp.
        SetTarget(ent, ent.Comp.Target, ent.Comp.TargetOffset);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<FollowEntityAcrossMapsComponent> ent, ref ComponentShutdown args)
    {
        Unlink(ent);
    }

    private void Unlink(Entity<FollowEntityAcrossMapsComponent> ent)
    {
        if (!TryComp<FollowedAcrossMapsComponent>(ent.Comp.Target, out var followed))
            return;

        followed.Followers.Remove(ent);
        if (followed.Followers.Count == 0 && !TerminatingOrDeleted(ent.Comp.Target))
            RemComp<FollowedAcrossMapsComponent>(ent.Comp.Target.Value);
    }

    [SubscribeLocalEvent]
    private void OnTargetShutdown(Entity<FollowedAcrossMapsComponent> ent, ref ComponentShutdown args)
    {
        foreach (var follower in ent.Comp.Followers)
        {
            if (TryComp<FollowEntityAcrossMapsComponent>(follower, out var follow) && follow.Target == ent.Owner)
                follow.Target = null;
        }

        ent.Comp.Followers.Clear();
    }

    [SubscribeLocalEvent]
    private void OnTargetMapChanged(Entity<FollowedAcrossMapsComponent> ent, ref MapUidChangedEvent args)
    {
        // This gets fired in the middle of moving a grid across a map, so we can't handle the updates quite yet
        // (as not alll entities have been updated for the move, so we might be getting moved across maps anyway).
        // Instead, queue an event after the transforms finish getting updated.
        // The downside is that we can only queue broadcast events, not entity-directed events, so the handler gets weaker guarantees.
        QueueLocalEvent(new FollowAcrossMapsEvent(ent));
    }

    [SubscribeLocalEvent]
    private void OnFollowAcrossMaps(FollowAcrossMapsEvent args)
    {
        if (TerminatingOrDeleted(args.Target) ||
            !TryComp<FollowedAcrossMapsComponent>(args.Target, out var followed) ||
            !TryComp(args.Target, out TransformComponent? targetXform) ||
            targetXform.MapUid == null)
        {
            return;
        }

        foreach (var uid in followed.Followers)
        {
            if (TerminatingOrDeleted(uid) ||
                !TryComp<FollowEntityAcrossMapsComponent>(uid, out var follow) ||
                follow.Target != args.Target ||
                !TryComp(uid, out TransformComponent? xform) ||
                xform.MapUid == targetXform.MapUid)
            {
                continue;
            }

            // If the entity that we're pulling along is following an entity (in the "follow entity" ghost action sense),
            // we need to stop following it if that entity is not on the same map as our followAcrossMaps target.
            if (TryComp<FollowerComponent>(uid, out var follower))
            {
                if (!TerminatingOrDeleted(follower.Following) &&
                    TryComp(follower.Following, out TransformComponent? followedXform) &&
                    followedXform.MapUid == targetXform.MapUid)
                {
                    _transform.SetCoordinates(uid, xform, new EntityCoordinates(follower.Following, Vector2.Zero));
                    continue;
                }

                _follower.StopFollowingEntity(uid, follower.Following, deparent: false);
            }

            // If this follower would be on the wrong map, snap it to the follow target
            var coordinates = new EntityCoordinates(args.Target, follow.TargetOffset);
            _transform.SetMapCoordinates(uid, _transform.ToMapCoordinates(coordinates));
        }
    }

    private sealed class FollowAcrossMapsEvent(EntityUid target) : EntityEventArgs
    {
        public readonly EntityUid Target = target;
    }
}
