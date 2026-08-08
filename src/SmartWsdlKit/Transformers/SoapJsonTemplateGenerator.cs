using System.Text.Json;
using System.Xml.Schema;

namespace SmartWsdlKit
{
    /// <summary>
    /// Generates sample JSON request and response body templates for SOAP WSDL operations based on XSD schema definitions.
    /// Supports complex type inheritance, element references, choice/sequence particles, attributes, and enumerations.
    /// </summary>
    public static class SoapJsonTemplateGenerator
    {
        /// <summary>
        /// Generates a sample JSON request body string for a specified operation in a WsdlDocument.
        /// </summary>
        /// <param name="wsdl">The parsed WsdlDocument instance.</param>
        /// <param name="operationName">The target operation name (case-insensitive).</param>
        /// <returns>Indented JSON string representing the sample request body.</returns>
        public static string GenerateRequestJson(WsdlDocument wsdl, string operationName)
        {
            if (wsdl == null) throw new ArgumentNullException(nameof(wsdl));
            if (string.IsNullOrWhiteSpace(operationName)) throw new ArgumentException("Operation name cannot be null or empty", nameof(operationName));

            var operation = wsdl.Operations.FirstOrDefault(o => o.Name.Equals(operationName, StringComparison.OrdinalIgnoreCase));
            if (operation == null)
            {
                throw new KeyNotFoundException($"Operation '{operationName}' was not found in the WSDL metadata.");
            }

            var templateObj = BuildRequestTemplateObject(wsdl, operation);
            var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
            return JsonSerializer.Serialize(templateObj, jsonOptions);
        }

        /// <summary>
        /// Generates a sample JSON response body string for a specified operation in a WsdlDocument.
        /// </summary>
        /// <param name="wsdl">The parsed WsdlDocument instance.</param>
        /// <param name="operationName">The target operation name (case-insensitive).</param>
        /// <returns>Indented JSON string representing the sample response body.</returns>
        public static string GenerateResponseJson(WsdlDocument wsdl, string operationName)
        {
            if (wsdl == null) throw new ArgumentNullException(nameof(wsdl));
            if (string.IsNullOrWhiteSpace(operationName)) throw new ArgumentException("Operation name cannot be null or empty", nameof(operationName));

            var operation = wsdl.Operations.FirstOrDefault(o => o.Name.Equals(operationName, StringComparison.OrdinalIgnoreCase));
            if (operation == null)
            {
                throw new KeyNotFoundException($"Operation '{operationName}' was not found in the WSDL metadata.");
            }

            var templateObj = BuildResponseTemplateObject(wsdl, operation);
            var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
            return JsonSerializer.Serialize(templateObj, jsonOptions);
        }

        /// <summary>
        /// Generates sample JSON request bodies for all operations in a WsdlDocument.
        /// </summary>
        /// <param name="wsdl">The parsed WsdlDocument instance.</param>
        /// <returns>Dictionary mapping operation names to sample JSON request bodies.</returns>
        public static Dictionary<string, string> GenerateAllRequestsJson(WsdlDocument wsdl)
        {
            if (wsdl == null) throw new ArgumentNullException(nameof(wsdl));

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

            foreach (var op in wsdl.Operations)
            {
                try
                {
                    var templateObj = BuildRequestTemplateObject(wsdl, op);
                    result[op.Name] = JsonSerializer.Serialize(templateObj, jsonOptions);
                }
                catch
                {
                    result[op.Name] = "{}";
                }
            }

            return result;
        }

