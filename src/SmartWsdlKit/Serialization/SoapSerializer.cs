using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.Serialization;
using System.Xml.Linq;
using System.Xml.Serialization;

namespace SmartWsdlKit.Serialization
{
    /// <summary>
    /// High-performance XML serializer supporting standard XML serialization, DataContract serialization,
    /// *Specified property evaluation, dynamic dictionaries, and granular namespace controls.
    /// </summary>
    public static class SoapSerializer
    {
        private class PropertyMetadata
        {
            public string PropertyName { get; set; } = string.Empty;
            public string XmlName { get; set; } = string.Empty;
            public PropertyInfo PropertyInfo { get; set; } = null!;
            public PropertyInfo? SpecifiedPropertyInfo { get; set; }
            public int Order { get; set; } = int.MaxValue;
            public bool EmitDefaultValue { get; set; } = true;
            public bool IsXmlAttribute { get; set; } = false;
            public bool IsXmlIgnore { get; set; } = false;
            public string? ExplicitNamespace { get; set; }
        }

        private static readonly ConcurrentDictionary<Type, PropertyMetadata[]> StandardPropertyCache = new ConcurrentDictionary<Type, PropertyMetadata[]>();
        private static readonly ConcurrentDictionary<Type, PropertyMetadata[]> DataContractPropertyCache = new ConcurrentDictionary<Type, PropertyMetadata[]>();

        private static PropertyMetadata[] GetPropertyMetadata(Type type, SoapSerializerMode mode)
        {
            if (mode == SoapSerializerMode.DataContract)
            {
                return DataContractPropertyCache.GetOrAdd(type, t => BuildDataContractMetadata(t));
            }

            return StandardPropertyCache.GetOrAdd(type, t => BuildStandardMetadata(t));
        }

        private static PropertyMetadata[] BuildStandardMetadata(Type type)
        {
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var list = new List<PropertyMetadata>();

            foreach (var prop in properties)
            {
                if (prop.GetCustomAttribute<XmlIgnoreAttribute>() != null)
                {
                    continue;
                }

                if (prop.Name.EndsWith("Specified", StringComparison.Ordinal) && prop.PropertyType == typeof(bool))
                {
                    continue; // Do not serialize *Specified helper property directly
                }

                var xmlElAttr = prop.GetCustomAttribute<XmlElementAttribute>();
                var xmlAttrAttr = prop.GetCustomAttribute<XmlAttributeAttribute>();

                var elName = (xmlElAttr != null && !string.IsNullOrEmpty(xmlElAttr.ElementName))
                    ? xmlElAttr.ElementName
                    : (xmlAttrAttr != null && !string.IsNullOrEmpty(xmlAttrAttr.AttributeName))
                        ? xmlAttrAttr.AttributeName
                        : prop.Name;

                var specifiedProp = properties.FirstOrDefault(p =>
                    p.Name.Equals(prop.Name + "Specified", StringComparison.OrdinalIgnoreCase) &&
                    p.PropertyType == typeof(bool));

                list.Add(new PropertyMetadata
                {
                    PropertyName = prop.Name,
                    XmlName = elName,
                    PropertyInfo = prop,
                    SpecifiedPropertyInfo = specifiedProp,
                    IsXmlAttribute = xmlAttrAttr != null,
                    ExplicitNamespace = xmlElAttr?.Namespace ?? xmlAttrAttr?.Namespace
                });
            }

            return list.ToArray();
        }

        private static PropertyMetadata[] BuildDataContractMetadata(Type type)
        {
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var list = new List<PropertyMetadata>();

            var isDataContract = type.GetCustomAttribute<DataContractAttribute>() != null;

            foreach (var prop in properties)
            {
                var memberAttr = prop.GetCustomAttribute<DataMemberAttribute>();
                if (isDataContract && memberAttr == null)
                {
                    continue; // DataContract requires explicit DataMemberAttribute
                }

                if (prop.Name.EndsWith("Specified", StringComparison.Ordinal) && prop.PropertyType == typeof(bool))
                {
                    continue;
                }

                var elName = (memberAttr != null && !string.IsNullOrEmpty(memberAttr.Name))
                    ? memberAttr.Name
                    : prop.Name;

                var specifiedProp = properties.FirstOrDefault(p =>
                    p.Name.Equals(prop.Name + "Specified", StringComparison.OrdinalIgnoreCase) &&
                    p.PropertyType == typeof(bool));

                list.Add(new PropertyMetadata
                {
                    PropertyName = prop.Name,
                    XmlName = elName,
                    PropertyInfo = prop,
                    SpecifiedPropertyInfo = specifiedProp,
                    Order = memberAttr?.Order ?? int.MaxValue,
                    EmitDefaultValue = memberAttr?.EmitDefaultValue ?? true,
                    ExplicitNamespace = memberAttr?.IsRequired == true ? null : null
                });
            }

            return list.OrderBy(m => m.Order).ThenBy(m => m.PropertyName, StringComparer.Ordinal).ToArray();
        }

