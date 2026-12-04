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
using SW2URDF.URDFExport;
using System;
using System.IO;
using System.Windows.Forms;

namespace SW2URDF.UI
{
    public partial class PartExportForm : Form
    {
        public ExportHelper Exporter;

        public PartExportForm(SldWorks iSwApp)
        {
            InitializeComponent();
            Exporter = new ExportHelper(iSwApp);
        }

        #region Basic event handelers

        private static bool TryGetDirectoryAndFileName(string pathText, out string directory, out string fileName)
        {
            directory = string.Empty;
            fileName = string.Empty;
            if (string.IsNullOrWhiteSpace(pathText))
            {
                return false;
            }
            try
            {
                directory = Path.GetDirectoryName(pathText) ?? string.Empty;
                fileName = Path.GetFileName(pathText) ?? string.Empty;
                return !string.IsNullOrWhiteSpace(fileName);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private void ButtonSaveNameBrowseClick(object sender, EventArgs e)
        {
            TryGetDirectoryAndFileName(textBox_save_as.Text, out string initialDir, out string fileName);
            using (SaveFileDialog saveFileDialog1 = new SaveFileDialog
            {
                RestoreDirectory = true,
                InitialDirectory = string.IsNullOrWhiteSpace(initialDir) ? (Exporter?.SavePath ?? string.Empty) : initialDir,
                FileName = string.IsNullOrWhiteSpace(fileName) ? (Exporter?.PackageName ?? string.Empty) : fileName
            })
            {
                if (saveFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    textBox_save_as.Text = saveFileDialog1.FileName;
                }
            }
        }

        #endregion Basic event handelers

        private void ButtonTextureBrowseClick(object sender, EventArgs e)
        {
            TryGetDirectoryAndFileName(textBox_save_as.Text, out string initialDir, out _);
            using (OpenFileDialog openFileDialog1 = new OpenFileDialog
            {
                RestoreDirectory = true,
                InitialDirectory = string.IsNullOrWhiteSpace(initialDir) ? (Exporter?.SavePath ?? string.Empty) : initialDir
            })
            {
                if (openFileDialog1.ShowDialog() == DialogResult.OK)
                {
                    textBox_texture.Text = openFileDialog1.FileName;
                }
            }
        }

        #region Form event handlers

        private void ButtonFinishClick(object sender, EventArgs e)
        {
            if (Exporter?.URDFRobot?.BaseLink == null)
            {
                MessageBox.Show("Unable to export because no valid base link was loaded.");
                return;
            }

            if (!TryGetDirectoryAndFileName(textBox_save_as.Text, out string saveDir, out string packageName))
            {
                MessageBox.Show("Please specify a valid save directory and package name.");
                return;
            }

            Exporter.PackageName = packageName;
            Exporter.SavePath = saveDir;
            Exporter.URDFRobot.BaseLink.Name = Exporter.PackageName;

            Exporter.URDFRobot.BaseLink.Inertial.Origin.Update(textBox_inertial_origin_x,
                                                            textBox_inertial_origin_y,
                                                            textBox_inertial_origin_z,
                                                            textBox_inertial_origin_roll,
                                                            textBox_inertial_origin_pitch,
                                                            textBox_inertial_origin_yaw);

            Exporter.URDFRobot.BaseLink.Inertial.Inertia.Update(textBox_ixx,
                                                             textBox_ixy,
                                                             textBox_ixz,
                                                             textBox_iyy,
                                                             textBox_iyz,
                                                             textBox_izz);

            Exporter.URDFRobot.BaseLink.Inertial.Mass.Update(textBox_mass);

            Exporter.URDFRobot.BaseLink.Visual.Origin.Update(textBox_visual_origin_x,
                                                          textBox_visual_origin_y,
                                                          textBox_visual_origin_z,
                                                          textBox_visual_origin_roll,
                                                          textBox_visual_origin_pitch,
                                                          textBox_visual_origin_yaw);

            Exporter.URDFRobot.BaseLink.Visual.Material.Name = comboBox_materials.Text;
            Exporter.URDFRobot.BaseLink.Visual.Material.Texture.wFilename = textBox_texture.Text;

            Exporter.URDFRobot.BaseLink.Visual.Material.Color.Update(domainUpDown_red,
                                                                  domainUpDown_green,
                                                                  domainUpDown_blue,
                                                                  domainUpDown_alpha);

            Exporter.URDFRobot.BaseLink.Collision.Origin.Update(textBox_collision_origin_x,
                                                             textBox_collision_origin_y,
                                                             textBox_collision_origin_z,
                                                             textBox_collision_origin_roll,
                                                             textBox_collision_origin_pitch,
                                                             textBox_collision_origin_yaw);

            Exporter.URDFRobot.BaseLink.STLQualityFine = radioButton_fine.Checked;

            Exporter.ExportLink(checkBox_rotate.Checked);
            Close();
        }

        private void ButtonCancelClick(object sender, EventArgs e)
        {
            Close();
        }

        private void PartExportFormLoad(object sender, EventArgs e)
        {
            Exporter.CreateRobotFromActiveModel();
            if (Exporter?.URDFRobot?.BaseLink == null)
            {
                return;
            }
            textBox_save_as.Text = Path.Combine(Exporter.SavePath ?? string.Empty, Exporter.PackageName ?? string.Empty);

            Exporter.URDFRobot.BaseLink.Collision.Origin.FillBoxes(textBox_collision_origin_x,
                                                             textBox_collision_origin_y,
                                                             textBox_collision_origin_z,
                                                             textBox_collision_origin_roll,
                                                             textBox_collision_origin_pitch,
                                                             textBox_collision_origin_yaw,
                                                             "G5");

            Exporter.URDFRobot.BaseLink.Visual.Origin.FillBoxes(textBox_visual_origin_x,
                                                             textBox_visual_origin_y,
                                                             textBox_visual_origin_z,
                                                             textBox_visual_origin_roll,
                                                             textBox_visual_origin_pitch,
                                                             textBox_visual_origin_yaw,
                                                             "G5");

            Exporter.URDFRobot.BaseLink.Visual.Material.FillBoxes(comboBox_materials);
            textBox_texture.Text = Exporter.URDFRobot.BaseLink.Visual.Material.Texture.wFilename;

            Exporter.URDFRobot.BaseLink.Visual.Material.Color.FillBoxes(domainUpDown_red,
                                                                     domainUpDown_green,
                                                                     domainUpDown_blue,
                                                                     domainUpDown_alpha,
                                                                     "G5");

            radioButton_fine.Checked = Exporter.URDFRobot.BaseLink.STLQualityFine;
            radioButton_course.Checked = !Exporter.URDFRobot.BaseLink.STLQualityFine;

            Exporter.URDFRobot.BaseLink.Inertial.Origin.FillBoxes(textBox_inertial_origin_x,
                                                               textBox_inertial_origin_y,
                                                               textBox_inertial_origin_z,
                                                               textBox_inertial_origin_roll,
                                                               textBox_inertial_origin_pitch,
                                                               textBox_inertial_origin_yaw,
                                                               "G5");

            Exporter.URDFRobot.BaseLink.Inertial.Mass.FillBoxes(textBox_mass, "G5");

            Exporter.URDFRobot.BaseLink.Inertial.Inertia.FillBoxes(textBox_ixx,
                                                                textBox_ixy,
                                                                textBox_ixz,
                                                                textBox_iyy,
                                                                textBox_iyz,
                                                                textBox_izz,
                                                                "G5");
        }

        #endregion Form event handlers
    }
}