using FamilyOrganizer.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services.AddAttributedServices(typeof(DependencyInjection).Assembly);
}
