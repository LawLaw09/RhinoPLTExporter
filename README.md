# RhinoPLTExporter — Rhino 8 PLT/HPGL Export Plugin

Exports Rhino 8 geometry to **PLT (HPGL)** format for laser cutters and pen plotters.  
The format appears natively in **File → Export** as *"HPGL/PLT Laser Cutter (*.plt)"*.

---

## ⚡ Quick Install (no build required)

1. Go to the [**Releases**](https://github.com/LawLaw09/RhinoPLTExporter/releases/latest) page.
2. Download **`RhinoPLTExporter.rhp`** from the latest release.
3. **Drag & drop** the `.rhp` file into any **Rhino 8** viewport.
4. Click **Yes** when Rhino asks to load the plugin.

That's it — *"HPGL/PLT Laser Cutter (*.plt)"* will now appear in **File → Export**.

---


## Prerequisites

| Requirement | Version |
|---|---|
| Rhino 3D | **8** (64-bit Windows) |
| Visual Studio | **2022** (any edition) |
| .NET SDK | **7.0** or **8.0** |

> **Rhino Plugin Templates** must be installed.  
> In Visual Studio: *Extensions → Manage Extensions* → search **McNeel Rhino** and install *RhinoCommon Plugin Templates*.

---

## Build

1. Open `RhinoPLTExporter.sln` in Visual Studio 2022.  
2. Set configuration to **Release | x64**.  
3. Press **Ctrl+Shift+B** (Build Solution).  
4. The compiled plugin is at:  
   ```
   RhinoPLTExporter\bin\x64\Release\net7.0-windows\RhinoPLTExporter.rhp
   ```

### Debug (F5)

Press **F5** — Visual Studio launches Rhino 8 with the plugin pre-loaded.  
Set breakpoints anywhere in the C# code and they will hit live inside Rhino.

> The launch path is configured in `RhinoPLTExporter.csproj`:
> ```
> $(ProgramFiles)\Rhino 8\System\Rhino.exe
> ```
> Adjust if Rhino is installed elsewhere.

---

## Install

**Drag & drop** `RhinoPLTExporter.rhp` into any Rhino 8 viewport, **or**:

1. In Rhino: `PlugInManager` → *Install…*
2. Browse to the `.rhp` file → Open.

Rhino will ask to load the plugin — click **Yes**.  
To auto-load on startup: tick *"Load plugin when Rhino starts"* in Plugin Manager.

---

## Using the Plugin

### Via File → Export

1. Select the curves/objects you want to cut.
2. **File → Export Selected** (or **Export**).
3. Choose file type **"HPGL/PLT Laser Cutter (*.plt)"**.
4. Fill in the options dialog and click **Export**.

### Via Command Line

Type `ExportPLT` in the Rhino command prompt.  
A save-file dialog appears, followed by the options dialog.

---

## Options Dialog

| Setting | Default | Description |
|---|---|---|
| **Scale factor** | `1.0` | Output scale. `0.5` = half size, `2.0` = double size |
| **Chord tolerance** | `0.1 mm` | Max deviation when converting curves to polylines |
| **Default pen number** | `1` | Pen used for objects on unmapped layers |
| **Export** | Selected only | Export selected objects or all visible |
| **Mirror Y axis** | Off | Flip Y for machines that mirror the design |
| **Optimize path order** | On | Nearest-neighbour reordering to reduce laser travel time |

---

## Layer → Pen Mapping

Rhino layers are automatically mapped to HPGL pen numbers:

| Rhino Layer Index | HPGL Pen |
|---|---|
| 0 (Default) | 1 |
| 1 | 2 |
| 2 | 3 |
| … | … |
| 7 | 8 |
| 8 | 1 (wraps) |

Most laser cutter software maps pen numbers to laser **power/speed profiles**,  
so organise your cut vs. engrave paths on different Rhino layers.

---

## PLT File Structure

```
IN;              ← Initialize
SP1;             ← Select Pen 1 (cut layer)
PU406,203;       ← Pen Up — move to start
PD812,203,812,609,406,609,406,203;  ← Pen Down — draw rectangle
SP2;             ← Select Pen 2 (engrave layer)
PU…
PD…
SP0;             ← Park pen
PU;              ← Safety pen-up
```

Coordinates are in **plotter units** (1 016 pu = 1 inch = 25.4 mm).

---

## Supported Geometry

| Rhino Object | Exported as |
|---|---|
| Lines, Polylines | Direct polyline |
| Arcs, Circles | Tessellated polyline (chord tolerance) |
| NURBS Curves | Tessellated polyline |
| Brep edges | Each edge as a polyline |
| Hatches | Loop curves as polylines |
| Surfaces, Meshes | Not exported (2-D cutting only) |

---

## Troubleshooting

**"No exportable objects found"**  
→ Make sure objects are selected (if *Export Selected Only* is on) and not hidden/locked.

**Wrong size on the machine**  
→ Check the Scale Factor in the dialog. Verify your Rhino model unit (Tools → Options → Units).

**Mirrored output**  
→ Enable *Mirror Y axis* in the options dialog.

**Curves look faceted**  
→ Reduce Chord Tolerance (e.g. from `0.1` to `0.02`).
