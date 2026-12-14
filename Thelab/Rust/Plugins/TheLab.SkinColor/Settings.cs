using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace TheLab.SkinColor
{
    internal struct Rgb
    {
        internal readonly byte R, G, B;

        internal Rgb(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }
    }

    internal sealed class Settings
    {
        private const string FileName = "TheLab.SkinColor.xml";
        internal bool Enabled { get; private set; }
        internal readonly HashSet<ulong> Whitelist = new HashSet<ulong>();
        internal readonly List<Rgb> Colors = new List<Rgb>();

        internal static Settings Load(string directory)
        {
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, FileName);
            if (!File.Exists(path))
            {
                using (Stream template = typeof(Settings).Assembly.GetManifestResourceStream(FileName))
                {
                    if (template == null) throw new InvalidDataException("Missing embedded XML configuration.");
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                        template.CopyTo(file);
                }
            }

            var options = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            XElement root;
            using (var reader = XmlReader.Create(path, options))
                root = XElement.Load(reader);

            if (root.Name != "Configuration") throw new InvalidDataException("Expected Configuration root.");
            var config = new Settings();
            bool enabled;
            if (!bool.TryParse(One(root, "Enabled").Value.Trim(), out enabled))
                throw new InvalidDataException("Enabled must be true or false.");
            config.Enabled = enabled;
            if (!enabled) return config;

            foreach (var node in One(root, "Whitelist").Elements())
            {
                if (node.Name != "SteamID") throw new InvalidDataException("Expected Whitelist/SteamID.");
                config.Whitelist.Add(ParseId(node.Value.Trim()));
            }
            foreach (var node in One(root, "SkinColors").Elements())
            {
                if (node.Name != "Color") throw new InvalidDataException("Expected SkinColors/Color.");
                config.Colors.Add(new Rgb(Channel(node, "R"), Channel(node, "G"), Channel(node, "B")));
            }
            if (config.Colors.Count == 0) throw new InvalidDataException("SkinColors is empty.");
            return config;
        }

        private static XElement One(XElement parent, string name)
        {
            var node = parent.Element(name);
            if (node == null || System.Linq.Enumerable.Count(parent.Elements(name)) != 1)
                throw new InvalidDataException("Expected exactly one " + name + " element.");
            return node;
        }

        private static byte Channel(XElement color, string name)
        {
            byte value;
            if (!byte.TryParse((string)color.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out value))
                throw new InvalidDataException("Color " + name + " must be 0..255.");
            return value;
        }

        internal static ulong ParseId(string text)
        {
            ulong id;
            if (text == null || text.Length != 17 ||
                !ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) || !IsPlayer(id))
                throw new InvalidDataException("Expected a valid Steam64 player ID.");
            return id;
        }

        internal static bool IsPlayer(ulong id)
        {
            // Public universe, individual account, desktop instance, nonzero account number.
            return (id >> 32) == 0x01100001UL && (uint)id != 0;
        }
    }
}
