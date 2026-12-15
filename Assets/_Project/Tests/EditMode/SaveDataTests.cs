using System.Collections.Generic;
using Hordebreak.Core;
using NUnit.Framework;

namespace Hordebreak.Tests.EditMode
{
    public class SaveDataTests
    {
        private static readonly List<string> Order = new List<string> { "Graveyard", "Drowned", "Ossuary" };

        [Test]
        public void IsUnlocked_NewSave_OnlyTheFirstStage()
        {
            var save = new SaveData();
            Assert.IsTrue(save.IsUnlocked(Order, 0));
            Assert.IsFalse(save.IsUnlocked(Order, 1));
            Assert.IsFalse(save.IsUnlocked(Order, 5), "out of range");
        }

        [Test]
        public void RecordRun_Win_OpensTheNextStage()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 600f, won: true, gold: 0, kills: 0);
            Assert.IsTrue(save.IsUnlocked(Order, 1));
            Assert.IsFalse(save.IsUnlocked(Order, 2));
        }

        [Test]
        public void RecordRun_Loss_OpensNothingButKeepsTheBestTime()
        {
            var save = new SaveData();
            Assert.IsTrue(save.RecordRun("Graveyard", 300f, won: false, gold: 40, kills: 900));
            Assert.IsFalse(save.IsUnlocked(Order, 1));
            Assert.AreEqual(300f, save.BestSeconds("Graveyard"));
            Assert.AreEqual(40, save.gold);
            Assert.AreEqual(900, save.totalKills);
        }

        [Test]
        public void RecordRun_ShorterRun_IsNotABestAndKeepsTheOld()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 300f, false, 0, 0);
            Assert.IsFalse(save.RecordRun("Graveyard", 200f, false, 0, 0));
            Assert.AreEqual(300f, save.BestSeconds("Graveyard"));
            Assert.AreEqual(2, save.Find("Graveyard").runs);
        }

        [Test]
        public void RecordRun_ClearedStaysCleared()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 600f, true, 0, 0);
            save.RecordRun("Graveyard", 100f, false, 0, 0);
            Assert.IsTrue(save.IsCleared("Graveyard"));
        }

        [Test]
        public void Json_RoundTrip_KeepsEverything()
        {
            var save = new SaveData();
            save.RecordRun("Drowned", 512f, true, 75, 1200);
            save.settings.sfxVolume = 0.4f;
            save.settings.damageNumbers = false;
            SaveData back = SaveData.FromJson(save.ToJson());
            Assert.IsNotNull(back);
            Assert.AreEqual(75, back.gold);
            Assert.AreEqual(512f, back.BestSeconds("Drowned"));
            Assert.IsTrue(back.IsCleared("Drowned"));
            Assert.AreEqual(0.4f, back.settings.sfxVolume, 1e-6f);
            Assert.IsFalse(back.settings.damageNumbers);
        }

        [Test]
        public void FromJson_DamagedText_IsNull()
        {
            Assert.IsNull(SaveData.FromJson(""));
            Assert.IsNull(SaveData.FromJson("{ not json"));
        }

        [Test]
        public void FromJson_OutOfRangeOptions_AreClamped()
        {
            SaveData back = SaveData.FromJson("{\"version\":1,\"gold\":-5,\"settings\":{\"masterVolume\":4,\"screenShake\":-1}}");
            Assert.IsNotNull(back);
            Assert.AreEqual(0, back.gold);
            Assert.AreEqual(1f, back.settings.masterVolume);
            Assert.AreEqual(0f, back.settings.screenShake);
            Assert.IsNotNull(back.stages);
        }

        [Test]
        public void FromJson_VersionOneFile_LoadsWithAnEmptyShopAndTheFirstHero()
        {
            const string v1 = "{\"version\":1,\"gold\":120,\"totalKills\":50,\"totalRuns\":2,\"stages\":[],\"settings\":{}}";
            SaveData save = SaveData.FromJson(v1);
            Assert.IsNotNull(save);
            Assert.AreEqual(120, save.gold);
            Assert.AreEqual(SaveData.CurrentVersion, save.version);
            Assert.IsNotNull(save.shop);
            Assert.AreEqual(0, save.shop.Count);
            Assert.AreEqual("", save.hero);
        }

        [Test]
        public void ToJson_ShopAndHero_SurviveARoundTrip()
        {
            var save = new SaveData { gold = 500, hero = "Gravedigger", bossKills = 3 };
            MetaShop.TryBuy(save, "Might", 100, 5);
            SaveData loaded = SaveData.FromJson(save.ToJson());
            Assert.AreEqual(1, loaded.ShopLevelOf("Might"));
            Assert.AreEqual(400, loaded.gold);
            Assert.AreEqual("Gravedigger", loaded.hero);
            Assert.AreEqual(3, loaded.bossKills);
        }

        [Test]
        public void Repair_DamagedShop_DropsBadRecordsAndNegativeValues()
        {
            var save = new SaveData();
            save.shop.Add(null);
            save.shop.Add(new ShopLevel { id = "", level = 2 });
            save.shop.Add(new ShopLevel { id = "Might", level = -3, spent = -10 });
            save.Repair();
            Assert.AreEqual(1, save.shop.Count);
            Assert.AreEqual(0, save.ShopLevelOf("Might"));
            Assert.AreEqual(0, save.shop[0].spent);
        }

        [Test]
        public void FromJson_OptionsFromBefore005_TakeTheNewDefaults()
        {
            SaveData save = SaveData.FromJson("{\"version\":1,\"settings\":{\"masterVolume\":0.5}}");
            Assert.AreEqual(0.5f, save.settings.masterVolume, 1e-6f);
            Assert.AreEqual(1f, save.settings.flashes);
            Assert.AreEqual(1f, save.settings.effectOpacity);
            Assert.IsTrue(save.settings.pauseOnFocusLoss);
            Assert.IsFalse(save.settings.slowMode);
            Assert.AreEqual("", save.settings.keyBindings);
        }

        [Test]
        public void Clamp_EffectOpacityAndFlashes_StayInRange()
        {
            var settings = new GameSettings { effectOpacity = 0f, flashes = 3f, keyBindings = null };
            settings.Clamp();
            Assert.AreEqual(GameSettings.MinEffectOpacity, settings.effectOpacity);
            Assert.AreEqual(1f, settings.flashes);
            Assert.AreEqual("", settings.keyBindings);
        }

        [Test]
        public void Clamp_DisplayAndReadabilityOptions_StayInRange()
        {
            var settings = new GameSettings
            {
                frameCap = 5, resolutionWidth = 1920, resolutionHeight = 0, renderScale = 0.1f, interfaceScale = 9f,
            };

            settings.Clamp();

            Assert.AreEqual(GameSettings.MinFrameCap, settings.frameCap, "A cap that is on never drops below its floor.");
            Assert.AreEqual(0, settings.resolutionWidth, "A half-set resolution falls back to the screen's own.");
            Assert.AreEqual(0, settings.resolutionHeight);
            Assert.AreEqual(GameSettings.MinRenderScale, settings.renderScale);
            Assert.AreEqual(GameSettings.MaxInterfaceScale, settings.interfaceScale);
        }

        [Test]
        public void Clamp_NoFrameCap_StaysOff()
        {
            var settings = new GameSettings { frameCap = -3 };

            settings.Clamp();

            Assert.AreEqual(0, settings.frameCap);
        }

        [Test]
        public void RecordNight_KeepsTheLongestNight_BanksGoldWithoutCountingARun()
        {
            var save = new SaveData();
            save.RecordRun("Graveyard", 600f, won: true, gold: 100, kills: 2000);

            Assert.IsTrue(save.RecordNight("Graveyard", 1062f, gold: 80, kills: 900));
            Assert.IsFalse(save.RecordNight("Graveyard", 900f, gold: 10, kills: 100), "a shorter night is not a record");

            Assert.AreEqual(1062f, save.LongestNight("Graveyard"));
            Assert.AreEqual(600f, save.BestSeconds("Graveyard"), "the best time stays the main run's");
            Assert.AreEqual(190, save.gold);
            Assert.AreEqual(3000, save.totalKills);
            Assert.AreEqual(1, save.totalRuns);
            Assert.AreEqual(1, save.Find("Graveyard").runs);
        }

        [Test]
        public void LongestNight_OldSaveWithoutIt_ReadsZero()
        {
            const string version2 = "{\"version\":2,\"gold\":5,\"stages\":[{\"stage\":\"Graveyard\",\"bestSeconds\":611.8,\"cleared\":true,\"runs\":3}]}";

            SaveData save = SaveData.FromJson(version2);

            Assert.IsNotNull(save);
            Assert.AreEqual(0f, save.LongestNight("Graveyard"));
            Assert.AreEqual(611.8f, save.BestSeconds("Graveyard"), 1e-3f);
        }
    }
}
