namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>Shared identity and creation timestamp; both are assigned by persistence only.</summary>
public abstract class BaseEntity : IHasCreatedAt
{
    public int Id { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
