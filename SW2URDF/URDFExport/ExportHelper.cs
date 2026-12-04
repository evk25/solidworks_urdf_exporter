/*
Copyright (c) 2015 Stephen Brawner

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.  IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
*/

using MathNet.Numerics.LinearAlgebra;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SW2URDF.ROS;
using SW2URDF.URDF;
using SW2URDF.URDFExport.CSV;
using SW2URDF.Utilities;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Xml.Serialization;

namespace SW2URDF.URDFExport
{
    // This class contains a long list of methods that are used throughout the export process.
    // Methods for building links and joints are contained in here.
    // Many of the methods are overloaded, but seek to reduce repeated code as much as possible
    // (i.e. the overloaded methods call eachother).
    // These methods are used by the PartExportForm, the AssemblyExportForm and the PropertyManager Page
    public partial class ExportHelper
    {
        #region class variables

        private static readonly log4net.ILog logger = Logger.GetLogger();

        [XmlIgnore]
        public ISldWorks iSwApp = null;

        [XmlIgnore]
        private bool mBinary;

        private bool mshowInfo;
        private bool mSTLPreview;
        private bool mTranslateToPositive;
        private bool mSaveComponentsIntoOneFile;
        private int mSTLUnits;
        private int mSTLQuality;
        private double mHideTransitionSpeed;
        private string mFileSaveAsCoordinateSystem;
        private string mExportOutputCoordinateSystem;

        private UserProgressBar progressBar;

        [XmlIgnore]
        public ModelDoc2 ActiveSWModel;

        [XmlIgnore]
        public MathUtility swMath;

        [XmlIgnore]
        public Object SWMathPID
        { get; set; }

        public Robot URDFRobot
        { get; set; }

        public string PackageName
        { get; set; }

        public string URDFName
        { get; set; }

        public bool UseRelativeMeshPaths
        { get; set; }

        public string SavePath
        { get; set; }

        public readonly List<Link> Links;

        private readonly List<string> ReferenceCoordinateSystemNames;
        private readonly List<string> ReferenceAxesNames;

        private bool ComputeInertialValues;
        private bool ComputeVisualCollision;
        private bool ComputeJointKinematics;
        private bool ComputeJointLimits;

        #endregion class variables

        // Constructor for SW2URDF Exporter class
        public ExportHelper(SldWorks iSldWorksApp)
        {
            Links = new List<Link>();
            ConstructExporter(iSldWorksApp);
            iSwApp?.GetUserProgressBar(out progressBar);

            SavePath = System.Environment.ExpandEnvironmentVariables("%HOMEDRIVE%%HOMEPATH%");
            PackageName = ActiveSWModel != null ? ActiveSWModel.GetTitle() : "";

            ReferenceCoordinateSystemNames = ActiveSWModel != null ? FindRefGeoNames("CoordSys") : new List<string>();
            ReferenceAxesNames = ActiveSWModel != null ? FindRefGeoNames("RefAxis") : new List<string>();

            ComputeInertialValues = true;
            ComputeVisualCollision = true;
            ComputeJointKinematics = true;
            ComputeJointLimits = true;
        }

        public void SetComputeInertial(bool computeInertial)
        {
            ComputeInertialValues = computeInertial;
        }

        public void SetComputeVisualCollision(bool computeVisual)
        {
            ComputeVisualCollision = computeVisual;
        }

        public void SetComputeJointKinematics(bool computeKinematics)
        {
            ComputeJointKinematics = computeKinematics;
        }

        public void SetComputeJointLimits(bool computeJointLimits)
        {
            ComputeJointLimits = computeJointLimits;
        }

        private void ConstructExporter(SldWorks iSldWorksApp)
        {
            iSwApp = iSldWorksApp;
            ActiveSWModel = iSwApp?.ActiveDoc as ModelDoc2;
            swMath = iSwApp?.GetMathUtility();
        }

        #region Export Methods

