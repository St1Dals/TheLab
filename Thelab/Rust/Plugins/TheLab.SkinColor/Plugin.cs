using System;
using System.Reflection;
using HarmonyLib;
using Rocket.Core.Plugins;
using SDG.Unturned;
using UnityEngine;
using Logger = Rocket.Core.Logging.Logger;

namespace TheLab.SkinColor
{
    public sealed class SkinColorPlugin : RocketPlugin
    {
        private const string PatchId = "thelab.rust.skincolor";
        private static Assignments active;
        private Harmony harmony;
        private MethodInfo target;

        protected override void Load()
        {
            try
            {
                Settings config = Settings.Load(Directory);
                if (!config.Enabled)
                {
                    Logger.Log("TheLab.SkinColor disabled.", ConsoleColor.Gray);
                    return;
                }

                var assignments = new Assignments(Directory, config);
                // All server admission paths reach addPlayer before the first appearance packet.
                target = FindTarget();
                harmony = new Harmony(PatchId);
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(SkinColorPlugin), "BeforeAddPlayer"));
                active = assignments;
                Logger.Log("TheLab.SkinColor active. Presets: " + config.Colors.Count +
                           ", whitelist: " + config.Whitelist.Count, ConsoleColor.Green);
            }
            catch (Exception ex)
            {
                Detach();
                Logger.LogError("TheLab.SkinColor failed to initialize. " + ex);
                throw;
            }
        }

        protected override void Unload()
        {
            Detach();
        }

        private void Detach()
        {
            active = null;
            if (harmony != null && target != null)
                harmony.Unpatch(target, HarmonyPatchType.Prefix, PatchId);
            harmony = null;
            target = null;
        }

        internal static MethodInfo FindTarget()
        {
            MethodInfo method = typeof(Provider).GetMethod("addPlayer",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null || method.ReturnType != typeof(SteamPlayer))
                throw new MissingMethodException("Unexpected Unturned Provider.addPlayer signature.");

            var parameters = method.GetParameters();
            var prefix = typeof(SkinColorPlugin).GetMethod("BeforeAddPlayer", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var expected in prefix.GetParameters())
            {
                var type = expected.ParameterType;
                if (type.IsByRef) type = type.GetElementType();
                if (!Array.Exists(parameters, p => p.Name == expected.Name && p.ParameterType == type))
                    throw new MissingMethodException("Unexpected addPlayer parameter: " + expected.Name);
            }
            return method;
        }

        private static void BeforeAddPlayer(SteamPlayerID playerID, ref Color skin,
            ref int shirtItem, ref int pantsItem, ref int hatItem, ref int backpackItem,
            ref int vestItem, ref int maskItem, ref int glassesItem,
            ref int[] skinItems, ref string[] skinTags, ref string[] skinDynamicProps)
        {
            Assignments policy = active;
            // SteamPlayerID.operator == dereferences both operands, including null.
            if (policy == null || ReferenceEquals(playerID, null)) return;
            try
            {
                Rgb rgb;
                if (!policy.TryAssign(playerID.steamID.m_SteamID, out rgb)) return;
                skin = new Color(rgb.R / 255f, rgb.G / 255f, rgb.B / 255f, 1f);
                shirtItem = pantsItem = hatItem = backpackItem = vestItem = maskItem = glassesItem = 0;
                Appearance.FilterSkins(ref skinItems, ref skinTags, ref skinDynamicProps, IsWeaponSkin);
            }
            catch (Exception ex)
            {
                // A storage error must not break joining the server.
                Logger.LogError("TheLab.SkinColor could not fully apply appearance. " + ex.Message);
            }
        }

        private static bool IsWeaponSkin(int definition)
        {
            if (definition == 0) return false;
            Guid itemGuid, vehicleGuid;
            Provider.provider.economyService.getInventoryTargetID(definition, out itemGuid, out vehicleGuid);
            var item = Assets.find<ItemAsset>(itemGuid);
            return item is ItemGunAsset || item is ItemMeleeAsset || item is ItemThrowableAsset;
        }
    }
}
