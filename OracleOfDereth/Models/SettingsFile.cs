using System;
using Decal.Adapter;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Xml;

namespace OracleOfDereth
{
    public static class SettingsFile
    {
        private static XmlDocument _doc;
        private static string _filePath;

        public static string ProfileId { get; private set; }
        public static string ProfileDirectory => Path.GetDirectoryName(_filePath);

        public static void Init()
        {
            var character = CoreManager.Current.CharacterFilter;
            Init(character.Server, character.Name);
        }

        public static void Init(string server, string character, string directory = null)
        {
            if (string.IsNullOrWhiteSpace(server) || string.IsNullOrWhiteSpace(character))
                throw new ArgumentException("Settings require a server and character.");
            server = server.Trim();
            character = character.Trim();
            XmlConvert.VerifyXmlChars(server);
            XmlConvert.VerifyXmlChars(character);
            using (var hash = SHA256.Create())
                ProfileId = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(
                    server.ToUpperInvariant() + "\0" + character.ToUpperInvariant()))).Replace("-", "");

            string root = Path.GetFullPath(directory ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Personal), @"Decal Plugins\Oracle of Dereth"));
            _filePath = Path.Combine(root, "profiles", ProfileId, "settings.xml");
            _doc = NewDocument();
            Locked(() =>
            {
                if (!File.Exists(_filePath))
                {
                    string legacy = Path.Combine(root, "settings.xml");
                    if (File.Exists(legacy))
                    {
                        try { _doc = ReadDocument(legacy); }
                        catch (XmlException ex) { Util.Log(ex); }
                    }
                    _doc.DocumentElement.SetAttribute("server", server);
                    _doc.DocumentElement.SetAttribute("character", character);
                    Save();
                    if (!File.Exists(_filePath)) throw new IOException("Could not create the Oracle settings profile.");
                }

                string favorites = Path.Combine(ProfileDirectory, "favorites.csv");
                if (!File.Exists(favorites) && !File.Exists(favorites + ".bak"))
                {
                    string legacy = QuestDataFile.ServerPath("-favorites", server, root);
                    if (!File.Exists(legacy)) legacy += ".bak";
                    if (File.Exists(legacy))
                        QuestDataFile.Write(favorites, File.ReadAllLines(legacy));
                }
            });
            Load();
        }

        public static string ViewKey(string window)
        {
            if (ProfileId == null) throw new InvalidOperationException("Initialize settings before creating Oracle windows.");
            return "OracleOfDereth:" + ProfileId + ":" + window;
        }

        private static void Load()
        {
            _doc = NewDocument();
            try
            {
                Locked(() =>
                {
                    try { _doc = Read(); }
                    catch (XmlException ex)
                    {
                        Util.Log(ex);
                        File.Delete(_filePath);
                        Save();
                    }
                    if (!File.Exists(_filePath)) Save();
                });
            }
            catch (Exception ex) { Util.Log(ex); }
        }

        private static XmlDocument Read()
        {
            if (!File.Exists(_filePath)) return NewDocument();
            return ReadDocument(_filePath);
        }

        private static XmlDocument ReadDocument(string path)
        {
            var loaded = new XmlDocument();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                loaded.Load(stream);
            if (loaded.DocumentElement == null || loaded.DocumentElement.Name != "Settings")
                throw new XmlException("Settings file has no Settings root element.");
            return loaded;
        }

        private static XmlDocument NewDocument()
        {
            var document = new XmlDocument();
            document.AppendChild(document.CreateXmlDeclaration("1.0", "utf-8", null));
            document.AppendChild(document.CreateElement("Settings"));
            return document;
        }

        public static string GetSetting(string key, string defaultValue)
        {
            try
            {
                XmlNode node = _doc.SelectSingleNode($"/Settings/{key}");
                if (node != null && node.InnerText.Length > 0)
                {
                    return node.InnerText;
                }
            }
            catch (Exception ex)
            {
                Util.Log(ex);
            }

            return defaultValue;
        }

        public static void PutSetting(string key, string value)
        {
            try
            {
                Locked(() =>
                {
                    // Merge this one change into the latest file, never a client's stale copy.
                    _doc = Read();
                    XmlNode root = _doc.DocumentElement;
                    XmlNode node = root.SelectSingleNode(key);
                    if (node == null)
                    {
                        node = _doc.CreateElement(key);
                        root.AppendChild(node);
                    }

                    node.InnerText = value;
                    Save();
                });
            }
            catch (Exception ex)
            {
                Util.Log(ex);
            }
        }

        private static void Locked(Action action)
        {
            string path = Path.GetFullPath(_filePath).ToUpperInvariant();
            using (var hash = SHA256.Create())
            using (var mutex = new Mutex(false, @"Local\OracleOfDereth.Settings." +
                BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-", "")))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(1000); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) throw new IOException("Settings are busy; try again in a moment.");
                try { action(); }
                finally { mutex.ReleaseMutex(); }
            }
        }

        private static void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string tempPath = Path.Combine(dir, $"settings-{Guid.NewGuid():N}.tmp");
                try
                {
                    _doc.Save(tempPath);
                    if (File.Exists(_filePath)) File.Replace(tempPath, _filePath, null, true);
                    else File.Move(tempPath, _filePath);
                }
                finally
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
            }
            catch (Exception ex)
            {
                Util.Log(ex);
                Util.Chat("Oracle of Dereth could not save settings. See errors.txt.", Util.ColorPink);
            }
        }
    }
}
