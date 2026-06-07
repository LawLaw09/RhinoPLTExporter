using Eto.Drawing;
using Eto.Forms;

namespace RhinoPLTExporter;

/// <summary>
/// Export options dialog built with Eto.Forms.
/// Works on both Windows and macOS Rhino without any WinForms dependency.
/// </summary>
public class ExportOptionsDialog : Dialog<bool>
{
    // ── Controls ────────────────────────────────────────────────────────
    private readonly NumericStepper _scaleStepper;
    private readonly NumericStepper _chordStepper;
    private readonly NumericStepper _defaultPenStepper;
    private readonly RadioButtonList _selectionMode;
    private readonly CheckBox _mirrorY;
    private readonly CheckBox _optimizePaths;

    // ── Result ──────────────────────────────────────────────────────────
    public ExportOptions Options { get; }

    // ── Constructor ─────────────────────────────────────────────────────
    public ExportOptionsDialog(ExportOptions initial)
    {
        Options = initial;

        Title      = "Export PLT / HPGL — Options";
        Resizable  = false;
        Padding    = new Padding(16);
        MinimumSize = new Size(380, 0);

        // ── Scale factor ────────────────────────────────────────────────
        _scaleStepper = new NumericStepper
        {
            Value     = initial.ScaleFactor,
            MinValue  = 0.001,
            MaxValue  = 1000.0,
            Increment = 0.1,
            DecimalPlaces = 4,
            ToolTip   = "1.0 = true 1:1 scale. 0.5 = half size."
        };

        // ── Chord tolerance ─────────────────────────────────────────────
        _chordStepper = new NumericStepper
        {
            Value     = initial.ChordToleranceMm,
            MinValue  = 0.001,
            MaxValue  = 10.0,
            Increment = 0.05,
            DecimalPlaces = 3,
            ToolTip   = "Maximum deviation (mm) when converting curves to polylines.\nSmaller = smoother but larger file."
        };

        // ── Default pen number ──────────────────────────────────────────
        _defaultPenStepper = new NumericStepper
        {
            Value     = initial.DefaultPenNumber,
            MinValue  = 1,
            MaxValue  = 8,
            Increment = 1,
            DecimalPlaces = 0,
            ToolTip   = "Pen number used for objects on unnamed/unmapped layers."
        };

        // ── Selection mode ──────────────────────────────────────────────
        _selectionMode = new RadioButtonList
        {
            Orientation = Orientation.Vertical,
            Items       = { "Selected objects only", "All visible objects" },
            SelectedIndex = initial.ExportSelectedOnly ? 0 : 1
        };

        // ── Checkboxes ──────────────────────────────────────────────────
        _mirrorY = new CheckBox
        {
            Text    = "Mirror Y axis",
            Checked = initial.MirrorY,
            ToolTip = "Flip the Y axis in the output.\nEnable if your machine produces mirrored cuts."
        };

        _optimizePaths = new CheckBox
        {
            Text    = "Optimize path order (reduce travel)",
            Checked = initial.OptimizePaths,
            ToolTip = "Reorder polylines to minimise pen-up travel and cut time."
        };

        // ── Buttons ─────────────────────────────────────────────────────
        var okButton = new Button { Text = "Export" };
        okButton.Click += (_, _) =>
        {
            ApplyToOptions();
            Close(true);
        };

        var cancelButton = new Button { Text = "Cancel" };
        cancelButton.Click += (_, _) => Close(false);

        DefaultButton = okButton;
        AbortButton   = cancelButton;

        // ── Layout ──────────────────────────────────────────────────────
        Content = new TableLayout
        {
            Spacing = new Size(8, 8),
            Rows =
            {
                MakeSection("Scale & Quality"),
                MakeRow("Scale factor",       _scaleStepper),
                MakeRow("Chord tolerance (mm)", _chordStepper),
                MakeRow("Default pen number", _defaultPenStepper),

                MakeSection("Objects to Export"),
                new TableRow(_selectionMode),

                MakeSection("Machine Options"),
                new TableRow(_mirrorY),
                new TableRow(_optimizePaths),

                new TableRow(new Panel()), // spacer

                new TableRow
                {
                    Cells =
                    {
                        new TableCell(new Panel(), scaleWidth: true),
                        new TableCell(cancelButton),
                        new TableCell(okButton)
                    }
                }
            }
        };
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    private static TableRow MakeSection(string title)
    {
        var lbl = new Label
        {
            Text  = title,
            Font  = new Font(SystemFont.Bold),
            TextColor = Colors.Gray
        };
        return new TableRow(lbl) { ScaleHeight = false };
    }

    private static TableRow MakeRow(string label, Control control)
    {
        return new TableRow(
            new Label { Text = label, VerticalAlignment = VerticalAlignment.Center },
            control
        );
    }

    private void ApplyToOptions()
    {
        Options.ScaleFactor        = _scaleStepper.Value;
        Options.ChordToleranceMm   = _chordStepper.Value;
        Options.DefaultPenNumber   = (int)_defaultPenStepper.Value;
        Options.ExportSelectedOnly = _selectionMode.SelectedIndex == 0;
        Options.MirrorY            = _mirrorY.Checked == true;
        Options.OptimizePaths      = _optimizePaths.Checked == true;
    }
}
