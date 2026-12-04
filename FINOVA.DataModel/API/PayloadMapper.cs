using System.Text.Json.Nodes;
using System.Text.Json;
using System.Xml.Linq;
using System.Xml;
using System.Xml.XPath;

namespace FINOVA.DataModel.API
{
    public static class PayloadMapper
    {
        public static string Build(IntegrationDefinition config, Dictionary<string, string?> values)
        {
            var fields = config.Fields.Where(f => f.Direction == "REQUEST").ToArray();
            if (config.RequestFormat == "JSON")
            {
                var root = new JsonObject();
                JsonObject current = root;
                if (!string.IsNullOrWhiteSpace(config.RequestRoot))
                {
                    current = new JsonObject(); root[config.RequestRoot] = current;
                }
                foreach (var f in fields)
                {
                    values.TryGetValue(f.SourceKey, out var value);
                    if (string.IsNullOrWhiteSpace(value) && f.Required)
                        throw new ArgumentException($"Missing required field: {f.SourceKey}");
                    if (value is null) continue;
                    var parts = f.TargetPath.Split('.', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0) throw new InvalidOperationException("Invalid field path");
                    var node = current;
                    foreach (var p in parts[..^1])
                    {
                        if (node[p] is not JsonObject) node[p] = new JsonObject();
                        node = (JsonObject)node[p]!;
                    }
                    node[parts[^1]] = JsonValue.Create(value);
                }
                return root.ToJsonString();
            }
            if (config.RequestFormat == "XML")
            {
                var root = new XElement(config.RequestRoot ?? "Request");
                foreach (var f in fields)
                {
                    values.TryGetValue(f.SourceKey, out var value);
                    if (string.IsNullOrWhiteSpace(value) && f.Required)
                        throw new ArgumentException($"Missing required field: {f.SourceKey}");
                    if (value is null) continue;
                    var node = root;
                    foreach (var p in f.TargetPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var child = node.Element(p);
                        if (child is null) { child = new XElement(p); node.Add(child); }
                        node = child;
                    }
                    node.Value = value;
                }
                return new XDocument(root).ToString(SaveOptions.DisableFormatting);
            }
            throw new NotSupportedException("Unsupported request format");
        }
        public static Dictionary<string, string?> Parse(IntegrationDefinition config, string payload)
        {
            var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            if (config.ResponseFormat == "JSON")
            {
                using var doc = JsonDocument.Parse(payload);
                foreach (var f in config.Fields.Where(f => f.Direction == "RESPONSE"))
                {
                    var node = doc.RootElement; var found = true;
                    foreach (var p in f.TargetPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (node.ValueKind != JsonValueKind.Object || !node.TryGetProperty(p, out var next)) { found = false; break; }
                        node = next;
                    }
                    if (!found && f.Required) throw new FormatException($"Required response path missing: {f.TargetPath}");
                    result[f.SourceKey] = found ? node.ToString() : null;
                }
            }
            else if (config.ResponseFormat == "XML")
            {
                using var sr = new StringReader(payload);
                using var xr = XmlReader.Create(sr, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                var doc = XDocument.Load(xr);
                foreach (var f in config.Fields.Where(f => f.Direction == "RESPONSE"))
                {
                    // XPath for non-namespaced XML. Namespaced SOAP requires a registered namespace resolver.
                    var value = doc.XPathSelectElement(f.TargetPath)?.Value;
                    if (value is null && f.Required) throw new FormatException($"Required response path missing: {f.TargetPath}");
                    result[f.SourceKey] = value;
                }
            }
            else throw new NotSupportedException("Unsupported response format");
            return result;
        }
    }
}