        /// <summary>
        /// Generates sample JSON response bodies for all operations in a WsdlDocument.
        /// </summary>
        /// <param name="wsdl">The parsed WsdlDocument instance.</param>
        /// <returns>Dictionary mapping operation names to sample JSON response bodies.</returns>
        public static Dictionary<string, string> GenerateAllResponsesJson(WsdlDocument wsdl)
        {
            if (wsdl == null) throw new ArgumentNullException(nameof(wsdl));

            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

            foreach (var op in wsdl.Operations)
            {
                try
                {
                    var templateObj = BuildResponseTemplateObject(wsdl, op);
                    result[op.Name] = JsonSerializer.Serialize(templateObj, jsonOptions);
                }
                catch
                {
                    result[op.Name] = "{}";
                }
            }

            return result;
        }

        /// <summary>
        /// Loads a WSDL from a URI asynchronously and generates a sample JSON request body for a specified operation.
        /// </summary>
        public static async Task<string> GenerateRequestJsonAsync(
            string wsdlUrl,
            string operationName,
            CancellationToken cancellationToken = default)
        {
            var wsdl = await WsdlDocument.LoadAsync(wsdlUrl, cancellationToken).ConfigureAwait(false);
            return GenerateRequestJson(wsdl, operationName);
        }

        /// <summary>
        /// Loads a WSDL from a URI asynchronously and generates a sample JSON response body for a specified operation.
        /// </summary>
        public static async Task<string> GenerateResponseJsonAsync(
            string wsdlUrl,
            string operationName,
            CancellationToken cancellationToken = default)
        {
            var wsdl = await WsdlDocument.LoadAsync(wsdlUrl, cancellationToken).ConfigureAwait(false);
            return GenerateResponseJson(wsdl, operationName);
        }

        private static object BuildRequestTemplateObject(WsdlDocument wsdl, WsdlOperation op)
        {
            // 1. Multi-part or RPC style message parts
            if (op.InputParts.Count > 1 || (op.InputParts.Count == 1 && !string.IsNullOrEmpty(op.InputParts[0].TypeName)))
            {
                var partDict = new Dictionary<string, object?>();
                foreach (var part in op.InputParts)
                {
                    var key = !string.IsNullOrEmpty(part.Name) ? part.Name : "parameter";
                    if (!string.IsNullOrEmpty(part.ElementName))
                    {
                        var el = FindElementInSchemas(wsdl.Schemas, part.ElementName!);
                        partDict[key] = el != null ? MapElementToObject(wsdl.Schemas, el, new HashSet<string>()) : "string";
                    }
                    else if (!string.IsNullOrEmpty(part.TypeName))
                    {
                        var ct = FindComplexTypeInSchemas(wsdl.Schemas, part.TypeName!);
                        if (ct != null)
                        {
                            partDict[key] = MapComplexTypeToObject(wsdl.Schemas, ct, new HashSet<string>());
                        }
                        else
                        {
                            var st = FindSimpleTypeInSchemas(wsdl.Schemas, part.TypeName!);
                            partDict[key] = st != null ? MapSimpleTypeToObject(wsdl.Schemas, st) : GetPrimitiveSampleValue(part.TypeName!);
                        }
                    }
                    else
                    {
                        partDict[key] = "string";
                    }
                }
                return partDict;
            }

            // 2. Document/Literal Wrapped style
            var candidateNames = new List<string>();

            if (!string.IsNullOrEmpty(op.InputElementName)) candidateNames.Add(op.InputElementName!);
            candidateNames.Add(op.Name);
            candidateNames.Add(op.Name + "Request");
            candidateNames.Add(op.Name + "SoapIn");

            XmlSchemaElement? targetElement = null;
            foreach (var name in candidateNames.Distinct())
            {
                targetElement = FindElementInSchemas(wsdl.Schemas, name);
                if (targetElement != null) break;
            }

            if (targetElement != null)
            {
                return MapElementToObject(wsdl.Schemas, targetElement, new HashSet<string>());
            }

            // Fallback: Check if there is a complex type matching the operation name
            foreach (var name in candidateNames.Distinct())
            {
                var complexType = FindComplexTypeInSchemas(wsdl.Schemas, name);
                if (complexType != null)
                {
                    return MapComplexTypeToObject(wsdl.Schemas, complexType, new HashSet<string>());
                }
            }