        // Beginning method for exporting the full package
        public void ExportRobot(bool exportSTL = true, MeshExportFormat meshFormat = MeshExportFormat.STL)
        {
            if (ActiveSWModel == null)
            {
                logger.Error("ActiveSWModel is null; cannot export robot");
                return;
            }
            if (URDFRobot == null || URDFRobot.BaseLink == null)
            {
                logger.Error("URDFRobot or BaseLink is null; cannot export robot");
                return;
            }

            //Setting up the progress bar
            logger.Info("Beginning the export process");
            int progressBarBound = CommonSwOperations.GetCount(URDFRobot.BaseLink);
            iSwApp.GetUserProgressBar(out progressBar);
            progressBar?.Start(0, progressBarBound, "Creating package directories");

            bool prefsSaved = false;
            try
            {
                //Creating package directories
                logger.Info("Creating package directories with name " + PackageName + " and save path " + SavePath);
                URDFPackage package = new URDFPackage(PackageName, SavePath, UseRelativeMeshPaths);
                package.CreateDirectories();
                string urdfName = !string.IsNullOrWhiteSpace(URDFName) ? URDFName.Trim() : PackageName;
                URDFRobot.Name = urdfName;
                string windowsURDFFileName = package.WindowsRobotsDirectory + URDFRobot.Name + ".urdf";
                string windowsCSVFileName = package.WindowsRobotsDirectory + URDFRobot.Name + ".csv";
                string windowsPackageXMLFileName = package.WindowsPackageDirectory + "package.xml";

                //Create CMakeLists
                logger.Info("Creating CMakeLists.txt at " + package.WindowsCMakeLists);
                package.CreateCMakeLists();

                //Create Config joint names, not sure how this is used...
                logger.Info("Creating joint names config at " + package.WindowsConfigYAML);
                package.CreateConfigYAML(URDFRobot.GetJointNames(false));

                //Creating package.xml file
                logger.Info("Creating package.xml at " + windowsPackageXMLFileName);
                PackageXMLWriter packageXMLWriter = new PackageXMLWriter(windowsPackageXMLFileName);
                using (packageXMLWriter.writer)
                {
                    PackageXML packageXML = new PackageXML(PackageName);
                    packageXML.WriteElement(packageXMLWriter);
                }

                //Creating RVIZ launch file
                Rviz rviz = new Rviz(PackageName, URDFRobot.Name + ".urdf");
                logger.Info("Creating RVIZ launch file in " + package.WindowsLaunchDirectory);
                rviz.WriteFiles(package.WindowsLaunchDirectory);

                //Creating Gazebo launch file
                Gazebo gazebo = new Gazebo(URDFRobot.Name, PackageName, URDFRobot.Name + ".urdf");
                logger.Info("Creating Gazebo launch file in " + package.WindowsLaunchDirectory);

                gazebo.WriteFile(package.WindowsLaunchDirectory);

                //Customizing STL preferences to how I want them
                logger.Info("Saving existing STL preferences");
                SaveUserPreferences();
                prefsSaved = true;

                logger.Info("Modifying STL preferences");
                SetSTLExportPreferences();

                //Saving part as STL mesh
                AssemblyDoc assyDoc = ActiveSWModel as AssemblyDoc;
                if (assyDoc == null)
                {
                    logger.Error("ActiveSWModel is not an AssemblyDoc; cannot export robot");
                    return;
                }
                object[] components = assyDoc.GetComponents(false) as object[];
                List<string> hiddenComponents = components != null
                    ? CommonSwOperations.FindHiddenComponents(components)
                    : new List<string>();
                logger.Info("Found " + hiddenComponents.Count + " hidden components " + String.Join(", ", hiddenComponents));
                logger.Info("Hiding all components");
                ActiveSWModel.Extension.SelectAll();
                ActiveSWModel.HideComponent2();

                bool success = false;
                HashSet<string> hiddenComponentSet = new HashSet<string>(hiddenComponents);
                try
                {
                    logger.Info("Beginning individual files export");
                    int count = 0;
                    ExportFiles(URDFRobot.BaseLink, package, ref count, exportSTL, meshFormat, hiddenComponentSet);
                    success = true;
                }
                catch (Exception e)
                {
                    logger.Error("An exception was thrown attempting to export the URDF", e);
                }
                finally
                {
                    logger.Info("Showing all components except previously hidden components");
                    CommonSwOperations.ShowAllComponents(ActiveSWModel, hiddenComponents);
                }

                if (!success)
                {
                    MessageBox.Show("Exporting the URDF failed unexpectedly. Email your maintainer " +
                        "with the log file found at " + Logger.GetFileName());
                    return;
                }

                logger.Info("Writing URDF file to " + windowsURDFFileName);
                URDFWriter uWriter = new URDFWriter(windowsURDFFileName);
                using (uWriter.writer)
                {
                    URDFRobot.WriteURDF(uWriter.writer);
                }

                ImportExport.WriteRobotToCSV(URDFRobot, windowsCSVFileName);

                logger.Info("Copying log file");
                CopyLogFile(package);
            }
            finally
            {
                if (prefsSaved)
                {
                    logger.Info("Resetting STL preferences");
                    ResetUserPreferences();
                }
                progressBar?.End();
            }
        }

        public List<string> GetJointNames()
        {
            List<string> jointNames = new List<string>();

            Queue<Link> queue = new Queue<Link>();
            queue.Enqueue(URDFRobot.BaseLink);
            while (queue.Count > 0)
            {
                Link current = queue.Dequeue();
                if (current.Parent != null)
                {
                    jointNames.Add(current.Joint.Name);
                }

                foreach (Link child in current.Children)
                {
                    queue.Enqueue(child);
                }
            }

            return jointNames;
        }

