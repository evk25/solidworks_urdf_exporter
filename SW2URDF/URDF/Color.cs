using System.Collections.Generic;
using System.Collections.Specialized;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace SW2URDF.URDF
{
    //The color element of the material element. Contains a single RGBA.
    [DataContract(Namespace = "http://schemas.datacontract.org/2004/07/SW2URDF")]
    public class Color : URDFElement
    {
        [DataMember]
        private readonly URDFAttribute RGBAAttribute;

        private double[] RGBA
        {
            get => (double[])RGBAAttribute.Value;
            set => RGBAAttribute.Value = value;
        }

        public double Red
        {
            get => RGBA[0];
            set => RGBA[0] = value;
        }

        public double Green
        {
            get => RGBA[1];
            set => RGBA[1] = value;
        }

        public double Blue
        {
            get => RGBA[2];
            set => RGBA[2] = value;
        }

        public double Alpha
        {
            get => RGBA[3];
            set => RGBA[3] = value;
        }

        public Color() : base("color", false)
        {
            RGBAAttribute = new URDFAttribute("rgba", true, new double[] { 1, 1, 1, 1 });

            Attributes.Add(RGBAAttribute);
        }

        public void FillBoxes(DomainUpDown boxRed, DomainUpDown boxGreen,
            DomainUpDown boxBlue, DomainUpDown boxAlpha, string format)
        {
            string[] rgbaText = RGBAAttribute.GetTextArrayFromDoubleArray(format);
            if (rgbaText != null)
            {
                boxRed.Text = rgbaText[0];
                boxGreen.Text = rgbaText[1];
                boxBlue.Text = rgbaText[2];
                boxAlpha.Text = rgbaText[3];
            }
        }

        public void Update(DomainUpDown boxRed, DomainUpDown boxGreen,
            DomainUpDown boxBlue, DomainUpDown boxAlpha)
        {
            RGBAAttribute.SetDoubleArrayFromStringArray(
                new string[] { boxRed.Text, boxGreen.Text, boxBlue.Text, boxAlpha.Text });
        }

        public void SetColor(double[] rgba)
        {
            Red = rgba[0];
            Green = rgba[1];
            Blue = rgba[2];
            Alpha = rgba[3];
        }

        public double[] GetColor()
        {
            return new double[] { Red, Green, Blue, Alpha };
        }

        public override void SetElementFromData(List<string> context, StringDictionary dictionary)
        {
            string typeName = GetType().Name;
            List<string> updatedContext = new List<string>(context) { typeName };

            double[] rgba = new double[] { 1, 1, 1, 1 };

            string contextString = string.Join(".", updatedContext) + ".rgba";
            for (int i = 0; i < rgba.Length; i++)
            {
                string lookupString = contextString + "." + "rgba"[i];
                if (!dictionary.ContainsKey(lookupString))
                {
                    logger.Info("CSV file does not contain column for " + lookupString);
                    continue;
                }

                object value = URDFAttribute.GetValueFromString(dictionary[lookupString]);
                if (value != null && value.GetType() == typeof(double))
                {
                    rgba[i] = (double)value;
                }
            }

            RGBAAttribute.Value = rgba;
        }
    }
}