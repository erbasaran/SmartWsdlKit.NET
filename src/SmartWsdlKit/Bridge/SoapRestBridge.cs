using System.Text.Json;

namespace SmartWsdlKit.Bridge
{
    using SmartWsdlKit.Transformers;

    /// <summary>
    /// Bridge engine allowing API Gateways and REST services to ingest JSON requests,
    /// transform payloads into SOAP XML structures, execute backend SOAP services using SmartWsdlKit,
    /// and project SOAP XML responses back into JSON structures.
    /// </summary>
    public class SoapRestBridge
    {
        private readonly SoapClient _soapClient;

        /// <summary>
        /// Initializes a new instance of the <see cref="SoapRestBridge"/> class.
        /// </summary>
        /// <param name="soapClient">The underlying configured SoapClient instance.</param>
        public SoapRestBridge(SoapClient soapClient)
        {
            _soapClient = soapClient ?? throw new ArgumentNullException(nameof(soapClient));
        }

        /// <summary>
        /// Executes a RESTful JSON request against a SOAP operation.
        /// </summary>
        /// <param name="operationName">Target SOAP operation name.</param>
        /// <param name="jsonRequest">Input REST JSON request string or object properties.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Transformed JSON response string.</returns>
        public async Task<string> ExecuteRestRequestAsync(
            string operationName,
            string jsonRequest,
            CancellationToken cancellationToken = default)
        {
            var parameters = ParseJsonToParameters(jsonRequest);

            var response = await _soapClient.Operation(operationName)
                .WithDynamicParameters(parameters)
                .ExecuteAsync(cancellationToken)
                .ConfigureAwait(false);

            if (response.Body == null)
            {
                return "{}";
            }

            return SoapXmlJsonEngine.XmlToJsonString(response.Body.ToString(), new SoapJsonOptions
            {
                StripNamespaces = true,
                InferTypes = true
            });
        }

        /// <summary>
        /// Executes a RESTful JSON stream request against a SOAP operation asynchronously.
        /// </summary>
        public async Task ExecuteRestStreamAsync(
            string operationName,
            Stream jsonRequestStream,
            Stream jsonResponseStream,
            CancellationToken cancellationToken = default)
        {
            using var reader = new StreamReader(jsonRequestStream);
            var jsonText = await reader.ReadToEndAsync().ConfigureAwait(false);

            var jsonResponse = await ExecuteRestRequestAsync(operationName, jsonText, cancellationToken).ConfigureAwait(false);

            using var writer = new StreamWriter(jsonResponseStream, System.Text.Encoding.UTF8, 1024, leaveOpen: true);
            await writer.WriteAsync(jsonResponse).ConfigureAwait(false);
            await writer.FlushAsync().ConfigureAwait(false);
        }

        private static Dictionary<string, object?> ParseJsonToParameters(string json)
        {
            var dictionary = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(json)) return dictionary;

            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        dictionary[prop.Name] = ConvertJsonElement(prop.Value);
                    }
                }
            }
            catch
            {
                // If not valid JSON, treat as empty parameters
            }

            return dictionary;
        }

        private static object? ConvertJsonElement(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.String:
                    return element.GetString();
                case JsonValueKind.Number:
                    if (element.TryGetInt64(out var l)) return l;
                    if (element.TryGetDouble(out var d)) return d;
                    return element.GetRawText();
                case JsonValueKind.True:
                    return true;
                case JsonValueKind.False:
                    return false;
                case JsonValueKind.Null:
                    return null;
                case JsonValueKind.Object:
                    var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    foreach (var prop in element.EnumerateObject())
                    {
                        dict[prop.Name] = ConvertJsonElement(prop.Value);
                    }
                    return dict;
                case JsonValueKind.Array:
                    var list = new List<object?>();
                    foreach (var item in element.EnumerateArray())
                    {
                        list.Add(ConvertJsonElement(item));
                    }
                    return list;
                default:
                    return element.GetRawText();
            }
        }
    }
}
