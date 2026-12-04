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
using MathNet.Numerics.LinearAlgebra.Double;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SW2URDF.URDF;
using SW2URDF.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace SW2URDF.URDFExport
{
    public partial class ExportHelper
    {
        private string referenceSketchName;
        private string ExportErrorWhy;

        #region SW to Robot and link methods

        //Used right now only by the Part Exporter, but this starts the building of the robot
        public void CreateRobotFromActiveModel()
        {
            URDFRobot = new Robot();
            URDFRobot.Name = ActiveSWModel.GetTitle();

            Configuration swConfig = ActiveSWModel.ConfigurationManager?.ActiveConfiguration;
            string[] displayStates = swConfig?.GetDisplayStates() as string[];
            if (displayStates != null)
            {
                foreach (string state in displayStates)
                {
                    if (state != null && state.Equals("URDF Export"))
                    {
                        swConfig.ApplyDisplayState("URDF Export");
                    }
                }
            }

            //Each Robot contains a single base link, build this link
            Link baseLink = CreateBaseLinkFromActiveModel();
            URDFRobot.SetBaseLink(baseLink);
        }

        // This method now only works for the part exporter
        private Link CreateBaseLinkFromActiveModel()
        {
            // If the model is a part
            if (ActiveSWModel.GetType() == (int)swDocumentTypes_e.swDocPART)
            {
                return CreateLinkFromPartModel(ActiveSWModel);
            }
            return null;
        }

        // This creates a Link from a Part ModelDoc. It basically just extracts the material
        // properties and saves them to the appropriate fields.
        private static Link CreateLinkFromPartModel(ModelDoc2 swModel)
        {
            Link Link = new Link(null);
            Link.Name = swModel.GetTitle();

            Link.isFixedFrame = false;

            //Get link properties from SolidWorks part
            IMassProperty swMass = swModel.Extension.CreateMassProperty();
            if (swMass != null)
            {
                Link.Inertial.Mass.Value = swMass.Mass;

                // returned as double with values [Lxx, Lxy, Lxz, Lyx, Lyy, Lyz, Lzx, Lzy, Lzz]
                double[] moment = swMass.GetMomentOfInertia(
                    (int)swMassPropertyMoment_e.swMassPropertyMomentAboutCenterOfMass) as double[];
                if (moment != null && moment.Length >= 9)
                {
                    Link.Inertial.Inertia.SetMomentMatrix(moment);
                }

                double[] centerOfMass = swMass.CenterOfMass as double[];
                if (centerOfMass != null && centerOfMass.Length >= 3)
                {
                    Link.Inertial.Origin.SetXYZ(centerOfMass);
                }
            }
            Link.Inertial.Origin.SetRPY(new double[3] { 0, 0, 0 });

            // Will this ever not be zeros?
            Link.Visual.Origin.SetXYZ(new double[3] { 0, 0, 0 });
            Link.Visual.Origin.SetRPY(new double[3] { 0, 0, 0 });
            Link.Collision.Origin.SetXYZ(new double[3] { 0, 0, 0 });
            Link.Collision.Origin.SetRPY(new double[3] { 0, 0, 0 });

            // [ R, G, B, Ambient, Diffuse, Specular, Shininess, Transparency, Emission ]
            double[] values = swModel.MaterialPropertyValues as double[];
            if (values != null && values.Length >= 8 && values[0] >= 0 && values[1] >= 0 && values[2] >= 0)
            {
                Link.Visual.Material.Color.Red = values[0];
                Link.Visual.Material.Color.Green = values[1];
                Link.Visual.Material.Color.Blue = values[2];
                Link.Visual.Material.Color.Alpha = (values[7] >= 0 && values[7] <= 1.0) ? (1.0 - values[7]) : 1.0;
            }
            else
            {
                Link.Visual.Material.Color.Red = 0.79216;
                Link.Visual.Material.Color.Green = 0.81961;
                Link.Visual.Material.Color.Blue = 0.93333;
                Link.Visual.Material.Color.Alpha = 1.0;
            }
            Link.Visual.Material.Name = "material_" + Link.Name;

            return Link;
        }

        //This is only used by the Part Exporter, but it localizes the link to the Origin_global
        // coordinate system
        private static void LocalizeLink(Link Link, Matrix<double> GlobalTransform)
        {
            Matrix<double> GlobalTransformInverse = GlobalTransform.Inverse();
            Matrix<double> linkCoMTransform = MathOps.GetTranslation(Link.Inertial.Origin.GetXYZ());
            Matrix<double> localLinkCoMTransform = GlobalTransformInverse * linkCoMTransform;

            Matrix<double> linkVisualTransform =
                MathOps.GetTransformation(Link.Visual.Origin.GetXYZ(), Link.Visual.Origin.GetRPY());
            Matrix<double> localVisualTransform = GlobalTransformInverse * linkVisualTransform;

            Matrix<double> linkCollisionTransform =
                MathOps.GetTransformation(Link.Collision.Origin.GetXYZ(), Link.Collision.Origin.GetRPY());
            Matrix<double> localCollisionTransform =
                GlobalTransformInverse * linkCollisionTransform;

            // The linear array in Link.Inertial.Inertia.Moment is in row major order, but this
            // matrix constructor uses column major order. It's a rotation matrix, so this
            // shouldn't matter. If it does, just transpose linkGlobalMomentInertia. These three
            // matrices are 3x3 as opposed to the 4x4 transformation matrices above.
            // You're welcome for the confusion.
            Matrix<double> linkGlobalMomentInertia =
                new DenseMatrix(3, 3, Link.Inertial.Inertia.GetMoment());
            Matrix<double> GlobalRotMat =
                GlobalTransform.SubMatrix(0, 3, 0, 3);
            Matrix<double> linkLocalMomentInertia =
                GlobalRotMat.Transpose() * linkGlobalMomentInertia * GlobalRotMat;

            Link.Inertial.Origin.SetXYZ(MathOps.GetXYZ(localLinkCoMTransform));
            Link.Inertial.Origin.SetRPY(new double[] { 0, 0, 0 });

            // Wait are you saying that even though the matrix was trasposed from column major
            // order, you are writing it in row-major order here. Yes, yes I am.
            double[] moment = linkLocalMomentInertia.ToRowMajorArray();
            Link.Inertial.Inertia.SetInertiaTensor(moment);

            Link.Collision.Origin.SetXYZ(MathOps.GetXYZ(localCollisionTransform));
            Link.Collision.Origin.SetRPY(MathOps.GetRPY(localCollisionTransform));

            Link.Visual.Origin.SetXYZ(MathOps.GetXYZ(localVisualTransform));
            Link.Visual.Origin.SetRPY(MathOps.GetRPY(localVisualTransform));
        }

        // The one used by the Assembly Exporter
        public bool CreateRobotFromTreeView(LinkNode baseNode)
        {
            ExportErrorWhy = "";
            URDFRobot = new Robot();

            // Refresh reference coordinate systems and axes after any lightweight components
            // have been resolved so subcomponent reference geometry is recognized.
            UpdateReferenceGeometries();

            progressBar?.Start(0, CommonSwOperations.GetCount(baseNode.Nodes) + 1, "Building links");
            try
            {
                int count = 0;

                progressBar?.UpdateProgress(count);
                progressBar?.UpdateTitle("Building link: " + baseNode.Name);

                count = 1;
                Link baseLink = CreateLink(baseNode, ref count);
                if (baseLink == null || !string.IsNullOrWhiteSpace(ExportErrorWhy))
                {
                    MessageBox.Show(ExportErrorWhy);
                    logger.Warn(ExportErrorWhy);
                    return false;
                }
                URDFRobot.SetBaseLink(baseLink);
                baseNode.Link = baseLink;
                return true;
            }
            finally
            {
                progressBar?.End();
            }
        }

        private Link CreateBaseLinkFromComponents(LinkNode node)
        {
            if (node.Link.Joint.CoordinateSystemName == "Automatically Generate")
            {
                CreateBaseRefOrigin(true);
                node.Link.Joint.CoordinateSystemName = "Origin_global";
            }

            // Build the link from the partdoc after Origin_global is created so inertial
            // properties are computed in the Z-up coordinate system.
            Link link = CreateLinkFromComponents(null, node);
            link.Joint.CoordinateSystemName = node.Link.Joint.CoordinateSystemName;
            return link;
        }

        //Method which builds an entire link and iterates through.
        private Link CreateLink(LinkNode node, ref int count)
        {
            progressBar?.UpdateTitle("Building link: " + node.Name);
            progressBar?.UpdateProgress(count);
            count++;
            Link link;
            if (node.IsBaseNode)
            {
                link = CreateBaseLinkFromComponents(node);
                URDFRobot.SetBaseLink(link);
            }
            else
            {
                LinkNode parentNode = (LinkNode)node.Parent;
                link = CreateLinkFromComponents(parentNode.Link, node);
            }
            node.Link = link;
            if (!string.IsNullOrWhiteSpace(ExportErrorWhy))
            {
                return null;
            }

            // Reset list of children, don't worry the links that were saved are still attached to the child nodes
            link.Children.Clear();
            foreach (LinkNode child in node.Nodes)
            {
                Link childLink = CreateLink(child, ref count);

                if (!string.IsNullOrWhiteSpace(ExportErrorWhy))
                {
                    return null;
                }
                else
                {
                    link.Children.Add(childLink);
                }
            }
            return link;
        }

        private double[] GetComponentsMomentOfInertia(List<Body2> bodies, MathTransform coordinateSystemTransform)
        {
            MassProperty swMass = ActiveSWModel.Extension.CreateMassProperty();
            if (swMass == null)
            {
                return null;
            }
            if (coordinateSystemTransform != null)
            {
                swMass.SetCoordinateSystem(coordinateSystemTransform);
            }
            bool bRet = swMass.AddBodies(bodies.ToArray());
            if (!bRet)
            {
                logger.Warn("Failed to add bodies to swMass for moment of inertia");
                return null;
            }

            return swMass.GetMomentOfInertia(
                (int)swMomentsOfInertiaReferenceFrame_e.swMomentsOfInertiaReferenceFrame_CenterOfMass) as double[];
        }

        private double GetComponentsMass(List<Body2> bodies)
        {
            MassProperty swMass = ActiveSWModel.Extension.CreateMassProperty();
            if (swMass == null)
            {
                return 0.0;
            }
            bool bRet = swMass.AddBodies(bodies.ToArray());
            if (!bRet)
            {
                logger.Warn("Failed to add bodies to swMass for mass");
                return 0.0;
            }
            return swMass.Mass;
        }

        private double[] GetComponentsCenterOfMass(List<Body2> bodies, MathTransform coordinateSystemTransform)
        {
            MassProperty swMass = ActiveSWModel.Extension.CreateMassProperty();
            if (swMass == null)
            {
                return null;
            }
            if (coordinateSystemTransform != null)
            {
                swMass.SetCoordinateSystem(coordinateSystemTransform);
            }
            bool bRet = swMass.AddBodies(bodies.ToArray());
            if (!bRet)
            {
                logger.Warn("Failed to add bodies to swMass for center of mass");
                return null;
            }
            return swMass.CenterOfMass as double[];
        }

        private sealed class ComponentInertialContribution
        {
            public double Mass;
            public double[] ComInLinkFrame;
            public Matrix<double> InertiaAboutComInLinkFrame;
        }

        private static bool HasMassPropertyOverride(ModelDoc2 doc)
        {
            if (doc == null)
            {
                return false;
            }
            MassProperty mp = doc.Extension?.CreateMassProperty();
            if (mp == null)
            {
                return false;
            }
            return mp.OverrideMass || mp.OverrideCenterOfMass || mp.OverrideMomentsOfInertia;
        }

        private static bool AnyComponentHasMassOverride(List<Component2> components)
        {
            if (components == null)
            {
                return false;
            }
            foreach (Component2 comp in components)
            {
                if (comp == null || comp.IsSuppressed() || comp.IsEnvelope() ||
                    comp.Visible == (int)swComponentVisibilityState_e.swComponentHidden)
                {
                    continue;
                }
                if (HasMassPropertyOverride(comp.GetModelDoc2()))
                {
                    return true;
                }
                object[] children = comp.GetChildren() as object[];
                if (children != null && children.Length > 0)
                {
                    List<Component2> childList = new List<Component2>();
                    foreach (object obj in children)
                    {
                        if (obj is Component2 child)
                        {
                            childList.Add(child);
                        }
                    }
                    if (AnyComponentHasMassOverride(childList))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static Matrix<double> MomentArrayToUrdfInertiaTensor(double[] moment)
        {
            // SolidWorks GetMomentOfInertia returns [Ixx, -Ixy, -Ixz, -Ixy, Iyy, -Iyz, -Ixz, -Iyz, Izz]
            return DenseMatrix.OfArray(new double[,]
            {
                {  moment[0], -moment[1], -moment[2] },
                { -moment[1],  moment[4], -moment[5] },
                { -moment[2], -moment[5],  moment[8] }
            });
        }

        private void CollectComponentInertials(
            IEnumerable<Component2> components, Matrix<double> globalToLink,
            List<ComponentInertialContribution> contributions)
        {
            if (components == null)
            {
                return;
            }
            foreach (Component2 comp in components)
            {
                if (comp == null || comp.IsSuppressed() || comp.IsEnvelope() ||
                    comp.Visible == (int)swComponentVisibilityState_e.swComponentHidden)
                {
                    continue;
                }

                ModelDoc2 compDoc = comp.GetModelDoc2();
                if (compDoc == null)
                {
                    continue;
                }

                bool hasOverride = HasMassPropertyOverride(compDoc);
                object[] children = comp.GetChildren() as object[];
                bool hasChildren = children != null && children.Length > 0;

                // If this is a sub-assembly without a sub-assembly-level override, recurse into its children
                // so individual child overrides and hidden children are respected.
                if (hasChildren && !hasOverride)
                {
                    List<Component2> childList = new List<Component2>();
                    foreach (object obj in children)
                    {
                        if (obj is Component2 child)
                        {
                            childList.Add(child);
                        }
                    }
                    CollectComponentInertials(childList, globalToLink, contributions);
                    continue;
                }

                MassProperty compMass = compDoc.Extension?.CreateMassProperty();
                if (compMass == null)
                {
                    continue;
                }
                compMass.UseSystemUnits = true;

                // For non-overridden parts that contain hidden solid bodies, restrict to visible bodies
                if (!hasOverride)
                {
                    object[] rawBodies = comp.GetBodies3((int)swBodyType_e.swSolidBody, out _) as object[];
                    if (rawBodies != null)
                    {
                        List<Body2> visibleBodies = new List<Body2>();
                        bool hasHiddenBody = false;
                        foreach (object obj in rawBodies)
                        {
                            if (obj is Body2 body)
                            {
                                if (body.Visible)
                                {
                                    visibleBodies.Add(body);
                                }
                                else
                                {
                                    hasHiddenBody = true;
                                }
                            }
                        }
                        if (hasHiddenBody)
                        {
                            if (visibleBodies.Count == 0)
                            {
                                continue;
                            }
                            // Compute visible-body mass in ActiveSWModel directly in the link frame
                            MassProperty bodyMass = ActiveSWModel.Extension.CreateMassProperty();
                            if (bodyMass != null && bodyMass.AddBodies(visibleBodies.ToArray()))
                            {
                                double bm = bodyMass.Mass;
                                double[] bComGlobal = bodyMass.CenterOfMass as double[];
                                double[] bMomentGlobal = bodyMass.GetMomentOfInertia(
                                    (int)swMomentsOfInertiaReferenceFrame_e.swMomentsOfInertiaReferenceFrame_CenterOfMass) as double[];
                                if (bm > 0.0 && bComGlobal != null && bComGlobal.Length >= 3 &&
                                    bMomentGlobal != null && bMomentGlobal.Length >= 9)
                                {
                                    Vector<double> comVec = globalToLink * DenseVector.OfArray(new double[] { bComGlobal[0], bComGlobal[1], bComGlobal[2], 1.0 });
                                    Matrix<double> rotG2L = globalToLink.SubMatrix(0, 3, 0, 3);
                                    Matrix<double> iLink = rotG2L * MomentArrayToUrdfInertiaTensor(bMomentGlobal) * rotG2L.Transpose();
                                    contributions.Add(new ComponentInertialContribution
                                    {
                                        Mass = bm,
                                        ComInLinkFrame = new double[] { comVec[0], comVec[1], comVec[2] },
                                        InertiaAboutComInLinkFrame = iLink
                                    });
                                }
                            }
                            continue;
                        }
                    }
                }

                double m = compMass.Mass;
                double[] comLocal = compMass.CenterOfMass as double[];
                double[] momentLocal = compMass.GetMomentOfInertia(
                    (int)swMomentsOfInertiaReferenceFrame_e.swMomentsOfInertiaReferenceFrame_CenterOfMass) as double[];
                if (m <= 0.0 || comLocal == null || comLocal.Length < 3 ||
                    momentLocal == null || momentLocal.Length < 9)
                {
                    continue;
                }

                Matrix<double> compToGlobal = comp.Transform2 != null
                    ? MathOps.GetTransformation(comp.Transform2)
                    : DenseMatrix.CreateIdentity(4);
                Matrix<double> compToLink = globalToLink * compToGlobal;

                Vector<double> comInLink = compToLink * DenseVector.OfArray(new double[] { comLocal[0], comLocal[1], comLocal[2], 1.0 });
                Matrix<double> rot = compToLink.SubMatrix(0, 3, 0, 3);
                Matrix<double> inertiaInLink = rot * MomentArrayToUrdfInertiaTensor(momentLocal) * rot.Transpose();

                contributions.Add(new ComponentInertialContribution
                {
                    Mass = m,
                    ComInLinkFrame = new double[] { comInLink[0], comInLink[1], comInLink[2] },
                    InertiaAboutComInLinkFrame = inertiaInLink
                });
            }
        }

        private bool TryComputeInertialPropertiesWithOverrides(
            Link link, List<Component2> validComponents, MathTransform jointTransform)
        {
            if (ActiveSWModel == null || validComponents == null || validComponents.Count == 0)
            {
                return false;
            }
            if (!AnyComponentHasMassOverride(validComponents))
            {
                return false;
            }

            try
            {
                Matrix<double> globalToLink = jointTransform != null
                    ? MathOps.GetTransformation(jointTransform).Inverse()
                    : DenseMatrix.CreateIdentity(4);

                List<ComponentInertialContribution> contributions = new List<ComponentInertialContribution>();
                CollectComponentInertials(validComponents, globalToLink, contributions);
                if (contributions.Count == 0)
                {
                    return false;
                }

                double totalMass = 0.0;
                double cx = 0.0, cy = 0.0, cz = 0.0;
                foreach (ComponentInertialContribution c in contributions)
                {
                    totalMass += c.Mass;
                    cx += c.Mass * c.ComInLinkFrame[0];
                    cy += c.Mass * c.ComInLinkFrame[1];
                    cz += c.Mass * c.ComInLinkFrame[2];
                }
                if (totalMass <= 0.0)
                {
                    return false;
                }
                cx /= totalMass;
                cy /= totalMass;
                cz /= totalMass;

                // Combine inertias at the composite CoM via the Parallel Axis Theorem:
                // I_total = sum( I_k + m_k * (|d_k|^2 * I_3 - d_k * d_k^T) )
                Matrix<double> totalInertia = DenseMatrix.Create(3, 3, 0.0);
                foreach (ComponentInertialContribution c in contributions)
                {
                    double dx = c.ComInLinkFrame[0] - cx;
                    double dy = c.ComInLinkFrame[1] - cy;
                    double dz = c.ComInLinkFrame[2] - cz;
                    double d2 = dx * dx + dy * dy + dz * dz;
                    Matrix<double> shift = DenseMatrix.OfArray(new double[,]
                    {
                        { d2 - dx * dx,    -dx * dy,    -dx * dz },
                        {    -dy * dx, d2 - dy * dy,    -dy * dz },
                        {    -dz * dx,    -dz * dy, d2 - dz * dz }
                    });
                    totalInertia += c.InertiaAboutComInLinkFrame + c.Mass * shift;
                }

                link.Inertial.Mass.Value = totalMass;
                link.Inertial.Origin.SetXYZ(new double[] { cx, cy, cz });
                link.Inertial.Origin.SetRPY(new double[] { 0, 0, 0 });
                link.Inertial.Inertia.SetInertiaTensor(totalInertia.ToRowMajorArray());

                logger.Info("Computed inertial properties (with SolidWorks overrides) for " + link.Name +
                    ": parts=" + contributions.Count + ", mass=" + totalMass);
                return true;
            }
            catch (Exception ex)
            {
                logger.Warn("Override-aware inertial calculation failed for link " + link.Name +
                    "; falling back to body-based calculation.", ex);
                return false;
            }
        }

        private void ComputeInertialProperties(Link link)
        {
            if (link == null)
            {
                return;
            }
            if (link.isFixedFrame)
            {
                link.Inertial?.Unset();
                return;
            }

            List<Component2> validComponents = new List<Component2>();
            if (link.SWComponents != null)
            {
                foreach (Component2 comp in link.SWComponents)
                {
                    if (comp != null && !comp.IsSuppressed() && !comp.IsEnvelope() &&
                        comp.Visible != (int)swComponentVisibilityState_e.swComponentHidden)
                    {
                        validComponents.Add(comp);
                    }
                }
            }

            if (validComponents.Count == 0)
            {
                logger.Warn("Link " + link.Name + " has no visible components; omitting inertial element unless manually specified.");
                link.Inertial?.Unset();
                return;
            }

            // Get the SolidWorks MathTransform that corresponds to the child coordinate system
            MathTransform jointTransform = GetCoordinateSystemTransform(link.Joint.CoordinateSystemName);

            // If any component in this link uses SolidWorks Override Mass Properties, combine per-component
            // v1 IMassProperty values via the Parallel Axis Theorem (safe against IMassProperty2 COM crashes).
            if (TryComputeInertialPropertiesWithOverrides(link, validComponents, jointTransform))
            {
                return;
            }

            List<Body2> bodies = GetBodies(validComponents);
            if (bodies.Count == 0)
            {
                logger.Warn("Link " + link.Name + " has no solid bodies; omitting inertial element unless manually specified.");
                link.Inertial?.Unset();
                return;
            }

            double[] moment = GetComponentsMomentOfInertia(bodies, jointTransform);
            if (moment != null && moment.Length >= 9)
            {
                link.Inertial.Inertia.SetMomentMatrix(moment);
            }

            double mass = GetComponentsMass(bodies);
            link.Inertial.Mass.Value = mass;

            double[] centerOfMass = GetComponentsCenterOfMass(bodies, jointTransform);
            if (centerOfMass != null && centerOfMass.Length >= 3)
            {
                link.Inertial.Origin.SetXYZ(centerOfMass);
            }
            link.Inertial.Origin.SetRPY(new double[3] { 0, 0, 0 });
            logger.Info("Computed inertial properties for " + link.Name + ": bodies=" + bodies.Count + ", mass=" + mass);
        }

        private static void ComputeVisualCollisionProperties(Link link)
        {
            link.Visual.Origin.SetXYZ(new double[3] { 0, 0, 0 });
            link.Visual.Origin.SetRPY(new double[3] { 0, 0, 0 });
            link.Collision.Origin.SetXYZ(new double[3] { 0, 0, 0 });
            link.Collision.Origin.SetRPY(new double[3] { 0, 0, 0 });

            if (link.SWComponents == null || link.SWComponents.Count == 0 || link.SWComponents[0] == null)
            {
                return;
            }

            // [ R, G, B, Ambient, Diffuse, Specular, Shininess, Transparency, Emission ]
            double[] values = link.SWComponents[0].MaterialPropertyValues as double[];
            if (values == null || values.Length < 8 || values[0] < 0 || values[1] < 0 || values[2] < 0)
            {
                ModelDoc2 mainCompdoc = link.SWComponents[0].GetModelDoc2();
                values = mainCompdoc?.MaterialPropertyValues as double[];
            }

            if (values != null && values.Length >= 8 && values[0] >= 0 && values[1] >= 0 && values[2] >= 0)
            {
                link.Visual.Material.Color.Red = values[0];
                link.Visual.Material.Color.Green = values[1];
                link.Visual.Material.Color.Blue = values[2];
                link.Visual.Material.Color.Alpha = (values[7] >= 0 && values[7] <= 1.0) ? (1.0 - values[7]) : 1.0;
            }
            else
            {
                link.Visual.Material.Color.Red = 0.79216;
                link.Visual.Material.Color.Green = 0.81961;
                link.Visual.Material.Color.Blue = 0.93333;
                link.Visual.Material.Color.Alpha = 1.0;
            }
        }

        //Method which builds a single link
        private Link CreateLinkFromComponents(Link parent, LinkNode node)
        {
            if (node.Link.SWComponents.Count > 0)
            {
                List<Component2> components = node.Link.SWComponents;
                node.Link.SWMainComponent = components[0];
            }

            if (parent != null && ComputeJointKinematics)
            {
                logger.Info("Creating joint " + node.Link.Name);
                bool success = CreateJoint(parent, node.Link);
                if (!success)
                {
                    logger.Warn(
                        string.Format("Creating joint from parent {0} to child {1} failed",
                            parent.Name, node.Link.Name));
                    return node.Link;
                }
            }

            if (ComputeInertialValues)
            {
                ComputeInertialProperties(node.Link);
            }

            if (ComputeVisualCollision)
            {
                ComputeVisualCollisionProperties(node.Link);
            }

            return node.Link;
        }

        private List<Body2> GetBodies(List<Component2> components)
        {
            List<Body2> bodies = new List<Body2>();
            if (components == null)
            {
                return bodies;
            }
            foreach (Component2 comp in components)
            {
                if (comp == null || comp.IsSuppressed() || comp.IsEnvelope() ||
                    comp.Visible == (int)swComponentVisibilityState_e.swComponentHidden)
                {
                    continue;
                }
                // Retrieving the Body2 bodies of the component. Also need to recur through the assembly tree
                object[] componentBodies =
                    comp.GetBodies3((int)swBodyType_e.swSolidBody, out _) as object[];
                if (componentBodies != null)
                {
                    foreach (object obj in componentBodies)
                    {
                        if (obj is Body2 body && body.Visible)
                        {
                            bodies.Add(body);
                        }
                    }
                }
                object[] children = comp.GetChildren() as object[];
                if (children != null)
                {
                    List<Component2> childComponents = new List<Component2>();
                    foreach (object childObj in children)
                    {
                        if (childObj is Component2 child)
                        {
                            childComponents.Add(child);
                        }
                    }
                    bodies.AddRange(GetBodies(childComponents));
                }
            }
            return bodies;
        }

        #endregion SW to Robot and link methods

        #region Joint methods

        //Base method for constructing a joint from a parent link and child link.
        private bool CreateJoint(Link parent, Link child)
        {
            CheckRefGeometryExists(child);

            string coordSysName = child.Joint.CoordinateSystemName;
            string axisName = child.Joint.AxisName;
            string jointType = child.Joint.Type;

            child.Joint.Parent.Name = parent.Name;
            child.Joint.Child.Name = child.Name;
            if (child.isFixedFrame)
            {
                axisName = "";
                jointType = "fixed";
                child.Joint.Type = jointType;
            }
            else if (coordSysName == "Automatically Generate" ||
                (axisName == "Automatically Generate" && jointType != "fixed") ||
                jointType == "Automatically Detect")
            {
                if (child.SWMainComponent == null || child.SWMainComponent.Transform2 == null)
                {
                    ExportErrorWhy = string.Format("Inferring the joint geometry failed for the joint {0} " +
                        "from link {1} to {2}. Check that the link has a valid SolidWorks component.",
                        child.Joint.Name, child.Name, parent.Name);
                    return false;
                }

                // We have to estimate the joint if the user specifies automatic for either the
                // reference coordinate system, the reference axis or the joint type.
                bool estimated = EstimateGlobalJointFromComponents(parent, child);
                if (!estimated && child.Joint.Type != "fixed")
                {
                    logger.Warn(string.Format(
                        "Inferring single-DOF joint geometry did not find a free axis for joint {0} " +
                        "from link {1} to {2}; joint type is '{3}'.",
                        child.Joint.Name, child.Name, parent.Name, child.Joint.Type));
                }
                if (jointType != "Automatically Detect" && !string.IsNullOrEmpty(jointType))
                {
                    child.Joint.Type = jointType;
                }
            }

            if (coordSysName == "Automatically Generate")
            {
                child.Joint.CoordinateSystemName = "Origin_" + child.Joint.Name;
                ActiveSWModel.ClearSelection2(true);
                int i = 2;
                while (ActiveSWModel.Extension.SelectByID2(
                    child.Joint.CoordinateSystemName, "COORDSYS", 0, 0, 0, false, 0, null, 0))
                {
                    ActiveSWModel.ClearSelection2(true);
                    child.Joint.CoordinateSystemName =
                        "Origin_" + child.Joint.Name + i.ToString();
                    i++;
                }

                CreateRefOrigin(child.Joint);
                if (!string.IsNullOrEmpty(child.Joint.CoordinateSystemName) &&
                    !ReferenceCoordinateSystemNames.Contains(child.Joint.CoordinateSystemName))
                {
                    ReferenceCoordinateSystemNames.Add(child.Joint.CoordinateSystemName);
                }
            }

            if (axisName == "Automatically Generate")
            {
                if (child.Joint.Type != "fixed")
                {
                    child.Joint.AxisName = "Axis_" + child.Joint.Name;
                    ActiveSWModel.ClearSelection2(true);
                    int i = 2;
                    while (ActiveSWModel.Extension.SelectByID2(
                        child.Joint.AxisName, "AXIS", 0, 0, 0, false, 0, null, 0))
                    {
                        ActiveSWModel.ClearSelection2(true);
                        child.Joint.AxisName = "Axis_" + child.Joint.Name + i.ToString();
                        i++;
                    }
                    CreateRefAxis(child.Joint);
                    if (!string.IsNullOrEmpty(child.Joint.AxisName) &&
                        !ReferenceAxesNames.Contains(child.Joint.AxisName))
                    {
                        ReferenceAxesNames.Add(child.Joint.AxisName);
                    }
                }
                else
                {
                    child.Joint.AxisName = "";
                }
            }

            EstimateGlobalJointFromRefGeometry(child);

            coordSysName = parent.Joint.CoordinateSystemName;

            LocalizeJoint(child.Joint, coordSysName);
            return true;
        }

        // Creates a Reference Coordinate System in the SolidWorks Model to symbolize the joint location
        private void CreateRefOrigin(Joint Joint)
        {
            CreateRefOrigin(Joint.Origin, Joint.CoordinateSystemName);
        }

        // Creates a Reference Coordinate System in the SolidWorks Model to symbolize the joint location
        private void CreateRefOrigin(Origin Origin, string CoordinateSystemName)
        {
            // Adds the sketch segments and point to the 3D sketch. The sketchEnties are the actual
            // items created (and their locations)
            object[] sketchEntities = AddSketchGeometry(Origin);

            SketchPoint OriginPoint = (SketchPoint)sketchEntities[0];
            SketchSegment xaxis = (SketchSegment)sketchEntities[1];
            SketchSegment yaxis = (SketchSegment)sketchEntities[2];

            double originX = (double)sketchEntities[3]; //OriginPoint X
            double originY = (double)sketchEntities[4];
            double originZ = (double)sketchEntities[5];

            double xAxisX = (double)sketchEntities[6];
            double xAxisY = (double)sketchEntities[7];
            double xAxisZ = (double)sketchEntities[8];

            double yAxisX = (double)sketchEntities[9];
            double yAxisY = (double)sketchEntities[10];
            double yAxisZ = (double)sketchEntities[11];

            ActiveSWModel.ClearSelection2(true);
            SelectionMgr selectionManager = ActiveSWModel.SelectionManager;
            SelectData data = selectionManager.CreateSelectData();

            // First select the origin
            bool SelectedOrigin = false;
            bool SelectedXAxis = false;
            bool SelectedYAxis = false;
            if (OriginPoint != null)
            {
                data.Mark = 1;
                SelectedOrigin = OriginPoint.Select4(true, data);
            }
            if (!SelectedOrigin)
            {
                ActiveSWModel.Extension.SelectByID2(
                    "", "EXTSKETCHPOINT", originX, originY, originZ, true, 1, null, 0);
            }

            // Second, select the xaxis
            if (xaxis != null)
            {
                data.Mark = 2;
                SelectedXAxis = xaxis.Select4(true, data);
            }
            if (!SelectedXAxis)
            {
               ActiveSWModel.Extension.SelectByID2
                 ("", "EXTSKETCHSEGMENT", xAxisX, xAxisY, xAxisZ, true, 2, null, 0);
            }

            // Third, select the yaxis
            if (yaxis != null)
            {
                data.Mark = 4;
                SelectedYAxis = yaxis.Select4(true, data);
            }
            if (!SelectedYAxis)
            {
                ActiveSWModel.Extension.SelectByID2(
                    "", "EXTSKETCHSEGMENT", yAxisX, yAxisY, yAxisZ, true, 4, null, 0);
            }

            //From the selected items, insert a coordinate system.
            Feature coordinates =
                ActiveSWModel.FeatureManager.InsertCoordinateSystem(false, false, false);
            if (coordinates != null)
            {
                coordinates.Name = CoordinateSystemName;
            }
            else
            {
                logger.Error("Failed to insert coordinate system " + CoordinateSystemName);
            }
        }

        //Creates the Origin_global coordinate system
        private void CreateBaseRefOrigin(bool zIsUp)
        {
            if (!ActiveSWModel.Extension.SelectByID2(
                    "Origin_global", "COORDSYS", 0, 0, 0, false, 0, null, 0))
            {
                Joint Joint = new Joint();
                if (zIsUp)
                {
                    Joint.Origin.SetRPY(new double[] { -Math.PI / 2, 0, 0 });
                }
                else
                {
                    Joint.Origin.SetRPY(new double[] { 0, 0, 0 });
                }
                Joint.Origin.SetXYZ(new double[] { 0, 0, 0 });
                Joint.CoordinateSystemName = "Origin_global";
                if (string.IsNullOrEmpty(referenceSketchName))
                {
                    referenceSketchName = Setup3DSketch();
                }
                CreateRefOrigin(Joint);
                if (ReferenceCoordinateSystemNames != null &&
                    !ReferenceCoordinateSystemNames.Contains("Origin_global"))
                {
                    ReferenceCoordinateSystemNames.Add("Origin_global");
                }
            }
        }

        // Creates a Reference Axis to be used to calculate the joint axis
        private void CreateRefAxis(Joint Joint)
        {
            //Adds sketch segment
            SketchSegment rotaxis = AddSketchGeometry(Joint.Axis, Joint.Origin, Joint.CoordinateSystemName);
            if (rotaxis != null)
            {
                //Use special method to create the axis
                Feature featAxis = InsertAxis(rotaxis);
                if (featAxis != null)
                {
                    featAxis.Name = Joint.AxisName;
                }
            }
        }

        // Takes a links joint and calculates the local transform from the global transforms of
        // the parent and child. It also converts the axis to local values
        private void LocalizeJoint(Joint Joint, string parentCoordsysName)
        {
            MathTransform parentTransform = GetCoordinateSystemTransform(parentCoordsysName);
            if (parentTransform == null)
            {
                logger.Warn("Could not get parent coordinate system transform: " + parentCoordsysName);
                return;
            }

            MathTransform coordsysTransform =
                GetCoordinateSystemTransform(Joint.CoordinateSystemName);
            if (coordsysTransform == null)
            {
                logger.Warn("Could not get child coordinate system transform: " + Joint.CoordinateSystemName);
                return;
            }

            Matrix<double> ParentJointGlobalTransform =
                MathOps.GetTransformation(parentTransform);

            //Transform from global origin to child joint
            Matrix<double> ChildJointGlobalTransform =
                MathOps.GetTransformation(coordsysTransform);
            Matrix<double> ChildJointOrigin =
                ParentJointGlobalTransform.Inverse() * ChildJointGlobalTransform;

            //Localize the axis to the Link's coordinate system.
            Joint.Axis.SetXYZ(LocalizeAxis(Joint.Axis.GetXYZ(), Joint.CoordinateSystemName));

            // Get the array values and threshold them so small values are set to 0.
            Joint.Origin.SetXYZ(MathOps.GetXYZ(ChildJointOrigin));
            Joint.Origin.SetXYZ(MathOps.Threshold(Joint.Origin.GetXYZ(), 0.00001));
            Joint.Origin.SetRPY(MathOps.GetRPY(ChildJointOrigin));
            Joint.Origin.SetRPY(MathOps.Threshold(Joint.Origin.GetRPY(), 0.00001));
        }

        // Funny method I created that inserts a RefAxis and then finds the reference to it.
        private Feature InsertAxis(SketchSegment axis)
        {
            if (axis == null)
            {
                return null;
            }
            //First select the axis
            SelectData data = ActiveSWModel.SelectionManager.CreateSelectData();
            axis.Select4(false, data);

            //Get the features before the axis is created
            object[] featuresBefore = ActiveSWModel.FeatureManager.GetFeatures(true) as object[];
            HashSet<int> beforeIds = new HashSet<int>();
            if (featuresBefore != null)
            {
                foreach (object obj in featuresBefore)
                {
                    if (obj is Feature f)
                    {
                        beforeIds.Add(f.GetID());
                    }
                }
            }

            //Create the axis
            ActiveSWModel.InsertAxis2(true);

            //Get the features after the axis is created
            object[] featuresAfter = ActiveSWModel.FeatureManager.GetFeatures(true) as object[];
            if (featuresAfter == null)
            {
                return null;
            }

            //It was probably added at the end (hence .Reverse())
            foreach (object obj in featuresAfter.Reverse())
            {
                //If the feature in featuresAfter is not in featuresBefore, its gotta be the
                // axis we inserted
                if (obj is Feature feat && !beforeIds.Contains(feat.GetID()))
                {
                    return feat;
                }
            }
            return null;
        }

        // Inserts a sketch into the main assembly and name it
        private string Setup3DSketch()
        {
            if (ActiveSWModel.SketchManager.ActiveSketch != null)
            {
                ActiveSWModel.SketchManager.Insert3DSketch(true);
            }

            bool sketchExists =
                ActiveSWModel.Extension.SelectByID2(
                    "URDF Reference", "SKETCH", 0, 0, 0, false, 0, null, 0);
            if (sketchExists)
            {
                ActiveSWModel.ClearSelection2(true);
                return "URDF Reference";
            }

            ActiveSWModel.SketchManager.Insert3DSketch(true);
            ActiveSWModel.SketchManager.CreatePoint(0, 0, 0);
            IFeature sketch = ActiveSWModel.SketchManager.ActiveSketch as IFeature;
            if (ActiveSWModel.SketchManager.ActiveSketch != null)
            {
                ActiveSWModel.SketchManager.Insert3DSketch(true);
            }
            if (sketch != null)
            {
                sketch.Name = "URDF Reference";
            }
            return sketch?.Name ?? "URDF Reference";
        }

        // Adds lines and a point to create the entities for a reference coordinates
        private object[] AddSketchGeometry(Origin Origin)
        {
            //Calculate the lines that need to be drawn
            Matrix<double> transform = MathOps.GetRotation(Origin.GetRPY());
            Matrix<double> Axes = 0.01 * DenseMatrix.CreateIdentity(4);
            Matrix<double> tA = transform * Axes;

            SketchPoint OriginPoint = null;
            SketchSegment XAxis = null;
            SketchSegment YAxis = null;
            try
            {
                //Find if the sketch exists first
                if (ActiveSWModel.SketchManager.ActiveSketch == null)
                {
                    if (string.IsNullOrEmpty(referenceSketchName))
                    {
                        referenceSketchName = Setup3DSketch();
                    }
                    bool sketchExists =
                        ActiveSWModel.Extension.SelectByID2(
                            referenceSketchName, "SKETCH", 0, 0, 0, false, 0, null, 0);
                    if (!sketchExists)
                    {
                        throw new Exception("Reference sketch " + referenceSketchName + " does not exist");
                    }
                    ActiveSWModel.SketchManager.Insert3DSketch(true);
                }

                // origin at X, Y, Z
                OriginPoint = ActiveSWModel.SketchManager.CreatePoint(Origin.X,
                                                                          Origin.Y,
                                                                          Origin.Z);

                // xAxis is a 1cm line from the origin in the direction of the xaxis of the coordinate system
                XAxis = ActiveSWModel.SketchManager.CreateLine(Origin.X,
                                                                             Origin.Y,
                                                                             Origin.Z,
                                                                             Origin.X + tA[0, 0],
                                                                             Origin.Y + tA[1, 0],
                                                                             Origin.Z + tA[2, 0]);
                if (XAxis != null)
                {
                    XAxis.ConstructionGeometry = true;
                }

                //yAxis is a 1cm line from the origin in the direction of the yaxis of the coordinate system
                YAxis = ActiveSWModel.SketchManager.CreateLine(Origin.X,
                                                                             Origin.Y,
                                                                             Origin.Z,
                                                                             Origin.X + tA[0, 1],
                                                                             Origin.Y + tA[1, 1],
                                                                             Origin.Z + tA[2, 1]);
                if (YAxis != null)
                {
                    YAxis.ConstructionGeometry = true;
                }
            }
            finally
            {
                //Close the sketch
                if (ActiveSWModel.SketchManager.ActiveSketch != null)
                {
                    ActiveSWModel.SketchManager.Insert3DSketch(true);
                }
            }

            // Return an array of objects representing the sketch items that were just inserted,
            // as well as the actual locations of those objecs (aids selection).
            return new object[] { OriginPoint, XAxis, YAxis,
                Origin.X, Origin.Y, Origin.Z,
                Origin.X + tA[0, 0], Origin.Y + tA[1, 0], Origin.Z + tA[2, 0],
                Origin.X + tA[0, 1], Origin.Y + tA[1, 1], Origin.Z + tA[2, 1] };
        }

        //Inserts a sketch segment for use when creating a Reference Axis
        private SketchSegment AddSketchGeometry(Axis axis, Origin origin, string coordSysName)
        {
            try
            {
                if (ActiveSWModel.SketchManager.ActiveSketch == null)
                {
                    if (string.IsNullOrEmpty(referenceSketchName))
                    {
                        referenceSketchName = Setup3DSketch();
                    }
                    bool sketchExists = ActiveSWModel.Extension.SelectByID2(
                        referenceSketchName, "SKETCH", 0, 0, 0, false, 0, null, 0);
                    if (!sketchExists)
                    {
                        throw new Exception("Reference sketch " + referenceSketchName + " does not exist");
                    }
                    ActiveSWModel.SketchManager.Insert3DSketch(true);
                }

                bool flip = CheckReverseAxis(axis, coordSysName);
                double sign = (flip) ? -1.0 : 1.0;

                //Insert sketch segment 0.1m long centered on the origin.
                SketchSegment rotAxis = ActiveSWModel.SketchManager.CreateLine(
                    origin.X + sign * 0.05 * axis.X,
                    origin.Y + sign * 0.05 * axis.Y,
                    origin.Z + sign * 0.05 * axis.Z,
                    origin.X - sign * 0.05 * axis.X,
                    origin.Y - sign * 0.05 * axis.Y,
                    origin.Z - sign * 0.05 * axis.Z);
                if (rotAxis == null)
                {
                    return null;
                }
                rotAxis.ConstructionGeometry = true;
                rotAxis.Width = 2;
                return rotAxis;
            }
            finally
            {
                //Close sketch
                if (ActiveSWModel.SketchManager.ActiveSketch != null)
                {
                    ActiveSWModel.SketchManager.Insert3DSketch(true);
                }
            }
        }

        // Checks if an axis to be created should be flipped, so as to favor positive directions of rotation
        // around the joint coordinate system's dominant axis (prioritizing +Z for the right-hand rule).
        private bool CheckReverseAxis(Axis axis, string coordSysName)
        {
            MathTransform coordsysTransform = GetCoordinateSystemTransform(coordSysName);
            double[] transformedAxis = LocalizeAxisRaw(axis.GetXYZ(), coordsysTransform);
            return ShouldReverseLocalAxis(transformedAxis);
        }

        // Checks whether a localized axis vector points in the negative direction of its dominant
        // coordinate axis (prioritizing Z for the standard URDF right-hand rule around +Z).
        // SolidWorks Reference Axes have no user-visible orientation arrow, so their raw start->end
        // direction is arbitrary until oriented relative to the joint's Reference Coordinate System.
        private static bool ShouldReverseLocalAxis(double[] localAxis)
        {
            if (localAxis == null || localAxis.Length < 3)
            {
                return false;
            }

            double absX = Math.Abs(localAxis[0]);
            double absY = Math.Abs(localAxis[1]);
            double absZ = Math.Abs(localAxis[2]);

            if (absZ >= absX && absZ >= absY)
            {
                return localAxis[2] < 0;
            }
            if (absY >= absX)
            {
                return localAxis[1] < 0;
            }
            return localAxis[0] < 0;
        }

        private static double[] OrientAxisPositive(double[] localAxis)
        {
            if (ShouldReverseLocalAxis(localAxis))
            {
                for (int i = 0; i < localAxis.Length; i++)
                {
                    localAxis[i] = (localAxis[i] == 0.0) ? 0.0 : -localAxis[i];
                }
            }
            return localAxis;
        }

        //Calculates the free degree of freedom (if exists), and then determines the location of the joint,
        // the axis of rotation/translation, and the type of joint
        public Boolean EstimateGlobalJointFromComponents(Link parent, Link child)
        {
            if (child == null || child.SWMainComponent == null)
            {
                logger.Warn("Cannot estimate joint: child or SWMainComponent is null");
                return false;
            }

            Boolean success = false;
            List<Component2> fixedComponents = new List<Component2>();
            List<Mate2> limitMates = new List<Mate2>();
            bool matesUnsuppressed = false;

            try
            {
                // Fix parent components so that only the actual degree of freedom can be detected.
                fixedComponents = FixComponents(parent);

                // Suppress Limit Mates to properly find degrees of freedom. They don't work with the API call
                limitMates = SuppressLimitMates(child.SWMainComponent);

                int R1Status = 0, R1DirStatus = 0, R2Status = 0, R2DirStatus = 0, L1Status = 0, L2Status = 0;
                MathPoint RPoint1 = null, RPoint2 = null;
                MathVector RDir1 = null, RDir2 = null, LDir1 = null, LDir2 = null;
                int remainingDOFs = -1;

                try
                {
                    // The wonderful undocumented API call I found to get the degrees of freedom in a joint.
                    // https://forum.solidworks.com/thread/57414
                    remainingDOFs =
                        child.SWMainComponent.GetRemainingDOFs(
                            out R1Status, out RPoint1, out R1DirStatus, out RDir1,
                            out R2Status, out RPoint2, out R2DirStatus, out RDir2,
                            out L1Status, out LDir1,
                            out L2Status, out LDir2);
                }
                catch (Exception ex)
                {
                    logger.Warn("GetRemainingDOFs failed for component " + (child.SWMainComponent.Name2 ?? ""), ex);
                    return false;
                }

                if (RPoint1 != null)
                {
                    logger.Info("R1: " + R1Status + ", " + RPoint1 + ", " + R1DirStatus + ", " + (RDir1 != null ? RDir1.ArrayData : "null"));
                }
                else
                {
                    logger.Info("R1: " + R1Status + ", " + R1DirStatus);
                }

                if (RPoint2 != null)
                {
                    logger.Info("R2: " + R2Status + ", " + RPoint2 + ", " + R2DirStatus + ", " + (RDir2 != null ? RDir2.ArrayData : "null"));
                }
                else
                {
                    logger.Info("R2: " + R2Status + ", " + R2DirStatus);
                }
                if (LDir1 != null)
                {
                    logger.Info("L1: " + L1Status + ", " + LDir1.ArrayData);
                }
                else
                {
                    logger.Info("L1: " + L1Status);
                }
                if (LDir2 != null)
                {
                    logger.Info("L2: " + L2Status + ", " + LDir2.ArrayData);
                }
                else
                {
                    logger.Info("L2: " + L2Status);
                }

                MathTransform childTransform = child.SWMainComponent.Transform2;
                if (childTransform == null)
                {
                    logger.Warn("Transform2 is null for component " + (child.SWMainComponent.Name2 ?? ""));
                    return false;
                }

                int degreesOfFreedom = remainingDOFs;
                bool autoDetectType = string.IsNullOrEmpty(child.Joint.Type) || child.Joint.Type == "Automatically Detect";

                // Convert the gotten degrees of freedom to a joint type, origin and axis
                if (autoDetectType)
                {
                    child.Joint.Type = "fixed";
                }
                child.Joint.Origin.SetXYZ(MathOps.GetXYZ(childTransform));
                child.Joint.Origin.SetRPY(MathOps.GetRPY(childTransform));

                if (degreesOfFreedom == 0 && (R1Status + L1Status > 0))
                {
                    if (R1Status == 1 && RDir1?.ArrayData is double[] rDir && RPoint1?.ArrayData is double[] rPt)
                    {
                        success = true;
                        if (autoDetectType)
                        {
                            child.Joint.Type = "continuous";
                        }
                        child.Joint.Axis.SetXYZ(rDir);
                        child.Joint.Origin.SetXYZ(rPt);
                        child.Joint.Origin.SetRPY(MathOps.GetRPY(childTransform));
                        MoveOrigin(parent, child);
                    }
                    else if (L1Status == 1 && LDir1?.ArrayData is double[] lDir)
                    {
                        success = true;
                        if (autoDetectType)
                        {
                            child.Joint.Type = "prismatic";
                        }
                        child.Joint.Axis.SetXYZ(lDir);
                        child.Joint.Origin.SetXYZ(MathOps.GetXYZ(childTransform));
                        child.Joint.Origin.SetRPY(MathOps.GetRPY(childTransform));
                        MoveOrigin(parent, child);
                    }
                }
                child.Joint.Origin.SetXYZ(MathOps.Threshold(child.Joint.Origin.GetXYZ(), 0.00001));
                child.Joint.Origin.SetRPY(MathOps.Threshold(child.Joint.Origin.GetRPY(), 0.00001));
                UnsuppressLimitMates(limitMates);
                matesUnsuppressed = true;
                if (limitMates.Count > 0 && ComputeJointLimits)
                {
                    AddLimits(child.Joint, limitMates, parent.SWMainComponent, child.SWMainComponent);
                }
            }
            finally
            {
                if (!matesUnsuppressed && limitMates.Count > 0)
                {
                    UnsuppressLimitMates(limitMates);
                }
                UnFixComponents(fixedComponents);
            }
            return success;
        }

        //This now needs to be able to get the component, and it's associated coordinate system name.
        //Then it needs to transform to the top level assembly (sounds like fun).
        private void EstimateGlobalJointFromRefGeometry(Link child)
        {
            MathTransform GlobalCoordsysTransform =
                GetCoordinateSystemTransform(child.Joint.CoordinateSystemName);
            if (GlobalCoordsysTransform == null)
            {
                logger.Warn(
                    string.Format("Joint transform for coordinate system {0} could not be computed for joint {1}", 
                        child.Joint.CoordinateSystemName, child.Joint.Name));
                return;
            }
            child.Joint.Origin.SetXYZ(MathOps.GetXYZ(GlobalCoordsysTransform));
            child.Joint.Origin.SetRPY(MathOps.GetRPY(GlobalCoordsysTransform));
            bool hasExplicitAxis = !string.IsNullOrWhiteSpace(child.Joint.AxisName) &&
                child.Joint.AxisName != "None" &&
                child.Joint.AxisName != "Automatically Generate";
            if (child.Joint.Type != "fixed" || hasExplicitAxis)
            {
                EstimateAxis(child.Joint);
            }
        }

        // Method to get the SolidWorks MathTransform from a coordinate system. This method can account for
        // coordinate systems that are embedded in subcomponents, and apply the correct transformation to return
        // it to a global transform. It assumes that the coordinate system name is formatted like:
        // "Coordinate System 1 <assy/subassy/comp>" where the full Component2.Name2 is between the <>
        private MathTransform GetCoordinateSystemTransform(string CoordinateSystemName)
        {
            if (CoordinateSystemName == null)
            {
                throw new Exception("Coordinate system string is null");
            }
            ModelDoc2 ComponentModel = ActiveSWModel;
            MathTransform ComponentTransform = default;
            Dictionary<string, string> names = GetComponentRefGeoNames(CoordinateSystemName);
            string geoName = names["geo"];
            string componentStr = names["component"];

            if (!string.IsNullOrEmpty(componentStr))
            {
                AssemblyDoc assy = ActiveSWModel as AssemblyDoc;
                object[] components = assy?.GetComponents(false) as object[];
                if (components == null)
                {
                    return null;
                }
                bool found = false;
                foreach (Component2 comp in components)
                {
                    if (comp != null && comp.Name2 == componentStr)
                    {
                        ComponentModel = comp.GetModelDoc2();
                        ComponentTransform = comp.Transform2;
                        found = true;
                        break;
                    }
                }
                if (!found || ComponentModel == null)
                {
                    return null;
                }
            }

            if (ComponentModel == null)
            {
                return null;
            }
            MathTransform LocalCoordsysTransform =
                ComponentModel.Extension.GetCoordinateSystemTransformByName(geoName);
            if (LocalCoordsysTransform == null)
            {
                return null;
            }
            MathTransform GlobalCoordsysTransform = (ComponentTransform == null) ?
                LocalCoordsysTransform : LocalCoordsysTransform.Multiply(ComponentTransform);
            return GlobalCoordsysTransform;
        }

        private void MoveOrigin(Link parent, Link nonLocalizedChild)
        {
            if (parent == null || nonLocalizedChild == null || nonLocalizedChild.SWComponents == null)
            {
                return;
            }
            double[] xyzJointAxis = nonLocalizedChild.Joint.Axis.GetXYZ();
            if (xyzJointAxis == null || xyzJointAxis.Length < 3 ||
                (Math.Abs(xyzJointAxis[0]) < 1e-12 &&
                 Math.Abs(xyzJointAxis[1]) < 1e-12 &&
                 Math.Abs(xyzJointAxis[2]) < 1e-12))
            {
                return;
            }

            double xMax = Double.MinValue;
            double yMax = Double.MinValue;
            double zMax = Double.MinValue;
            double xMin = Double.MaxValue;
            double yMin = Double.MaxValue;
            double zMin = Double.MaxValue;
            bool hasBox = false;

            foreach (Component2 comp in nonLocalizedChild.SWComponents)
            {
                if (comp == null)
                {
                    continue;
                }
                // Returns box as [ XCorner1, YCorner1, ZCorner1, XCorner2, YCorner2, ZCorner2 ]
                double[] points = comp.GetBox(false, false) as double[];
                if (points == null || points.Length < 6)
                {
                    continue;
                }
                hasBox = true;
                xMax = MathOps.Max(points[0], points[3], xMax);
                yMax = MathOps.Max(points[1], points[4], yMax);
                zMax = MathOps.Max(points[2], points[5], zMax);
                xMin = MathOps.Min(points[0], points[3], xMin);
                yMin = MathOps.Min(points[1], points[4], yMin);
                zMin = MathOps.Min(points[2], points[5], zMin);
            }
            if (!hasBox)
            {
                return;
            }

            string coordsys = parent.Joint.CoordinateSystemName;
            MathTransform parentTransform = GetCoordinateSystemTransform(coordsys);
            if (parentTransform == null)
            {
                return;
            }

            double[] xyzParent = MathOps.GetXYZ(parentTransform);
            double[] xyzOrigin = nonLocalizedChild.Joint.Origin.GetXYZ();
            double[] idealOrigin =
                MathOps.ClosestPointOnLineToPoint(xyzParent, xyzJointAxis, xyzOrigin);

            nonLocalizedChild.Joint.Origin.SetXYZ(
                MathOps.ClosestPointOnLineWithinBox(xMin, xMax, yMin, yMax, zMin, zMax,
                    xyzJointAxis, idealOrigin));
        }

        // Calculates the axis from a Reference Axis in the model
        private void EstimateAxis(Joint Joint)
        {
            Joint.Axis.SetXYZ(EstimateAxis(Joint.AxisName));
        }

        //This doesn't seem to get the right values for the estimatedAxis. Check the actual values
        public double[] EstimateAxis(string axisName)
        {
            //Select the axis
            ActiveSWModel.ClearSelection2(true);

            return GetRefAxis(axisName);
        }

        private double[] GetRefAxis(string axisStr)
        {
            double[] axisVector = new double[3];
            if (string.IsNullOrEmpty(axisStr))
            {
                return axisVector;
            }

            ModelDoc2 ComponentModel = ActiveSWModel;
            MathTransform ComponentTransform = default;

            Dictionary<string, string> names = GetComponentRefGeoNames(axisStr);
            string axisName = names["geo"];
            string componentStr = names["component"];

            if (!string.IsNullOrEmpty(componentStr))
            {
                AssemblyDoc assy = ActiveSWModel as AssemblyDoc;
                object[] components = assy?.GetComponents(false) as object[];
                if (components == null)
                {
                    return axisVector;
                }
                bool found = false;
                foreach (Component2 comp in components)
                {
                    if (comp != null && comp.Name2 == componentStr)
                    {
                        ComponentModel = comp.GetModelDoc2();
                        ComponentTransform = comp.Transform2;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return axisVector;
                }
            }

            if (ComponentModel == null)
            {
                return axisVector;
            }

            Feature feat = null;
            if (ComponentModel is PartDoc partDoc)
            {
                feat = partDoc.FeatureByName(axisName) as Feature;
            }
            else if (ComponentModel is AssemblyDoc subAssyDoc)
            {
                feat = subAssyDoc.FeatureByName(axisName) as Feature;
            }

            if (feat == null)
            {
                bool selected =
                    ComponentModel.Extension.SelectByID2(axisName, "AXIS", 0, 0, 0, false, 0, null, 0);
                if (selected)
                {
                    feat = ComponentModel.SelectionManager.GetSelectedObject6(1, 0) as Feature;
                }
            }

            if (feat != null)
            {
                RefAxis axis = feat.GetSpecificFeature2() as RefAxis;
                if (axis != null)
                {
                    // GetRefAxisParams returns {startX, startY, startZ, endX, endY, endZ}
                    double[] axisParams = axis.GetRefAxisParams() as double[];
                    if (axisParams != null && axisParams.Length >= 6)
                    {
                        axisVector[0] = axisParams[0] - axisParams[3];
                        axisVector[1] = axisParams[1] - axisParams[4];
                        axisVector[2] = axisParams[2] - axisParams[5];

                        // Normalize and cleanup
                        axisVector = MathOps.PNorm(axisVector, 2);

                        // Transform to proper coordinates
                        axisVector = GlobalAxis(axisVector, ComponentTransform);
                    }
                }
            }

            return axisVector;
        }

        //This is called whenever the pull down menu is changed and the axis needs to be
        // recalculated in reference to the coordinate system
        public double[] LocalizeAxis(double[] Axis, string coordsys)
        {
            MathTransform coordsysTransform = GetCoordinateSystemTransform(coordsys);
            return LocalizeAxis(Axis, coordsysTransform);
        }

        // Localizes the axis into the joint coordinate system and orients it along the positive
        // dominant coordinate axis (+Z right-hand rule when aligned with Z).
        private static double[] LocalizeAxis(double[] Axis, MathTransform coordsysTransform)
        {
            return OrientAxisPositive(LocalizeAxisRaw(Axis, coordsysTransform));
        }

        private static double[] LocalizeAxisRaw(double[] Axis, MathTransform coordsysTransform)
        {
            if (Axis == null || Axis.Length < 3)
            {
                return Axis;
            }
            double[] result = new double[] { Axis[0], Axis[1], Axis[2] };
            if (coordsysTransform != null)
            {
                Vector<double> vec = new DenseVector(new double[] { result[0], result[1], result[2], 0 });
                Matrix<double> transform = MathOps.GetTransformation(coordsysTransform);
                vec = transform.Inverse() * vec;
                result[0] = vec[0]; result[1] = vec[1]; result[2] = vec[2];
            }
            return MathOps.Threshold(result, 0.00001);
        }

        private static double[] GlobalAxis(double[] axis, Matrix<double> transform)
        {
            if (transform == null)
            {
                return axis;
            }
            double[] transformedAxis = new double[axis.Length];
            Vector<double> transformedVector = new DenseVector(new double[] { axis[0], axis[1], axis[2], 0 });
            transformedVector = transform * transformedVector;
            transformedAxis[0] = transformedVector[0];
            transformedAxis[1] = transformedVector[1];
            transformedAxis[2] = transformedVector[2];
            return MathOps.Threshold(transformedAxis, 0.00001);
        }

        private static double[] GlobalAxis(double[] axis, MathTransform coordsysTransform)
        {
            if (coordsysTransform != null)
            {
                Matrix<double> transform = MathOps.GetTransformation(coordsysTransform);
                return GlobalAxis(axis, transform);
            }
            return axis;
        }

        // Creates a list of all the features of this type.
        private Dictionary<string, List<Feature>> GetFeaturesOfType(string featureName, bool topLevelOnly)
        {
            Dictionary<string, List<Feature>> features = new Dictionary<string, List<Feature>>();
            GetFeaturesOfType(ActiveSWModel, featureName, topLevelOnly, "", features);
            return features;
        }

        private void GetFeaturesOfType(ModelDoc2 modelDoc, string featureName,
            bool topLevelOnly, string keyName, Dictionary<string, List<Feature>> features)
        {
            string fileName = (string.IsNullOrWhiteSpace(keyName)) ? modelDoc.GetTitle() : keyName;
            logger.Info("Retrieving features of type [" + featureName + "] from " + fileName);

            features[keyName] = new List<Feature>();

            object[] featureObjects = modelDoc.FeatureManager.GetFeatures(false);
            if (featureObjects == null)
            {
                logger.Info("No features found in " + modelDoc.GetTitle());
                return;
            }

            logger.Info("Found " + featureObjects.Length + " in " + fileName);
            foreach (Feature feat in featureObjects)
            {
                if (feat.GetTypeName2() == featureName)
                {
                    features[keyName].Add(feat);
                }
            }

            logger.Info("Found " + features[keyName].Count + " features of type [" + featureName + "] in " + fileName);
            if (!topLevelOnly && modelDoc.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                logger.Info("Proceeding through assembly components");
                AssemblyDoc assyDoc = (AssemblyDoc)modelDoc;

                // Get top level components in an assembly. If the user wants to use a reference
                // coordinate system or axis not located in the top level assembly, then it will
                // need to be in a top level component. This will probably be ok because most
                // users keep their reference geometry in the top level assembly as it is.
                object[] components = assyDoc.GetComponents(true);

                // If there are no components in an assembly, this object will be null.
                if (components != null)
                {
                    logger.Info(components.Length + " components to check");
                    foreach (Component2 comp in components)
                    {
                        ModelDoc2 doc = comp.GetModelDoc2();
                        if (doc != null)
                        {
                            //We already have all the components in an assembly, we don't want
                            // to recur as we go through them. (topLevelOnly = true)
                            GetFeaturesOfType(doc, featureName, true, comp.Name2, features);
                        }
                    }
                }
            }
        }

        private static Dictionary<string, string> GetComponentRefGeoNames(string StringToParse)
        {
            if (StringToParse == null)
            {
                return new Dictionary<string, string>
                {
                    ["geo"] = "",
                    ["component"] = ""
                };
            }
            string RefGeoName = StringToParse;
            string ComponentName = "";
            if (StringToParse.Contains("<") && StringToParse.Contains(">"))
            {
                int indexFirst = StringToParse.LastIndexOf('<');
                int indexLast = StringToParse.IndexOf('>', indexFirst);
                if (indexLast > indexFirst)
                {
                    ComponentName = StringToParse.Substring(indexFirst + 1, indexLast - indexFirst - 1);
                    string RefGeoNameUnTrimmed = StringToParse.Substring(0, indexFirst);
                    RefGeoName = RefGeoNameUnTrimmed.Trim();
                }
            }

            Dictionary<string, string> dict = new Dictionary<string, string>
            {
                ["geo"] = RefGeoName,
                ["component"] = ComponentName
            };
            return dict;
        }

        private List<string> FindRefGeoNames(string FeatureName)
        {
            Dictionary<string, List<Feature>> features = GetFeaturesOfType(FeatureName, false);
            List<string> featureNames = new List<string>();
            foreach (string key in features.Keys)
            {
                foreach (Feature feat in features[key])
                {
                    if (String.IsNullOrWhiteSpace(key))
                    {
                        featureNames.Add(feat.Name);
                    }
                    else
                    {
                        featureNames.Add(feat.Name + " <" + key + ">");
                    }
                }
            }
            return featureNames;
        }

        public void UpdateReferenceGeometries()
        {
            ReferenceCoordinateSystemNames.Clear();
            ReferenceAxesNames.Clear();

            if (ActiveSWModel == null)
            {
                return;
            }

            List<string> coordinateSystemNames = FindRefGeoNames("CoordSys");
            List<string> axesNames = FindRefGeoNames("RefAxis");

            ReferenceCoordinateSystemNames.AddRange(coordinateSystemNames);
            ReferenceAxesNames.AddRange(axesNames);
        }

        public List<string> GetRefCoordinateSystems()
        {
            return new List<string>(ReferenceCoordinateSystemNames);
        }

        public List<string> GetRefAxes()
        {
            return new List<string>(ReferenceAxesNames);
        }

        //This method adds in the limits from a limit mate, to make a joint a revolute joint.
        // It really needs to checked for correctness.
        private static void AddLimits(Joint Joint, List<Mate2> limitMates,
            Component2 parentComponent, Component2 childComponent)
        {
            if (Joint == null || limitMates == null || parentComponent == null || childComponent == null)
            {
                return;
            }
            logger.Info("Parent SW Component: " + (parentComponent.Name2 ?? ""));
            logger.Info("Child SW Component: " + (childComponent.Name2 ?? ""));
            // The number of limit Mates should only be one. But for completeness, I cycle through
            // every found limit mate.
            foreach (Mate2 swMate in limitMates)
            {
                if (swMate == null)
                {
                    continue;
                }
                logger.Info("Determining limit mate eligibility ");
                List<Component2> entities = new List<Component2>();
                for (int i = 0; i < swMate.GetMateEntityCount(); i++)
                {
                    MateEntity2 entity = swMate.MateEntity(i);

                    // Check if entity or entity.ReferenceComponent is null and skip if so
                    if (entity == null || entity.ReferenceComponent == null)
                    {
                        logger.Warn("Mate entity has no reference component");
                        continue;
                    }

                    entities.Add(entity.ReferenceComponent);
                    logger.Info("Adding component entity: " + (entity.ReferenceComponent.Name2 ?? ""));

                    Component2 parent = entity.ReferenceComponent.GetParent();
                    while (parent != null)
                    {
                        logger.Info("Adding component entity: " + (parent.Name2 ?? ""));
                        entities.Add(parent);
                        parent = parent.GetParent();
                    }
                }

                if (entities.Contains(parentComponent) && entities.Contains(childComponent))
                {
                    // [TODO] This assumes the limit mate limits the right degree of freedom,
                    // it really should check that assumption
                    if (((Joint.Type == "continuous" || Joint.Type == "revolute") && swMate.Type ==
                            (int)swMateType_e.swMateANGLE) ||
                        (Joint.Type == "prismatic" && swMate.Type ==
                            (int)swMateType_e.swMateDISTANCE))
                    {
                        // Unclear if flipped is the right thing we want to be checking here.
                        // From a sample size of 1, in SolidWorks it appears that an aligned and
                        // anti-aligned mates are NOT flipped...
                        if (!swMate.Flipped)
                        {
                            // Reverse mate directions, for some reason
                            Joint.Limit.Upper = -swMate.MinimumVariation;
                            Joint.Limit.Lower = -swMate.MaximumVariation;
                        }
                        else
                        {
                            // Lucky me that no conversion is necessary
                            Joint.Limit.Upper = swMate.MaximumVariation;
                            Joint.Limit.Lower = swMate.MinimumVariation;
                        }
                        if (Joint.Type == "continuous")
                        {
                            Joint.Type = "revolute";
                        }
                    }
                }
            }
        }

        // Suppresses limit mates to make it easier to find the free degree of freedom in a joint
        private static List<Mate2> SuppressLimitMates(IComponent2 component)
        {
            List<Mate2> limitMates = new List<Mate2>();
            if (component == null)
            {
                return limitMates;
            }

            object[] objs = component.GetMates() as object[];

            //limit mates aren't always present
            if (objs != null)
            {
                foreach (object obj in objs)
                {
                    if (obj is Mate2 swMate)
                    {
                        if (swMate.Type != (int)swMateType_e.swMateDISTANCE &&
                            swMate.Type != (int)swMateType_e.swMateANGLE)
                        {
                            continue;
                        }
                        if (swMate.MinimumVariation != swMate.MaximumVariation)
                        {
                            Feature feat = swMate as Feature;
                            if (feat == null)
                            {
                                continue;
                            }
                            bool[] supp = feat.IsSuppressed2(
                                (int)swInConfigurationOpts_e.swThisConfiguration, null) as bool[];
                            if (supp != null && supp.Length > 0 && supp[0])
                            {
                                continue;
                            }
                            limitMates.Add(swMate);
                        }
                    }
                }
            }

            foreach (Mate2 swMate in limitMates)
            {
                Feature feat = (Feature)swMate;
                feat.Select2(false, 0);
                feat.SetSuppression2((int)swFeatureSuppressionAction_e.swSuppressFeature,
                    (int)swInConfigurationOpts_e.swThisConfiguration, null);
            }

            return limitMates;
        }

        // Unsuppresses limit mates that were suppressed before
        private static void UnsuppressLimitMates(List<Mate2> limitMates)
        {
            if (limitMates == null)
            {
                return;
            }
            foreach (Mate2 swMate in limitMates)
            {
                Feature feat = swMate as Feature;
                if (feat != null)
                {
                    feat.SetSuppression2((int)swFeatureSuppressionAction_e.swUnSuppressFeature,
                        (int)swInConfigurationOpts_e.swThisConfiguration, null);
                }
            }
        }

        //Unfixes components that were fixed to find the free degree of freedom
        private void UnFixComponents(List<Component2> components)
        {
            if (components == null || components.Count == 0)
            {
                return;
            }
            foreach (Component2 comp in components)
            {
                if (comp != null)
                {
                    logger.Info("Unfixing component " + comp.GetID());
                }
            }

            CommonSwOperations.SelectComponents(ActiveSWModel, components, true);
            AssemblyDoc assy = ActiveSWModel as AssemblyDoc;
            assy?.UnfixComponent();
        }

        //Verifies that the reference geometry still exists. This can happen if the reference
        // geometry was deleted but the configuration was kept
        private void CheckRefGeometryExists(Link link)
        {
            if (!CheckRefCoordsysExists(link.Joint.CoordinateSystemName))
            {
                if (!string.IsNullOrEmpty(link.Joint.CoordinateSystemName) &&
                    link.Joint.CoordinateSystemName != "Automatically Generate")
                {
                    logger.Warn($"Coordinate system '{link.Joint.CoordinateSystemName}' for link '{link.Name}' " +
                        $"was not found in available reference coordinate systems ({ReferenceCoordinateSystemNames.Count} found); " +
                        "falling back to 'Automatically Generate'");
                }
                link.Joint.CoordinateSystemName = "Automatically Generate";
            }
            if (!link.isFixedFrame && link.Joint.Type != "fixed" && !CheckRefAxisExists(link.Joint.AxisName))
            {
                if (!string.IsNullOrEmpty(link.Joint.AxisName) &&
                    link.Joint.AxisName != "Automatically Generate")
                {
                    logger.Warn($"Reference axis '{link.Joint.AxisName}' for link '{link.Name}' " +
                        $"was not found in available reference axes ({ReferenceAxesNames.Count} found); " +
                        "falling back to 'Automatically Generate'");
                }
                link.Joint.AxisName = "Automatically Generate";
            }
        }

        private bool CheckRefCoordsysExists(string OriginName)
        {
            return ReferenceCoordinateSystemNames.Contains(OriginName);
        }

        private bool CheckRefAxisExists(string AxisName)
        {
            return ReferenceAxesNames.Contains(AxisName);
        }

        private List<Component2> GetParentAncestorComponents(Link node)
        {
            List<Component2> components = new List<Component2>();
            if (node == null)
            {
                return components;
            }
            if (node.SWComponents != null)
            {
                components.AddRange(node.SWComponents);
            }
            if (node.Parent != null)
            {
                components.AddRange(GetParentAncestorComponents(node.Parent));
            }
            return components;
        }

        //Used to fix components to estimate the degree of freedom.
        private List<Component2> FixComponents(Link parent)
        {
            List<Component2> componentsToUnfix = new List<Component2>();
            if (parent == null)
            {
                return componentsToUnfix;
            }
            logger.Info("Fixing components for " + parent.Name);
            List<Component2> componentsToFix = GetParentAncestorComponents(parent);
            if (componentsToFix.Count == 0)
            {
                return componentsToUnfix;
            }
            foreach (Component2 comp in componentsToFix)
            {
                if (comp == null)
                {
                    continue;
                }
                logger.Info("Fixing " + comp.GetID());
                if (!comp.IsFixed())
                {
                    componentsToUnfix.Add(comp);
                }
                else
                {
                    logger.Info("Component " + comp.GetID() + " is already fixed");
                }
            }
            CommonSwOperations.SelectComponents(ActiveSWModel, componentsToFix, true);
            AssemblyDoc assy = ActiveSWModel as AssemblyDoc;
            assy?.FixComponent();
            return componentsToUnfix;
        }

        #endregion Joint methods
    }

    public enum MeshExportFormat
    {
        STL,
        THREEDXML
    }
}