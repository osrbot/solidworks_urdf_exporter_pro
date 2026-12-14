using System;
using System.Collections.Generic;
using Moq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;
using SW2URDF.URDF;
using SW2URDF.URDFExport;
using Xunit;

namespace SW2URDF.Test
{
    public class TestLimitMateHandling
    {
        private static Mock<Component2> CreateComponent(string name, params object[] mates)
        {
            var component = new Mock<Component2>(MockBehavior.Strict);
            component.SetupGet(c => c.Name2).Returns(name);
            component.Setup(c => c.GetParent()).Returns((Component2)null);
            component.Setup(c => c.GetMates()).Returns(mates);
            return component;
        }

        private static Mock<Mate2> CreateLimitMate(
            string name,
            double minVariation,
            double maxVariation,
            bool flipped,
            bool isSuppressed,
            int mateType,
            params Component2[] entityComponents)
        {
            var mate = new Mock<Mate2>(MockBehavior.Strict);
            mate.SetupGet(m => m.MinimumVariation).Returns(minVariation);
            mate.SetupGet(m => m.MaximumVariation).Returns(maxVariation);
            mate.SetupGet(m => m.Flipped).Returns(flipped);
            mate.SetupGet(m => m.Type).Returns(mateType);
            mate.Setup(m => m.GetMateEntityCount()).Returns(entityComponents.Length);
            for (int i = 0; i < entityComponents.Length; i++)
            {
                int index = i;
                var entity = new Mock<MateEntity2>(MockBehavior.Strict);
                entity.SetupGet(e => e.ReferenceComponent).Returns(entityComponents[index]);
                mate.Setup(m => m.MateEntity(index)).Returns(entity.Object);
            }

            var feature = mate.As<Feature>();
            feature.SetupGet(f => f.Name).Returns(name);
            feature.Setup(f => f.IsSuppressed2(
                    (int)swInConfigurationOpts_e.swThisConfiguration,
                    null))
                .Returns(new[] { isSuppressed });
            return mate;
        }

        private static ExportHelper CreateUnattachedHelper()
        {
            return (ExportHelper)System.Runtime.Serialization.FormatterServices
                .GetUninitializedObject(typeof(ExportHelper));
        }

        [Fact]
        public void ComputeJointLimitsFromComponentsReadsSequentialJointsWithoutSelectingOrSuppressingMates()
        {
            var baseComp = new Mock<Component2>(MockBehavior.Strict);
            baseComp.SetupGet(c => c.Name2).Returns("base_link-1");
            baseComp.Setup(c => c.GetParent()).Returns((Component2)null);

            var shoulderComp = new Mock<Component2>(MockBehavior.Strict);
            shoulderComp.SetupGet(c => c.Name2).Returns("shoulder_link-1");
            shoulderComp.Setup(c => c.GetParent()).Returns((Component2)null);

            var upperArmComp = new Mock<Component2>(MockBehavior.Strict);
            upperArmComp.SetupGet(c => c.Name2).Returns("upper_arm_link-1");
            upperArmComp.Setup(c => c.GetParent()).Returns((Component2)null);

            var lowerArmComp = new Mock<Component2>(MockBehavior.Strict);
            lowerArmComp.SetupGet(c => c.Name2).Returns("lower_arm_link-1");
            lowerArmComp.Setup(c => c.GetParent()).Returns((Component2)null);

            // Non-limit mate (min == max)
            var concentricMate = new Mock<Mate2>(MockBehavior.Strict);
            concentricMate.SetupGet(m => m.MinimumVariation).Returns(0.0);
            concentricMate.SetupGet(m => m.MaximumVariation).Returns(0.0);

            var shoulderPanLimit = CreateLimitMate(
                "shoulder_pan_limit",
                -2.0,
                2.0,
                false,
                false,
                (int)swMateType_e.swMateANGLE,
                baseComp.Object,
                shoulderComp.Object);

            // Shared between shoulder_link and upper_arm_link (the exact mate where SW2024 crashed)
            var shoulderLiftLimit = CreateLimitMate(
                "shoulder_lift_limit",
                -3.377,
                0.123,
                false,
                false,
                (int)swMateType_e.swMateANGLE,
                shoulderComp.Object,
                upperArmComp.Object);

            var elbowFlexLimit = CreateLimitMate(
                "elbow_flex_limit",
                -0.003,
                3.168,
                false,
                false,
                (int)swMateType_e.swMateANGLE,
                upperArmComp.Object,
                lowerArmComp.Object);

            shoulderComp.Setup(c => c.GetMates()).Returns(new object[]
            {
                concentricMate.Object,
                shoulderPanLimit.Object,
                shoulderLiftLimit.Object
            });
            upperArmComp.Setup(c => c.GetMates()).Returns(new object[]
            {
                concentricMate.Object,
                concentricMate.Object,
                shoulderLiftLimit.Object,
                elbowFlexLimit.Object
            });

            var baseLink = new Link(null)
            {
                Name = "base_link",
                SWMainComponent = baseComp.Object
            };
            var shoulderLink = new Link(baseLink)
            {
                Name = "shoulder_link",
                SWMainComponent = shoulderComp.Object
            };
            shoulderLink.Joint.Name = "shoulder_pan";
            shoulderLink.Joint.Type = "revolute";

            var upperArmLink = new Link(shoulderLink)
            {
                Name = "upper_arm_link",
                SWMainComponent = upperArmComp.Object
            };
            upperArmLink.Joint.Name = "shoulder_lift";
            upperArmLink.Joint.Type = "revolute";

            ExportHelper helper = CreateUnattachedHelper();

            // Neither Joint 1 nor Joint 2 should call Feature.Select, Feature.Select2, or Feature.SetSuppression2.
            // Because mocks use MockBehavior.Strict, any call to Select/Select2/SetSuppression2 fails immediately.
            Assert.True(helper.ComputeJointLimitsFromComponents(baseLink, shoulderLink));
            Assert.Equal(-2.0, shoulderLink.Joint.Limit.Lower, 6);
            Assert.Equal(2.0, shoulderLink.Joint.Limit.Upper, 6);

            Assert.True(helper.ComputeJointLimitsFromComponents(shoulderLink, upperArmLink));
            Assert.Equal(-0.123, upperArmLink.Joint.Limit.Lower, 6);
            Assert.Equal(3.377, upperArmLink.Joint.Limit.Upper, 6);
        }

