using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.Access;
using Content.Shared.Clothing;
using Content.Shared.GameTicking;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;

namespace Content.Shared._FarHorizons.Factions;

public abstract partial class SharedFactionManager : ISharedFactionManager
{
    [Dependency] protected IPrototypeManager _prototypeManager = default!;
    [Dependency] protected ILocalizationManager _locMan = default!;

    public static readonly string FallbackFaction = "FactionNT";

    public event Action<ProtoId<FactionPrototype>?>? OnFactionUpdated;

    protected ProtoId<FactionPrototype>? _currentFaction;
    protected ProtoId<FactionPrototype>? _defaultFaction;
    protected List<FactionPrototype> _factions = [];
    protected List<FactionDepartmentAssignmentPrototype> _factionDepartments = [];
    protected List<FactionJobAssignmentPrototype> _factionJobs = [];

    public virtual void Init() => _prototypeManager.PrototypesReloaded += ReloadPrototypes; // We cache all faction related prototypes, we need to knw when to reload them

    public virtual void Shutdown() => _prototypeManager.PrototypesReloaded -= ReloadPrototypes;

    private void ReloadPrototypes(PrototypesReloadedEventArgs obj){

        if (!obj.WasModified<FactionPrototype>() ||
            !obj.WasModified<FactionDepartmentAssignmentPrototype>() ||
            !obj.WasModified<FactionJobAssignmentPrototype>())
            return;

        PopulateCache();
    }

    private void PopulateCache(){
        _factions = [.. _prototypeManager.EnumeratePrototypes<FactionPrototype>()
                                        .OrderBy(p => p.Weight)
                                        .ThenBy(p => p.Name)];
        
        _factionDepartments = [.. _prototypeManager.EnumeratePrototypes<FactionDepartmentAssignmentPrototype>()
                                                .OrderBy(p => p.Weight)
                                                .ThenBy(p => p.ID)];
        
        _factionJobs = [.. _prototypeManager.EnumeratePrototypes<FactionJobAssignmentPrototype>()
                                            .OrderBy(p => p.Weight)
                                            .ThenBy(p => p.ID)];

        _defaultFaction = _factions.First(p => p.Default);
    }

    protected void CallOnFactionUpdated() => OnFactionUpdated?.Invoke(_currentFaction); // This is used on both client and server

    public FactionPrototype? GetCurrentFaction() =>
        ListFactions().FirstOrDefault(p => p != null && p.ID == _currentFaction, null);
    public FactionPrototype GetDefaultFaction()
    {
        if (_defaultFaction == null)
            PopulateCache();
        return ListFactions().First(p => p.ID == _defaultFaction);
    }
    public (FactionPrototype, JobPrototype) GetDefaultWithJob()
    {
        var (faction, job) = GetDefaultIdsWithJob();
        return (_factions.First(p => p.ID == faction), _prototypeManager.Index(job));
    }
    public Color GetFactionColorOrDefault(FactionPrototype faction) =>
        TryGetFactionColor(faction, out var color) ? color : Color.White;

    public IEnumerable<FactionPrototype> ListFactions(){
        if (_factions.Count == 0)
            PopulateCache();
        return _factions;
    }
    public IEnumerable<FactionPrototype> ListPlayableFactions() => 
        ListFactions().Where(p => p.Playable);
    public IEnumerable<FactionPrototype> ListSpawnableFactions() =>
        [.. ListPlayableFactions().Where(p => !p.Major || p == _currentFaction)];
    public IEnumerable<ProtoId<FactionPrototype>> ListSpawnableFactionIDs() =>
        ListSpawnableFactions().Select(p => (ProtoId<FactionPrototype>)p.ID);
    public IEnumerable<FactionDepartmentAssignmentPrototype> ListFactionDepartments(){
        if (_factionDepartments.Count == 0)
            PopulateCache();
        return _factionDepartments;
    }
    public IEnumerable<FactionJobAssignmentPrototype> ListFactionJobs(bool showHidden = false){
        if (_factionJobs.Count == 0)
            PopulateCache();
        return showHidden ? _factionJobs : _factionJobs.Where(p => !p.Hidden);
    }
    
