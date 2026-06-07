namespace RhinoPLTExporter;

/// <summary>
/// All user-configurable settings for a single PLT export operation.
/// This class is intentionally free of Rhino dependencies so it can be
/// serialised / unit-tested without a Rhino process.
/// </summary>
public class ExportOptions
{
    // ── Geometry ────────────────────────────────────────────────────────

    /// <summary>
    /// Multiplier applied to every coordinate before conversion to plotter
    /// units.  1.0 = true 1:1 scale.  Use 0.5 to output at half-size, etc.
    /// </summary>
    public double ScaleFactor { get; set; } = 1.0;

    /// <summary>
    /// Maximum chord deviation (in model millimetres) used when discretising
    /// NURBS curves and arcs into polylines.
    /// Smaller values → smoother curves, larger files.
    /// </summary>
    public double ChordToleranceMm { get; set; } = 0.1;

    // ── Object selection ────────────────────────────────────────────────

    /// <summary>
    /// When true, only the currently selected objects are exported.
    /// When false, all visible objects on unlocked layers are exported.
    /// </summary>
    public bool ExportSelectedOnly { get; set; } = true;

    // ── Machine quirks ──────────────────────────────────────────────────

    /// <summary>
    /// Flip the Y-axis in the output.  Some laser-cutter controllers treat
    /// positive Y as "towards the operator" rather than "away", which would
    /// mirror the design.  Enable this if your machine produces mirrored cuts.
    /// </summary>
    public bool MirrorY { get; set; } = false;

    /// <summary>
    /// Pen number written in the SP (Select Pen) command when no layer-based
    /// mapping applies (e.g. a curve on layer 0).  Valid range: 1–8.
    /// </summary>
    public int DefaultPenNumber { get; set; } = 1;

    // ── Output quality ──────────────────────────────────────────────────

    /// <summary>
    /// Reorder polylines using a nearest-neighbour heuristic to minimise
    /// total pen-up travel distance, reducing cut time.
    /// </summary>
    public bool OptimizePaths { get; set; } = true;

    // ── Constants ───────────────────────────────────────────────────────

    /// <summary>HPGL standard: 1 016 plotter units per inch.</summary>
    public const double PlotterUnitsPerInch = 1016.0;

    /// <summary>Millimetres per inch (exact).</summary>
    public const double MmPerInch = 25.4;

    /// <summary>Converts a millimetre value to plotter units.</summary>
    public static long MmToPlotterUnits(double mm)
        => (long)Math.Round(mm / MmPerInch * PlotterUnitsPerInch);

    /// <summary>
    /// Map a zero-based Rhino layer index to an HPGL pen number (1-8).
    /// Layers 0-7 map directly; layers ≥ 8 wrap back to 1-8.
    /// </summary>
    public static int LayerIndexToPen(int layerIndex)
        => (layerIndex % 8) + 1;
}
