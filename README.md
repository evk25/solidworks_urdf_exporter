# SolidWorks to URDF Exporter

Authored and maintained by [Stephen Brawner](brawner@gmail.com). Past supporters include [PickNik Consulting](https://picknik.ai), Verb Surgical, Open Robotics, and Willow Garage. 

## Latest Release

**SolidWorks 2021**

https://github.com/ros/solidworks_urdf_exporter/releases/tag/1.6.1

**SolidWorks 2020**

https://github.com/ros/solidworks_urdf_exporter/releases/tag/1.6.0

**SolidWorks 2019 on 2018 SP 5**

https://github.com/ros/solidworks_urdf_exporter/releases/tag/1.5.1

## SolidWorks Version Requirements

1. The minimum required version of SolidWorks for use with this add-in is 2018 Service Pack 5. SolidWorks 2017 or earlier may work. See [this issue](https://github.com/ros/solidworks_urdf_exporter/issues/73).

## Usage

See the [ROS Wiki](http://wiki.ros.org/sw_urdf_exporter) and associated [tutorials](http://wiki.ros.org/sw_urdf_exporter/Tutorials).

## Development

1. Install Visual Studio 2017
1. Install .NET desktop development
    1. From Visual Studio: `Tools > Get Tools and Features...`
    1. Check `.NET desktop development` package
    1. Select `Modify`
1. Install the [SolidWorks API tools](https://help.solidworks.com/2019/english/api/sldworksapiprogguide/GettingStarted/SolidWorks_API_Getting_Started_Overview.htm)
1. Launch Visual Studio with admin privileges. Right click and select `Run as Administrator`
1. Open `sw2urdf/SW2URDF.sln`  
1. Enable Debugging
    1. Right click `SW2URDF` in the Solution Explorer
    1. Click the `Debug` Tab
    1. Ensure `Configuration:` is set to `Debug`
    1. Ensure `Start external program:` is pointing to the SolidWorks executable. For example `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe`

## Converting mesh format from 3dxml to dae

Executing the following command will convert the format of the exported mesh from 3DXML to DAE, and rewrite the URDF, allowing you to display colored meshes in visualization tools like RViz:

```bash
pip3 install scikit-robot -U
convert-urdf-mesh <URDF_PATH> --output <OUTPUT_URDF_PATH>
```

### Trouble Shooting

1. `AxImp.exe` error - Check the installation of the .Net Tools. If there is no error, install the Windows 10 SDK.
1. `Resourse.resx` error - Check if `sw2urdf/SW2URDF/Resources.resx` exists and is empty. If empty, delete this file then right click the `SW2URDF` in the Solution Explorer and select `Properties`. Navigate to the Resources tab and click the button to create a new file.

---

## SolidWorks 2026 Modernization & Bugfix Changelog (Commits Above `882169e`)

The commits below sit on top of upstream base commit `882169e` (`resolve SolidWorks interop assemblies via an overridable property (#204)`), organized atomically to simplify cherry-picking into focused upstream PRs.

### Suggested Upstream PR Groupings

| PR Theme | Commits | Notes |
| :--- | :--- | :--- |
| **1. SDK-Style `.NET 4.8` Build & Packaging** | `0b54303`, `658c9d4`, `c2c13da` | Independent build/installer modernization (`dotnet build` support, SW26 `api\redist` interops). |
| **2. Core Math, Utilities & Legacy Loading** | `b783d4a`, `71fb294` | Independent fixes to `MathOPS`, `Logger`, `Version`, and `SerialNode`. |
| **3. URDF Model, XML/ROS Writers, CSV & Package Generation** | `64e6739`, `2ed4e5d`, `8b32adf`, `0e330cc`, `357af42`, `9c65884`, `a6eff11` | `64e6739` introduces `Inertia.SetInertiaTensor` (used by `50d4896`); `a6eff11` omits `<axis>` on fixed joints and clears stale visual mesh filenames. |
| **4. Export Pipeline, Sub-Assembly STLs, Inertials & Joint Axes** | `690c2db`, `50d4896`, `07c09ee`, `6a9a1ac`, `49ce6d7`, `e6183c6`, `04b2258`, `79655d2` | `50d4896` depends on `64e6739` (`SetInertiaTensor`) and `690c2db` (`ExpandComponentsWithDescendants`); `07c09ee`, `6a9a1ac`, `49ce6d7`, `e6183c6`, and `79655d2` refine inertials (respecting SolidWorks mass overrides safely via v1 `IMassProperty` + Parallel Axis Theorem) and joint axes. |
| **5. SolidWorks Add-in, PropertyManager, WinForms & WPF Merge UI** | `fbcc844`, `0353472`, `7a6690e`, `a9abefb`, `760b0fb`, `2cca6bd`, `e58b7e0`, `942caf3`, `25c3552`, `6be32d7`, `5c744ca`, `566af8a`, `49e6eea`, `6296e27`, `f5c7329` | UI, PropertyManager lifecycle/layout/font/selection safety, TreeNode font disposal safety, Joint/Link page-switch guards, URDF Export Settings wizard page, lightweight component resolution, and SW26 `DestroyNotify2` event updates. |
| **6. Dedicated Collision Mesh Selection (`*_collision.STL`)** | `cf67d05`, `1fa8f2c`, `20179fd` | Optional per-link Collision Components selector in PropertyManager, `"Use selection geometry for collider"` toggle, Envelope collider export support, and `<collision>` omission when empty (builds on `50d4896` and `7a6690e`). |

---

### Commit-by-Commit Breakdown

#### 1. `0b54303` — `build(csproj): migrate SW2URDF and TestRunner to SDK-style net48`
- **Files:** `SW2URDF/SW2URDF.csproj`, `TestRunner/TestRunner.csproj`, deleted `SW2URDF/packages.config`, deleted `SW2URDF/URDF/ConfigVersion.cs`, deleted `SW2URDF/URDFWriter.cs`
- Migrates `SW2URDF` to SDK-style `Microsoft.NET.Sdk` with `<PackageReference>` and `Microsoft.NETFramework.ReferenceAssemblies.net48`, targeting `net48` (`x64`) so the solution builds cleanly via `dotnet build` without legacy Visual Studio workloads.
- Resolves SolidWorks interop DLLs from `$(SolidWorksDir)\api\redist` (used in SolidWorks 2026) with fallback to `$(SolidWorksDir)`, keeping `EmbedInteropTypes=True`.
- Makes post-build `RegAsm.exe` registration opt-in (`-p:RegisterAddin=true`) and removes dead unreferenced files (`URDFWriter.cs`, `URDF/ConfigVersion.cs`) that conflicted with SDK-style source globbing.

#### 2. `658c9d4` — `build(scripts): make UpdateVersionInfo.ps1 resilient to missing git`
- **Files:** `scripts/UpdateVersionInfo.ps1`
- Requires `-filename`, ensures parent output directories exist, falls back to `C:\Program Files\Git\cmd\git.exe` or `"unknown"` when `git` is not on `PATH`, and writes `VersionInfo.cs` as UTF-8.

#### 3. `c2c13da` — `build(install): update Inno Setup installer for Release builds and add deploy script`
- **Files:** `INSTALL/Install.iss`, added `scripts/Install-SW2URDF.ps1`
- Fixes `Install.iss` to package `x64\Release\*` recursively into `{commonpf64}\SW2URDF`, invoke `{dotnet4064}\RegAsm.exe` hidden, and properly escape registry GUID braces (`{{`).
- Adds `scripts/Install-SW2URDF.ps1` for local Administrator deployment and 64-bit `RegAsm.exe /codebase` registration.

#### 4. `b783d4a` — `fix(math): harden MathOPS geometry, transform, and norm calculations`
- **Files:** `SW2URDF/Utilities/MathOPS.cs`
- Evaluates projections from all 8 bounding-box corners in `ClosestPointOnLineWithinBox` and guards `ClosestPointOnLineToPoint` against zero-length direction vectors.
- Clamps `Math.Asin` input and widens gimbal-lock tolerance in `GetRPY` to prevent `NaN` from floating-point drift.
- Sets homogeneous transform element `m[3, 3] = 1.0` instead of reading SolidWorks scale `ArrayData[12]`, avoids mutating input arrays in `PNorm`, and adds null/bounds checks.

#### 5. `71fb294` — `fix(utils,legacy): harden logger setup, version lookup, and SerialNode loading`
- **Files:** `SW2URDF/Utilities/Logger.cs`, `SW2URDF/Versioning/Version.cs`, `SW2URDF/Legacy/SerialNode.cs`
- Makes `Logger.Setup()` thread-safe via double-checked locking with `MinimalLock` and `SpecialFolder.UserProfile`.
- Checks `AssemblyInformationalVersionAttribute` first in `Version.GetCommitVersion()` with `"unknown"` fallbacks.
- Populates `Link.Parent`/`Link.Children` and guards null collections in legacy `SerialNode` deserialization.

#### 6. `64e6739` — `fix(urdf): harden URDF model null safety, cloning, and inertia tensor handling`
- **Files:** `SW2URDF/URDF/{Axis,Calibration,Collision,Dynamics,Inertia,Joint,Limit,Link,LinkNode,Mimic,Origin,SafetyController,Texture,URDFElement,Visual}.cs`
- Adds null guards and safe `is double` numeric getters across URDF model classes.
- Fixes `Link.Clone()` child `Parent` pointers (`cloned` instead of `this`), `LinkNode.Clone()` metadata fields, and `LinkNode.RebuildLink()` parent references.
- Copies missing properties in `Link.SetSWComponents`, `Joint.SetJointNonKinematics` (`Mimic`), `Origin`, and `Texture`; skips `Visual`/`Collision` elements when mesh filenames are empty; unsets optional `Limit` when blank.
- Adds `Inertia.SetInertiaTensor(double[])` alongside bounds-checked `SetMomentMatrix(double[])`.

#### 7. `2ed4e5d` — `fix(ros,xml): harden URDF/package.xml writers and ROS launch generation`
- **Files:** `SW2URDF/URDF/PackageXMLWriter.cs`, `SW2URDF/URDF/Robot.cs`, `SW2URDF/URDF/URDFWriter.cs`, `SW2URDF/ROS/ROSFiles.cs`
- Implements `IDisposable` and `try/finally` writer cleanup on `URDFWriter`, `PackageXMLWriter`, and `Robot.WriteURDF()`, and escapes `--` in XML header comments.
- Separates `<maintainer>` from `<author>` in `package.xml` to match catkin/REP-140 ordering.
- Uses `Path.Combine`, `using`-disposed `XmlWriter`, null-safe string checks, and lowercase `respawn="true"` in `ROSFiles.cs`.

#### 8. `8b32adf` — `fix(csv): enforce invariant culture, add column mappings, and support Color import`
- **Files:** `SW2URDF/URDF/Color.cs`, `SW2URDF/URDF/URDFAttribute.cs`, `SW2URDF/URDFExport/CSV/CSVImportExport.cs`, `SW2URDF/URDFExport/CSV/ContextToColumns.cs`
- Switches `URDFAttribute` and `CsvWriter` number formatting/parsing to `CultureInfo.InvariantCulture`.
- Adds CSV column mappings for texture filename, child link name, and mimic joint attributes, and implements `Color.SetElementFromData` for RGBA CSV import.

#### 9. `690c2db` — `feat(export): expand sub-assembly descendants and harden SolidWorks component helpers`
- **Files:** `SW2URDF/URDFExport/CommonSwOperations.cs`
- Adds `ExpandComponentsWithDescendants` so `ShowComponents`/`HideComponents` recursively toggles child parts inside virtual or nested sub-assemblies during per-link mesh export.
- Fixes ignored selection `mark` forwarding, falls back to `GetSelectedObjectsComponent4`, formats binary PIDs as hex (`BitConverter.ToString`), and adds null/cast guards.

#### 10. `0e330cc` — `fix(serialization): use UTF-8 encoding, cache attribute definitions, and harden config I/O`
- **Files:** `SW2URDF/URDFExport/ConfigurationSerialization.cs`
- Switches XML config serialization/deserialization from ASCII to UTF-8, disposes XML readers, catches malformed XML/serialization exceptions, and accurately sets the `error` out-parameter.
- Caches SolidWorks `AttributeDef` registrations with a single retry on `COMException`, uses `GetFeatures(false)` for top-level attribute lookup, and populates `node.Link` even when initially null.

#### 11. `357af42` — `fix(package): normalize package paths, update CMakeLists template, and fix YAML joint list`
- **Files:** `SW2URDF/URDFExport/URDFPackage.cs`
- Normalizes package directory paths via `Path.Combine`, writes LF line endings in `CMakeLists.txt` (`cmake_minimum_required(VERSION 3.5)` + `textures` install dir), and fixes trailing commas in `joint_names.yaml`.

#### 12. `50d4896` — `fix(export): harden URDF/mesh export pipeline, subcomponent STL frames, and joint estimation`
- **Files:** `SW2URDF/URDFExport/ExportHelper.cs`, `SW2URDF/URDFExport/ExportHelperExtension.cs`
- **Subcomponent STL frame fix:** SolidWorks `SaveAs3` ignores `swExportOutputCoordinateSystem` when the coordinate system lives inside a subcomponent rather than the top-level assembly. `SaveSTL` now exports subcomponent-framed links in the global assembly origin and transforms all binary STL vertices and normals into the target subcomponent coordinate frame via `TransformAndCorrectSTLMesh` (with file-lock retry handling).
- **Lightweight reference geometry refresh:** Calls `UpdateReferenceGeometries()` at the start of `CreateRobotFromTreeView` so subcomponent coordinate systems and axes are recognized after lightweight component resolution.
- **Reference sketch & joint estimation fixes:** Ensures `referenceSketchName` is initialized when `base_link` uses an existing custom coordinate system (fixing `"Reference sketch  does not exist"` crashes), skips component-based axis estimation for `fixed` joints, fixes `CreateRefOrigin` `EXTSKETCHSEGMENT` selection, and wraps mate suppression/component fixing in `try/finally`.
- **Inertial & 3DXML fixes:** Fixes the `LocalizeLink` inertia similarity transform ($R^T I R$ via `SetInertiaTensor`), creates `Origin_global` before computing `base_link` inertia, adjusts only `Visual`/`Collision` origins in `Save3dxml`, recurses through fixed-frame children in `ExportFiles`, and updates single-part export to write `package.xml`.

#### 13. `fbcc844` — `fix(ui): harden WinForms export dialogs, numeric input, and live joint-type UI`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`, `SW2URDF/UI/AssemblyExportFormExtension.cs`, `SW2URDF/UI/PartExportForm.cs`
- Disposes file dialogs, GDI `Font` instances, and global/control event subscriptions on close.
- Makes `NumericalTextBoxKeyPress` selection-aware and culture-invariant; updates joint limit/unit indicators live when changing joint type; excludes self-references from mimic joint dropdowns; fixes `PartExportForm` collision origin loading.

#### 14. `0353472` — `fix(merge): fix WPF tree merge bindings, drag-and-drop, and link matching`
- **Files:** `SW2URDF/UI/TreeMergeWPF.xaml`, `SW2URDF/UI/TreeMergeWPF.xaml.cs`, `SW2URDF/UI/URDFTreeView.cs`, `SW2URDF/URDFExport/URDFMerge/TreeMerger.cs`, `SW2URDF/URDFExport/URDFMerge/URDFTreeCorrespondance.cs`
- Matches links via `(item?.Tag as Link)?.Name` instead of `FrameworkElement.Name` (allowing arbitrary URDF link names), preserves drag-and-drop hierarchy changes across `MergeAndUpdate()`, prevents duplicate drag-and-drop event subscriptions, and merges `Joint.Mimic`.

#### 15. `7a6690e` — `fix(export): fix PropertyManager control IDs, close lifecycle, and tree validation`
- **Files:** `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`
- Assigns distinct PropertyManager control IDs for joint name, axis, and joint-type controls (fixing ID collisions).
- Defers heavy robot build and WinForms dialog launch to `AfterClose()`, and skips duplicate `SaveActiveNode()` in `OnClose` during export so SolidWorks clearing the selection box on close does not wipe `base_link`'s components.
- Computes `PMTree.Height` in DPI-aware dialog units, refreshes reference geometries after resolving lightweight components, validates tree drag-and-drop against cycles, and fixes joint-name uniqueness and sibling-traversal bugs.

#### 16. `a9abefb` — `fix(sw): modernize SolidWorks event handlers and harden add-in lifecycle`
- **Files:** `SW2URDF/SW/EventHandling.cs`, `SW2URDF/SW/SwAddin.cs`
- Replaces deprecated SolidWorks `DestroyNotify` / `ComponentStateChangeNotify` / `RepaintNotify` hooks with `DestroyNotify2` (detaching only on `swDestroyNotifyDestroy`).
- Resolves lightweight assembly components upfront in `SetupAssemblyExporter()` before opening the PropertyManager so subcomponent coordinate systems and axes populate PropertyManager dropdowns immediately.
- Resolves menu icon paths relative to the add-in DLL, fixes `@&Tools` menu removal, validates `Save3` results, and hardens COM/registry teardown.

#### 17. `9c65884` — `test: open test model as swDocPART instead of swDocASSEMBLY`
- **Files:** `SW2URDF/Test/SW2URDFTest.cs`
- Passes `swDocPART` instead of `swDocASSEMBLY` when opening part test fixtures in `SW2URDFTest`.

#### 18. `07c09ee` — `fix(export): skip hidden components and bodies when computing inertial properties`
- **Files:** `SW2URDF/URDFExport/ExportHelperExtension.cs`
- Skips hidden components (`swComponentVisibilityState_e.swComponentHidden`) and hidden solid bodies (`!body.Visible`) in `GetBodies()` so exported link masses and inertias match SolidWorks' default Mass Properties and exclude hidden reference solids (such as sensor FOV cones).

#### 19. `6a9a1ac` — `fix(export): orient localized joint axes along positive coordinate axis (+Z right-hand rule)`
- **Files:** `SW2URDF/URDFExport/ExportHelperExtension.cs`
- Orients localized joint axes in `LocalizeAxis()` so the dominant coordinate component (prioritizing `+Z`) is positive, preventing arbitrary `±` sign flips caused by undirected SolidWorks `RefAxis` start/end parameterization and ensuring joints follow the right-hand rule around `+Z`.

#### 20. `49ce6d7` — `fix(urdf,export): omit inertial element on zero-body links unless explicitly specified`
- **Files:** `SW2URDF/URDF/{Inertial,Inertia,Mass,Origin}.cs`, `SW2URDF/URDFExport/ExportHelperExtension.cs`, `SW2URDF/UI/AssemblyExportFormExtension.cs`
- Unsets `Link.Inertial` when a link has no visible solid bodies or is a fixed frame, leaving Preview inertial textboxes blank by default and omitting `<inertial>` from exported URDF XML.
- Preserves explicit user overrides in the Preview dialog (including typing `"0"`), filling any remaining blank inertial sub-fields with `0.0` so required URDF attributes remain valid.

#### 21. `cf67d05` — `feat(export): add optional Collision Components selector for separate collision meshes`
- **Files:** `SW2URDF/URDF/Link.cs`, `SW2URDF/URDFExport/CSV/ContextToColumns.cs`, `SW2URDF/URDFExport/CommonSwOperations.cs`, `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`, `SW2URDF/URDFExport/ExportHelper.cs`
- Adds an optional **Collision Components** selection box (`Mark = 2`, secondary highlight color) to the PropertyManager below **Link Components (Visual & Inertial)** (`Mark = 1`).
- Persists `SWComponentPIDsCollision` on `Link` (backward-compatible with existing saved assembly configurations) and exports `SW Collision Components` in CSV files.
- Exports dedicated `meshes/<link>_collision.STL` (or `.3dxml`) files when collision components are selected—temporarily showing even CAD-hidden collider parts during export—while falling back to reusing the `<visual>` mesh whenever left empty.

#### 22. `760b0fb` — `fix(ui): detach TreeNode UI references before disposing PropertyManager fonts`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`, `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`
- Clears `NodeFont` and `ContextMenuStrip` recursively on `baseNode` in `ExportPropertyManager.AfterClose()` before disposing `fontRegular`, `fontBold`, and `docMenu`, preventing `System.ArgumentException: Parameter is not valid` (`Font.ToHfont()`) when `AssemblyExportForm` renders the tree.
- Defensively assigns `AssemblyExportForm`'s own `fontRegular` to `BaseNode` on construction and clears `NodeFont` before disposing fonts in `OnFormClosed`.

#### 23. `1fa8f2c` — `feat(export): add collider geometry toggle and omit empty collision tags`
- **Files:** `SW2URDF/URDF/Link.cs`, `SW2URDF/URDFExport/CommonSwOperations.cs`, `SW2URDF/URDFExport/ExportHelper.cs`, `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`
- Adds a per-link **"Use selection geometry for collider"** checkbox (default checked) in the PropertyManager, hiding the **Collision Components** selector until unchecked.
- Persists `UseCustomCollision` on `Link` with backward-compatible deserialization for existing configs that already had `SWComponentPIDsCollision`.
- When unchecked and the collider selector is left empty, clears `Collision.Geometry.Mesh.Filename` so `<collision>` is omitted from the exported URDF entirely.

#### 24. `2cca6bd` — `ui(export): move Load Configuration and Preview/Export controls below Link Tree`
- **Files:** `SW2URDF/URDFExport/ExportPropertyManager.cs`
- Moves **Load Configuration...**, the imported CSV label / recompute checkboxes, and **Preview and Export...** to the bottom of the PropertyManager page below the **Link Tree** control (`PMPage.AddControl2`).

#### 25. `e6183c6` — `fix(export,ui): populate numeric joint Axis X/Y/Z from selected reference axis in Preview`
- **Files:** `SW2URDF/URDFExport/ExportHelperExtension.cs`, `SW2URDF/UI/AssemblyExportFormExtension.cs`, `SW2URDF/UI/AssemblyExportForm.cs`
- Estimates and localizes explicitly selected reference axes in `EstimateGlobalJointFromRefGeometry` even if the initial joint type is `fixed`.
- Populates numeric `Axis X/Y/Z` textboxes in `AssemblyExportForm` whenever a reference axis is selected (computing and localizing from `AxisName` + `CoordinateSystemName` if still zero) and auto-fills `Axis X/Y/Z` when switching a joint's type away from `fixed`.

#### 26. `20179fd` — `fix(export): export Envelope collider components by toggling envelope state with direct-part fallback`
- **Files:** `SW2URDF/URDFExport/CommonSwOperations.cs`, `SW2URDF/URDFExport/ExportHelper.cs`
- Adds `includeEnvelopes` option to `ExpandComponentsWithDescendants`, enabled for explicit custom collision exports so simplified collider parts marked as SolidWorks Envelopes (excluded from assembly mass properties and BOM) are not filtered out.
- Temporarily disables Envelope state via `CompConfigProperties6` around `SaveAs3` and restores it in `finally`, with a direct single-component `ModelDoc2.Extension.SaveAs3` + frame-transform fallback if SolidWorks still emits a 0-triangle STL (e.g. for nested/virtual subassembly envelopes).
- Logs explicit warnings if no exportable components are found or if an exported STL has 0 triangles (`<= 84` bytes).

#### 27. `e58b7e0` — `fix(ui): avoid overwriting unpopulated link properties on Link page export`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`
- Explicitly selects and populates `base_link` when transitioning from the Joint Properties page to the Link Properties page (`ButtonJointNextClick`).
- Uses `previouslySelectedNode` (instead of `treeViewLinkProperties.SelectedNode`) in `FinishExport()` and `ButtonLinksPreviousClick()` so clicking Export without clicking a node in the Link tree can never save blank property boxes / default white color over an unpopulated link (which previously wiped the last-selected joint's link inertial and color).

#### 28. `942caf3` — `feat(export,ui): add URDF Export Settings page for relative paths and final URDF name`
- **Files:** `SW2URDF/URDFExport/URDFPackage.cs`, `SW2URDF/URDFExport/ExportHelper.cs`, `SW2URDF/UI/AssemblyExportForm.cs`
- Adds a 3rd wizard page (**URDF Export Settings**) after the Link Properties (visuals) page in `AssemblyExportForm`, moving **Export URDF Only...** and **Export URDF and Meshes...** to the final page.
- Adds **Final URDF / Robot Name** textbox (defaulting to the assembly name without `.SLDASM`), setting `<robot name="...">`, `<name>.urdf`, `<name>.csv`, and the default save folder name.
- Adds **Use relative mesh/texture paths (`../meshes/...`)** checkbox with live URI preview, writing `../meshes/...` and `../textures/...` relative to `urdf/<name>.urdf` instead of `package://<pkg>/...` URIs when checked.

#### 29. `25c3552` — `ui(export): use compact Segoe UI 7.5pt font in PropertyManager Link Tree`
- **Files:** `SW2URDF/URDFExport/ExportPropertyManager.cs`
- Sets `Tree.Font` (and `fontRegular`/`fontBold`) to `Segoe UI, 7.5pt` so the PropertyManager Link Tree matches SolidWorks's compact native UI text instead of WinForms's larger default `Microsoft Sans Serif`.

#### 30. `6be32d7` — `fix(ui): preserve DPI-scaled button bounds for Next and Export Settings buttons`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`
- Preserves `buttonLinksFinish`'s Designer DPI-scaled `Location`/`Size` when relabeling it to `"Next >"` and copies DPI-scaled `Location`/`Size`/`Anchor` from the Link page buttons onto the Export Settings page buttons so `"Next >"` and export buttons are never pushed off-screen under Windows DPI scaling.

#### 31. `5c744ca` — `fix(ui): stack Export Settings controls vertically in FlowLayoutPanel to prevent DPI overlap`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`
- Replaces hardcoded coordinates inside `groupBoxOutputSettings` with a vertical `FlowLayoutPanel` (`TopDown`, `AutoSize`), placing `textBoxUrdfName` directly underneath its label so labels and inputs never overlap at any Windows DPI scale.

#### 32. `566af8a` — `fix(ui): suppress TreeView AfterSelect during Joint-to-Link page switch to prevent wiping last link`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`
- Guards `TreeViewJointtreeAfterSelect` and `TreeViewLinkPropertiesAfterSelect` with `isSwitchingPages` while transferring nodes between `treeViewJointTree` and `treeViewLinkProperties`.
- Fixes a bug where `treeViewJointTree.Nodes.Remove(node)` fired `TreeViewJointtreeAfterSelect` for each remaining node down to the last top-level link (e.g., `rotor4_link`), leaving `previouslySelectedNode` pointing to that last link so the first `TreeViewLinkPropertiesAfterSelect` saved blank link property boxes over it (unsetting its `<inertial>` and resetting its color to white).

#### 33. `49e6eea` — `fix(ui): guard Cancel/Close/Previous transitions and PartExportForm load against state loss`
- **Files:** `SW2URDF/UI/AssemblyExportForm.cs`, `SW2URDF/UI/AssemblyExportFormExtension.cs`, `SW2URDF/UI/PartExportForm.cs`
- Guards `Button_Joint_Cancel_Click` and `OnFormClosed` node transfers with `isSwitchingPages = true` so removing joint nodes cannot trigger cascading `AfterSelect` events or leave `BaseNode.Nodes` detached when closing via the window `X` button.
- Re-selects and populates the first joint node in `ButtonLinksPreviousClick` so returning from Link Properties to Joint Properties never silently drops subsequent joint edits.
- Sets `childLink.Parent = Link` in `CreateLinkFromLinkNode` and loads `Texture.wFilename` and `STLQualityFine` in `PartExportFormLoad`.

#### 34. `6296e27` — `fix(export): preserve PropertyManager selections on close, sync child count, focus collider box, and fix drag root fallback`
- **Files:** `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`
- Syncs `SWComponents` and `SWComponentsCollision` live in `OnSelectionboxListChanged` and calls `SaveActiveNode(includeSelections: false)` in `OnClose` so closing via SolidWorks's green OK checkmark or Cancel never wipes the active link's components after SolidWorks clears selection boxes.
- Synchronizes `PMNumberBoxChildCount` (guarded against re-entrancy) on right-click Add/Remove Child, focuses `PMSelectionCollision` when unchecking `"Use selection geometry for collider"`, and uses `Tree.Nodes[0]` instead of `Tree.TopNode` for drag-and-drop whitespace fallback.

#### 35. `a6eff11` — `fix(urdf,export): omit axis element on fixed joints and clear stale visual mesh filename before export`
- **Files:** `SW2URDF/URDF/Joint.cs`, `SW2URDF/URDFExport/ExportHelper.cs`
- Overrides `Joint.WriteURDF` to omit `<axis>` on `fixed` joints (avoiding `<axis xyz="0 0 0" />` errors in strict URDF validators) and resets `link.Visual.Geometry.Mesh.Filename = null` before export so failed/empty visual exports never emit stale mesh references.

#### 36. `f5c7329` — `fix(export): guard OnSelectionboxListChanged during programmatic selection to prevent link component shifting`
- **Files:** `SW2URDF/URDFExport/ExportPropertyManager.cs`, `SW2URDF/URDFExport/ExportPropertyManagerExtension.cs`
- Guards `OnSelectionboxListChanged` with `isPopulatingSelections` during `FillPropertyManager()`, `HandleUseSelectionForCollisionChanged()`, and `OnClose()`, and guards `PMNumberBoxChildCount.Value` updates in `FillPropertyManager()` with `updatingChildCountBox`.
- Fixes a regression from `6296e27` where SolidWorks firing `OnSelectionboxListChanged` synchronously inside `FillPropertyManager(node)` (before `previouslySelectedNode` was updated to `node`) overwrote the previous link's `SWComponents` with the newly selected link's components, shifting component assignments by 1 link.

#### 37. `04b2258` — `fix(export): use MassProperty2 with Component2 SelectedItems to respect SolidWorks mass overrides`
- **Files:** `SW2URDF/URDFExport/ExportHelperExtension.cs`
- Switches `ComputeInertialProperties` to prefer SolidWorks `CreateMassProperty2()` (`IMassProperty2`) with `UseSystemUnits = true`, `IncludeHiddenBodiesOrComponents = false`, and `SelectedItems = Component2[]` so part and subassembly Override Mass Properties (mass, CoM, and inertia) are respected identically to *Evaluate → Mass Properties*, with automatic fallback to the legacy `AddBodies` path if unavailable.

#### 38. `79655d2` — `fix(export): replace IMassProperty2 with crash-safe v1 IMassProperty + Parallel Axis Theorem for mass overrides`
- **Files:** `SW2URDF/URDFExport/ExportHelperExtension.cs`
- Replaces `IMassProperty2` (whose `SetCoordinateSystem(object)` / `SelectedItems` COM calls triggered a native SolidWorks crash) with a crash-safe per-component v1 `IMassProperty` aggregator combined via the Parallel Axis Theorem whenever any visible component in a link has `OverrideMass`, `OverrideCenterOfMass`, or `OverrideMomentsOfInertia` enabled, while keeping the existing body-based path for links without overrides.

