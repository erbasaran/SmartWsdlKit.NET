using Microsoft.Extensions.DependencyInjection;
using SmartWsdlKit.Bridge;
using SmartWsdlKit.DependencyInjection;
using SmartWsdlKit.Serialization;
using SmartWsdlKit.Transformers;
using System.Runtime.Serialization;
using System.Text;
using Xunit;

namespace SmartWsdlKit.UnitTests
{
    [DataContract(Namespace = "http://enterprise.org/contract")]
    public class EnterpriseCustomer
    {
        [DataMember(Name = "CustomerId", Order = 1)]
        public int Id { get; set; }

        [DataMember(Name = "CustomerName", Order = 2)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "Age", Order = 3, EmitDefaultValue = false)]
        public int Age { get; set; }

        public bool AgeSpecified { get; set; }
    }

    public class MockHttpMessageHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }
        public string ResponseXml { get; set; } = @"<soap:Envelope xmlns:soap=""http://schemas.xmlsoap.org/soap/envelope/""><soap:Body><GetCustomerResponse xmlns=""http://tempuri.org/""><Status>OK</Status></GetCustomerResponse></soap:Body></soap:Envelope>";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (request.Content != null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
            }

            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(ResponseXml, Encoding.UTF8, "text/xml")
            };
        }
    }

    public class SoapClientEnterpriseTests
    {
        [Fact]
        public async Task DataContractSerialization_FormatsAttributesAndOrderCorrectly()
        {
            var handler = new MockHttpMessageHandler();
            var options = new SoapClientOptions
            {
                BaseAddress = new Uri("http://localhost/soap"),
                BackchannelHandler = handler,
                SerializerMode = SoapSerializerMode.DataContract
            };

            using var client = new SoapClient(options);
            var customer = new EnterpriseCustomer
            {
                Id = 101,
                Name = "Acme Corp",
                Age = 0,
                AgeSpecified = false
            };

            await client.Operation("GetCustomer")
                .With("customer", customer)
                .ExecuteAsync();

            Assert.NotNull(handler.LastRequestBody);
            Assert.Contains("CustomerId>101</", handler.LastRequestBody);
            Assert.Contains("CustomerName>Acme Corp</", handler.LastRequestBody);
            Assert.DoesNotContain("Age>", handler.LastRequestBody);
        }

        [Fact]
        public async Task SpecifiedModeHandling_OmitsPropertyWhenSpecifiedIsFalse()
        {
            var handler = new MockHttpMessageHandler();
            var options = new SoapClientOptions
            {
                BaseAddress = new Uri("http://localhost/soap"),
                BackchannelHandler = handler,
                SpecifiedHandling = SpecifiedModeHandling.HonorSpecifiedProperties
            };

            using var client = new SoapClient(options);
            var customer = new EnterpriseCustomer
            {
                Id = 200,
                Name = "TechCorp",
                Age = 45,
                AgeSpecified = false
            };

            await client.Operation("GetCustomer")
                .With("customer", customer)
                .ExecuteAsync();

            Assert.NotNull(handler.LastRequestBody);
            Assert.DoesNotContain("<Age>", handler.LastRequestBody);
        }

        [Fact]
        public async Task SuppressAutoChildrenXmlNamespace_StripsChildNamespaces()
        {
            var handler = new MockHttpMessageHandler();
            var options = new SoapClientOptions
            {
                BaseAddress = new Uri("http://localhost/soap"),
                BackchannelHandler = handler,
                TargetNamespace = "http://tempuri.org/"
            };

            using var client = new SoapClient(options);
            await client.Operation("ProcessData")
                .WithSuppressAutoChildrenXmlNamespace(true)
                .With("item", new { Code = "A1" })
                .ExecuteAsync();

            Assert.NotNull(handler.LastRequestBody);
            Assert.Contains("<Code>A1</Code>", handler.LastRequestBody);
        }

        [Fact]
        public async Task SoapActionOverride_SetsExplicitHeader()
        {
            var handler = new MockHttpMessageHandler();
            var options = new SoapClientOptions
            {
                BaseAddress = new Uri("http://localhost/soap"),
                BackchannelHandler = handler,
                DefaultSoapAction = "http://tempuri.org/DefaultAction"
            };

            using var client = new SoapClient(options);
            await client.Operation("PerformWork")
                .WithSoapAction("http://tempuri.org/CustomAction")
                .With("key", "val")
                .ExecuteAsync();

            Assert.NotNull(handler.LastRequest);
            Assert.True(handler.LastRequest.Headers.Contains("SOAPAction"));
            var soapActionHeader = string.Join("", handler.LastRequest.Headers.GetValues("SOAPAction"));
            Assert.Equal("\"http://tempuri.org/CustomAction\"", soapActionHeader);
        }

        [Fact]
        public void ServiceCollectionExtensions_RegistersSoapClientWithHttpClientFactory()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSmartWsdlKit(opts =>
            {
                opts.BaseAddress = new Uri("http://localhost/soap");
            });

            var serviceProvider = services.BuildServiceProvider();
            var client = serviceProvider.GetService<SoapClient>();

            Assert.NotNull(client);
            Assert.NotNull(client.Options.HttpClientFactory);
        }

        [Fact]
        public void SoapXmlJsonEngine_ConvertsXmlToJsonAndBack()
        {
            var xml = @"<Order xmlns=""http://tempuri.org/""><Id>500</Id><Amount>150.50</Amount><Active>true</Active></Order>";

            var json = SoapXmlJsonEngine.XmlToJsonString(xml, new SoapJsonOptions { StripNamespaces = true, InferTypes = true });

            Assert.Contains("\"Id\":500", json);
            Assert.Contains("\"Amount\":150.5", json);
            Assert.Contains("\"Active\":true", json);

            var xmlBack = SoapXmlJsonEngine.JsonToXmlString(json, new SoapXmlOptions { RootElementName = "Order", TargetNamespace = "http://tempuri.org/" });

            Assert.Contains("<Id>500</Id>", xmlBack);
            Assert.Contains("<Amount>150.5</Amount>", xmlBack);
        }

        [Fact]
        public async Task SoapRestBridge_ExecutesJsonRequestAndReturnsJson()
        {
            var handler = new MockHttpMessageHandler();
            var options = new SoapClientOptions
            {
                BaseAddress = new Uri("http://localhost/soap"),
                BackchannelHandler = handler
            };

            using var client = new SoapClient(options);
            var bridge = new SoapRestBridge(client);

            var jsonRequest = "{\"customerId\":123}";
            var jsonResponse = await bridge.ExecuteRestRequestAsync("GetCustomer", jsonRequest);

            Assert.NotNull(jsonResponse);
            Assert.Contains("\"Status\":\"OK\"", jsonResponse);
        }

        [Fact]
        public async Task SoapJsonTemplateGenerator_GeneratesSampleRequestJson()
        {
            var tempFile = Path.GetTempFileName() + ".wsdl";
            await File.WriteAllTextAsync(tempFile, WsdlParserTests.CalculatorWsdl);
            try
            {
                var wsdl = await WsdlDocument.LoadAsync(tempFile);
                var jsonTemplate = SoapJsonTemplateGenerator.GenerateRequestJson(wsdl, "Add");

                Assert.NotNull(jsonTemplate);
                Assert.Contains("\"intA\": 0", jsonTemplate);
                Assert.Contains("\"intB\": 0", jsonTemplate);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        [Fact]
        public async Task SoapJsonTemplateGenerator_GeneratesSampleResponseJson()
        {
            var tempFile = Path.GetTempFileName() + ".wsdl";
            await File.WriteAllTextAsync(tempFile, WsdlParserTests.CalculatorWsdl);
            try
            {
                var wsdl = await WsdlDocument.LoadAsync(tempFile);
                var jsonResponseTemplate = SoapJsonTemplateGenerator.GenerateResponseJson(wsdl, "Add");

                Assert.NotNull(jsonResponseTemplate);
                Assert.Contains("\"AddResult\": 0", jsonResponseTemplate);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
