using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SW2URDF.URDF;
using SW2URDF.URDFExport;
using SW2URDF.Utilities;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using Xunit;

namespace SW2URDF.Test
{
    [Trait("Category", "LiveSolidWorks")]
    public class TestSolidWorksInertiaApiIntegration
    {
        [Fact]
        public void TestApiTensorEigenvaluesMatchApiPrincipalMoments()
        {
            RequireLiveSolidWorksOptIn();

            SldWorks swApp = null;
            ModelDoc2 model = null;
            MathUtility mathUtility = null;
            MathTransform coordinateSystem = null;
            MassProperty massProperty = null;
            try
            {
                swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                model = (ModelDoc2)swApp.ActiveDoc;
                Assert.NotNull(model);

                mathUtility = (MathUtility)swApp.GetMathUtility();
                coordinateSystem = (MathTransform)mathUtility.CreateTransform(
                    CreateNonPrincipalCoordinateSystem());
                massProperty = (MassProperty)model.Extension.CreateMassProperty();
                Assert.NotNull(massProperty);

                massProperty.UseSystemUnits = true;
                Assert.True(massProperty.SetCoordinateSystem(coordinateSystem));

                double[] apiMoment = (double[])massProperty.GetMomentOfInertia(0);
                SolidWorksMassPropertyReader.NormalizeMoment(apiMoment,
                    SolidWorksMassPropertyReader.UsesPositiveInertiaTensorNotation(model.Extension));
                double[] apiPrincipalMoments =
                    (double[])massProperty.PrincipleMomentsOfInertia;
                Assert.Equal(9, apiMoment.Length);
                Assert.Equal(3, apiPrincipalMoments.Length);
                Assert.True(
                    Math.Abs(apiMoment[1]) + Math.Abs(apiMoment[2]) +
                    Math.Abs(apiMoment[5]) > 1e-12,
                    "The integration model must produce non-zero products of inertia.");

                Inertia mappedInertia = new Inertia();
                mappedInertia.SetSolidWorksMomentMatrix(apiMoment);
                AssertPrincipalMomentsMatch(
                    mappedInertia,
                    massProperty.Mass,
                    apiPrincipalMoments);
            }
            finally
            {
                ReleaseComObject(massProperty);
                ReleaseComObject(coordinateSystem);
                ReleaseComObject(mathUtility);
                ReleaseComObject(model);
                ReleaseComObject(swApp);
            }
        }

