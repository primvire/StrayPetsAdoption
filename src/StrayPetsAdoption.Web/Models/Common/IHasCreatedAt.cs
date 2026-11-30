namespace StrayPetsAdoption.Web.Models.Common;

public interface IHasCreatedAt
{
    DateTimeOffset CreatedAt { get; }
}
