namespace devex.Data.Entities;

/// <summary>
/// Read-only stub representing Neon Auth's managed `neon_auth."user"` table.
/// Excluded from EF Core migrations so EF can model foreign keys to it without creating/dropping it.
/// </summary>
public sealed class NeonAuthUser
{
    public Guid Id { get; set; }
    public string? Email { get; set; }
    public string? Name { get; set; }
}
