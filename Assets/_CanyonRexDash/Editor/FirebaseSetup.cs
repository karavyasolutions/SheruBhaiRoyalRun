using System;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Does what Google's Gradle plugin does in an Android project: turns this game's entry of Assets/google-services.json
    /// into the string resources Firebase starts from. Runs in every Android build.
    /// </summary>
    sealed class FirebaseSetup : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

#pragma warning disable 0649
        [Serializable] class Services { public Project project_info; public Client[] client; }
        [Serializable] class Project { public string project_number, project_id, storage_bucket; }
        [Serializable] class Client { public Info client_info; public Key[] api_key; }
        [Serializable] class Info { public string mobilesdk_app_id; public AndroidInfo android_client_info; }
        [Serializable] class AndroidInfo { public string package_name; }
        [Serializable] class Key { public string current_key; }
#pragma warning restore 0649

        public void OnPostGenerateGradleAndroidProject(string unityLibrary)
        {
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var all = JsonUtility.FromJson<Services>(File.ReadAllText("Assets/google-services.json"));
            var app = all.client.FirstOrDefault(c => c.client_info.android_client_info.package_name == id);
            if (app == null) throw new BuildFailedException("google-services.json has no entry for " + id);

            string dir = Path.Combine(unityLibrary, "src/main/res/values");
            Directory.CreateDirectory(dir);
            using (var x = XmlWriter.Create(Path.Combine(dir, "firebase.xml"), new XmlWriterSettings { Indent = true }))
            {
                x.WriteStartElement("resources");
                void Value(string name, string value)
                {
                    x.WriteStartElement("string");
                    x.WriteAttributeString("name", name);
                    x.WriteAttributeString("translatable", "false");
                    x.WriteString(value);
                    x.WriteEndElement();
                }
                Value("google_app_id", app.client_info.mobilesdk_app_id);
                Value("gcm_defaultSenderId", all.project_info.project_number);
                Value("google_api_key", app.api_key[0].current_key);
                Value("project_id", all.project_info.project_id);
                Value("google_storage_bucket", all.project_info.storage_bucket);
                x.WriteEndElement();
            }

            // Off until GameAnalytics has checked the consent.
            const string ns = "http://schemas.android.com/apk/res/android", flag = "firebase_analytics_collection_enabled";
            string file = Path.Combine(unityLibrary, "src/main/AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(file);
            var application = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (application.ChildNodes.OfType<XmlElement>().Any(e => e.GetAttribute("name", ns) == flag)) return;
            var meta = doc.CreateElement("meta-data");
            meta.SetAttribute("name", ns, flag);
            meta.SetAttribute("value", ns, "false");
            application.AppendChild(meta);
            doc.Save(file);
        }
    }
}
