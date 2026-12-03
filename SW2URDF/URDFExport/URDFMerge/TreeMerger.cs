using SolidWorks.Interop.sldworks;
using SW2URDF.URDF;
using System.Collections.Generic;
using System.Windows.Controls;

namespace SW2URDF.URDFExport.URDFMerge
{
    public class TreeMerger
    {
        public bool UseCSVInertial;
        public bool UseCSVVisualCollision;
        public bool UseCSVJointKinematics;
        public bool UseCSVJointOther;

        /// <summary>
        /// Helper class to Merge two URDFTreeViews
        /// </summary>
        /// <param name="useCSVInertial">Use loaded values for MoI and CoM properties of a link </param>
        /// <param name="useCSVVisualCollision">Use loaded values for meshes and material properties</param>
        /// <param name="useCSVJointKinematics">Use loaded values for joint coordinate system, joint
        /// axis and joint type</param>
        /// <param name="useCSVJointOther">Use loaded values for Joint Limits, Calibration, Dynamics,
        /// and Safety Controller</param>
        public TreeMerger(bool useCSVInertial, bool useCSVVisualCollision,
            bool useCSVJointKinematics, bool useCSVJointOther)
        {
            UseCSVInertial = useCSVInertial;
            UseCSVVisualCollision = useCSVVisualCollision;
            UseCSVJointKinematics = useCSVJointKinematics;
            UseCSVJointOther = useCSVJointOther;
        }

        public Link Merge(TreeView cadTree, URDFTreeCorrespondance correspondance)
        {
            if (cadTree == null || cadTree.Items.Count != 1)
            {
                return null;
            }

            Link mergedRoot = MergeItem(cadTree.Items[0] as TreeViewItem, correspondance);
            if (mergedRoot != null)
            {
                mergedRoot.Parent = null;
            }
            return mergedRoot;
        }

        private List<Link> MergeItems(ItemCollection cadCollection, URDFTreeCorrespondance correspondance)
        {
            List<Link> merged = new List<Link>();
            if (cadCollection == null)
            {
                return merged;
            }

            foreach (TreeViewItem item in cadCollection)
            {
                Link mergedItem = MergeItem(item, correspondance);
                if (mergedItem != null)
                {
                    merged.Add(mergedItem);
                }
            }

            return merged;
        }

        private Link MergeItem(TreeViewItem cadItem, URDFTreeCorrespondance correspondance)
        {
            if (!(cadItem?.Tag is Link cadLink))
            {
                return null;
            }
            Link csvLink = correspondance?.GetCorrespondingLink(cadItem);

            Link mergedLink = MergeLink(cadLink, csvLink);

            List<Link> children = MergeItems(cadItem.Items, correspondance);
            mergedLink.Children.Clear();
            foreach (Link child in children)
            {
                child.Parent = mergedLink;
                mergedLink.Children.Add(child);
            }
            return mergedLink;
        }

        private Link MergeLink(Link cadLink, Link csvLink)
        {
            if (csvLink == null)
            {
                return cadLink.Clone();
            }

            Link mergedLink = cadLink.Clone();
            // SolidWorks components won't be loaded from the file. Use the components in the model
            mergedLink.SWMainComponent = cadLink.SWMainComponent;
            mergedLink.SWComponents = cadLink.SWComponents != null
                ? new List<Component2>(cadLink.SWComponents)
                : new List<Component2>();

            if (UseCSVInertial && mergedLink.Inertial != null && csvLink.Inertial != null)
            {
                mergedLink.Inertial.SetElement(csvLink.Inertial);
            }

            if (UseCSVVisualCollision)
            {
                if (mergedLink.Visual != null && csvLink.Visual != null)
                {
                    mergedLink.Visual.SetElement(csvLink.Visual);
                }
                if (mergedLink.Collision != null && csvLink.Collision != null)
                {
                    mergedLink.Collision.SetElement(csvLink.Collision);
                }
            }

            if (UseCSVJointKinematics && mergedLink.Joint != null && csvLink.Joint != null)
            {
                if (mergedLink.Joint.Origin != null && csvLink.Joint.Origin != null)
                {
                    mergedLink.Joint.Origin.SetElement(csvLink.Joint.Origin);
                }
                mergedLink.Joint.CoordinateSystemName = csvLink.Joint.CoordinateSystemName;

                if (mergedLink.Joint.Axis != null && csvLink.Joint.Axis != null)
                {
                    mergedLink.Joint.Axis.SetElement(csvLink.Joint.Axis);
                }
                mergedLink.Joint.AxisName = csvLink.Joint.AxisName;

                mergedLink.Joint.Type = csvLink.Joint.Type;
            }

            if (UseCSVJointOther && mergedLink.Joint != null && csvLink.Joint != null)
            {
                if (mergedLink.Joint.Limit != null && csvLink.Joint.Limit != null)
                {
                    mergedLink.Joint.Limit.SetElement(csvLink.Joint.Limit);
                }
                if (mergedLink.Joint.Calibration != null && csvLink.Joint.Calibration != null)
                {
                    mergedLink.Joint.Calibration.SetElement(csvLink.Joint.Calibration);
                }
                if (mergedLink.Joint.Dynamics != null && csvLink.Joint.Dynamics != null)
                {
                    mergedLink.Joint.Dynamics.SetElement(csvLink.Joint.Dynamics);
                }
                if (mergedLink.Joint.Safety != null && csvLink.Joint.Safety != null)
                {
                    mergedLink.Joint.Safety.SetElement(csvLink.Joint.Safety);
                }
                if (mergedLink.Joint.Mimic != null && csvLink.Joint.Mimic != null)
                {
                    mergedLink.Joint.Mimic.SetElement(csvLink.Joint.Mimic);
                }
            }

            return mergedLink;
        }
    }
}