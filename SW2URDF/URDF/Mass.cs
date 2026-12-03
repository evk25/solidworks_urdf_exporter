using System.Runtime.Serialization;
using System.Windows.Forms;

namespace SW2URDF.URDF
{
    //mass element, belongs to the inertial element
    [DataContract(IsReference = true, Namespace = "http://schemas.datacontract.org/2004/07/SW2URDF")]
    public class Mass : URDFElement
    {
        [DataMember]
        private readonly URDFAttribute ValueAttribute;

        public double Value
        {
            get => ValueAttribute?.Value is double val ? val : 0.0;
            set => ValueAttribute.Value = value;
        }

        public Mass() : base("mass", false)
        {
            ValueAttribute = new URDFAttribute("value", true, 0.0);

            Attributes.Add(ValueAttribute);
        }

        public void SetDefaultIfUnset()
        {
            if (ValueAttribute.Value == null)
            {
                ValueAttribute.Value = 0.0;
            }
        }

        public void FillBoxes(TextBox box, string format)
        {
            box.Text = ValueAttribute.GetTextFromDoubleValue(format);
        }

        public void Update(TextBox box)
        {
            ValueAttribute.SetDoubleValueFromString(box.Text);
        }
    }
}