            return new Dictionary<string, object?>();
        }

        private static object BuildResponseTemplateObject(WsdlDocument wsdl, WsdlOperation op)
        {
            // 1. Multi-part or RPC style output message parts
            if (op.OutputParts.Count > 1 || (op.OutputParts.Count == 1 && !string.IsNullOrEmpty(op.OutputParts[0].TypeName)))
            {
                var partDict = new Dictionary<string, object?>();
                foreach (var part in op.OutputParts)
                {
                    var key = !string.IsNullOrEmpty(part.Name) ? part.Name : op.Name + "Result";
                    if (!string.IsNullOrEmpty(part.ElementName))
                    {
                        var el = FindElementInSchemas(wsdl.Schemas, part.ElementName!);
                        partDict[key] = el != null ? MapElementToObject(wsdl.Schemas, el, new HashSet<string>()) : "string";
                    }
                    else if (!string.IsNullOrEmpty(part.TypeName))
                    {
                        var ct = FindComplexTypeInSchemas(wsdl.Schemas, part.TypeName!);
                        if (ct != null)
                        {
                            partDict[key] = MapComplexTypeToObject(wsdl.Schemas, ct, new HashSet<string>());
                        }
                        else
                        {
                            var st = FindSimpleTypeInSchemas(wsdl.Schemas, part.TypeName!);
                            partDict[key] = st != null ? MapSimpleTypeToObject(wsdl.Schemas, st) : GetPrimitiveSampleValue(part.TypeName!);
                        }
                    }
                    else
                    {
                        partDict[key] = "string";
                    }
                }
                return partDict;
            }

            // 2. Document/Literal Wrapped style
            var candidateNames = new List<string>();

            if (!string.IsNullOrEmpty(op.OutputElementName)) candidateNames.Add(op.OutputElementName!);
            candidateNames.Add(op.Name + "Response");
            candidateNames.Add(op.Name + "Result");
            candidateNames.Add(op.Name + "SoapOut");

            XmlSchemaElement? targetElement = null;
            foreach (var name in candidateNames.Distinct())
            {
                targetElement = FindElementInSchemas(wsdl.Schemas, name);
                if (targetElement != null) break;
            }

            if (targetElement != null)
            {
                return MapElementToObject(wsdl.Schemas, targetElement, new HashSet<string>());
            }

            // Fallback: Check if there is a complex type matching the response name
            foreach (var name in candidateNames.Distinct())
            {
                var complexType = FindComplexTypeInSchemas(wsdl.Schemas, name);
                if (complexType != null)
                {
                    return MapComplexTypeToObject(wsdl.Schemas, complexType, new HashSet<string>());
                }
            }

            return new Dictionary<string, object?>();
        }

        private static XmlSchemaElement? FindElementInSchemas(XmlSchemaSet schemas, string elementName)
        {
            if (string.IsNullOrEmpty(elementName)) return null;

            foreach (XmlSchema schema in schemas.Schemas())
            {
                foreach (XmlSchemaElement el in schema.Elements.Values)
                {
                    if (string.Equals(el.Name, elementName, StringComparison.OrdinalIgnoreCase))
                    {
                        return el;
                    }
                }
            }

            return null;
        }

        private static XmlSchemaComplexType? FindComplexTypeInSchemas(XmlSchemaSet schemas, string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;

            foreach (XmlSchema schema in schemas.Schemas())
            {
                foreach (XmlSchemaType type in schema.SchemaTypes.Values)
                {
                    if (type is XmlSchemaComplexType complexType && string.Equals(complexType.Name, typeName, StringComparison.OrdinalIgnoreCase))
                    {
                        return complexType;
                    }
                }
            }

            return null;
        }

