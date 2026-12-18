using Hordebreak.Core;
using Hordebreak.Data;
using UnityEngine;

namespace Hordebreak.EditorTools
{
    /// <summary>
    /// 0.0.5: the shop between runs (12 upgrades, GDD "Meta-progression", balance sheet Meta_Upgrades) and the heroes
    /// (the Hunter and the Gravedigger, GDD "Characters", balance sheet Characters). Tuning is kept on rebuilds unless
    /// Reset Tuning is chosen; the catalog and the shop's card list are refilled every time.
    /// </summary>
    public static partial class SurvivorContentBuilder
    {
        private static MetaShopConfig metaShop;
        private static HeroCatalog heroCatalog;

        private static void BuildMeta(WeaponDefinition hunterWeapon, WeaponDefinition gravediggerWeapon,
            WeaponDefinition acolyteWeapon, WeaponDefinition ashwitchWeapon)
        {
            EnsureFolder(DataDir + "/Meta");
            EnsureFolder(DataDir + "/Heroes");

            var upgrades = new Object[]
            {
                Meta("Might", "Might", "+5% damage", MetaStat.Might, 5f, 5, 100, "Power"),
                Meta("Armour", "Armour", "-1 damage from every hit", MetaStat.Armour, 1f, 3, 150, "Shield"),
                Meta("MaxHealth", "Max health", "+10 max health", MetaStat.MaxHealth, 10f, 5, 80, "Vitality"),
                Meta("Recovery", "Recovery", "+0.1 health per second", MetaStat.Recovery, 0.1f, 5, 80, "Regeneration"),
                Meta("Speed", "Speed", "+4% move speed", MetaStat.Speed, 4f, 3, 100, "Swiftness"),
                Meta("Magnet", "Magnet", "+10% pickup radius", MetaStat.Magnet, 10f, 3, 60, "Magnet"),
                Meta("Growth", "Growth", "+5% XP", MetaStat.Growth, 5f, 5, 120, "Wisdom"),
                Meta("Greed", "Greed", "+10% gold", MetaStat.Greed, 10f, 5, 100, "Gold"),
                Meta("Reroll", "Reroll", "+1 reroll each run", MetaStat.Reroll, 1f, 3, 200, "Reroll"),
                Meta("Skip", "Skip", "+1 skip each run", MetaStat.Skip, 1f, 3, 50, "Skip"),
                Meta("Banish", "Banish", "+1 banish each run", MetaStat.Banish, 1f, 3, 200, "Banish"),
                Meta("SecondWind", "Second wind", "Rise once with half health", MetaStat.SecondWind, 1f, 1, 1000, "SecondWind"),
            };
            metaShop = Asset<MetaShopConfig>("Run/MetaShopConfig", a => Set(a, ("killsPerGold", 20), ("goldPerMinute", 5), ("winGold", 50)));
            SetObjects(metaShop, "upgrades", upgrades);

            HeroDefinition hunter = Asset<HeroDefinition>("Heroes/Hunter", a => Set(a,
                ("displayName", "The Hunter"), ("description", "A red-hooded hunter of the dead, quick on her feet, with a storm in her staff."),
                ("bonusText", "+10% move speed"), ("maxHealthBonus", 0f), ("moveSpeedPercent", 10f), ("regenerationBonus", 0f), ("rerolls", 0),
                ("goal", HeroGoal.None), ("goalAmount", 1), ("goalText", "")));
            Set(hunter, ("startingWeapon", hunterWeapon), ("rig", Rig("Hero")));

            HeroDefinition gravedigger = Asset<HeroDefinition>("Heroes/Gravedigger", a => Set(a,
                ("displayName", "The Gravedigger"), ("description", "He has buried this town twice over. Slow, stubborn and very hard to put down."),
                ("bonusText", "+30 max health, -10% move speed"), ("maxHealthBonus", 30f), ("moveSpeedPercent", -10f), ("regenerationBonus", 0f),
                ("rerolls", 0), ("goal", HeroGoal.DefeatBosses), ("goalAmount", 1), ("goalText", "Defeat a Warden")));
            Set(gravedigger, ("startingWeapon", gravediggerWeapon), ("rig", Rig("Gravedigger")));

            // 0.0.9 (GDD "Characters"): the last two heroes.
            HeroDefinition acolyte = Asset<HeroDefinition>("Heroes/Acolyte", a => Set(a,
                ("displayName", "The Acolyte"), ("description", "Sworn to the chapel on the hill. Her censer burns away the dead and keeps her on her feet."),
                ("bonusText", "+0.5 health per second, 1 reroll"), ("maxHealthBonus", 0f), ("moveSpeedPercent", 0f), ("regenerationBonus", 0.5f),
                ("rerolls", 1), ("areaPercent", 0f), ("goal", HeroGoal.SurviveSeconds), ("goalAmount", 300), ("goalText", "Survive to 5:00")));
            Set(acolyte, ("startingWeapon", acolyteWeapon), ("rig", Rig("Acolyte")));

            HeroDefinition ashwitch = Asset<HeroDefinition>("Heroes/Ashwitch", a => Set(a,
                ("displayName", "The Ashwitch"), ("description", "She was burnt once and walked out of the fire. Everything she casts burns wider."),
                ("bonusText", "+15% area"), ("maxHealthBonus", 0f), ("moveSpeedPercent", 0f), ("regenerationBonus", 0f),
                ("rerolls", 0), ("areaPercent", 15f), ("goal", HeroGoal.TotalKills), ("goalAmount", 1000), ("goalText", "Kill 1,000 enemies")));
            Set(ashwitch, ("startingWeapon", ashwitchWeapon), ("rig", Rig("Ashwitch")));

            heroCatalog = Asset<HeroCatalog>("Heroes/HeroCatalog", _ => { });
            SetObjects(heroCatalog, "heroes", new Object[] { hunter, gravedigger, acolyte, ashwitch });
            BakePortraits(new[] { hunter, gravedigger, acolyte, ashwitch });
        }

