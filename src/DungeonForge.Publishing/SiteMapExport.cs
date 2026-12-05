using SkiaSharp;

namespace DungeonForge.Publishing;

public sealed record SiteLandmark(string Id, string Name, bool Required = false,
    bool Hidden = false, string? GmMarker = null);
public sealed record SiteRoute(string From, string To, bool Secret = false);
public sealed record SiteMap(string Title, string Entrance, SiteLandmark[] Landmarks, SiteRoute[] Routes);

public static class SiteMapExport
{
    public static (PublicationMap GameMaster, PublicationMap Player) Write(SiteMap map, string directory)
    {
        Validate(map);
        Directory.CreateDirectory(directory);
        // Hidden landmarks come last so adding one never moves the public landmarks.
        var ordered = map.Landmarks.OrderBy(landmark => landmark.Hidden).ToArray();
        var points = ordered.Select((landmark, i) =>
            (landmark.Id, Point: new SKPoint(145 + 250 * (i % 3), 156 + 140 * (i / 3))))
            .ToDictionary(entry => entry.Id, entry => entry.Point, StringComparer.Ordinal);

        string gm = "GM Site Map";
        string player = "Player Site Map";
        Draw(gm, true);
        Draw(player, false);

        return (new(map.Title, Path.Combine(directory, gm + ".png"), ordered
            .Select((place, i) => new MapKey((i + 1).ToString(), place.Name,
                place.GmMarker ?? (place.Hidden ? "Hidden landmark." : "Visible landmark."))).ToArray()),
            new(map.Title, Path.Combine(directory, player + ".png"), null));

        void Draw(string filename, bool includeSecrets)
        {
            int count = includeSecrets ? ordered.Length : ordered.Count(place => !place.Hidden);
            int height = 150 + 140 * ((count + 2) / 3);
            using var raster = SKSurface.Create(new SKImageInfo(790, height));
            Render(raster.Canvas, includeSecrets);
            using (var image = raster.Snapshot())
            using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var file = File.Create(Path.Combine(directory, filename + ".png")))
                data.SaveTo(file);

            using var svg = File.Create(Path.Combine(directory, filename + ".svg"));
            using var canvas = SKSvgCanvas.Create(new SKRect(0, 0, 790, height), svg);
            Render(canvas, includeSecrets);
        }

        void Render(SKCanvas canvas, bool includeSecrets)
        {
            canvas.Clear(SKColor.Parse("#f4edde"));
            using var paint = new SKPaint { IsAntialias = true, StrokeWidth = 4, StrokeCap = SKStrokeCap.Round };
            using var typeface = SKTypeface.FromFamilyName("Georgia");
            using var font = new SKFont(typeface, 21);
            paint.Color = SKColor.Parse("#233b36");
            canvas.DrawText(map.Title, 28, 39, SKTextAlign.Left, font, paint);
            font.Size = 12;
            canvas.DrawText(includeSecrets ? "GM COPY  /  dashed lines show secret routes" : "PUBLIC ROUTES  /  schematic, not to scale",
                28, 64, SKTextAlign.Left, font, paint);
            var visible = ordered.Where(place => includeSecrets || !place.Hidden)
                .Select(place => place.Id).ToHashSet(StringComparer.Ordinal);
            using var dash = SKPathEffect.CreateDash([8, 7], 0);
            foreach (var route in map.Routes.Where(route => visible.Contains(route.From) && visible.Contains(route.To) &&
                (includeSecrets || !route.Secret)))
            {
                paint.Color = SKColor.Parse(route.Secret ? "#914332" : "#758677");
                paint.PathEffect = route.Secret ? dash : null;
                canvas.DrawLine(points[route.From], points[route.To], paint);
            }
            paint.PathEffect = null;
            for (int i = 0; i < ordered.Length; i++)
            {
                var place = ordered[i];
                if (!visible.Contains(place.Id)) continue;
                var point = points[place.Id];
                paint.Color = SKColor.Parse(place.Hidden ? "#914332" : "#35594d");
                canvas.DrawCircle(point, 15, paint);
                paint.Color = SKColors.White;
                font.Size = 13;
                canvas.DrawText((i + 1).ToString(), point.X, point.Y + 4, SKTextAlign.Center, font, paint);
                paint.Color = SKColor.Parse("#233b36");
                font.Size = 16;
                string label = place.Name.Length > 25 ? place.Name[..24] + "…" : place.Name;
                DrawLabel(label, point.Y + 40);
                if (includeSecrets && place.GmMarker is { } marker)
                {
                    font.Size = 12;
                    paint.Color = SKColor.Parse("#914332");
                    string annotation = marker.Length > 36 ? marker[..35] + "…" : marker;
                    DrawLabel(annotation, point.Y + 61);
                }

                void DrawLabel(string text, float baseline)
                {
                    var textColor = paint.Color;
                    float halfWidth = font.MeasureText(text) / 2 + 4;
                    paint.Color = SKColor.Parse("#f4edde");
                    canvas.DrawRect(point.X - halfWidth, baseline - font.Size, halfWidth * 2, font.Size + 4, paint);
                    paint.Color = textColor;
                    canvas.DrawText(text, point.X, baseline, SKTextAlign.Center, font, paint);
                }
            }
        }
    }

    private static void Validate(SiteMap map)
    {
        if (string.IsNullOrWhiteSpace(map.Title) || map.Landmarks is not { Length: >= 1 and <= 12 } || map.Routes is null)
            throw new InvalidDataException("A site map needs a title and one to twelve landmarks.");
        var places = new Dictionary<string, SiteLandmark>(StringComparer.Ordinal);
        foreach (var place in map.Landmarks)
            if (string.IsNullOrWhiteSpace(place.Id) || string.IsNullOrWhiteSpace(place.Name) || !places.TryAdd(place.Id, place))
                throw new InvalidDataException("Map landmarks need a name and unique ID.");
        if (!places.TryGetValue(map.Entrance, out var entrance) || entrance.Hidden)
            throw new InvalidDataException("The entrance must be a visible landmark.");

        var publicLinks = places.Keys.ToDictionary(id => id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var route in map.Routes)
        {
            if (!places.ContainsKey(route.From) || !places.ContainsKey(route.To) || route.From == route.To)
                throw new InvalidDataException("Each route must connect two different known landmarks.");
            if (route.Secret || places[route.From].Hidden || places[route.To].Hidden) continue;
            publicLinks[route.From].Add(route.To);
            publicLinks[route.To].Add(route.From);
        }
        var reached = new HashSet<string>(StringComparer.Ordinal) { entrance.Id };
        var queue = new Queue<string>();
        queue.Enqueue(entrance.Id);
        while (queue.TryDequeue(out var current))
            foreach (var next in publicLinks[current])
                if (reached.Add(next)) queue.Enqueue(next);
        var unreachable = map.Landmarks.Where(place => place.Required && !reached.Contains(place.Id))
            .Select(place => place.Name).ToArray();
        if (unreachable.Length > 0)
            throw new InvalidDataException($"Required landmarks must be reachable by visible routes: {string.Join(", ", unreachable)}.");
    }
}


