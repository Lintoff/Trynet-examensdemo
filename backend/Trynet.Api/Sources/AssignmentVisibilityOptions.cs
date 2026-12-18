namespace Trynet.Api.Sources;

public sealed class AssignmentVisibilityOptions
{
    public const string SectionName = "AssignmentVisibility";

    public TimeSpan HideUnseenAfter { get; set; } = TimeSpan.FromDays(5);

    public TimeSpan HideMailAfter { get; set; } = TimeSpan.FromDays(14);

    public TimeSpan HideManualAfter { get; set; } = TimeSpan.FromDays(30);

    public static IServiceCollection AddAssignmentVisibilityOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AssignmentVisibilityOptions>()
            .Bind(configuration.GetSection(SectionName))
            .Validate(o => o.HideUnseenAfter > TimeSpan.Zero, "AssignmentVisibility:HideUnseenAfter måste vara större än noll.")
            .Validate(o => o.HideMailAfter > TimeSpan.Zero, "AssignmentVisibility:HideMailAfter måste vara större än noll.")
            .Validate(o => o.HideManualAfter > TimeSpan.Zero, "AssignmentVisibility:HideManualAfter måste vara större än noll.")
            .ValidateOnStart();
        return services;
    }
}
