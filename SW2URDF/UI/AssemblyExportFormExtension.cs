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
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace SW2URDF.UI
{
    //This source file contains all the non-handler methods for the assembly export form,
    // the ones that are helpers.
    public partial class AssemblyExportForm : Form
    {
        //From the link, this method fills the property boxes on the Link Properties page
        public void FillLinkPropertyBoxes(Link Link)
        {
            FillBlank(linkBoxes);
            if (Link != null && !Link.isFixedFrame)
            {
                //G5: Maximum decimal places to use (not counting exponential notation) is 5
                Link.Visual.Origin.FillBoxes(textBoxVisualOriginX,
                                             textBoxVisualOriginY,
                                             textBoxVisualOriginZ,
                                             textBoxVisualOriginRoll,
                                             textBoxVisualOriginPitch,
                                             textBoxVisualOriginYaw,
                                             "G5");

                Link.Inertial.Origin.FillBoxes(textBoxInertialOriginX,
                                               textBoxInertialOriginY,
                                               textBoxInertialOriginZ,
                                               textBoxInertialOriginRoll,
                                               textBoxInertialOriginPitch,
                                               textBoxInertialOriginYaw,
                                               "G5");

                Link.Inertial.Mass.FillBoxes(textBoxMass, "G5");

                Link.Inertial.Inertia.FillBoxes(textBoxIxx,
                                                textBoxIxy,
                                                textBoxIxz,
                                                textBoxIyy,
                                                textBoxIyz,
                                                textBoxIzz,
                                                "G5");

                Link.Visual.Material.FillBoxes(comboBoxMaterials);
                textBoxTexture.Text = Link.Visual.Material.Texture.wFilename;

                Link.Visual.Material.Color.FillBoxes(domainUpDownRed,
                                                     domainUpDownGreen,
                                                     domainUpDownBlue,
                                                     domainUpDownAlpha,
                                                     "G5");

                radioButtonFine.Checked = Link.STLQualityFine;
                radioButtonCourse.Checked = !Link.STLQualityFine;
            }
        }

        private void UpdateJointTypeUI(string jointType)
        {
            // Limits are required for prismatic and revolute joints
            LimitRequiredLabel.Visible = (jointType == "prismatic" || jointType == "revolute");

            // Axis values are required, except for a fixed joint
            AxisRequiredLabel.Visible = (jointType != "fixed");

            if (jointType == "revolute" || jointType == "continuous")
            {
                labelLowerLimit.Text = "lower (rad)";
                labelLimitUpper.Text = "upper (rad)";
                labelEffort.Text = "effort (N-m)";
                labelVelocity.Text = "velocity (rad/s)";
                labelFriction.Text = "friction (N-m)";
                labelDamping.Text = "damping (N-m-s/rad)";
                labelSoftLower.Text = "soft lower limit (rad)";
                labelSoftUpper.Text = "soft upper limit (rad)";
                labelKPosition.Text = "k position";
                labelKVelocity.Text = "k velocity";
            }
            else if (jointType == "prismatic")
            {
                labelLowerLimit.Text = "lower (m)";
                labelLimitUpper.Text = "upper (m)";
                labelEffort.Text = "effort (N)";
                labelVelocity.Text = "velocity (m/s)";
                labelFriction.Text = "friction (N)";
                labelDamping.Text = "damping (N-s/m)";
                labelSoftLower.Text = "soft lower limit (m)";
                labelSoftUpper.Text = "soft upper limit (m)";
                labelKPosition.Text = "k position";
                labelKVelocity.Text = "k velocity";
            }
            else
            {
                labelLowerLimit.Text = "lower";
                labelLimitUpper.Text = "upper";
                labelEffort.Text = "effort";
                labelVelocity.Text = "velocity";
                labelFriction.Text = "friction";
                labelDamping.Text = "damping";
                labelSoftLower.Text = "soft lower limit";
                labelSoftUpper.Text = "soft upper limit";
                labelKPosition.Text = "k position";
                labelKVelocity.Text = "k velocity";
            }
        }

        //Fills the property boxes on the joint properties page
        public void FillJointPropertyBoxes(Joint joint)
        {
            FillBlank(jointBoxes);
            AutoUpdatingForm = true;
            if (joint != null) //For the base_link or if none is selected
            {
                UpdateJointTypeUI(joint.Type);

                joint.FillBoxes(textBoxJointName, comboBoxJointType);
                joint.Parent?.FillBoxes(labelParent);
                joint.Child?.FillBoxes(labelChild);

                //G5: Maximum decimal places to use (not counting exponential notation) is 5

                joint.Origin?.FillBoxes(textBoxJointX,
                                        textBoxJointY,
                                        textBoxJointZ,
                                        textBoxJointRoll,
                                        textBoxJointPitch,
                                        textBoxJointYaw,
                                        "G5");

                bool hasExplicitAxis = !string.IsNullOrWhiteSpace(joint.AxisName) && joint.AxisName != "None";
                if (joint.Axis != null && (joint.Type != "fixed" || hasExplicitAxis))
                {
                    if (IsZeroAxis(joint.Axis.GetXYZ()) && hasExplicitAxis &&
                        !string.IsNullOrWhiteSpace(joint.CoordinateSystemName) && Exporter != null)
                    {
                        double[] estimatedAxis = Exporter.EstimateAxis(joint.AxisName);
                        estimatedAxis = Exporter.LocalizeAxis(estimatedAxis, joint.CoordinateSystemName);
                        if (!IsZeroAxis(estimatedAxis))
                        {
                            joint.Axis.SetXYZ(estimatedAxis);
                        }
                    }
                    joint.Axis.FillBoxes(textBoxAxisX, textBoxAxisY, textBoxAxisZ, "G5");
                }

                if (joint.Limit != null && joint.Type != "fixed")
                {
                    joint.Limit.FillBoxes(textBoxLimitLower,
                                          textBoxLimitUpper,
                                          textBoxLimitEffort,
                                          textBoxLimitVelocity,
                                          "G5");
                }

                if (joint.Calibration != null)
                {
                    joint.Calibration.FillBoxes(textBoxCalibrationRising,
                                                textBoxCalibrationFalling,
                                                "G5");
                }

                if (joint.Dynamics != null)
                {
                    joint.Dynamics.FillBoxes(textBoxDamping,
                                             textBoxFriction,
                                             "G5");
                }

                if (joint.Safety != null)
                {
                    joint.Safety.FillBoxes(textBoxSoftLower,
                                           textBoxSoftUpper,
                                           textBoxKPosition,
                                           textBoxKVelocity,
                                           "G5");
                }
            }
            else
            {
                UpdateJointTypeUI("");
            }

            comboBoxOrigin.Items.Clear();
            List<string> originNames = Exporter.GetRefCoordinateSystems();
            comboBoxOrigin.Items.AddRange(originNames.ToArray());
            comboBoxAxis.Items.Clear();
            List<string> axesNames = Exporter.GetRefAxes();
            comboBoxAxis.Items.AddRange(axesNames.ToArray());

            // We'll be setting this automatically, so unsubscribe callback
            MimicCheckBox.CheckedChanged -= MimicCheckBoxCheckedChanged;

            MimicJointComboBox.Items.Clear();
            List<string> jointNames = Exporter.GetJointNames();
            if (joint != null)
            {
                jointNames.RemoveAll(name => name == joint.Name);
            }
            MimicJointComboBox.Items.AddRange(jointNames.ToArray());

            if (joint != null)
            {
                comboBoxOrigin.SelectedIndex =
                    comboBoxOrigin.FindStringExact(joint.CoordinateSystemName);

                // Updating Mimic Element Fields
                if (joint.Mimic != null && joint.Mimic.AreRequiredFieldsSatisfied())
                {
                    ShowMimicControls(true);
                    MimicCheckBox.Checked = true;
                    MimicJointComboBox.SelectedIndex =
                        MimicJointComboBox.FindStringExact(joint.Mimic.JointName);
                    joint.Mimic.FillBoxes(textBoxMimicMultiplier, textBoxMimicOffset);
                }
                else
                {
                    ShowMimicControls(false);
                    MimicCheckBox.Checked = false;
                }

                if (!String.IsNullOrWhiteSpace(joint.AxisName))
                {
                    comboBoxAxis.SelectedIndex = comboBoxAxis.FindStringExact(joint.AxisName);
                }
            }
            else
            {
                comboBoxOrigin.SelectedIndex = -1;
                comboBoxAxis.SelectedIndex = -1;
                ShowMimicControls(false);
                MimicCheckBox.Checked = false;
            }

            // Resubscribe to callback
            MimicCheckBox.CheckedChanged += MimicCheckBoxCheckedChanged;

            AutoUpdatingForm = false;
        }

        private static bool IsZeroAxis(double[] axis)
        {
            if (axis == null || axis.Length < 3)
            {
                return true;
            }
            return Math.Abs(axis[0]) < 1e-12 &&
                   Math.Abs(axis[1]) < 1e-12 &&
                   Math.Abs(axis[2]) < 1e-12;
        }

        private bool AreAxisBoxesEmptyOrZero()
        {
            if (string.IsNullOrWhiteSpace(textBoxAxisX.Text) &&
                string.IsNullOrWhiteSpace(textBoxAxisY.Text) &&
                string.IsNullOrWhiteSpace(textBoxAxisZ.Text))
            {
                return true;
            }
            bool parsedX = double.TryParse(textBoxAxisX.Text, System.Globalization.NumberStyles.Float, URDFAttribute.URDFNumberFormat, out double x);
            bool parsedY = double.TryParse(textBoxAxisY.Text, System.Globalization.NumberStyles.Float, URDFAttribute.URDFNumberFormat, out double y);
            bool parsedZ = double.TryParse(textBoxAxisZ.Text, System.Globalization.NumberStyles.Float, URDFAttribute.URDFNumberFormat, out double z);
            if (!parsedX || !parsedY || !parsedZ)
            {
                return false;
            }
            return IsZeroAxis(new double[] { x, y, z });
        }

        public static void FillBlank(Control[] boxes)
        {
            foreach (Control box in boxes)
            {
                box.Text = "";
            }
        }

        //Converts the text boxes back into values for the link
        public void SaveLinkDataFromPropertyBoxes(Link Link)
        {
            if (Link != null && !Link.isFixedFrame)
            {
                bool hasAnyInertialInput =
                    !String.IsNullOrWhiteSpace(textBoxMass.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIxx.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIxy.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIxz.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIyy.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIyz.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxIzz.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginX.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginY.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginZ.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginRoll.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginPitch.Text) ||
                    !String.IsNullOrWhiteSpace(textBoxInertialOriginYaw.Text);

                if (!hasAnyInertialInput)
                {
                    Link.Inertial.Unset();
                }
                else
                {
                    Link.Inertial.Origin.Update(textBoxInertialOriginX,
                                                textBoxInertialOriginY,
                                                textBoxInertialOriginZ,
                                                textBoxInertialOriginRoll,
                                                textBoxInertialOriginPitch,
                                                textBoxInertialOriginYaw);

                    Link.Inertial.Mass.Update(textBoxMass);

                    Link.Inertial.Inertia.Update(textBoxIxx,
                                                 textBoxIxy,
                                                 textBoxIxz,
                                                 textBoxIyy,
                                                 textBoxIyz,
                                                 textBoxIzz);

                    Link.Inertial.Origin.SetDefaultsIfUnset();
                    Link.Inertial.Mass.SetDefaultIfUnset();
                    Link.Inertial.Inertia.SetDefaultsIfUnset();
                }

                Link.Visual.Origin.Update(textBoxVisualOriginX,
                                          textBoxVisualOriginY,
                                          textBoxVisualOriginZ,
                                          textBoxVisualOriginRoll,
                                          textBoxVisualOriginPitch,
                                          textBoxVisualOriginYaw);

                Link.Visual.Material.Name = comboBoxMaterials.Text;
                Link.Visual.Material.Texture.wFilename = textBoxTexture.Text;

                Link.Visual.Material.Color.Update(domainUpDownRed,
                                                  domainUpDownGreen,
                                                  domainUpDownBlue,
                                                  domainUpDownAlpha);

                Link.STLQualityFine = radioButtonFine.Checked;
            }
        }

        //Saves data from text boxes back into a joint
        public void SaveJointDataFromPropertyBoxes(Joint Joint)
        {
            if (Joint == null)
            {
                return;
            }

            Joint.Update(textBoxJointName, comboBoxJointType);

            Joint.Parent?.Update(labelParent);
            Joint.Child?.Update(labelChild);

            Joint.CoordinateSystemName = comboBoxOrigin.Text;
            Joint.AxisName = comboBoxAxis.Text;

            Joint.Origin?.Update(textBoxJointX,
                                 textBoxJointY,
                                 textBoxJointZ,
                                 textBoxJointRoll,
                                 textBoxJointPitch,
                                 textBoxJointYaw);

            Joint.Axis?.Update(textBoxAxisX,
                               textBoxAxisY,
                               textBoxAxisZ);

            if (Joint.Limit != null)
            {
                bool limitRequired = Joint.Type == "revolute" || Joint.Type == "prismatic";
                Joint.Limit.SetRequired(limitRequired);
                if (!limitRequired &&
                    String.IsNullOrWhiteSpace(textBoxLimitLower.Text) &&
                    String.IsNullOrWhiteSpace(textBoxLimitUpper.Text) &&
                    String.IsNullOrWhiteSpace(textBoxLimitEffort.Text) &&
                    String.IsNullOrWhiteSpace(textBoxLimitVelocity.Text))
                {
                    Joint.Limit.Unset();
                }
                else
                {
                    Joint.Limit.SetValues(textBoxLimitLower,
                                          textBoxLimitUpper,
                                          textBoxLimitEffort,
                                          textBoxLimitVelocity);
                }
            }

            if (Joint.Calibration != null)
            {
                if (String.IsNullOrWhiteSpace(textBoxCalibrationRising.Text) &&
                    String.IsNullOrWhiteSpace(textBoxCalibrationFalling.Text))
                {
                    Joint.Calibration.Unset();
                }
                else
                {
                    Joint.Calibration.SetValues(textBoxCalibrationRising,
                                                textBoxCalibrationFalling);
                }
            }

            if (Joint.Dynamics != null)
            {
                if (String.IsNullOrWhiteSpace(textBoxFriction.Text) &&
                    String.IsNullOrWhiteSpace(textBoxDamping.Text))
                {
                    Joint.Dynamics.Unset();
                }
                else
                {
                    Joint.Dynamics.SetValues(textBoxDamping,
                                             textBoxFriction);
                }
            }

            if (Joint.Safety != null)
            {
                if (String.IsNullOrWhiteSpace(textBoxSoftLower.Text) &&
                    String.IsNullOrWhiteSpace(textBoxSoftUpper.Text) &&
                    String.IsNullOrWhiteSpace(textBoxKPosition.Text) &&
                    String.IsNullOrWhiteSpace(textBoxKVelocity.Text))
                {
                    Joint.Safety.Unset();
                }
                else
                {
                    Joint.Safety.SetValues(textBoxSoftLower,
                                           textBoxSoftUpper,
                                           textBoxKPosition,
                                           textBoxKVelocity);
                }
            }

            if (Joint.Mimic != null)
            {
                if (MimicCheckBox.Checked)
                {
                    Joint.Mimic.Update(MimicJointComboBox.Text, textBoxMimicMultiplier.Text, textBoxMimicOffset.Text);
                }
                else
                {
                    Joint.Mimic.Clear();
                }
            }
        }

        //Fills specifically the joint TreeView
        public void FillJointTree()
        {
            treeViewJointTree.Nodes.Clear();

            while (BaseNode.Nodes.Count > 0)
            {
                LinkNode node = (LinkNode)BaseNode.FirstNode;
                BaseNode.Nodes.Remove(node);
                treeViewJointTree.Nodes.Add(node);
                UpdateNodeText(node, true);
            }
            treeViewJointTree.ExpandAll();
        }

        public void FillLinkTree()
        {
            treeViewLinkProperties.Nodes.Clear();
            treeViewLinkProperties.Nodes.Add(BaseNode);
            UpdateNodeText(BaseNode, false);
            treeViewLinkProperties.ExpandAll();
        }

        public void UpdateNodeText(LinkNode node, bool useJointName)
        {
            if (node == null || node.Link == null)
            {
                return;
            }
            if (useJointName)
            {
                node.Text = node.Link.Joint?.Name ?? "";
            }
            else
            {
                node.Text = node.Link.Name;
            }
            foreach (LinkNode child in node.Nodes)
            {
                UpdateNodeText(child, useJointName);
            }
        }

        //Converts a Link to a LinkNode
        public static LinkNode CreateLinkNodeFromLink(Link Link)
        {
            LinkNode node = new LinkNode(Link);
            node.Link.Children.Clear();
            return node;
        }

        //Converts a TreeView back into a robot
        public Robot CreateRobotFromTreeView(TreeView tree)
        {
            Robot Robot = Exporter?.URDFRobot;
            if (Robot == null || tree == null || tree.Nodes.Count == 0)
            {
                return Robot;
            }
            Link baseLink = CreateLinkFromLinkNode((LinkNode)tree.Nodes[0]);
            Robot.SetBaseLink(baseLink);
            Robot.Name = Exporter.URDFRobot.Name;
            return Robot;
        }

        //Converts a LinkNode into a Link
        public Link CreateLinkFromLinkNode(LinkNode node)
        {
            Link Link = node.Link;
            Link.Children.Clear();
            foreach (LinkNode child in node.Nodes)
            {
                Link childLink = CreateLinkFromLinkNode(child);
                childLink.Parent = Link;
                Link.Children.Add(childLink); // Recreates the children of each embedded link
            }
            return Link;
        }

        private void CheckLinksForWarnings(Link node, StringBuilder builder)
        {
            string msg = "";

            if (!string.IsNullOrWhiteSpace(msg))
            {
                builder.Append(node.Name + " - " + msg + "\r\n");
            }
            foreach (Link child in node.Children)
            {
                CheckLinksForWarnings(child, builder);
            }
        }

        private string CheckLinksForWarnings(Link baseNode)
        {
            StringBuilder builder = new StringBuilder();
            CheckLinksForWarnings(baseNode, builder);
            return builder.ToString();
        }

        public void SaveConfigTree(ModelDoc2 model, LinkNode BaseNode, bool warnUser)
        {
            CommonSwOperations.RetrieveSWComponentPIDs(model, BaseNode);
            ConfigurationSerialization.SaveConfigTreeXML(swApp, model, BaseNode, warnUser);
        }

        public void ChangeAllNodeFont(LinkNode node, Font font)
        {
            if (node == null)
            {
                return;
            }
            node.NodeFont = font;
            foreach (LinkNode child in node.Nodes)
            {
                ChangeAllNodeFont(child, font);
            }
        }
    }
}