    public bool TryFindFaction(string search, [NotNullWhen(true)] out FactionPrototype? faction){
        var found = ListPlayableFactions().Where(p => p.ID == search || p.Name == search || p.Alias.Contains(search)).ToList();
        faction = found.Count == 0 ? null : found.First();

        return faction != null;
    }

    public string? GetMapPool() => 
        GetCurrentFaction() is not { } faction ? null : faction.MapPool;

    public string OverrideLocalizedJobName(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Name == null ?
            _prototypeManager.Index(assignment.Job).LocalizedName :
            Loc.GetString(assignment.Override.Name);

    public string OverrideLocalizedJobName((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction is null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).LocalizedName :
        OverrideLocalizedJobName(assignment!);

    public string? OverrideLocalizedJobDescription(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Description == null ?
            _prototypeManager.Index(assignment.Job).LocalizedDescription :
            Loc.GetString(assignment.Override.Description);

    public string? OverrideLocalizedJobDescription((ProtoId<FactionPrototype> faction, ProtoId<JobPrototype> job) factionJob) =>
        !TryGetJobAssignment(factionJob, out var assignment) ?
        _prototypeManager.Index(factionJob.job).LocalizedDescription :
        OverrideLocalizedJobDescription(assignment!);
    
    public string OverrideLocalizedJobSupervisors(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Supervisors == null ?
            Loc.GetString(_prototypeManager.Index(assignment.Job).Supervisors) :
            Loc.GetString(assignment.Override.Supervisors);

    public string OverrideLocalizedJobSupervisors((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction is null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ?
        Loc.GetString(_prototypeManager.Index(factionJob.job).Supervisors) :
        OverrideLocalizedJobSupervisors(assignment!);

    public ProtoId<JobIconPrototype> OverrideJobIcon(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Icon == null ?
            _prototypeManager.Index(assignment.Job).Icon :
            assignment.Override.Icon.Value;

    public ProtoId<JobIconPrototype> OverrideJobIcon((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).Icon :
        OverrideJobIcon(assignment!);

    public ProtoId<StartingGearPrototype>? OverrideJobStartingGear(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.StartingGear == null ?
            _prototypeManager.Index(assignment.Job).StartingGear :
            assignment.Override.StartingGear;
    
    public ProtoId<StartingGearPrototype>? OverrideJobStartingGear((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).StartingGear :
        OverrideJobStartingGear(assignment!);
    
    public ProtoId<RoleLoadoutPrototype> OverrideJobLoadout(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Loadout == null ?
            LoadoutSystem.GetJobPrototype(assignment.Job) :
            assignment.Override.Loadout.Value;
    
    public ProtoId<RoleLoadoutPrototype> OverrideJobLoadout((ProtoId<FactionPrototype> faction, ProtoId<JobPrototype> job) factionJob) =>
        !TryGetJobAssignment(factionJob, out var assignment) ?
        LoadoutSystem.GetJobPrototype(factionJob.job) :
        OverrideJobLoadout(assignment!);

    public EntProtoId? OverrideJobEntity(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.JobEntity == null ?
            _prototypeManager.Index(assignment.Job).JobEntity :
            assignment.Override.JobEntity;

    public EntProtoId? OverrideJobEntity((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction is null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).JobEntity :
        OverrideJobEntity(assignment!);
    
    public EntProtoId? OverrideJobPreviewEntity(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.JobPreviewEntity == null ?
            _prototypeManager.Index(assignment.Job).JobPreviewEntity :
            assignment.Override.JobPreviewEntity;

    public EntProtoId? OverrideJobPreviewEntity((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction is null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).JobPreviewEntity :
        OverrideJobPreviewEntity(assignment!);

    public IReadOnlyCollection<ProtoId<AccessLevelPrototype>>? OverrideJobAccess(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Access == null ?
            _prototypeManager.Index(assignment.Job).Access :
            assignment.Override.Access;
    
    public IReadOnlyCollection<ProtoId<AccessLevelPrototype>>? OverrideJobAccess((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).Access :
        OverrideJobAccess(assignment!);

    public IReadOnlyCollection<ProtoId<AccessGroupPrototype>>? OverrideJobAccessGroups(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.AccessGroups == null ?
            _prototypeManager.Index(assignment.Job).AccessGroups :
            assignment.Override.AccessGroups;
    
    public IReadOnlyCollection<ProtoId<AccessGroupPrototype>>? OverrideJobAccessGroups((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).AccessGroups :
        OverrideJobAccessGroups(assignment!);

    public IReadOnlyCollection<ProtoId<AccessLevelPrototype>>? OverrideJobExtendedAccess(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.ExtendedAccess == null ?
            _prototypeManager.Index(assignment.Job).ExtendedAccess :
            assignment.Override.ExtendedAccess;
    
    public IReadOnlyCollection<ProtoId<AccessLevelPrototype>>? OverrideJobExtendedAccess((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).ExtendedAccess :
        OverrideJobExtendedAccess(assignment!);

    public IReadOnlyCollection<ProtoId<AccessGroupPrototype>>? OverrideJobExtendedAccessGroups(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.ExtendedAccessGroups == null ?
            _prototypeManager.Index(assignment.Job).ExtendedAccessGroups :
            assignment.Override.ExtendedAccessGroups;
    
    public IReadOnlyCollection<ProtoId<AccessGroupPrototype>>? OverrideJobExtendedAccessGroups((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction == null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).ExtendedAccessGroups :
        OverrideJobExtendedAccessGroups(assignment!);

    public JobSpecial[] OverrideJobSpecial(FactionJobAssignmentPrototype assignment) =>
        assignment.Override == null || assignment.Override.Special == null ?
            _prototypeManager.Index(assignment.Job).Special :
            assignment.Override.Special;

    public JobSpecial[] OverrideJobSpecial((ProtoId<FactionPrototype>? faction, ProtoId<JobPrototype> job) factionJob) =>
        factionJob.faction is null || !TryGetJobAssignment((factionJob.faction.Value, factionJob.job), out var assignment) ? 
        _prototypeManager.Index(factionJob.job).Special :
        OverrideJobSpecial(assignment!);

    private (ProtoId<FactionPrototype> faction, ProtoId<JobPrototype> job) GetDefaultIdsWithJob() =>
        (GetDefaultFaction(), SharedGameTicker.FallbackOverflowJob);
    private static bool TryGetFactionColor(FactionPrototype faction, out Color color) => Color.TryParse(faction.Color, out color);
    public FactionJobAssignmentPrototype? GetJobAssignment((ProtoId<FactionPrototype> faction, ProtoId<JobPrototype> job) factionJob) =>
        ListFactionJobs().FirstOrDefault(p => p.Faction == factionJob.faction && p.Job == factionJob.job);

    public bool TryGetJobAssignment((ProtoId<FactionPrototype> faction, ProtoId<JobPrototype> job) factionJob, out FactionJobAssignmentPrototype? assignment){
        assignment = GetJobAssignment(factionJob);
        return assignment != null;
    }

    public FactionDepartmentAssignmentPrototype? GetDepartmentAssignment((ProtoId<FactionPrototype> faction, ProtoId<DepartmentPrototype> department) factionDepartment) =>
        ListFactionDepartments().FirstOrDefault(p => p.Faction == factionDepartment.faction && p.Department == factionDepartment.department);

    public bool TryGetDepartmentAssignment((ProtoId<FactionPrototype> faction, ProtoId<DepartmentPrototype> department) factionDepartment, out FactionDepartmentAssignmentPrototype? assignment){
        assignment = GetDepartmentAssignment(factionDepartment);
        return assignment != null;
    }

    public string GetAnnouncerSender(ProtoId<FactionPrototype> faction) => 
        _locMan.TryGetString($"chat-announcer-sender-{faction}", out var sender)
            ? sender
            : _locMan.GetString("chat-announcer-sender-default");
    
    public string GetAnnouncerSender()
    {
        var faction = GetCurrentFaction() ?? GetDefaultFaction();
        return GetAnnouncerSender(faction);
    }
}