        private static XmlSchemaSimpleType? FindSimpleTypeInSchemas(XmlSchemaSet schemas, string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;

            foreach (XmlSchema schema in schemas.Schemas())
            {
                foreach (XmlSchemaType type in schema.SchemaTypes.Values)
                {
                    if (type is XmlSchemaSimpleType simpleType && string.Equals(simpleType.Name, typeName, StringComparison.OrdinalIgnoreCase))
                    {
                        return simpleType;
                    }
                }
            }

            return null;
        }

        private static object MapElementToObject(XmlSchemaSet schemas, XmlSchemaElement el, HashSet<string> visitedTypes)
        {
            // Resolve Element Reference (ref="tns:...")
            if (!el.RefName.IsEmpty)
            {
                var refElement = FindElementInSchemas(schemas, el.RefName.Name);
                if (refElement != null)
                {
                    return MapElementToObject(schemas, refElement, visitedTypes);
                }
            }

            if (el.SchemaType is XmlSchemaComplexType complexType)
            {
                return MapComplexTypeToObject(schemas, complexType, visitedTypes);
            }

            if (el.SchemaType is XmlSchemaSimpleType simpleType)
            {
                return MapSimpleTypeToObject(schemas, simpleType);
            }

            if (!el.SchemaTypeName.IsEmpty)
            {
                var namedComplexType = FindComplexTypeInSchemas(schemas, el.SchemaTypeName.Name);
                if (namedComplexType != null)
                {
                    return MapComplexTypeToObject(schemas, namedComplexType, visitedTypes);
                }

                var namedSimpleType = FindSimpleTypeInSchemas(schemas, el.SchemaTypeName.Name);
                if (namedSimpleType != null)
                {
                    return MapSimpleTypeToObject(schemas, namedSimpleType);
                }

                return GetPrimitiveSampleValue(el.SchemaTypeName.Name);
            }

            return "string";
        }

        private static object MapComplexTypeToObject(XmlSchemaSet schemas, XmlSchemaComplexType complexType, HashSet<string> visitedTypes)
        {
            var typeName = complexType.Name ?? Guid.NewGuid().ToString();
            if (visitedTypes.Contains(typeName))
            {
                return new Dictionary<string, object?>(); // Prevent infinite recursion on recursive schemas
            }

            visitedTypes.Add(typeName);
            var dict = new Dictionary<string, object?>();

            // 1. Base Class Inheritance / Complex Content Extension
            if (complexType.ContentModel is XmlSchemaComplexContent complexContent)
            {
                if (complexContent.Content is XmlSchemaComplexContentExtension extension)
                {
                    if (!extension.BaseTypeName.IsEmpty)
                    {
                        var baseType = FindComplexTypeInSchemas(schemas, extension.BaseTypeName.Name);
                        if (baseType != null)
                        {
                            CollectPropertiesFromParticle(schemas, baseType.Particle, dict, visitedTypes);
                        }
                    }
                    CollectPropertiesFromParticle(schemas, extension.Particle, dict, visitedTypes);
                }
                else if (complexContent.Content is XmlSchemaComplexContentRestriction restriction)
                {
                    CollectPropertiesFromParticle(schemas, restriction.Particle, dict, visitedTypes);
                }
            }
            else if (complexType.ContentModel is XmlSchemaSimpleContent simpleContent)
            {
                if (simpleContent.Content is XmlSchemaSimpleContentExtension extension)
                {
                    if (!extension.BaseTypeName.IsEmpty)
                    {
                        var sampleVal = GetPrimitiveSampleValue(extension.BaseTypeName.Name);
                        dict["Value"] = sampleVal;
                    }
                }
            }
            else
            {
                // Standard particle (Sequence, Choice, All)
                CollectPropertiesFromParticle(schemas, complexType.Particle, dict, visitedTypes);
            }

            // 2. Attributes
            foreach (XmlSchemaAttribute attr in complexType.Attributes)
            {
                if (!string.IsNullOrEmpty(attr.Name))
                {
                    var attrType = attr.SchemaTypeName.IsEmpty ? "string" : attr.SchemaTypeName.Name;
                    dict[$"@{attr.Name}"] = GetPrimitiveSampleValue(attrType);
                }
            }

