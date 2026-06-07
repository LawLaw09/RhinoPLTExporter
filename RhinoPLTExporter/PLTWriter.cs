using System.Text;

namespace RhinoPLTExporter;

/// <summary>
/// Pure HPGL/PLT serialiser.
/// This class has zero Rhino dependencies — it works entirely with
/// pre-converted 2-D polylines expressed in model millimetres.
/// The caller (Plugin.cs) is responsible for tessellating curves and
/// projecting geometry onto the XY plane before calling Write().
/// </summary>
public static class PLTWriter
{
    // ── Public entry point ──────────────────────────────────────────────

    /// <summary>
    /// Serialise a collection of pen-grouped polylines to an HPGL string
    /// and write it to <paramref name="filePath"/>.
    /// </summary>
    /// <param name="filePath">Destination .plt file path.</param>
    /// <param name="penPolylines">
    ///   Dictionary keyed by pen number (1-8).
    ///   Each value is a list of polylines; a polyline is a list of 2-D
    ///   points in model millimetres.
    /// </param>
    /// <param name="options">Export settings.</param>
    public static void Write(
        string filePath,
        Dictionary<int, List<List<(double X, double Y)>>> penPolylines,
        ExportOptions options)
    {
        var hpgl = BuildHPGL(penPolylines, options);
        File.WriteAllText(filePath, hpgl, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    // ── Core builder ────────────────────────────────────────────────────

    private static string BuildHPGL(
        Dictionary<int, List<List<(double X, double Y)>>> penPolylines,
        ExportOptions options)
    {
        var sb = new StringBuilder(1024 * 64);

        // ── Header ──────────────────────────────────────────────────────
        sb.AppendLine("IN;");           // Initialize plotter
        sb.AppendLine("SP1;");          // Select pen 1 (safe starting state)

        // ── Per-pen groups ───────────────────────────────────────────────
        foreach (var (pen, polylines) in penPolylines.OrderBy(kv => kv.Key))
        {
            if (polylines.Count == 0) continue;

            var ordered = options.OptimizePaths
                ? OptimizeOrder(polylines)
                : polylines;

            sb.Append($"SP{pen};");     // Select Pen N
            sb.AppendLine();

            foreach (var polyline in ordered)
            {
                if (polyline.Count < 2) continue;
                WritePolyline(sb, polyline, options);
            }
        }

        // ── Footer ───────────────────────────────────────────────────────
        sb.AppendLine("SP0;");          // Park / retract pen
        sb.AppendLine("PU;");           // Pen up (safety)

        return sb.ToString();
    }

    // ── Polyline ─────────────────────────────────────────────────────────

    private static void WritePolyline(
        StringBuilder sb,
        List<(double X, double Y)> pts,
        ExportOptions options)
    {
        // Move to start with pen up
        var (sx, sy) = ToPlotterUnits(pts[0], options);
        sb.Append($"PU{sx},{sy};");
        sb.AppendLine();

        // Draw with pen down — emit all remaining points in one PD command
        sb.Append("PD");
        for (int i = 1; i < pts.Count; i++)
        {
            var (px, py) = ToPlotterUnits(pts[i], options);
            if (i > 1) sb.Append(',');
            sb.Append($"{px},{py}");
        }
        sb.Append(';');
        sb.AppendLine();
    }

    // ── Unit conversion ──────────────────────────────────────────────────

    private static (long X, long Y) ToPlotterUnits(
        (double X, double Y) pt,
        ExportOptions options)
    {
        double x = pt.X * options.ScaleFactor;
        double y = pt.Y * options.ScaleFactor;

        if (options.MirrorY) y = -y;

        return (
            ExportOptions.MmToPlotterUnits(x),
            ExportOptions.MmToPlotterUnits(y)
        );
    }

    // ── Path optimisation (nearest-neighbour) ────────────────────────────

    /// <summary>
    /// Greedy nearest-neighbour reordering.  Starts from the first polyline
    /// and repeatedly picks the unvisited polyline whose start (or end, after
    /// optional reversal) is closest to the current pen position.
    /// O(n²) — fine for typical laser-cut files with up to ~10 000 paths.
    /// </summary>
    private static List<List<(double X, double Y)>> OptimizeOrder(
        List<List<(double X, double Y)>> polylines)
    {
        var remaining = new List<List<(double X, double Y)>>(polylines);
        var result    = new List<List<(double X, double Y)>>(polylines.Count);

        // Current pen position after last pen-up move
        double curX = 0, curY = 0;

        while (remaining.Count > 0)
        {
            double bestDist = double.MaxValue;
            int    bestIdx  = 0;
            bool   bestRev  = false;

            for (int i = 0; i < remaining.Count; i++)
            {
                var pl = remaining[i];

                double dStart = Dist2(curX, curY, pl[0].X, pl[0].Y);
                double dEnd   = Dist2(curX, curY, pl[^1].X, pl[^1].Y);

                if (dStart < bestDist) { bestDist = dStart; bestIdx = i; bestRev = false; }
                if (dEnd   < bestDist) { bestDist = dEnd;   bestIdx = i; bestRev = true;  }
            }

            var chosen = remaining[bestIdx];
            remaining.RemoveAt(bestIdx);

            if (bestRev)
            {
                chosen = new List<(double, double)>(chosen);
                chosen.Reverse();
            }

            result.Add(chosen);
            curX = chosen[^1].X;
            curY = chosen[^1].Y;
        }

        return result;
    }

    private static double Dist2(double x1, double y1, double x2, double y2)
    {
        double dx = x2 - x1, dy = y2 - y1;
        return dx * dx + dy * dy;   // squared — avoids sqrt, still correct for comparison
    }
}