        //Recursive method for exporting each link (and writing it to the URDF)
        private void ExportFiles(Link link, URDFPackage package, ref int count, bool exportSTL = true,
            MeshExportFormat meshFormat = MeshExportFormat.STL, HashSet<string> hiddenComponentNames = null)
        {
            progressBar?.UpdateProgress(count);
            progressBar?.UpdateTitle("Exporting mesh: " + link.Name);
            logger.Info("Exporting link: " + link.Name);
            count += 1;

            // Iterate through each child and export its files (always recurse even for fixed frames)
            logger.Info("Link " + link.Name + " has " + link.Children.Count + " children");
            foreach (Link child in link.Children)
            {
                ExportFiles(child, package, ref count, exportSTL, meshFormat, hiddenComponentNames);
            }

            bool hasVisualComponents = link.SWComponents != null && link.SWComponents.Count > 0;
            bool useCustomCollisionComponents = !link.UseSelectionForCollision &&
                link.SWComponentsCollision != null && link.SWComponentsCollision.Count > 0;

            // Reset visual and collision filenames before export so failed or omitted meshes never keep stale values
            if (link.Visual?.Geometry?.Mesh != null)
            {
                link.Visual.Geometry.Mesh.Filename = null;
            }

            if (link.Collision?.Geometry?.Mesh != null)
            {
                link.Collision.Geometry.Mesh.Filename = null;
            }

            if (!link.isFixedFrame && (hasVisualComponents || useCustomCollisionComponents))
            {
                // Copy the texture file (if it was specified) to the textures directory
                if (hasVisualComponents && !String.IsNullOrWhiteSpace(link.Visual.Material.Texture.wFilename))
                {
                    if (File.Exists(link.Visual.Material.Texture.wFilename))
                    {
                        link.Visual.Material.Texture.Filename =
                            package.TexturesDirectory + Path.GetFileName(link.Visual.Material.Texture.wFilename);
                        string textureSavePath =
                            package.WindowsTexturesDirectory + Path.GetFileName(link.Visual.Material.Texture.wFilename);
                        File.Copy(link.Visual.Material.Texture.wFilename, textureSavePath, true);
                    }
                }

                // Create the mesh filenames. Sanitize invalid filename characters.
                string linkName = link.Name;
                foreach (char c in Path.GetInvalidFileNameChars())
                {
                    linkName = linkName.Replace(c, '_');
                }
                string ext = (meshFormat == MeshExportFormat.THREEDXML) ? ".3dxml" : ".STL";
                string meshFilename = package.MeshesDirectory + linkName + ext;
                string windowsMeshFileName = package.WindowsMeshesDirectory + linkName + ext;

                bool visualMeshSaved = false;
                if (hasVisualComponents)
                {
                    visualMeshSaved = !exportSTL || ((meshFormat == MeshExportFormat.THREEDXML)
                        ? Save3dxml(link, link.SWComponents, windowsMeshFileName, hiddenComponentNames, adjustVisualOrigin: true, adjustCollisionOrigin: link.UseSelectionForCollision)
                        : SaveSTL(link, link.SWComponents, windowsMeshFileName, hiddenComponentNames));
                    if (visualMeshSaved)
                    {
                        link.Visual.Geometry.Mesh.Filename = meshFilename;
                    }
                }

                if (useCustomCollisionComponents)
                {
                    string collisionMeshFilename = package.MeshesDirectory + linkName + "_collision" + ext;
                    string windowsCollisionMeshFileName = package.WindowsMeshesDirectory + linkName + "_collision" + ext;

                    // Do not filter out hiddenComponentNames or Envelope components when exporting explicitly
                    // selected collision components so users can keep simplified collider parts hidden and/or
                    // marked as Envelopes (excluded from assembly mass properties and BOM) during normal CAD work.
                    bool collisionMeshSaved = !exportSTL || ((meshFormat == MeshExportFormat.THREEDXML)
                        ? Save3dxml(link, link.SWComponentsCollision, windowsCollisionMeshFileName, null, adjustVisualOrigin: false, adjustCollisionOrigin: true, includeEnvelopes: true)
                        : SaveSTL(link, link.SWComponentsCollision, windowsCollisionMeshFileName, null, includeEnvelopes: true));
                    if (collisionMeshSaved)
                    {
                        link.Collision.Geometry.Mesh.Filename = collisionMeshFilename;
                    }
                }
                else if (link.UseSelectionForCollision && visualMeshSaved)
                {
                    link.Collision.Geometry.Mesh.Filename = meshFilename;
                }
            }
        }

