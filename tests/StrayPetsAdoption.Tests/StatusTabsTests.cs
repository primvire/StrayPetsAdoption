using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.ViewModels.Common;

namespace StrayPetsAdoption.Tests;

/// <summary>Shared status tabs and counts across My Pets, My Applications and Application Reviews.</summary>
public class StatusTabsTests
{
    [Fact]
    public void Pet_tabs_count_open_closed_and_archived_and_filter_selected_group()
    {
        var open = MakePet("Open");
        var pending = MakePet("Pending");
        pending.SyncStatusWithApplications(hasPendingApplications: true);
        var reunited = MakePet("Reunited");
        reunited.TryMarkReunited();
        var archived = MakePet("Archived");
        archived.Archive();
        var draft = MakePet("Draft");
        draft.StartAsDraft();

        var filtered = StatusTabs.Filter(
            [open, pending, reunited, archived, draft],
            "CLOSED",
            StatusTabs.PetGroups,
            k => k is null ? "/MyPets" : $"/MyPets?status={k}",
            out var tabs);

        Assert.Equal([reunited], filtered);
        Assert.Equal([("All", 5, false), ("Open", 2, false), ("Adopted / Reunited", 1, true), ("Archived", 1, false), ("Drafts", 1, false), ("Pending review", 0, false), ("Rejected", 0, false)],
            tabs.Select(t => (t.Label, t.Count, t.IsActive)).ToArray());
        Assert.Equal("/MyPets", tabs[0].Url);
        Assert.Equal("/MyPets?status=closed", tabs[2].Url);
    }

    [Fact]
    public void Unknown_tab_falls_back_to_all()
    {
        var pets = new[] { MakePet("One") };
        var filtered = StatusTabs.Filter(pets, "bogus", StatusTabs.PetGroups, k => $"/MyPets?status={k}", out var tabs);

        Assert.Equal(pets, filtered);
        Assert.True(tabs[0].IsActive);
    }

    private static Pet MakePet(string name) => new()
    {
        RescuerId = "r1",
        Name = name,
        Species = PetSpecies.Cat,
        AgeMonths = 12,
        Sex = PetSex.Female,
        Size = PetSize.Small,
        HealthStatus = "Healthy",
        Story = "Story",
        Location = "Quezon City",
    };
}
