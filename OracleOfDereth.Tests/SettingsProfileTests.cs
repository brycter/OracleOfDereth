using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using OracleOfDereth;

internal static class SettingsProfileTests
{
    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "OracleProfiles-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var pathField = typeof(SettingsFile).GetField("_filePath", BindingFlags.Static | BindingFlags.NonPublic);
        var docField = typeof(SettingsFile).GetField("_doc", BindingFlags.Static | BindingFlags.NonPublic);
        object oldPath = pathField.GetValue(null), oldDoc = docField.GetValue(null);
        try
        {
            string legacy = Path.Combine(root, "settings.xml");
            string original = "<Settings><OracleTextSize>2</OracleTextSize><HourlyTrackedItems>Token</HourlyTrackedItems></Settings>";
            File.WriteAllText(legacy, original);
            string oldFavorites = Path.Combine(root, "quest-history", "conquest-favorites.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(oldFavorites));
            File.WriteAllLines(oldFavorites, new[] { "Flag", "questb", "questa" });
            SettingsFile.Init("Conquest", "Alice", root);
            string alice = SettingsFile.ProfileDirectory;
            string aliceView = SettingsFile.ViewKey("Main");
            Assert(SettingsFile.GetSetting("OracleTextSize", "") == "2", "Legacy text setting was not migrated.");
            Assert(File.ReadAllLines(Path.Combine(alice, "favorites.csv")).SequenceEqual(new[] { "Flag", "questb", "questa" }),
                "Favorites migration changed the order.");
            var columns = typeof(ItemList).Assembly.GetType("OracleOfDereth.ItemColumnOptions", true);
            columns.GetMethod("SetVisible").Invoke(null, new object[] { "Inventory", 8, true });
            Assert(!(bool)columns.GetMethod("Visible").Invoke(null, new object[] { "Trade", 8 }),
                "Inventory and Trade share column choices.");
            columns.GetMethod("SetWidth").Invoke(null, new object[] { "Inventory", 2, 175 });
            SettingsFile.PutSetting("OracleTextSize", "1");
            SettingsFile.PutSetting("HourlyTrackedItems", "");
            SettingsFile.Init("Conquest", "Bob", root);
            Assert(SettingsFile.ProfileDirectory != alice && SettingsFile.ViewKey("Main") != aliceView, "Characters share a profile or window key.");
            Assert(SettingsFile.GetSetting("OracleTextSize", "") == "2", "New character inherited another character's edits.");
            Assert(!(bool)columns.GetMethod("Visible").Invoke(null, new object[] { "Inventory", 8 }), "Column visibility leaked across characters.");
            SettingsFile.PutSetting("OracleTextSize", "0");
            SettingsFile.Init("Other", "Alice", root);
            Assert(SettingsFile.ProfileDirectory != alice && SettingsFile.ViewKey("Main") != aliceView, "Servers share a profile.");
            Assert(!File.Exists(Path.Combine(SettingsFile.ProfileDirectory, "favorites.csv")), "Favorites leaked across servers.");
            SettingsFile.Init("conquest", "ALICE", root);
            Assert(SettingsFile.ProfileDirectory == alice && SettingsFile.GetSetting("OracleTextSize", "") == "1",
                "Returning to a profile lost settings or identity casing changed its path.");
            Assert((bool)columns.GetMethod("Visible").Invoke(null, new object[] { "Inventory", 8 }) &&
                (int)columns.GetMethod("Width").Invoke(null, new object[] { "Inventory", 2 }) == 175,
                "Returning to a profile lost its column choices or widths.");
            Assert(SettingsFile.GetSetting("HourlyTrackedItems", "") == "", "Removed values were restored from legacy settings.");
            Assert(File.ReadAllText(legacy) == original, "Migration altered shared settings.");
            Assert(File.ReadAllLines(oldFavorites).SequenceEqual(new[] { "Flag", "questb", "questa" }), "Migration altered old favorites.");
            SettingsFile.Init("A/B", "C", root);
            string unusual = SettingsFile.ProfileDirectory;
            SettingsFile.Init("A?B", "C", root);
            Assert(SettingsFile.ProfileDirectory != unusual, "Unsafe filename characters caused a profile collision.");
            Assert(Path.GetFullPath(SettingsFile.ProfileDirectory).StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar),
                "Profile escaped its root.");
            try { SettingsFile.Init("", "Alice", root); throw new Exception("Missing server was accepted."); }
            catch (ArgumentException) { }
            try { SettingsFile.Init("Conquest", "", root); throw new Exception("Missing character was accepted."); }
            catch (ArgumentException) { }
            File.WriteAllText(legacy, "<broken");
            SettingsFile.Init("Conquest", "New character", root);
            Assert(SettingsFile.GetSetting("OracleTextSize", "default") == "default" &&
                File.ReadAllText(legacy) == "<broken", "Malformed legacy settings prevented a fresh profile or were modified.");
        }
        finally
        {
            pathField.SetValue(null, oldPath);
            docField.SetValue(null, oldDoc);
            Directory.Delete(root, true);
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
