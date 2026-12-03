using SW2URDF.UI;
using SW2URDF.URDF;
using System.Collections.Generic;
using System.Windows.Controls;

namespace SW2URDF.URDFExport.URDFMerge
{
    public class URDFTreeCorrespondance
    {
        private readonly Dictionary<TreeViewItem, Link> ItemToLink;

        public URDFTreeCorrespondance()
        {
            ItemToLink = new Dictionary<TreeViewItem, Link>();
        }

        public void BuildCorrespondance(URDFTreeView existingTree, List<Link> loadedLinks, out List<Link> matchedLinks, out List<Link> unmatchedLinks)
        {
            ItemToLink.Clear();
            matchedLinks = new List<Link>();
            unmatchedLinks = new List<Link>();

            if (existingTree == null || loadedLinks == null)
            {
                return;
            }

            List<TreeViewItem> existingItemsList = existingTree.Flatten();
            Dictionary<string, TreeViewItem> existingNameToItemsLookup = new Dictionary<string, TreeViewItem>();
            foreach (TreeViewItem item in existingItemsList)
            {
                string linkName = (item?.Tag as Link)?.Name;
                if (!string.IsNullOrEmpty(linkName) && !existingNameToItemsLookup.ContainsKey(linkName))
                {
                    existingNameToItemsLookup[linkName] = item;
                }
            }

            HashSet<string> matchedNames = new HashSet<string>();
            foreach (Link loadedLink in loadedLinks)
            {
                if (loadedLink == null)
                {
                    continue;
                }

                string linkName = loadedLink.Name;
                if (!string.IsNullOrEmpty(linkName) &&
                    !matchedNames.Contains(linkName) &&
                    existingNameToItemsLookup.TryGetValue(linkName, out TreeViewItem item))
                {
                    matchedNames.Add(linkName);
                    matchedLinks.Add(loadedLink);
                    ItemToLink[item] = loadedLink;
                }
                else
                {
                    unmatchedLinks.Add(loadedLink);
                }
            }
        }

        public Link GetCorrespondingLink(TreeViewItem item)
        {
            if (item == null)
            {
                return null;
            }
            ItemToLink.TryGetValue(item, out Link link);
            return link;
        }
    }
}