// SPDX-FileCopyrightText: Estonian Information System Authority
// SPDX-License-Identifier: MIT

using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Linq;
using WixToolset.Dtf.WindowsInstaller;

namespace FirefoxAction
{
    public class FirefoxActions
    {
        const string KEY_NAME = "ExtensionSettings";

        [CustomAction]
        public static ActionResult ExtensionSettingsInstall(Session session)
        {
            // Instead of catching and logging errors and returning ActionResult.Failure,
            // we simply let all exceptions through. In both cases the installation fails
            // with error status 1603, but when letting exceptions through the raw exception
            // stack trace will be logged in installer log which gives more information.

            var extensionSettings = session.GetExtensionSettings();
            session.Log("Begin ExtensionSettingsInstall " + extensionSettings.UUID);
            using (RegistryKey firefox = Utils.FirefoxKey())
            {
                var json = firefox.GetJSON(KEY_NAME, "{}");
                json[extensionSettings.UUID] = new JObject
                {
                    ["installation_mode"] = "normal_installed",
                    ["install_url"] = extensionSettings.URL
                };
                firefox.SetValue(KEY_NAME, json.ToString().Replace("\r\n", "\n").Split('\n'));
                return ActionResult.Success;
            }
        }

        [CustomAction]
        public static ActionResult ExtensionSettingsRemove(Session session)
        {
            var extensionSettings = session.GetExtensionSettings();
            session.Log("Begin ExtensionSettingsRemove " + extensionSettings.UUID);
            using (RegistryKey firefox = Utils.FirefoxKey())
            {
                var json = firefox.GetJSON(KEY_NAME);
                if (json != null)
                {
                    json[extensionSettings.UUID] = new JObject
                    {
                        ["installation_mode"] = "blocked"
                    };
                    firefox.SetValue(KEY_NAME, json.ToString().Replace("\r\n", "\n").Split('\n'));
                }
            }
            return ActionResult.Success;
        }
    }

    internal static class Utils
    {
        internal static (string UUID, string URL) GetExtensionSettings(this Session session)
        {
            // Deferred custom actions cannot directly access installer properties from session,
            // only the CustomActionData property is available, see README how to populate it.
            return (
                session.CustomActionData["EXTENSIONSETTINGS_UUID"],
                session.CustomActionData["EXTENSIONSETTINGS_URL"]
           );
        }

        internal static RegistryKey FirefoxKey()
        {
            using (RegistryKey mozilla = Registry.LocalMachine.OpenOrCreateSubKey(@"Software\Policies\Mozilla", true))
            {
                return mozilla.OpenOrCreateSubKey(@"Firefox", true);
            }
        }

        internal static RegistryKey OpenOrCreateSubKey(this RegistryKey registryKey, string name, bool writable = false)
        {
            return registryKey.OpenSubKey(name, writable) ?? registryKey.CreateSubKey(name);
        }

        internal static string GetStringValue(this RegistryKey registryKey, string name, string defaultValue = null)
        {
            if (!registryKey.GetValueNames().Any(name.Equals))
                return defaultValue;
            switch (registryKey.GetValueKind(name))
            {
            case RegistryValueKind.String:
            case RegistryValueKind.ExpandString:
                return (string)registryKey.GetValue(name, defaultValue);
            case RegistryValueKind.MultiString:
                return string.Join("\n", (string[])registryKey.GetValue(name));
            default: return defaultValue;
            }
        }

        internal static JObject GetJSON(this RegistryKey registryKey, string name, string defaultValue = null)
        {
            string value = registryKey.GetStringValue(name, defaultValue);
            if (value == null)
            {
                return null;
            }
            try
            {
                return JObject.Parse(value);
            }
            catch (JsonReaderException)
            {
                return new JObject();
            }
        }
    }
}