        private bool Save3dxml(Link link, List<Component2> sourceComponents, string windowsMeshFilename,
            HashSet<string> hiddenComponentNames = null, bool adjustVisualOrigin = true, bool adjustCollisionOrigin = true,
            bool includeEnvelopes = false)
        {
            int errors = 0;
            int warnings = 0;

            string coordsysName = link.Joint.CoordinateSystemName ?? "";

            logger.Info(link.Name + ": Exporting 3dxml with coordinate frame " + coordsysName);

            Dictionary<string, string> names = GetComponentRefGeoNames(coordsysName);
            ModelDoc2 ActiveDoc = ActiveSWModel;

            logger.Info(link.Name + ": Reference geometry name " + names["component"]);

            List<Component2> componentsToShow =
                CommonSwOperations.ExpandComponentsWithDescendants(sourceComponents, hiddenComponentNames, includeEnvelopes);
            logger.Info(link.Name + ": Showing " + componentsToShow.Count + " components (from " +
                (sourceComponents?.Count ?? 0) + " link components) for mesh export");

            List<Component2> toggledEnvelopes = includeEnvelopes
                ? TemporarilyDisableEnvelopes(ActiveDoc as AssemblyDoc, componentsToShow)
                : new List<Component2>();
            bool saved = false;
            try
            {
                CommonSwOperations.ShowComponents(ActiveSWModel, componentsToShow);

                int saveOptions = (int)swSaveAsOptions_e.swSaveAsOptions_Silent |
                    (int)swSaveAsOptions_e.swSaveAsOptions_Copy;
                SetLinkSpecificSTLPreferences(names["geo"], link.STLQualityFine, ActiveDoc);

                logger.Info("Saving 3dxml to " + windowsMeshFilename);

                // Adjust only Visual and/or Collision origins; do not call LocalizeLink on Inertial
                // (assembly links already have Inertial computed in the joint coordinate frame).
                if (!string.IsNullOrEmpty(coordsysName))
                {
                    MathTransform coordSysTransform = GetCoordinateSystemTransform(coordsysName);
                    if (coordSysTransform != null)
                    {
                        Matrix<double> globalTransformInverse = MathOps.GetTransformation(coordSysTransform).Inverse();

                        if (adjustVisualOrigin)
                        {
                            Matrix<double> linkVisualTransform =
                                MathOps.GetTransformation(link.Visual.Origin.GetXYZ(), link.Visual.Origin.GetRPY());
                            Matrix<double> localVisualTransform = globalTransformInverse * linkVisualTransform;
                            link.Visual.Origin.SetXYZ(MathOps.GetXYZ(localVisualTransform));
                            link.Visual.Origin.SetRPY(MathOps.GetRPY(localVisualTransform));
                        }

                        if (adjustCollisionOrigin)
                        {
                            Matrix<double> linkCollisionTransform =
                                MathOps.GetTransformation(link.Collision.Origin.GetXYZ(), link.Collision.Origin.GetRPY());
                            Matrix<double> localCollisionTransform = globalTransformInverse * linkCollisionTransform;
                            link.Collision.Origin.SetXYZ(MathOps.GetXYZ(localCollisionTransform));
                            link.Collision.Origin.SetRPY(MathOps.GetRPY(localCollisionTransform));
                        }
                    }
                    else
                    {
                        logger.Warn("coordSysTransform was null : " + coordsysName);
                    }
                }

                saved = ActiveDoc.Extension.SaveAs3(windowsMeshFilename,
                    (int)swSaveAsVersion_e.swSaveAsCurrentVersion, saveOptions, null, null, ref errors, ref warnings);

                if (!saved || errors != 0 || warnings != 0)
                {
                    logger.Warn("Exporting 3dxml for link " + link.Name + " failed with error " + errors +
                        " or warnings " + warnings);
                }
            }
            finally
            {
                CommonSwOperations.HideComponents(ActiveSWModel, componentsToShow);
                RestoreEnvelopes(ActiveDoc as AssemblyDoc, toggledEnvelopes);
            }
            return saved && errors == 0;
        }

        private bool SaveSTL(Link link, List<Component2> sourceComponents, string windowsMeshFilename,
            HashSet<string> hiddenComponentNames = null, bool includeEnvelopes = false)
        {
            int errors = 0;
            int warnings = 0;

            string coordsysName = link.Joint.CoordinateSystemName ?? "";

            logger.Info(link.Name + ": Exporting STL with coordinate frame " + coordsysName);

            Dictionary<string, string> names = GetComponentRefGeoNames(coordsysName);
            ModelDoc2 ActiveDoc = ActiveSWModel;

            logger.Info(link.Name + ": Reference geometry name " + names["component"]);

            List<Component2> componentsToShow =
                CommonSwOperations.ExpandComponentsWithDescendants(sourceComponents, hiddenComponentNames, includeEnvelopes);
            logger.Info(link.Name + ": Showing " + componentsToShow.Count + " components (from " +
                (sourceComponents?.Count ?? 0) + " link components) for mesh export");
            if (componentsToShow.Count == 0 && sourceComponents != null && sourceComponents.Count > 0)
            {
                logger.Warn(link.Name + ": No exportable components found (check if selected components are suppressed).");
            }

            bool isSubcomponentCoordSys = !string.IsNullOrEmpty(names["component"]);
            Matrix<double> globalToLocal = null;
            if (isSubcomponentCoordSys)
            {
                MathTransform coordSysTransform = GetCoordinateSystemTransform(coordsysName);
                if (coordSysTransform != null)
                {
                    globalToLocal = MathOps.GetTransformation(coordSysTransform).Inverse();
                    logger.Info(link.Name + ": Using post-export STL transform for subcomponent coordinate frame " + coordsysName);
                }
                else
                {
                    logger.Warn(link.Name + ": Could not resolve subcomponent coordinate frame " + coordsysName + "; exporting in assembly origin.");
                }
            }

            List<Component2> toggledEnvelopes = includeEnvelopes
                ? TemporarilyDisableEnvelopes(ActiveDoc as AssemblyDoc, componentsToShow)
                : new List<Component2>();
            bool saved = false;
            try
            {
                CommonSwOperations.ShowComponents(ActiveSWModel, componentsToShow);

                int saveOptions = (int)swSaveAsOptions_e.swSaveAsOptions_Silent |
                    (int)swSaveAsOptions_e.swSaveAsOptions_Copy;
                // SolidWorks STL export only recognizes top-level coordinate systems; for subcomponent
                // coordinate systems, export in the default global assembly frame ("") and transform the
                // binary STL vertices/normals into the subcomponent coordinate frame directly.
                SetLinkSpecificSTLPreferences(globalToLocal != null ? "" : names["geo"], link.STLQualityFine, ActiveDoc);

                logger.Info("Saving STL to " + windowsMeshFilename);
                saved = ActiveDoc.Extension.SaveAs3(windowsMeshFilename,
                    (int)swSaveAsVersion_e.swSaveAsCurrentVersion, saveOptions, null, null, ref errors, ref warnings);
                if (!saved || errors != 0 || warnings != 0)
                {
                    logger.Warn("Exporting STL for link " + link.Name + " failed with error " + errors +
                        " or warnings " + warnings);
                }
            }
            finally
            {
                CommonSwOperations.HideComponents(ActiveSWModel, componentsToShow);
                RestoreEnvelopes(ActiveDoc as AssemblyDoc, toggledEnvelopes);
            }

            // Fallback: if SolidWorks still wrote an empty 0-triangle STL for a single envelope part
            // (e.g. a virtual/nested subassembly envelope that refused CompConfigProperties6), export
            // the part's own ModelDoc2 directly and transform into the target link coordinate frame.
            bool hasGeometry = saved && errors == 0 && File.Exists(windowsMeshFilename) &&
                new FileInfo(windowsMeshFilename).Length > 84;
            if (!hasGeometry && includeEnvelopes && componentsToShow.Count == 1)
            {
                if (TryExportSingleComponentSTL(componentsToShow[0], coordsysName, link.STLQualityFine, windowsMeshFilename))
                {
                    return true;
                }
            }

            bool corrected = saved && errors == 0 && (globalToLocal != null
                ? TransformAndCorrectSTLMesh(windowsMeshFilename, globalToLocal)
                : CorrectSTLMesh(windowsMeshFilename));
            if (!corrected)
            {
                logger.Warn("There was an issue exporting the STL for " + link.Name + ". It " +
                    "may not be readable by CAD programs that aren't SolidWorks");
            }
            bool fileValid = saved && errors == 0 && File.Exists(windowsMeshFilename) && new FileInfo(windowsMeshFilename).Length > 84;
            if (!fileValid && File.Exists(windowsMeshFilename) && new FileInfo(windowsMeshFilename).Length <= 84)
            {
                logger.Warn("Exported STL for " + link.Name + " (" + windowsMeshFilename + ") contains 0 triangles.");
            }
            return fileValid;
        }

