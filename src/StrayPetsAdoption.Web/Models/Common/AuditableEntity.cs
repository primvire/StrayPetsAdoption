namespace StrayPetsAdoption.Web.Models.Common;

public abstract class AuditableEntity : BaseEntity, IHasUpdatedAt
{
    public DateTimeOffset UpdatedAt { get; private set; }
}
