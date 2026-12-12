using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;

/// <summary>Guards the plugin settings that stopped the WebGL build (a Facebook SDK update can reset them).</summary>
public class WebGlPluginTests
{
    private const string Folder = "Assets/FacebookSDK/Plugins/Windows/";

    [Test, Category("ReCheck")]
    public void ReCheck_NoTwoNativePluginsShareANameInWebGl()
    {
        var pathByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        PluginImporter[] plugins = PluginImporter.GetImporters(BuildTarget.WebGL);
        Assert.IsNotEmpty(plugins, "Unity listed no WebGL plugins, so this test would check nothing");

        foreach (PluginImporter plugin in plugins)
        {
            if (!plugin.isNativePlugin) continue;

            string name = Path.GetFileName(plugin.assetPath);
            string other;
            Assert.IsFalse(pathByName.TryGetValue(name, out other), name + " is enabled for WebGL twice: " + other + " and " + plugin.assetPath);
            pathByName.Add(name, plugin.assetPath);
        }
    }

    [TestCase("x86/XInputInterface.dll", true, false)]
    [TestCase("x64/XInputInterface.dll", false, true)]
    [TestCase("XInputDotNetPure.dll", true, true)]
    [Category("Regression")]
    public void GamepadPlugin_IsWindowsOnly(string file, bool win32, bool win64)
    {
        var plugin = AssetImporter.GetAtPath(Folder + file) as PluginImporter;
        Assert.IsNotNull(plugin, Folder + file + " is missing");

        Assert.IsFalse(plugin.GetCompatibleWithAnyPlatform(), "Any Platform");
        Assert.IsFalse(plugin.GetCompatibleWithPlatform(BuildTarget.WebGL), "WebGL");
        Assert.AreEqual(win32, plugin.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows), "Windows 32-bit");
        Assert.AreEqual(win64, plugin.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64), "Windows 64-bit");
        Assert.AreEqual(win64, plugin.GetCompatibleWithEditor(), "64-bit Editor");
    }
}