        private static bool SetComponentEnvelope(AssemblyDoc assyDoc, Component2 comp, bool isEnvelope, bool visibility, bool excludeFromBom)
        {
            if (assyDoc == null || comp == null)
            {
                return false;
            }
            ModelDoc2 model = assyDoc as ModelDoc2;
            model?.ClearSelection2(true);
            if (!comp.Select4(false, null, false))
            {
                return false;
            }
            string refConfig = comp.ReferencedConfiguration ?? "";
            bool useNamedConfig = !string.IsNullOrEmpty(refConfig);
            return assyDoc.CompConfigProperties6(
                comp.GetSuppression2(),
                comp.Solving,
                visibility,
                useNamedConfig,
                refConfig,
                excludeFromBom,
                isEnvelope,
                0);
        }

        private List<Component2> TemporarilyDisableEnvelopes(AssemblyDoc assyDoc, List<Component2> components)
        {
            List<Component2> toggled = new List<Component2>();
            if (assyDoc == null || components == null)
            {
                return toggled;
            }
            foreach (Component2 comp in components)
            {
                if (comp != null && comp.IsEnvelope())
                {
                    bool ok = SetComponentEnvelope(assyDoc, comp, isEnvelope: false, visibility: true, excludeFromBom: true);
                    if (ok)
                    {
                        toggled.Add(comp);
                        logger.Info("Temporarily disabled Envelope state on " + comp.Name2 + " for collision mesh export");
                    }
                    else
                    {
                        logger.Warn("Could not disable Envelope state on " + comp.Name2 + " via CompConfigProperties6");
                    }
                }
            }
            return toggled;
        }

        private void RestoreEnvelopes(AssemblyDoc assyDoc, List<Component2> toggledEnvelopes)
        {
            if (assyDoc == null || toggledEnvelopes == null || toggledEnvelopes.Count == 0)
            {
                return;
            }
            foreach (Component2 comp in toggledEnvelopes)
            {
                if (comp != null)
                {
                    bool ok = SetComponentEnvelope(assyDoc, comp, isEnvelope: true, visibility: false, excludeFromBom: true);
                    if (!ok)
                    {
                        logger.Warn("Failed to restore Envelope state on " + comp.Name2);
                    }
                }
            }
        }