        /// <summary>
        /// Serializes a parameter or property value into the parent XElement payload.
        /// </summary>
        public static void SerializeParameter(
            XElement parent,
            string key,
            object? value,
            SoapSerializationOptions options,
            List<SoapAttachment>? attachments = null)
        {
            var targetNs = options.SuppressAutoChildrenXmlNamespace ? XNamespace.None : options.TargetNamespace;

            if (value == null)
            {
                XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
                var nilElement = new XElement(targetNs + key,
                    new XAttribute(xsi + "nil", "true"),
                    new XAttribute(XNamespace.Xmlns + "xsi", xsi.NamespaceName)
                );
                parent.Add(nilElement);
                return;
            }

            if (value is SoapAttachment attachment)
            {
                if (attachments != null && !attachments.Exists(a => a.ContentId == attachment.ContentId))
                {
                    attachments.Add(attachment);
                }

                XNamespace xop = "http://www.w3.org/2004/08/xop/include";
                var includeEl = new XElement(xop + "Include",
                    new XAttribute("href", $"cid:{attachment.ContentId}"),
                    new XAttribute(XNamespace.Xmlns + "xop", xop.NamespaceName)
                );
                var el = new XElement(targetNs + key, includeEl);
                parent.Add(el);
                return;
            }

            // Dynamic dictionary mapping
            if (value is IDictionary dictVal)
            {
                var complexEl = new XElement(targetNs + key);
                foreach (DictionaryEntry entry in dictVal)
                {
                    var propName = entry.Key.ToString() ?? string.Empty;
                    SerializeParameter(complexEl, propName, entry.Value, options, attachments);
                }
                parent.Add(complexEl);
                return;
            }

            // IEnumerable (List, Array) excluding string
            if (value is IEnumerable list && !(value is string))
            {
                foreach (var item in list)
                {
                    if (item == null) continue;
                    SerializeParameter(parent, key, item, options, attachments);
                }
                return;
            }

            var type = value.GetType();

            if (IsPrimitiveOrSimple(type, value))
            {
                var el = new XElement(targetNs + key, FormatPrimitiveValue(value));
                parent.Add(el);
                return;
            }

            // Complex Object
            var complexElTag = new XElement(targetNs + key);
            var props = GetPropertyMetadata(type, options.Mode);

            foreach (var propMeta in props)
            {
                // Check *Specified property
                if (options.SpecifiedHandling != SpecifiedModeHandling.Ignore && propMeta.SpecifiedPropertyInfo != null)
                {
                    var isSpecified = propMeta.SpecifiedPropertyInfo.GetValue(value) as bool?;
                    if (isSpecified == false)
                    {
                        continue; // Omit property when Specified is false
                    }
                }

                var propVal = propMeta.PropertyInfo.GetValue(value);

                if (!propMeta.EmitDefaultValue && isDefaultValue(propVal, propMeta.PropertyInfo.PropertyType))
                {
                    continue;
                }

                if (propMeta.IsXmlAttribute)
                {
                    complexElTag.Add(new XAttribute(propMeta.XmlName, FormatPrimitiveValue(propVal ?? string.Empty)));
                }
                else
                {
                    var childOptions = options;
                    if (!string.IsNullOrEmpty(propMeta.ExplicitNamespace))
                    {
                        childOptions = new SoapSerializationOptions
                        {
                            Mode = options.Mode,
                            SpecifiedHandling = options.SpecifiedHandling,
                            SuppressAutoChildrenXmlNamespace = options.SuppressAutoChildrenXmlNamespace,
                            TargetNamespace = propMeta.ExplicitNamespace
                        };
                    }

                    SerializeParameter(complexElTag, propMeta.XmlName, propVal, childOptions, attachments);
                }
            }

            parent.Add(complexElTag);
        }

        private static bool IsPrimitiveOrSimple(Type type, object value)
        {
            return type.IsPrimitive || value is string || value is decimal || value is DateTime || value is DateTimeOffset || value is TimeSpan || type.IsEnum || value is Guid;
        }

        private static bool isDefaultValue(object? val, Type type)
        {
            if (val == null) return true;
            if (type.IsValueType)
            {
                return val.Equals(Activator.CreateInstance(type));
            }
            return false;
        }

        /// <summary>
        /// Formats primitive values to XML compliant strings.
        /// </summary>
        public static string FormatPrimitiveValue(object? value)
        {
            if (value == null) return string.Empty;

            if (value is DateTime dt)
            {
                return dt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
            }
            if (value is DateTimeOffset dto)
            {
                return dto.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
            }
            if (value is TimeSpan ts)
            {
                return ts.ToString();
            }
            if (value is decimal dec)
            {
                return dec.ToString(CultureInfo.InvariantCulture);
            }
            if (value is double dbl)
            {
                return dbl.ToString(CultureInfo.InvariantCulture);
            }
            if (value is float fl)
            {
                return fl.ToString(CultureInfo.InvariantCulture);
            }
            if (value is bool b)
            {
                return b ? "true" : "false";
            }
            if (value is Enum e)
            {
                var enumType = e.GetType();
                var name = Enum.GetName(enumType, e);
                if (name != null)
                {
                    var field = enumType.GetField(name);
                    var enumMemberAttr = field?.GetCustomAttribute<EnumMemberAttribute>();
                    if (enumMemberAttr != null && !string.IsNullOrEmpty(enumMemberAttr.Value))
                    {
                        return enumMemberAttr.Value;
                    }

                    var xmlEnumAttr = field?.GetCustomAttribute<XmlEnumAttribute>();
                    if (xmlEnumAttr != null && !string.IsNullOrEmpty(xmlEnumAttr.Name))
                    {
                        return xmlEnumAttr.Name;
                    }
                }
                return e.ToString();
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }
}
