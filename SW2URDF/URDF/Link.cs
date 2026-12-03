using SolidWorks.Interop.sldworks;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;

namespace SW2URDF.URDF
{
    //The link class, it contains many other elements not found in the URDF.
    [DataContract(IsReference = true, Namespace = "http://schemas.datacontract.org/2004/07/SW2URDF")]
    public class Link : URDFElement//, ISerializable
    {
        [DataMember]
        public Link Parent;

        [DataMember]
        public List<Link> Children;

        [DataMember]
        private readonly URDFAttribute NameAttribute;

        public string Name
        {
            get => (string)NameAttribute.Value;
            set => NameAttribute.Value = value;
        }

        [DataMember]
        public Inertial Inertial;

        [DataMember]
        public Visual Visual;

        [DataMember]
        public Collision Collision;

        [DataMember]
        public Joint Joint;

        [DataMember]
        public bool STLQualityFine;

        [DataMember]
        public bool isIncomplete;

        [DataMember]
        public bool isFixedFrame;

        [DataMember(EmitDefaultValue = false)]
        public bool UseCustomCollision;

        public bool UseSelectionForCollision
        {
            get => !UseCustomCollision;
            set => UseCustomCollision = !value;
        }

        public Component2 SWMainComponent;

        public List<Component2> SWComponents;

        public List<Component2> SWComponentsCollision;

        [DataMember]
        public List<byte[]> SWComponentPIDs;

        [DataMember(EmitDefaultValue = false)]
        public List<byte[]> SWComponentPIDsCollision;

        [DataMember]
        public byte[] SWMainComponentPID;

        public Link() : base("link", true)
        {
            Parent = null;
            Children = new List<Link>();
            SWComponents = new List<Component2>();
            SWComponentsCollision = new List<Component2>();
            SWComponentPIDs = new List<byte[]>();
            SWComponentPIDsCollision = new List<byte[]>();
            NameAttribute = new URDFAttribute("name", true, "");

            Inertial = new Inertial();
            Visual = new Visual();
            Collision = new Collision();
            Joint = new Joint();

            isFixedFrame = false;
            UseCustomCollision = false;

            Attributes.Add(NameAttribute);
            ChildElements.Add(Inertial);
            ChildElements.Add(Visual);
            ChildElements.Add(Collision);
            ChildElements.Add(Joint);
        }

        public Link Clone()
        {
            Link cloned = new Link();
            cloned.SetElement(this);
            if (Children != null)
            {
                foreach (Link child in Children)
                {
                    if (child != null)
                    {
                        Link clonedChild = child.Clone();
                        clonedChild.Parent = cloned;
                        cloned.Children.Add(clonedChild);
                    }
                }
            }
            return cloned;
        }

        public Link(Link parent) : base("link", true)
        {
            Parent = parent;
            Children = new List<Link>();
            SWComponents = new List<Component2>();
            SWComponentsCollision = new List<Component2>();
            SWComponentPIDs = new List<byte[]>();
            SWComponentPIDsCollision = new List<byte[]>();
            NameAttribute = new URDFAttribute("name", true, "");

            Inertial = new Inertial();
            Visual = new Visual();
            Collision = new Collision();
            Joint = new Joint();

            isFixedFrame = false;
            UseCustomCollision = false;

            Attributes.Add(NameAttribute);
            ChildElements.Add(Inertial);
            ChildElements.Add(Visual);
            ChildElements.Add(Collision);
            ChildElements.Add(Joint);
        }