        private bool TryExportSingleComponentSTL(Component2 comp, string coordsysName, bool fineQuality, string windowsMeshFilename)
        {
            ModelDoc2 compDoc = comp?.GetModelDoc2();
            if (compDoc == null)
            {
                return false;
            }

            logger.Info("Falling back to direct component STL export for " + comp.Name2);
            int errors = 0;
            int warnings = 0;
            int saveOptions = (int)swSaveAsOptions_e.swSaveAsOptions_Silent |
                (int)swSaveAsOptions_e.swSaveAsOptions_Copy;
            SetLinkSpecificSTLPreferences("", fineQuality, compDoc);
            bool saved = compDoc.Extension.SaveAs3(windowsMeshFilename,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion, saveOptions, null, null, ref errors, ref warnings);
            if (!saved || errors != 0 || !File.Exists(windowsMeshFilename) || new FileInfo(windowsMeshFilename).Length <= 84)
            {
                logger.Warn("Direct component STL export failed for " + comp.Name2 +
                    " (errors=" + errors + ", warnings=" + warnings + ")");
                return false;
            }

            Matrix<double> compToGlobal = comp.Transform2 != null
                ? MathOps.GetTransformation(comp.Transform2)
                : Matrix<double>.Build.DenseIdentity(4);
            Matrix<double> partToLocal = compToGlobal;
            if (!string.IsNullOrEmpty(coordsysName))
            {
                MathTransform coordSysTransform = GetCoordinateSystemTransform(coordsysName);
                if (coordSysTransform != null)
                {
                    partToLocal = MathOps.GetTransformation(coordSysTransform).Inverse() * compToGlobal;
                }
            }
            return TransformAndCorrectSTLMesh(windowsMeshFilename, partToLocal);
        }

