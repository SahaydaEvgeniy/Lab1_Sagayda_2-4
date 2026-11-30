using System.Text.Json;
using System.Text.Json.Serialization;
using Lab1_Sagayda_2_4.Models;

namespace Lab1_Sagayda_2_4.Services;

public sealed record LeafletPoint(double Latitude, double Longitude, string Label, string Address, string CoordinatesText);
public sealed record LeafletPayload(LeafletPoint[] Points, InspectionMapViewport? Viewport);

[JsonSerializable(typeof(LeafletPayload))]
internal partial class LeafletJsonContext : JsonSerializerContext;

public sealed class LeafletMapDocument
{
    private static readonly Lazy<string> Template = new(() => Read("StudentCabinet.Leaflet.html")
        .Replace("__LEAFLET_CSS__", Read("StudentCabinet.Leaflet.css"))
        .Replace("__LEAFLET_JS__", Read("StudentCabinet.Leaflet.js")));
    private static string Read(string resource)
    {
        using var stream = typeof(LeafletMapDocument).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("A bundled map asset is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
    public string Render(IEnumerable<InspectionPinItem> pins, InspectionMapViewport? viewport)
    {
        var points = pins.Where(x => x.Inspection.HasLocation).Select(x => new LeafletPoint(
            x.Location.Latitude, x.Location.Longitude, x.Label, x.Address, x.CoordinatesText)).ToArray();
        // Default JSON escaping prevents user text from terminating the script element.
        var json = JsonSerializer.Serialize(new LeafletPayload(points, viewport), LeafletJsonContext.Default.LeafletPayload);
        return Template.Value.Replace("__MAP_DATA__", json);
    }
}
