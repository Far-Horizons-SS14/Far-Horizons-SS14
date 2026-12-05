namespace Content.Server.Salvage.JobBoard;

public sealed partial class SalvageJobBoardSystem
{
    public void InitComponent(Entity<SalvageJobsDataComponent?> ent, SortedDictionary<int, SalvageRankDatum> thresholds, SalvageRankDatum maxRank)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;
        
        ent.Comp.RankThresholds = thresholds;
        ent.Comp.MaxRank = maxRank;
    }
}