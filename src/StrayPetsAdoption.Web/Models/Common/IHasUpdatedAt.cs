namespace StrayPetsAdoption.Web.Models.Common;

public interface IHasUpdatedAt
{
    DateTimeOffset UpdatedAt { get; }
}
