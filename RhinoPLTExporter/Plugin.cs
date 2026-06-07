using Rhino;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Rhino.PlugIns;
using Rhino.UI;

namespace RhinoPLTExporter;

/// <summary>
/// Main plugin class.  Inherits FileExportPlugIn so Rhino registers the
/// "HPGL/PLT Laser Cutter (*.plt)" entry in the Export file-type list.
/// </summary>
public class RhinoPLTExporterPlugin : FileExportPlugIn
{
    // ── Singleton ────────────────────────────────────────────────────────
    public static RhinoPLTExporterPlugin Instance { get; private set; } = null!;

    // Persisted options (survive within the Rhino session)
    internal ExportOptions LastOptions { get; set; } = new();

    public RhinoPLTExporterPlugin()
    {
        Instance = this;
    }

    // ── Plugin metadata ──────────────────────────────────────────────────
    public override PlugInLoadTime LoadTime => PlugInLoadTime.AtStartup;

    // ── File type registration ───────────────────────────────────────────

    protected override FileTypeList AddFileTypes(FileWriteOptions options)
    {
        // Index 0 — the only format this plugin exports
        var list = new FileTypeList();
        list.AddFileType(
            "HPGL/PLT Laser Cutter",
            new string[] { "plt" });
        return list;
    }

    // ── Core export ───────────────────────────────────────────────────────

    protected override WriteFileResult WriteFile(
        string filename,
        int index,
        RhinoDoc doc,
        FileWriteOptions fileOptions)
    {
        // ── 1. Show options dialog in interactive mode ────────────────────
        var options = new ExportOptions
        {
            ScaleFactor        = LastOptions.ScaleFactor,
            ChordToleranceMm   = LastOptions.ChordToleranceMm,
            DefaultPenNumber   = LastOptions.DefaultPenNumber,
            ExportSelectedOnly = LastOptions.ExportSelectedOnly,
            MirrorY            = LastOptions.MirrorY,
            OptimizePaths      = LastOptions.OptimizePaths,
        };

        if (!fileOptions.SuppressDialogBoxes)
        {
            var dlg = new ExportOptionsDialog(options);
            bool ok  = dlg.ShowModal(RhinoEtoApp.MainWindow);
            if (!ok) return WriteFileResult.Cancel;

            // Persist choices for next time
            LastOptions = options;
        }

        // ── 2. Collect geometry ──────────────────────────────────────────
        var rhinoObjects = GetExportObjects(doc, options);
        if (rhinoObjects.Count == 0)
        {
            RhinoApp.WriteLine("RhinoPLTExporter: No exportable objects found.");
            return WriteFileResult.Failure;
        }

        // ── 3. Convert Rhino unit → mm ───────────────────────────────────
        double unitScale = RhinoMath.UnitScale(doc.ModelUnitSystem, UnitSystem.Millimeters);

        // ── 4. Tessellate curves → 2-D polylines, grouped by pen ─────────
        var penPolylines = new Dictionary<int, List<List<(double X, double Y)>>>();

        foreach (var obj in rhinoObjects)
        {
            int pen = GetPenForObject(obj, doc, options);

            if (!penPolylines.ContainsKey(pen))
                penPolylines[pen] = new();

            var curves = ExtractCurves(obj, doc);
            foreach (var curve in curves)
            {
                var polyline = TessellateToXY(curve, doc, options, unitScale);
                if (polyline is { Count: >= 2 })
                    penPolylines[pen].Add(polyline);
            }
        }

        if (penPolylines.Values.All(list => list.Count == 0))
        {
            RhinoApp.WriteLine("RhinoPLTExporter: No valid 2-D curves to export.");
            return WriteFileResult.Failure;
        }

        // ── 5. Write PLT ─────────────────────────────────────────────────
        try
        {
            PLTWriter.Write(filename, penPolylines, options);
            RhinoApp.WriteLine($"RhinoPLTExporter: Wrote {filename}");
            return WriteFileResult.Success;
        }
        catch (Exception ex)
        {
            RhinoApp.WriteLine($"RhinoPLTExporter ERROR: {ex.Message}");
            return WriteFileResult.Failure;
        }
    }

    // ── Helpers: object collection ───────────────────────────────────────

    private static List<RhinoObject> GetExportObjects(RhinoDoc doc, ExportOptions options)
    {
        var result = new List<RhinoObject>();

        if (options.ExportSelectedOnly)
        {
            foreach (var obj in doc.Objects.GetSelectedObjects(false, false))
                result.Add(obj);
        }
        else
        {
            foreach (var obj in doc.Objects)
            {
                if (obj.IsHidden || obj.IsLocked) continue;
                if (!obj.Attributes.Visible)      continue;
                result.Add(obj);
            }
        }

        return result;
    }

    // ── Helpers: pen mapping ─────────────────────────────────────────────

    private static int GetPenForObject(RhinoObject obj, RhinoDoc doc, ExportOptions options)
    {
        int layerIndex = obj.Attributes.LayerIndex;
        if (layerIndex < 0) return options.DefaultPenNumber;

        // Layer index 0-7 → pen 1-8 (wraps for larger layer counts)
        return ExportOptions.LayerIndexToPen(layerIndex);
    }

    // ── Helpers: curve extraction ────────────────────────────────────────

    /// <summary>
    /// Returns all curves derivable from a RhinoObject:
    /// - CurveObject          → the curve itself
    /// - BrepObject           → all edge curves
    /// - HatchObject          → all loop curves
    /// </summary>
    private static List<Curve> ExtractCurves(RhinoObject obj, RhinoDoc doc)
    {
        var curves = new List<Curve>();

        switch (obj)
        {
            case CurveObject co:
                if (co.CurveGeometry is { } c) curves.Add(c);
                break;

            case BrepObject bo:
                foreach (var edge in bo.BrepGeometry.Edges)
                    curves.Add(edge.EdgeCurve);
                break;

            case HatchObject ho:
                foreach (var loop in ho.HatchGeometry.Get3dCurves(true))
                    curves.Add(loop);
                break;
        }

        return curves;
    }

    // ── Helpers: tessellation ────────────────────────────────────────────

    /// <summary>
    /// Projects a 3-D curve onto the World XY plane and discretises it into
    /// a list of 2-D points in millimetres.
    /// </summary>
    private static List<(double X, double Y)>? TessellateToXY(
        Curve curve,
        RhinoDoc doc,
        ExportOptions options,
        double unitScale)
    {
        if (curve == null) return null;

        // Convert chord tolerance from mm to model units for tessellation
        double tolInModelUnits = options.ChordToleranceMm / unitScale;

        // Rhino built-in: convert any curve to a polyline with given tolerance
        var polylineCurve = curve.ToPolyline(
            tolerance:           tolInModelUnits,
            angleTolerance:      RhinoMath.ToRadians(1.0),
            minimumLength:       0.0,
            maximumLength:       double.MaxValue);

        if (polylineCurve == null) return null;

        Polyline? pl;
        if (!polylineCurve.TryGetPolyline(out pl) || pl == null) return null;

        var result = new List<(double X, double Y)>(pl.Count);
        foreach (var pt in pl)
        {
            // Project to XY: discard Z, convert to mm
            result.Add((pt.X * unitScale, pt.Y * unitScale));
        }

        return result;
    }
}