        private const string PortraitDir = Root + "/Art/Pixel/Portraits";
        private const int PortraitWidth = 56, PortraitHeight = 64;

        // The hero select cards' pictures (0.0.9): each hero's rig drawn small at one shared scale, saved as pixel art
        // and set on the hero. Needs a graphics device: a build without one keeps the pictures already there.
        private static void BakePortraits(HeroDefinition[] heroes)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Debug.LogWarning("[Hordebreak] No graphics device: hero portraits not redrawn.");
                return;
            }
            EnsureFolder(PortraitDir);
            float view = 0f;
            foreach (HeroDefinition hero in heroes) view = Mathf.Max(view, AssetPreviews.ViewHeight(hero.Rig));
            // The preview renderer's first picture can come out empty (seen 0.1: a blank Hunter), so one is drawn and thrown away.
            if (heroes.Length > 0) Object.DestroyImmediate(AssetPreviews.Portrait(heroes[0].Rig, PortraitWidth, PortraitHeight, view));
            foreach (HeroDefinition hero in heroes)
            {
                Texture2D picture = AssetPreviews.Portrait(hero.Rig, PortraitWidth, PortraitHeight, view);
                if (picture == null) continue;
                string path = $"{PortraitDir}/Portrait_{hero.name}.png";
                System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                UnityEditor.AssetDatabase.ImportAsset(path, UnityEditor.ImportAssetOptions.ForceUpdate);
                Set(hero, ("portrait", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path)));
            }
        }

        private static MetaUpgradeDefinition Meta(string file, string title, string effect, MetaStat stat, float amount, int levels,
            int firstPrice, string icon)
        {
            MetaUpgradeDefinition upgrade = Asset<MetaUpgradeDefinition>("Meta/" + file, a => Set(a,
                ("title", title), ("effect", effect), ("stat", stat), ("amountPerLevel", amount), ("levels", levels), ("firstPrice", firstPrice)));
            Set(upgrade, ("icon", Icon(icon)));
            return upgrade;
        }

        /// <summary>Replaces an object list field's contents with <paramref name="items"/>, in order.</summary>
        private static void SetObjects(Object target, string name, Object[] items)
        {
            var so = new UnityEditor.SerializedObject(target);
            UnityEditor.SerializedProperty list = so.FindProperty(name);
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEditor.EditorUtility.SetDirty(target);
        }
    }
}