        [Fact]
        public void TestApiCenterOfMassUsesRequestedCoordinateSystem()
        {
            RequireLiveSolidWorksOptIn();

            string coordinateSystemName =
                System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_COORDINATE_SYSTEM");
            Assert.False(
                string.IsNullOrWhiteSpace(coordinateSystemName),
                "Set SW2URDF_TEST_COORDINATE_SYSTEM for this Live SolidWorks test.");

            SldWorks swApp = null;
            ModelDoc2 model = null;
            MathUtility mathUtility = null;
            MathTransform coordinateSystem = null;
            MathTransform documentToCoordinateSystem = null;
            MathPoint documentPoint = null;
            MathPoint expectedPoint = null;
            MassProperty documentMassProperty = null;
            MassProperty coordinateMassProperty = null;
            try
            {
                swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                model = (ModelDoc2)swApp.ActiveDoc;
                Assert.NotNull(model);

                coordinateSystem = (MathTransform)model.Extension
                    .GetCoordinateSystemTransformByName(coordinateSystemName);
                Assert.NotNull(coordinateSystem);

                documentMassProperty =
                    (MassProperty)model.Extension.CreateMassProperty();
                coordinateMassProperty =
                    (MassProperty)model.Extension.CreateMassProperty();
                Assert.NotNull(documentMassProperty);
                Assert.NotNull(coordinateMassProperty);
                documentMassProperty.UseSystemUnits = true;
                coordinateMassProperty.UseSystemUnits = true;

                string componentName =
                    System.Environment.GetEnvironmentVariable(
                        "SW2URDF_TEST_COMPONENT_NAME");
                if (!string.IsNullOrWhiteSpace(componentName))
                {
                    object[] bodies = GetComponentBodies(model, componentName);
                    Assert.True(documentMassProperty.AddBodies(
                        CreateDispatchWrappers(bodies)));
                    Assert.True(coordinateMassProperty.AddBodies(
                        CreateDispatchWrappers(bodies)));
                }

                Assert.True(coordinateMassProperty.SetCoordinateSystem(coordinateSystem));

                double[] documentCenter =
                    (double[])documentMassProperty.CenterOfMass;
                double[] coordinateCenter =
                    (double[])coordinateMassProperty.CenterOfMass;

                mathUtility = (MathUtility)swApp.GetMathUtility();
                documentPoint = (MathPoint)mathUtility.CreatePoint(documentCenter);
                documentToCoordinateSystem =
                    (MathTransform)coordinateSystem.Inverse();
                expectedPoint =
                    (MathPoint)documentPoint.MultiplyTransform(
                        documentToCoordinateSystem);
                double[] expectedCenter = (double[])expectedPoint.ArrayData;

                for (int i = 0; i < 3; i++)
                {
                    Assert.True(
                        Math.Abs(coordinateCenter[i] - expectedCenter[i]) <= 1e-10,
                        string.Format(
                            "COM axis {0} differs in {1}: api={2:G17}, expected={3:G17}",
                            i,
                            coordinateSystemName,
                            coordinateCenter[i],
                            expectedCenter[i]));
                }

                string expectedCenterText =
                    System.Environment.GetEnvironmentVariable(
                        "SW2URDF_TEST_EXPECTED_COM");
                if (!string.IsNullOrWhiteSpace(expectedCenterText))
                {
                    double[] expectedLinkCenter = expectedCenterText
                        .Split(',')
                        .Select(value => double.Parse(
                            value,
                            System.Globalization.CultureInfo.InvariantCulture))
                        .ToArray();
                    Assert.Equal(3, expectedLinkCenter.Length);
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.True(
                            Math.Abs(coordinateCenter[i] - expectedLinkCenter[i]) <= 1e-8,
                            string.Format(
                                "COM axis {0} differs from the expected Link-local value: " +
                                "api={1:G17}, expected={2:G17}",
                                i,
                                coordinateCenter[i],
                                expectedLinkCenter[i]));
                    }
                }
            }
            finally
            {
                ReleaseComObject(coordinateMassProperty);
                ReleaseComObject(documentMassProperty);
                ReleaseComObject(expectedPoint);
                ReleaseComObject(documentPoint);
                ReleaseComObject(documentToCoordinateSystem);
                ReleaseComObject(coordinateSystem);
                ReleaseComObject(mathUtility);
                ReleaseComObject(model);
                ReleaseComObject(swApp);
            }
        }

        [Fact]
        public void TestSelectedComponentTensorEigenvaluesMatchApiPrincipalMoments()
        {
            RequireLiveSolidWorksOptIn();

            string coordinateSystemName =
                System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_COORDINATE_SYSTEM");
            string componentName =
                System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_COMPONENT_NAME");
            Assert.False(
                string.IsNullOrWhiteSpace(coordinateSystemName) ||
                string.IsNullOrWhiteSpace(componentName),
                "Set SW2URDF_TEST_COORDINATE_SYSTEM and SW2URDF_TEST_COMPONENT_NAME " +
                "for this Live SolidWorks test.");

            SldWorks swApp = null;
            ModelDoc2 model = null;
            MathTransform coordinateSystem = null;
            MassProperty massProperty = null;
            try
            {
                swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                model = (ModelDoc2)swApp.ActiveDoc;
                Assert.NotNull(model);

                coordinateSystem = (MathTransform)model.Extension
                    .GetCoordinateSystemTransformByName(coordinateSystemName);
                Assert.NotNull(coordinateSystem);

                massProperty = (MassProperty)model.Extension.CreateMassProperty();
                Assert.NotNull(massProperty);
                massProperty.UseSystemUnits = true;
                Assert.True(massProperty.AddBodies(CreateDispatchWrappers(
                    GetComponentBodies(model, componentName))));
                Assert.True(massProperty.SetCoordinateSystem(coordinateSystem));

                double[] apiMoment = (double[])massProperty.GetMomentOfInertia(0);
                SolidWorksMassPropertyReader.NormalizeMoment(apiMoment,
                    SolidWorksMassPropertyReader.UsesPositiveInertiaTensorNotation(model.Extension));
                double[] apiPrincipalMoments =
                    (double[])massProperty.PrincipleMomentsOfInertia;
                Inertia mappedInertia = new Inertia();
                mappedInertia.SetSolidWorksMomentMatrix(apiMoment);
                AssertPrincipalMomentsMatch(
                    mappedInertia,
                    massProperty.Mass,
                    apiPrincipalMoments);
            }
            finally
            {
                ReleaseComObject(massProperty);
                ReleaseComObject(coordinateSystem);
                ReleaseComObject(model);
                ReleaseComObject(swApp);
            }
        }

