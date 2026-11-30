using System.Text.Json;

namespace HobbyPlatform.Client.Helpers;

public sealed record LeafletMapPin(
    string Title,
    string Address,
    string? ScheduleInfo,
    double Latitude,
    double Longitude,
    bool IsAccent);

public static class LeafletMapHtmlBuilder
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public static string Build(IReadOnlyCollection<LeafletMapPin> pins)
    {
        var pinsJson = JsonSerializer.Serialize(pins, JsonOptions);
        return $$"""
            <!doctype html>
            <html>
            <head>
              <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0">
              <link rel="stylesheet" href="https://unpkg.com/leaflet@1.9.4/dist/leaflet.css">
              <style>
                html, body, #map { height: 100%; width: 100%; margin: 0; background: #FAF8F5; }
                .leaflet-popup-content-wrapper { border-radius: 12px; color: #222222; }
                .leaflet-popup-content b { color: #1B4332; }
                .custom-pin { background: transparent; border: 0; }
              </style>
              <script src="https://unpkg.com/leaflet@1.9.4/dist/leaflet.js"></script>
            </head>
            <body>
              <div id="map"></div>
              <script>
                const locations = {{pinsJson}};
                const map = L.map('map', { scrollWheelZoom: false }).setView([49.8419, 24.0315], 12);
                L.tileLayer('https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}', {
                  attribution: 'Tiles &copy; Esri &mdash; Source: Esri, OpenStreetMap contributors',
                  maxZoom: 19
                }).addTo(map);
                const markerEntries = [];
                const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, char => ({
                  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
                }[char]));
                locations.forEach(location => {
                  const color = location.isAccent ? '#C86D51' : '#1B4332';
                  const icon = L.divIcon({
                    className: 'custom-pin',
                    html: `<span style="display:block;width:18px;height:18px;border:3px solid #FFFFFF;border-radius:50% 50% 50% 0;background:${color};box-shadow:0 2px 6px #22222255;transform:rotate(-45deg)"></span>`,
                    iconSize: [24, 24],
                    iconAnchor: [12, 20]
                  });
                  const marker = L.marker([location.latitude, location.longitude], { icon }).addTo(map);
                  const popup = `<b>${escapeHtml(location.title)}</b><br>${escapeHtml(location.address)}${location.scheduleInfo ? `<br>${escapeHtml(location.scheduleInfo)}` : ''}`;
                  marker.bindPopup(popup);
                  markerEntries.push({ latitude: location.latitude, longitude: location.longitude, marker });
                });
                if (locations.length === 1) {
                  map.setView([locations[0].latitude, locations[0].longitude], 15);
                } else if (locations.length > 1) {
                  const bounds = L.latLngBounds(locations.map(location => [location.latitude, location.longitude]));
                  map.fitBounds(bounds.pad(0.2));
                }
                window.focusLocation = (latitude, longitude) => {
                  map.flyTo([latitude, longitude], 15, { duration: 0.6 });
                  const match = markerEntries.find(entry =>
                    entry.latitude === latitude && entry.longitude === longitude);
                  if (match) match.marker.openPopup();
                };
                setTimeout(() => map.invalidateSize(), 100);
              </script>
            </body>
            </html>
            """;
    }
}
