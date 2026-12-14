using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace TheLab.SkinColor
{
    internal sealed class Assignments
    {
        private readonly Settings settings;
        private readonly Dictionary<ulong, Rgb> players = new Dictionary<ulong, Rgb>();
        private readonly string path;

        internal Assignments(string directory, Settings settings)
        {
            this.settings = settings;
            path = Path.Combine(directory, "PlayerData.json");
            if (!settings.Enabled) return;
            if (File.Exists(path)) Read();
            else Save();
        }

        internal bool TryAssign(ulong id, out Rgb color)
        {
            color = default(Rgb);
            if (!settings.Enabled || !Settings.IsPlayer(id) || settings.Whitelist.Contains(id))
                return false;

            lock (players)
            {
                if (players.TryGetValue(id, out color)) return true;

                // One permanent entry per player, so no separate cursor is needed.
                color = settings.Colors[players.Count % settings.Colors.Count];
                players.Add(id, color);
                try { Save(); }
                catch
                {
                    players.Remove(id);
                    throw;
                }
                return true;
            }
        }

        private void Read()
        {
            using (var file = File.OpenText(path))
            using (var reader = new JsonTextReader(file))
            {
                Require(reader, JsonToken.StartObject);
                while (true)
                {
                    if (!reader.Read()) throw new InvalidDataException("Incomplete PlayerData.json.");
                    if (reader.TokenType == JsonToken.EndObject) break;
                    if (reader.TokenType != JsonToken.PropertyName)
                        throw new InvalidDataException("Expected Steam64 as JSON key.");
                    ulong id = Settings.ParseId((string)reader.Value);
                    if (players.ContainsKey(id)) throw new InvalidDataException("Duplicate Steam64 in PlayerData.json.");
                    Require(reader, JsonToken.StartArray);
                    var rgb = new Rgb(Channel(reader), Channel(reader), Channel(reader));
                    Require(reader, JsonToken.EndArray);
                    players.Add(id, rgb);
                }
                if (reader.Read()) throw new InvalidDataException("Extra content in PlayerData.json.");
            }
        }

        private static byte Channel(JsonReader reader)
        {
            Require(reader, JsonToken.Integer);
            return Convert.ToByte(reader.Value, CultureInfo.InvariantCulture);
        }

        private static void Require(JsonReader reader, JsonToken expected)
        {
            if (!reader.Read() || reader.TokenType != expected)
                throw new InvalidDataException("PlayerData.json expected " + expected);
        }

        private void Save()
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var output = new StreamWriter(file, new UTF8Encoding(false)))
                using (var writer = new JsonTextWriter(output))
                {
                    writer.Formatting = Formatting.Indented;
                    writer.WriteStartObject();
                    foreach (var player in players)
                    {
                        writer.WritePropertyName(player.Key.ToString(CultureInfo.InvariantCulture));
                        var rgb = player.Value;
                        writer.WriteRawValue(string.Format(CultureInfo.InvariantCulture,
                            "[{0}, {1}, {2}]", rgb.R, rgb.G, rgb.B));
                    }
                    writer.WriteEndObject();
                    writer.Flush();
                    file.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
