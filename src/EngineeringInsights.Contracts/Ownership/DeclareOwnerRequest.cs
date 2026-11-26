using System.ComponentModel.DataAnnotations;

namespace EngineeringInsights.Contracts.Ownership;

/// <summary>
/// A human correcting an inferred owner.
/// </summary>
/// <remarks>
/// <see cref="Reason"/> and <see cref="DeclaredBy"/> are both required. An anonymous, unexplained
/// override is unarguable, and the pattern of who corrects what is the only real measurement of
/// how good the inference actually is.
/// </remarks>
public sealed record DeclareOwnerRequest
{
    [Required]
    public Guid TeamId { get; init; }

    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string TeamName { get; init; } = string.Empty;

    [Required]
    [StringLength(320, MinimumLength = 3)]
    public string DeclaredBy { get; init; } = string.Empty;

    [Required]
    [StringLength(1000, MinimumLength = 10)]
    public string Reason { get; init; } = string.Empty;
}
