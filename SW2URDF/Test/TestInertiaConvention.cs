using MathNet.Numerics.LinearAlgebra;
using SW2URDF.URDF;
using SW2URDF.URDFExport;
using SW2URDF.Utilities;
using System;
using System.Linq;
using Xunit;

namespace SW2URDF.Test
{
    public class TestInertiaConvention
    {
        [Theory]
        [InlineData(true, -1)]
        [InlineData(false, 1)]
        public void J2TensorMatchesNativePrincipalMomentsAndOccurrenceRotation(bool usesPositiveNotation, int sign)
        {
            // SW 2026 SP0 IMassProperty2 measurements from the J2 part and its assembly occurrence.
            const double mass = 0.10534532694389806;
            double[] part =
            {
                0.000157266937534711, sign * 1.22213926520729e-11, sign * 2.83091118642848e-10,
                sign * 1.22213926520729e-11, 1.19714014703298e-5, sign * -3.53920324523526e-10,
                sign * 2.83091118642848e-10, sign * -3.53920324523526e-10, 0.000157077642400394
            };
            double[] assembly =
            {
                3.5090055904562539e-5, sign * 4.9960826590847354e-5, sign * -1.8107574661481786e-5,
                sign * 4.9960826590847354e-5, 0.00013683613249147462, sign * 7.4163861000344241e-6,
                sign * -1.8107574661481786e-5, sign * 7.4163861000344241e-6, 0.00015438979300939781
            };
            var partToAssembly = Matrix<double>.Build.DenseOfArray(new double[,]
            {
                { -0.370923202110722, -0.916982945564331, 0.146827298824478, 0.0203270748191712 },
                { -0.927029964136689, 0.374987260573916, 0, 0.152500254788521 },
                { -0.0550583665636586, -0.136113305563542, -0.989162142583261, 0.00272226611127084 },
                { 0, 0, 0, 1 }
            });

            SolidWorksMassPropertyReader.NormalizeMoment(part, usesPositiveNotation);
            SolidWorksMassPropertyReader.NormalizeMoment(assembly, usesPositiveNotation);
            var rotated = MassPropertyFrameConverter.Convert(
                new MassPropertySnapshot(mass, new double[3], part),
                partToAssembly, Matrix<double>.Build.DenseIdentity(4));
            for (int index = 0; index < assembly.Length; index++)
                Assert.InRange(Math.Abs(rotated.Moment[index] - assembly[index]), 0, 1e-14);

            var inertia = new Inertia();
            inertia.SetUrdfMomentMatrix(assembly);
            AssertPrincipalMomentsMatch(inertia, mass, new[]
            {
                1.1971401469465586e-5, 0.00015707764197788875, 0.00015726693795808025
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void AutomaticBaseFramePreservesTheLegacyAxes(bool zIsUp)
        {
            double[] frame = ExportHelper.AutomaticBaseFrameData(zIsUp);
            var expected = MathOps.GetRotation(new[] { zIsUp ? -Math.PI / 2 : 0.0, 0.0, 0.0 });

            Assert.Equal(16, frame.Length);
            for (int column = 0; column < 3; column++)
            {
                for (int row = 0; row < 3; row++)
                {
                    Assert.Equal(expected[row, column], frame[column * 3 + row], 10);
                }
            }
            Assert.Equal(new[] { 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0 }, frame.Skip(9));
        }

        [Fact]
        public void AutomaticBaseFrameDoesNotReplaceChildOrExplicitReferences()
        {
            Link root = new Link();
            var automatic = CadFeatureReference.Automatic(ReferenceGeometryKind.CoordinateSystem);
            var explicitFrame = CadFeatureReference.ExplicitRoot(
                ReferenceGeometryKind.CoordinateSystem, new byte[] { 1 });

            Assert.True(ExportHelper.UsesAutomaticBaseFrame(root, automatic));
            Assert.False(ExportHelper.UsesAutomaticBaseFrame(new Link(root), automatic));
            Assert.False(ExportHelper.UsesAutomaticBaseFrame(root, explicitFrame));
            Assert.False(ExportHelper.UsesAutomaticBaseFrame(
                root, CadFeatureReference.Automatic(ReferenceGeometryKind.Axis)));
        }

        [Fact]
        public void TestSolidWorksMomentProductsArePreservedForUrdf()
        {
            double[] solidWorksMoment =
            {
                1.0, 0.2, -0.3,
                0.2, 2.0, 0.4,
                -0.3, 0.4, 3.0
            };

            double[] urdfMoment =
                ExportHelper.ConvertSolidWorksMomentToUrdfConvention(solidWorksMoment);

            Assert.Equal(1.0, urdfMoment[0], 10);
            Assert.Equal(0.2, urdfMoment[1], 10);
            Assert.Equal(-0.3, urdfMoment[2], 10);
            Assert.Equal(2.0, urdfMoment[3], 10);
            Assert.Equal(0.4, urdfMoment[4], 10);
            Assert.Equal(3.0, urdfMoment[5], 10);
        }

        [Fact]
        public void TestInertiaSetMomentMatrixMatchesValidationConvention()
        {
            double[] solidWorksMoment =
            {
                0.011, -0.002, 0.003,
                -0.002, 0.022, -0.004,
                0.003, -0.004, 0.033
            };

            double[] expected =
                ExportHelper.ConvertSolidWorksMomentToUrdfConvention(solidWorksMoment);
            Inertia inertia = new Inertia();

            inertia.SetMomentMatrix(solidWorksMoment);

            Assert.Equal(expected[0], inertia.Ixx, 10);
            Assert.Equal(expected[1], inertia.Ixy, 10);
            Assert.Equal(expected[2], inertia.Ixz, 10);
            Assert.Equal(expected[3], inertia.Iyy, 10);
            Assert.Equal(expected[4], inertia.Iyz, 10);
            Assert.Equal(expected[5], inertia.Izz, 10);
        }

        [Fact]
        public void TestUrdfMomentMatrixSetterDoesNotFlipProductsOfInertia()
        {
            Inertia inertia = new Inertia();
            double[] urdfMoment =
            {
                1.0, 0.25, -0.1,
                0.25, 2.0, 0.3,
                -0.1, 0.3, 3.0
            };

            inertia.SetUrdfMomentMatrix(urdfMoment);

            Assert.Equal(0.25, inertia.Ixy, 10);
            Assert.Equal(-0.1, inertia.Ixz, 10);
            Assert.Equal(0.3, inertia.Iyz, 10);
        }

        [Fact]
        public void TestMappedSolidWorksTensorRetainsApiPrincipalMoments()
        {
            double[] apiMoment =
            {
                0.00234644857189018, -0.000373959249444624, -0.000421009451907641,
                -0.000373959249444624, 0.00287861626172314, 0.000275437637214335,
                -0.000421009451907641, 0.000275437637214335, 0.00168955066821846
            };
            double[] apiPrincipalMoments =
            {
                0.00147824918912377,
                0.00223316012761648,
                0.00320320618509152
            };
            Inertia inertia = new Inertia();
            inertia.SetSolidWorksMomentMatrix(apiMoment);

            AssertPrincipalMomentsMatch(
                inertia,
                0.9017122387702872,
                apiPrincipalMoments);
        }

        [Fact]
        public void TestMeshOriginLocalizationDoesNotMutateInertia()
        {
            Link link = new Link();
            link.Inertial.Inertia.SetUrdfMomentMatrix(new double[]
            {
                1.0, 0.25, 0.0,
                0.25, 2.0, 0.0,
                0.0, 0.0, 3.0
            });

            ExportHelper.LocalizeVisualAndCollision(
                link,
                MathOps.GetTransformation(
                    new double[] { 1, 2, 3 },
                    new double[] { 0, 0, Math.PI / 4.0 }));

            Assert.Equal(1.0, link.Inertial.Inertia.Ixx, 10);
            Assert.Equal(0.25, link.Inertial.Inertia.Ixy, 10);
            Assert.Equal(2.0, link.Inertial.Inertia.Iyy, 10);
            Assert.Equal(3.0, link.Inertial.Inertia.Izz, 10);
        }

        [Fact]
        public void TestInertiaValidationRejectsWrongOffDiagonalSign()
        {
            ExportHelper.InertialValidationRow row =
                new ExportHelper.InertialValidationRow(
                    "ixy",
                    "kg*m^2",
                    2.0e-4,
                    -2.0e-4);

            Assert.False(row.Passed);
        }

        [Fact]
        public void TestInertialValidationCsvEscapesFieldsAndKeepsErrors()
        {
            ExportHelper.InertialValidationRow row =
                new ExportHelper.InertialValidationRow(
                    "mass",
                    "kg",
                    1.25,
                    1.5);
            ExportHelper.InertialValidationRecord record =
                new ExportHelper.InertialValidationRecord(
                    "base,link",
                    "Origin \"global\"",
                    row);

            string csv = ExportHelper.BuildInertialValidationCsv(new[] { record });

            Assert.Contains(
                "link,coordinate_system,quantity,unit,solidworks_expected,urdf_value,absolute_error,relative_error_percent,status,check_type,message",
                csv);
            Assert.Contains(
                "\"base,link\",\"Origin \"\"global\"\"\",mass,kg,1.25,1.5,0.25,20,FAIL,numeric,",
                csv);
        }

        [Fact]
        public void TestPhysicalInertiaDiagnosticsRejectTriangleInequality()
        {
            Link link = new Link();
            link.Name = "thin_bad_link";
            link.Inertial.Mass.Value = 1.0;
            link.Inertial.Inertia.Ixx = 10.0;
            link.Inertial.Inertia.Iyy = 1.0;
            link.Inertial.Inertia.Izz = 1.0;

            var rows = ExportHelper.BuildPhysicalInertiaValidationRows(link);

            Assert.Contains(rows, row =>
                row.Quantity == "inertia.positive_definite" &&
                row.Status == "PASS");
            Assert.Contains(rows, row =>
                row.Quantity == "principal_moments.triangle_inequality" &&
                row.Status == "FAIL");
            Assert.Contains(rows, row =>
                row.Quantity == "ellipsoid.display" &&
                row.CheckType == "display" &&
                row.Status == "WARN" &&
                row.Message.Contains("physical inertia is invalid"));
        }

        [Fact]
        public void TestPhysicalInertiaDiagnosticsWarnForMagnitudeAnomalies()
        {
            Link link = new Link();
            link.Name = "tiny_mass_link";
            link.Inertial.Mass.Value = 1e-12;
            link.Inertial.Inertia.Ixx = 1e-12;
            link.Inertial.Inertia.Iyy = 1e-12;
            link.Inertial.Inertia.Izz = 1e-12;

            var rows = ExportHelper.BuildPhysicalInertiaValidationRows(link);

            ExportHelper.InertialValidationRow massMagnitude =
                rows.First(row => row.Quantity == "mass.magnitude");
            Assert.Equal("magnitude", massMagnitude.CheckType);
            Assert.Equal("WARN", massMagnitude.Status);
            Assert.True(massMagnitude.Passed);
        }

        [Fact]
        public void TestInertialValidationCsvWritesDiagnosticFields()
        {
            ExportHelper.InertialValidationRow row =
                ExportHelper.InertialValidationRow.Diagnostic(
                    "ellipsoid.display",
                    "display",
                    "WARN",
                    "display failed, physical inertia passed");
            ExportHelper.InertialValidationRecord record =
                new ExportHelper.InertialValidationRecord(
                    "base_link",
                    "Origin_global",
                    row);

            string csv = ExportHelper.BuildInertialValidationCsv(new[] { record });

            Assert.Contains(
                "base_link,Origin_global,ellipsoid.display,,,,,,WARN,display,\"display failed, physical inertia passed\"",
                csv);
        }

        [Fact]
        public void TestExportGuardRejectsCenterOfMassOutsideSelectedGeometry()
        {
            ExportHelper.InertialValidationRecord record =
                new ExportHelper.InertialValidationRecord(
                    "front_left_link",
                    "Origin_front_left_joint",
                    ExportHelper.InertialValidationRow.Diagnostic(
                        "origin.within_selected_geometry_bounds",
                        "geometry",
                        "FAIL",
                        "COM is outside the selected geometry."));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
                ExportHelper.EnsureNoBlockingInertialFailures(new[] { record }));

            Assert.Contains("front_left_link", error.Message);
        }

        [Fact]
        public void TestExportGuardAllowsValidCenterOfMass()
        {
            ExportHelper.InertialValidationRecord record =
                new ExportHelper.InertialValidationRecord(
                    "front_left_link",
                    "Origin_front_left_joint",
                    ExportHelper.InertialValidationRow.Diagnostic(
                        "origin.within_selected_geometry_bounds",
                        "geometry",
                        "PASS",
                        "COM is inside the selected geometry."));

            ExportHelper.EnsureNoBlockingInertialFailures(new[] { record });
        }

        private static void AssertPrincipalMomentsMatch(
            Inertia inertia,
            double mass,
            double[] apiPrincipalMoments)
        {
            Assert.True(
                InertiaEllipsoid.TryCreate(
                    mass,
                    inertia,
                    out InertiaEllipsoid ellipsoid,
                    out string error),
                error);

            double[] mappedPrincipalMoments = ellipsoid.PrincipalMoments
                .OrderBy(value => value)
                .ToArray();
            double[] expectedPrincipalMoments = apiPrincipalMoments
                .OrderBy(value => value)
                .ToArray();
            double scale = Math.Max(1e-12, expectedPrincipalMoments.Max());
            for (int i = 0; i < expectedPrincipalMoments.Length; i++)
            {
                Assert.True(
                    Math.Abs(mappedPrincipalMoments[i] - expectedPrincipalMoments[i]) <=
                    scale * 1e-9,
                    string.Format(
                        "Principal moment {0} differs: mapped={1:G17}, api={2:G17}",
                        i,
                        mappedPrincipalMoments[i],
                        expectedPrincipalMoments[i]));
            }
        }

    }
}