        public void ExportLink(bool zIsUp)
        {
            if (ActiveSWModel == null)
            {
                logger.Error("ActiveSWModel is null; cannot export link");
                return;
            }

            bool prefsSaved = false;
            try
            {
                CreateBaseRefOrigin(zIsUp);
                MathTransform coordSysTransform =
                    ActiveSWModel.Extension.GetCoordinateSystemTransformByName("Origin_global");
                if (coordSysTransform != null)
                {
                    Matrix<double> GlobalTransform = MathOps.GetTransformation(coordSysTransform);
                    LocalizeLink(URDFRobot.BaseLink, GlobalTransform);
                }
                else
                {
                    logger.Warn("Origin_global transform was null; skipping link localization");
                }

                //Creating package directories
                URDFPackage package = new URDFPackage(PackageName, SavePath);
                package.CreateDirectories();
                string linkName = URDFRobot.BaseLink.Name;
                foreach (char c in Path.GetInvalidFileNameChars())
                {
                    linkName = linkName.Replace(c, '_');
                }
                string meshFileName = package.MeshesDirectory + linkName + ".STL";
                string windowsMeshFileName = package.WindowsMeshesDirectory + linkName + ".STL";
                string windowsURDFFileName = package.WindowsRobotsDirectory + URDFRobot.Name + ".urdf";
                string windowsPackageXMLFileName = package.WindowsPackageDirectory + "package.xml";

                //Creating package.xml file
                PackageXMLWriter packageXMLWriter = new PackageXMLWriter(windowsPackageXMLFileName);
                using (packageXMLWriter.writer)
                {
                    PackageXML packageXML = new PackageXML(URDFRobot.Name);
                    packageXML.WriteElement(packageXMLWriter);
                }

                //Customizing STL preferences to how I want them
                SaveUserPreferences();
                prefsSaved = true;
                SetSTLExportPreferences();
                SetLinkSpecificSTLPreferences("", URDFRobot.BaseLink.STLQualityFine, ActiveSWModel);
                int errors = 0;
                int warnings = 0;

                //Saving part as STL mesh
                int saveOptions = (int)swSaveAsOptions_e.swSaveAsOptions_Silent |
                    (int)swSaveAsOptions_e.swSaveAsOptions_Copy;
                bool saved = ActiveSWModel.Extension.SaveAs3(windowsMeshFileName,
                    (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    saveOptions, null, null, ref errors, ref warnings);
                if (!saved || errors != 0 || warnings != 0)
                {
                    logger.Warn("Exporting STL for link " + URDFRobot.BaseLink.Name +
                        " failed with error " + errors + " or warnings " + warnings);
                }
                if (saved && errors == 0 && CorrectSTLMesh(windowsMeshFileName))
                {
                    URDFRobot.BaseLink.Visual.Geometry.Mesh.Filename = meshFileName;
                    URDFRobot.BaseLink.Collision.Geometry.Mesh.Filename = meshFileName;
                }

                string wFilename = URDFRobot.BaseLink.Visual.Material.Texture.wFilename;
                if (!String.IsNullOrWhiteSpace(wFilename) && File.Exists(wFilename))
                {
                    URDFRobot.BaseLink.Visual.Material.Texture.Filename =
                        package.TexturesDirectory + Path.GetFileName(wFilename);
                    string textureSavePath =
                        package.WindowsTexturesDirectory + Path.GetFileName(wFilename);
                    File.Copy(wFilename, textureSavePath, true);
                }

                //Writing URDF to file
                URDFWriter uWriter = new URDFWriter(windowsURDFFileName);
                using (uWriter.writer)
                {
                    URDFRobot.WriteURDF(uWriter.writer);
                }
            }
            finally
            {
                if (prefsSaved)
                {
                    ResetUserPreferences();
                }
                progressBar?.End();
            }
        }

        // Writes an empty header to the binary STL and transforms all normals & vertices by globalToLocal.
        // Used when the link's joint coordinate system belongs to a sub-assembly/component, because
        // SolidWorks's STL exporter only resolves top-level assembly coordinate systems.
        public static bool TransformAndCorrectSTLMesh(string filename, Matrix<double> globalToLocal)
        {
            if (globalToLocal == null)
            {
                return CorrectSTLMesh(filename);
            }
            logger.Info("Transforming and removing SW header in STL file " + filename);
            if (string.IsNullOrEmpty(filename) || !File.Exists(filename))
            {
                logger.Warn("STL file does not exist: " + filename);
                return false;
            }

            double r00 = globalToLocal[0, 0], r01 = globalToLocal[0, 1], r02 = globalToLocal[0, 2], tx = globalToLocal[0, 3];
            double r10 = globalToLocal[1, 0], r11 = globalToLocal[1, 1], r12 = globalToLocal[1, 2], ty = globalToLocal[1, 3];
            double r20 = globalToLocal[2, 0], r21 = globalToLocal[2, 1], r22 = globalToLocal[2, 2], tz = globalToLocal[2, 3];

            const int maxAttempts = 5;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    byte[] data = File.ReadAllBytes(filename);
                    if (data.Length < 84)
                    {
                        logger.Warn("STL file " + filename + " is too small (" + data.Length + " bytes) to be a valid binary STL.");
                        return false;
                    }

                    uint triCount = BitConverter.ToUInt32(data, 80);
                    long expectedLength = 84L + (long)triCount * 50L;
                    if (data.Length < expectedLength)
                    {
                        logger.Warn("STL file " + filename + " length (" + data.Length +
                            ") is smaller than expected (" + expectedLength + ") for " + triCount + " triangles.");
                        return false;
                    }

                    // Clear SolidWorks 80-byte header
                    Array.Clear(data, 0, 80);

                    for (uint t = 0; t < triCount; t++)
                    {
                        int triOffset = 84 + (int)(t * 50);

                        // Rotate & renormalize facet normal
                        float nx = BitConverter.ToSingle(data, triOffset);
                        float ny = BitConverter.ToSingle(data, triOffset + 4);
                        float nz = BitConverter.ToSingle(data, triOffset + 8);
                        double tnx = r00 * nx + r01 * ny + r02 * nz;
                        double tny = r10 * nx + r11 * ny + r12 * nz;
                        double tnz = r20 * nx + r21 * ny + r22 * nz;
                        double nLen = Math.Sqrt(tnx * tnx + tny * tny + tnz * tnz);
                        if (nLen > 1e-12)
                        {
                            tnx /= nLen;
                            tny /= nLen;
                            tnz /= nLen;
                        }
                        Buffer.BlockCopy(BitConverter.GetBytes((float)tnx), 0, data, triOffset, 4);
                        Buffer.BlockCopy(BitConverter.GetBytes((float)tny), 0, data, triOffset + 4, 4);
                        Buffer.BlockCopy(BitConverter.GetBytes((float)tnz), 0, data, triOffset + 8, 4);

                        // Transform all 3 vertices
                        for (int v = 0; v < 3; v++)
                        {
                            int vOff = triOffset + 12 + v * 12;
                            float vx = BitConverter.ToSingle(data, vOff);
                            float vy = BitConverter.ToSingle(data, vOff + 4);
                            float vz = BitConverter.ToSingle(data, vOff + 8);
                            float tvx = (float)(r00 * vx + r01 * vy + r02 * vz + tx);
                            float tvy = (float)(r10 * vx + r11 * vy + r12 * vz + ty);
                            float tvz = (float)(r20 * vx + r21 * vy + r22 * vz + tz);
                            Buffer.BlockCopy(BitConverter.GetBytes(tvx), 0, data, vOff, 4);
                            Buffer.BlockCopy(BitConverter.GetBytes(tvy), 0, data, vOff + 4, 4);
                            Buffer.BlockCopy(BitConverter.GetBytes(tvz), 0, data, vOff + 8, 4);
                        }
                    }

                    File.WriteAllBytes(filename, data);
                    return true;
                }
                catch (IOException e)
                {
                    if (attempt < maxAttempts)
                    {
                        System.Threading.Thread.Sleep(100);
                        continue;
                    }
                    logger.Warn("Transforming/correcting the STL " + filename + " failed.", e);
                    return false;
                }
                catch (Exception e)
                {
                    logger.Warn("Transforming/correcting the STL " + filename + " failed.", e);
                    return false;
                }
            }
            return false;
        }

