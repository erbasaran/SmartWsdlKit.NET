using Microsoft.Extensions.Logging;
using SmartWsdlKit.Serialization;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace SmartWsdlKit
{
    /// <summary>
    /// Supported attachment encoding protocols.
    /// </summary>
    public enum SoapAttachmentMode
    {
        /// <summary>
        /// SOAP with Attachments (multipart/related where root part is text/xml or application/soap+xml).
        /// </summary>
        SwA,

        /// <summary>
        /// Message Transmission Optimization Mechanism (multipart/related where root part is application/xop+xml).
        /// </summary>
        Mtom
    }

    /// <summary>
    /// Comprehensive configuration options for the SoapClient.
    /// </summary>
    public class SoapClientOptions
    {
        /// <summary>
        /// Gets or sets the base endpoint address of the SOAP service.
        /// </summary>
        public Uri? BaseAddress { get; set; }

        /// <summary>
        /// Gets or sets the default HTTP SOAPAction header value.
        /// </summary>
        public string? DefaultSoapAction { get; set; }

        /// <summary>
        /// Gets or sets the default target XML namespace for operations and payloads.
        /// </summary>
        public string? TargetNamespace { get; set; }

        /// <summary>
        /// Gets or sets a custom SOAP Envelope namespace URI (overrides standard SOAP 1.1 / 1.2 envelope namespaces).
        /// </summary>
        public string? EnvelopeNamespace { get; set; }

        /// <summary>
        /// Gets or sets the XML serialization strategy (StandardXml vs. DataContract). Default is StandardXml.
        /// </summary>
        public SoapSerializerMode SerializerMode { get; set; } = SoapSerializerMode.StandardXml;

        /// <summary>
        /// Gets or sets how boolean *Specified properties are evaluated during payload generation. Default is HonorSpecifiedProperties.
        /// </summary>
        public SpecifiedModeHandling SpecifiedHandling { get; set; } = SpecifiedModeHandling.HonorSpecifiedProperties;

        /// <summary>
        /// Gets or sets whether auto-generated child XML nodes are stripped of explicit target namespaces (empty namespace).
        /// </summary>
        public bool SuppressAutoChildrenXmlNamespace { get; set; } = false;

        /// <summary>
        /// Gets or sets the HTTP request timeout. Default is 30 seconds.
        /// </summary>
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Gets or sets the number of retry attempts for failed requests. Default is 0.
        /// </summary>
        public int RetryCount { get; set; } = 0;

        /// <summary>
        /// Gets or sets the delay between retries. Default is 2 seconds.
        /// </summary>
        public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Gets or sets the HTTP proxy.
        /// </summary>
        public IWebProxy? Proxy { get; set; }

        /// <summary>
        /// Gets or sets the container used to store cookies.
        /// </summary>
        public CookieContainer Cookies { get; set; } = new CookieContainer();

        /// <summary>
        /// Gets or sets the User-Agent header value.
        /// </summary>
        public string UserAgent { get; set; } = "SmartWsdlKit/1.0.3";

        /// <summary>
        /// Gets or sets custom HTTP request headers.
        /// </summary>
        public Dictionary<string, string> CustomHeaders { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Gets or sets the SSL/TLS protocols to enable.
        /// </summary>
        public SslProtocols? SslProtocols { get; set; }

        /// <summary>
        /// Gets or sets whether SSL/TLS certificate validation is completely bypassed (useful for dev/test environments with self-signed certificates). Default is false.
        /// </summary>
        public bool BypassSslValidation { get; set; } = false;

        /// <summary>
        /// Gets or sets the callback to validate server certificates. Useful for bypassing validation in development environments.
        /// </summary>
        public Func<HttpRequestMessage, X509Certificate2?, X509Chain?, SslPolicyErrors, bool>? ServerCertificateCustomValidationCallback { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of concurrent connections allowed per target host. Default is 1024.
        /// </summary>
        public int MaxConnectionsPerServer { get; set; } = 1024;

        /// <summary>
        /// Gets or sets a configuration delegate for modifying the underlying HttpClientHandler properties (e.g. Decompression, ClientCertificates, AllowAutoRedirect).
        /// </summary>
        public Action<HttpClientHandler>? ConfigureHttpClientHandler { get; set; }

        /// <summary>
        /// Gets or sets a configuration delegate for modifying the underlying HttpClient instance.
        /// </summary>
        public Action<HttpClient>? ConfigureHttpClient { get; set; }

        /// <summary>
        /// Gets or sets the character encoding for the request payload. Default is UTF-8.
        /// </summary>
        public Encoding RequestEncoding { get; set; } = Encoding.UTF8;

        /// <summary>
        /// Gets or sets the character encoding used to parse responses if not specified by the content type. Default is UTF-8.
        /// </summary>
        public Encoding ResponseEncoding { get; set; } = Encoding.UTF8;

        /// <summary>
        /// Gets or sets a custom HttpMessageHandler for mock testing or specialized connection management.
        /// </summary>
        public HttpMessageHandler? BackchannelHandler { get; set; }

        /// <summary>
        /// Gets or sets an IHttpClientFactory instance for socket-safe HttpClient creation.
        /// </summary>
        public IHttpClientFactory? HttpClientFactory { get; set; }

        /// <summary>
        /// Gets or sets the named client identifier when resolving HttpClient from IHttpClientFactory.
        /// </summary>
        public string? HttpClientName { get; set; }

        /// <summary>
        /// Gets or sets an ILogger instance for structured logging output.
        /// </summary>
        public ILogger? Logger { get; set; }

        /// <summary>
        /// Gets or sets the attachment encoding mode (SwA or MTOM). Default is SwA.
        /// </summary>
        public SoapAttachmentMode AttachmentMode { get; set; } = SoapAttachmentMode.SwA;

        /// <summary>
        /// Gets or sets whether custom lightweight retry and circuit breaker logic is enabled. Default is false.
        /// </summary>
        public bool EnableResilience { get; set; } = false;

        /// <summary>
        /// Gets or sets the consecutive failure threshold to open the circuit. Default is 5.
        /// </summary>
        public int CircuitBreakerFailureThreshold { get; set; } = 5;

        /// <summary>
        /// Gets or sets the duration the circuit breaker stays open before attempting reset. Default is 30 seconds.
        /// </summary>
        public TimeSpan CircuitBreakerResetTimeout { get; set; } = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Gets or sets whether SOAP traffic diagnostics inspector logging is enabled. Default is false.
        /// </summary>
        public bool EnableDiagnostics { get; set; } = false;

        /// <summary>
        /// Gets or sets the maximum number of diagnostics log entries to keep in memory. Default is 100.
        /// </summary>
        public int MaxDiagnosticsCount { get; set; } = 100;

        /// <summary>
        /// Gets or sets network credentials (e.g. for NTLM/Kerberos authentication).
        /// </summary>
        public ICredentials? Credentials { get; set; }
    }
}
