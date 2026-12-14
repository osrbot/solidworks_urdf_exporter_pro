using SW2URDF.UI;
using Moq;
using SolidWorks.Interop.sldworks;
using System.Collections.Generic;
using SW2URDF.URDFExport;
using OSURDF.Core.Model;
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using Xunit;
using UrdfJoint = SW2URDF.URDF.Joint;

namespace SW2URDF.Test
{
    public class TestAssemblyUiPerformance
    {
        private static readonly string[] LinkPropertyFieldNames =
        {
            "textBoxInertialOriginX", "textBoxInertialOriginY", "textBoxInertialOriginZ",
            "textBoxInertialOriginRoll", "textBoxInertialOriginPitch", "textBoxInertialOriginYaw",
            "textBoxVisualOriginX", "textBoxVisualOriginY", "textBoxVisualOriginZ",
            "textBoxVisualOriginRoll", "textBoxVisualOriginPitch", "textBoxVisualOriginYaw",
            "textBoxIxx", "textBoxIxy", "textBoxIxz", "textBoxIyy", "textBoxIyz", "textBoxIzz",
            "textBoxMass", "domainUpDownRed", "domainUpDownGreen", "domainUpDownBlue",
            "domainUpDownAlpha", "comboBoxMaterials"
        };

        [Fact]
        public void IdlePreviewsDoNotRedrawTheCadDocument()
        {
            var model = new Mock<ModelDoc2>(MockBehavior.Strict);
            using (var inertia = new InertiaPreview(null, model.Object))
            using (var collision = new CollisionPreview(null, model.Object, null))
            {
                for (int index = 0; index < 25; index++)
                {
                    inertia.Hide();
                    collision.Hide();
                }
            }
            model.Verify(item => item.GraphicsRedraw2(), Times.Never);
        }

        [Fact]
        public void RemovingPreviewBodiesRedrawsOnceAndStillReleasesThem()
        {
            var model = new Mock<ModelDoc2>();
            var body = new Mock<Body2>();
            using (var inertia = new InertiaPreview(null, model.Object))
            using (var collision = new CollisionPreview(null, model.Object, null))
            {
                Field<List<Body2>>(inertia, "temporaryBodies").Add(body.Object);
                Field<List<Body2>>(collision, "temporaryBodies").Add(body.Object);
                inertia.Hide();
                collision.Hide();
                inertia.Hide();
                collision.Hide();
                Assert.False(inertia.IsVisible);
                Assert.False(collision.IsVisible);
            }
            body.Verify(item => item.Hide(model.Object), Times.Exactly(2));
            model.Verify(item => item.GraphicsRedraw2(), Times.Exactly(2));
        }

        [Fact]
        public void Selecting253MockComponentsUsesOneBatchAndNoPerComponentCalls()
        {
            var model = new Mock<ModelDoc2>(MockBehavior.Strict);
            var extension = new Mock<ModelDocExtension>(MockBehavior.Strict);
            var components = Enumerable.Range(0, 253)
                .Select(index => new Mock<Component2>(MockBehavior.Strict).Object).ToArray();
            model.SetupGet(item => item.Extension).Returns(extension.Object);
            extension.Setup(item => item.MultiSelect2(It.IsAny<object>(), false, null))
                .Returns((object items, bool append, object data) =>
                {
                    Assert.Equal(components, ((object[])items).Cast<Component2>());
                    return components.Length;
                });

            AssemblyExportForm.SelectLinkComponents(model.Object, components, item => item);

            extension.Verify(item => item.MultiSelect2(It.IsAny<object>(), false, null), Times.Once);
            model.Verify(item => item.ClearSelection2(true), Times.Never);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FailedOrPartialSelectionRetriesAfterClearingTheBatch(bool throws)
        {
            var model = new Mock<ModelDoc2>();
            var extension = new Mock<ModelDocExtension>();
            var manager = new Mock<SelectionMgr>();
            var data = new Mock<SelectData>();
            var component = new Mock<Component2>();
            var operations = new List<string>();
            model.SetupGet(item => item.Extension).Returns(extension.Object);
            model.SetupGet(item => item.SelectionManager).Returns(manager.Object);
            manager.Setup(item => item.CreateSelectData()).Returns(data.Object);
            extension.Setup(item => item.MultiSelect2(It.IsAny<object>(), false, null))
                .Returns(() =>
                {
                    operations.Add("batch");
                    if (throws) throw new InvalidOperationException("Selection unavailable");
                    return 0;
                });
            model.Setup(item => item.ClearSelection2(true)).Callback(() => operations.Add("clear"));
            component.Setup(item => item.Select4(true, data.Object, false))
                .Callback(() => operations.Add("single")).Returns(true);

            AssemblyExportForm.SelectLinkComponents(model.Object,
                new[] { component.Object }, item => item);

            Assert.Equal(new[] { "batch", "clear", "single" }, operations);
            data.VerifySet(item => item.Mark = -1, Times.Once);
        }

        [Fact]
        public void EmptyLinkSelectionClearsOldSelectionWithoutCreatingSelectionData()
        {
            var model = new Mock<ModelDoc2>(MockBehavior.Strict);
            model.Setup(item => item.ClearSelection2(true));
            AssemblyExportForm.SelectLinkComponents(model.Object, new Component2[0], item => item);
            model.Verify(item => item.ClearSelection2(true), Times.Once);
        }

        [Fact]
        public void UnchangedReferenceChoicesReuseItemsWithoutSelectionEvents()
        {
            using (var combo = new ComboBox())
            {
                var reference = CadFeatureReference.Automatic(ReferenceGeometryKind.CoordinateSystem);
                var choice = new CadFeatureReferenceChoice(reference, "Automatic");
                AssemblyExportForm.BindReferenceChoices(combo, new[] { choice }, reference);
                int changes = 0;
                combo.SelectedIndexChanged += delegate { changes++; };
                for (int index = 0; index < 25; index++)
                {
                    AssemblyExportForm.BindReferenceChoices(combo,
                        new[] { new CadFeatureReferenceChoice(reference.Clone(), "Automatic") }, reference);
                }
                Assert.Same(choice, combo.Items[0]);
                Assert.Equal(0, changes);
            }
        }

        [Fact]
        public void ReferenceChoiceIdentityLabelsAndRemovedItemsInvalidateTheList()
        {
            using (var combo = new ComboBox())
            {
                var automatic = CadFeatureReference.Automatic(ReferenceGeometryKind.CoordinateSystem);
                var explicitReference = CadFeatureReference.ExplicitRoot(
                    ReferenceGeometryKind.CoordinateSystem, new byte[] { 1 });
                var choices = new[]
                {
                    new CadFeatureReferenceChoice(automatic, "Automatic"),
                    new CadFeatureReferenceChoice(explicitReference, "Old name")
                };
                AssemblyExportForm.BindReferenceChoices(combo, choices, explicitReference);
                Assert.Equal(1, combo.SelectedIndex);
                choices[1] = new CadFeatureReferenceChoice(explicitReference.Clone(), "Renamed");
                AssemblyExportForm.BindReferenceChoices(combo, choices, explicitReference);
                Assert.Equal("Renamed", combo.SelectedItem.ToString());
                choices[1] = new CadFeatureReferenceChoice(CadFeatureReference.ExplicitRoot(
                    ReferenceGeometryKind.CoordinateSystem, new byte[] { 2 }), "Renamed");
                AssemblyExportForm.BindReferenceChoices(combo, choices, choices[1].Reference);
                Assert.Same(choices[1], combo.SelectedItem);
                AssemblyExportForm.BindReferenceChoices(combo, new[] { choices[0] }, explicitReference);
                Assert.Single(combo.Items.Cast<object>());
                Assert.Equal(0, combo.SelectedIndex);
            }
        }

        [Fact]
        public void PropertyBindingBatchesLayoutsAndRestoresTheGuardAfterFailure()
        {
            using (AssemblyExportForm form = CreateForm())
            using (var panel = new TableLayoutPanel())
            {
                var label = new Label { AutoSize = true };
                panel.Controls.Add(label);
                int layouts = 0;
                panel.Layout += delegate { layouts++; };
                Action fill = () =>
                {
                    for (int index = 1; index <= 20; index++) label.Text = new string('x', index);
                };
                fill();
                int unbatched = layouts;
                layouts = 0;
                Invoke(form, "BindPropertyControls", panel, (Action)(() =>
                {
                    Assert.True(form.AutoUpdatingForm);
                    fill();
                }));
                Assert.True(unbatched > layouts, "Batching must reduce actual Layout events.");
                Assert.InRange(layouts, 1, 2);
                Assert.False(form.AutoUpdatingForm);
                Assert.Throws<TargetInvocationException>(() => Invoke(form,
                    "BindPropertyControls", panel, (Action)(() => { throw new InvalidOperationException(); })));
                Assert.False(form.AutoUpdatingForm);
                form.AutoUpdatingForm = true;
                Invoke(form, "BindPropertyControls", panel, (Action)(() => { }));
                Assert.True(form.AutoUpdatingForm);
            }
        }

        [Fact]
        public void LinkBindingSkipsTransientBlanksButReadsFreshMassAndGeometry()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var link = new SW2URDF.URDF.Link();
                link.Inertial.Mass.Value = 2.5;
                link.Inertial.Inertia.Ixy = 0.125;
                link.Visual.Origin.X = 3;
                link.Visual.Material.Color.SetColor(new[] { 0.1, 0.2, 0.3, 1.0 });
                form.FillLinkPropertyBoxes(link);
                var mass = Field<TextBox>(form, "textBoxMass");
                int changes = 0;
                mass.TextChanged += delegate { changes++; };
                form.FillLinkPropertyBoxes(link);
                Assert.Equal(0, changes);
                link.Inertial.Mass.Value = 7.25;
                link.Visual.Origin.X = 8;
                form.FillLinkPropertyBoxes(link);
                Assert.Equal(1, changes);
                Assert.Equal("7.25", mass.Text);
                Assert.Equal("8", Field<TextBox>(form, "textBoxVisualOriginX").Text);
                Assert.Equal("0.125", Field<TextBox>(form, "textBoxIyxMirror").Text);
                mass.Text = "9.5";
                form.SaveLinkDataFromPropertyBoxes(link);
                form.FillLinkPropertyBoxes(link);
                Assert.Equal(9.5, link.Inertial.Mass.Value);
                Assert.Equal("9.5", mass.Text);
            }
        }

        [Fact]
        public void LinkBindingClearsFixedFrameAndRestoresPopulatedNode()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var populated = CreatePopulatedLink();
                form.FillLinkPropertyBoxes(populated);
                Control[] fields = Field<Control[]>(form, "linkBoxes");
                string[] expected = fields.Select(field => field.Text).ToArray();
                Assert.All(expected, value => Assert.False(string.IsNullOrEmpty(value)));

                form.FillLinkPropertyBoxes(new SW2URDF.URDF.Link { isFixedFrame = true });
                Assert.All(fields, field => Assert.Equal(string.Empty, field.Text));
                var frame = Field<ComboBox>(form, "comboBoxLinkCoordinateSystem");
                Assert.False(frame.Enabled);
                Assert.Empty(frame.Items.Cast<object>());
                Assert.Equal(string.Empty, Field<TextBox>(form, "textBoxIyxMirror").Text);