        [Fact]
        public void TestDocumentFrameConversionProducesExpectedLinkLocalMassProperties()
        {
            RequireLiveSolidWorksOptIn();

            string coordinateSystemName =
                System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_COORDINATE_SYSTEM");
            string componentName =
                System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_COMPONENT_NAME");
            Assert.False(
                string.IsNullOrWhiteSpace(coordinateSystemName) ||
                string.IsNullOrWhiteSpace(componentName),
                "Set SW2URDF_TEST_COORDINATE_SYSTEM and SW2URDF_TEST_COMPONENT_NAME " +
                "for this Live SolidWorks test.");

            SldWorks swApp = null;
            ModelDoc2 model = null;
            MathTransform coordinateSystem = null;
            MassProperty centerMassProperty = null;
            MassProperty inertiaMassProperty = null;
            bool closeModelAfterTest = false;
            bool closeApplicationAfterTest = false;
            try
            {
                try
                {
                    swApp = (SldWorks)Marshal.GetActiveObject("SldWorks.Application");
                }
                catch (COMException)
                {
                    swApp = (SldWorks)Activator.CreateInstance(
                        Type.GetTypeFromProgID("SldWorks.Application"));
                    swApp.Visible = false;
                    closeApplicationAfterTest = true;
                }
                model = (ModelDoc2)swApp.ActiveDoc;
                if (model == null)
                {
                    string modelPath = System.Environment.GetEnvironmentVariable(
                        "SW2URDF_TEST_MODEL_PATH");
                    int errors = 0;
                    int warnings = 0;
                    model = (ModelDoc2)swApp.OpenDoc6(
                        modelPath,
                        (int)swDocumentTypes_e.swDocASSEMBLY,
                        (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly,
                        string.Empty,
                        ref errors,
                        ref warnings);
                    closeModelAfterTest = model != null;
                }
                Assert.NotNull(model);
                coordinateSystem = (MathTransform)model.Extension
                    .GetCoordinateSystemTransformByName(coordinateSystemName);
                Assert.NotNull(coordinateSystem);

                AssemblyDoc assembly = (AssemblyDoc)model;
                Component2[] components = ((object[])assembly.GetComponents(false))
                    .Cast<Component2>()
                    .ToArray();
                Component2 component = components
                    .FirstOrDefault(value => string.Equals(
                        value.Name2,
                        componentName,
                        StringComparison.Ordinal));
                Assert.True(
                    component != null,
                    "Component not found. Available components: " +
                    string.Join(", ", components.Select(value => value.Name2)));

                object[] bodies2 = (object[])component.GetBodies2(
                    (int)swBodyType_e.swSolidBody);
                Assert.NotNull(bodies2);
                centerMassProperty = (MassProperty)model.Extension.CreateMassProperty();
                Assert.NotNull(centerMassProperty);
                centerMassProperty.UseSystemUnits = true;
                Assert.True(centerMassProperty.AddBodies(
                    CreateDispatchWrappers(bodies2)));
                double[] documentCenter = (double[])centerMassProperty.CenterOfMass;
                double mass = centerMassProperty.Mass;

                inertiaMassProperty = (MassProperty)model.Extension.CreateMassProperty();
                Assert.NotNull(inertiaMassProperty);
                inertiaMassProperty.UseSystemUnits = true;
                Assert.True(inertiaMassProperty.AddBodies(
                    CreateDispatchWrappers(bodies2)));
                double[] documentMoment = (double[])inertiaMassProperty.GetMomentOfInertia(
                    (int)swMassPropertyMoment_e.swMassPropertyMomentAboutCenterOfMass);
                SolidWorksMassPropertyReader.NormalizeMoment(documentMoment,
                    SolidWorksMassPropertyReader.UsesPositiveInertiaTensorNotation(model.Extension));
                double[] apiPrincipalMoments =
                    (double[])inertiaMassProperty.PrincipleMomentsOfInertia;
                MassPropertySnapshot converted = MassPropertyFrameConverter.Convert(
                    new MassPropertySnapshot(mass, documentCenter, documentMoment),
                    MathNet.Numerics.LinearAlgebra.Matrix<double>.Build.DenseIdentity(4),
                    MathOps.GetTransformation(coordinateSystem));
                string coordinateSystemData = string.Join(
                    ",",
                    ((double[])coordinateSystem.ArrayData).Select(value =>
                        value.ToString("G17", System.Globalization.CultureInfo.InvariantCulture)));

                string expectedCenterText = System.Environment.GetEnvironmentVariable(
                    "SW2URDF_TEST_EXPECTED_COM");
                if (!string.IsNullOrWhiteSpace(expectedCenterText))
                {
                    double[] expectedCenter = expectedCenterText
                        .Split(',')
                        .Select(value => double.Parse(
                            value,
                            System.Globalization.CultureInfo.InvariantCulture))
                        .ToArray();
                    Assert.Equal(3, expectedCenter.Length);
                    for (int i = 0; i < 3; i++)
                    {
                        Assert.True(
                            Math.Abs(converted.CenterOfMass[i] - expectedCenter[i]) <= 1e-8,
                            string.Format(
                                "Link-local COM mismatch on axis {0}: " +
                                "api={1:G17}, expected={2:G17}; transform={3}",
                                i,
                                converted.CenterOfMass[i],
                                expectedCenter[i],
                                coordinateSystemData));
                    }
                }

                Inertia convertedInertia = new Inertia();
                convertedInertia.SetSolidWorksMomentMatrix(converted.Moment);
                AssertPrincipalMomentsMatch(
                    convertedInertia,
                    converted.Mass,
                    apiPrincipalMoments);
            }
            finally
            {
                string modelTitle = model == null ? null : model.GetTitle();
                ReleaseComObject(inertiaMassProperty);
                ReleaseComObject(centerMassProperty);
                ReleaseComObject(coordinateSystem);
                if (closeModelAfterTest && !string.IsNullOrWhiteSpace(modelTitle))
                {
                    swApp.CloseDoc(modelTitle);
                }
                ReleaseComObject(model);
                if (closeApplicationAfterTest && swApp != null)
                {
                    swApp.ExitApp();
                }
                ReleaseComObject(swApp);
            }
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

        private static void RequireLiveSolidWorksOptIn()
        {
            Assert.True(
                string.Equals(
                    System.Environment.GetEnvironmentVariable(
                        "SW2URDF_RUN_SW_INTEGRATION_TESTS"),
                    "1",
                    StringComparison.Ordinal),
                "Set SW2URDF_RUN_SW_INTEGRATION_TESTS=1 to run Live SolidWorks tests.");
        }

        private static DispatchWrapper[] CreateDispatchWrappers(object[] bodies)
        {
            return bodies
                .Select(body => new DispatchWrapper(body))
                .ToArray();
        }

        private static object[] GetComponentBodies(
            ModelDoc2 model,
            string componentName)
        {
            AssemblyDoc assembly = (AssemblyDoc)model;
            object[] components = (object[])assembly.GetComponents(false);
            Component2 component = components
                .Cast<Component2>()
                .FirstOrDefault(value => string.Equals(
                    value.Name2,
                    componentName,
                    StringComparison.Ordinal));
            Assert.NotNull(component);
            object[] bodies = (object[])component.GetBodies2(
                (int)swBodyType_e.swSolidBody);
            Assert.NotNull(bodies);
            Assert.NotEmpty(bodies);
            return bodies;
        }

        private static double[] CreateNonPrincipalCoordinateSystem()
        {
            const double angle = 0.73;
            double cosine = Math.Cos(angle);
            double sine = Math.Sin(angle);
            double oneMinusCosine = 1.0 - cosine;
            double norm = Math.Sqrt(14.0);
            double x = 1.0 / norm;
            double y = 2.0 / norm;
            double z = 3.0 / norm;
            return new[]
            {
                oneMinusCosine * x * x + cosine,
                oneMinusCosine * x * y - sine * z,
                oneMinusCosine * x * z + sine * y,
                oneMinusCosine * x * y + sine * z,
                oneMinusCosine * y * y + cosine,
                oneMinusCosine * y * z - sine * x,
                oneMinusCosine * x * z - sine * y,
                oneMinusCosine * y * z + sine * x,
                oneMinusCosine * z * z + cosine,
                0.0, 0.0, 0.0,
                1.0,
                0.0, 0.0, 0.0
            };
        }

        private static void ReleaseComObject(object value)
        {
            if (value != null && Marshal.IsComObject(value))
            {
                Marshal.FinalReleaseComObject(value);
            }
        }
    }
}
