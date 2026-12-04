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
using SW2URDF.URDF;
using SW2URDF.URDFExport;
using SW2URDF.Utilities;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SW2URDF.UI
{
    public partial class AssemblyExportForm : Form
    {
        private static readonly log4net.ILog logger = Logger.GetLogger();

        public ExportHelper Exporter;
        public bool AutoUpdatingForm;

        private readonly SldWorks swApp;
        private readonly ModelDoc2 ActiveSWModel;
        private LinkNode previouslySelectedNode;
        private readonly Control[] jointBoxes;
        private readonly Control[] linkBoxes;
        private readonly LinkNode BaseNode;
        private Font fontRegular;
        private Font fontBold;
        private bool isSwitchingPages;

        private Panel panelExportSettings;
        private TextBox textBoxUrdfName;
        private CheckBox checkBoxUseRelativePaths;
        private Label labelPathPreview;

        public AssemblyExportForm(SldWorks SwApp, LinkNode node, ExportHelper exporter)
        {
            Application.ThreadException += ExceptionHandler;
            AppDomain.CurrentDomain.UnhandledException += UnhandledException;
            InitializeComponent();
            swApp = SwApp;
            BaseNode = node;
            ActiveSWModel = swApp?.ActiveDoc;
            Exporter = exporter;
            AutoUpdatingForm = false;
            InitializeExportSettingsPanel();
            fontRegular = new Font(treeViewJointTree.Font, FontStyle.Regular);
            fontBold = new Font(treeViewJointTree.Font, FontStyle.Bold);
            if (BaseNode != null)
            {
                ChangeAllNodeFont(BaseNode, fontRegular);
            }
            comboBoxJointType.SelectedIndexChanged += ComboBoxJointTypeSelectedIndexChanged;

            jointBoxes = new Control[] {
                textBoxJointName, comboBoxAxis, comboBoxJointType,
                textBoxAxisX, textBoxAxisY, textBoxAxisZ,
                textBoxJointX, textBoxJointY, textBoxJointZ,
                textBoxJointPitch, textBoxJointRoll, textBoxJointYaw,
                textBoxLimitLower, textBoxLimitUpper, textBoxLimitEffort, textBoxLimitVelocity,
                textBoxDamping, textBoxFriction,
                textBoxCalibrationFalling, textBoxCalibrationRising,
                textBoxSoftLower, textBoxSoftUpper, textBoxKPosition, textBoxKVelocity
            };
            linkBoxes = new Control[] {
                textBoxInertialOriginX, textBoxInertialOriginY, textBoxInertialOriginZ,
                textBoxInertialOriginRoll, textBoxInertialOriginPitch, textBoxInertialOriginYaw,
                textBoxVisualOriginX, textBoxVisualOriginY, textBoxVisualOriginZ,
                textBoxVisualOriginRoll, textBoxVisualOriginPitch, textBoxVisualOriginYaw,
                textBoxIxx, textBoxIxy, textBoxIxz, textBoxIyy, textBoxIyz, textBoxIzz,
                textBoxMass,
                domainUpDownRed, domainUpDownGreen, domainUpDownBlue, domainUpDownAlpha,
                comboBoxMaterials,
                textBoxTexture
            };

            List<TextBox> numericTextBoxes = new List<TextBox>() {
                textBoxAxisX, textBoxAxisY, textBoxAxisZ,
                textBoxJointX, textBoxJointY, textBoxJointZ,
                textBoxJointPitch, textBoxJointRoll, textBoxJointYaw,
                textBoxLimitLower, textBoxLimitUpper, textBoxLimitEffort, textBoxLimitVelocity,
                textBoxDamping, textBoxFriction,
                textBoxCalibrationFalling, textBoxCalibrationRising,
                textBoxSoftLower, textBoxSoftUpper, textBoxKPosition, textBoxKVelocity,
                textBoxInertialOriginX, textBoxInertialOriginY, textBoxInertialOriginZ,
                textBoxInertialOriginRoll, textBoxInertialOriginPitch, textBoxInertialOriginYaw,
                textBoxVisualOriginX, textBoxVisualOriginY, textBoxVisualOriginZ,
                textBoxVisualOriginRoll, textBoxVisualOriginPitch, textBoxVisualOriginYaw,
                textBoxIxx, textBoxIxy, textBoxIxz, textBoxIyy, textBoxIyz, textBoxIzz,
                textBoxMass,
                textBoxMimicMultiplier, textBoxMimicOffset,
            };

            foreach (TextBox textBox in numericTextBoxes)
            {
                textBox.KeyPress += NumericalTextBoxKeyPress;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Application.ThreadException -= ExceptionHandler;
            AppDomain.CurrentDomain.UnhandledException -= UnhandledException;
            comboBoxJointType.SelectedIndexChanged -= ComboBoxJointTypeSelectedIndexChanged;
            if (treeViewJointTree != null && treeViewJointTree.Nodes.Count > 0 && BaseNode != null)
            {
                isSwitchingPages = true;
                try
                {
                    while (treeViewJointTree.Nodes.Count > 0)
                    {
                        LinkNode node = (LinkNode)treeViewJointTree.Nodes[0];
                        treeViewJointTree.Nodes.Remove(node);
                        BaseNode.Nodes.Add(node);
                    }
                }
                finally
                {
                    isSwitchingPages = false;
                }
            }
            if (BaseNode != null)
            {
                ChangeAllNodeFont(BaseNode, null);
            }
            fontRegular?.Dispose();
            fontRegular = null;
            fontBold?.Dispose();
            fontBold = null;
            base.OnFormClosed(e);
        }

        private void ExceptionHandler(object sender, ThreadExceptionEventArgs e)
        {
            logger.Error("Exception encountered in Assembly export form", e.Exception);
            MessageBox.Show("There was a problem with the export form: \n\"" +
                e.Exception?.Message + "\"\nEmail your maintainer with the log file found at " +
                Logger.GetFileName());
        }

        private void UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            logger.Error("Unhandled exception in Assembly Export form", ex);
            MessageBox.Show("There was a problem with the export form: \n\"" +
                (ex?.Message ?? e.ExceptionObject?.ToString()) +
                "\"\nEmail your maintainer with the log file found at " +
                Logger.GetFileName());
        }

        //Joint form configuration controls
        private void AssemblyExportFormLoad(object sender, EventArgs e)
        {
            Exporter.UpdateReferenceGeometries();
            FillJointTree();
        }

        private void ButtonJointNextClick(object sender, EventArgs e)
        {
            if (previouslySelectedNode != null && previouslySelectedNode.Link?.Joint != null)
            {
                SaveJointDataFromPropertyBoxes(previouslySelectedNode.Link.Joint);
            }

            string errors = CheckJointsForErrors();
            if (!string.IsNullOrWhiteSpace(errors))
            {
                string message = "The following joints are missing required fields, please " +
                    "address them before continuing\r\n\r\n" + errors;
                MessageBox.Show(message, "URDF Joint Errors");
                return;
            }

            isSwitchingPages = true;
            try
            {
                previouslySelectedNode = null; // Need to clear this for the link properties page

                while (treeViewJointTree.Nodes.Count > 0)
                {
                    LinkNode node = (LinkNode)treeViewJointTree.Nodes[0];
                    treeViewJointTree.Nodes.Remove(node);
                    BaseNode.Nodes.Add(node);
                }
                ChangeAllNodeFont(BaseNode, fontRegular);

                FillLinkTree();
                panelLinkProperties.Visible = true;
                previouslySelectedNode = null;
            }
            finally
            {
                isSwitchingPages = false;
            }

            if (treeViewLinkProperties.Nodes.Count > 0)
            {
                LinkNode initialNode = treeViewLinkProperties.Nodes[0] as LinkNode;
                treeViewLinkProperties.SelectedNode = initialNode;
                if (initialNode != null && previouslySelectedNode != initialNode)
                {
                    initialNode.NodeFont = fontBold;
                    FillLinkPropertyBoxes(initialNode.Link);
                    previouslySelectedNode = initialNode;
                }
            }
            Focus();
        }

        private string CheckJointsForErrors()
        {
            StringBuilder builder = new StringBuilder();
            foreach (LinkNode child in treeViewJointTree.Nodes)
            {
                CheckJointsForErrors(child, builder);
            }
            return builder.ToString();
        }

        private StringBuilder CheckJointsForErrors(LinkNode node, StringBuilder builder)
        {
            if (node?.Link?.Joint != null && !node.Link.Joint.AreRequiredFieldsSatisfied())
            {
                builder.Append(node.Link.Joint.Name).Append("\r\n");
            }

            if (node != null)
            {
                foreach (LinkNode child in node.Nodes)
                {
                    CheckJointsForErrors(child, builder);
                }
            }
            return builder;
        }

        private void Button_Joint_Cancel_Click(object sender, EventArgs e)
        {
            if (previouslySelectedNode?.Link?.Joint != null)
            {
                SaveJointDataFromPropertyBoxes(previouslySelectedNode.Link.Joint);
            }
            isSwitchingPages = true;
            try
            {
                while (treeViewJointTree.Nodes.Count > 0)
                {
                    LinkNode node = (LinkNode)treeViewJointTree.Nodes[0];
                    treeViewJointTree.Nodes.Remove(node);
                    BaseNode.Nodes.Add(node);
                }
            }
            finally
            {
                isSwitchingPages = false;
            }
            SaveConfigTree(ActiveSWModel, BaseNode, true);
            Close();
        }

        private void ButtonLinksCancelClick(object sender, EventArgs e)
        {
            if (previouslySelectedNode?.Link != null)
            {
                SaveLinkDataFromPropertyBoxes(previouslySelectedNode.Link);
            }
            SaveConfigTree(ActiveSWModel, BaseNode, true);
            Close();
        }

        private void ButtonLinksPreviousClick(object sender, EventArgs e)
        {
            if (previouslySelectedNode?.Link != null)
            {
                SaveLinkDataFromPropertyBoxes(previouslySelectedNode.Link);
            }
            isSwitchingPages = true;
            try
            {
                previouslySelectedNode = null;
                ChangeAllNodeFont(BaseNode, fontRegular);
                FillJointTree();
                panelLinkProperties.Visible = false;
                if (panelExportSettings != null)
                {
                    panelExportSettings.Visible = false;
                }
                previouslySelectedNode = null;
            }
            finally
            {
                isSwitchingPages = false;
            }

            if (treeViewJointTree.Nodes.Count > 0)
            {
                LinkNode initialNode = treeViewJointTree.Nodes[0] as LinkNode;
                treeViewJointTree.SelectedNode = initialNode;
                if (initialNode != null && previouslySelectedNode != initialNode)
                {
                    initialNode.NodeFont = fontBold;
                    FillJointPropertyBoxes(initialNode.Link.Joint);
                    previouslySelectedNode = initialNode;
                }
            }
            else
            {
                FillBlank(jointBoxes);
            }
        }

        private void ButtonLinksFinishClick(object sender, EventArgs e)
        {
            // Repurposed to act as "Next >" advancing from Link Properties to panelExportSettings
            if (previouslySelectedNode?.Link != null)
            {
                SaveLinkDataFromPropertyBoxes(previouslySelectedNode.Link);
            }

            if (string.IsNullOrWhiteSpace(textBoxUrdfName?.Text))
            {
                if (textBoxUrdfName != null)
                {
                    textBoxUrdfName.Text = GetDefaultUrdfName();
                }
            }
            UpdatePathPreview();

            if (panelExportSettings != null)
            {
                panelExportSettings.Visible = true;
                panelExportSettings.BringToFront();
            }
        }

        private void ButtonLinksExportUrdfOnlyClick(object sender, EventArgs e)
        {
            FinishExport(false);
        }

        private void FinishExport(bool exportSTL)
        {
            logger.Info("Completing URDF export");

            if (Exporter != null)
            {
                Exporter.URDFName = !string.IsNullOrWhiteSpace(textBoxUrdfName?.Text) ? textBoxUrdfName.Text.Trim() : Exporter.PackageName;
                Exporter.UseRelativeMeshPaths = checkBoxUseRelativePaths != null && checkBoxUseRelativePaths.Checked;
            }

            // Saving currently loaded link before persisting configuration.
            // Use previouslySelectedNode (not SelectedNode) so we never overwrite a link
            // whose property boxes were never populated by FillLinkPropertyBoxes.
            if (previouslySelectedNode?.Link != null)
            {
                SaveLinkDataFromPropertyBoxes(previouslySelectedNode.Link);
            }
            SaveConfigTree(ActiveSWModel, BaseNode, false);

            Exporter.URDFRobot = CreateRobotFromTreeView(treeViewLinkProperties);
            if (Exporter?.URDFRobot?.BaseLink == null)
            {
                return;
            }

            // The UI should prevent these sorts of errors, but just in case
            string errors = CheckLinksForErrors(Exporter.URDFRobot.BaseLink);
            if (!string.IsNullOrWhiteSpace(errors))
            {
                logger.Info("Link errors encountered:\n " + errors);

                string message = "The following links contained errors in either their link or joint " +
                    "properties. Please address before continuing\r\n\r\n" + errors;
                MessageBox.Show(message, "URDF Errors");
                return;
            }

            string warnings = CheckLinksForWarnings(Exporter.URDFRobot.BaseLink);

            if (!string.IsNullOrWhiteSpace(warnings))
            {
                logger.Info("Link warnings encountered:\r\n" + warnings);

                string message = "The following links contained issues that may cause problems. " +
                "Do you wish to proceed?\r\n\r\n" + warnings;
                DialogResult result =
                    MessageBox.Show(message, "URDF Warnings", MessageBoxButtons.YesNo);

                if (result == DialogResult.No)
                {
                    logger.Info("Export canceled for user to review warnings");
                    return;
                }
            }

            string selectedFileName = null;
            using (SaveFileDialog saveFileDialog1 = new SaveFileDialog
            {
                RestoreDirectory = true,
                InitialDirectory = Exporter.SavePath,
                FileName = !string.IsNullOrWhiteSpace(Exporter?.URDFName) ? Exporter.URDFName : Exporter?.PackageName
            })
            {
                if (saveFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    selectedFileName = saveFileDialog1.FileName;
                }
            }

            if (!string.IsNullOrEmpty(selectedFileName))
            {
                Exporter.SavePath = Path.GetDirectoryName(selectedFileName);
                Exporter.PackageName = Path.GetFileName(selectedFileName);

                logger.Info("Saving URDF package to " + selectedFileName);

                MeshExportFormat meshFormat;
                if (radioButtonStl.Checked)
                {
                    meshFormat = MeshExportFormat.STL;
                }
                else if (radioButton3dxml.Checked)
                {
                    meshFormat = MeshExportFormat.THREEDXML;
                }
                else
                {
                    meshFormat = MeshExportFormat.STL;
                }
                Exporter.ExportRobot(exportSTL, meshFormat);

                Close();
            }
        }

        #region Export Settings Panel Helper Methods

        private void InitializeExportSettingsPanel()
        {
            panelExportSettings = new Panel
            {
                Name = "panelExportSettings",
                Location = panelLinkProperties.Location,
                Size = panelLinkProperties.Size,
                Dock = panelLinkProperties.Dock,
                Anchor = panelLinkProperties.Anchor,
                Visible = false
            };

            Label labelExportSettingsHeader = new Label
            {
                AutoSize = true,
                Font = new Font("Microsoft Sans Serif", 10F, FontStyle.Bold, GraphicsUnit.Point, 0),
                Location = new Point(12, 8),
                Name = "labelExportSettingsHeader",
                Size = new Size(180, 17),
                Text = "URDF Export Settings"
            };

            Label labelExportSettingsSubheader = new Label
            {
                AutoSize = true,
                Location = new Point(22, 31),
                Name = "labelExportSettingsSubheader",
                Size = new Size(300, 12),
                Text = "Configure robot naming and mesh reference paths for the exported package"
            };

            GroupBox groupBoxOutputSettings = new GroupBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Location = new Point(20, 68),
                MinimumSize = new Size(Math.Max(600, panelLinkProperties.ClientSize.Width - 40), 0),
                Name = "groupBoxOutputSettings",
                Padding = new Padding(16, 12, 16, 16),
                TabIndex = 0,
                TabStop = false,
                Text = "Output Settings"
            };

            FlowLayoutPanel outputSettingsFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false
            };

            Label labelUrdfName = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 4),
                Name = "labelUrdfName",
                Text = "Final URDF / Robot Name:"
            };

            textBoxUrdfName = new TextBox
            {
                Margin = new Padding(0, 0, 0, 4),
                Name = "textBoxUrdfName",
                Size = new Size(360, 22),
                TabIndex = 1,
                Text = GetDefaultUrdfName()
            };
            textBoxUrdfName.TextChanged += (s, e) => UpdatePathPreview();

            Label labelUrdfNameNote = new Label
            {
                AutoSize = true,
                ForeColor = System.Drawing.Color.DimGray,
                Margin = new Padding(0, 0, 0, 16),
                Name = "labelUrdfNameNote",
                Text = "Sets the <robot name=\"...\"> attribute in URDF and the output file (<name>.urdf)."
            };

            checkBoxUseRelativePaths = new CheckBox
            {
                AutoSize = true,
                Checked = false,
                Margin = new Padding(0, 0, 0, 4),
                Name = "checkBoxUseRelativePaths",
                TabIndex = 2,
                Text = "Use relative mesh/texture paths (../meshes/...)",
                UseVisualStyleBackColor = true
            };
            checkBoxUseRelativePaths.CheckedChanged += (s, e) => UpdatePathPreview();

            Label labelRelativeNote = new Label
            {
                AutoSize = true,
                ForeColor = System.Drawing.Color.DimGray,
                Margin = new Padding(20, 0, 0, 16),
                Name = "labelRelativeNote",
                Text = "When checked, URDF mesh filenames use relative paths (e.g. ../meshes/link.STL) instead of package URIs."
            };

            labelPathPreview = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 4),
                Name = "labelPathPreview",
                Text = "Mesh URI preview: package://robot/meshes/base_link.STL"
            };

            outputSettingsFlow.Controls.Add(labelUrdfName);
            outputSettingsFlow.Controls.Add(textBoxUrdfName);
            outputSettingsFlow.Controls.Add(labelUrdfNameNote);
            outputSettingsFlow.Controls.Add(checkBoxUseRelativePaths);
            outputSettingsFlow.Controls.Add(labelRelativeNote);
            outputSettingsFlow.Controls.Add(labelPathPreview);
            groupBoxOutputSettings.Controls.Add(outputSettingsFlow);

            Button buttonExportCancel = new Button
            {
                Anchor = buttonLinksCancel.Anchor,
                Location = buttonLinksCancel.Location,
                Name = "buttonExportCancel",
                Size = buttonLinksCancel.Size,
                TabIndex = 89,
                Text = "Cancel",
                UseVisualStyleBackColor = true
            };
            buttonExportCancel.Click += ButtonLinksCancelClick;

            Button buttonExportPrevious = new Button
            {
                Anchor = buttonLinksPrevious.Anchor,
                Location = buttonLinksPrevious.Location,
                Name = "buttonExportPrevious",
                Size = buttonLinksPrevious.Size,
                TabIndex = 90,
                Text = "< Previous",
                UseVisualStyleBackColor = true
            };
            buttonExportPrevious.Click += ButtonExportPreviousClick;

            Button buttonExportUrdfOnly = new Button
            {
                Anchor = buttonLinksExportUrdfOnly.Anchor,
                Location = buttonLinksExportUrdfOnly.Location,
                Margin = buttonLinksExportUrdfOnly.Margin,
                Name = "buttonExportUrdfOnly",
                Size = buttonLinksExportUrdfOnly.Size,
                TabIndex = 94,
                Text = "Export URDF Only...",
                UseVisualStyleBackColor = true
            };
            buttonExportUrdfOnly.Click += (s, e) => FinishExport(false);

            Button buttonExportFinish = new Button
            {
                Anchor = buttonLinksFinish.Anchor,
                Location = buttonLinksFinish.Location,
                Name = "buttonExportFinish",
                Size = buttonLinksFinish.Size,
                TabIndex = 91,
                Text = "Export URDF and Meshes...",
                UseVisualStyleBackColor = true
            };
            buttonExportFinish.Click += (s, e) => FinishExport(true);

            panelExportSettings.Controls.Add(labelExportSettingsHeader);
            panelExportSettings.Controls.Add(labelExportSettingsSubheader);
            panelExportSettings.Controls.Add(groupBoxOutputSettings);
            panelExportSettings.Controls.Add(buttonExportCancel);
            panelExportSettings.Controls.Add(buttonExportPrevious);
            panelExportSettings.Controls.Add(buttonExportUrdfOnly);
            panelExportSettings.Controls.Add(buttonExportFinish);

            Controls.Add(panelExportSettings);

            // Repurpose buttonLinksFinish to act as "Next >" while preserving its DPI-scaled bounds
            buttonLinksFinish.Text = "Next >";
            buttonLinksFinish.Visible = true;
            buttonLinksExportUrdfOnly.Visible = false;

            UpdatePathPreview();
        }

        private string GetDefaultUrdfName()
        {
            string name = null;
            if (!string.IsNullOrWhiteSpace(Exporter?.URDFName))
            {
                name = Exporter.URDFName;
            }
            else if (!string.IsNullOrWhiteSpace(Exporter?.URDFRobot?.Name))
            {
                name = Exporter.URDFRobot.Name;
            }
            else if (!string.IsNullOrWhiteSpace(Exporter?.PackageName))
            {
                name = Exporter.PackageName;
            }

            if (!string.IsNullOrEmpty(name))
            {
                if (name.EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(0, name.Length - ".SLDASM".Length);
                }
                else if (name.EndsWith(".sldasm", StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(0, name.Length - ".sldasm".Length);
                }
            }

            return name?.Trim() ?? "";
        }

        private void UpdatePathPreview()
        {
            if (labelPathPreview == null)
            {
                return;
            }

            if (checkBoxUseRelativePaths != null && checkBoxUseRelativePaths.Checked)
            {
                labelPathPreview.Text = "Mesh URI preview: ../meshes/base_link.STL";
            }
            else
            {
                string name = !string.IsNullOrWhiteSpace(textBoxUrdfName?.Text)
                    ? textBoxUrdfName.Text.Trim()
                    : GetDefaultUrdfName();

                if (string.IsNullOrWhiteSpace(name))
                {
                    name = "robot";
                }
                labelPathPreview.Text = $"Mesh URI preview: package://{name}/meshes/base_link.STL";
            }
        }

        private void ButtonExportPreviousClick(object sender, EventArgs e)
        {
            if (panelExportSettings != null)
            {
                panelExportSettings.Visible = false;
            }
        }

        #endregion Export Settings Panel Helper Methods

        private string CheckLinksForErrors(Link baseLink)
        {
            StringBuilder builder = new StringBuilder();
            CheckLinkForErrors(baseLink, builder);
            return builder.ToString();
        }

        private StringBuilder CheckLinkForErrors(Link link, StringBuilder builder)
        {
            if (link == null)
            {
                return builder;
            }
            if (!link.AreRequiredFieldsSatisfied())
            {
                builder.Append(link.Name).Append("\r\n");
            }
            if (link.Children != null)
            {
                foreach (Link child in link.Children)
                {
                    CheckLinkForErrors(child, builder);
                }
            }
            return builder;
        }

        private void TreeViewLinkPropertiesAfterSelect(object sender, TreeViewEventArgs e)
        {
            if (isSwitchingPages)
            {
                return;
            }
            if (previouslySelectedNode?.Link != null)
            {
                SaveLinkDataFromPropertyBoxes(previouslySelectedNode.Link);
                previouslySelectedNode.NodeFont = fontRegular;
            }
            if (!(e?.Node is LinkNode node) || node.Link == null)
            {
                return;
            }
            node.NodeFont = fontBold;
            node.Text = node.Text;
            if (ActiveSWModel != null)
            {
                ActiveSWModel.ClearSelection2(true);
                SelectionMgr manager = ActiveSWModel.SelectionManager;
                if (manager != null && node.Link.SWComponents != null)
                {
                    SelectData data = manager.CreateSelectData();
                    data.Mark = -1;
                    foreach (Component2 component in node.Link.SWComponents)
                    {
                        component?.Select4(true, data, false);
                    }
                }
            }
            FillLinkPropertyBoxes(node.Link);
            treeViewLinkProperties.Focus();
            previouslySelectedNode = node;
        }

        /// <summary>
        /// Validates text entry for numerical text boxes to limit improper input. It's not perfect
        /// because you can still copy and paste bad input into the fields, but that's addressed
        /// elsewhere
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void NumericalTextBoxKeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar))
            {
                return;
            }
            if (char.IsWhiteSpace(e.KeyChar) || !(sender is TextBox textBox))
            {
                e.Handled = true;
                return;
            }

            int selStart = textBox.SelectionStart;
            int selLen = textBox.SelectionLength;
            string potentialText = textBox.Text.Substring(0, selStart) +
                                   e.KeyChar +
                                   textBox.Text.Substring(selStart + selLen);

            if (potentialText == "" ||
                potentialText == "-" ||
                potentialText == "+" ||
                potentialText == "." ||
                potentialText == "-." ||
                potentialText == "+.")
            {
                return;
            }

            if (double.TryParse(potentialText,
                    NumberStyles.Float,
                    URDFAttribute.URDFNumberFormat,
                    out _))
            {
                return;
            }

            if ((potentialText.EndsWith("e", StringComparison.OrdinalIgnoreCase) ||
                 potentialText.EndsWith("e+", StringComparison.OrdinalIgnoreCase) ||
                 potentialText.EndsWith("e-", StringComparison.OrdinalIgnoreCase)) &&
                double.TryParse(potentialText + "0",
                    NumberStyles.Float,
                    URDFAttribute.URDFNumberFormat,
                    out _))
            {
                return;
            }

            e.Handled = true;
        }

        #region Link Properties Controls Handlers

        private void ButtonTextureBrowseClick(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog1 = new OpenFileDialog
            {
                RestoreDirectory = true
            })
            {
                if (openFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    textBoxTexture.Text = openFileDialog1.FileName;
                }
            }
        }

        #endregion Link Properties Controls Handlers

        #region Joint Properties Controls Handlers

        private void TreeViewJointtreeAfterSelect(object sender, TreeViewEventArgs e)
        {
            if (isSwitchingPages)
            {
                return;
            }
            if (previouslySelectedNode != null && !previouslySelectedNode.IsBaseNode &&
                previouslySelectedNode.Link?.Joint != null)
            {
                SaveJointDataFromPropertyBoxes(previouslySelectedNode.Link.Joint);
            }
            if (previouslySelectedNode != null)
            {
                previouslySelectedNode.NodeFont = fontRegular;
            }
            if (!(e?.Node is LinkNode node) || node.Link == null)
            {
                return;
            }
            if (ActiveSWModel != null)
            {
                ActiveSWModel.ClearSelection2(true);
                SelectionMgr manager = ActiveSWModel.SelectionManager;
                if (manager != null && node.Link.SWComponents != null)
                {
                    SelectData data = manager.CreateSelectData();
                    data.Mark = -1;
                    foreach (Component2 component in node.Link.SWComponents)
                    {
                        component?.Select4(true, data, false);
                    }
                }
            }
            node.NodeFont = fontBold;
            node.Text = node.Text;
            FillJointPropertyBoxes(node.Link.Joint);
            previouslySelectedNode = node;
        }

        private void ComboBoxAxisSelectedIndexChanged(object sender, EventArgs e)
        {
            if (!AutoUpdatingForm && Exporter != null)
            {
                if (!(String.IsNullOrWhiteSpace(comboBoxOrigin.Text) ||
                    String.IsNullOrWhiteSpace(comboBoxAxis.Text)))
                {
                    double[] Axis = Exporter.EstimateAxis(comboBoxAxis.Text);
                    Axis = Exporter.LocalizeAxis(Axis, comboBoxOrigin.Text);
                    if (Axis != null && Axis.Length >= 3)
                    {
                        textBoxAxisX.Text = Axis[0].ToString("G5", URDFAttribute.URDFNumberFormat);
                        textBoxAxisY.Text = Axis[1].ToString("G5", URDFAttribute.URDFNumberFormat);
                        textBoxAxisZ.Text = Axis[2].ToString("G5", URDFAttribute.URDFNumberFormat);
                    }
                }
            }
        }

        private void ComboBoxJointTypeSelectedIndexChanged(object sender, EventArgs e)
        {
            if (!AutoUpdatingForm)
            {
                UpdateJointTypeUI(comboBoxJointType.Text);
                if (comboBoxJointType.Text != "fixed" && Exporter != null &&
                    AreAxisBoxesEmptyOrZero() &&
                    !string.IsNullOrWhiteSpace(comboBoxOrigin.Text) &&
                    !string.IsNullOrWhiteSpace(comboBoxAxis.Text) &&
                    comboBoxAxis.Text != "None")
                {
                    double[] axis = Exporter.EstimateAxis(comboBoxAxis.Text);
                    axis = Exporter.LocalizeAxis(axis, comboBoxOrigin.Text);
                    if (axis != null && axis.Length >= 3)
                    {
                        textBoxAxisX.Text = axis[0].ToString("G5", URDFAttribute.URDFNumberFormat);
                        textBoxAxisY.Text = axis[1].ToString("G5", URDFAttribute.URDFNumberFormat);
                        textBoxAxisZ.Text = axis[2].ToString("G5", URDFAttribute.URDFNumberFormat);
                    }
                }
            }
        }

        #endregion Joint Properties Controls Handlers

        private void ShowMimicControls(bool showControls)
        {
            MimicEquationLabel.Visible = showControls;
            MimicJointComboBox.Visible = showControls;
            MimicJointLabel.Visible = showControls;
            MimicMultiplierLabel.Visible = showControls;
            textBoxMimicMultiplier.Visible = showControls;
            MimicOffsetLabel.Visible = showControls;
            textBoxMimicOffset.Visible = showControls;
        }

        private void MimicCheckBoxCheckedChanged(object sender, EventArgs e)
        {
            if (sender is CheckBox checkBox)
            {
                ShowMimicControls(checkBox.Checked);
            }
            textBoxMimicMultiplier.Text = "1.0";
            textBoxMimicOffset.Text = "0.0";
        }
    }
}