using System.Diagnostics.CodeAnalysis;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Web.Messages;
using LouisAgent.Web.Messages.Holes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LouisAgent.Web.Components.Areas;

/// <summary>
/// Registers a part that keeps what one person typed or opened, so each view gets its own. A site's own registration
/// is kept when it is one per view, and refused when it isn't.
/// </summary>
internal static class PerViewServices
{
    /// <summary>Registers the part, one per view, unless the site did already.</summary>
    public static void TryAddPerView<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>(
        this IServiceCollection services) where T : class
    {
        RefuseUnlessPerView<T>(services);
        services.TryAddScoped<T>();
    }

    /// <summary>Registers the part as <paramref name="create"/> makes it, unless the site did already.</summary>
    public static void TryAddPerView<T>(this IServiceCollection services, Func<IServiceProvider, T> create)
        where T : class
    {
        RefuseUnlessPerView<T>(services);
        services.TryAddScoped(create);
    }

    /// <summary>Stops the site when it registered this part any other way than one per view.</summary>
    private static void RefuseUnlessPerView<T>(IServiceCollection services)
    {
        // One under a key is never the one the framework asks for, so how long it is kept is the site's business.
        var other = services.FirstOrDefault(service => !service.IsKeyedService && service.ServiceType == typeof(T) &&
                                                       service.Lifetime != ServiceLifetime.Scoped);
        if (other is null) return;

        var notPerView = new PartNotKeptPerViewHoles(typeof(T).Name, other.Lifetime);
        throw new InvalidOperationException(MessageText.Format(WebErrorMessage.PartNotKeptPerView, notPerView));
    }
}
