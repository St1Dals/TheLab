using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using HarmonyLib;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using TheLab.SkinColor;
using Settings = TheLab.SkinColor.Settings;

internal static class Tests
{
    private const ulong First = 76561198000000001UL;
    private static int passed;

    private static void Check(bool success, string title)
    {
        if (!success) throw new Exception("FAIL " + title);
        Console.WriteLine("OK " + title);
        passed++;
    }

    private static void Reject(System.Action action, string title)
    {
        bool rejected = false;
        try { action(); }
        catch (InvalidDataException) { rejected = true; }
        catch (OverflowException) { rejected = true; }
        catch (Newtonsoft.Json.JsonException) { rejected = true; }
        Check(rejected, title);
    }

    public static int Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SkinColor-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Run(directory);
            Console.WriteLine("Passed " + passed + " checks.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }
    }

    private static void Run(string dir)
    {
        string xml = Path.Combine(dir, "TheLab.SkinColor.xml");
        string json = Path.Combine(dir, "PlayerData.json");
        var settings = Settings.Load(dir);
        var db = new Assignments(dir, settings);
        Check(settings.Enabled && settings.Colors.Count == 8 && settings.Whitelist.Count == 0 &&
              File.ReadAllText(json) == "{}" && Directory.GetFiles(dir).Length == 2, "fresh defaults");
        string template = File.ReadAllText(xml);
        var source = XElement.Load(xml);
        source.Element("Whitelist").Add(new XElement("SteamID", First));
        source.Save(xml);
        settings = Settings.Load(dir);
        db = new Assignments(dir, settings);
        Rgb color;
        Check(!db.TryAssign(First, out color) && !db.TryAssign(0, out color) && File.ReadAllText(json) == "{}",
            "whitelist and invalid IDs do not consume slots");
        for (int i = 0; i < 10; i++)
        {
            if (i == 5) db = new Assignments(dir, Settings.Load(dir));
            Rgb expected = settings.Colors[i % 8];
            Check(db.TryAssign(First + 1 + (ulong)i, out color) && color.R == expected.R &&
                  color.G == expected.G && color.B == expected.B, "assignment " + (i + 1));
            Check(db.TryAssign(First + 1, out color) && color.R == 244, "rejoin " + (i + 1));
        }
        string saved = File.ReadAllText(json);
        Check(saved.Contains("\"76561198000000002\": [244, 230, 210]") && !saved.Contains(First.ToString()),
            "Steam64 to RGB JSON format");
        source.Element("Whitelist").Add(new XElement("SteamID", First + 1));
        source.Save(xml);
        db = new Assignments(dir, Settings.Load(dir));
        Check(!db.TryAssign(First + 1, out color) && File.ReadAllText(json) == saved, "existing assignment bypassed");
        File.WriteAllText(xml, template);
        db = new Assignments(dir, Settings.Load(dir));
        Check(db.TryAssign(First + 1, out color) && color.R == 244, "removal from whitelist restores color");
        File.Delete(json);
        db = new Assignments(dir, Settings.Load(dir));
        Check(db.TryAssign(First + 55, out color) && color.R == 244, "wipe starts at first preset");

        source.Element("SkinColors").ReplaceNodes(XElement.Parse("<Color R='0' G='255' B='7' />"));
        source.Save(xml);
        db = new Assignments(dir, Settings.Load(dir));
        Check(db.TryAssign(First + 55, out color) && color.R == 244 &&
              db.TryAssign(First + 56, out color) && color.R == 0 && color.G == 255 && color.B == 7,
              "changed palette affects only new players");
        string custom = File.ReadAllText(xml);
        File.WriteAllText(xml, custom.Replace("G=\"255\"", "G=\"256\""));
        Reject(() => Settings.Load(dir), "reject RGB over 255");
        source.Element("SkinColors").RemoveNodes();
        source.Save(xml);
        Reject(() => Settings.Load(dir), "reject empty palette");
        File.WriteAllText(xml, template);
        foreach (var bad in new [] { "{", "{\"wrong\":[10,20,30]}", "{\"76561198000000001\":[0,0,500]}",
            "{\"76561198000000001\":[1,2,3],\"76561198000000001\":[4,5,6]}" })
        {
            File.WriteAllText(json, bad);
            Reject(() => new Assignments(dir, Settings.Load(dir)), "reject invalid data");
            Check(File.ReadAllText(json) == bad, "damaged file not overwritten");
        }
        File.WriteAllText(xml, template.Replace("<Enabled>true", "<Enabled>false"));
        db = new Assignments(dir, Settings.Load(dir));
        Check(!db.TryAssign(First + 2, out color), "disabled skips broken data");
        File.Delete(json);
        settings = Settings.Load(dir);
        db = new Assignments(dir, settings);
        Check(!File.Exists(json), "disabled does not create database");

        File.WriteAllText(xml, template);
        settings = Settings.Load(dir);
        db = new Assignments(dir, settings);
        File.Delete(json);
        Directory.CreateDirectory(json);
        bool failed = false;
        try { db.TryAssign(First, out color); }
        catch (IOException) { failed = true; }
        catch (UnauthorizedAccessException) { failed = true; }
        Directory.Delete(json);
        Check(failed && Directory.GetFiles(dir, "*.tmp").Length == 0 &&
              db.TryAssign(First + 60, out color) && color.R == 244, "failed save rolls back cursor");

        int[] ids = { 2, 4, 6, 8 };
        string[] tags = { "a", "b", "c", "d" };
        string[] props = { "A", "B", "C", "D" };
        Appearance.FilterSkins(ref ids, ref tags, ref props, id => id == 2 || id == 6);
        Check(ids.Length == 2 && ids[0] == 4 && ids[1] == 8 && tags[0] == "b" && tags[1] == "d" &&
              props[0] == "B" && props[1] == "D", "preserve parallel skin metadata");
        Appearance.FilterSkins(ref ids, ref tags, ref props, id => true);
        Check(ids.Length == 0 && tags.Length == 0 && props.Length == 0, "all filtered");
        Check(SkinColorPlugin.FindTarget().Name == "addPlayer", "real server addPlayer signature");
        settings.Whitelist.Add(First);
        ExerciseHook(db);
    }