        //Writes an empty header to the STL to get rid of the BS that SolidWorks adds to a binary STL file
        public static bool CorrectSTLMesh(string filename)
        {
            logger.Info("Removing SW header in STL file");
            if (string.IsNullOrEmpty(filename) || !File.Exists(filename))
            {
                logger.Warn("STL file does not exist: " + filename);
                return false;
            }
            const int maxAttempts = 5;
            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    using (FileStream fileStream = new FileStream(filename, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        if (fileStream.Length < 84)
                        {
                            logger.Warn("STL file " + filename + " is too small (" + fileStream.Length + " bytes) to be a valid binary STL.");
                            return false;
                        }
                        byte[] emptyHeader = new byte[80];
                        fileStream.Seek(0, SeekOrigin.Begin);
                        fileStream.Write(emptyHeader, 0, emptyHeader.Length);
                    }
                    return true;
                }
                catch (IOException e)
                {
                    if (attempt < maxAttempts)
                    {
                        System.Threading.Thread.Sleep(100);
                        continue;
                    }
                    logger.Warn("Correcting the STL " + filename + " failed. This STL may not be " +
                        "readable by ROS or other CAD programs", e);
                    return false;
                }
                catch (Exception e)
                {
                    logger.Warn("Correcting the STL " + filename + " failed. This STL may not be " +
                        "readable by ROS or other CAD programs", e);
                    return false;
                }
            }
            return false;
        }

        #endregion Export Methods

        private static void CopyLogFile(URDFPackage package)
        {
            string destination = package.WindowsPackageDirectory + "export.log";
            string log_filename = Logger.GetFileName();

            if (log_filename != null)
            {
                if (!File.Exists(log_filename))
                {
                    System.Windows.Forms.MessageBox.Show("The log file was expected to be located at " + log_filename +
                        ", but it was not found. Please contact your maintainer with this error message.");
                }
                else
                {
                    logger.Info("Copying " + log_filename + " to " + destination);
                    try
                    {
                        File.Copy(log_filename, destination, true);
                    }
                    catch (IOException e)
                    {
                        logger.Warn("Could not copy log file to " + destination, e);
                    }
                }
            }
        }

        #region STL Preference shuffling

        //Saves the preferences that the user had setup so that I can change them and revert back to their configuration
        private void SaveUserPreferences()
        {
            logger.Info("Saving users preferences");
            mBinary = iSwApp.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLBinaryFormat);
            mTranslateToPositive = iSwApp.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLDontTranslateToPositive);
            mSTLUnits = iSwApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits);
            mSTLQuality = iSwApp.GetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality);
            mshowInfo = iSwApp.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLShowInfoOnSave);
            mSTLPreview = iSwApp.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLPreview);
            mHideTransitionSpeed = iSwApp.GetUserPreferenceDoubleValue((int)swUserPreferenceDoubleValue_e.swViewTransitionHideShowComponent);
            mSaveComponentsIntoOneFile = iSwApp.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLComponentsIntoOneFile);
            mExportOutputCoordinateSystem = iSwApp.GetUserPreferenceStringValue(
                (int)swUserPreferenceStringValue_e.swExportOutputCoordinateSystem);
            if (ActiveSWModel != null)
            {
                mFileSaveAsCoordinateSystem = ActiveSWModel.Extension.GetUserPreferenceString(
                    (int)swUserPreferenceStringValue_e.swFileSaveAsCoordinateSystem,
                    (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified);
            }
        }

        //This is how the STL export preferences need to be to properly export
        private void SetSTLExportPreferences()
        {
            logger.Info("Setting STL preferences");
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLBinaryFormat, true);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLDontTranslateToPositive, true);
            iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, (int)swLengthUnit_e.swMETER);
            iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, (int)swSTLQuality_e.swSTLQuality_Coarse);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLShowInfoOnSave, false);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLPreview, false);
            iSwApp.SetUserPreferenceDoubleValue((int)swUserPreferenceDoubleValue_e.swViewTransitionHideShowComponent, 0);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLComponentsIntoOneFile, true);
        }

        //This resets the user preferences back to what they were.
        private void ResetUserPreferences()
        {
            logger.Info("Returning STL preferences to user preferences");
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLBinaryFormat, mBinary);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLDontTranslateToPositive, mTranslateToPositive);
            iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swExportStlUnits, mSTLUnits);
            iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, mSTLQuality);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLShowInfoOnSave, mshowInfo);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLPreview, mSTLPreview);
            iSwApp.SetUserPreferenceDoubleValue((int)swUserPreferenceDoubleValue_e.swViewTransitionHideShowComponent, mHideTransitionSpeed);
            iSwApp.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLComponentsIntoOneFile, mSaveComponentsIntoOneFile);
            iSwApp.SetUserPreferenceStringValue(
                (int)swUserPreferenceStringValue_e.swExportOutputCoordinateSystem,
                mExportOutputCoordinateSystem ?? "");
            if (ActiveSWModel != null)
            {
                ActiveSWModel.Extension.SetUserPreferenceString(
                    (int)swUserPreferenceStringValue_e.swFileSaveAsCoordinateSystem,
                    (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified,
                    mFileSaveAsCoordinateSystem ?? "");
            }
        }

        //If the user selected something specific for a particular link, that is handled here.
        private void SetLinkSpecificSTLPreferences(string CoordinateSystemName, bool qualityFine, ModelDoc2 doc)
        {
            string coordsys = CoordinateSystemName ?? "";
            doc.Extension.SetUserPreferenceString((int)swUserPreferenceStringValue_e.swFileSaveAsCoordinateSystem,
                (int)swUserPreferenceOption_e.swDetailingNoOptionSpecified, coordsys);
            iSwApp.SetUserPreferenceStringValue(
                (int)swUserPreferenceStringValue_e.swExportOutputCoordinateSystem, coordsys);
            if (qualityFine)
            {
                iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, (int)swSTLQuality_e.swSTLQuality_Fine);
            }
            else
            {
                iSwApp.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swSTLQuality, (int)swSTLQuality_e.swSTLQuality_Coarse);
            }
        }

        #endregion STL Preference shuffling
    }
}