                form.FillLinkPropertyBoxes(populated);
                Assert.Equal(expected, fields.Select(field => field.Text).ToArray());
                Assert.True(frame.Enabled);
                Assert.Equal("0.125", Field<TextBox>(form, "textBoxIyxMirror").Text);
            }
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void LinkBindingClearsAbsentArraysAcrossNodeChanges(bool unsetXyz, bool unsetRpy)
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var populated = CreatePopulatedLink();
                var unset = new SW2URDF.URDF.Link();
                foreach (var origin in new[] { unset.Visual.Origin, unset.Inertial.Origin })
                {
                    origin.SetXYZ(unsetXyz ? null : new[] { 7.0, 8.0, 9.0 });
                    origin.SetRPY(unsetRpy ? null : new[] { 0.4, 0.5, 0.6 });
                }
                Field<SW2URDF.URDF.URDFAttribute>(unset.Visual.Material.Color, "RGBAAttribute").Value = null;
                form.FillLinkPropertyBoxes(populated);
                Control[] fields = Field<Control[]>(form, "linkBoxes");
                string[] expected = fields.Select(field => field.Text).ToArray();

                form.FillLinkPropertyBoxes(unset);
                foreach (string prefix in new[] { "textBoxVisualOrigin", "textBoxInertialOrigin" })
                {
                    Assert.Equal(unsetXyz ? new[] { "", "", "" } : new[] { "7", "8", "9" },
                        new[] { "X", "Y", "Z" }.Select(suffix => Field<TextBox>(form, prefix + suffix).Text));
                    Assert.Equal(unsetRpy ? new[] { "", "", "" } : new[] { "0.4", "0.5", "0.6" },
                        new[] { "Roll", "Pitch", "Yaw" }.Select(suffix => Field<TextBox>(form, prefix + suffix).Text));
                }
                foreach (string channel in new[] { "Red", "Green", "Blue", "Alpha" })
                {
                    Assert.Equal(string.Empty, Field<DomainUpDown>(form, "domainUpDown" + channel).Text);
                }
                Assert.Null(Field<SW2URDF.URDF.URDFAttribute>(unset.Visual.Material.Color, "RGBAAttribute").Value);
                Assert.Equal(string.Empty, Field<TextBox>(form, "modernMaterialIdTextBox").Text);

                form.FillLinkPropertyBoxes(populated);
                Assert.Equal(expected, fields.Select(field => field.Text).ToArray());
            }
        }

        private static SW2URDF.URDF.Link CreatePopulatedLink()
        {
            var link = new SW2URDF.URDF.Link();
            foreach (var origin in new[] { link.Visual.Origin, link.Inertial.Origin })
            {
                origin.SetXYZ(new[] { 1.0, 2.0, 3.0 });
                origin.SetRPY(new[] { 0.1, 0.2, 0.3 });
            }
            link.Inertial.Mass.Value = 2.5;
            link.Inertial.Inertia.Ixy = 0.125;
            link.Visual.Material.Color.SetColor(new[] { 0.1, 0.2, 0.3, 1.0 });
            return link;
        }

        [Fact]
        public void RefreshedCatalogReplacesLabelsAndPreservesUnavailableExplicitReferences()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var link = new SW2URDF.URDF.Link();
                link.FrameReference = CadFeatureReference.ExplicitRoot(
                    ReferenceGeometryKind.CoordinateSystem, new byte[] { 7 });
                var catalog = Field<ReferenceGeometryCatalog>(form.Exporter, "referenceGeometryCatalog");
                var entries = Field<List<ReferenceGeometryEntry>>(catalog, "entries");
                entries.Add(new ReferenceGeometryEntry(link.FrameReference, "Original", "part"));
                form.FillLinkPropertyBoxes(link);
                var combo = Field<ComboBox>(form, "comboBoxLinkCoordinateSystem");
                Assert.Equal("Original - part", combo.SelectedItem.ToString());
                entries.Clear();
                entries.Add(new ReferenceGeometryEntry(link.FrameReference.Clone(), "Renamed", "part"));
                form.FillLinkPropertyBoxes(link);
                Assert.Equal("Renamed - part", combo.SelectedItem.ToString());
                entries.Clear();
                form.FillLinkPropertyBoxes(link);
                var unavailable = Assert.IsType<CadFeatureReferenceChoice>(combo.SelectedItem);
                Assert.True(unavailable.Reference.Equals(link.FrameReference));
                Assert.Equal(ChineseUiText.Translate("Unavailable reference", "\u5f15\u7528\u4e0d\u53ef\u7528"),
                    unavailable.DisplayText);
            }
        }

        [Fact]
        public void JointBindingSuppressesClearEventsAndRestoresUserTypeEdits()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var link = new SW2URDF.URDF.Link();
                link.Joint.Type = "revolute";
                link.Joint.Name = "hinge";
                form.FillJointPropertyBoxes(link);
                var type = Field<ComboBox>(form, "comboBoxJointType");
                bool unguardedChange = false;
                type.TextChanged += delegate { unguardedChange |= !form.AutoUpdatingForm; };
                form.FillJointPropertyBoxes(link);
                Assert.False(unguardedChange);
                Assert.False(form.AutoUpdatingForm);
                type.Text = ChineseUiText.JointTypeDisplay("prismatic");
                Assert.True(unguardedChange);
                Assert.Equal("prismatic", Field<string>(form, "displayedJointType"));
            }
        }

        [Fact]
        public void HiddenMimicPageDoesNotRelayoutWhenExpandedStateIsUnchanged()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                Field<CheckBox>(form, "MimicCheckBox").Checked = true;
                var details = Field<TableLayoutPanel>(form, "modernMimicDetails");
                Assert.False(details.Visible);
                Invoke(form, "SynchronizeModernMimicLayout");
                int layouts = 0;
                details.Parent.Layout += delegate { layouts++; };
                for (int index = 0; index < 20; index++) Invoke(form, "SynchronizeModernMimicLayout");
                Assert.Equal(0, layouts);
                Field<CheckBox>(form, "MimicCheckBox").Checked = false;
                Assert.False(Field<bool?>(form, "modernMimicExpanded").Value);
            }
        }

        [Fact]
        public void FirstEditorLoadDefaultsAllMovingJointsAndClearedMotorLimitsStayEmpty()
        {
            using (AssemblyExportForm form = CreateForm())
            {
                var root = form.Exporter.URDFRobot.BaseLink;
                root.Name = "base_link";
                var shoulder = new SW2URDF.URDF.Link(root) { Name = "shoulder_link" };
                var slider = new SW2URDF.URDF.Link(shoulder) { Name = "slider_link" };
                root.Children.Add(shoulder);
                shoulder.Children.Add(slider);
                shoulder.Joint.Type = "continuous";
                shoulder.Joint.Name = "shoulder_joint";
                shoulder.Joint.Limit.Effort = 2.75;
                slider.Joint.Type = "prismatic";
                slider.Joint.Name = "slider_joint";
                slider.Joint.Limit.Velocity = 0.35;
                SetField(form, "BaseNode", new SW2URDF.URDF.LinkNode(root));
                SetField(form, "ActiveSWModel", new Mock<ModelDoc2>().Object);
                form.Exporter.ExportTargets = ExportTargetOptions.RecommendedDefaults("test_arm");

                // Exercise the real Load handler before reading either joint in the editor.
                Invoke(form, "AssemblyExportFormLoad", form, EventArgs.Empty);
                Assert.Equal(2.75, shoulder.Joint.Limit.Effort);
                Assert.Equal(1.0, shoulder.Joint.Limit.Velocity);
                Assert.Equal(1.0, slider.Joint.Limit.Effort);
                Assert.Equal(0.35, slider.Joint.Limit.Velocity);
                Assert.False(slider.Joint.Limit.HasPositionBounds());

                var effort = Field<TextBox>(form, "textBoxLimitEffort");
                var velocity = Field<TextBox>(form, "textBoxLimitVelocity");
                Assert.Equal(2.75, double.Parse(effort.Text, CultureInfo.InvariantCulture));
                Assert.Equal(1.0, double.Parse(velocity.Text, CultureInfo.InvariantCulture));
                effort.Clear();
                velocity.Clear();
                form.SaveJointDataFromPropertyBoxes(shoulder);
                form.FillJointPropertyBoxes(slider);
                form.FillJointPropertyBoxes(shoulder);
                Assert.Equal(string.Empty, effort.Text);
                Assert.Equal(string.Empty, velocity.Text);
                Assert.Contains("effort", shoulder.Joint.GetMissingRequiredFieldNames());
                Assert.Contains("velocity", shoulder.Joint.GetMissingRequiredFieldNames());
            }
        }

        private static AssemblyExportForm CreateForm()
        {
            var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true);
            var exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
            var catalog = (ReferenceGeometryCatalog)FormatterServices.GetUninitializedObject(
                typeof(ReferenceGeometryCatalog));
            SetField(catalog, "entries", new List<ReferenceGeometryEntry>());
            SetField(exporter, "referenceGeometryCatalog", catalog);
            exporter.URDFRobot = new SW2URDF.URDF.Robot();
            form.Exporter = exporter;
            SetField(form, "linkBoxes", LinkPropertyFieldNames.Select(name => Field<Control>(form, name)).ToArray());
            SetField(form, "jointBoxes", new Control[]
            {
                Field<ComboBox>(form, "comboBoxJointType"), Field<ComboBox>(form, "comboBoxAxis"),
                Field<TextBox>(form, "textBoxLimitLower"), Field<TextBox>(form, "textBoxLimitUpper")
            });
            return form;
        }

        private static T Field<T>(object target, string name)
        {
            return (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }

        private static void Invoke(object target, string name, params object[] arguments)
        {
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, arguments);
        }
    }

    [CollectionDefinition("WinForms layout", DisableParallelization = true)]
    public sealed class WinFormsLayoutCollection
    {
    }

    // WinForms TableLayout uses shared mutable size proxies across UI threads.
    [Collection("WinForms layout")]
    public class TestAssemblyExportLayout
    {
        [Fact]
        public void InitialDpiDialogUsesTheDesignBaselineBeforeItsFirstHandle()
        {
            RunDpiLayoutOnSta(() =>
            {
                using (var dialog = new OpenUsdSettingsDialog())
                {
                    int dpi = (int)dialog.CurrentAutoScaleDimensions.Width;
                    Assert.Equal(AutoScaleMode.Dpi, dialog.AutoScaleMode);
                    Assert.Equal(new Size(960 * dpi / 96, 720 * dpi / 96), dialog.ClientSize);
                    var root = (TableLayoutPanel)FindDescendant(dialog, "openUsdRoot");
                    Assert.Equal(18 * dpi / 96, root.Padding.Top);
                    AssertContainedIn(FindDescendant(dialog, "openUsdFooter"), root);
                }
            });
        }

        [Fact]
        public void AutoSizeCacheDiscardsHistoricalHeight()
        {
            RunDpiLayoutOnSta(() =>
            {
                using (var layout = new TableLayoutPanel
                {
                    AutoSize = true,
                    Dock = DockStyle.Top,
                    Size = new Size(400, 600),
                    ColumnCount = 1,
                    RowCount = 1
                })
                {
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    layout.Controls.Add(new TextBox { AutoSize = false, Height = 28, Dock = DockStyle.Top });
                    Size measured = ModernWinFormsTheme.GetStableAutoSizeLayoutSize(layout);
                    Assert.InRange(measured.Height, 28, 40);
                }
            });
        }

        [Fact]
        public void InitialDpiFieldRowsStayCompactAfterResizeAndTabCycles()
        {
            RunDpiLayoutOnSta(() =>
            {
                using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
                {
                    // Exercise the constructor's automatic DPI pass before any HWND or manual Scale.
                    // The standalone harness can supply 96/144/192 DPI before constructing controls.
                    int dpi = (int)form.CurrentAutoScaleDimensions.Width;
                    var identity = (TableLayoutPanel)FindDescendant(form, "modernJointIdentityCard");
                    var identityFields = (TableLayoutPanel)FindDescendant(form, "modernJointIdentityFields");
                    Assert.Equal(16 * dpi / 96, identity.Padding.Left);
                    Assert.Equal(76 * dpi / 96, (int)identityFields.ColumnStyles[0].Width);
                    form.MinimumSize = Size.Empty;
                    foreach (int width in new[] { 1120, 1040, 1344, 1120 })
                    {
                        form.ClientSize = new Size(width * dpi / 96, 700 * dpi / 96);
                        foreach (string pageName in new[] { "Joint", "Link", "Model", "Joint", "Link" })
                        {
                            ShowModernAssemblyPage(form, pageName);
                            if (pageName == "Model") continue;
                            var sections = GetControl<TabControl>(form,
                                pageName == "Joint" ? "modernJointSections" : "modernLinkSections");
                            for (int index = 0; index < sections.TabPages.Count; index++)
                            {
                                sections.SelectedIndex = index;
                                sections.PerformLayout();
                                TabPage page = sections.TabPages[index];
                                if (page.Name == "modernJointMimicPage") continue;
                                foreach (Control input in Descendants(page).Where(item =>
                                    item is TextBox || item is ComboBox || item is UpDownBase))
                                {
                                    Assert.InRange(input.Height, 1, 40 * dpi / 96);
                                    AssertControlBottomBorderStaysInside(input, input.Parent);
                                }
                                if (page.Name == "modernJointBasicsPage" ||
                                    page.Name == "modernJointConstraintsPage" ||
                                    page.Name == "modernLinkAppearancePage")
                                {
                                    foreach (Control input in Descendants(page).Where(item =>
                                        item is TextBox || item is ComboBox || item is UpDownBase))
                                    {
                                        AssertContainedIn(input, page);
                                    }
                                }
                            }
                        }
                    }
                }
            });
        }

        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(144)]
        [InlineData(192)]
        public void FooterMetricsDiscardLegacyWidthsAndAreIdempotent(int dpi)
        {
            using (var button = new Button { Text = "Previous", Width = 900, Height = 200 })
            {
                ModernWinFormsTheme.StyleSecondaryButton(button);
                ModernWinFormsTheme.SetFont(button, 9F * dpi / button.DeviceDpi, FontStyle.Regular);
                var margin = new Padding(0, 0, 8, 0);
                ModernWinFormsTheme.ApplyFooterButtonMetrics(button, 92, margin, dpi);
                Size expected = button.Size;
                Assert.InRange(button.Width, (int)Math.Round(92 * dpi / 96D),
                    (int)Math.Ceiling(120 * dpi / 96D));
                Assert.Equal((int)Math.Round(36 * dpi / 96D), button.Height);
                for (int pass = 0; pass < 20; pass++)
                {
                    ModernWinFormsTheme.ApplyFooterButtonMetrics(button, 92, margin, 192);
                    button.Size = new Size(1600, 400);
                    ModernWinFormsTheme.ApplyFooterButtonMetrics(button, 92, margin, dpi);
                    Assert.Equal(expected, button.Size);
                    Assert.Equal((int)Math.Round(8 * dpi / 96D), button.Margin.Right);
                    Assert.True(button.GetPreferredSize(Size.Empty).Width <= button.Width);
                }
            }
        }

        [Theory]
        [InlineData(96)]
        [InlineData(120)]
        [InlineData(144)]
        [InlineData(192)]
        public void ModelFooterKeepsEveryActionVisibleWithoutWidthAccumulation(int dpi)
        {
            RunDpiLayoutOnSta(() => VerifyModelFooterAtLogicalDpi(dpi));
        }

        private static void RunDpiLayoutOnSta(Action test)
        {
            Exception failure = null;
            CultureInfo culture = CultureInfo.CurrentCulture;
            CultureInfo uiCulture = CultureInfo.CurrentUICulture;
            var thread = new Thread(() =>
            {
                try
                {
                    Thread.CurrentThread.CurrentCulture = culture;
                    Thread.CurrentThread.CurrentUICulture = uiCulture;
                    // Fail the test instead of opening a hidden exception dialog.
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, true);
                    test();
                }
                catch (Exception error)
                {
                    failure = error;
                }
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)),
                "DPI layout did not finish within 60 seconds on its STA thread.");
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        [Theory]
        [InlineData("en-US", 96)]
        [InlineData("zh-CN", 96)]
        [InlineData("en-US", 144)]
        [InlineData("zh-CN", 144)]
        public void SimulationDialogBitmapFitsCommonIntentAndTargetTabs(string cultureName, int dpi)
        {
            RunDpiLayoutOnSta(() =>
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
                using (var dialog = new OpenUsdSettingsDialog())
                {
                    var joints = new[]
                    {
                        new OpenUsdJointDescriptor { Name = "shoulder_joint", Type = "revolute", EffortLimit = 40, VelocityLimit = 2 },
                        new OpenUsdJointDescriptor { Name = "elbow_joint", Type = "revolute", EffortLimit = 20, VelocityLimit = 3 },
                        new OpenUsdJointDescriptor { Name = "wheel_joint", Type = "continuous", EffortLimit = 8, VelocityLimit = 10 },
                        new OpenUsdJointDescriptor { Name = "slider_joint", Type = "prismatic", EffortLimit = 60, VelocityLimit = 0.5 },
                        new OpenUsdJointDescriptor { Name = "tool_mount", Type = "fixed" },
                        new OpenUsdJointDescriptor { Name = "finger_mimic", Type = "prismatic", IsMimic = true }
                    };
                    var usd = new UsdSimulationProfile { RobotType = "manipulator" };
                    var simulation = new SimulationProfile();
                    foreach (var joint in joints.Take(4))
                    {
                        simulation.JointDrives.Add(new JointDriveIntent { Joint = joint.Name, Mode = "position" });
                        usd.JointDrives.Add(new UsdJointDriveProfile { Joint = joint.Name, Mode = "position", Stiffness = 80, Damping = 4 });
                        simulation.Mjcf.JointDrives.Add(new MjcfJointDriveProfile { Joint = joint.Name, Stiffness = 25, Damping = 2, MaxForce = joint.EffortLimit });
                    }
                    dialog.LoadSettings(usd, joints, simulation);
                    // Owned WinForms rendering only; logical DPI scaling, not desktop automation.
                    dialog.Opacity = 0;
                    dialog.Show();
                    float factor = dpi / dialog.CurrentAutoScaleDimensions.Width;
                    Control[] controls = Descendants(dialog).ToArray();
                    Font[] fonts = controls.Select(control => control.Font).ToArray();
                    dialog.Scale(new SizeF(factor, factor));
                    for (int index = 0; index < controls.Length; index++)
                    {
                        ModernWinFormsTheme.SetFont(controls[index], fonts[index].Size * factor, fonts[index].Style);
                    }
                    dialog.ClientSize = new Size(960 * dpi / 96, 720 * dpi / 96);
                    Rectangle workingArea = new Rectangle(0, 0, 1920, 1040);
                    dialog.ConstrainToWorkingArea(workingArea);
                    var tabs = (TabControl)FindDescendant(dialog, "simulationTargetTabs");
                    var intent = (DataGridView)FindDescendant(dialog, "simulationJointIntentGrid");
                    var root = FindDescendant(dialog, "openUsdRoot");
                    var footer = FindDescendant(dialog, "openUsdFooter");
                    string output = SimulationPreviewDirectory();
                    System.IO.Directory.CreateDirectory(output);
                    for (int tab = 0; tab < tabs.TabCount; tab++)
                    {
                        tabs.SelectedIndex = tab;
                        dialog.PerformLayout();
                        Application.DoEvents();
                        var gains = (DataGridView)FindDescendant(dialog, tab == 0 ? "openUsdJointDriveGrid" : "mjcfJointDriveGrid");
                        using (var bitmap = new Bitmap(dialog.Width, dialog.Height))
                        {
                            bitmap.SetResolution(dpi, dpi);
                            dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
                            bitmap.Save(System.IO.Path.Combine(output, String.Format(CultureInfo.InvariantCulture,
                                "preview{0}-{1}-{2}.png", dpi * 100 / 96, cultureName, tab == 0 ? "openusd" : "mjcf")),
                                System.Drawing.Imaging.ImageFormat.Png);
                        }
                        Assert.True(workingArea.Contains(dialog.Bounds),
                            String.Format("Dialog {0} exceeds working area {1} at {2} DPI.", dialog.Bounds, workingArea, dpi));
                        AssertContainedIn(intent, root);
                        AssertContainedIn(tabs, root);
                        AssertContainedIn(footer, root);
                        AssertContainedIn(FindDescendant(dialog, "openUsdConfirmButton"), footer);
                        AssertContainedIn(FindDescendant(dialog, "openUsdCancelButton"), footer);
                        AssertContainedIn(gains, tabs.SelectedTab);
                        Assert.True(intent.Height >= intent.ColumnHeadersHeight + 4 * intent.RowTemplate.Height);
                        Assert.True(gains.Height >= gains.ColumnHeadersHeight + 4 * gains.RowTemplate.Height);
                        Assert.True(intent.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).Sum(column => column.Width) <= intent.ClientSize.Width);
                        Assert.True(gains.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible).Sum(column => column.Width) <= gains.ClientSize.Width);
                        Assert.False(BoundsRelativeTo(intent, root).IntersectsWith(BoundsRelativeTo(tabs, root)));
                        Assert.False(BoundsRelativeTo(tabs, root).IntersectsWith(BoundsRelativeTo(footer, root)));
                        foreach (Control control in Descendants(dialog).Where(control => control.Visible &&
                            (control is Label || control is Button || control is CheckBox)))
                        {
                            AssertContainedIn(control, control.Parent);
                            using (Graphics graphics = control.CreateGraphics())
                            {
                                // AutoSize controls account for their own rendering flags and checkbox glyph.
                                Size text = control is Label || control is CheckBox ? control.GetPreferredSize(Size.Empty) :
                                    TextRenderer.MeasureText(graphics, control.Text, control.Font,
                                        new Size(control.ClientSize.Width - control.Padding.Horizontal, Int32.MaxValue),
                                        TextFormatFlags.WordBreak);
                                Assert.True(text.Width + control.Padding.Horizontal <= control.ClientSize.Width &&
                                    text.Height + control.Padding.Vertical <= control.ClientSize.Height,
                                    String.Format("Text clipped in {0}: '{1}', measured={2}, client={3}.",
                                        control.Name, control.Text, text, control.ClientSize));
                            }
                        }
                        AssertSimulationGridContentFits(intent);
                        AssertSimulationGridContentFits(gains);
                    }
                    dialog.Close();
                }
            });
        }

        private static void AssertSimulationGridContentFits(DataGridView grid)
        {
            using (Graphics graphics = grid.CreateGraphics())
            {
                foreach (DataGridViewColumn column in grid.Columns.Cast<DataGridViewColumn>().Where(column => column.Visible))
                {
                    Size header = TextRenderer.MeasureText(graphics, column.HeaderText, grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font);
                    Assert.True(header.Width + 4 <= column.Width && header.Height + 4 <= grid.ColumnHeadersHeight,
                        String.Format("Header clipped in {0}.{1}: text={2}, column={3}x{4}.",
                            grid.Name, column.Name, header, column.Width, grid.ColumnHeadersHeight));
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        DataGridViewCell cell = row.Cells[column.Index];
                        Size text = TextRenderer.MeasureText(graphics, Convert.ToString(cell.FormattedValue), cell.InheritedStyle.Font);
                        int dropDownWidth = cell is DataGridViewComboBoxCell ? SystemInformation.VerticalScrollBarWidth : 0;
                        Assert.True(text.Width + dropDownWidth + 4 <= column.Width && text.Height + 4 <= row.Height,
                            String.Format("Cell clipped in {0}.{1}, row {2}: text={3}, cell={4}x{5}.",
                                grid.Name, column.Name, row.Index, text, column.Width, row.Height));
                    }
                }
            }
            int firstRow = grid.FirstDisplayedScrollingRowIndex;
            grid.FirstDisplayedScrollingRowIndex = grid.RowCount - 1;
            Application.DoEvents();
            Rectangle lastRow = grid.GetRowDisplayRectangle(grid.RowCount - 1, false);
            Assert.True(lastRow.Top >= grid.ColumnHeadersHeight && lastRow.Bottom <= grid.ClientSize.Height,
                String.Format("Last row is not fully reachable in {0}: row={1}, client={2}.",
                    grid.Name, lastRow, grid.ClientRectangle));
            grid.FirstDisplayedScrollingRowIndex = firstRow;
        }

        private static string SimulationPreviewDirectory(
            [System.Runtime.CompilerServices.CallerFilePath] string sourceFile = null)
        {
            // The test runner shadow-copies assemblies outside the checkout.
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(sourceFile), "..", "..", ".codex-build", "simulation-ui-acceptance"));
        }

        private static void VerifyModelFooterAtLogicalDpi(int dpi)
        {
            // This is a logical-DPI test, not a native monitor transition.
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                // Show real HWNDs without running the SolidWorks-dependent Load handler.
                form.Load -= (EventHandler)Delegate.CreateDelegate(typeof(EventHandler), form,
                    "AssemblyExportFormLoad");
                form.ShowInTaskbar = false;
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-32000, -32000);
                form.Show();
                float factor = dpi / form.CurrentAutoScaleDimensions.Width;
                form.Scale(new SizeF(factor, factor));
                form.MinimumSize = Size.Empty;
                string[] names = { "modernModelCancelButton", "modernModelPreviousButton",
                    "modernUsdSettingsButton", "buttonLinksExportUrdfOnly", "buttonLinksFinish" };
                int[] minima = { 92, 92, 140, 150, 176 };
                var buttons = names.Select(name => GetControl<Button>(form, name)).ToArray();
                foreach (Button button in buttons)
                    ModernWinFormsTheme.SetFont(button, 9F * factor, FontStyle.Regular);
                InvokePrivate(form, "RefreshModernFooterMetrics", dpi);
                Size[] sizes = buttons.Select(button => button.Size).ToArray();
                for (int cycle = 0; cycle < 6; cycle++)
                {
                    form.ClientSize = new Size((cycle % 2 == 0 ? 1040 : 1120) * dpi / 96,
                        700 * dpi / 96);
                    foreach (string page in new[] { "Joint", "Link", "Model" })
                    {
                        ShowModernAssemblyPage(form, page);
                        string footerName = page == "Joint" ? "modernJointFooter" :
                            page == "Link" ? "modernLinkFooter" : "modernModelFooter";
                        Control pageFooter = GetControl<Control>(form, footerName);
                        if (page == "Link")
                        {
                            var actions = GetControl<FlowLayoutPanel>(form, "inertialEditingActions");
                            var calibrate = GetControl<CheckBox>(form, "checkBoxCalibrateInertia");
                            var reset = GetControl<Button>(form, "buttonResetInertia");
                            Assert.True(actions.AutoSize);
                            Assert.True(actions.WrapContents);
                            Assert.Equal(FlatStyle.Flat, reset.FlatStyle);
                            AssertContainedIn(actions, actions.Parent);
                            AssertContainedIn(calibrate, actions);
                            AssertContainedIn(reset, actions);
                            Assert.False(calibrate.Bounds.IntersectsWith(reset.Bounds));
                            Assert.True(TextRenderer.MeasureText(reset.Text, reset.Font).Width +
                                reset.Padding.Horizontal <= reset.Width);
                        }
                        foreach (Button action in Descendants(pageFooter).OfType<Button>())
                        {
                            Assert.True(action.Visible, action.Name);
                            AssertContainedIn(action, pageFooter);
                            AssertContainedIn(action, action.Parent);
                            Assert.True(action.GetPreferredSize(Size.Empty).Width <= action.Width);
                        }
                    }
                    InvokePrivate(form, "RefreshModernFooterMetrics", dpi);
                    InvokePrivate(form, "RefreshModernInputMetrics", dpi);
                    form.PerformLayout();
                    Control footer = GetControl<Control>(form, "modernModelFooter");
                    footer.PerformLayout();
                    for (int index = 0; index < buttons.Length; index++)
                    {
                        Button button = buttons[index];
                        Assert.True(button.Visible, button.Name);
                        Assert.Equal(sizes[index], button.Size);
                        Size text = TextRenderer.MeasureText(button.Text, button.Font);
                        int minimum = (int)Math.Round(minima[index] * dpi / 96D);
                        Size content = MeasureFreshFooterButton(button);
                        Assert.Equal(new Size(Math.Max(minimum, content.Width),
                            Math.Max((int)Math.Round(36 * dpi / 96D), content.Height)), button.Size);
                        Assert.True(text.Width + button.Padding.Horizontal <= button.Width);
                        Assert.True(text.Height + button.Padding.Vertical <= button.Height);
                        AssertContainedIn(button, footer);
                        AssertContainedIn(button, button.Parent);
                        if (index > 0) Assert.True(buttons[index - 1].Right <= button.Left);
                    }
                    var input = GetControl<TextBox>(form, "textBoxRosPackageName");
                    Assert.Equal(Math.Max((int)Math.Round(28 * dpi / 96D), input.PreferredHeight),
                        input.Height);
                }
            }
        }

        [Fact]
        public void InfoBannerRepaintsItsWholeSurfaceWhenResized()
        {
            using (var banner = new ModernInfoPanel())
            {
                MethodInfo getStyle = typeof(Control).GetMethod("GetStyle",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.True((bool)getStyle.Invoke(banner, new object[] { ControlStyles.ResizeRedraw }));
                Assert.True((bool)getStyle.Invoke(banner, new object[] { ControlStyles.OptimizedDoubleBuffer }));
                banner.BackColor = ModernWinFormsTheme.AccentTint;
                banner.Paint += ModernWinFormsTheme.DrawCardBorder;
                banner.Size = new Size(500, 54);
                Assert.NotEqual(IntPtr.Zero, banner.Handle);
                Rectangle invalidated = Rectangle.Empty;
                banner.Invalidated += (sender, args) => invalidated = args.InvalidRect;
                banner.Width = 700;
                Assert.True(invalidated.Contains(banner.ClientRectangle));
                using (var bitmap = new Bitmap(700, 54))
                {
                    banner.DrawToBitmap(bitmap, banner.ClientRectangle);
                    Assert.Equal(banner.BackColor.ToArgb(), bitmap.GetPixel(499, 27).ToArgb());
                    Assert.NotEqual(banner.BackColor.ToArgb(), bitmap.GetPixel(699, 27).ToArgb());
                }
            }
        }

        private static Size MeasureFreshFooterButton(Button source)
        {
            // A separate control has no legacy bounds or cached minimum size.
            using (var measure = new Button
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = source.FlatStyle,
                Font = source.Font,
                Padding = source.Padding,
                Text = source.Text,
                UseCompatibleTextRendering = source.UseCompatibleTextRendering
            })
            {
                measure.FlatAppearance.BorderSize = source.FlatAppearance.BorderSize;
                return measure.GetPreferredSize(Size.Empty);
            }
        }

        [Theory]
        [InlineData("", "请选择 Joint 类型（必填）", "Select joint type (required)")]
        [InlineData(
            "Automatically Detect",
            "Automatically Detect / 尝试从 SolidWorks Mate 识别（仅原生可动装配）",
            "Try SolidWorks Mate detection (native movable assemblies only)")]
        [InlineData("revolute", "revolute / 有限角度转动", "revolute")]
        [InlineData("continuous", "continuous / 无约束连续转动", "continuous")]
        [InlineData("prismatic", "prismatic / 直线滑动", "prismatic")]
        [InlineData("fixed", "fixed / 固定连接", "fixed")]
        [InlineData("floating", "floating / 六自由度运动", "floating")]
        [InlineData("planar", "planar / 平面运动", "planar")]
        public void TestChineseJointTypeDisplayRoundTripsToUrdfValue(
            string jointType,
            string chineseDisplay,
            string englishDisplay)
        {
            Assert.Equal(chineseDisplay, ChineseUiText.JointTypeDisplay(jointType, true));
            Assert.Equal(englishDisplay, ChineseUiText.JointTypeDisplay(jointType, false));
            Assert.Equal(jointType, ChineseUiText.JointTypeValue(chineseDisplay));
            Assert.Equal(jointType, ChineseUiText.JointTypeValue(englishDisplay));
        }

        [Fact]
        public void TestUnknownJointTypeDisplayIsPreserved()
        {
            Assert.Equal("custom", ChineseUiText.JointTypeDisplay("custom", true));
            Assert.Equal("custom", ChineseUiText.JointTypeValue("custom"));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestExportCapturePreservesMetadataAndOnlySwitchesLightweightTargets(bool exportMeshes)
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                GetControl<CheckBox>(form, "modernRos1CheckBox").Checked = false;
                GetControl<CheckBox>(form, "modernRos2CheckBox").Checked = false;
                GetControl<CheckBox>(form, "modernUsdAssetCheckBox").Checked = true;
                GetControl<CheckBox>(form, "modernMjcfAssetCheckBox").Checked = true;
                GetControl<TextBox>(form, "modernPackageVersionTextBox").Text = " 2.3.4 ";
                GetControl<TextBox>(form, "modernPackageDescriptionTextBox").Text = " Custom model ";
                GetControl<TextBox>(form, "modernMaintainerNameTextBox").Text = " Maintainer ";
                GetControl<TextBox>(form, "modernMaintainerEmailTextBox").Text = " owner@example.com ";
                GetControl<ComboBox>(form, "modernModelLicenseComboBox").Text = "MIT";
                GetControl<TextBox>(form, "modernModelAuthorTextBox").Text = " Model author ";

                var options = form.CaptureExportTargetOptionsForExport(exportMeshes);
                Assert.Equal(exportMeshes, options.UseV2Pipeline);
                Assert.Equal(!exportMeshes, options.ExportRos1Legacy);
                Assert.Equal(!exportMeshes, options.ExportRos2);
                Assert.Equal(exportMeshes, options.ExportUsdAsset);
                Assert.Equal(exportMeshes, options.ExportMjcfAsset);
                Assert.Equal("2.3.4", options.PackageVersion);
                Assert.Equal("Custom model", options.Description);
                Assert.Equal("Maintainer", options.MaintainerName);
                Assert.Equal("owner@example.com", options.MaintainerEmail);
                Assert.Equal("MIT", options.ModelLicense);
                Assert.Equal("Model author", options.ModelAuthor);
                var unchanged = form.CaptureExportTargetOptionsForExport(true);
                Assert.True(unchanged.UseV2Pipeline);
                Assert.False(unchanged.ExportRos1Legacy);
                Assert.False(unchanged.ExportRos2);
                Assert.True(unchanged.ExportUsdAsset);
                Assert.True(unchanged.ExportMjcfAsset);
                Assert.NotSame(options, unchanged);
            }
        }

        [Fact]
        public void TestFourExportTargetsAreExplicitAndCapturedWithoutLegacyProfiles()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                CheckBox ros1 = GetControl<CheckBox>(form, "modernRos1CheckBox");
                CheckBox ros2 = GetControl<CheckBox>(form, "modernRos2CheckBox");
                CheckBox usd = GetControl<CheckBox>(form, "modernUsdAssetCheckBox");
                CheckBox mjcf = GetControl<CheckBox>(form, "modernMjcfAssetCheckBox");
                Button usdSettings = GetControl<Button>(form, "modernUsdSettingsButton");
                Control targetRow = GetControl<Control>(form, "modernExportTargetRow");
                Control modelFooter = GetControl<Control>(form, "modernModelFooter");
                TableLayoutPanel footerLayout = GetControl<TableLayoutPanel>(
                    form,
                    "modernModelFooterLayout");
                Button previous = GetControl<Button>(form, "modernModelPreviousButton");
                Button urdfOnly = GetControl<Button>(form, "buttonLinksExportUrdfOnly");
                Button finish = GetControl<Button>(form, "buttonLinksFinish");
                Assert.Equal(
                    ChineseUiText.Translate("ROS 1 package", "ROS 1 功能包"),
                    ros1.Text);
                Assert.Equal(
                    ChineseUiText.Translate("ROS 2 package", "ROS 2 功能包"),
                    ros2.Text);
                Assert.Equal(
                    ChineseUiText.Translate(
                        "OpenUSD robot asset",
                        "OpenUSD 机器人资产"),
                    usd.Text);
                Assert.Equal(
                    ChineseUiText.Translate("MuJoCo MJCF asset", "MuJoCo MJCF 资产"),
                    mjcf.Text);
                Assert.Equal(
                    ChineseUiText.Translate("Simulation settings...", "仿真设置..."),
                    usdSettings.Text);
                Assert.Same(targetRow, ros1.Parent);
                Assert.Same(targetRow, ros2.Parent);
                Assert.Same(targetRow, usd.Parent);
                Assert.Same(targetRow, mjcf.Parent);
                Assert.Same(footerLayout, usdSettings.Parent);
                Assert.True(IsDescendantOf(usdSettings, modelFooter));
                Assert.Equal(ros1.Margin.Top, ros2.Margin.Top);
                Assert.Equal(ros1.Margin.Top, usd.Margin.Top);
                Assert.Equal(ros1.Margin.Top, mjcf.Margin.Top);
                form.PerformLayout();
                targetRow.PerformLayout();
                Assert.Equal(ros1.Top, ros2.Top);
                Assert.Equal(ros1.Top, usd.Top);
                Assert.Equal(ros1.Top, mjcf.Top);
                Assert.Equal(2, footerLayout.GetPositionFromControl(previous).Column);
                Assert.Equal(3, footerLayout.GetPositionFromControl(usdSettings).Column);
                Assert.Equal(4, footerLayout.GetPositionFromControl(urdfOnly).Column);
                Assert.Equal(5, footerLayout.GetPositionFromControl(finish).Column);
                Assert.Null(FindDescendant(form, "modernExportTargetActions"));
                Assert.Null(FindDescendant(form, "modernRos2PairComboBox"));
                Assert.Null(FindDescendant(form, "modernRos2ControlProfileButton"));
                Assert.Null(FindDescendant(form, "modernIsaacLabProfileButton"));
                Assert.Null(FindDescendant(form, "modernUsdProfilePage"));
                Assert.True(ros1.Checked);
                Assert.True(ros2.Checked);
                Assert.True(usd.Checked);
                Assert.True(mjcf.Checked);
                Assert.True(usdSettings.Enabled);

                ros1.Checked = false;
                ros2.Checked = true;
                usd.Checked = true;
                mjcf.Checked = true;
                Assert.True(usdSettings.Enabled);
                MethodInfo capture = typeof(AssemblyExportForm).GetMethod(
                    "CaptureExportTargetOptions",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(capture);
                ExportTargetOptions options = (ExportTargetOptions)capture.Invoke(form, null);
                Assert.False(ReadBooleanProperty(options, "ExportRos1Legacy"));
                Assert.True(ReadBooleanProperty(options, "ExportRos2"));
                AssertOptionalBooleanProperty(options, "ExportUsdAsset", true);
                AssertOptionalBooleanProperty(options, "ExportMjcfAsset", true);
                Assert.True(GetControl<RadioButton>(form, "radioButtonStl").Checked);
                Assert.False(GetControl<RadioButton>(form, "radioButton3dxml").Enabled);

                usd.Checked = false;
                mjcf.Checked = false;
                Assert.False(usdSettings.Enabled);
                Assert.True(GetControl<RadioButton>(form, "radioButton3dxml").Enabled);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestInitializingFreshTargetsKeepsAllFourDefaultsEnabled()
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                form.Exporter.RosPackageName = "rover_description";
                InvokePrivate(form, "InitializeExportTargetControls");
                Assert.All(GetExportTargetCheckBoxes(form), target => Assert.True(target.Checked));
                Assert.True(GetControl<Button>(form, "modernUsdSettingsButton").Enabled);
                Assert.True(GetControl<RadioButton>(form, "radioButtonStl").Checked);
                Assert.False(GetControl<RadioButton>(form, "radioButton3dxml").Enabled);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        [InlineData(10)]
        [InlineData(15)]
        public void TestInitializingTargetsPreservesExistingExplicitChoices(int mask)
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                var existing = new ExportTargetOptions
                {
                    UseV2Pipeline = true,
                    ExportRos1Legacy = (mask & 1) != 0,
                    ExportRos2 = (mask & 2) != 0,
                    ExportUsdAsset = (mask & 4) != 0,
                    ExportMjcfAsset = (mask & 8) != 0,
                    Description = "Saved description"
                };
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                form.Exporter.RosPackageName = "rover_description";
                form.Exporter.ExportTargets = existing;
                InvokePrivate(form, "InitializeExportTargetControls");
                InvokePrivate(form, "InitializeExportTargetControls");
                CheckBox[] targets = GetExportTargetCheckBoxes(form);
                for (int index = 0; index < targets.Length; index++)
                {
                    Assert.Equal((mask & (1 << index)) != 0, targets[index].Checked);
                }
                Assert.Same(existing, form.Exporter.ExportTargets);
                Assert.Equal("Saved description", GetControl<TextBox>(form, "modernPackageDescriptionTextBox").Text);
                Assert.Equal((mask & 12) != 0, GetControl<Button>(form, "modernUsdSettingsButton").Enabled);
                Assert.Equal((mask & 12) == 0, GetControl<RadioButton>(form, "radioButton3dxml").Enabled);
                var captured = (ExportTargetOptions)InvokePrivate(form, "CaptureExportTargetOptions");
                Assert.Equal(existing.ExportRos1Legacy, captured.ExportRos1Legacy);
                Assert.Equal(existing.ExportRos2, captured.ExportRos2);
                Assert.Equal(existing.ExportUsdAsset, captured.ExportUsdAsset);
                Assert.Equal(existing.ExportMjcfAsset, captured.ExportMjcfAsset);
            }
        }

        [Theory]
        [InlineData(1120, 700)]
        [InlineData(1344, 812)]
        public void TestTargetTogglesOnlyUpdateLocalControlsAndKeepCachedLayout(int width, int height)
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                form.Exporter.PackageName = "Robot Model";
                form.ClientSize = new Size(width, height);
                GetControl<TextBox>(form, "textBoxRosPackageName").Text = "rover_description";
                Control[] roots = new[]
                {
                    GetControl<Control>(form, "modernModelRoot"),
                    GetControl<Control>(form, "modernJointRoot"),
                    GetControl<Control>(form, "panelLinkProperties"),
                    GetControl<Control>(form, "modernModelFooter")
                };
                foreach (Control root in roots) Assert.NotEqual(IntPtr.Zero, root.Handle);
                InvokePrivate(form, "PrimeModernPageLayouts");
                ShowModernAssemblyPage(form, "Model");
                var hint = GetControl<Label>(form, "labelRosPackageNameHint");
                Assert.NotEqual(IntPtr.Zero, hint.Handle);
                var tooltip = GetPrivateField<ToolTip>(form, "packagePathToolTip");
                var settings = GetControl<Button>(form, "modernUsdSettingsButton");
                var stl = GetControl<RadioButton>(form, "radioButtonStl");
                var xml = GetControl<RadioButton>(form, "radioButton3dxml");
                CheckBox[] targets = GetExportTargetCheckBoxes(form);
                Control[] controls = Descendants(form).ToArray();
                Font[] fonts = controls.Select(control => control.Font).ToArray();
                Rectangle[] bounds = roots.Select(root => root.Bounds).ToArray();
                Rectangle hintBounds = hint.Bounds;
                int initialLayouts = (int)GetPrivateField<object>(form, "modernModelExplicitLayoutCount");
                var frozen = GetPrivateField<List<TableLayoutPanel>>(form, "modernModelFrozenLayouts").ToArray();
                Assert.NotEmpty(frozen);
                int rootLayouts = 0;
                int rootInvalidations = 0;
                int autoSizeChanges = 0;
                foreach (Control root in roots)
                {
                    root.Layout += delegate { rootLayouts++; };
                    root.Invalidated += delegate { rootInvalidations++; };
                }
                foreach (TableLayoutPanel layout in frozen)
                {
                    layout.AutoSizeChanged += delegate { autoSizeChanges++; };
                }
                string[] paths =
                {
                    "ROS1/rover_description", "ROS2/rover_description",
                    "USD/rover_description", "MuJoCo/rover_description"
                };
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    for (int mask = 0; mask < 16; mask++)
                    {
                        for (int index = 0; index < targets.Length; index++)
                        {
                            targets[index].Checked = (mask & (1 << index)) != 0;
                        }
                        string expected = mask == 0
                            ? ChineseUiText.Translate("No target selected", "\u672a\u9009\u62e9\u8f93\u51fa\u76ee\u6807")
                            : string.Join(" | ", paths.Where((path, index) => (mask & (1 << index)) != 0));
                        Assert.Equal(expected, hint.Text);
                        Assert.Equal(mask == 0
                            ? ChineseUiText.Translate("Select an output target to see its destination.",
                                "\u8bf7\u9009\u62e9\u8f93\u51fa\u76ee\u6807\u4ee5\u67e5\u770b\u5bf9\u5e94\u76ee\u5f55\u3002")
                            : expected, tooltip.GetToolTip(hint));
                        Assert.Equal((mask & 12) != 0, settings.Enabled);
                        Assert.Equal((mask & 12) == 0, xml.Enabled);
                        if ((mask & 12) != 0) Assert.True(stl.Checked);
                        else xml.Checked = true;
                    }
                }
                Assert.Equal(0, rootLayouts);
                Assert.Equal(0, rootInvalidations);
                Assert.Equal(0, autoSizeChanges);
                Assert.Equal(initialLayouts, (int)GetPrivateField<object>(form, "modernModelExplicitLayoutCount"));
                Assert.Equal(frozen, GetPrivateField<List<TableLayoutPanel>>(form, "modernModelFrozenLayouts"));
                Assert.All(frozen, layout => Assert.False(layout.AutoSize));
                Assert.Equal(controls, Descendants(form).ToArray());
                for (int index = 0; index < controls.Length; index++) Assert.Same(fonts[index], controls[index].Font);
                Assert.Equal(bounds, roots.Select(root => root.Bounds).ToArray());
                Assert.Equal(hintBounds, hint.Bounds);
            }
        }

        private static CheckBox[] GetExportTargetCheckBoxes(AssemblyExportForm form)
        {
            return new[] { "modernRos1CheckBox", "modernRos2CheckBox", "modernUsdAssetCheckBox", "modernMjcfAssetCheckBox" }
                .Select(name => GetControl<CheckBox>(form, name)).ToArray();
        }

        [Fact]
        public void TestAssemblyMaterialIdIsReadOnlyAndGeneratedOnlyFromRgba()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                ComboBox legacyMaterials = GetControl<ComboBox>(form, "comboBoxMaterials");
                TextBox materialId = GetControl<TextBox>(form, "modernMaterialIdTextBox");
                Label materialLabel = GetControl<Label>(form, "label28");
                DomainUpDown red = GetControl<DomainUpDown>(form, "domainUpDownRed");
                DomainUpDown green = GetControl<DomainUpDown>(form, "domainUpDownGreen");
                DomainUpDown blue = GetControl<DomainUpDown>(form, "domainUpDownBlue");
                DomainUpDown alpha = GetControl<DomainUpDown>(form, "domainUpDownAlpha");

                red.Text = "0.05";
                green.Text = "0.6";
                blue.Text = "0.1";
                alpha.Text = "1";

                Assert.Null(typeof(AssemblyExportForm).GetField(
                    "textBoxTexture",
                    BindingFlags.Instance | BindingFlags.NonPublic));
                Assert.Null(typeof(AssemblyExportForm).GetField(
                    "buttonTextureBrowse",
                    BindingFlags.Instance | BindingFlags.NonPublic));
                Assert.False(legacyMaterials.Visible);
                Assert.Empty(legacyMaterials.Items.Cast<object>().Where(
                    item => !String.Equals(item.ToString(), materialId.Text, StringComparison.Ordinal)));
                Assert.True(materialId.ReadOnly);
                Assert.Matches(
                    "^material_0d991aff_[0-9a-f]{12}$",
                    materialId.Text);
                Assert.True(materialLabel.Bottom <= materialId.Top);

                string firstMaterialId = materialId.Text;
                red.Text = "0.0501";
                Assert.NotEqual(firstMaterialId, materialId.Text);
                Assert.Matches(
                    "^material_0d991aff_[0-9a-f]{12}$",
                    materialId.Text);

                red.Text = "1.1";
                Assert.Equal(String.Empty, materialId.Text);

                red.Text = "0.05";
                alpha.Text = "0.5";
                Assert.Matches(
                    "^material_0d991a80_[0-9a-f]{12}$",
                    materialId.Text);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestPartMaterialPresetUpdatesRgbaWithoutTextureEditor()
        {
            PartExportForm form = (PartExportForm)
                Activator.CreateInstance(typeof(PartExportForm), true);

            try
            {
                ComboBox materials = GetPrivateControl<ComboBox>(
                    form,
                    typeof(PartExportForm),
                    "comboBox_materials");
                materials.Text = "blue";

                MethodInfo applyPreset = typeof(PartExportForm).GetMethod(
                    "MaterialPresetSelectionChangeCommitted",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(applyPreset);
                applyPreset.Invoke(form, new object[] { materials, EventArgs.Empty });

                Assert.Null(typeof(PartExportForm).GetField(
                    "textBox_texture",
                    BindingFlags.Instance | BindingFlags.NonPublic));
                Assert.Null(typeof(PartExportForm).GetField(
                    "button_texturebrowse",
                    BindingFlags.Instance | BindingFlags.NonPublic));
                Assert.Equal("0.05", GetPrivateControl<DomainUpDown>(
                    form, typeof(PartExportForm), "domainUpDown_red").Text);
                Assert.Equal("0.2", GetPrivateControl<DomainUpDown>(
                    form, typeof(PartExportForm), "domainUpDown_green").Text);
                Assert.Equal("0.8", GetPrivateControl<DomainUpDown>(
                    form, typeof(PartExportForm), "domainUpDown_blue").Text);
                Assert.Equal("1", GetPrivateControl<DomainUpDown>(
                    form, typeof(PartExportForm), "domainUpDown_alpha").Text);

                GroupBox visual = GetPrivateControl<GroupBox>(
                    form, typeof(PartExportForm), "groupBox2");
                GroupBox collision = GetPrivateControl<GroupBox>(
                    form, typeof(PartExportForm), "groupBox3");
                Button finish = GetPrivateControl<Button>(
                    form, typeof(PartExportForm), "button_finish");
                Label materialIdLabel = GetPrivateControl<Label>(
                    form, typeof(PartExportForm), "label28");
                Assert.True(materialIdLabel.Bottom <= materials.Top);
                Assert.True(visual.Bottom < collision.Top);
                Assert.True(
                    collision.Bottom < finish.Top,
                    String.Format(
                        CultureInfo.InvariantCulture,
                        "Collision bottom {0} must remain above finish top {1}.",
                        collision.Bottom,
                        finish.Top));

                AssertInputBordersStayInside(GetPrivateControl<GroupBox>(
                    form, typeof(PartExportForm), "groupBox1"));
                AssertInputBordersStayInside(visual);
                AssertInputBordersStayInside(collision);

                TextBox saveAs = GetPrivateControl<TextBox>(
                    form, typeof(PartExportForm), "textBox_save_as");
                AssertControlBottomBorderStaysInside(saveAs, form);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestAutomaticLinkColorButtonIsAvailableWithoutCoveringColorControls()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                TabControl sections = GetControl<TabControl>(form, "modernLinkSections");
                sections.SelectedIndex = 2;
                sections.PerformLayout();
                Panel appearance = GetControl<Panel>(form, "modernAppearancePanel");
                appearance.PerformLayout();
                Button automaticColors = GetControl<Button>(
                    form,
                    "buttonAutomaticLinkColors");
                Button pickColor = GetControl<Button>(form, "buttonMaterialColorPick");
                DomainUpDown alpha = GetControl<DomainUpDown>(form, "domainUpDownAlpha");
                Label meshReduction = GetControl<Label>(form, "labelMeshReduction");

                Assert.True(IsDescendantOf(automaticColors, appearance));
                Assert.True(automaticColors.Enabled);
                Assert.False(BoundsRelativeTo(automaticColors, appearance).IntersectsWith(
                    BoundsRelativeTo(pickColor, appearance)));
                Assert.False(BoundsRelativeTo(automaticColors, appearance).IntersectsWith(
                    BoundsRelativeTo(alpha, appearance)));
                Assert.False(IsDescendantOf(meshReduction, appearance));
                Assert.True(BoundsRelativeTo(
                    automaticColors,
                    appearance).Right <= appearance.ClientSize.Width);
                Assert.False(String.IsNullOrWhiteSpace(automaticColors.Text));
                Assert.True(automaticColors.Width >= TextRenderer.MeasureText(
                    automaticColors.Text,
                    automaticColors.Font).Width + 8);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernLayoutParticipatesInDpiScaling()
        {
            float[] scaleFactors = new float[] { 1.25F, 1.5F, 2F };
            foreach (float scaleFactor in scaleFactors)
            {
                AssemblyExportForm form = (AssemblyExportForm)
                    Activator.CreateInstance(typeof(AssemblyExportForm), true);

                try
                {
                    Assert.Equal(AutoScaleMode.Dpi, form.AutoScaleMode);
                    Panel jointRoot = GetControl<Panel>(form, "modernJointRoot");
                    Panel linkRoot = GetControl<Panel>(form, "panelLinkProperties");
                    Panel jointContent = GetControl<Panel>(form, "modernJointContentPanel");
                    Panel linkContent = GetControl<Panel>(form, "modernLinkContentPanel");
                    TableLayoutPanel jointBody = GetControl<TableLayoutPanel>(
                        form,
                        "modernJointBody");
                    Control jointHeader = GetControl<Control>(form, "modernJointHeader");
                    Button next = GetControl<Button>(form, "buttonJointNext");
                    Button finish = GetControl<Button>(form, "buttonLinksFinish");
                    TableLayoutPanel jointIdentityAndReference =
                        GetControl<TableLayoutPanel>(
                            form,
                            "modernJointIdentityAndReferenceGrid");
                    Control jointIdentity = GetControl<Control>(
                        form,
                        "modernJointIdentityCard");
                    Control referenceGeometry = GetControl<Control>(
                        form,
                        "modernReferenceGeometryCard");
                    int originalBodyPadding = jointBody.Padding.Left;
                    int originalHeaderPadding = jointHeader.Padding.Left;
                    float originalTreeColumnWidth = jointBody.ColumnStyles[0].Width;
                    Size originalButtonSize = next.Size;
                    Size originalFinishSize = finish.Size;

                    Assert.Equal(DockStyle.Fill, jointRoot.Dock);
                    Assert.False(linkRoot.AutoScroll);
                    Assert.False(jointContent.AutoScroll);
                    Assert.False(linkContent.AutoScroll);
                    Assert.Equal(
                        DockStyle.Fill,
                        GetControl<TreeView>(form, "treeViewJointTree").Dock);

                    form.Scale(new SizeF(scaleFactor, scaleFactor));
                    form.PerformLayout();

                    Assert.True(jointBody.Padding.Left > originalBodyPadding);
                    Assert.True(jointHeader.Padding.Left > originalHeaderPadding);
                    Assert.True(
                        jointBody.ColumnStyles[0].Width > originalTreeColumnWidth);
                    Assert.True(next.Width > originalButtonSize.Width);
                    Assert.True(next.Height > originalButtonSize.Height);
                    Assert.True(finish.Width > originalFinishSize.Width);
                    Assert.True(finish.Height > originalFinishSize.Height);
                    Assert.Equal(
                        DockStyle.Fill,
                        GetControl<TreeView>(form, "treeViewJointTree").Dock);
                    Assert.Equal(
                        DockStyle.Fill,
                        GetControl<TreeView>(form, "treeViewLinkProperties").Dock);
                    AssertContainedIn(
                        GetControl<Label>(form, "label7"),
                        jointHeader);
                    AssertContainedIn(
                        GetControl<Label>(form, "modernJointSubtitle"),
                        jointHeader);
                    AssertContainedIn(
                        GetControl<Label>(form, "modernJointStep"),
                        jointHeader);
                    AssertContainedIn(
                        GetControl<Button>(form, "buttonUsageGuide"),
                        jointHeader);
                    AssertContainedIn(jointIdentity, jointIdentityAndReference);
                    AssertContainedIn(referenceGeometry, jointIdentityAndReference);
                    Assert.Equal(
                        BoundsRelativeTo(jointIdentity, jointIdentityAndReference).Width,
                        BoundsRelativeTo(referenceGeometry, jointIdentityAndReference).Width);
                    AssertContainedIn(
                        GetControl<ComboBox>(form, "comboBoxOrigin"),
                        referenceGeometry);
                    AssertContainedIn(
                        GetControl<ComboBox>(form, "comboBoxAxis"),
                        referenceGeometry);
                    AssertFooterButtonsFitText(form);
                }
                finally
                {
                    form.Dispose();
                }
            }
        }

        [Theory]
        [InlineData(1560, 1020, 1920, 1040, 1560, 1020)]
        [InlineData(2240, 1400, 1904, 1001, 1904, 1001)]
        [InlineData(0, 0, 0, 0, 1, 1)]
        public void TestModernLayoutSizeIsConstrainedToWorkingArea(
            int desiredWidth,
            int desiredHeight,
            int maximumWidth,
            int maximumHeight,
            int expectedWidth,
            int expectedHeight)
        {
            Size constrained = AssemblyExportForm.ConstrainModernSize(
                new Size(desiredWidth, desiredHeight),
                new Size(maximumWidth, maximumHeight));

            Assert.Equal(new Size(expectedWidth, expectedHeight), constrained);
        }

        [Fact]
        public void TestJointFooterWrapsLongLocalizedText()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                Label firstNote = GetControl<Label>(form, "label4");
                Label secondNote = GetControl<Label>(form, "label27");
                Label mimicEquation = GetControl<Label>(form, "MimicEquationLabel");
                CheckBox mimicCheckBox = GetControl<CheckBox>(form, "MimicCheckBox");
                mimicEquation.Text =
                    "pos = multiplier * pos_other + offset; long localized mimic formula should wrap instead of covering adjacent controls";
                firstNote.Text =
                    "\u7a7a\u767d\u9879\u4e0d\u4f1a\u5199\u5165 URDF\u3002" +
                    "\u8bf7\u786e\u8ba4\u5750\u6807\u7cfb\u3001\u8f74\u548c\u60ef\u6027\u53c2\u6570\u5df2\u7ecf\u5728 SolidWorks \u4e2d\u6b63\u786e\u914d\u7f6e\u3002";
                secondNote.Text =
                    "* \u5b57\u6bb5\u7ec4\u4e3a\u5fc5\u586b\uff1b\u5982\u679c\u5b57\u6bb5\u8fc7\u957f\uff0c" +
                    "\u754c\u9762\u5fc5\u987b\u6362\u884c\u663e\u793a\u800c\u4e0d\u662f\u88c1\u5207\u3002";

                form.ClientSize = new Size(1073, 634);
                mimicCheckBox.Checked = true;
                form.PerformLayout();

                AssertJointFooterGeometry(form);
                AssertJointFooterTextFits(form);
                AssertMimicControlsDoNotOverlapFooter(form);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernPropertyPagesDoNotRequireWholePageScrolling()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                Panel outerPanel = GetControl<Panel>(form, "panelLinkProperties");
                Panel linkContent = GetControl<Panel>(form, "modernLinkContentPanel");
                Panel jointPanel = GetControl<Panel>(form, "modernJointContentPanel");
                TabControl jointSections = GetControl<TabControl>(
                    form,
                    "modernJointSections");
                TabControl linkSections = GetControl<TabControl>(
                    form,
                    "modernLinkSections");
                Control footer = GetControl<Control>(form, "modernLinkFooter");

                Assert.False(outerPanel.AutoScroll);
                Assert.False(jointPanel.AutoScroll);
                Assert.False(linkContent.AutoScroll);
                Assert.True(IsDescendantOf(linkContent, outerPanel));
                Assert.True(IsDescendantOf(footer, outerPanel));
                Assert.False(IsDescendantOf(footer, linkContent));
                Assert.Equal(3, jointSections.TabPages.Count);
                Assert.Equal(3, linkSections.TabPages.Count);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernLinkLayoutIsStableAcrossRepeatedLayout()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                Panel linkRoot = GetControl<Panel>(form, "panelLinkProperties");
                Panel linkContent = GetControl<Panel>(form, "modernLinkContentPanel");
                Control footer = GetControl<Control>(form, "modernLinkFooter");

                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();
                linkRoot.PerformLayout();
                Rectangle footerBounds = footer.Bounds;
                Rectangle contentBounds = linkContent.Bounds;

                for (int i = 0; i < 20; i++)
                {
                    form.PerformLayout();
                    linkRoot.PerformLayout();
                }

                Assert.Equal(footerBounds, footer.Bounds);
                Assert.Equal(contentBounds, linkContent.Bounds);
                Assert.False(linkContent.AutoScroll);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestMimicToggleLayoutIsIdempotent()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();

                CheckBox mimicCheckBox = GetControl<CheckBox>(form, "MimicCheckBox");
                ComboBox mimicJointComboBox = GetControl<ComboBox>(form, "MimicJointComboBox");
                Label mimicJointLabel = GetControl<Label>(form, "MimicJointLabel");
                Button cancelButton = GetControl<Button>(form, "buttonJointCancel");
                Button nextButton = GetControl<Button>(form, "buttonJointNext");

                mimicCheckBox.Checked = true;
                form.PerformLayout();
                Rectangle comboBounds = mimicJointComboBox.Bounds;
                Rectangle labelBounds = mimicJointLabel.Bounds;
                Rectangle cancelBounds = cancelButton.Bounds;
                Rectangle nextBounds = nextButton.Bounds;
                TextBox multiplier = GetControl<TextBox>(form, "textBoxMimicMultiplier");
                TextBox offset = GetControl<TextBox>(form, "textBoxMimicOffset");
                multiplier.Text = "-1.25";
                offset.Text = "0.4";

                for (int i = 0; i < 20; i++)
                {
                    mimicCheckBox.Checked = false;
                    form.PerformLayout();
                    mimicCheckBox.Checked = true;
                    form.PerformLayout();
                }

                Assert.Equal(comboBounds, mimicJointComboBox.Bounds);
                Assert.Equal(labelBounds, mimicJointLabel.Bounds);
                Assert.Equal(cancelBounds.Width, cancelButton.Width);
                Assert.Equal(cancelBounds.Left, cancelButton.Left);
                Assert.Equal(nextBounds.Width, nextButton.Width);
                Assert.Equal(nextBounds.Right, nextButton.Right);
                Assert.Equal("-1.25", multiplier.Text);
                Assert.Equal("0.4", offset.Text);
                AssertMimicControlsDoNotOverlapFooter(form);
                AssertFooterButtonsFitText(form);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestLegacyMimicLayoutCannotOverrideModernDocking()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                TreeView jointTree = GetControl<TreeView>(form, "treeViewJointTree");
                Panel jointRoot = GetControl<Panel>(form, "modernJointRoot");
                MethodInfo legacyPosition = typeof(AssemblyExportForm).GetMethod(
                    "PositionJointFooterControls",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo showMimic = typeof(AssemblyExportForm).GetMethod(
                    "ShowMimicControls",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(legacyPosition);
                Assert.NotNull(showMimic);

                Rectangle originalBounds = jointTree.Bounds;
                legacyPosition.Invoke(form, null);
                showMimic.Invoke(form, new object[] { true });
                GetControl<CheckBox>(form, "MimicCheckBox").Checked = true;
                form.PerformLayout();

                Assert.Equal(DockStyle.Fill, jointTree.Dock);
                Assert.True(IsDescendantOf(jointTree, jointRoot));
                Assert.Equal(originalBounds, jointTree.Bounds);
                Assert.True(IsDescendantOf(
                    GetControl<ComboBox>(form, "MimicJointComboBox"),
                    GetControl<TableLayoutPanel>(form, "modernMimicCard")));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernAssemblyLayoutPreservesLatestFeatureControls()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.PerformLayout();

                Panel jointRoot = GetControl<Panel>(form, "modernJointRoot");
                Panel linkRoot = GetControl<Panel>(form, "panelLinkProperties");
                Panel modelRoot = GetControl<Panel>(form, "modernModelRoot");
                Label reusedLinkSubtitle = GetControl<Label>(form, "label2");
                GroupBox inertiaGroup = GetControl<GroupBox>(form, "groupBox5");
                GroupBox meshGroup = GetControl<GroupBox>(form, "groupBox4");
                Panel appearancePanel = GetControl<Panel>(
                    form,
                    "modernAppearancePanel");
                ComboBox linkFrame = GetControl<ComboBox>(
                    form,
                    "comboBoxLinkCoordinateSystem");
                Button automaticColors = GetControl<Button>(
                    form,
                    "buttonAutomaticLinkColors");
                Button collisionPreview = GetControl<Button>(
                    form,
                    "buttonShowCollisionPreview");
                Button inertiaPreview = GetControl<Button>(
                    form,
                    "buttonShowInertiaPreview");
                Button next = GetControl<Button>(form, "buttonJointNext");

                Assert.Equal(DockStyle.Fill, jointRoot.Dock);
                Assert.False(linkRoot.AutoScroll);
                Assert.True(IsDescendantOf(
                    GetControl<TreeView>(form, "treeViewJointTree"),
                    jointRoot));
                Assert.True(IsDescendantOf(
                    GetControl<TreeView>(form, "treeViewLinkProperties"),
                    linkRoot));
                Assert.True(IsDescendantOf(reusedLinkSubtitle, linkRoot));
                Assert.Equal("modernLinkSubtitle", reusedLinkSubtitle.Name);
                Assert.True(IsDescendantOf(linkFrame, inertiaGroup));
                Assert.True(IsDescendantOf(inertiaPreview, inertiaGroup));
                Assert.True(IsDescendantOf(automaticColors, appearancePanel));
                Assert.True(IsDescendantOf(collisionPreview, meshGroup));
                Assert.Null(FindDescendant(linkRoot, "modernPackageCard"));
                Assert.NotNull(FindDescendant(modelRoot, "modernPackageCard"));
                Assert.NotNull(FindDescendant(jointRoot, "modernMimicCard"));

                Assert.Equal(FlatStyle.Flat, next.FlatStyle);
                Assert.Equal(ModernWinFormsTheme.Accent, next.BackColor);
                Assert.True(ModernWinFormsTheme.Accent.B > ModernWinFormsTheme.Accent.R);
                Assert.True(
                    ModernWinFormsTheme.AccentHover.G >
                    ModernWinFormsTheme.AccentHover.R);
                Assert.True(ContrastRatio(
                    Color.White,
                    ModernWinFormsTheme.AccentHover) >= 4.5D);
                AssertInertiaMatrixMirrors(form);
                AssertCollisionPreviewDoesNotCoverColorControls(form);
                AssertEditorTabOrder(form);
                AssertFooterTabOrder(form);

                CheckBox mimic = GetControl<CheckBox>(form, "MimicCheckBox");
                TextBox multiplier = GetControl<TextBox>(
                    form,
                    "textBoxMimicMultiplier");
                TextBox offset = GetControl<TextBox>(form, "textBoxMimicOffset");
                mimic.Checked = false;
                multiplier.Text = "";
                offset.Text = "";
                mimic.Checked = true;
                Assert.Equal("1.0", multiplier.Text);
                Assert.Equal("0.0", offset.Text);

                int jointControlCount = jointRoot.Controls.Count;
                form.InitializeModernUi();
                Assert.Same(jointRoot, GetControl<Panel>(form, "modernJointRoot"));
                Assert.Equal(jointControlCount, jointRoot.Controls.Count);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestJointIdentityShowsParentToChildDirection()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();

                Control card = GetControl<Control>(form, "modernJointIdentityCard");
                Label parent = GetControl<Label>(form, "labelParent");
                Label child = GetControl<Label>(form, "labelChild");
                Label arrow = GetControl<Label>(form, "modernJointRelationArrow");
                Rectangle parentBounds = BoundsRelativeTo(parent, card);
                Rectangle childBounds = BoundsRelativeTo(child, card);
                Rectangle arrowBounds = BoundsRelativeTo(arrow, card);

                Assert.Equal("\u2192", arrow.Text);
                Assert.False(String.IsNullOrWhiteSpace(arrow.AccessibleName));
                Assert.True(parent.AutoEllipsis);
                Assert.True(child.AutoEllipsis);
                Assert.True(parentBounds.Right <= arrowBounds.Left);
                Assert.True(arrowBounds.Right <= childBounds.Left);
                Assert.False(parentBounds.IntersectsWith(childBounds));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Theory]
        [InlineData(0, "modernJointBasicsPage")]
        [InlineData(1, "modernJointConstraintsPage")]
        public void TestPrimaryJointTabsFitWithoutVerticalScrollingAtDefaultSize(
            int selectedIndex,
            string pageName)
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1120, 700);
                ShowModernAssemblyPage(form, "Joint");
                TabControl sections = GetControl<TabControl>(
                    form,
                    "modernJointSections");
                TabPage page = GetControl<TabPage>(form, pageName);
                sections.SelectedIndex = selectedIndex;
                form.CreateControl();
                form.PerformLayout();
                sections.PerformLayout();
                page.PerformLayout();

                Control content = page.Controls[0];
                int availableHeight = page.ClientSize.Height - page.Padding.Vertical;
                Size preferred = content.GetPreferredSize(new Size(
                    Math.Max(1, page.ClientSize.Width - page.Padding.Horizontal),
                    0));

                Assert.True(
                    preferred.Height <= availableHeight,
                    String.Format(
                        CultureInfo.InvariantCulture,
                        "{0} requires {1}px but only {2}px is available.",
                        pageName,
                        preferred.Height,
                        availableHeight));
                Assert.False(page.VerticalScroll.Visible);
                Assert.False(page.HorizontalScroll.Visible);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestJointIdentityAndReferenceGeometryUseStableFullWidthRows()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                ShowModernAssemblyPage(form, "Joint");
                TabControl sections = GetControl<TabControl>(
                    form,
                    "modernJointSections");
                sections.SelectedIndex = 0;
                form.PerformLayout();

                TableLayoutPanel stack = GetControl<TableLayoutPanel>(
                    form,
                    "modernJointIdentityAndReferenceGrid");
                Control identity = GetControl<Control>(form, "modernJointIdentityCard");
                Control reference = GetControl<Control>(form, "modernReferenceGeometryCard");
                TableLayoutPanel referenceFields = GetControl<TableLayoutPanel>(
                    form,
                    "modernReferenceGeometryFields");
                Control originAndAxis = GetControl<Control>(form, "modernOriginAndAxisGrid");
                ComboBox origin = GetControl<ComboBox>(form, "comboBoxOrigin");
                ComboBox axis = GetControl<ComboBox>(form, "comboBoxAxis");

                Assert.Equal(1, stack.ColumnCount);
                Assert.Equal(2, stack.RowCount);
                Assert.Equal(0, stack.GetPositionFromControl(identity).Column);
                Assert.Equal(0, stack.GetPositionFromControl(identity).Row);
                Assert.Equal(0, stack.GetPositionFromControl(reference).Column);
                Assert.Equal(1, stack.GetPositionFromControl(reference).Row);

                Rectangle identityBounds = BoundsRelativeTo(identity, stack);
                Rectangle referenceBounds = BoundsRelativeTo(reference, stack);
                Assert.Equal(identityBounds.Left, referenceBounds.Left);
                Assert.Equal(identityBounds.Width, referenceBounds.Width);
                Assert.True(identityBounds.Bottom <= referenceBounds.Top);

                Assert.Equal(0, referenceFields.GetPositionFromControl(origin).Row);
                Assert.Equal(1, referenceFields.GetPositionFromControl(axis).Row);
                Rectangle originBounds = BoundsRelativeTo(origin, reference);
                Rectangle axisBounds = BoundsRelativeTo(axis, reference);
                Assert.Equal(originBounds.Left, axisBounds.Left);
                Assert.Equal(originBounds.Width, axisBounds.Width);
                Assert.True(originBounds.Width >= reference.ClientSize.Width / 2);
                Assert.False(BoundsRelativeTo(reference, stack.Parent).IntersectsWith(
                    BoundsRelativeTo(originAndAxis, stack.Parent)));

                string longReferenceName =
                    "Origin_dist_joint - level_4-1/level_5-2/level_6-3/" +
                    "unicode_deep_reference_link/drive_module/actuator/" +
                    "output_shaft/reference_geometry/coordinate_system_for_export";
                origin.Items.Add(longReferenceName);
                origin.SelectedItem = longReferenceName;
                ToolTip toolTip = GetPrivateField<ToolTip>(form, "packagePathToolTip");
                Assert.Equal(longReferenceName, toolTip.GetToolTip(origin));
                int maximumWidth = origin.Width + 240;
                int dropDownWidth = AssemblyExportForm.CalculateReferenceGeometryDropDownWidth(
                    origin,
                    maximumWidth);
                Assert.True(dropDownWidth > origin.Width);
                Assert.True(dropDownWidth <= maximumWidth);

                Rectangle initialIdentityBounds = BoundsRelativeTo(identity, stack);
                Rectangle initialReferenceBounds = BoundsRelativeTo(reference, stack);
                for (int iteration = 0; iteration < 6; iteration++)
                {
                    sections.SelectedIndex = 1;
                    sections.SelectedIndex = 2;
                    sections.SelectedIndex = 0;
                    form.PerformLayout();
                }
                Assert.Equal(initialIdentityBounds, BoundsRelativeTo(identity, stack));
                Assert.Equal(initialReferenceBounds, BoundsRelativeTo(reference, stack));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModelMetadataLivesOnDedicatedThirdPage()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                Panel linkRoot = GetControl<Panel>(form, "panelLinkProperties");
                Panel modelRoot = GetControl<Panel>(form, "modernModelRoot");
                TextBox maintainer = GetControl<TextBox>(
                    form,
                    "modernMaintainerNameTextBox");
                TextBox author = GetControl<TextBox>(form, "modernModelAuthorTextBox");
                Label packageLabel = GetControl<Label>(form, "labelRosPackageName");
                Label packageHint = GetControl<Label>(form, "labelRosPackageNameHint");
                TextBox packageName = GetControl<TextBox>(
                    form,
                    "textBoxRosPackageName");
                CheckBox usdTarget = GetControl<CheckBox>(
                    form,
                    "modernUsdAssetCheckBox");
                CheckBox mjcfTarget = GetControl<CheckBox>(
                    form,
                    "modernMjcfAssetCheckBox");
                CheckBox ros1Target = GetControl<CheckBox>(
                    form,
                    "modernRos1CheckBox");
                CheckBox ros2Target = GetControl<CheckBox>(
                    form,
                    "modernRos2CheckBox");

                Assert.False(IsDescendantOf(maintainer, linkRoot));
                Assert.False(IsDescendantOf(author, linkRoot));
                Assert.True(IsDescendantOf(maintainer, modelRoot));
                Assert.True(IsDescendantOf(author, modelRoot));
                Assert.True(IsDescendantOf(usdTarget, modelRoot));
                Assert.True(IsDescendantOf(mjcfTarget, modelRoot));
                Assert.Null(FindDescendant(modelRoot, "modernRos2ControlProfileTextBox"));
                Assert.Null(FindDescendant(modelRoot, "modernIsaacVersionTextBox"));
                Assert.Null(FindDescendant(modelRoot, "modernIsaacLabProfileTextBox"));
                Assert.True(IsDescendantOf(
                    GetControl<Button>(form, "modernLinkNextButton"),
                    linkRoot));
                Assert.True(IsDescendantOf(
                    GetControl<Button>(form, "modernModelPreviousButton"),
                    modelRoot));
                Assert.True(IsDescendantOf(
                    GetControl<Button>(form, "buttonLinksFinish"),
                    modelRoot));
                string jointStep = GetControl<Label>(form, "modernJointStep").Text;
                string linkStep = GetControl<Label>(form, "modernLinkStep").Text;
                string modelStep = GetControl<Label>(form, "modernModelStep").Text;
                Assert.True(jointStep.Contains("1/3") || jointStep.Contains("1 of 3"));
                Assert.True(linkStep.Contains("2/3") || linkStep.Contains("2 of 3"));
                Assert.True(modelStep.Contains("3/3") || modelStep.Contains("3 of 3"));

                packageName.Text = "rover_description";
                Assert.Equal(
                    "ROS1/rover_description | ROS2/rover_description | USD/rover_description | MuJoCo/rover_description",
                    packageHint.Text);
                Assert.DoesNotContain("and", packageHint.Text);
                Assert.DoesNotContain("\u548c", packageHint.Text);
                Assert.True(
                    packageLabel.Text == "Output name" ||
                    packageLabel.Text == "\u8f93\u51fa\u540d\u79f0");

                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(
                    typeof(ExportHelper));
                form.Exporter.PackageName = "Robot Model";
                ros1Target.Checked = false;
                ros2Target.Checked = false;
                usdTarget.Checked = true;
                mjcfTarget.Checked = true;
                InvokePrivate(form, "UpdateRosPackageNameHint");
                Assert.Equal(
                    "USD/rover_description | MuJoCo/rover_description",
                    packageHint.Text);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void TestModelSettingsReloadIntoANewFormWithoutInMemoryExportTargets(bool recoveryDraft, bool staleMemory)
        {
            string payload;
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                var root = new SW2URDF.URDF.LinkNode { IsBaseNode = true };
                root.Link.Name = "base_link";
                typeof(AssemblyExportForm).GetField("BaseNode", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(form, root);
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                // URDF-only export uses temporary legacy options; persistence must use the UI instead.
                form.Exporter.ExportTargets = ExportTargetOptions.LegacyCompatibilityDefaults();
                InvokePrivate(form, "InitializeExportTargetControls");
                GetControl<TextBox>(form, "textBoxRosPackageName").Text = "osracer_description";
                GetControl<TextBox>(form, "modernPackageVersionTextBox").Text = "0.1.1";
                GetControl<TextBox>(form, "modernPackageDescriptionTextBox").Text = "Saved description";
                GetControl<TextBox>(form, "modernMaintainerNameTextBox").Text = "kitso666";
                GetControl<TextBox>(form, "modernMaintainerEmailTextBox").Text = "kitso@osrbot.com";
                GetControl<TextBox>(form, "modernModelAuthorTextBox").Text = "Model author";
                GetControl<ComboBox>(form, "modernModelLicenseComboBox").Text = "LicenseRef-My-Custom";
                GetControl<CheckBox>(form, "modernRos1CheckBox").Checked = false;
                GetControl<CheckBox>(form, "modernUsdAssetCheckBox").Checked = false;
                if (recoveryDraft) InvokePrivate(form, "CaptureCurrentExportSession");
                else form.CaptureModelSettingsForPersistence();
                payload = ConfigurationSerialization.SerializeDraftPayload(root);
            }
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                typeof(AssemblyExportForm).GetField("BaseNode", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(form, ConfigurationSerialization.DeserializeDraftPayload(payload));
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                Assert.Null(form.Exporter.ExportTargets);
                if (staleMemory)
                    form.Exporter.ExportTargets = ExportTargetOptions.RecommendedDefaults("outdated_name");
                InvokePrivate(form, "InitializeExportTargetControls");
                Assert.Equal("osracer_description", GetControl<TextBox>(form, "textBoxRosPackageName").Text);
                Assert.Equal("0.1.1", GetControl<TextBox>(form, "modernPackageVersionTextBox").Text);
                Assert.Equal("Saved description", GetControl<TextBox>(form, "modernPackageDescriptionTextBox").Text);
                Assert.Equal("kitso666", GetControl<TextBox>(form, "modernMaintainerNameTextBox").Text);
                Assert.Equal("kitso@osrbot.com", GetControl<TextBox>(form, "modernMaintainerEmailTextBox").Text);
                Assert.Equal("Model author", GetControl<TextBox>(form, "modernModelAuthorTextBox").Text);
                Assert.Equal("LicenseRef-My-Custom", GetControl<ComboBox>(form, "modernModelLicenseComboBox").Text);
                Assert.False(GetControl<CheckBox>(form, "modernRos1CheckBox").Checked);
                Assert.True(GetControl<CheckBox>(form, "modernRos2CheckBox").Checked);
                Assert.False(GetControl<CheckBox>(form, "modernUsdAssetCheckBox").Checked);
                Assert.True(GetControl<CheckBox>(form, "modernMjcfAssetCheckBox").Checked);
            }
        }

        [Fact]
        public void TestModelLicenseOffersPresetsAndCapturesCustomText()
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                var license = GetControl<ComboBox>(form, "modernModelLicenseComboBox");
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                form.Exporter.ExportTargets = ExportTargetOptions.RecommendedDefaults("robot");
                InvokePrivate(form, "InitializeExportTargetControls");
                Assert.Equal(ComboBoxStyle.DropDown, license.DropDownStyle);
                Assert.Equal("NOASSERTION", license.Text);
                Assert.Contains("MIT", license.Items.Cast<string>());
                Assert.Contains("Apache-2.0", license.Items.Cast<string>());
                Assert.Contains("CC-BY-4.0", license.Items.Cast<string>());
                foreach (string value in new[] { "MIT", "LicenseRef-My-Custom-License", "MIT OR Apache-2.0" })
                {
                    license.Text = value;
                    var options = (ExportTargetOptions)typeof(AssemblyExportForm).GetMethod(
                        "CaptureExportTargetOptions", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, null);
                    Assert.Equal(value, options.ModelLicense);
                    form.Exporter.ExportTargets = options;
                    license.Text = string.Empty;
                    InvokePrivate(form, "InitializeExportTargetControls");
                    Assert.Equal(value, license.Text);
                }
            }
        }

        [Fact]
        public void TestModernPageSwitcherKeepsOneExplicitActiveState()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                FieldInfo activePage = typeof(AssemblyExportForm).GetField(
                    "modernActivePage",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo showPage = typeof(AssemblyExportForm).GetMethod(
                    "ShowModernAssemblyPage",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(activePage);
                Assert.NotNull(showPage);
                Type pageType = showPage.GetParameters()[0].ParameterType;

                Assert.Equal("Joint", activePage.GetValue(form).ToString());
                foreach (string pageName in new string[] { "Link", "Model", "Joint" })
                {
                    object page = Enum.Parse(pageType, pageName);
                    showPage.Invoke(form, new object[] { page });
                    Assert.Equal(pageName, activePage.GetValue(form).ToString());
                }
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestRepeatedPageSwitchesDoNotInvalidateUnrelatedPageTrees()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                form.CreateControl();
                InvokePrivate(form, "PrimeModernPageLayouts");

                Panel modelRoot = GetControl<Panel>(form, "modernModelRoot");
                modelRoot.CreateControl();
                int modelInvalidations = 0;
                modelRoot.Invalidated += delegate { modelInvalidations++; };

                for (int iteration = 0; iteration < 12; iteration++)
                {
                    ShowModernAssemblyPage(
                        form,
                        iteration % 2 == 0 ? "Link" : "Joint");
                }

                Assert.Equal(0, modelInvalidations);

                TabControl jointSections = GetControl<TabControl>(
                    form,
                    "modernJointSections");
                TabPage unrelatedJointPage = jointSections.TabPages[2];
                unrelatedJointPage.CreateControl();
                int unrelatedTabInvalidations = 0;
                unrelatedJointPage.Invalidated += delegate
                {
                    unrelatedTabInvalidations++;
                };

                jointSections.SelectedIndex = 0;
                for (int iteration = 0; iteration < 12; iteration++)
                {
                    jointSections.SelectedIndex = iteration % 2;
                }

                Assert.Equal(0, unrelatedTabInvalidations);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernThemeUsesWindowsHostDialogFont()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                string hostFamily = SystemFonts.MessageBoxFont.FontFamily.Name;
                Assert.Equal(hostFamily, form.Font.FontFamily.Name);
                Assert.Equal(
                    hostFamily,
                    GetControl<Button>(form, "buttonJointNext").Font.FontFamily.Name);
                Assert.Equal(
                    hostFamily,
                    GetControl<Label>(form, "modernJointRelationArrow").Font.FontFamily.Name);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernThemeStylesPartExportWithoutChangingItsWorkflow()
        {
            PartExportForm form = (PartExportForm)
                Activator.CreateInstance(typeof(PartExportForm), true);

            try
            {
                Button finish = GetPrivateControl<Button>(
                    form,
                    typeof(PartExportForm),
                    "button_finish");
                ComboBox materials = GetPrivateControl<ComboBox>(
                    form,
                    typeof(PartExportForm),
                    "comboBox_materials");

                Assert.Equal(ModernWinFormsTheme.Background, form.BackColor);
                Assert.Equal(ModernWinFormsTheme.Accent, finish.BackColor);
                Assert.Equal(FlatStyle.Flat, finish.FlatStyle);
                Assert.Equal(FlatStyle.Flat, materials.FlatStyle);
                Assert.True(materials.Items.Contains("aluminum"));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModernThemeReleasesOwnedFontsWithDisposedControls()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            Button next = GetControl<Button>(form, "buttonJointNext");
            Label linkSubtitle = GetControl<Label>(form, "label2");

            try
            {
                Assert.True(UiFontResources.OwnsFont(form));
                Assert.True(UiFontResources.OwnsFont(next));
                Assert.True(UiFontResources.OwnsFont(linkSubtitle));
                form.Dispose();
                Assert.False(UiFontResources.OwnsFont(form));
                Assert.False(UiFontResources.OwnsFont(next));
                Assert.False(UiFontResources.OwnsFont(linkSubtitle));
            }
            finally
            {
                if (!form.IsDisposed)
                {
                    form.Dispose();
                }
            }
        }

        [Fact]
        public void TestEquivalentOwnedFontRemainsUsableAfterRepeatedStyling()
        {
            using (Label label = new Label())
            {
                UiFontResources.SetFont(
                    label,
                    "Segoe UI",
                    9F,
                    FontStyle.Regular);
                Font first = label.Font;

                UiFontResources.SetFont(
                    label,
                    "Segoe UI",
                    9F,
                    FontStyle.Regular);

                Assert.Same(first, label.Font);
                Assert.True(label.Font.Height > 0);
                Assert.True(UiFontResources.OwnsFont(label));
            }
        }

        [Fact]
        public void TestUsageGuideButtonAndGeneratedMaterialIdAreAvailable()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();

                Button guideButton = GetControl<Button>(form, "buttonUsageGuide");
                TextBox materialId = GetControl<TextBox>(form, "modernMaterialIdTextBox");

                Panel jointRoot = GetControl<Panel>(form, "modernJointRoot");
                Assert.True(IsDescendantOf(guideButton, jointRoot));
                Assert.True(guideButton.Enabled);
                Assert.True(guideButton.Width >= TextRenderer.MeasureText(
                    guideButton.Text,
                    guideButton.Font).Width + guideButton.Padding.Horizontal);
                Assert.True(guideButton.Text == "Guide" || guideButton.Text == "使用说明");
                Assert.True(materialId.ReadOnly);
                Assert.StartsWith("material_", materialId.Text);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestUsageGuideDocumentsMvpChoices()
        {
            string guide = UsageGuideForm.BuildGuideText(false);

            Assert.Contains("Recommended default: ComponentBoxes", guide);
            Assert.Contains("Tools > URDF Export Tutorial", guide);
            Assert.Contains("eight-step companion tutorial", guide);
            Assert.Contains("Automatic Link tree loading", guide);
            Assert.Contains("v1.5 opens a review dialog", guide);
            Assert.Contains("explicit selections for missing or ambiguous ones", guide);
            Assert.Contains("retains the old one", guide);
            Assert.Contains("cancelling changes nothing", guide);
            Assert.Contains("Link tree outline editing", guide);
            Assert.Contains("STEP, imported, or fixed assemblies", guide);
            Assert.Contains("SolidWorks Mate detection", guide);
            Assert.Contains("zero remaining DOFs is no longer treated as fixed", guide);
            Assert.Contains("Link frames and inertia", guide);
            Assert.Contains("without a parallel-axis shift", guide);
            Assert.Contains("#/##/###", guide);
            Assert.Contains("config/inertial_validation.csv", guide);
            Assert.Contains("CylinderPrimitive", guide);
            Assert.Contains("export_report.md", guide);
            Assert.Contains("mesh_manifest.csv", guide);
            Assert.Contains("aluminum", guide);
            Assert.Contains("rubber_black", guide);
            Assert.Equal(
                "https://github.com/osrbot/solidworks_urdf_exporter_pro",
                UsageGuideForm.ProjectUrl);
            Assert.DoesNotContain("Maintainer for this version", guide);
        }

        [Fact]
        public void TestSimulationSourceKeepsLegacyBaseUntilAnExplicitCommonChoice()
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var usd = new UsdSimulationProfile { BaseMode = "fixed" };
                usd.JointDrives.Add(new UsdJointDriveProfile { Joint = "joint", Mode = "position", Stiffness = 12 });
                dialog.LoadSettings(usd, new[] { new OpenUsdJointDescriptor { Name = "joint", Type = "revolute" } });
                Assert.Null(dialog.SimulationSettings);
                var baseMode = (ComboBox)FindDescendant(dialog, "openUsdBaseModeComboBox");
                Assert.Equal(ChineseUiText.Translate("Keep existing target behavior", "保持各目标原有行为"), baseMode.SelectedItem.ToString());
                UsdSimulationProfile captured;
                SimulationProfile simulation;
                Assert.True(dialog.TryCaptureSettings(out captured, out simulation));
                Assert.Equal("source", simulation.BaseMode);
                Assert.Equal("fixed", captured.BaseMode);
                Assert.Equal("position", Assert.Single(simulation.JointDrives).Mode);
                Assert.Null(Assert.Single(simulation.Mjcf.JointDrives).Stiffness);
                Assert.Null(dialog.SimulationSettings);
                baseMode.SelectedIndex = 2;
                Assert.True(dialog.TryCaptureSettings(out captured, out simulation));
                Assert.Equal("floating", simulation.BaseMode);
                Assert.Equal("fixed", captured.BaseMode);
                Assert.Equal("fixed", usd.BaseMode);
            }
        }

        [Fact]
        public void TestSimulationIntentMatchesExactNamesAndKeepsTargetDraftsIndependent()
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var usd = new UsdSimulationProfile();
                usd.JointDrives.Add(new UsdJointDriveProfile { Joint = "Joint", Mode = "effort", Stiffness = 80, Damping = 4 });
                var simulation = new SimulationProfile();
                simulation.JointDrives.Add(new JointDriveIntent { Joint = "Joint", Mode = "position" });
                simulation.JointDrives.Add(new JointDriveIntent { Joint = "joint", Mode = "passive" });
                simulation.Mjcf.JointDrives.Add(new MjcfJointDriveProfile { Joint = "Joint", Stiffness = 20, Damping = 2, MaxForce = 5 });
                var joints = new[]
                {
                    new OpenUsdJointDescriptor { Name = "joint", Type = "prismatic" },
                    new OpenUsdJointDescriptor { Name = "Joint", Type = "revolute" }
                };
                dialog.LoadSettings(usd, joints, simulation);
                var intent = (DataGridView)FindDescendant(dialog, "simulationJointIntentGrid");
                var usdGrid = (DataGridView)FindDescendant(dialog, "openUsdJointDriveGrid");
                var mjcfGrid = (DataGridView)FindDescendant(dialog, "mjcfJointDriveGrid");
                var tabs = (TabControl)FindDescendant(dialog, "simulationTargetTabs");
                Assert.Equal(new[] { "OpenUSD", "MuJoCo / MJCF" }, tabs.TabPages.Cast<TabPage>().Select(page => page.Text));
                Assert.StartsWith("passive", Convert.ToString(intent.Rows[0].Cells["driveModeColumn"].Value));
                Assert.StartsWith("position", Convert.ToString(intent.Rows[1].Cells["driveModeColumn"].Value));
                Assert.Equal("80", usdGrid.Rows[1].Cells["stiffnessColumn"].Value);
                Assert.Equal("20", mjcfGrid.Rows[1].Cells["stiffnessColumn"].Value);
                Assert.Equal("N/m", usdGrid.Rows[0].Cells["stiffnessColumn"].ToolTipText);
                Assert.Equal("N*m/rad", mjcfGrid.Rows[1].Cells["stiffnessColumn"].ToolTipText);
                mjcfGrid.Rows[1].Cells["stiffnessColumn"].Value = "23";
                for (int index = 0; index < 3; index++)
                {
                    tabs.SelectedIndex = 1;
                    SetSimulationIntent(intent.Rows[1], "velocity");
                    Assert.True(usdGrid.Rows[1].Cells["stiffnessColumn"].ReadOnly);
                    Assert.True(mjcfGrid.Rows[1].Cells["stiffnessColumn"].ReadOnly);
                    tabs.SelectedIndex = 0;
                    SetSimulationIntent(intent.Rows[1], "position");
                }
                Assert.Equal("80", usdGrid.Rows[1].Cells["stiffnessColumn"].Value);
                Assert.Equal("23", mjcfGrid.Rows[1].Cells["stiffnessColumn"].Value);
                UsdSimulationProfile captured;
                SimulationProfile common;
                Assert.True(dialog.TryCaptureSettings(out captured, out common));
                Assert.Equal(80, Assert.Single(captured.JointDrives).Stiffness);
                Assert.Equal(23, Assert.Single(common.Mjcf.JointDrives).Stiffness);
                Assert.Equal(20, simulation.Mjcf.JointDrives[0].Stiffness);
                Assert.Equal("effort", usd.JointDrives[0].Mode);
            }
        }

        [Fact]
        public void TestSimulationFixedAndMimicCannotBecomeActive()
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var joints = new[]
                {
                    new OpenUsdJointDescriptor { Name = "fixed", Type = "fixed" },
                    new OpenUsdJointDescriptor { Name = "mimic", Type = "revolute", IsMimic = true }
                };
                var simulation = new SimulationProfile();
                foreach (var joint in joints) simulation.JointDrives.Add(new JointDriveIntent { Joint = joint.Name, Mode = "position" });
                dialog.LoadSettings(null, joints, simulation);
                var intent = (DataGridView)FindDescendant(dialog, "simulationJointIntentGrid");
                foreach (DataGridViewRow row in intent.Rows)
                {
                    Assert.True(row.Cells["driveModeColumn"].ReadOnly);
                    SetSimulationIntent(row, "effort");
                    Assert.StartsWith("passive", Convert.ToString(row.Cells["driveModeColumn"].Value));
                }
                UsdSimulationProfile usd;
                SimulationProfile captured;
                Assert.True(dialog.TryCaptureSettings(out usd, out captured));
                Assert.All(captured.JointDrives, drive => Assert.Equal("passive", drive.Mode));
                Assert.Empty(usd.JointDrives);
                Assert.Empty(captured.Mjcf.JointDrives);
            }
        }

        [Theory]
        [InlineData("position", "stiffnessColumn", "0")]
        [InlineData("position", "dampingColumn", "-1")]
        [InlineData("velocity", "dampingColumn", "0")]
        [InlineData("effort", "maxForceColumn", "NaN")]
        [InlineData("effort", "maxForceColumn", "Infinity")]
        public void TestSimulationMjcfValidatesFilledGainsButAllowsMissingTargetValues(string mode, string column, string value)
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var simulation = new SimulationProfile();
                simulation.JointDrives.Add(new JointDriveIntent { Joint = "joint", Mode = mode });
                dialog.LoadSettings(null, new[] { new OpenUsdJointDescriptor { Name = "joint", Type = "continuous" } }, simulation);
                UsdSimulationProfile usd;
                SimulationProfile captured;
                Assert.True(dialog.TryCaptureSettings(out usd, out captured));
                var mjcf = (DataGridView)FindDescendant(dialog, "mjcfJointDriveGrid");
                dialog.MarkMissingMjcfGains();
                if (mode == "position" || mode == "velocity")
                    Assert.NotEmpty(mjcf.Rows[0].Cells["dampingColumn"].ErrorText);
                mjcf.Rows[0].Cells[column].Value = value;
                Assert.False(dialog.TryCaptureSettings(out usd, out captured));
                Assert.NotEmpty(mjcf.Rows[0].Cells[column].ErrorText);
                mjcf.Rows[0].Cells[column].Value = "2.5";
                Assert.True(dialog.TryCaptureSettings(out usd, out captured));
                Assert.Null(Assert.Single(usd.JointDrives).Damping);
            }
        }

        [Fact]
        public void TestSimulationApplyRetainsInactiveDraftsAndCancelDoesNotPromoteEdits()
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var joints = new[] { new OpenUsdJointDescriptor { Name = "joint", Type = "revolute" } };
                dialog.LoadSettings(null, joints);
                var intent = (DataGridView)FindDescendant(dialog, "simulationJointIntentGrid");
                var usd = (DataGridView)FindDescendant(dialog, "openUsdJointDriveGrid");
                var mjcf = (DataGridView)FindDescendant(dialog, "mjcfJointDriveGrid");
                SetSimulationIntent(intent.Rows[0], "position");
                usd.Rows[0].Cells["stiffnessColumn"].Value = "80";
                mjcf.Rows[0].Cells["stiffnessColumn"].Value = "20";
                SetSimulationIntent(intent.Rows[0], "passive");
                typeof(OpenUsdSettingsDialog).GetMethod("ConfirmButtonClick", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(dialog, new object[] { null, EventArgs.Empty });
                Assert.Equal(DialogResult.OK, dialog.DialogResult);
                Assert.Empty(dialog.Settings.JointDrives);
                Assert.Empty(dialog.SimulationSettings.Mjcf.JointDrives);
                dialog.LoadSettings(dialog.Settings, joints, dialog.SimulationSettings);
                SetSimulationIntent(intent.Rows[0], "position");
                Assert.Equal("80", usd.Rows[0].Cells["stiffnessColumn"].Value);
                Assert.Equal("20", mjcf.Rows[0].Cells["stiffnessColumn"].Value);
                mjcf.Rows[0].Cells["stiffnessColumn"].Value = "999";
                dialog.DialogResult = DialogResult.Cancel;
                dialog.LoadSettings(dialog.Settings, joints, dialog.SimulationSettings);
                Assert.Equal("20", mjcf.Rows[0].Cells["stiffnessColumn"].Value);
                Assert.StartsWith("passive", Convert.ToString(intent.Rows[0].Cells["driveModeColumn"].Value));
            }
        }

        [Fact]
        public void TestSimulationFormRestoresSavedProfilesAndCapturesClones()
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                var root = new SW2URDF.URDF.Link();
                var saved = new ExportTargetOptions { Simulation = new SimulationProfile { BaseMode = "floating" } };
                saved.Simulation.JointDrives.Add(new JointDriveIntent { Joint = "joint", Mode = "velocity" });
                saved.Simulation.Mjcf.JointDrives.Add(new MjcfJointDriveProfile { Joint = "joint", Damping = 3 });
                saved.UsdSimulation.BaseMode = "fixed";
                saved.SaveSimulationSettings(root);
                string json = root.SimulationSettingsJson;
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                typeof(AssemblyExportForm).GetField("BaseNode", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(form, new SW2URDF.URDF.LinkNode(root));
                form.Exporter.RosPackageName = "rover_description";
                InvokePrivate(form, "InitializeExportTargetControls");
                var captured = (ExportTargetOptions)InvokePrivate(form, "CaptureExportTargetOptions");
                Assert.Equal("floating", captured.Simulation.BaseMode);
                Assert.Equal("fixed", captured.UsdSimulation.BaseMode);
                captured.Simulation.Mjcf.JointDrives[0].Damping = 999;
                var again = (ExportTargetOptions)InvokePrivate(form, "CaptureExportTargetOptions");
                Assert.Equal(3, again.Simulation.Mjcf.JointDrives[0].Damping);
                Assert.Equal(json, root.SimulationSettingsJson);
            }
        }

        private static void SetSimulationIntent(DataGridViewRow row, string mode)
        {
            var cell = (DataGridViewComboBoxCell)row.Cells["driveModeColumn"];
            cell.Value = cell.Items.Cast<object>().Single(item => item.ToString().StartsWith(mode, StringComparison.Ordinal));
        }

        [Fact]
        public void SimulationTargetOptionsRemainAutoSizedAcrossTabCaching()
        {
            using (var dialog = new OpenUsdSettingsDialog())
            {
                var tabs = (ModernTabControl)FindDescendant(dialog, "simulationTargetTabs");
                var options = (TableLayoutPanel)FindDescendant(dialog, "openUsdTargetOptions");
                tabs.CacheAllPageLayouts();
                foreach (TabPage page in tabs.TabPages)
                    Assert.False(Assert.IsType<ModernTabPage>(page).CacheAutoSizeLayout);
                Assert.True(options.AutoSize);
                Assert.Equal(AutoSizeMode.GrowAndShrink, options.AutoSizeMode);
                Assert.All(options.RowStyles.Cast<RowStyle>(), row => Assert.Equal(SizeType.AutoSize, row.SizeType));
            }
        }

        [Fact]
        public void TestSimulationMalformedSettingsBlockOnlySimulatorExportUntilApplied()
        {
            using (var form = (AssemblyExportForm)Activator.CreateInstance(typeof(AssemblyExportForm), true))
            {
                var root = new SW2URDF.URDF.Link { SimulationSettingsJson = "{broken" };
                form.Exporter = (ExportHelper)FormatterServices.GetUninitializedObject(typeof(ExportHelper));
                typeof(AssemblyExportForm).GetField("BaseNode", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(form, new SW2URDF.URDF.LinkNode(root));
                string error;
                Assert.False(form.TryRestoreSimulationSettings(new ExportTargetOptions(), out error));
                Assert.NotEmpty(error);
                Assert.Equal("{broken", root.SimulationSettingsJson);
                Assert.True(form.IsSimulationExportBlocked(true));
                Assert.False(form.IsSimulationExportBlocked(false));
                GetControl<CheckBox>(form, "modernUsdAssetCheckBox").Checked = false;
                Assert.True(form.IsSimulationExportBlocked(true));
                GetControl<CheckBox>(form, "modernMjcfAssetCheckBox").Checked = false;
                Assert.False(form.IsSimulationExportBlocked(true));
                GetControl<CheckBox>(form, "modernUsdAssetCheckBox").Checked = true;
                var simulation = new SimulationProfile { BaseMode = "floating" };
                var usd = new UsdSimulationProfile { BaseMode = "fixed" };
                form.ApplySimulationSettings(usd, simulation);
                Assert.False(form.IsSimulationExportBlocked(true));
                simulation.BaseMode = "fixed";
                var restored = new ExportTargetOptions();
                ExportTargetOptions.RestoreSimulationSettings(root, restored);
                Assert.Equal("floating", restored.Simulation.BaseMode);
                Assert.Equal("fixed", restored.UsdSimulation.BaseMode);
            }
        }

        [Fact]
        public void TestOpenUsdSettingsAreVersionIndependentAndPreserveExplicitIntent()
        {
            using (OpenUsdSettingsDialog dialog = new OpenUsdSettingsDialog())
            {
                UsdSimulationProfile profile = new UsdSimulationProfile
                {
                    BaseMode = "fixed",
                    RobotType = "wheeled",
                    AllowSelfCollision = true
                };
                profile.JointDrives.Add(new UsdJointDriveProfile
                {
                    Joint = "wheel_joint",
                    Mode = "position",
                    Stiffness = 80.0,
                    Damping = 4.0
                });
                dialog.LoadSettings(
                    profile,
                    new[]
                    {
                        new OpenUsdJointDescriptor
                        {
                            Name = "wheel_joint",
                            Type = "continuous",
                            EffortLimit = 3.0,
                            VelocityLimit = 2.0
                        }
                    });

                Assert.Null(FindDescendant(dialog, "openUsdIsaacSimVersionTextBox"));
                Assert.Null(FindDescendant(dialog, "openUsdIsaacLabVersionTextBox"));
                DataGridView grid = Assert.IsType<DataGridView>(
                    FindDescendant(dialog, "openUsdJointDriveGrid"));
                Assert.Single(grid.Rows.Cast<DataGridViewRow>());
                Assert.True(grid.Rows[0].Cells["effortLimitColumn"].ReadOnly);
                Assert.True(grid.Rows[0].Cells["velocityLimitColumn"].ReadOnly);

                UsdSimulationProfile captured;
                Assert.True(dialog.TryCaptureSettings(out captured));
                Assert.Equal("fixed", captured.BaseMode);
                Assert.Equal("wheeled", captured.RobotType);
                Assert.True(captured.AllowSelfCollision);
                UsdJointDriveProfile drive = Assert.Single(captured.JointDrives);
                Assert.Equal("wheel_joint", drive.Joint);
                Assert.Equal("position", drive.Mode);
                Assert.Equal(80.0, drive.Stiffness);
                Assert.Equal(4.0, drive.Damping);

                AssertInputBordersStayInside(
                    FindDescendant(dialog, "openUsdGeneralSettings"));
                AssertInputBordersStayInside(
                    FindDescendant(dialog, "openUsdJointDriveSettings"));
            }
        }

        [Fact]
        public void TestOpenUsdSettingsFitAndPreserveInactiveGainDrafts()
        {
            using (OpenUsdSettingsDialog dialog = new OpenUsdSettingsDialog())
            {
                UsdSimulationProfile profile = new UsdSimulationProfile();
                profile.JointDrives.Add(new UsdJointDriveProfile
                {
                    Joint = "wheel_joint",
                    Mode = "position",
                    Stiffness = 80.0,
                    Damping = 4.0
                });
                dialog.LoadSettings(
                    profile,
                    new[]
                    {
                        new OpenUsdJointDescriptor
                        {
                            Name = "wheel_joint",
                            Type = "continuous",
                            EffortLimit = 3.0,
                            VelocityLimit = 2.0
                        }
                    });
                dialog.ClientSize = new Size(900, 560);
                dialog.PerformLayout();

                DataGridView grid = Assert.IsType<DataGridView>(
                    FindDescendant(dialog, "openUsdJointDriveGrid"));
                Assert.All(
                    grid.Columns.Cast<DataGridViewColumn>(),
                    column => Assert.Equal(
                        DataGridViewAutoSizeColumnMode.Fill,
                        column.AutoSizeMode));

                DataGridViewRow row = Assert.Single(grid.Rows.Cast<DataGridViewRow>());
                DataGridViewComboBoxCell modeCell =
                    Assert.IsType<DataGridViewComboBoxCell>(
                        row.Cells["driveModeColumn"]);
                object effort = modeCell.Items.Cast<object>().Single(
                    item => item.ToString().StartsWith("effort", StringComparison.Ordinal));
                modeCell.Value = effort;

                Assert.Equal("80", Convert.ToString(
                    row.Cells["stiffnessColumn"].Value,
                    CultureInfo.InvariantCulture));
                Assert.Equal("4", Convert.ToString(
                    row.Cells["dampingColumn"].Value,
                    CultureInfo.InvariantCulture));
                Assert.True(row.Cells["stiffnessColumn"].ReadOnly);
                Assert.True(row.Cells["dampingColumn"].ReadOnly);

                UsdSimulationProfile captured;
                Assert.True(dialog.TryCaptureSettings(out captured));
                UsdJointDriveProfile drive = Assert.Single(captured.JointDrives);
                Assert.Equal("effort", drive.Mode);
                Assert.Null(drive.Stiffness);
                Assert.Null(drive.Damping);
            }
        }

        [Theory]
        [InlineData("en-US", 1.5F, 1600, 900)]
        [InlineData("zh-CN", 1.5F, 1600, 900)]
        [InlineData("en-US", 2F, 1920, 1040)]
        [InlineData("zh-CN", 2F, 1920, 1040)]
        public void TestOpenUsdSettingsRemainReachableAtHighDpi(
            string cultureName,
            float scaleFactor,
            int workingWidth,
            int workingHeight)
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;
            CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo culture = new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                using (OpenUsdSettingsDialog dialog = new OpenUsdSettingsDialog())
                {
                    dialog.Scale(new SizeF(scaleFactor, scaleFactor));
                    Rectangle workingArea = new Rectangle(
                        120,
                        80,
                        workingWidth,
                        workingHeight);
                    dialog.ConstrainToWorkingArea(workingArea);
                    dialog.PerformLayout();

                    Control root = FindDescendant(dialog, "openUsdRoot");
                    Control footer = FindDescendant(dialog, "openUsdFooter");
                    Button apply = Assert.IsType<Button>(
                        FindDescendant(dialog, "openUsdConfirmButton"));
                    Button cancel = Assert.IsType<Button>(
                        FindDescendant(dialog, "openUsdCancelButton"));

                    Assert.NotNull(root);
                    Assert.NotNull(footer);
                    Assert.True(((ScrollableControl)root).AutoScroll);
                    Assert.True(dialog.Width <= workingArea.Width);
                    Assert.True(dialog.Height <= workingArea.Height);
                    Assert.True(dialog.Left >= workingArea.Left);
                    Assert.True(dialog.Top >= workingArea.Top);
                    Assert.True(dialog.Right <= workingArea.Right);
                    Assert.True(dialog.Bottom <= workingArea.Bottom);
                    AssertContainedIn(footer, root);
                    AssertContainedIn(apply, footer);
                    AssertContainedIn(cancel, footer);
                    Assert.False(String.IsNullOrWhiteSpace(dialog.Text));
                    Assert.False(String.IsNullOrWhiteSpace(apply.Text));
                    Assert.False(String.IsNullOrWhiteSpace(cancel.Text));
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
                CultureInfo.CurrentUICulture = originalUiCulture;
            }
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("zh-CN")]
        public void TestOpenUsdGainValidationReportsAllErrorsAndEnforcesModes(
            string cultureName)
        {
            CultureInfo originalCulture = CultureInfo.CurrentCulture;
            CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
            try
            {
                CultureInfo culture = new CultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                using (OpenUsdSettingsDialog dialog = new OpenUsdSettingsDialog())
                {
                    string[] jointNames = new[] { "effort_joint", "passive_joint", "velocity_joint" };
                    UsdSimulationProfile profile = new UsdSimulationProfile();
                    foreach (string jointName in jointNames)
                    {
                        profile.JointDrives.Add(new UsdJointDriveProfile
                        {
                            Joint = jointName,
                            Mode = "position",
                            Stiffness = 10.0,
                            Damping = 1.0
                        });
                    }
                    dialog.LoadSettings(
                        profile,
                        jointNames.Select(name => new OpenUsdJointDescriptor
                        {
                            Name = name,
                            Type = "continuous",
                            EffortLimit = 3.0,
                            VelocityLimit = 2.0
                        }));

                    DataGridView grid = Assert.IsType<DataGridView>(
                        FindDescendant(dialog, "openUsdJointDriveGrid"));
                    Assert.Equal(3, grid.Rows.Count);
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        Assert.False(row.Cells["stiffnessColumn"].ReadOnly);
                        Assert.False(row.Cells["dampingColumn"].ReadOnly);
                        row.Cells["stiffnessColumn"].Value = "-1";
                        row.Cells["dampingColumn"].Value = "not-a-number";
                    }

                    UsdSimulationProfile ignored;
                    Assert.False(dialog.TryCaptureSettings(out ignored));
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        Assert.False(String.IsNullOrWhiteSpace(
                            row.Cells["stiffnessColumn"].ErrorText));
                        Assert.False(String.IsNullOrWhiteSpace(
                            row.Cells["dampingColumn"].ErrorText));
                    }

                    DataGridViewComboBoxCell effortMode =
                        Assert.IsType<DataGridViewComboBoxCell>(
                            grid.Rows[0].Cells["driveModeColumn"]);
                    effortMode.Value = effortMode.Items.Cast<object>().Single(
                        item => item.ToString().StartsWith(
                            "effort",
                            StringComparison.Ordinal));
                    Assert.True(grid.Rows[0].Cells["stiffnessColumn"].ReadOnly);
                    Assert.True(grid.Rows[0].Cells["dampingColumn"].ReadOnly);
                    Assert.Equal(String.Empty, grid.Rows[0].Cells["stiffnessColumn"].ErrorText);
                    Assert.Equal(String.Empty, grid.Rows[0].Cells["dampingColumn"].ErrorText);

                    DataGridViewComboBoxCell passiveMode =
                        Assert.IsType<DataGridViewComboBoxCell>(
                            grid.Rows[1].Cells["driveModeColumn"]);
                    passiveMode.Value = passiveMode.Items.Cast<object>().Single(
                        item => item.ToString().StartsWith(
                            "passive",
                            StringComparison.Ordinal));
                    Assert.True(grid.Rows[1].Cells["stiffnessColumn"].ReadOnly);
                    Assert.True(grid.Rows[1].Cells["dampingColumn"].ReadOnly);
                    Assert.Equal(String.Empty, grid.Rows[1].Cells["stiffnessColumn"].ErrorText);
                    Assert.Equal(String.Empty, grid.Rows[1].Cells["dampingColumn"].ErrorText);

                    DataGridViewComboBoxCell velocityMode =
                        Assert.IsType<DataGridViewComboBoxCell>(
                            grid.Rows[2].Cells["driveModeColumn"]);
                    velocityMode.Value = velocityMode.Items.Cast<object>().Single(
                        item => item.ToString().StartsWith(
                            "velocity",
                            StringComparison.Ordinal));
                    Assert.True(grid.Rows[2].Cells["stiffnessColumn"].ReadOnly);
                    Assert.False(grid.Rows[2].Cells["dampingColumn"].ReadOnly);
                    Assert.Equal(
                        "-1",
                        Convert.ToString(
                            grid.Rows[2].Cells["stiffnessColumn"].Value,
                            CultureInfo.InvariantCulture));
                    Assert.Equal(String.Empty, grid.Rows[2].Cells["stiffnessColumn"].ErrorText);
                    grid.Rows[2].Cells["dampingColumn"].Value = "2.5";

                    UsdSimulationProfile captured;
                    Assert.True(dialog.TryCaptureSettings(out captured));
                    Assert.Equal(2, captured.JointDrives.Count);
                    UsdJointDriveProfile effortDrive = captured.JointDrives.Single(
                        drive => drive.Mode == "effort");
                    UsdJointDriveProfile velocityDrive = captured.JointDrives.Single(
                        drive => drive.Mode == "velocity");
                    Assert.Null(effortDrive.Stiffness);
                    Assert.Null(effortDrive.Damping);
                    Assert.Equal(0.0, velocityDrive.Stiffness);
                    Assert.Equal(2.5, velocityDrive.Damping);
                }
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
                CultureInfo.CurrentUICulture = originalUiCulture;
            }
        }

        [Fact]
        public void TestModernCardsTabsAndUsageGuideShareResponsiveTheme()
        {
            AssemblyExportForm exportForm = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            using (UsageGuideForm guide = new UsageGuideForm())
            {
                try
                {
                    Assert.IsType<ModernTabControl>(
                        GetControl<TabControl>(exportForm, "modernJointSections"));
                    Assert.IsType<ModernCardPanel>(
                        GetControl<TableLayoutPanel>(exportForm, "modernPackageCard"));
                    Assert.Equal(6, ModernCardPanel.CornerRadius);

                    guide.ClientSize = new Size(760, 560);
                    guide.PerformLayout();
                    RichTextBox guideText = Assert.IsType<RichTextBox>(
                        FindDescendant(guide, "usageGuideTextBox"));
                    TableLayoutPanel guideCard = Assert.IsType<ModernCardPanel>(
                        FindDescendant(guide, "usageGuideCard"));
                    TableLayoutPanel footer = Assert.IsType<TableLayoutPanel>(
                        FindDescendant(guide, "usageGuideFooter"));
                    Button close = Assert.IsType<Button>(
                        FindDescendant(guide, "usageGuideCloseButton"));

                    Assert.True(guideText.ReadOnly);
                    Assert.False(guideText.TabStop);
                    Assert.Equal(DockStyle.Fill, guideCard.Dock);
                    Assert.False(guideCard.Bounds.IntersectsWith(footer.Bounds));
                    AssertContainedIn(close, footer);
                    Assert.Equal(1, footer.RowCount);
                    Assert.DoesNotContain(
                        Descendants(footer).OfType<Label>(),
                        label => label.Text.IndexOf(
                            "maintainer",
                            StringComparison.OrdinalIgnoreCase) >= 0 ||
                            label.Text.Contains("维护作者"));

                    guideText.SelectAll();
                    MethodInfo onShown = typeof(UsageGuideForm).GetMethod(
                        "OnShown",
                        BindingFlags.Instance | BindingFlags.NonPublic);
                    Assert.NotNull(onShown);
                    onShown.Invoke(guide, new object[] { EventArgs.Empty });
                    Assert.Equal(0, guideText.SelectionLength);
                    Assert.Same(close, guide.ActiveControl);

                    int firstLineLength = guideText.Text.IndexOf('\n');
                    guideText.Select(0, firstLineLength);
                    Assert.True(guideText.SelectionFont.Bold);
                    Assert.Equal(ModernWinFormsTheme.Accent, guideText.SelectionColor);
                }
                finally
                {
                    exportForm.Dispose();
                }
            }
        }

        [Fact]
        public void TestFirstModelPageSwitchReusesPrimedLayout()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                InvokePrivate(form, "PrimeModernPageLayouts");
                Control modelRoot = GetControl<Control>(form, "modernModelRoot");
                Control modelBody = GetControl<Control>(form, "modernModelBody");
                Control modelContent = GetControl<Control>(form, "modernModelContentPanel");
                int primedLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");

                ShowModernAssemblyPage(form, "Model");

                Assert.True((bool)GetPrivateField<object>(form, "modernPageShown"));
                Assert.Equal(
                    "Model",
                    GetPrivateField<object>(form, "modernActivePage").ToString());
                Assert.True(primedLayoutCount > 0);
                Assert.Equal(
                    primedLayoutCount,
                    (int)GetPrivateField<object>(
                        form,
                        "modernModelExplicitLayoutCount"));
                Assert.Equal(form.DisplayRectangle, modelRoot.Bounds);
                Assert.True(modelBody.ClientSize.Width > 0);
                Assert.True(modelBody.ClientSize.Height > 0);
                Assert.True(modelContent.ClientSize.Width > 0);
                Assert.True(modelContent.ClientSize.Height > 0);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestReturningToModelPageReusesTheCachedLayout()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1344, 812);
                ShowModernAssemblyPage(form, "Model");
                int firstLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");
                ShowModernAssemblyPage(form, "Link");
                ShowModernAssemblyPage(form, "Model");
                int returnedLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");

                Assert.True(firstLayoutCount > 0);
                Assert.Equal(firstLayoutCount, returnedLayoutCount);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModelPageResizeInvalidatesCachedLayoutOnce()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);

            try
            {
                form.ClientSize = new Size(1200, 720);
                InvokePrivate(form, "PrimeModernPageLayouts");
                ShowModernAssemblyPage(form, "Model");
                int primedLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");

                form.ClientSize = new Size(1344, 812);
                ShowModernAssemblyPage(form, "Link");
                ShowModernAssemblyPage(form, "Model");
                int resizedLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");
                ShowModernAssemblyPage(form, "Link");
                ShowModernAssemblyPage(form, "Model");

                Assert.Equal(primedLayoutCount + 1, resizedLayoutCount);
                Assert.Equal(
                    resizedLayoutCount,
                    (int)GetPrivateField<object>(
                        form,
                        "modernModelExplicitLayoutCount"));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestDynamicLinkStatusInvalidatesOnlyItsOwningTabPage()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                form.ClientSize = new Size(1344, 812);
                InvokePrivate(form, "PrimeModernPageLayouts");
                ModernTabControl sections = Assert.IsType<ModernTabControl>(
                    GetControl<TabControl>(form, "modernLinkSections"));
                TableLayoutPanel inertiaSection = Assert.IsType<TableLayoutPanel>(
                    FindDescendant(sections, "modernInertiaMatrixSection"));
                TableLayoutPanel collisionSection = Assert.IsType<TableLayoutPanel>(
                    FindDescendant(sections, "modernCollisionStrategySection"));
                TableLayoutPanel appearanceSection = Assert.IsType<TableLayoutPanel>(
                    FindDescendant(sections, "modernAppearanceColorSection"));
                Label collisionStatus = GetControl<Label>(
                    form,
                    "labelCollisionPreviewStatus");

                Assert.False(inertiaSection.AutoSize);
                Assert.False(collisionSection.AutoSize);
                Assert.False(appearanceSection.AutoSize);

                sections.InvalidatePageLayout(collisionStatus);

                Assert.False(inertiaSection.AutoSize);
                Assert.True(collisionSection.AutoSize);
                Assert.False(appearanceSection.AutoSize);

                collisionStatus.Text =
                    "Collision preview status with a deliberately long localized detail " +
                    "that must grow only the collision page layout.";
                sections.RebuildPageLayout(collisionStatus);

                Assert.False(inertiaSection.AutoSize);
                Assert.False(collisionSection.AutoSize);
                Assert.False(appearanceSection.AutoSize);
                Size measured = TextRenderer.MeasureText(
                    collisionStatus.Text,
                    collisionStatus.Font,
                    new Size(collisionStatus.Width, Int32.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                Assert.True(measured.Height <= collisionStatus.Height);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestModelPathChangeRebuildsThenReusesCachedLayout()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                form.ClientSize = new Size(1344, 812);
                InvokePrivate(form, "PrimeModernPageLayouts");
                int initialLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");
                TextBox packageName = GetControl<TextBox>(
                    form,
                    "textBoxRosPackageName");
                Label pathHint = GetControl<Label>(
                    form,
                    "labelRosPackageNameHint");
                TableLayoutPanel metadataGrid = Assert.IsType<TableLayoutPanel>(
                    FindDescendant(form, "modernPackageMetadataGrid"));
                Control packageCard = GetControl<Control>(form, "modernPackageCard");

                packageName.Text = new String('a', 96);
                int changedLayoutCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");
                InvokePrivate(form, "UpdateRosPackageNameHint");
                int repeatedUpdateCount = (int)GetPrivateField<object>(
                    form,
                    "modernModelExplicitLayoutCount");
                ShowModernAssemblyPage(form, "Model");
                ShowModernAssemblyPage(form, "Link");
                ShowModernAssemblyPage(form, "Model");

                Assert.Equal(initialLayoutCount + 1, changedLayoutCount);
                Assert.Equal(changedLayoutCount, repeatedUpdateCount);
                Assert.Equal(
                    repeatedUpdateCount,
                    (int)GetPrivateField<object>(
                        form,
                        "modernModelExplicitLayoutCount"));
                Assert.False(pathHint.AutoSize);
                Assert.True(pathHint.AutoEllipsis);
                AssertContainedIn(pathHint, metadataGrid);
                AssertContainedIn(packageName, metadataGrid);
                AssertContainedIn(
                    GetControl<TextBox>(form, "modernModelAuthorTextBox"),
                    metadataGrid);
                AssertContainedIn(metadataGrid, packageCard);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestJointTabsReuseControlsAndFooterButtonsShareGeometry()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();
                TabControl sections = GetControl<TabControl>(form, "modernJointSections");
                TextBox effort = GetControl<TextBox>(form, "textBoxLimitEffort");
                Font effortFont = effort.Font;
                int controlCount = CountDescendants(sections);

                for (int iteration = 0; iteration < 20; iteration++)
                {
                    sections.SelectedIndex = iteration % sections.TabPages.Count;
                    sections.PerformLayout();
                }

                Assert.Same(effortFont, effort.Font);
                Assert.Equal(controlCount, CountDescendants(sections));

                Button[] footerButtons = new Button[]
                {
                    GetControl<Button>(form, "buttonJointCancel"),
                    GetControl<Button>(form, "buttonJointNext"),
                    GetControl<Button>(form, "buttonLinksCancel"),
                    GetControl<Button>(form, "buttonLinksPrevious"),
                    GetControl<Button>(form, "modernLinkNextButton"),
                    GetControl<Button>(form, "modernModelCancelButton"),
                    GetControl<Button>(form, "modernModelPreviousButton"),
                    GetControl<Button>(form, "modernUsdSettingsButton"),
                    GetControl<Button>(form, "buttonLinksExportUrdfOnly"),
                    GetControl<Button>(form, "buttonLinksFinish")
                };
                int footerButtonHeight = footerButtons[0].Height;
                Assert.True(footerButtonHeight >= 36);
                Assert.All(footerButtons, button =>
                {
                    Assert.Equal(footerButtonHeight, button.Height);
                    Assert.Equal(0, button.Margin.Top);
                    Assert.Equal(0, button.Margin.Bottom);
                    Assert.NotNull(button.Region);
                });

                Control safetyCard = GetControl<Control>(form, "modernSafetyCard");
                TextBox lastInput = GetControl<TextBox>(form, "textBoxKVelocity");
                Rectangle lastBounds = BoundsRelativeTo(lastInput, safetyCard);
                Assert.True(
                    lastBounds.Bottom <= safetyCard.ClientSize.Height - safetyCard.Padding.Bottom,
                    String.Format(
                        CultureInfo.InvariantCulture,
                        "Last input bottom {0} exceeds card content bottom {1}.",
                        lastBounds.Bottom,
                        safetyCard.ClientSize.Height - safetyCard.Padding.Bottom));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestFunctionalInputSectionsKeepBottomBordersInsideTheirContainers()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                form.ClientSize = new Size(1344, 812);
                form.PerformLayout();

                ShowModernAssemblyPage(form, "Joint");
                TabControl jointSections = GetControl<TabControl>(
                    form,
                    "modernJointSections");
                for (int index = 0; index < jointSections.TabPages.Count; index++)
                {
                    jointSections.SelectedIndex = index;
                    jointSections.PerformLayout();
                }
                GetControl<CheckBox>(form, "MimicCheckBox").Checked = true;
                form.PerformLayout();

                ShowModernAssemblyPage(form, "Link");
                TabControl linkSections = GetControl<TabControl>(
                    form,
                    "modernLinkSections");
                for (int index = 0; index < linkSections.TabPages.Count; index++)
                {
                    linkSections.SelectedIndex = index;
                    linkSections.PerformLayout();
                }

                ShowModernAssemblyPage(form, "Model");
                form.PerformLayout();

                string[] inputContainers = new string[]
                {
                    "modernJointIdentityCard",
                    "modernReferenceGeometryCard",
                    "modernOriginCard",
                    "modernAxisCard",
                    "modernLimitsCard",
                    "modernCalibrationCard",
                    "modernDynamicsCard",
                    "modernSafetyCard",
                    "modernMimicCard",
                    "modernInertialOriginSection",
                    "modernInertiaMatrixSection",
                    "groupBox5",
                    "modernVisualOriginSection",
                    "modernCollisionStrategySection",
                    "groupBox4",
                    "modernAppearanceMaterialSection",
                    "modernAppearanceColorSection",
                    "modernPackageCard"
                };

                foreach (string containerName in inputContainers)
                {
                    AssertInputBordersStayInside(
                        GetControl<Control>(form, containerName));
                }

                string[] lastInputs = new string[]
                {
                    "textBoxJointYaw",
                    "textBoxAxisZ",
                    "textBoxLimitVelocity",
                    "textBoxCalibrationFalling",
                    "textBoxDamping",
                    "textBoxKVelocity",
                    "textBoxMimicOffset",
                    "textBoxInertialOriginYaw",
                    "textBoxIzz",
                    "modernModelAuthorTextBox"
                };
                foreach (string inputName in lastInputs)
                {
                    Control input = GetControl<Control>(form, inputName);
                    Assert.IsType<TableLayoutPanel>(input.Parent);
                    AssertControlBottomBorderStaysInside(input, input.Parent);
                }
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestInertiaSymmetryLabelsIdentifyBothTensorTerms()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                Assert.Equal(
                    "iyx = ixy",
                    GetControl<Label>(form, "labelInertiaIyx").Text);
                Assert.Equal(
                    "izx = ixz",
                    GetControl<Label>(form, "labelInertiaIzx").Text);
                Assert.Equal(
                    "izy = iyz",
                    GetControl<Label>(form, "labelInertiaIzy").Text);
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestMovingJointDefaultsApplyOnceAndClearedValuesRemainInvalid()
        {
            UrdfJoint joint = new UrdfJoint
            {
                Type = "continuous"
            };
            MethodInfo applyDefaults = typeof(AssemblyExportForm).GetMethod(
                "ApplyMissingRequiredJointLimitDefaults",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(applyDefaults);
            applyDefaults.Invoke(null, new object[] { joint });
            Assert.Equal(1.0, joint.Limit.Effort);
            Assert.Equal(1.0, joint.Limit.Velocity);

            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                ComboBox type = GetControl<ComboBox>(form, "comboBoxJointType");
                TextBox effort = GetControl<TextBox>(form, "textBoxLimitEffort");
                TextBox velocity = GetControl<TextBox>(form, "textBoxLimitVelocity");
                type.Text = ChineseUiText.JointTypeDisplay(
                    "continuous",
                    ChineseUiText.ShouldUseChinese());
                effort.Text = "1";
                velocity.Text = "1";

                effort.Text = String.Empty;
                velocity.Text = String.Empty;
                MethodInfo leave = typeof(AssemblyExportForm).GetMethod(
                    "JointRequiredLimitInputLeave",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(leave);
                leave.Invoke(form, new object[] { effort, EventArgs.Empty });
                leave.Invoke(form, new object[] { velocity, EventArgs.Empty });

                Assert.Equal(String.Empty, effort.Text);
                Assert.Equal(String.Empty, velocity.Text);
                Assert.False((bool)InvokePrivate(form, "ValidateJointLimitInputs"));
                ErrorProvider errors = GetPrivateField<ErrorProvider>(
                    form,
                    "jointLimitErrorProvider");
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(effort)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(velocity)));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestUnvisitedMovingJointDefaultsMissingValuesWithoutMaskingInvalidValues()
        {
            UrdfJoint joint = new UrdfJoint
            {
                Type = "continuous"
            };
            MethodInfo applyDefaults = typeof(AssemblyExportForm).GetMethod(
                "ApplyMissingRequiredJointLimitDefaults",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(applyDefaults);

            applyDefaults.Invoke(null, new object[] { joint });
            Assert.Equal(1.0, joint.Limit.Effort);
            Assert.Equal(1.0, joint.Limit.Velocity);
            Assert.False(joint.Limit.HasPositionBounds());

            joint.Limit.Effort = Double.NaN;
            joint.Limit.Velocity = 2.5;
            applyDefaults.Invoke(null, new object[] { joint });
            Assert.True(Double.IsNaN(joint.Limit.Effort));
            Assert.Equal(2.5, joint.Limit.Velocity);
        }

        [Fact]
        public void TestJointLimitValidationIsImmediateAndActionable()
        {
            AssemblyExportForm form = (AssemblyExportForm)
                Activator.CreateInstance(typeof(AssemblyExportForm), true);
            try
            {
                GetControl<ComboBox>(form, "comboBoxJointType").Text =
                    ChineseUiText.JointTypeDisplay(
                        "revolute",
                        ChineseUiText.ShouldUseChinese());
                TextBox lower = GetControl<TextBox>(form, "textBoxLimitLower");
                TextBox upper = GetControl<TextBox>(form, "textBoxLimitUpper");
                TextBox effort = GetControl<TextBox>(form, "textBoxLimitEffort");
                TextBox velocity = GetControl<TextBox>(form, "textBoxLimitVelocity");
                TextBox softLower = GetControl<TextBox>(form, "textBoxSoftLower");
                TextBox softUpper = GetControl<TextBox>(form, "textBoxSoftUpper");
                TextBox kVelocity = GetControl<TextBox>(form, "textBoxKVelocity");
                ErrorProvider errors = GetPrivateField<ErrorProvider>(
                    form,
                    "jointLimitErrorProvider");

                lower.Text = "2";
                upper.Text = "1";
                effort.Text = "0";
                velocity.Text = "NaN";
                softLower.Text = "3";
                softUpper.Text = "-1";
                kVelocity.Text = "Infinity";

                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(lower)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(upper)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(effort)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(velocity)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(softLower)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(softUpper)));
                Assert.False(String.IsNullOrWhiteSpace(errors.GetError(kVelocity)));

                lower.Text = "-2";
                upper.Text = "2";
                effort.Text = "3";
                velocity.Text = "4";
                softLower.Text = "-1";
                softUpper.Text = "1";
                kVelocity.Text = "8";

                Assert.True((bool)InvokePrivate(form, "ValidateJointLimitInputs"));
                Assert.All(
                    new Control[]
                    {
                        lower, upper, effort, velocity, softLower, softUpper, kVelocity
                    },
                    input => Assert.Equal(String.Empty, errors.GetError(input)));
            }
            finally
            {
                form.Dispose();
            }
        }

        [Fact]
        public void TestExportDiagnosticsRemainSearchableAndActionable()
        {
            ExportTargetValidationFinding finding =
                new ExportTargetValidationFinding(
                    "MODEL_LICENSE",
                    "ModelLicense",
                    "Model license is required for the selected output profiles.");
            string validationReport = ExportDiagnosticsDialog.FormatValidationFindings(
                new[] { finding },
                true,
                @"C:\logs\sw2urdf.log");

            Assert.Contains("[MODEL_LICENSE] ModelLicense", validationReport);
            Assert.Contains(finding.Message, validationReport);
            Assert.Contains("NOASSERTION", validationReport);
            Assert.Contains(@"C:\logs\sw2urdf.log", validationReport);

            ExportTargetValidationFinding targetRequired =
                new ExportTargetValidationFinding(
                    "TARGET_REQUIRED",
                    "Targets",
                    "Select at least one output target.");
            string englishTargetReport = ExportDiagnosticsDialog.FormatValidationFindings(
                new[] { targetRequired },
                false,
                null);
            string chineseTargetReport = ExportDiagnosticsDialog.FormatValidationFindings(
                new[] { targetRequired },
                true,
                null);
            Assert.Contains("SELECT AT LEAST ONE", englishTargetReport.ToUpperInvariant());
            Assert.Contains("至少勾选", chineseTargetReport);

            ExportTargetValidationFinding internalRos2Profile =
                new ExportTargetValidationFinding(
                    "ROS2_CONTROL_PROFILE",
                    "Ros2ControlProfileFile",
                    "Invalid internal profile.");
            Assert.Contains(
                "existing ros2_control JSON file",
                ExportDiagnosticsDialog.FormatValidationFindings(
                    new[] { internalRos2Profile },
                    false,
                    null));

            string failureReport = ExportDiagnosticsDialog.FormatFailure(
                "URDF export failed: ERROR JOINT_LIMIT $.joints[0].limit: " +
                "Moving one-axis Joint requires effort and velocity limits.",
                true,
                @"C:\logs\sw2urdf.log");
            Assert.Contains("JOINT_LIMIT", failureReport);
            Assert.Contains("$.joints[0].limit", failureReport);
            Assert.Contains("effort", failureReport);
            Assert.Contains("velocity", failureReport);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ComponentVisibilityFailureHasSpecificGuidanceWithoutInventingADataPath(bool chinese)
        {
            string report = ExportDiagnosticsDialog.FormatFailure(
                "URDF export failed: ERROR COMPONENT_VISIBILITY: Could not show components: chassis/wheel-1.",
                chinese, @"C:\logs\sw2urdf.log");
            Assert.Contains("COMPONENT_VISIBILITY", report);
            Assert.DoesNotContain("EXPORT_FAILED", report);
            Assert.Contains("chassis/wheel-1", report);
            Assert.Contains("URDF", report);
            Assert.Contains(chinese ? "无需删除" : "do not delete", report);
            Assert.DoesNotContain(chinese ? "数据位置:" : "Data path:", report);
            Assert.Contains(@"C:\logs\sw2urdf.log", report);
        }

        private static object InvokePrivate(
            AssemblyExportForm form,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = typeof(AssemblyExportForm).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(method);
            return method.Invoke(form, arguments);
        }

        private static void ShowModernAssemblyPage(
            AssemblyExportForm form,
            string pageName)
        {
            MethodInfo method = typeof(AssemblyExportForm).GetMethod(
                "ShowModernAssemblyPage",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(method);
            Type pageType = method.GetParameters()[0].ParameterType;
            method.Invoke(form, new object[] { Enum.Parse(pageType, pageName) });
        }

        private static T GetPrivateField<T>(
            AssemblyExportForm form,
            string fieldName)
            where T : class
        {
            FieldInfo field = typeof(AssemblyExportForm).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            T value = field.GetValue(form) as T;
            Assert.NotNull(value);
            return value;
        }

        private static bool ReadBooleanProperty(object target, string propertyName)
        {
            PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(property);
            return (bool)property.GetValue(target, null);
        }

        private static void AssertOptionalBooleanProperty(
            object target,
            string propertyName,
            bool expected)
        {
            PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
            {
                Assert.Equal(expected, (bool)property.GetValue(target, null));
            }
        }

        private static int CountDescendants(Control root)
        {
            int count = 1;
            foreach (Control child in root.Controls)
            {
                count += CountDescendants(child);
            }
            return count;
        }

        private static void AssertInputBordersStayInside(Control container)
        {
            Control[] inputs = Descendants(container)
                .Where(control =>
                    control is TextBoxBase ||
                    control is UpDownBase ||
                    control is ComboBox ||
                    control is DataGridView)
                .ToArray();
            Assert.NotEmpty(inputs);

            foreach (Control input in inputs)
            {
                AssertControlBottomBorderStaysInside(input, container);
            }
        }

        private static void AssertControlBottomBorderStaysInside(
            Control input,
            Control container)
        {
            int contentBottom = container.ClientSize.Height -
                Math.Max(1, container.Padding.Bottom);
            Rectangle bounds = BoundsRelativeTo(input, container);
            Assert.True(
                bounds.Bottom < contentBottom,
                String.Format(
                    CultureInfo.InvariantCulture,
                    "{0} bottom border is clipped by {1}: " +
                    "inputBottom={2}, contentBottom={3}, container={4}.",
                    input.Name,
                    container.Name,
                    bounds.Bottom,
                    contentBottom,
                    container.ClientRectangle));
        }

        private static System.Collections.Generic.IEnumerable<Control> Descendants(
            Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control descendant in Descendants(child))
                {
                    yield return descendant;
                }
            }
        }

        private static T GetControl<T>(AssemblyExportForm form, string fieldName)
            where T : Control
        {
            FieldInfo field = typeof(AssemblyExportForm).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null)
            {
                T fieldControl = field.GetValue(form) as T;
                Assert.NotNull(fieldControl);
                return fieldControl;
            }

            T descendant = FindDescendant(form, fieldName) as T;
            Assert.NotNull(descendant);
            return descendant;
        }

        private static T GetPrivateControl<T>(
            Form form,
            Type formType,
            string fieldName)
            where T : Control
        {
            FieldInfo field = formType.GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            T control = field.GetValue(form) as T;
            Assert.NotNull(control);
            return control;
        }

        private static bool IsDescendantOf(Control control, Control expectedParent)
        {
            for (Control parent = control.Parent; parent != null; parent = parent.Parent)
            {
                if (parent == expectedParent)
                {
                    return true;
                }
            }

            return false;
        }

        private static Control FindDescendant(Control root, string name)
        {
            if (root.Name == name)
            {
                return root;
            }

            foreach (Control child in root.Controls)
            {
                Control match = FindDescendant(child, name);
                if (match != null)
                {
                    return match;
                }
            }

            return null;
        }

        private static Rectangle BoundsRelativeTo(Control control, Control ancestor)
        {
            if (control == ancestor)
            {
                return new Rectangle(Point.Empty, control.Size);
            }

            Point location = control.Location;
            for (Control parent = control.Parent;
                parent != null;
                parent = parent.Parent)
            {
                if (parent == ancestor)
                {
                    return new Rectangle(location, control.Size);
                }
                location.Offset(parent.Location);
            }

            throw new InvalidOperationException(String.Format(
                CultureInfo.InvariantCulture,
                "{0} is not a descendant of {1}.",
                control.Name,
                ancestor.Name));
        }

        private static void AssertContainedIn(Control child, Control parent)
        {
            Rectangle bounds = BoundsRelativeTo(child, parent);
            Assert.True(
                parent.ClientRectangle.Contains(bounds),
                String.Format(
                    "{0} is outside {1}: child={2}, parent={3}.",
                    child.Name,
                    parent.Name,
                    bounds,
                    parent.ClientRectangle));
        }

        private static double ContrastRatio(Color first, Color second)
        {
            double firstLuminance = RelativeLuminance(first);
            double secondLuminance = RelativeLuminance(second);
            double lighter = Math.Max(firstLuminance, secondLuminance);
            double darker = Math.Min(firstLuminance, secondLuminance);
            return (lighter + 0.05D) / (darker + 0.05D);
        }

        private static double RelativeLuminance(Color color)
        {
            return 0.2126D * Linearize(color.R) +
                0.7152D * Linearize(color.G) +
                0.0722D * Linearize(color.B);
        }

        private static double Linearize(byte component)
        {
            double value = component / 255D;
            return value <= 0.04045D
                ? value / 12.92D
                : Math.Pow((value + 0.055D) / 1.055D, 2.4D);
        }

        private static void AssertCollisionPreviewDoesNotCoverColorControls(
            AssemblyExportForm form)
        {
            TabControl sections = GetControl<TabControl>(form, "modernLinkSections");
            sections.SelectedIndex = 1;
            sections.PerformLayout();
            Button previewButton = GetControl<Button>(form, "buttonShowCollisionPreview");
            Label previewStatus = GetControl<Label>(form, "labelCollisionPreviewStatus");
            TrackBar reduction = GetControl<TrackBar>(form, "trackBarMeshReduction");
            Label estimate = GetControl<Label>(form, "labelEstimatedMeshSize");
            GroupBox geometry = GetControl<GroupBox>(form, "groupBox4");
            geometry.PerformLayout();

            Assert.False(BoundsRelativeTo(previewButton, geometry).IntersectsWith(
                BoundsRelativeTo(previewStatus, geometry)));
            Assert.False(BoundsRelativeTo(reduction, geometry).IntersectsWith(
                BoundsRelativeTo(estimate, geometry)));

            sections.SelectedIndex = 2;
            sections.PerformLayout();
            DomainUpDown red = GetControl<DomainUpDown>(form, "domainUpDownRed");
            DomainUpDown blue = GetControl<DomainUpDown>(form, "domainUpDownBlue");
            DomainUpDown alpha = GetControl<DomainUpDown>(form, "domainUpDownAlpha");
            Panel appearance = GetControl<Panel>(form, "modernAppearancePanel");
            Panel colorPreview = GetControl<Panel>(form, "panelMaterialColorPreview");
            Button pickColor = GetControl<Button>(form, "buttonMaterialColorPick");
            Button automaticColors = GetControl<Button>(form, "buttonAutomaticLinkColors");
            appearance.PerformLayout();

            Assert.True(IsDescendantOf(red, appearance));
            Assert.True(IsDescendantOf(blue, appearance));
            Assert.True(IsDescendantOf(alpha, appearance));
            Assert.False(IsDescendantOf(previewButton, appearance));
            Assert.False(BoundsRelativeTo(colorPreview, appearance).IntersectsWith(
                BoundsRelativeTo(pickColor, appearance)));
            Assert.False(BoundsRelativeTo(pickColor, appearance).IntersectsWith(
                BoundsRelativeTo(automaticColors, appearance)));
        }

        private static void AssertJointFooterGeometry(AssemblyExportForm form)
        {
            Label firstNote = GetControl<Label>(form, "label4");
            Label secondNote = GetControl<Label>(form, "label27");
            Button nextButton = GetControl<Button>(form, "buttonJointNext");
            Button cancelButton = GetControl<Button>(form, "buttonJointCancel");
            TreeView jointTree = GetControl<TreeView>(form, "treeViewJointTree");
            Control footer = GetControl<Control>(form, "modernJointFooter");
            Rectangle firstNoteBounds = BoundsRelativeTo(firstNote, form);
            Rectangle secondNoteBounds = BoundsRelativeTo(secondNote, form);
            Rectangle nextBounds = BoundsRelativeTo(nextButton, form);
            Rectangle cancelBounds = BoundsRelativeTo(cancelButton, form);
            Rectangle treeBounds = BoundsRelativeTo(jointTree, form);
            Rectangle footerBounds = BoundsRelativeTo(footer, form);

            Assert.True(
                firstNoteBounds.Bottom <= secondNoteBounds.Top,
                String.Format("Joint footer lines overlap: {0} > {1}.",
                    firstNoteBounds.Bottom, secondNoteBounds.Top));
            Assert.False(firstNoteBounds.IntersectsWith(nextBounds));
            Assert.False(secondNoteBounds.IntersectsWith(nextBounds));
            Assert.False(firstNoteBounds.IntersectsWith(cancelBounds));
            Assert.False(secondNoteBounds.IntersectsWith(cancelBounds));
            Assert.True(
                treeBounds.Bottom <= footerBounds.Top,
                String.Format("Joint tree overlaps footer: {0} > {1}.",
                    treeBounds.Bottom, footerBounds.Top));
            Assert.True(
                footerBounds.Bottom <= form.ClientSize.Height,
                String.Format("Joint footer is clipped: {0} > {1}.",
                    footerBounds.Bottom, form.ClientSize.Height));
        }

        private static void AssertJointFooterTextFits(AssemblyExportForm form)
        {
            Label firstNote = GetControl<Label>(form, "label4");
            Label secondNote = GetControl<Label>(form, "label27");

            AssertWrappedLabelFits(firstNote, form.ClientSize.Width - 12);
            AssertWrappedLabelFits(secondNote, form.ClientSize.Width - 12);
        }

        private static void AssertWrappedLabelFits(Label label, int maxRight)
        {
            Size measured = TextRenderer.MeasureText(
                label.Text ?? "",
                label.Font,
                new Size(label.Width, Int32.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            Assert.True(
                BoundsRelativeTo(label, label.FindForm()).Right <= maxRight,
                String.Format("{0} is clipped horizontally: right {1}, max {2}.",
                    label.Name,
                    BoundsRelativeTo(label, label.FindForm()).Right,
                    maxRight));
            Assert.True(
                measured.Height <= label.Height,
                String.Format(
                    "{0} is clipped vertically: preferred {1}, actual {2}, " +
                    "width {3}, maximum {4}, control chain {5}.",
                    label.Name,
                    measured.Height,
                    label.Height,
                    label.Width,
                    label.MaximumSize,
                    DescribeControlChain(label)));
        }

        private static string DescribeControlChain(Control control)
        {
            string result = String.Empty;
            for (Control current = control; current != null; current = current.Parent)
            {
                if (result.Length > 0)
                {
                    result += " <- ";
                }
                result += String.Format(
                    CultureInfo.InvariantCulture,
                    "{0}[w={1},cw={2},dock={3},auto={4}]",
                    String.IsNullOrWhiteSpace(current.Name)
                        ? current.GetType().Name
                        : current.Name,
                    current.Width,
                    current.ClientSize.Width,
                    current.Dock,
                    current.AutoSize);
            }
            return result;
        }

        private static void AssertMimicControlsDoNotOverlapFooter(AssemblyExportForm form)
        {
            TabControl sections = GetControl<TabControl>(form, "modernJointSections");
            sections.SelectedIndex = 2;
            sections.PerformLayout();
            CheckBox mimicCheckBox = GetControl<CheckBox>(form, "MimicCheckBox");
            mimicCheckBox.Checked = true;
            form.PerformLayout();

            Control mimicCard = GetControl<Control>(form, "modernMimicCard");
            Panel jointContent = GetControl<Panel>(form, "modernJointContentPanel");
            Control[] mimicControls = new Control[]
            {
                mimicCheckBox,
                GetControl<Label>(form, "MimicJointLabel"),
                GetControl<ComboBox>(form, "MimicJointComboBox"),
                GetControl<Label>(form, "MimicMultiplierLabel"),
                GetControl<TextBox>(form, "textBoxMimicMultiplier"),
                GetControl<Label>(form, "MimicOffsetLabel"),
                GetControl<TextBox>(form, "textBoxMimicOffset"),
                GetControl<Label>(form, "MimicEquationLabel")
            };

            foreach (Control mimicControl in mimicControls)
            {
                Assert.True(IsDescendantOf(mimicControl, mimicCard));
            }
            Assert.True(IsDescendantOf(mimicCard, jointContent));

            TextBox offsetBox = GetControl<TextBox>(form, "textBoxMimicOffset");
            Label equation = GetControl<Label>(form, "MimicEquationLabel");
            Rectangle offsetBounds = BoundsRelativeTo(offsetBox, mimicCard);
            Rectangle equationBounds = BoundsRelativeTo(equation, mimicCard);
            Assert.True(
                !equationBounds.IntersectsWith(offsetBounds),
                String.Format(
                    "Mimic equation overlaps offset input: equation={0}, offset={1}.",
                    equationBounds,
                    offsetBounds));
            AssertWrappedLabelFits(equation, form.ClientSize.Width - 12);
        }

        private static void AssertFooterButtonsFitText(AssemblyExportForm form)
        {
            Button[] buttons = new Button[]
            {
                GetControl<Button>(form, "buttonJointCancel"),
                GetControl<Button>(form, "buttonJointNext"),
                GetControl<Button>(form, "buttonLinksCancel"),
                GetControl<Button>(form, "buttonLinksPrevious"),
                GetControl<Button>(form, "modernLinkNextButton"),
                GetControl<Button>(form, "modernModelCancelButton"),
                GetControl<Button>(form, "modernModelPreviousButton"),
                GetControl<Button>(form, "modernUsdSettingsButton"),
                GetControl<Button>(form, "buttonLinksExportUrdfOnly"),
                GetControl<Button>(form, "buttonLinksFinish")
            };

            foreach (Button button in buttons)
            {
                // A non-AutoSize Button can report its existing bounds as its
                // preferred size. Measure glyphs instead of accepting that tautology.
                Size text = TextRenderer.MeasureText(button.Text ?? String.Empty, button.Font);
                Size preferred = new Size(text.Width + button.Padding.Horizontal,
                    text.Height + button.Padding.Vertical);
                Assert.True(
                    preferred.Width <= button.Width,
                    String.Format("{0} text is clipped horizontally: preferred {1}, actual {2}.",
                        button.Name, preferred.Width, button.Width));
                Assert.True(
                    preferred.Height <= button.Height,
                    String.Format("{0} text is clipped vertically: preferred {1}, actual {2}.",
                        button.Name, preferred.Height, button.Height));
            }
        }

        private static void AssertFooterTabOrder(AssemblyExportForm form)
        {
            Assert.Equal(0, GetControl<Button>(form, "buttonJointCancel").TabIndex);
            Assert.Equal(1, GetControl<Button>(form, "buttonJointNext").TabIndex);
            Assert.Equal(0, GetControl<Button>(form, "buttonLinksCancel").TabIndex);
            Assert.Equal(1, GetControl<Button>(form, "buttonLinksPrevious").TabIndex);
            Assert.Equal(2, GetControl<Button>(form, "modernLinkNextButton").TabIndex);
            Assert.Equal(0, GetControl<Button>(form, "modernModelCancelButton").TabIndex);
            Assert.Equal(1, GetControl<Button>(form, "modernModelPreviousButton").TabIndex);
            Assert.Equal(2, GetControl<Button>(form, "modernUsdSettingsButton").TabIndex);
            Assert.Equal(3, GetControl<Button>(form, "buttonLinksExportUrdfOnly").TabIndex);
            Assert.Equal(4, GetControl<Button>(form, "buttonLinksFinish").TabIndex);
        }

        private static void AssertEditorTabOrder(AssemblyExportForm form)
        {
            Assert.True(
                GetControl<TextBox>(form, "textBoxJointName").TabIndex <
                GetControl<ComboBox>(form, "comboBoxJointType").TabIndex);
            Assert.True(
                GetControl<ComboBox>(form, "comboBoxOrigin").TabIndex <
                GetControl<ComboBox>(form, "comboBoxAxis").TabIndex);
            Assert.True(
                GetControl<TextBox>(form, "textBoxMass").TabIndex <
                GetControl<Button>(form, "buttonShowInertiaPreview").TabIndex);
            Assert.True(
                GetControl<ComboBox>(form, "comboBoxCollisionStrategy").TabIndex <
                GetControl<Button>(form, "buttonShowCollisionPreview").TabIndex);
        }

        private static void AssertInertiaMatrixMirrors(AssemblyExportForm form)
        {
            TabControl sections = GetControl<TabControl>(form, "modernLinkSections");
            sections.SelectedIndex = 0;
            sections.PerformLayout();
            TextBox ixy = GetControl<TextBox>(form, "textBoxIxy");
            TextBox ixz = GetControl<TextBox>(form, "textBoxIxz");
            TextBox iyz = GetControl<TextBox>(form, "textBoxIyz");
            TextBox iyxMirror = GetControl<TextBox>(form, "textBoxIyxMirror");
            TextBox izxMirror = GetControl<TextBox>(form, "textBoxIzxMirror");
            TextBox izyMirror = GetControl<TextBox>(form, "textBoxIzyMirror");
            TextBox iyy = GetControl<TextBox>(form, "textBoxIyy");
            TextBox izz = GetControl<TextBox>(form, "textBoxIzz");
            Button previewButton = GetControl<Button>(form, "buttonShowInertiaPreview");
            GroupBox inertia = GetControl<GroupBox>(form, "groupBox5");
            inertia.PerformLayout();

            ixy.Text = "1.2e-6";
            ixz.Text = "-2.3e-6";
            iyz.Text = "3.4e-6";

            Assert.True(iyxMirror.ReadOnly);
            Assert.True(izxMirror.ReadOnly);
            Assert.True(izyMirror.ReadOnly);
            Assert.False(iyxMirror.TabStop);
            Assert.False(izxMirror.TabStop);
            Assert.False(izyMirror.TabStop);
            Assert.Equal(ixy.Text, iyxMirror.Text);
            Assert.Equal(ixz.Text, izxMirror.Text);
            Assert.Equal(iyz.Text, izyMirror.Text);
            Assert.True(
                BoundsRelativeTo(iyxMirror, inertia).Right <
                BoundsRelativeTo(iyy, inertia).Left);
            Assert.True(
                BoundsRelativeTo(izxMirror, inertia).Right <
                BoundsRelativeTo(izyMirror, inertia).Left);
            Assert.True(
                BoundsRelativeTo(izyMirror, inertia).Right <
                BoundsRelativeTo(izz, inertia).Left);
            Assert.True(
                BoundsRelativeTo(izz, inertia).Bottom <
                BoundsRelativeTo(previewButton, inertia).Top);
        }
    }
}
