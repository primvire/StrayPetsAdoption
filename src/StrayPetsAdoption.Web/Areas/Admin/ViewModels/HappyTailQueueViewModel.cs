using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public record HappyTailQueueViewModel(
    HappyTailStatus Status,
    PagedResult<HappyTailStory> Results,
    IReadOnlyDictionary<HappyTailStatus, int> Counts);