            visitedTypes.Remove(typeName);
            return dict;
        }

        private static object MapSimpleTypeToObject(XmlSchemaSet schemas, XmlSchemaSimpleType simpleType)
        {
            if (simpleType.Content is XmlSchemaSimpleTypeRestriction restriction)
            {
                foreach (var facet in restriction.Facets)
                {
                    if (facet is XmlSchemaEnumerationFacet enumFacet && !string.IsNullOrEmpty(enumFacet.Value))
                    {
                        return enumFacet.Value; // Return first enum sample value
                    }
                }

                if (!restriction.BaseTypeName.IsEmpty)
                {
                    return GetPrimitiveSampleValue(restriction.BaseTypeName.Name);
                }
            }

            return "string";
        }

        private static void CollectPropertiesFromParticle(XmlSchemaSet schemas, XmlSchemaParticle? particle, Dictionary<string, object?> dict, HashSet<string> visitedTypes)
        {
            if (particle == null) return;

            if (particle is XmlSchemaSequence sequence)
            {
                foreach (var item in sequence.Items)
                {
                    CollectParticleItem(schemas, item, dict, visitedTypes);
                }
            }
            else if (particle is XmlSchemaChoice choice)
            {
                foreach (var item in choice.Items)
                {
                    CollectParticleItem(schemas, item, dict, visitedTypes);
                }
            }
            else if (particle is XmlSchemaAll all)
            {
                foreach (var item in all.Items)
                {
                    CollectParticleItem(schemas, item, dict, visitedTypes);
                }
            }
            else if (particle is XmlSchemaGroupRef groupRef)
            {
                var groupName = groupRef.RefName.Name;
                if (!string.IsNullOrEmpty(groupName))
                {
                    foreach (XmlSchema schema in schemas.Schemas())
                    {
                        if (schema.Groups.Contains(groupRef.RefName))
                        {
                            var group = schema.Groups[groupRef.RefName] as XmlSchemaGroup;
                            if (group?.Particle != null)
                            {
                                CollectPropertiesFromParticle(schemas, group.Particle, dict, visitedTypes);
                            }
                        }
                    }
                }
            }
        }

        private static void CollectParticleItem(XmlSchemaSet schemas, object item, Dictionary<string, object?> dict, HashSet<string> visitedTypes)
        {
            if (item is XmlSchemaElement childEl)
            {
                var propName = childEl.Name;
                if (string.IsNullOrEmpty(propName) && !childEl.RefName.IsEmpty)
                {
                    propName = childEl.RefName.Name;
                }

                if (string.IsNullOrEmpty(propName)) return;

                var isArray = childEl.MaxOccurs > 1 || childEl.MaxOccursString == "unbounded";
                var sampleValue = MapElementToObject(schemas, childEl, visitedTypes);

                if (isArray)
                {
                    dict[propName] = new List<object?> { sampleValue };
                }
                else
                {
                    dict[propName] = sampleValue;
                }
            }
            else if (item is XmlSchemaParticle nestedParticle)
            {
                CollectPropertiesFromParticle(schemas, nestedParticle, dict, visitedTypes);
            }
        }

        private static object GetPrimitiveSampleValue(string xmlTypeName)
        {
            return xmlTypeName.ToLowerInvariant() switch
            {
                "int" or "integer" or "short" or "byte" or "positiveinteger" or "nonnegativeinteger" => 0,
                "long" or "unsignedlong" => 0L,
                "decimal" or "float" or "double" => 0.0,
                "boolean" => false,
                "datetime" or "date" or "time" => "2026-08-06T00:00:00Z",
                "base64binary" or "hexbinary" => "c2FtcGxl",
                _ => "string"
            };
        }
    }
}
