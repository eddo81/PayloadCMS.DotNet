using Microsoft.Extensions.DependencyInjection;
using PayloadCMS.DotNet.Public.Config;

namespace PayloadCMS.DotNet.Public.Extensions;

/// <summary>
/// Extension methods for registering <see cref="PayloadSDK"/> with an ASP.NET Core DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PayloadSDK"/> as a scoped service in the DI container.
    /// <para>Each scope gets its own instance, so a credential set with <see cref="PayloadSDK.SetJwtAuth"/>
    /// or <see cref="PayloadSDK.SetApiKeyAuth"/> applies only to that scope.</para>
    /// </summary>
    /// <param name="services">The service collection to add the SDK to.</param>
    /// <param name="baseUrl">The base URL of the Payload CMS instance (e.g. <c>https://cms.example.com</c>).</param>
    /// <param name="options">
    /// Sets the settings applied to every request the registered SDK makes, e.g.
    /// <c>options => options.StrictEncoding = false</c>. Defaults are used when omitted. It runs once, at registration.
    /// </param>
    /// <param name="httpClient">
    /// Optional <see cref="HttpClient"/> instance shared by every registered instance.
    /// The caller is responsible for its lifetime and disposal. If omitted, a shared default client is used instead.
    /// </param>
    /// <returns>The same <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddPayloadSDK(this IServiceCollection services, string baseUrl, Action<PayloadSDKConfig>? options = null, HttpClient? httpClient = null)
    {
        var config = new PayloadSDKConfig();

        options?.Invoke(config);

        services.AddScoped(provider => new PayloadSDK(baseUrl, config, httpClient));

        return services;
    }
}
