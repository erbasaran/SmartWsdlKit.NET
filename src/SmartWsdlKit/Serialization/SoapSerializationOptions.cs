using System.Xml.Linq;

namespace SmartWsdlKit.Serialization
{
    /// <summary>
    /// Specifies the XML serialization strategy for parameter and payload generation.
    /// </summary>
    public enum SoapSerializerMode
    {
        /// <summary>
        /// Standard XML serialization strategy using XmlElement, XmlAttribute, and standard property reflection.
        /// </summary>
        StandardXml,

        /// <summary>
        /// DataContractSerializer behavior prioritizing DataContractAttribute, DataMemberAttribute, Order, and EmitDefaultValue rules.
        /// </summary>
        DataContract
    }

    /// <summary>
    /// Controls how boolean *Specified properties (e.g. AgeSpecified) are handled during serialization.
    /// </summary>
    public enum SpecifiedModeHandling
    {
        /// <summary>
        /// Ignore *Specified properties and serialize all public properties.
        /// </summary>
        Ignore,

        /// <summary>
        /// Automatically check for a matching boolean *Specified property. If false, omit the target element.
        /// </summary>
        HonorSpecifiedProperties,

        /// <summary>
        /// Only serialize properties that explicitly match a specified flag metadata.
        /// </summary>
        ExplicitOnly
    }

    /// <summary>
    /// Granular serialization settings passed to the SoapSerializer pipeline.
    /// </summary>
    public class SoapSerializationOptions
    {
        /// <summary>
        /// Gets or sets the serialization mode (StandardXml or DataContract).
        /// </summary>
        public SoapSerializerMode Mode { get; set; } = SoapSerializerMode.StandardXml;

        /// <summary>
        /// Gets or sets how *Specified boolean flags are handled.
        /// </summary>
        public SpecifiedModeHandling SpecifiedHandling { get; set; } = SpecifiedModeHandling.HonorSpecifiedProperties;

        /// <summary>
        /// Gets or sets whether child/nested XML elements should be stripped of explicit target namespaces (empty namespace).
        /// </summary>
        public bool SuppressAutoChildrenXmlNamespace { get; set; } = false;

        /// <summary>
        /// Gets or sets an optional override for the root child element tag name.
        /// </summary>
        public string? CustomChildElementName { get; set; }

        /// <summary>
        /// Gets or sets the default target XML namespace for operations and parameters.
        /// </summary>
        public XNamespace TargetNamespace { get; set; } = XNamespace.None;
    }
}
