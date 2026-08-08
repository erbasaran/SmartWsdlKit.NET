using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace SmartWsdlKit.Transformers
{
    /// <summary>
    /// Options for JSON-to-XML conversion.
    /// </summary>
    public class SoapXmlOptions
    {
        /// <summary>
        /// Gets or sets the target XML namespace for generated elements.
        /// </summary>
        public string TargetNamespace { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the root XML element name when converting JSON objects.
        /// </summary>
        public string RootElementName { get; set; } = "RequestPayload";

        /// <summary>
        /// Gets or sets whether child elements inherit target namespace or use empty namespace.
        /// </summary>
        public bool SuppressChildNamespaces { get; set; } = false;
    }

    /// <summary>
    /// Options for XML-to-JSON conversion.
    /// </summary>
    public class SoapJsonOptions
    {
        /// <summary>
        /// Gets or sets whether XML attributes are converted to JSON properties prefixed with '@'.
        /// </summary>
        public bool IncludeAttributes { get; set; } = true;

        /// <summary>
        /// Gets or sets whether XML namespaces are stripped from JSON property keys. Default is true.
        /// </summary>
        public bool StripNamespaces { get; set; } = true;

        /// <summary>
        /// Gets or sets whether numbers and booleans in XML text are formatted as JSON numbers/booleans rather than strings.
        /// </summary>
        public bool InferTypes { get; set; } = true;
    }

    /// <summary>
    /// Allocation-optimized, stream-capable transformer engine bridging JSON and SOAP XML structures.
    /// </summary>
    public static class SoapXmlJsonEngine
    {
        /// <summary>
        /// Converts an XML string into a JSON string.
        /// </summary>
        public static string XmlToJsonString(string xml, SoapJsonOptions? options = null)
        {
            if (string.IsNullOrEmpty(xml)) return "{}";
            options ??= new SoapJsonOptions();

            var xdoc = XDocument.Parse(xml);
            if (xdoc.Root == null) return "{}";

            using var ms = new MemoryStream();
            using (var writer = new Utf8JsonWriter(ms))
            {
                WriteXElementToJson(xdoc.Root, writer, options);
            }

            return Encoding.UTF8.GetString(ms.ToArray());
        }

        /// <summary>
        /// Converts a JSON string into a SOAP-compliant XML payload string.
        /// </summary>
        public static string JsonToXmlString(string json, SoapXmlOptions? options = null)
        {
            if (string.IsNullOrWhiteSpace(json)) return string.Empty;
            options ??= new SoapXmlOptions();

            using var doc = JsonDocument.Parse(json);
            XNamespace ns = options.TargetNamespace;

            var root = new XElement(ns + options.RootElementName);

            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                WriteJsonObjectToXElement(doc.RootElement, root, ns, options);
            }
            else
            {
                root.Value = doc.RootElement.ToString();
            }

            return root.ToString();
        }

        /// <summary>
        /// Converts XML input stream to JSON output stream asynchronously.
        /// </summary>
        public static async Task XmlToJsonStreamAsync(
            Stream xmlStream,
            Stream jsonStream,
            SoapJsonOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            options ??= new SoapJsonOptions();

            using var reader = new StreamReader(xmlStream, Encoding.UTF8);
            var xmlText = await reader.ReadToEndAsync().ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(xmlText)) return;
            var xdoc = XDocument.Parse(xmlText);
            if (xdoc.Root == null) return;

            using var writer = new Utf8JsonWriter(jsonStream, new JsonWriterOptions { Indented = false });
            WriteXElementToJson(xdoc.Root, writer, options);
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Converts JSON input stream to XML output stream asynchronously.
        /// </summary>
        public static async Task JsonToXmlStreamAsync(
            Stream jsonStream,
            Stream xmlStream,
            SoapXmlOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            options ??= new SoapXmlOptions();
            using var reader = new StreamReader(jsonStream, Encoding.UTF8);
            var jsonText = await reader.ReadToEndAsync().ConfigureAwait(false);

            var xmlResult = JsonToXmlString(jsonText, options);
            var xmlBytes = Encoding.UTF8.GetBytes(xmlResult);

            await xmlStream.WriteAsync(xmlBytes, 0, xmlBytes.Length, cancellationToken).ConfigureAwait(false);
            await xmlStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        private static void WriteXElementToJson(XElement element, Utf8JsonWriter writer, SoapJsonOptions options)
        {
            writer.WriteStartObject();

            if (options.IncludeAttributes && element.HasAttributes)
            {
                foreach (var attr in element.Attributes())
                {
                    if (attr.IsNamespaceDeclaration) continue;
                    writer.WriteString($"@{attr.Name.LocalName}", attr.Value);
                }
            }

            var childGroups = new Dictionary<string, List<XElement>>();
            foreach (var child in element.Elements())
            {
                var key = options.StripNamespaces ? child.Name.LocalName : child.Name.ToString();
                if (!childGroups.TryGetValue(key, out var list))
                {
                    list = new List<XElement>();
                    childGroups[key] = list;
                }
                list.Add(child);
            }

            if (childGroups.Count == 0)
            {
                WriteValue(writer, element.Value, options);
            }
            else
            {
                foreach (var group in childGroups)
                {
                    if (group.Value.Count > 1)
                    {
                        writer.WriteStartArray(group.Key);
                        foreach (var item in group.Value)
                        {
                            if (item.HasElements || (options.IncludeAttributes && item.HasAttributes))
                            {
                                WriteXElementToJson(item, writer, options);
                            }
                            else
                            {
                                WriteValue(writer, item.Value, options);
                            }
                        }
                        writer.WriteEndArray();
                    }
                    else
                    {
                        var item = group.Value[0];
                        writer.WritePropertyName(group.Key);
                        if (item.HasElements || (options.IncludeAttributes && item.HasAttributes))
                        {
                            WriteXElementToJson(item, writer, options);
                        }
                        else
                        {
                            WriteValue(writer, item.Value, options);
                        }
                    }
                }
            }

            writer.WriteEndObject();
        }

        private static void WriteValue(Utf8JsonWriter writer, string val, SoapJsonOptions options)
        {
            if (options.InferTypes)
            {
                if (bool.TryParse(val, out var b))
                {
                    writer.WriteBooleanValue(b);
                    return;
                }
                if (long.TryParse(val, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var l))
                {
                    writer.WriteNumberValue(l);
                    return;
                }
                if (double.TryParse(val, System.Globalization.NumberStyles.Float | System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var d))
                {
                    writer.WriteNumberValue(d);
                    return;
                }
            }

            writer.WriteStringValue(val);
        }

        private static void WriteJsonObjectToXElement(JsonElement jsonEl, XElement parent, XNamespace defaultNs, SoapXmlOptions options)
        {
            XNamespace childNs = options.SuppressChildNamespaces ? XNamespace.None : defaultNs;

            foreach (var prop in jsonEl.EnumerateObject())
            {
                var propName = prop.Name;

                if (propName.StartsWith("@"))
                {
                    parent.Add(new XAttribute(propName.Substring(1), prop.Value.ToString()));
                    continue;
                }

                switch (prop.Value.ValueKind)
                {
                    case JsonValueKind.Object:
                        var childEl = new XElement(childNs + propName);
                        WriteJsonObjectToXElement(prop.Value, childEl, defaultNs, options);
                        parent.Add(childEl);
                        break;

                    case JsonValueKind.Array:
                        foreach (var item in prop.Value.EnumerateArray())
                        {
                            var arrEl = new XElement(childNs + propName);
                            if (item.ValueKind == JsonValueKind.Object)
                            {
                                WriteJsonObjectToXElement(item, arrEl, defaultNs, options);
                            }
                            else
                            {
                                arrEl.Value = item.ToString();
                            }
                            parent.Add(arrEl);
                        }
                        break;

                    default:
                        parent.Add(new XElement(childNs + propName, prop.Value.ToString()));
                        break;
                }
            }
        }
    }
}
