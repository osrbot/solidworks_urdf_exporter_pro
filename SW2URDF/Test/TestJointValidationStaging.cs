using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading;
using SW2URDF.UI;
using SW2URDF.URDF;
using SW2URDF.URDFExport;
using Xunit;

namespace SW2URDF.Test
{
    public class TestJointValidationStaging
    {
        private static LinkNode CreateTwoLinkTree(string jointType, bool populateBounds, bool populateMotorLimits)
        {
            Link baseLink = new Link(null) { Name = "base_link" };
            Link childLink = new Link(baseLink) { Name = "shoulder_link" };
            childLink.Joint.Name = "joint1";
            childLink.Joint.Type = jointType;
            childLink.Joint.Parent.Name = "base_link";
            childLink.Joint.Child.Name = "shoulder_link";
            childLink.Joint.Axis.SetXYZ(new[] { 0.0, 0.0, 1.0 });
            if (populateBounds)
            {
                childLink.Joint.Limit.Lower = -2.0;
                childLink.Joint.Limit.Upper = 2.0;
            }
            if (populateMotorLimits)
            {
                childLink.Joint.Limit.Effort = 3.5;
                childLink.Joint.Limit.Velocity = 4.2;
            }
            LinkNode root = new LinkNode(baseLink);
            root.Nodes.Add(new LinkNode(childLink));
            return root;
        }

        private static void WithUiCulture(string cultureName, Action action)
        {
            CultureInfo previousUi = Thread.CurrentThread.CurrentUICulture;
            CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
                Thread.CurrentThread.CurrentUICulture = culture;
                Thread.CurrentThread.CurrentCulture = culture;
                action();
            }
            finally
            {
                Thread.CurrentThread.CurrentUICulture = previousUi;
                Thread.CurrentThread.CurrentCulture = previousCulture;
            }
        }

        [Fact]
        public void BuildStageValidationAllowsMissingEditableLimitsAndDirtyLimitsSoUserCanEnterEditor()
        {
            MethodInfo buildDataMethod = typeof(ExportHelper).GetMethod(
                "FindJointBuildDataError",
                BindingFlags.NonPublic | BindingFlags.Static);
            MethodInfo buildCompMethod = typeof(ExportHelper).GetMethod(
                "FindJointBuildComputationError",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(buildDataMethod);
            Assert.NotNull(buildCompMethod);

            // Case 1: Revolute joint with SolidWorks limit mate bounds, but missing effort/velocity
            LinkNode treeWithBoundsOnly = CreateTwoLinkTree("revolute", true, false);
            Assert.Equal(string.Empty, (string)buildDataMethod.Invoke(null, new object[] { treeWithBoundsOnly }));
            Assert.Equal(string.Empty, (string)buildCompMethod.Invoke(null, new object[] { treeWithBoundsOnly }));

            // Case 2: Revolute joint with no SolidWorks limit mate (JointLimitsDirty = true, missing lower/upper/effort/velocity)
            LinkNode treeWithNoLimitMate = CreateTwoLinkTree("revolute", false, false);
            ((LinkNode)treeWithNoLimitMate.Nodes[0]).Link.JointLimitsDirty = true;
            Assert.Equal(string.Empty, (string)buildDataMethod.Invoke(null, new object[] { treeWithNoLimitMate }));
            Assert.Equal(string.Empty, (string)buildCompMethod.Invoke(null, new object[] { treeWithNoLimitMate }));

            // Case 3: Structural kinematics error STILL blocks entering the editor
            ((LinkNode)treeWithNoLimitMate.Nodes[0]).Link.JointKinematicsDirty = true;
            Assert.NotEqual(string.Empty, (string)buildCompMethod.Invoke(null, new object[] { treeWithNoLimitMate }));

            // Case 4: Invalid zero motion axis STILL blocks entering the editor
            LinkNode treeWithZeroAxis = CreateTwoLinkTree("revolute", true, true);
            ((LinkNode)treeWithZeroAxis.Nodes[0]).Link.Joint.Axis.SetXYZ(new[] { 0.0, 0.0, 0.0 });
            Assert.NotEqual(string.Empty, (string)buildDataMethod.Invoke(null, new object[] { treeWithZeroAxis }));
        }

        [Theory]
        [InlineData("en-US", "effort", "velocity")]
        [InlineData("zh-CN", "effort（最大力/力矩）", "velocity（最大速度）")]
        public void FinalExportValidationReportsExactMissingFieldsInEnglishAndChinese(
            string culture,
            string expectedEffort,
            string expectedVelocity)
        {
            WithUiCulture(culture, () =>
            {
                LinkNode root = CreateTwoLinkTree("revolute", true, false);
                Link baseLink = root.RebuildLink();

                string error = ExportHelper.ValidateJointsForFinalExport(baseLink);
                Assert.Contains("joint1", error);
                Assert.Contains(expectedEffort, error);
                Assert.Contains(expectedVelocity, error);

                Link childLink = baseLink.Children[0];
                childLink.Joint.Limit.Effort = 3.5;
                childLink.Joint.Limit.Velocity = 4.2;
                Assert.Equal(string.Empty, ExportHelper.ValidateJointsForFinalExport(baseLink));
            });
        }

        [Theory]
        [InlineData("en-US", "lower", "upper")]
        [InlineData("zh-CN", "lower（下限）", "upper（上限）")]
        public void FinalExportValidationReportsMissingLowerAndUpperWhenNoLimitMateExists(
            string culture,
            string expectedLower,
            string expectedUpper)
        {
            WithUiCulture(culture, () =>
            {
                LinkNode root = CreateTwoLinkTree("revolute", false, true);
                Link baseLink = root.RebuildLink();

                string error = ExportHelper.ValidateJointsForFinalExport(baseLink);
                Assert.Contains("joint1", error);
                Assert.Contains(expectedLower, error);
                Assert.Contains(expectedUpper, error);
            });
        }

        [Fact]
        public void FinalExportValidationAllowsContinuousJointWithoutPositionBounds()
        {
            LinkNode root = CreateTwoLinkTree("continuous", false, false);
            Link baseLink = root.RebuildLink();
            Assert.Equal(string.Empty, ExportHelper.ValidateJointsForFinalExport(baseLink));
        }

        [Theory]
        [InlineData("en-US", "effort", "velocity")]
        [InlineData("zh-CN", "effort", "velocity")]
        public void AssemblyExportFormValidationReportsSpecificMissingFieldsWithoutFabricatingDefaults(
            string culture,
            string expectedEffort,
            string expectedVelocity)
        {
            WithUiCulture(culture, () =>
            {
                LinkNode root = CreateTwoLinkTree("revolute", true, false);
                AssemblyExportForm form = (AssemblyExportForm)
                    Activator.CreateInstance(typeof(AssemblyExportForm), true);
                try
                {
                    MethodInfo checkMethod = typeof(AssemblyExportForm).GetMethod(
                        "CheckJointsForErrors",
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new[] { typeof(LinkNode) },
                        null);
                    Assert.NotNull(checkMethod);

                    string errors = (string)checkMethod.Invoke(form, new object[] { root });
                    Assert.Contains("joint1", errors);
                    Assert.Contains(expectedEffort, errors);
                    Assert.Contains(expectedVelocity, errors);

                    Link child = ((LinkNode)root.Nodes[0]).Link;
                    List<string> missing = child.Joint.GetMissingRequiredFieldNames(true);
                    Assert.Contains("effort", missing);
                    Assert.Contains("velocity", missing);
                }
                finally
                {
                    form.Dispose();
                }
            });
        }
    }
}
