using Microsoft.Extensions.DependencyInjection;

namespace FamilyOrganizer.Application.Common;

/// <summary>
/// Marks a class for automatic DI registration as itself and as every FamilyOrganizer interface it implements.
/// Scanned in the Application and Infrastructure assemblies at startup.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ServiceAttribute(ServiceLifetime lifetime = ServiceLifetime.Scoped) : Attribute
{
    public ServiceLifetime Lifetime { get; } = lifetime;
}

public static class ServiceRegistration
{
    public static IServiceCollection AddAttributedServices(this IServiceCollection services, System.Reflection.Assembly assembly)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface) continue;
            if (type.GetCustomAttributes(typeof(ServiceAttribute), false).FirstOrDefault() is not ServiceAttribute attr) continue;

            services.Add(new ServiceDescriptor(type, type, attr.Lifetime));
            foreach (var iface in type.GetInterfaces().Where(i => i.Namespace?.StartsWith("FamilyOrganizer") == true))
            {
                services.Add(new ServiceDescriptor(iface, sp => sp.GetRequiredService(type), attr.Lifetime));
            }
        }
        return services;
    }
}
