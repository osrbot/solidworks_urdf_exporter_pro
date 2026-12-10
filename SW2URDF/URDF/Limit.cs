using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace SW2URDF.URDF
{
    //The limit element of a joint.
    [DataContract(IsReference = true, Namespace = "http://schemas.datacontract.org/2004/07/SW2URDF")]
    public class Limit : URDFElement
    {
        [DataMember]
        private readonly URDFAttribute LowerAttribute;

        [DataMember]
        private readonly URDFAttribute UpperAttribute;

        [DataMember]
        private readonly URDFAttribute EffortAttribute;

        [DataMember]
        private readonly URDFAttribute VelocityAttribute;

        internal double? LowerValue => LowerAttribute.Value as double?;
        internal double? UpperValue => UpperAttribute.Value as double?;
        internal double? EffortValue => EffortAttribute.Value as double?;
        internal double? VelocityValue => VelocityAttribute.Value as double?;

        public double Lower
        {
            get => (double)LowerAttribute.Value;
            set => LowerAttribute.Value = value;
        }

        public double Upper
        {
            get => (double)UpperAttribute.Value;
            set => UpperAttribute.Value = value;
        }

        public double Effort
        {
            get => (double)EffortAttribute.Value;
            set => EffortAttribute.Value = value;
        }

        public double Velocity
        {
            get => (double)VelocityAttribute.Value;
            set => VelocityAttribute.Value = value;
        }

        public Limit() : base("limit", false)
        {
            EffortAttribute = new URDFAttribute("effort", true, null);
            VelocityAttribute = new URDFAttribute("velocity", true, null);
            LowerAttribute = new URDFAttribute("lower", false, null);
            UpperAttribute = new URDFAttribute("upper", false, null);

            Attributes.Add(LowerAttribute);
            Attributes.Add(UpperAttribute);
            Attributes.Add(EffortAttribute);
            Attributes.Add(VelocityAttribute);
        }

        public void FillBoxes(TextBox boxLower, TextBox boxUpper,
            TextBox boxEffort, TextBox boxVelocity, string format)
        {
            boxLower.Text = LowerAttribute.GetTextFromDoubleValue(format);
            boxUpper.Text = UpperAttribute.GetTextFromDoubleValue(format);
            boxEffort.Text = EffortAttribute.GetTextFromDoubleValue(format);
            boxVelocity.Text = VelocityAttribute.GetTextFromDoubleValue(format);
        }

        public void SetValues(TextBox boxLower, TextBox boxUpper,
            TextBox boxEffort, TextBox boxVelocity)
        {
            LowerAttribute.Value = ParseInput(boxLower.Text);
            UpperAttribute.Value = ParseInput(boxUpper.Text);
            EffortAttribute.Value = ParseInput(boxEffort.Text);
            VelocityAttribute.Value = ParseInput(boxVelocity.Text);
        }

        private static double? ParseInput(string text)
        {
            double value;
            return double.TryParse(text, URDFAttribute.URDFNumberStyle, URDFAttribute.URDFNumberFormat, out value)
                ? (double?)value
                : null;
        }

        internal void ApplyMissingMotorDefaults()
        {
            if (!EffortAttribute.IsSet()) Effort = 1.0;
            if (!VelocityAttribute.IsSet()) Velocity = 1.0;
        }

        public void ClearPositionBounds()
        {
            LowerAttribute.Value = null;
            UpperAttribute.Value = null;
        }

        public bool HasPositionBounds()
        {
            return LowerAttribute.Value != null || UpperAttribute.Value != null;
        }

        public List<string> GetMissingRequiredFieldNames(
            bool requirePositionBounds,
            bool requireEffortAndVelocity)
        {
            List<string> missing = new List<string>();
            if (requirePositionBounds)
            {
                if (LowerAttribute.Value == null)
                {
                    missing.Add("lower");
                }
                if (UpperAttribute.Value == null)
                {
                    missing.Add("upper");
                }
            }
            if (requireEffortAndVelocity)
            {
                if (EffortAttribute.Value == null)
                {
                    missing.Add("effort");
                }
                if (VelocityAttribute.Value == null)
                {
                    missing.Add("velocity");
                }
            }
            return missing;
        }

        public override void SetRequired(bool required)
        {
            base.SetRequired(required);
            UpperAttribute.SetRequired(required);
            LowerAttribute.SetRequired(required);
        }

        public override bool AreRequiredFieldsSatisfied()
        {
            // If a limit is required, then these fields should be as well.
            UpperAttribute.SetRequired(IsRequired());
            LowerAttribute.SetRequired(IsRequired());
            return base.AreRequiredFieldsSatisfied();
        }
    }
}
