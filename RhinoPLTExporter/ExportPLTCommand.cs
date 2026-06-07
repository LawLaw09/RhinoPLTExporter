using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;

namespace RhinoPLTExporter;

/// <summary>
/// Rhino command "ExportPLT".
/// The user can type it in the command line as an alternative to
/// File → Export.  Useful for macro / scripted workflows.
/// </summary>
[CommandStyle(Style.Hidden)]
public class ExportPLTCommand : Command
{
    public ExportPLTCommand() { Instance = this; }

    public static ExportPLTCommand Instance { get; private set; } = null!;

    public override string EnglishName => "ExportPLT";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        // ── 1. Prompt for file path ──────────────────────────────────────
        var saveDialog = new Rhino.UI.SaveFileDialog
        {
            Title      = "Export PLT / HPGL",
            DefaultExt = "plt",
            Filter     = "HPGL/PLT Files (*.plt)|*.plt|All Files (*.*)|*.*",
        };

        if (!saveDialog.ShowSaveDialog()) return Result.Cancel;

        string filePath = saveDialog.FileName;
        if (string.IsNullOrWhiteSpace(filePath)) return Result.Cancel;

        // ── 2. Options dialog ────────────────────────────────────────────
        var plugin  = RhinoPLTExporterPlugin.Instance;
        var options = new ExportOptions
        {
            ScaleFactor        = plugin.LastOptions.ScaleFactor,
            ChordToleranceMm   = plugin.LastOptions.ChordToleranceMm,
            DefaultPenNumber   = plugin.LastOptions.DefaultPenNumber,
            ExportSelectedOnly = plugin.LastOptions.ExportSelectedOnly,
            MirrorY            = plugin.LastOptions.MirrorY,
            OptimizePaths      = plugin.LastOptions.OptimizePaths,
        };

        if (mode == RunMode.Interactive)
        {
            var dlg = new ExportOptionsDialog(options);
            bool ok  = dlg.ShowModal(RhinoEtoApp.MainWindow);
            if (!ok) return Result.Cancel;
            plugin.LastOptions = options;
        }

        // ── 3. Re-use WriteFile pipeline via a temporary FileWriteOptions ─
        var fileWriteOptions = new Rhino.FileIO.FileWriteOptions
        {
            SuppressDialogBoxes = true,
            WriteSelectedObjectsOnly = options.ExportSelectedOnly
        };

        // Delegate to the plugin's WriteFile so all logic stays in one place.
        // We pass batchMode = true to skip showing the dialog a second time.
        var batchOptions = new Rhino.FileIO.FileWriteOptions
        {
            SuppressDialogBoxes      = true,
            WriteSelectedObjectsOnly = options.ExportSelectedOnly
        };

        // Temporarily override LastOptions so WriteFile uses the choices made above
        plugin.LastOptions = options;

        bool success = Rhino.RhinoDoc.ActiveDoc != null &&
                       TryWritePLT(filePath, doc, options);

        return success ? Result.Success : Result.Failure;
    }

    // ── Thin wrapper calling the same pipeline as Plugin.WriteFile ────────

    private static bool TryWritePLT(string filePath, RhinoDoc doc, ExportOptions options)
    {
        try
        {
            double unitScale = RhinoMath.UnitScale(doc.ModelUnitSystem, Rhino.UnitSystem.Millimeters);

            var penPolylines = new Dictionary<int, List<List<(double X, double Y)>>>();

            var objects = options.ExportSelectedOnly
                ? doc.Objects.GetSelectedObjects(false, false).ToList()
                : doc.Objects.Where(o => !o.IsHidden && !o.IsLocked && o.Attributes.Visible).ToList();

            foreach (var obj in objects)
            {
                int pen = ExportOptions.LayerIndexToPen(obj.Attributes.LayerIndex);
                if (!penPolylines.ContainsKey(pen)) penPolylines[pen] = new();

                var curves = ExtractCurves(obj);
                foreach (var curve in curves)
                {
                    double tol = options.ChordToleranceMm / unitScale;
                    var plCurve = curve.ToPolyline(tol, RhinoMath.ToRadians(1.0), 0, double.MaxValue);
                    if (plCurve == null) continue;
                    if (!plCurve.TryGetPolyline(out var pl) || pl == null) continue;

                    var pts = pl.Select(p => (p.X * unitScale, p.Y * unitScale)).ToList();
                    if (pts.Count >= 2) penPolylines[pen].Add(pts);
                }
            }

            PLTWriter.Write(filePath, penPolylines, options);
            RhinoApp.WriteLine($"RhinoPLTExporter: Exported to {filePath}");
            return true;
        }
        catch (Exception ex)
        {
            RhinoApp.WriteLine($"RhinoPLTExporter ERROR: {ex.Message}");
            return false;
        }
    }

    private static List<Rhino.Geometry.Curve> ExtractCurves(Rhino.DocObjects.RhinoObject obj)
    {
        var curves = new List<Rhino.Geometry.Curve>();
        switch (obj)
        {
            case Rhino.DocObjects.CurveObject co:
                if (co.CurveGeometry != null) curves.Add(co.CurveGeometry);
                break;
            case Rhino.DocObjects.BrepObject bo:
                foreach (var edge in bo.BrepGeometry.Edges)
                    curves.Add(edge.EdgeCurve);
                break;
            case Rhino.DocObjects.HatchObject ho:
                foreach (var loop in ho.HatchGeometry.Get3dCurves(true))
                    curves.Add(loop);
                break;
        }
        return curves;
    }
}
