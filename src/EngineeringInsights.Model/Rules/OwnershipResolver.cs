using EngineeringInsights.Model.Identity;
using EngineeringInsights.Model.Inputs;
using EngineeringInsights.Model.Ownership;

namespace EngineeringInsights.Model.Rules;

/// <summary>
/// Turns recent approvals into an owning team, unless a human has already said otherwise.
/// </summary>
/// <remarks>
/// <para>
/// The assumption is that whoever approves the pull requests is the team accountable for the
/// repository. Anyone can commit to another team's repository, but approving is an act of
/// authority. It also sidesteps CODEOWNERS files, which in my experience are written once and never
/// updated — and which Azure DevOps does not support natively in any case.
/// </para>
/// <para>
/// An approver the mapping does not know is counted and reported, never dropped. Dropping them
/// would hand the repository to whichever minority of approvers happened to be in the file, and
/// the page would show no sign that anything was missing.
/// </para>
/// </remarks>
public static class OwnershipResolver
{
    public static (Guid? TeamId, string? TeamName, OwnershipEvidence Evidence) Resolve(
        CollectedRepository repository,
        TeamDirectory directory,
        OwnershipOverride? declared,
        InsightsRules rules)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(rules);

        // Highest precedence, by design.
        if (declared is not null)
        {
            return (declared.TeamId, declared.TeamName, new OwnershipEvidence(
                OwnerSource.Declared,
                ApprovalsConsidered: 0,
                ApprovalsUnresolved: 0,
                ByTeam: [],
                DeclaredBy: declared.DeclaredBy,
                DeclaredReason: declared.Reason));
        }

        // Without a mapping an approver is just an email address, so there is nothing to infer
        // from. Saying so is better than reporting every repository as unowned, which would be a
        // finding for the whole estate manufactured out of a file nobody has uploaded yet.
        if (directory.IsEmpty)
        {
            return (null, null, OwnershipEvidence.None(OwnerSource.MappingUnavailable));
        }

        // The most recent N approvals regardless of age — see InsightsRules.ApprovalsConsidered
        // for why this is not a time window.
        var considered = repository.Approvals
            .OrderByDescending(approval => approval.ApprovedAt)
            .Take(rules.ApprovalsConsidered)
            .ToList();

        var resolved = considered
            .Select(approval => (Approval: approval, Member: directory.Find(approval.ApproverEmail)))
            .Where(pair => pair.Member is not null)
            .ToList();

        var byTeam = resolved
            .GroupBy(pair => (pair.Member!.TeamId, pair.Member.TeamName))
            .Select(group => new TeamApprovals(group.Key.TeamId, group.Key.TeamName, group.Count()))
            // Most approvals wins; a tie is broken by whoever approved most recently, because the
            // more recent signal is the better guess at who holds it now.
            .OrderByDescending(team => team.ApprovalCount)
            .ThenByDescending(team => resolved
                .Where(pair => pair.Member!.TeamId == team.TeamId)
                .Max(pair => pair.Approval.ApprovedAt))
            .ToList();

        var evidence = new OwnershipEvidence(
            Source: byTeam.Count > 0 ? OwnerSource.InferredFromApprovals : OwnerSource.None,
            ApprovalsConsidered: considered.Count,
            ApprovalsUnresolved: considered.Count - resolved.Count,
            ByTeam: byTeam,
            DeclaredBy: null,
            DeclaredReason: null,
            MappingSource: directory.Provenance?.Source,
            MappingImportedAt: directory.Provenance?.ImportedAt);

        return byTeam.Count == 0
            ? (null, null, evidence)
            : (byTeam[0].TeamId, byTeam[0].TeamName, evidence);
    }
}
