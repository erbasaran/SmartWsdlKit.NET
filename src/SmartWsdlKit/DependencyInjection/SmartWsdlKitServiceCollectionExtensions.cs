using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SmartWsdlKit.DependencyInjection
{
    /// <summary>
    /// Extension methods for registering SmartWsdlKit services in Microsoft.Extensions.DependencyInjection containers.
    /// </summary>
    public static class SmartWsdlKitServiceCollectionExtensions
    {
        /// <summary>
        /// Registers SmartWsdlKit SoapClient with IHttpClientFactory integration and structured logging into the IServiceCollection.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="configure">Delegate to configure global SoapClientOptions.</param>
        /// <returns>The updated IServiceCollection.</returns>
        public static IServiceCollection AddSmartWsdlKit(
            this IServiceCollection services,
            Action<SoapClientOptions>? configure = null)
        {
            if (services == null) throw new ArgumentNullException(nameof(services));

            var options = new SoapClientOptions();
            configure?.Invoke(options);

            services.AddSingleton(options);
            services.AddHttpClient("SmartWsdlKit");

            services.AddTransient<SoapClient>(sp =>
            {
                var resolvedOptions = sp.GetRequiredService<SoapClientOptions>();
                var factory = sp.GetRequiredService<IHttpClientFactory>();
                var logger = sp.GetService<ILogger<SoapClient>>();

                resolvedOptions.HttpClientFactory = factory;
                resolvedOptions.HttpClientName ??= "SmartWsdlKit";
                resolvedOptions.Logger ??= logger;

                return new SoapClient(resolvedOptions);
            });

            return services;
        }

        /// <summary>
        /// Registers a typed custom SOAP client service using IHttpClientFactory.
        /// </summary>
        public static IServiceCollection AddSmartWsdlClient<TService, TImplementation>(
            this IServiceCollection services,
            Action<SoapClientOptions>? configure = null)
            where TService : class
            where TImplementation : class, TService
        {
            if (services == null) throw new ArgumentNullException(nameof(services));

            var options = new SoapClientOptions();
            configure?.Invoke(options);

            var clientName = typeof(TService).Name;
            services.AddHttpClient(clientName);

            services.AddTransient<TService>(sp =>
            {
                var factory = sp.GetRequiredService<IHttpClientFactory>();
                var logger = sp.GetService<ILogger<SoapClient>>();

                options.HttpClientFactory = factory;
                options.HttpClientName = clientName;
                options.Logger ??= logger;

                var soapClient = new SoapClient(options);
                var instance = (TImplementation)Activator.CreateInstance(typeof(TImplementation), soapClient)!;
                return instance;
            });

            return services;
        }
    }
}