    // Local stand-in only. No Unity world, network connection or Steam account is required.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Join(SteamPlayerID playerID, Color skin, int shirtItem, int pantsItem, int hatItem,
        int backpackItem, int vestItem, int maskItem, int glassesItem,
        int[] skinItems, string[] skinTags, string[] skinDynamicProps)
    {
        int count = shirtItem + pantsItem + hatItem + backpackItem + vestItem + maskItem + glassesItem;
        return count * 1000 + (int)Math.Round(skin.r * 255);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int JoinAs(ulong id)
    {
        var player = new SteamPlayerID(new CSteamID(id), 0, "test", "test", "", new CSteamID(0));
        return Join(player, new Color(0, 0, 0, 1), 1, 1, 1, 1, 1, 1, 1,
                    new int[0], new string[0], new string[0]);
    }

    private static void ExerciseHook(Assignments db)
    {
        const string owner = "thelab.skincolor.tests";
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var field = typeof(SkinColorPlugin).GetField("active", flags);
        var method = typeof(Tests).GetMethod("Join", flags);
        var harmony = new Harmony(owner);
        try
        {
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(SkinColorPlugin), "BeforeAddPlayer"));
            field.SetValue(null, db);
            Check(JoinAs(First) == 7000, "whitelisted skin and cosmetics unchanged");
            Check(JoinAs(First + 14) == 217, "prefix sets RGB and clears seven cosmetics");
            Check(JoinAs(First + 14) == 217, "prefix repeat join");
        }
        finally
        {
            field.SetValue(null, null);
            harmony.Unpatch(method, HarmonyPatchType.Prefix, owner);
        }
        Check(JoinAs(First + 14) == 7000, "unpatch restores original call");
    }
}
