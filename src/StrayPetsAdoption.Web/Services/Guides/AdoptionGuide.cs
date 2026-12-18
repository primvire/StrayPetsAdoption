namespace StrayPetsAdoption.Web.Services.Guides;

/// <summary>What the How to Adopt mascots act out while a step is open. The page's CSS animates each pose.</summary>
public enum MascotPose
{
    Wave,
    Sniff,
    Write,
    Wait,
    Chat,
    Cheer,
}

/// <param name="Pose">How the dog and cat react while this step is open.</param>
/// <param name="Cue">The short line the mascots say for this step.</param>
public record GuideStep(string Title, string Text, MascotPose Pose = MascotPose.Wave, string Cue = "")
{
    /// <summary>The pose as the lower-case token the page's CSS and script use (data-pose="sniff").</summary>
    public string PoseToken => Pose.ToString().ToLowerInvariant();
}

public record ReadinessItem(string Id, string Question, string WhyItMatters);

public record CareTip(string Topic, string Text);

/// <summary>
/// The How to Adopt and About content, kept in one place as structured data so the pages, the readiness checklist
/// and the tests use the same text.
/// </summary>
public static class AdoptionGuide
{
    public static IReadOnlyList<GuideStep> Steps { get; } =
    [
        new("Create an account and get verified",
            "Register as an adopter, confirm your email with the 6-digit code, and upload a valid ID. An administrator checks it, usually within a few days.",
            MascotPose.Wave, "Hi! First, make an account and get your ID checked."),
        new("Find a pet",
            "Browse pets by species, age, size, sex and location. Read each pet's story, health and personality, and look for the Verified badge on the rescuer or shelter.",
            MascotPose.Sniff, "Sniff around: filter by species, age, size and place."),
        new("Apply",
            "Tell the rescuer about your home, the people and pets in it, and why you want to adopt. You can still apply for a Pending pet while earlier applications are reviewed, apply for multiple pets, and cancel while pending.",
            MascotPose.Write, "Tell the rescuer about your home. Honest answers help!"),
        new("Wait for the decision",
            "The rescuer reviews applications and may contact you. You get an email when they decide, and can follow every application under My applications.",
            MascotPose.Wait, "We wait too. You'll get an email when they decide."),
        new("Arrange the handover in the chat",
            "Once approved, a private chat opens with the rescuer. Agree on a day, time and safe public place, and ask about food, vaccinations and medicines.",
            MascotPose.Chat, "Plan the handover in the chat. Meet somewhere safe."),
        new("Bring them home",
            "Give your new pet a quiet room for the first days, book a check-up with a vet, and keep the rescuer posted in the chat as your pet settles in.",
            MascotPose.Cheer, "Welcome home! A quiet room and a vet visit come first."),
    ];

    public static IReadOnlyList<ReadinessItem> Readiness { get; } =
    [
        new("home", "Everyone at home agrees to adopt, and pets are allowed where I live.", "A pet returned because a landlord or family member objected is a second abandonment."),
        new("time", "I can spend time with a pet every day, and someone can care for it when I travel.", "Cats and dogs need daily company, play and cleaning, not only food."),
        new("budget", "I can afford food, litter, vaccinations, deworming and an emergency vet visit.", "Plan for a monthly budget plus savings for illness or injury."),
        new("vet", "I know a veterinary clinic near me.", "New pets need a check-up soon after arriving, and emergencies do not wait."),
        new("kapon", "I will have my pet spayed or neutered (kapon) if it is not yet.", "It prevents unwanted litters, roaming and many illnesses. Many LGUs run free or low-cost kapon drives."),
        new("indoor", "I can keep a cat indoors or a dog safely fenced, with windows and gates secured.", "Traffic, dogs, poisoning and getting lost are the main dangers for pets that roam."),
        new("long", "I am ready to care for this pet for 10 to 20 years, through moves and life changes.", "Adoption is a commitment for the pet's whole life."),
        new("patience", "I can be patient while a rescued pet adjusts, which can take weeks.", "Hiding, not eating at first and accidents are normal for a frightened rescue."),
    ];

    public static IReadOnlyList<CareTip> CareTips { get; } =
    [
        new("Kapon (spay and neuter)", "Ask your city or municipal veterinary office about free kapon schedules, or ask the rescuer whether it is already done. Recovery takes about 10 to 14 days with a cone or recovery suit."),
        new("Vaccinations and rabies", "Rabies vaccination is required by the Anti-Rabies Act (RA 9482) for dogs and recommended for cats. Keep the vaccination card and ask about the yearly booster."),
        new("Indoor safety", "Screen windows and balconies, keep cats inside especially at night and during typhoons, and close gates. Many stray cats are lost to traffic and dog attacks."),
        new("Heat and typhoon season", "Give constant shade and fresh water during hot months; never leave a pet in a parked vehicle. Include your pet in your family's typhoon and flood plan, with a carrier ready."),
        new("Deworming, fleas and ticks", "Deworm every 3 months and use a vet-recommended flea and tick preventive; ticks spread serious illnesses in the Philippine climate."),
        new("Food", "Feed complete pet food. Avoid onions, garlic, chocolate, grapes, bones and very salty leftovers, which can make pets very sick."),
        new("ID and microchip", "Put a collar tag with your number on your pet, and ask your vet about a microchip so a lost pet can be returned."),
    ];

    /// <summary>Where the platform works, for the About page.</summary>
    public static IReadOnlyList<string> ServiceAreas { get; } =
    [
        "Metro Manila",
        "CALABARZON: Cavite, Laguna, Batangas, Rizal and Quezon",
        "Central Luzon: Bulacan, Pampanga and nearby provinces",
        "Rescuers and shelters anywhere in the Philippines can list pets; each listing shows its city and province.",
    ];
}
