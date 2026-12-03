using System.Runtime.Serialization;
using System.Windows.Forms;

namespace SW2URDF.URDF
{
    //The calibration element of a joint.
    [DataContract(IsReference = true, Namespace = "http://schemas.datacontract.org/2004/07/SW2URDF")]
    public class Calibration : URDFElement
    {
        [DataMember]
        private readonly URDFAttribute RisingAttribute;

        public double Rising
        {
            get => RisingAttribute.Value is double val ? val : 0.0;
            set => RisingAttribute.Value = value;
        }

        [DataMember]
        private readonly URDFAttribute FallingAttribute;

        public double Falling
        {
            get => FallingAttribute.Value is double val ? val : 0.0;
            set => FallingAttribute.Value = value;
        }

        public Calibration() : base("calibration", false)
        {
            RisingAttribute = new URDFAttribute("rising", false, null);
            FallingAttribute = new URDFAttribute("falling", false, null);
            Attributes.Add(RisingAttribute);
            Attributes.Add(FallingAttribute);
        }

        public void FillBoxes(TextBox boxRising, TextBox boxFalling, string format)
        {
            boxRising.Text = RisingAttribute.GetTextFromDoubleValue(format);
            boxFalling.Text = FallingAttribute.GetTextFromDoubleValue(format);
        }

        public void SetValues(TextBox boxRising, TextBox boxFalling)
        {
            RisingAttribute.SetDoubleValueFromString(boxRising.Text);
            FallingAttribute.SetDoubleValueFromString(boxFalling.Text);
        }
    }
}