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

using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SolidWorks.Interop.swpublished;
using SW2URDF.URDF;
using SW2URDF.Utilities;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SW2URDF.URDFExport
{
    public partial class ExportPropertyManager : PropertyManagerPage2Handler9
    {
        public static readonly double ConfigurationVersion = 1.3;
        public static readonly double SoapMinVersion = 1.3;

        public void SaveConfigTree(ModelDoc2 model, LinkNode BaseNode, bool warnUser)
        {
            CommonSwOperations.RetrieveSWComponentPIDs(model, BaseNode);
            ConfigurationSerialization.SaveConfigTreeXML(swApp, model, BaseNode, warnUser);
        }

        //As nodes are created and destroyed, this menu gets called a lot. It basically just
        // adds the context menu (right-click menu) to the node
        public void AddDocMenu(LinkNode node)
        {
            if (node == null)
            {
                return;
            }
            node.ContextMenuStrip = docMenu;
            foreach (LinkNode child in node.Nodes)
            {
                AddDocMenu(child);
            }
        }

        // Populates the combo box with feature names
        private void FillComboBox(PropertyManagerPageCombobox box, List<string> featureNames)
        {
            if (box == null)
            {
                return;
            }
            box.Clear();
            box.AddItems("Automatically Generate");
            if (featureNames == null)
            {
                return;
            }
            foreach (string name in featureNames)
            {
                box.AddItems(name);
            }
        }

        // Finds the specified item in a combobox and sets the box to it. I'm not sure why I
        // couldn't do this with a foreach loop or even a for loop, but there is no way to get
        // the current number of items in the menu
        private void SelectComboBox(PropertyManagerPageCombobox box, string item)
        {
            if (box == null)
            {
                return;
            }
            if (string.IsNullOrEmpty(item))
            {
                box.CurrentSelection = -1;
                return;
            }

            box.CurrentSelection = 0;

            // Cycles through the menu items until it finds what its looking for, it finds
            // blank strings, or itemtext is null
            for (short i = 0; i < 10000; i++)
            {
                // Gets the item text at index in a pull-down menu. No way to know how many
                // items are in the combobox
                string itemtext = box.get_ItemText(i);
                if (string.IsNullOrEmpty(itemtext))
                {
                    break;
                }
                if (itemtext == item)
                {
                    box.CurrentSelection = i;
                    break;
                }
            }
        }

        // Adds an asterix to the node text if it is incomplete (not currently used)
        private void UpdateNodeNames(LinkNode node)
        {
            if (node.IsIncomplete)
            {
                node.Text = node.Link.Name + "*";
            }
            foreach (LinkNode child in node.Nodes)
            {
                UpdateNodeNames(child);
            }
        }

        private int PixelsToDialogUnits(int pixelHeight)
        {
            float dpiY = 96f;
            float fontLineHeight = 13f;
            if (Tree != null && !Tree.IsDisposed)
            {
                try
                {
                    using (Graphics g = Tree.CreateGraphics())
                    {
                        if (g.DpiY > 0)
                        {
                            dpiY = g.DpiY;
                        }
                        if (Tree.Font != null)
                        {
                            float measured = Tree.Font.GetHeight(g);
                            if (measured > 0)
                            {
                                fontLineHeight = measured;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    logger.Warn("Could not measure DPI for PropertyManager TreeView", ex);
                }
            }
            if (fontLineHeight <= 0)
            {
                fontLineHeight = 13f * (dpiY / 96f);
            }
            int dialogUnits = (int)Math.Ceiling(pixelHeight * 8.0 / fontLineHeight);
            return Math.Max(1, dialogUnits);
        }

        private void UpdateTreeHeight()
        {
            if (Tree == null || Tree.IsDisposed)
            {
                return;
            }
            int itemsCount = CommonSwOperations.GetCount(Tree.Nodes);
            int itemHeight = 1 + itemsCount * Tree.ItemHeight;
            int min = 163;
            int max = 600;

            int height = MathOps.Envelope(itemHeight, min, max);
            Tree.Height = height;
            if (PMTree != null)
            {
                PMTree.Height = PixelsToDialogUnits(height);
            }
        }

        // Determines how many nodes need to be built, and they are added to the current node
        private void CreateNewNodes(LinkNode CurrentlySelectedNode)
        {
            if (CurrentlySelectedNode == null || PMNumberBoxChildCount == null)
            {
                return;
            }
            int nodesToBuild = (int)PMNumberBoxChildCount.Value - CurrentlySelectedNode.Nodes.Count;
            CreateNewNodes(CurrentlySelectedNode, nodesToBuild);
        }

        // Adds the number of empty nodes to the currently active node
        private void CreateNewNodes(LinkNode currentNode, int number)
        {
            if (currentNode == null || Tree == null)
            {
                return;
            }
            for (int i = 0; i < number; i++)
            {
                LinkNode node = CreateEmptyNode(currentNode);
                currentNode.Nodes.Add(node);
            }
            for (int i = 0; i < -number && currentNode.Nodes.Count > 0; i++)
            {
                LinkNode removed = (LinkNode)currentNode.Nodes[currentNode.Nodes.Count - 1];
                if (previouslySelectedNode == removed || IsAncestor(removed, previouslySelectedNode))
                {
                    previouslySelectedNode = null;
                }
                currentNode.Nodes.RemoveAt(currentNode.Nodes.Count - 1);
            }
            UpdateTreeHeight();
            currentNode.ExpandAll();
        }

        // When a new node is selected or another node is found that needs to be visited, this
        // method saves the previously active node and fills in the property mananger with the new one
        public void SwitchActiveNodes(LinkNode node)
        {
            if (node == null || Tree == null)
            {
                return;
            }
            SaveActiveNode();

            if (fontRegular == null)
            {
                fontRegular = new Font(Tree.Font, FontStyle.Regular);
            }
            if (fontBold == null)
            {
                fontBold = new Font(Tree.Font, FontStyle.Bold);
            }
            if (previouslySelectedNode != null)
            {
                previouslySelectedNode.NodeFont = fontRegular;
            }
            FillPropertyManager(node);

            //If this flag is set to true, it prevents this method from getting called again when
            // changing the selected node
            automaticallySwitched = true;

            //Change the selected node to the argument node. This highlights the newly activated node
            Tree.SelectedNode = node;

            node.NodeFont = fontBold;
            node.Text = node.Text;
            previouslySelectedNode = node;
            CheckNodeComplete(node);
        }

        // This method runs through first the child nodes of the selected node to see if there are
        // more to visit then it runs through the nodes top to bottom to find the next to visit.
        // Returns the node if one is found otherwise it returns null.
        public LinkNode FindNextLinkToVisit(TreeView tree)
        {
            if (tree == null || tree.Nodes.Count == 0)
            {
                return null;
            }

            // First check if SelectedNode has any nodes to visit
            if (tree.SelectedNode != null)
            {
                LinkNode nodeToReturn = FindNextLinkToVisit((LinkNode)tree.SelectedNode);
                if (nodeToReturn != null)
                {
                    return nodeToReturn;
                }
            }

            // Now run through tree to see if any other nodes need to be visited
            return FindNextLinkToVisit((LinkNode)tree.Nodes[0]);
        }

        // Finds the next incomplete node and returns that
        public LinkNode FindNextLinkToVisit(LinkNode nodeToCheck)
        {
            if (nodeToCheck == null)
            {
                return null;
            }
            if (nodeToCheck.Link != null && nodeToCheck.Link.isIncomplete)
            {
                return nodeToCheck;
            }
            foreach (LinkNode node in nodeToCheck.Nodes)
            {
                LinkNode found = FindNextLinkToVisit(node);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private void CheckNodeComponentsComplete(LinkNode node)
        {
            if (node.Nodes.Count > 0 && node.Link.SWComponents.Count == 0)
            {
                node.IsIncomplete = true;
                node.WhyIncomplete +=
                    "        Links with children cannot be empty. Select its associated components\r\n";
            }
        }

        private void CheckNodeJointComplete(LinkNode node)
        {
            if (node == null || node.IsBaseNode)
            {
                return;
            }
            if (node.Link.SWComponents.Count == 0 && node.Link.Joint.CoordinateSystemName == "Automatically Generate")
            {
                node.IsIncomplete = true;
                node.WhyIncomplete +=
                    "        The origin reference coordinate system cannot be automatically generated\r\n" +
                    "        without components. Either select an origin or at least one component.\r\n";
            }

            if (node.Link.SWComponents.Count == 0 && node.Link.Joint.AxisName == "Automatically Generate")
            {
                node.IsIncomplete = true;
                node.WhyIncomplete +=
                    "        The reference axis cannot be automatically generated\r\n" +
                    "        without components. Either select an axis or at least one component.";
            }

            if (node.Link.SWComponents.Count == 0 && node.Link.Joint.Type == "Automatically Detect")
            {
                node.IsIncomplete = true;
                node.WhyIncomplete +=
                    "        The joint type cannot be automatically detected\r\n" +
                    "        without components. Either select an joint type or at least one component.";
            }
        }

        //Sets the node's isIncomplete flag if the node has key items that need to be completed
        public void CheckNodeComplete(LinkNode node)
        {
            if (node == null || node.Link == null)
            {
                return;
            }
            node.WhyIncomplete = "";
            node.IsIncomplete = false;
            if (String.IsNullOrWhiteSpace(node.Link.Name))
            {
                node.IsIncomplete = true;
                node.WhyIncomplete += "        Link name is empty. Fill in a unique link name\r\n";
            }
            if (String.IsNullOrWhiteSpace(node.Link.Joint.Name) && !node.IsBaseNode)
            {
                node.IsIncomplete = true;
                node.WhyIncomplete += "        Joint name is empty. Fill in a unique joint name\r\n";
            }

            CheckNodeComponentsComplete(node);
            CheckNodeJointComplete(node);
        }

        private void CheckModelDocsExist(LinkNode node, List<string> problemComponents)
        {
            if (node == null || node.Link == null || problemComponents == null)
            {
                return;
            }
            if (node.Link.SWComponents != null)
            {
                foreach (Component2 component in node.Link.SWComponents)
                {
                    if (component == null)
                    {
                        continue;
                    }
                    ModelDoc2 doc = component.GetModelDoc2();
                    if (doc == null)
                    {
                        problemComponents.Add(component.Name2);
                    }
                }
            }
            if (!node.Link.UseSelectionForCollision && node.Link.SWComponentsCollision != null)
            {
                foreach (Component2 component in node.Link.SWComponentsCollision)
                {
                    if (component == null)
                    {
                        continue;
                    }
                    ModelDoc2 doc = component.GetModelDoc2();
                    if (doc == null)
                    {
                        problemComponents.Add(component.Name2);
                    }
                }
            }

            foreach (LinkNode child in node.Nodes)
            {
                CheckModelDocsExist(child, problemComponents);
            }
        }

        //Recursive function to iterate though nodes and build a message containing those that are incomplete
        public string CheckNodesComplete(LinkNode node, string incompleteNodes)
        {
            if (node == null)
            {
                return incompleteNodes;
            }
            // Determine if the node is incomplete
            CheckNodeComplete(node);
            if (node.IsIncomplete)
            {
                //Building the message
                incompleteNodes += "    '" + node.Text + "':\r\n" + node.WhyIncomplete + "\r\n\r\n";
            }
            // Cycle through the rest of the nodes
            foreach (LinkNode child in node.Nodes)
            {
                incompleteNodes = CheckNodesComplete(child, incompleteNodes);
            }
            return incompleteNodes;
        }

        //Finds all the nodes in a TreeView that need to be completed before exporting
        public bool CheckNodesComplete(TreeView tree)
        {
            if (tree == null || tree.Nodes.Count == 0)
            {
                return false;
            }
            //Calls the recursive function starting with the base_link node and retrieves a string
            // identifying the incomplete nodes
            string incompleteNodes = CheckNodesComplete((LinkNode)tree.Nodes[0], "");
            if (!String.IsNullOrWhiteSpace(incompleteNodes))
            {
                MessageBox.Show(
                    "The following nodes are incomplete. You need to fix them before continuing.\r\n\r\n" + incompleteNodes);
                return false;
            }
            return true;
        }

        // When the selected node is changed, the previously active node needs to be saved
        public void SaveActiveNode(bool includeSelections = true)
        {
            if (previouslySelectedNode != null)
            {
                previouslySelectedNode.Link.Name = PMTextBoxLinkName.Text;
                if (!previouslySelectedNode.IsBaseNode)
                {
                    previouslySelectedNode.Link.Joint.Name = PMTextBoxJointName.Text;
                    previouslySelectedNode.Link.Joint.AxisName = PMComboBoxAxes.get_ItemText(-1);
                    previouslySelectedNode.Link.Joint.CoordinateSystemName = PMComboBoxCoordSys.get_ItemText(-1);
                    previouslySelectedNode.Link.Joint.Type = PMComboBoxJointType.get_ItemText(-1);
                }
                else
                {
                    previouslySelectedNode.Link.Joint.CoordinateSystemName =
                        PMComboBoxGlobalCoordsys.get_ItemText(-1);
                }
                if (PMUseSelectionForCollision != null)
                {
                    previouslySelectedNode.Link.UseSelectionForCollision = PMUseSelectionForCollision.Checked;
                }
                if (includeSelections)
                {
                    CommonSwOperations.GetSelectedComponents(
                        ActiveSWModel, previouslySelectedNode.Link.SWComponents, PMSelection.Mark);
                    if (previouslySelectedNode.Link.SWComponentsCollision == null)
                    {
                        previouslySelectedNode.Link.SWComponentsCollision = new List<Component2>();
                    }
                    if (PMSelectionCollision != null && !previouslySelectedNode.Link.UseSelectionForCollision)
                    {
                        CommonSwOperations.GetSelectedComponents(
                            ActiveSWModel, previouslySelectedNode.Link.SWComponentsCollision, PMSelectionCollision.Mark);
                    }
                }
            }
        }

        //Creates an Empty node when children are added to a link
        public LinkNode CreateEmptyNode(LinkNode Parent)
        {
            LinkNode node = new LinkNode();

            if (Parent == null)             //For the base_link node
            {
                node.Link.Name = "base_link";
                node.Link.Joint.AxisName = "";
                node.Link.Joint.CoordinateSystemName = "Automatically Generate";
                node.Link.SWComponents = new List<Component2>();
                node.Link.SWComponentsCollision = new List<Component2>();
                node.IsBaseNode = true;
                node.IsIncomplete = true;
            }
            else
            {
                node.IsBaseNode = false;
                node.Link.Name = "Empty_Link";
                node.Link.Joint.AxisName = "Automatically Generate";
                node.Link.Joint.CoordinateSystemName = "Automatically Generate";
                node.Link.Joint.Type = "Automatically Detect";
                node.Link.SWComponents = new List<Component2>();
                node.Link.SWComponentsCollision = new List<Component2>();
                node.IsBaseNode = false;
                node.IsIncomplete = true;
            }
            node.Name = node.Link.Name;
            node.Text = node.Link.Name;
            node.ContextMenuStrip = docMenu;
            return node;
        }

        //Sets all the controls in the Property Manager from the Selected Node
        public void FillPropertyManager(LinkNode node)
        {
            PMTextBoxLinkName.Text = node.Link.Name;
            updatingChildCountBox = true;
            try
            {
                PMNumberBoxChildCount.Value = node.Nodes.Count;
            }
            finally
            {
                updatingChildCountBox = false;
            }

            bool useSelectionForCollision = node.Link.UseSelectionForCollision;
            if (PMUseSelectionForCollision != null)
            {
                PMUseSelectionForCollision.Checked = useSelectionForCollision;
            }
            UpdateCollisionSelectionVisibility(useSelectionForCollision);

            // Selecting the associated link and optional collision components programmatically;
            // guard OnSelectionboxListChanged so SW's synchronous selection events do not overwrite
            // the previous node's component list.
            isPopulatingSelections = true;
            try
            {
                CommonSwOperations.SelectComponents(ActiveSWModel, node.Link.SWComponents, true, PMSelection.Mark);
                if (!useSelectionForCollision && PMSelectionCollision != null &&
                    node.Link.SWComponentsCollision != null && node.Link.SWComponentsCollision.Count > 0)
                {
                    CommonSwOperations.SelectComponents(
                        ActiveSWModel, node.Link.SWComponentsCollision, false, PMSelectionCollision.Mark);
                }
            }
            finally
            {
                isPopulatingSelections = false;
            }

            //Setting joint properties
            bool isChildLink = !node.IsBaseNode && node.Parent != null;
            if (isChildLink)
            {
                //Combobox needs to be blanked before de-activating
                SelectComboBox(PMComboBoxGlobalCoordsys, "");

                //Labels need to be activated before changing them
                EnableControls(isChildLink);
                PMTextBoxJointName.Text = node.Link.Joint.Name;
                PMLabelParentLink.Caption = node.Parent.Name;

                FillComboBox(PMComboBoxCoordSys, Exporter.GetRefCoordinateSystems());
                FillComboBox(PMComboBoxAxes, Exporter.GetRefAxes());

                PMComboBoxAxes.AddItems("None");
                SelectComboBox(PMComboBoxCoordSys, node.Link.Joint.CoordinateSystemName);
                SelectComboBox(PMComboBoxAxes, node.Link.Joint.AxisName);
                SelectComboBox(PMComboBoxJointType, node.Link.Joint.Type);
            }
            else
            {
                //Labels and text box have be blanked before de-activating them
                PMLabelParentLink.Caption = " ";
                SelectComboBox(PMComboBoxCoordSys, "");
                SelectComboBox(PMComboBoxAxes, "");
                SelectComboBox(PMComboBoxJointType, "");

                //Activate controls before changing them
                EnableControls(isChildLink);
                FillComboBox(PMComboBoxGlobalCoordsys, Exporter.GetRefCoordinateSystems());
                SelectComboBox(PMComboBoxGlobalCoordsys, node.Link.Joint.CoordinateSystemName);
            }
        }

        private static void ClearNodeUiReferences(LinkNode node)
        {
            if (node == null)
            {
                return;
            }
            node.NodeFont = null;
            node.ContextMenuStrip = null;
            foreach (LinkNode child in node.Nodes)
            {
                ClearNodeUiReferences(child);
            }
        }

        private void UpdateCollisionSelectionVisibility(bool useSelectionForCollision)
        {
            bool showColliderSelector = !useSelectionForCollision;
            if (PMLabelCollisionSelection != null)
            {
                IPropertyManagerPageControl labelControl = (IPropertyManagerPageControl)PMLabelCollisionSelection;
                labelControl.Visible = showColliderSelector;
                labelControl.Enabled = showColliderSelector;
            }
            if (PMSelectionCollision != null)
            {
                IPropertyManagerPageControl selectionControl = (IPropertyManagerPageControl)PMSelectionCollision;
                selectionControl.Visible = showColliderSelector;
                selectionControl.Enabled = showColliderSelector;
            }
        }

        private void HandleUseSelectionForCollisionChanged(bool useSelectionForCollision)
        {
            LinkNode activeNode = (Tree?.SelectedNode as LinkNode) ?? previouslySelectedNode;
            if (activeNode != null && activeNode.Link != null)
            {
                if (ActiveSWModel != null)
                {
                    if (PMSelection != null)
                    {
                        CommonSwOperations.GetSelectedComponents(
                            ActiveSWModel, activeNode.Link.SWComponents, PMSelection.Mark);
                    }
                    if (useSelectionForCollision && PMSelectionCollision != null)
                    {
                        if (activeNode.Link.SWComponentsCollision == null)
                        {
                            activeNode.Link.SWComponentsCollision = new List<Component2>();
                        }
                        CommonSwOperations.GetSelectedComponents(
                            ActiveSWModel, activeNode.Link.SWComponentsCollision, PMSelectionCollision.Mark);
                    }
                }

                activeNode.Link.UseSelectionForCollision = useSelectionForCollision;
            }

            UpdateCollisionSelectionVisibility(useSelectionForCollision);

            if (ActiveSWModel != null && activeNode != null && activeNode.Link != null)
            {
                isPopulatingSelections = true;
                try
                {
                    if (useSelectionForCollision)
                    {
                        CommonSwOperations.SelectComponents(
                            ActiveSWModel, activeNode.Link.SWComponents, true, PMSelection.Mark);
                        PMSelection?.SetSelectionFocus();
                    }
                    else
                    {
                        if (PMSelectionCollision != null &&
                            activeNode.Link.SWComponentsCollision != null &&
                            activeNode.Link.SWComponentsCollision.Count > 0)
                        {
                            CommonSwOperations.SelectComponents(
                                ActiveSWModel, activeNode.Link.SWComponentsCollision, false, PMSelectionCollision.Mark);
                        }
                        PMSelectionCollision?.SetSelectionFocus();
                    }
                }
                finally
                {
                    isPopulatingSelections = false;
                }
            }
        }

        //Takes care of activating/deactivating the drop down menus, lables and text box for
        // joint configuration. Generally these are deactivated for the base node
        private void EnableControls(bool enableJoints)
        {
            PropertyManagerPageControl[] pmJointControls =
                new PropertyManagerPageControl[] { (PropertyManagerPageControl)PMTextBoxJointName,
                                                    (PropertyManagerPageControl)PMLabelJointName,
                                                    (PropertyManagerPageControl)PMComboBoxCoordSys,
                                                    (PropertyManagerPageControl)PMLabelCoordSys,
                                                    (PropertyManagerPageControl)PMComboBoxAxes,
                                                    (PropertyManagerPageControl)PMLabelAxes,
                                                    (PropertyManagerPageControl)PMComboBoxJointType,
                                                    (PropertyManagerPageControl)PMLabelJointType };

            PropertyManagerPageControl[] pmGlobalOriginControls = new PropertyManagerPageControl[] {
                (PropertyManagerPageControl)PMComboBoxGlobalCoordsys,
                (PropertyManagerPageControl)PMLabelGlobalCoordsys};

            PropertyManagerPageControl[] pmJointOriginControls = new PropertyManagerPageControl[] {
                (PropertyManagerPageControl)PMComboBoxCoordSys,
                (PropertyManagerPageControl)PMLabelCoordSys};

            foreach (PropertyManagerPageControl control in pmGlobalOriginControls)
            {
                // Make the global origin controls visible when no joint controls are needed
                control.Visible = !enableJoints;
                control.Enabled = !enableJoints;
            }
            foreach (PropertyManagerPageControl control in pmJointOriginControls)
            {
                control.Visible = enableJoints;
                control.Enabled = enableJoints;
            }
            foreach (PropertyManagerPageControl control in pmJointControls)
            {
                control.Enabled = enableJoints;
                control.Visible = enableJoints;
            }
        }

        //Populates the TreeView with the organized links from the robot
        public void FillTreeViewFromRobot(Robot robot)
        {
            if (Tree == null || robot?.BaseLink == null)
            {
                return;
            }
            Tree.Nodes.Clear();
            LinkNode baseNode = new LinkNode();
            Link baseLink = robot.BaseLink;
            baseNode.IsBaseNode = true;
            baseNode.Name = baseLink.Name;
            baseNode.Text = baseLink.Name;
            baseNode.Link = baseLink;
            baseNode.ContextMenuStrip = docMenu;

            foreach (Link child in baseLink.Children)
            {
                baseNode.Nodes.Add(CreateLinkNodeFromLink(child));
            }
            baseNode.Link.Children.Clear();
            Tree.Nodes.Add(baseNode);
            Tree.ExpandAll();
        }

        // Similar to the AssemblyExportForm method. It creates a LinkNode from a Link object
        public LinkNode CreateLinkNodeFromLink(Link Link)
        {
            LinkNode node = new LinkNode();
            node.Name = Link.Name;
            node.Text = Link.Name;
            node.Link = Link;
            node.ContextMenuStrip = docMenu;

            foreach (Link child in Link.Children)
            {
                node.Nodes.Add(CreateLinkNodeFromLink(child));
            }

            // Need to erase the children from the embedded link because they may be rearranged later.
            node.Link.Children.Clear();
            return node;
        }

        /// <summary>
        /// Loads configuration tree into PM Page. If an error occurs, this will do nothing
        /// </summary>
        /// <returns>bool representing success of load. If false, PMPage should not open</returns>
        public bool LoadConfigTree()
        {
            if (!IsInitialized || ActiveSWModel == null || Tree == null)
            {
                return false;
            }
            LinkNode baseNode = ConfigurationSerialization.LoadBaseNodeFromModel(ActiveSWModel, out bool abortProcess);

            if (abortProcess)
            {
                MessageBox.Show("An error occured loading an existing configuration. Either resolve the issue" +
                    " or delete the configuration from the feature manager");
                return false;
            }

            SetConfigTree(baseNode);

            IPropertyManagerPageControl loadConfigurationControl = (IPropertyManagerPageControl)PMButtonLoad;

            if (baseNode == null || !baseNode.RebuildLink().AreRequiredFieldsSatisfied())
            {
                loadConfigurationControl.Tip = 
                    "Your configuration has not been fully exported. This feature may not work correctly";
            }

            return true;
        }

        private void SetConfigTree(LinkNode baseNode)
        {
            if (baseNode == null)
            {
                logger.Info("Starting new configuration");
                baseNode = CreateEmptyNode(null);
            }
            else
            {
                List<string> problemLinks = new List<string>();
                CommonSwOperations.LoadSWComponents(ActiveSWModel, baseNode, problemLinks);

                if (problemLinks.Count > 0)
                {
                    string msg = "The following links had issues loading their associated SolidWorks components. " +
                        "Please inspect before exporting\r\n\r\n" +
                        string.Join(", ", problemLinks);
                    MessageBox.Show(msg);
                }
            }

            AddDocMenu(baseNode);

            Tree.Nodes.Clear();
            Tree.Nodes.Add(baseNode);
            Tree.ExpandAll();
            Tree.SelectedNode = Tree.Nodes[0];
        }

        public void MoveComponentsToFolder(LinkNode node)
        {
            if (ActiveSWModel == null || node == null)
            {
                return;
            }
            bool needToCreateFolder = true;
            Object[] objects = ActiveSWModel.FeatureManager.GetFeatures(true);
            if (objects != null)
            {
                foreach (Object obj in objects)
                {
                    if (obj is Feature feat && feat.Name == "URDF Export Items")
                    {
                        needToCreateFolder = false;
                        break;
                    }
                }
            }
            ActiveSWModel.ClearSelection2(true);
            ActiveSWModel.Extension.SelectByID2(
                "Origin_global", "COORDSYS", 0, 0, 0, true, 0, null, 0);
            if (needToCreateFolder)
            {
                Feature folderFeature =
                    ActiveSWModel.FeatureManager.InsertFeatureTreeFolder2(
                        (int)swFeatureTreeFolderType_e.swFeatureTreeFolder_Containing);
                if (folderFeature != null)
                {
                    folderFeature.Name = "URDF Export Items";
                }
            }
            ActiveSWModel.Extension.SelectByID2
                ("URDF Reference", "SKETCH", 0, 0, 0, true, 0, null, 0);
            ActiveSWModel.FeatureManager.MoveToFolder("URDF Export Items", "", false);
            ActiveSWModel.Extension.SelectByID2
                (ConfigurationSerialization.UrdfConfigurationSwAttributeName, "ATTRIBUTE", 0, 0, 0, true, 0, null, 0);
            ActiveSWModel.FeatureManager.MoveToFolder("URDF Export Items", "", false);
            SelectFeatures(node);
            ActiveSWModel.FeatureManager.MoveToFolder("URDF Export Items", "", false);
        }

        public void SelectFeatures(LinkNode node)
        {
            if (ActiveSWModel == null || node == null || node.Link == null || node.Link.Joint == null)
            {
                return;
            }
            if (!string.IsNullOrWhiteSpace(node.Link.Joint.CoordinateSystemName))
            {
                ActiveSWModel.Extension.SelectByID2(
                    node.Link.Joint.CoordinateSystemName, "COORDSYS", 0, 0, 0, true, -1, null, 0);
            }
            if (!string.IsNullOrWhiteSpace(node.Link.Joint.AxisName) && node.Link.Joint.AxisName != "None")
            {
                ActiveSWModel.Extension.SelectByID2(
                    node.Link.Joint.AxisName, "AXIS", 0, 0, 0, true, -1, null, 0);
            }
            foreach (LinkNode child in node.Nodes)
            {
                SelectFeatures(child);
            }
        }

        public void CheckIfLinkNamesAreUnique(LinkNode node, string linkName, List<string> conflict)
        {
            if (node == null || node.Link == null || conflict == null)
            {
                return;
            }
            if (node.Link.Name == linkName)
            {
                conflict.Add(node.Link.Name);
            }

            foreach (LinkNode child in node.Nodes)
            {
                CheckIfLinkNamesAreUnique(child, linkName, conflict);
            }
        }

        public void CheckIfJointNamesAreUnique(LinkNode node, string jointName, List<string> conflict)
        {
            if (node == null || node.Link == null || node.Link.Joint == null || conflict == null)
            {
                return;
            }
            if (!node.IsBaseNode && node.Link.Joint.Name == jointName)
            {
                conflict.Add(node.Link.Joint.Name);
            }
            foreach (LinkNode child in node.Nodes)
            {
                CheckIfJointNamesAreUnique(child, jointName, conflict);
            }
        }

        public bool CheckIfNamesAreUnique(LinkNode node)
        {
            List<List<string>> linkConflicts = new List<List<string>>();
            List<List<string>> jointConflicts = new List<List<string>>();
            CheckIfLinkNamesAreUnique(node, node, linkConflicts);
            CheckIfJointNamesAreUnique(node, node, jointConflicts);

            string message = "\r\nPlease fix these errors before proceeding.";
            string specificErrors = "";
            bool displayInitialMessage = true;
            bool linkNamesInConflict = false;
            foreach (List<string> conflict in linkConflicts)
            {
                if (conflict.Count > 1)
                {
                    linkNamesInConflict = true;
                    if (displayInitialMessage)
                    {
                        specificErrors +=
                            "The following links have LINK names that conflict:\r\n\r\n";
                        displayInitialMessage = false;
                    }
                    bool isFirst = true;
                    foreach (string linkName in conflict)
                    {
                        specificErrors += (isFirst) ? "     " + linkName : ", " + linkName;
                        isFirst = false;
                    }
                    specificErrors += "\r\n";
                }
            }
            displayInitialMessage = true;
            foreach (List<string> conflict in jointConflicts)
            {
                if (conflict.Count > 1)
                {
                    linkNamesInConflict = true;
                    if (displayInitialMessage)
                    {
                        specificErrors +=
                            "The following links have JOINT names that conflict:\r\n\r\n";
                        displayInitialMessage = false;
                    }
                    bool isFirst = true;
                    foreach (string linkName in conflict)
                    {
                        specificErrors += (isFirst) ? "     " + linkName : ", " + linkName;
                        isFirst = false;
                    }
                    specificErrors += "\r\n";
                }
            }
            if (linkNamesInConflict)
            {
                MessageBox.Show(specificErrors + message);
                return false;
            }
            return true;
        }

        public void CheckIfLinkNamesAreUnique(
            LinkNode basenode, LinkNode currentNode, List<List<string>> conflicts)
        {
            if (basenode == null || currentNode == null || currentNode.Link == null || conflicts == null)
            {
                return;
            }
            List<string> conflict = new List<string>();

            //Finds the conflicts of the currentNode with all the other nodes
            CheckIfLinkNamesAreUnique(basenode, currentNode.Link.Name, conflict);
            bool alreadyExists = false;
            if (conflict.Count > 0)
            {
                foreach (List<string> existingConflict in conflicts)
                {
                    if (existingConflict.Contains(conflict[0]))
                    {
                        alreadyExists = true;
                        break;
                    }
                }
                if (!alreadyExists)
                {
                    conflicts.Add(conflict);
                }
            }
            foreach (LinkNode child in currentNode.Nodes)
            {
                //Proceeds recursively through the children nodes and adds to the conflicts
                // list of lists.
                CheckIfLinkNamesAreUnique(basenode, child, conflicts);
            }
        }

        public void CheckIfJointNamesAreUnique(
            LinkNode basenode, LinkNode currentNode, List<List<string>> conflicts)
        {
            if (basenode == null || currentNode == null || currentNode.Link == null || conflicts == null)
            {
                return;
            }
            if (!currentNode.IsBaseNode && currentNode.Link.Joint != null)
            {
                List<string> conflict = new List<string>();

                //Finds the conflicts of the currentNode with all the other nodes
                CheckIfJointNamesAreUnique(basenode, currentNode.Link.Joint.Name, conflict);
                bool alreadyExists = false;
                if (conflict.Count > 0)
                {
                    foreach (List<string> existingConflict in conflicts)
                    {
                        if (existingConflict.Contains(conflict[0]))
                        {
                            alreadyExists = true;
                            break;
                        }
                    }

                    if (!alreadyExists)
                    {
                        conflicts.Add(conflict);
                    }
                }
            }
            foreach (LinkNode child in currentNode.Nodes)
            {
                //Proceeds recursively through the children nodes and adds to the conflicts
                // list of lists.
                CheckIfJointNamesAreUnique(basenode, child, conflicts);
            }
        }
    }
}