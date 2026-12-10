using System.Linq;
using Content.Server.Station.Components;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Server.Station.Systems;

public sealed partial class StationJobsSystem
{
    public void AddAvailableJobs(Entity<StationJobsComponent?> target, Entity<StationJobsComponent?> source, List<ProtoId<JobPrototype>> jobs)
    {
        if (!Resolve(target, ref target.Comp) ||
            !Resolve(source, ref source.Comp))
            return;

        foreach(var job in jobs)
        {
            if (source.Comp.JobList.TryGetValue(job, out var foundJob))
                target.Comp.JobList[job] = foundJob;
            
            if (source.Comp.SetupAvailableJobs.TryGetValue(job, out var foundSetupJob))
                target.Comp.SetupAvailableJobs[job] = foundSetupJob;
        }

        target.Comp.TotalJobs = target.Comp.JobList.Values.Sum(x => x ?? 0);
        target.Comp.MidRoundTotalJobs = target.Comp.TotalJobs; // they are the same on init

        UpdateJobsAvailable();
    }

    public void RemoveAvailableJobs(Entity<StationJobsComponent?> ent, List<ProtoId<JobPrototype>> jobs)
    {
        if (!Resolve(ent, ref ent.Comp)) return;

        var roundstartSum = 0;
        var midroundSum = 0;

        foreach(var job in jobs)
        {
            if (ent.Comp.JobList.TryGetValue(job, out var oldJobs))
            {
                if (oldJobs != null)
                    midroundSum += oldJobs.Value;

                ent.Comp.JobList.Remove(job);
            }

            if (ent.Comp.SetupAvailableJobs.TryGetValue(job, out var roundstartJob))
            {
                if (roundstartJob != null)
                    roundstartSum += roundstartJob[1];

                ent.Comp.SetupAvailableJobs.Remove(job);
            }
        }
        
        ent.Comp.TotalJobs -= roundstartSum;
        ent.Comp.MidRoundTotalJobs -= midroundSum;

        if (roundstartSum > 0 || midroundSum > 0)
            UpdateJobsAvailable();
    }
}