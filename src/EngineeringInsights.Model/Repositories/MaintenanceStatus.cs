namespace EngineeringInsights.Model.Repositories;

/// <summary>
/// The three states the MVP will commit to.
/// </summary>
/// <remarks>
/// I originally had a Maintained state between Active and Dormant and dropped it: splitting one
/// commit count into three buckets needs two thresholds, and I could not defend where the second
/// one should sit. Two real states plus an honest Unknown is a simpler rule and an easier one to
/// trust. Abandoned is a genuinely different state from Dormant and needs more than a commit count,
/// so it is the first thing I would add next.
/// </remarks>
public enum MaintenanceStatus
{
    /// <summary>We could not tell. Not a verdict, and never to be read as one.</summary>
    Unknown = 0,
    Dormant = 1,
    Active = 2
}
