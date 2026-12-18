using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Services.Guides;

namespace StrayPetsAdoption.Tests;

/// <summary>The How to Adopt page: its public route and the step data that drives the stepper and the mascots.</summary>
public class HowToAdoptTests
{
    [Fact]
    public void The_page_is_public_at_how_to_adopt_and_renders_its_view()
    {
        var action = typeof(HomeController).GetMethod(nameof(HomeController.HowToAdopt))!;

        Assert.Equal("/how-to-adopt", action.GetCustomAttribute<HttpGetAttribute>()!.Template);
        Assert.Null(typeof(HomeController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.Null(action.GetCustomAttribute<AuthorizeAttribute>());

        // The action needs neither service, so none is given.
        var view = Assert.IsType<ViewResult>(new HomeController(null!, null!).HowToAdopt());
        Assert.Null(view.ViewName);
    }

    [Fact]
    public void Each_step_has_its_own_mascot_pose_from_a_wave_to_a_cheer()
    {
        var poses = AdoptionGuide.Steps.Select(s => s.Pose).ToList();

        Assert.Equal(6, poses.Count);
        Assert.Equal(poses.Count, poses.Distinct().Count());
        Assert.Equal(Enum.GetValues<MascotPose>(), poses.Order());
        Assert.Equal(MascotPose.Wave, poses[0]);
        Assert.Equal(MascotPose.Cheer, poses[^1]);
    }

    [Fact]
    public void Each_step_has_a_short_mascot_line()
    {
        Assert.All(AdoptionGuide.Steps, step =>
        {
            Assert.False(string.IsNullOrWhiteSpace(step.Cue), step.Title);
            Assert.InRange(step.Cue.Length, 10, 70);
            Assert.Contains(step.Cue[^1], ".!");
        });
        Assert.Equal(AdoptionGuide.Steps.Count, AdoptionGuide.Steps.Select(s => s.Cue).Distinct().Count());
    }

    [Theory]
    [InlineData(MascotPose.Wave, "wave")]
    [InlineData(MascotPose.Sniff, "sniff")]
    [InlineData(MascotPose.Cheer, "cheer")]
    public void The_pose_token_is_the_lower_case_name_the_css_uses(MascotPose pose, string token) =>
        Assert.Equal(token, new GuideStep("t", "x", pose, "c.").PoseToken);

    [Fact]
    public void Older_two_argument_steps_still_work_with_a_default_pose()
    {
        var step = new GuideStep("Title", "Text");

        Assert.Equal((MascotPose.Wave, "wave", string.Empty), (step.Pose, step.PoseToken, step.Cue));
    }
}
