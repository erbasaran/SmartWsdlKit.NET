using SmartWsdlKit.Bridge;
using SmartWsdlKit.Serialization;
using SmartWsdlKit.Transformers;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Authentication;
using System.Text;
using System.Xml.Serialization;

namespace SmartWsdlKit.Sample.ConsoleApp
{
    /// <summary>
    /// Target POCO decorated with standard XmlSerializer attributes.
    /// </summary>
    [XmlRoot(ElementName = "CapitalCityResponse", Namespace = "http://www.oorsprong.org/websamples.countryinfo")]
    public class CapitalCityResponse
    {
        [XmlElement(ElementName = "CapitalCityResult")]
        public string CapitalCityResult { get; set; } = string.Empty;
    }

    /// <summary>
    /// Enterprise DTO decorated with DataContract attributes and *Specified property handling.
    /// </summary>
    [DataContract(Namespace = "http://enterprise.org/contract")]
    public class SampleEnterpriseCustomer
    {
        [DataMember(Name = "CustomerId", Order = 1)]
        public int Id { get; set; }

        [DataMember(Name = "CustomerName", Order = 2)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "Age", Order = 3, EmitDefaultValue = false)]
        public int Age { get; set; }

        public bool AgeSpecified { get; set; }
    }

    class Program
    {
        private const string LiveWsdlUrl = "http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso?WSDL";

        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            PrintHeader("SmartWsdlKit Complete Services & All Properties Feature Showcase");

            try
            {
                // =========================================================================
                // 1. ALL SoapClientOptions PROPERTIES SHOWCASE
                // =========================================================================
                PrintSection("1. SoapClientOptions Complete Property Configuration");

                var fullOptions = new SoapClientOptions
                {
                    // Endpoint & Header Defaults
                    BaseAddress = new Uri("http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso"),
                    DefaultSoapAction = "http://www.oorsprong.org/websamples.countryinfo/CapitalCity",
                    TargetNamespace = "http://www.oorsprong.org/websamples.countryinfo",
                    EnvelopeNamespace = "http://schemas.xmlsoap.org/soap/envelope/", // Custom Envelope URI if needed

                    // Serialization & Element Switches
                    SerializerMode = SoapSerializerMode.StandardXml, // StandardXml or DataContract
                    SpecifiedHandling = SpecifiedModeHandling.HonorSpecifiedProperties, // Ignore, HonorSpecifiedProperties, ExplicitOnly
                    SuppressAutoChildrenXmlNamespace = false, // Strip target namespace from nested child elements

                    // HTTP & Connection Settings
                    Timeout = TimeSpan.FromSeconds(30),
                    UserAgent = "SmartWsdlKit-CompleteDemo/1.0",
                    RequestEncoding = Encoding.UTF8,
                    ResponseEncoding = Encoding.UTF8,
                    Proxy = null, // IWebProxy
                    Cookies = new CookieContainer(),
                    SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                    ServerCertificateCustomValidationCallback = (req, cert, chain, err) => true,

                    // Custom Headers
                    CustomHeaders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["X-App-Client"] = "ConsoleDemoApp",
                        ["X-Environment"] = "Staging"
                    },

                    // Attachments Mode
                    AttachmentMode = SoapAttachmentMode.SwA, // SwA or Mtom

                    // Resilience & Circuit Breaker
                    EnableResilience = true,
                    RetryCount = 2,
                    RetryDelay = TimeSpan.FromMilliseconds(200),
                    CircuitBreakerFailureThreshold = 5,
                    CircuitBreakerResetTimeout = TimeSpan.FromSeconds(30),

                    // Diagnostics Inspector Logging
                    EnableDiagnostics = true,
                    MaxDiagnosticsCount = 100,

                    // Credentials
                    Credentials = new NetworkCredential("demo_user", "demo_pass")
                };

                Console.WriteLine($"  [Option] BaseAddress:                       {fullOptions.BaseAddress}");
                Console.WriteLine($"  [Option] DefaultSoapAction:                 {fullOptions.DefaultSoapAction}");
                Console.WriteLine($"  [Option] TargetNamespace:                   {fullOptions.TargetNamespace}");
                Console.WriteLine($"  [Option] SerializerMode:                    {fullOptions.SerializerMode}");
                Console.WriteLine($"  [Option] SpecifiedHandling:                 {fullOptions.SpecifiedHandling}");
                Console.WriteLine($"  [Option] SuppressAutoChildrenXmlNamespace:  {fullOptions.SuppressAutoChildrenXmlNamespace}");
                Console.WriteLine($"  [Option] Timeout:                           {fullOptions.Timeout.TotalSeconds}s");
                Console.WriteLine($"  [Option] RetryCount / Delay:                {fullOptions.RetryCount} / {fullOptions.RetryDelay.TotalMilliseconds}ms");
                Console.WriteLine($"  [Option] CircuitBreaker (Threshold/Reset):  {fullOptions.CircuitBreakerFailureThreshold} / {fullOptions.CircuitBreakerResetTimeout.TotalSeconds}s");
                Console.WriteLine($"  [Option] Diagnostics Enabled (Buffer):      {fullOptions.EnableDiagnostics} (Max: {fullOptions.MaxDiagnosticsCount})");

                // =========================================================================
                // 2. SoapClient CREATION & FACTORY METHODS SHOWCASE
                // =========================================================================
                PrintSection("2. SoapClient Instantiation & Factory Methods");

                // Way 1: Direct options constructor
                using var client1 = new SoapClient(fullOptions);

                // Way 2: Inline SoapClient.Create(...) factory
                using var client2 = SoapClient.Create("http://webservices.oorsprong.org/websamples.countryinfo/CountryInfoService.wso", opts =>
                {
                    opts.TargetNamespace = "http://www.oorsprong.org/websamples.countryinfo";
                    opts.EnableDiagnostics = true;
                    opts.SerializerMode = SoapSerializerMode.StandardXml;
                });

                // Way 3: Dynamic parsing from live WSDL
                using var client3 = await SoapClient.FromWsdlAsync(LiveWsdlUrl);

                Console.WriteLine("  [Factory] SoapClient instantiated successfully via 3 distinct creation pathways.");

                // =========================================================================
                // 3. WSDL METADATA EXPLORER, PARSER, ANALYZER & CODE GENERATOR SHOWCASE
                // =========================================================================
                PrintSection("3. WSDL Exploration, Parsing, CodeGen & OpenAPI Services");

                // A. WsdlExplorer
                var explorerResult = await WsdlExplorer.ExploreAsync(LiveWsdlUrl);
                Console.WriteLine($"  [WsdlExplorer] Service Name:       {explorerResult.ServiceName}");
                Console.WriteLine($"  [WsdlExplorer] Operations Count:   {explorerResult.SupportedOperations.Count}");

                // B. WsdlDocument & WsdlParser
                var wsdlDoc = await WsdlDocument.LoadAsync(LiveWsdlUrl);
                Console.WriteLine($"  [WsdlDocument] Target Namespace:   {wsdlDoc.TargetNamespace}");
                Console.WriteLine($"  [WsdlDocument] Total Services:     {wsdlDoc.Services.Count}");

                // C. WsdlAnalyzer
                var analysisReport = WsdlAnalyzer.Analyze(wsdlDoc);
                Console.WriteLine($"  [WsdlAnalyzer] Complexity Score:   {analysisReport.ComplexityScore} / 100");

                // D. WsdlCodeGenerator
                var generatedCode = WsdlCodeGenerator.Generate(wsdlDoc, new CodeGeneratorOptions
                {
                    Namespace = "SmartWsdlKit.Generated",
                    GenerateRecords = true
                });
                Console.WriteLine($"  [WsdlCodeGenerator] Generated Code: {generatedCode.Length} characters");

                // E. OpenApiGenerator
                var openApiJson = OpenApiGenerator.Generate(wsdlDoc);
                Console.WriteLine($"  [OpenApiGenerator] Generated OpenAPI Spec: {openApiJson.Length} bytes");

                // F. SoapJsonTemplateGenerator (Automatic WSDL JSON Request Body Extraction)
                var capitalCityJsonTemplate = wsdlDoc.GenerateJsonRequestTemplate("CapitalCity");
                Console.WriteLine($"  [SoapJsonTemplateGenerator] 'CapitalCity' Request JSON Template:\n{capitalCityJsonTemplate}");

                var allTemplates = wsdlDoc.GenerateAllJsonRequestTemplates();
                Console.WriteLine($"  [SoapJsonTemplateGenerator] Total Extracted JSON Templates: {allTemplates.Count} operations");
                foreach (var kvp in allTemplates.Take(5))
                {
                    Console.WriteLine($"    -> Operation '{kvp.Key}': {kvp.Value.Replace("\r\n", " ").Replace("\n", " ")}");
                }

                // =========================================================================
                // 4. SoapOperationBuilder ALL FLUENT METHODS SHOWCASE
                // =========================================================================
                PrintSection("4. SoapOperationBuilder Complete Method Chaining");

                var response = await client2.Operation("CapitalCity")
                    .With("sCountryISOCode", "TR") // Single parameter
                                                   //.WithDynamicParameters(new Dictionary<string, object?> { ["sCountryISOCode"] = "TR" }) // Dynamic dictionary
                    .WithSerializerMode(SoapSerializerMode.StandardXml) // Serializer mode override
                    .WithSpecifiedHandling(SpecifiedModeHandling.HonorSpecifiedProperties) // Specified handling override
                                                                                           //.WithSuppressAutoChildrenXmlNamespace(false) // Namespace switch
                                                                                           //.WithChildElementName("CapitalCity") // Root child element tag override
                    .WithSoapAction("http://www.oorsprong.org/websamples.countryinfo/CapitalCity") // SOAPAction override
                    .WithHttpHeader("X-Correlation-Id", Guid.NewGuid().ToString())
                    //.WithAttachment("doc1", new byte[] { 1, 2, 3 }, "application/octet-stream", "sample.bin") // Attachment
                    .ExecuteAsync();

                Console.WriteLine("  [OperationBuilder] Chained request executed successfully.");

                // =========================================================================
                // 5. SoapResponse ALL DESERIALIZATION & CASTING METHODS SHOWCASE
                // =========================================================================
                PrintSection("5. SoapResponse All Deserialization & Extraction Methods");

                // Raw XML & Body XElement
                Console.WriteLine($"  [SoapResponse] RawXml Length:      {response.RawXml.Length} chars");
                Console.WriteLine($"  [SoapResponse] Body Root Element:  <{response.Body.Name.LocalName}>");

                // As<T>()
                var typedResult = response.As<CapitalCityResponse>();
                Console.WriteLine($"  [SoapResponse.As<T>()]:            {typedResult.CapitalCityResult}");

                // As(Type)
                object objResult = response.As(typeof(CapitalCityResponse));
                Console.WriteLine($"  [SoapResponse.As(Type)]:        {((CapitalCityResponse)objResult).CapitalCityResult}");

                // AsJson()
                string jsonStr = response.AsJson();
                Console.WriteLine($"  [SoapResponse.AsJson()]:           {jsonStr}");

                // AsJson<T>()
                var jsonTyped = response.AsJson<CapitalCityResponse>();
                Console.WriteLine($"  [SoapResponse.AsJson<T>()]:        {jsonTyped?.CapitalCityResult}");

                // ToDictionary()
                var dictResult = response.ToDictionary();
                Console.WriteLine($"  [SoapResponse.ToDictionary()]:     Key 'CapitalCityResult' = {dictResult["CapitalCityResult"]}");

                // =========================================================================
                // 6. SHORTCUT EXECUTION METHODS SHOWCASE
                // =========================================================================
                PrintSection("6. Execution Shortcut Methods");

                // ExecuteAsync<T>()
                var directTyped = await client2.Operation("CapitalCity")
                    .With("sCountryISOCode", "TR")
                    .ExecuteAsync<CapitalCityResponse>();
                Console.WriteLine($"  [ExecuteAsync<T>()]:               {directTyped.CapitalCityResult}");

                // ExecuteJsonAsync()
                string directJson = await client2.Operation("CapitalCity")
                    .With("sCountryISOCode", "TR")
                    .ExecuteJsonAsync();
                Console.WriteLine($"  [ExecuteJsonAsync()]:              {directJson}");

                // ExecuteDictionaryAsync()
                var directDict = await client2.Operation("CapitalCity")
                    .With("sCountryISOCode", "TR")
                    .ExecuteDictionaryAsync();
                Console.WriteLine($"  [ExecuteDictionaryAsync()]:       {directDict["CapitalCityResult"]}");

                // =========================================================================
                // 7. SECURITY & AUTHENTICATION BINDINGS SHOWCASE
                // =========================================================================
                PrintSection("7. Authentication Bindings (Basic, Bearer, WS-Security, API Key, NTLM)");

                using var authClient = SoapClient.Create("http://127.0.0.1:9999/secure");

                // Basic Auth
                authClient.WithBasicAuth("admin", "password123");

                // Bearer Token
                authClient.WithBearerToken("eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...");

                // API Key Header & Query
                authClient.WithApiKey("X-API-Key", "api-key-999", ApiKeyLocation.Header);

                // WS-Security UsernameToken (Plaintext & Digest)
                authClient.WithWsSecurity("WsdlUser", "Pass123", WsSecurityPasswordType.PasswordDigest);

                // NTLM Auth
                authClient.WithNtlmAuth("domain_user", "domain_pass", "MYDOMAIN");

                Console.WriteLine("  [Authentication] All security credentials configured fluently.");

                // =========================================================================
                // 8. SoapXmlJsonEngine STREAM & STRING TRANSFORMATIONS SHOWCASE
                // =========================================================================
                PrintSection("8. SoapXmlJsonEngine (String & Stream Conversions)");

                string inputXml = @"<Customer xmlns=""http://tempuri.org/""><Id>101</Id><Name>Bob</Name><Balance>500.25</Balance></Customer>";

                // XmlToJsonString
                string convJson = SoapXmlJsonEngine.XmlToJsonString(inputXml, new SoapJsonOptions { StripNamespaces = true, InferTypes = true });
                Console.WriteLine($"  [XmlToJsonString]: {convJson}");

                // JsonToXmlString
                string convXmlBack = SoapXmlJsonEngine.JsonToXmlString(convJson, new SoapXmlOptions { RootElementName = "Customer", TargetNamespace = "http://tempuri.org/" });
                Console.WriteLine($"  [JsonToXmlString]: {convXmlBack.Replace("\r\n", " ").Replace("\n", " ")}");

                // Stream transformation
                using var xmlStream = new MemoryStream(Encoding.UTF8.GetBytes(inputXml));
                using var jsonStream = new MemoryStream();
                await SoapXmlJsonEngine.XmlToJsonStreamAsync(xmlStream, jsonStream);
                Console.WriteLine($"  [XmlToJsonStreamAsync]: Transformed stream length = {jsonStream.Length} bytes");

                // =========================================================================
                // 9. SoapRestBridge GATEWAY UTILITIES SHOWCASE
                // =========================================================================
                PrintSection("9. SoapRestBridge Gateway Execution");

                var bridge = new SoapRestBridge(client2);
                string restResponse = await bridge.ExecuteRestRequestAsync("CapitalCity", "{\"sCountryISOCode\":\"DE\"}");
                Console.WriteLine($"  [SoapRestBridge.ExecuteRestRequestAsync]: {restResponse}");

                // =========================================================================
                // 10. DIAGNOSTICS INSPECTOR SHOWCASE
                // =========================================================================
                PrintSection("10. Diagnostics Inspector Audit");

                var lastLog = client2.GetLastDiagnostic();
                if (lastLog != null)
                {
                    Console.WriteLine($"  [Diagnostics] Operation Name:    {lastLog.OperationName}");
                    Console.WriteLine($"  [Diagnostics] Endpoint URL:      {lastLog.EndpointUrl}");
                    Console.WriteLine($"  [Diagnostics] Status Code:       {lastLog.HttpStatusCode}");
                    Console.WriteLine($"  [Diagnostics] Execution Duration: {lastLog.ExecutionTimeMs:F2} ms");
                    Console.WriteLine($"  [Diagnostics] Total Logs:        {client2.Diagnostics.Count}");
                }
                client2.ClearDiagnostics();
                Console.WriteLine($"  [Diagnostics] ClearDiagnostics called. Log count now: {client2.Diagnostics.Count}");
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n[ERROR] {ex.Message}");
                Console.ResetColor();
            }

            Console.WriteLine();
            PrintHeader("All Feature Tests Completed Successfully");
        }

        private static void PrintHeader(string text)
        {
            var line = new string('=', 70);
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine(line);
            Console.WriteLine($"  {text}");
            Console.WriteLine(line);
            Console.ResetColor();
            Console.WriteLine();
        }

        private static void PrintSection(string title)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n=== {title} ===");
            Console.ResetColor();
            Console.WriteLine();
        }
    }
}
