using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

/// Takes the internet permission out of the app. The game never goes online, and the privacy policy says so.
public class NoInternet : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => 100;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        XNamespace android = "http://schemas.android.com/apk/res/android", tools = "http://schemas.android.com/tools";
        foreach (var file in new[] { Path.Combine(path, "src/main/AndroidManifest.xml"), Path.Combine(path, "../launcher/src/main/AndroidManifest.xml") }.Where(File.Exists))
        {
            var doc = XDocument.Load(file); const string name = "android.permission.INTERNET";
            doc.Root.Elements("uses-permission").Where(e => (string)e.Attribute(android + "name") == name).ToList().ForEach(e => e.Remove());
            doc.Root.SetAttributeValue(XNamespace.Xmlns + "tools", tools.NamespaceName);
            doc.Root.Add(new XElement("uses-permission", new XAttribute(android + "name", name), new XAttribute(tools + "node", "remove")));
            doc.Save(file);
        }
    }
}