        public override void WriteURDF(XmlWriter writer)
        {
            writer.WriteStartElement("link");
            NameAttribute.WriteURDF(writer);

            if (Inertial != null)
            {
                Inertial.WriteURDF(writer);
            }
            if (Visual != null)
            {
                Visual.WriteURDF(writer);
            }
            if (Collision != null)
            {
                Collision.WriteURDF(writer);
            }

            writer.WriteEndElement();
            if (Joint != null && Joint.ElementContainsData())
            {
                Joint.WriteURDF(writer);
            }

            if (Children != null)
            {
                foreach (Link child in Children)
                {
                    if (child != null)
                    {
                        child.WriteURDF(writer);
                    }
                }
            }
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (SWComponents == null)
            {
                SWComponents = new List<Component2>();
            }
            if (SWComponentPIDs == null)
            {
                SWComponentPIDs = new List<byte[]>();
            }
            if (SWComponentsCollision == null)
            {
                SWComponentsCollision = new List<Component2>();
            }
            if (SWComponentPIDsCollision == null)
            {
                SWComponentPIDsCollision = new List<byte[]>();
            }
            if (SWComponentPIDsCollision.Count > 0)
            {
                UseCustomCollision = true;
            }
        }

        public override void AppendToCSVDictionary(List<string> context, OrderedDictionary dictionary)
        {
            string componentNamesStr = "";
            if (SWComponents != null)
            {
                IEnumerable<string> componentNames = SWComponents
                    .Where(component => component != null)
                    .Select(component => component.Name2);
                componentNamesStr = string.Join(";", componentNames);
            }
            dictionary.Add("Link.SWComponents", componentNamesStr);

            string collisionComponentNamesStr = "";
            if (SWComponentsCollision != null)
            {
                IEnumerable<string> collisionNames = SWComponentsCollision
                    .Where(component => component != null)
                    .Select(component => component.Name2);
                collisionComponentNamesStr = string.Join(";", collisionNames);
            }
            dictionary.Add("Link.SWComponentsCollision", collisionComponentNamesStr);

            base.AppendToCSVDictionary(context, dictionary);
        }

        public override void SetElement(URDFElement externalElement)
        {
            if (externalElement == null)
            {
                return;
            }
            base.SetElement(externalElement);
            SetSWComponents((Link)externalElement);
        }

        public void SetSWComponents(Link externalLink)
        {
            if (externalLink == null)
            {
                return;
            }
            if (externalLink.SWComponents != null)
            {
                SWComponents = new List<Component2>(externalLink.SWComponents);
            }
            else
            {
                SWComponents = new List<Component2>();
            }
            if (externalLink.SWComponentPIDs != null)
            {
                SWComponentPIDs = new List<byte[]>(externalLink.SWComponentPIDs);
            }
            else
            {
                SWComponentPIDs = new List<byte[]>();
            }

            if (externalLink.SWComponentsCollision != null)
            {
                SWComponentsCollision = new List<Component2>(externalLink.SWComponentsCollision);
            }
            else
            {
                SWComponentsCollision = new List<Component2>();
            }

            if (externalLink.SWComponentPIDsCollision != null)
            {
                SWComponentPIDsCollision = new List<byte[]>(externalLink.SWComponentPIDsCollision);
            }
            else
            {
                SWComponentPIDsCollision = new List<byte[]>();
            }

            SWMainComponent = externalLink.SWMainComponent;
            SWMainComponentPID = externalLink.SWMainComponentPID;

            STLQualityFine = externalLink.STLQualityFine;
            isIncomplete = externalLink.isIncomplete;
            isFixedFrame = externalLink.isFixedFrame;
            UseCustomCollision = externalLink.UseCustomCollision;
        }

        public string[] GetJointNames(bool includeFixed)
        {
            List<string> names = new List<string>();

            if (Joint != null && Joint.ElementContainsData() && (includeFixed || Joint.Type != "fixed"))
            {
                names.Add(Joint.Name);
            }
            if (Children != null)
            {
                foreach (Link child in Children)
                {
                    if (child != null)
                    {
                        names.AddRange(child.GetJointNames(includeFixed));
                    }
                }
            }

            return names.ToArray();
        }

        public override bool AreRequiredFieldsSatisfied()
        {
            if (!base.AreRequiredFieldsSatisfied())
            {
                return false;
            }

            foreach (Link child in Children)
            {
                if (!child.AreRequiredFieldsSatisfied())
                {
                    return false;
                }
            }

            return true;
        }
    }
}