        [Fact]
        public void ComputeJointLimitsFromComponentsSkipsSuppressedLimitMatesAndHandlesFlippedBounds()
        {
            var parentComp = CreateComponent("parent-1");
            var childComp = new Mock<Component2>(MockBehavior.Strict);
            childComp.SetupGet(c => c.Name2).Returns("child-1");
            childComp.Setup(c => c.GetParent()).Returns((Component2)null);

            var suppressedLimit = CreateLimitMate(
                "suppressed_limit",
                -1.0,
                1.0,
                false,
                true,
                (int)swMateType_e.swMateANGLE,
                parentComp.Object,
                childComp.Object);

            var activeFlippedLimit = CreateLimitMate(
                "active_flipped_limit",
                -0.5,
                1.25,
                true,
                false,
                (int)swMateType_e.swMateANGLE,
                parentComp.Object,
                childComp.Object);

            childComp.Setup(c => c.GetMates()).Returns(new object[]
            {
                suppressedLimit.Object,
                activeFlippedLimit.Object
            });

            var parentLink = new Link(null) { Name = "parent", SWMainComponent = parentComp.Object };
            var childLink = new Link(parentLink) { Name = "child", SWMainComponent = childComp.Object };
            childLink.Joint.Name = "joint_1";
            childLink.Joint.Type = "continuous";

            ExportHelper helper = CreateUnattachedHelper();

            Assert.True(helper.ComputeJointLimitsFromComponents(parentLink, childLink));
            Assert.Equal("revolute", childLink.Joint.Type);
            Assert.Equal(-0.5, childLink.Joint.Limit.Lower, 6);
            Assert.Equal(1.25, childLink.Joint.Limit.Upper, 6);
        }

        [Fact]
        public void SuppressLimitMatesSuppressesWithoutCallingSelectAndRollsBackOnlySuppressedMatesOnFailure()
        {
            var mate1 = CreateLimitMate("limit_1", -1.0, 1.0, false, false, (int)swMateType_e.swMateANGLE);
            var mate2 = CreateLimitMate("limit_2", -2.0, 2.0, false, false, (int)swMateType_e.swMateANGLE);

            var feature1 = mate1.As<Feature>();
            feature1.Setup(f => f.SetSuppression2(
                    (int)swFeatureSuppressionAction_e.swSuppressFeature,
                    (int)swInConfigurationOpts_e.swThisConfiguration,
                    null))
                .Returns(true);
            feature1.Setup(f => f.SetSuppression2(
                    (int)swFeatureSuppressionAction_e.swUnSuppressFeature,
                    (int)swInConfigurationOpts_e.swThisConfiguration,
                    null))
                .Returns(true);

            var feature2 = mate2.As<Feature>();
            feature2.Setup(f => f.SetSuppression2(
                    (int)swFeatureSuppressionAction_e.swSuppressFeature,
                    (int)swInConfigurationOpts_e.swThisConfiguration,
                    null))
                .Returns(false);

            var comp = CreateComponent("comp-1", mate1.Object, mate2.Object);

            // MockBehavior.Strict guarantees Feature.Select(false) is NEVER called,
            // and feature2 is NOT unsuppressed during rollback because it was never suppressed.
            Assert.Throws<InvalidOperationException>(() =>
                ExportHelper.SuppressLimitMates(comp.Object));

            feature1.Verify(f => f.SetSuppression2(
                (int)swFeatureSuppressionAction_e.swSuppressFeature,
                (int)swInConfigurationOpts_e.swThisConfiguration,
                null), Times.Once);
            feature1.Verify(f => f.SetSuppression2(
                (int)swFeatureSuppressionAction_e.swUnSuppressFeature,
                (int)swInConfigurationOpts_e.swThisConfiguration,
                null), Times.Once);
            feature2.Verify(f => f.SetSuppression2(
                (int)swFeatureSuppressionAction_e.swUnSuppressFeature,
                (int)swInConfigurationOpts_e.swThisConfiguration,
                null), Times.Never);
        }

        [Fact]
        public void GetActiveLimitMatesHandlesNullComponentAndNullMatesSafely()
        {
            Assert.Empty(ExportHelper.GetActiveLimitMates(null));

            var comp = new Mock<Component2>(MockBehavior.Strict);
            comp.SetupGet(c => c.Name2).Returns("empty-comp");
            comp.Setup(c => c.GetMates()).Returns((object[])null);
            Assert.Empty(ExportHelper.GetActiveLimitMates(comp.Object));
        }
    }
}
