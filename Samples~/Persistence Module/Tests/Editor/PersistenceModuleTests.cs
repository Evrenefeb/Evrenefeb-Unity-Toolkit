using System;
using System.Collections.Generic;
using System.IO;
using Evrenefeb.Toolkit.Persistence;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Evrenefeb.Toolkit.Persistence.Tests.Editor
{
    [TestFixture]
    public class PersistenceModuleTests
    {
        private readonly List<string> _createdKeys = new List<string>();

        [Serializable]
        private class TestSaveDto
        {
            public int level;
            public float health;
            public bool isAlive;
            public string playerName;
            public Vector3 position;
            public Color tint;
            public Quaternion rotation;
            public List<int> scores;
            public Dictionary<string, int> inventory;
            public Queue<int> actionQueue;
            public HashSet<string> unlockedTags;
        }

        [Serializable]
        private class NullStringDto
        {
            public int id;
            public string label;
            public int trailingValue;
        }

        private string RegisterKey(string suffix)
        {
            string key = $"vv_test_{suffix}_{Guid.NewGuid():N}";
            _createdKeys.Add(key);
            return key;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string key in _createdKeys)
            {
                string savPath = Path.Combine(Application.persistentDataPath, key + ".sav");
                if (File.Exists(savPath)) File.Delete(savPath);

                string jsonPath = Path.Combine(Application.persistentDataPath, key + ".json");
                if (File.Exists(jsonPath)) File.Delete(jsonPath);

                if (PlayerPrefs.HasKey(key))
                    PlayerPrefs.DeleteKey(key);
            }

            PlayerPrefs.Save();
            _createdKeys.Clear();
            LogAssert.ignoreFailingMessages = false;
        }

        private static TestSaveDto CreateSampleDto()
        {
            var queue = new Queue<int>();
            queue.Enqueue(10);
            queue.Enqueue(20);

            return new TestSaveDto
            {
                level = 7,
                health = 87.5f,
                isAlive = true,
                playerName = "Evren",
                position = new Vector3(1.5f, -2.25f, 3.75f),
                tint = new Color(0.25f, 0.5f, 0.75f, 1f),
                rotation = new Quaternion(0f, 0.5f, 0f, 0.8660254f),
                scores = new List<int> { 100, 250, 500 },
                inventory = new Dictionary<string, int> { { "sword", 1 }, { "potion", 4 } },
                actionQueue = queue,
                unlockedTags = new HashSet<string> { "dash", "double_jump" }
            };
        }

        private static void AssertDtoMatches(TestSaveDto expected, TestSaveDto actual)
        {
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected.level, actual.level);
            Assert.AreEqual(expected.health, actual.health, 1e-4f);
            Assert.AreEqual(expected.isAlive, actual.isAlive);
            Assert.AreEqual(expected.playerName, actual.playerName);
            Assert.AreEqual(expected.position, actual.position);
            Assert.AreEqual(expected.tint, actual.tint);
            Assert.AreEqual(expected.rotation.x, actual.rotation.x, 1e-4f);
            Assert.AreEqual(expected.rotation.y, actual.rotation.y, 1e-4f);
            Assert.AreEqual(expected.rotation.z, actual.rotation.z, 1e-4f);
            Assert.AreEqual(expected.rotation.w, actual.rotation.w, 1e-4f);
            CollectionAssert.AreEqual(expected.scores, actual.scores);
            CollectionAssert.AreEquivalent(expected.inventory, actual.inventory);
            CollectionAssert.AreEqual(expected.actionQueue, actual.actionQueue);
            CollectionAssert.AreEquivalent(expected.unlockedTags, actual.unlockedTags);
        }

        // TC-01: Functional (Equivalence Partitioning) — Binary round-trip
        [Test]
        public void TC01_SaveLoad_Binary_RoundTrip_PrimitivesUnityTypesAndCollections()
        {
            string key = RegisterKey("binary_rt");
            TestSaveDto expected = CreateSampleDto();

            PersistenceManager.Save(key, expected, SaveFormat.Binary);
            TestSaveDto actual = PersistenceManager.Load<TestSaveDto>(key, SaveFormat.Binary);

            AssertDtoMatches(expected, actual);
        }

        // TC-02: Functional (Equivalence Partitioning) — JSON compact & pretty-print
        [Test]
        public void TC02_SaveLoad_Json_RoundTrip_CompactAndPrettyPrint()
        {
            string compactKey = RegisterKey("json_compact");
            string prettyKey = RegisterKey("json_pretty");
            TestSaveDto expected = CreateSampleDto();

            PersistenceManager.Save(compactKey, expected, SaveFormat.JSON, jsonPrettyPrint: false);
            PersistenceManager.Save(prettyKey, expected, SaveFormat.JSON, jsonPrettyPrint: true);

            string compactText = File.ReadAllText(Path.Combine(Application.persistentDataPath, compactKey + ".json"));
            string prettyText = File.ReadAllText(Path.Combine(Application.persistentDataPath, prettyKey + ".json"));

            Assert.IsFalse(compactText.Contains("\n"), "Compact JSON should not contain newlines.");
            Assert.IsTrue(prettyText.Contains("\n"), "Pretty-printed JSON should contain newlines.");

            TestSaveDto compactActual = PersistenceManager.Load<TestSaveDto>(compactKey, SaveFormat.JSON);
            TestSaveDto prettyActual = PersistenceManager.Load<TestSaveDto>(prettyKey, SaveFormat.JSON);

            AssertDtoMatches(expected, compactActual);
            AssertDtoMatches(expected, prettyActual);
        }

        // TC-03: Functional (Equivalence Partitioning) — PlayerPrefs round-trip
        [Test]
        public void TC03_SaveLoad_PlayerPrefs_RoundTrip_ValidData()
        {
            string key = RegisterKey("prefs_rt");
            TestSaveDto expected = CreateSampleDto();

            PersistenceManager.Save(key, expected, SaveFormat.PlayerPrefs);
            TestSaveDto actual = PersistenceManager.Load<TestSaveDto>(key, SaveFormat.PlayerPrefs);

            AssertDtoMatches(expected, actual);
        }

        // TC-04: Functional (BVA / Error Guessing) — AES encryption valid vs wrong password
        [Test]
        public void TC04_SaveLoad_WithAesEncryption_ValidAndWrongPassword()
        {
            string binKey = RegisterKey("aes_bin");
            string jsonKey = RegisterKey("aes_json");
            TestSaveDto expected = CreateSampleDto();

            PersistenceManager.Save(binKey, expected, SaveFormat.Binary, useEncryption: true, encryptionPassword: "Secret123!");
            PersistenceManager.Save(jsonKey, expected, SaveFormat.JSON, useEncryption: true, encryptionPassword: "Secret123!");

            TestSaveDto binValid = PersistenceManager.Load<TestSaveDto>(binKey, SaveFormat.Binary, useEncryption: true, encryptionPassword: "Secret123!");
            TestSaveDto jsonValid = PersistenceManager.Load<TestSaveDto>(jsonKey, SaveFormat.JSON, useEncryption: true, encryptionPassword: "Secret123!");

            AssertDtoMatches(expected, binValid);
            AssertDtoMatches(expected, jsonValid);

            TestSaveDto binWrong = null;
            TestSaveDto jsonWrong = null;
            Assert.DoesNotThrow(() =>
            {
                binWrong = PersistenceManager.Load<TestSaveDto>(binKey, SaveFormat.Binary, useEncryption: true, encryptionPassword: "WrongPassword");
                jsonWrong = PersistenceManager.Load<TestSaveDto>(jsonKey, SaveFormat.JSON, useEncryption: true, encryptionPassword: "WrongPassword");
            });

            Assert.IsNull(binWrong);
            Assert.IsNull(jsonWrong);
        }

        // TC-05: Functional (BVA) — Non-existent key across all 3 formats
        [Test]
        public void TC05_Load_NonExistentKey_ReturnsDefaultAcrossAllFormats()
        {
            string missingKey = RegisterKey("missing");

            Assert.IsNull(PersistenceManager.Load<TestSaveDto>(missingKey, SaveFormat.Binary));
            Assert.IsNull(PersistenceManager.Load<TestSaveDto>(missingKey, SaveFormat.JSON));
            Assert.IsNull(PersistenceManager.Load<TestSaveDto>(missingKey, SaveFormat.PlayerPrefs));
        }

        // TC-06: Structural (Branch) — Null string field inside custom class in Binary mode
        [Test]
        public void TC06_Binary_CustomClassWithNullStringField_PreservesNull()
        {
            string key = RegisterKey("null_str");
            var dto = new NullStringDto
            {
                id = 42,
                label = null,
                trailingValue = 99
            };

            PersistenceManager.Save(key, dto, SaveFormat.Binary);
            NullStringDto loaded = PersistenceManager.Load<NullStringDto>(key, SaveFormat.Binary);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(42, loaded.id);
            Assert.IsNull(loaded.label);
            Assert.AreEqual(99, loaded.trailingValue);
        }

        // TC-07: Structural (Branch) — Stack<T> LIFO order preservation in Binary mode
        [Test]
        public void TC07_Binary_StackRoundTrip_PreservesLifoOrder()
        {
            string key = RegisterKey("stack_lifo");
            var stack = new Stack<int>();
            stack.Push(1);
            stack.Push(2);
            stack.Push(3); // Top of stack is 3

            PersistenceManager.Save(key, stack, SaveFormat.Binary);
            Stack<int> loaded = PersistenceManager.Load<Stack<int>>(key, SaveFormat.Binary);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(3, loaded.Count);
            Assert.AreEqual(3, loaded.Pop());
            Assert.AreEqual(2, loaded.Pop());
            Assert.AreEqual(1, loaded.Pop());
        }

        // TC-08: Structural (Branch) — SerializableTypes validation & boundary branches
        [Test]
        public void TC08_SerializableTypes_InvalidAndBoundaryValues_ReturnsDefault()
        {
            var invalidVec = new SerializableVector3(new Vector3(float.NaN, 1f, 2f));
            Assert.AreEqual(default(Vector3), invalidVec.ToVector3());

            var invalidRect = new SerializableRectInt(new RectInt(0, 0, -5, 10));
            Assert.AreEqual(default(RectInt), invalidRect.ToRectInt());

            var mismatchedDict = new SerializableDictionary<string, int>();
            mismatchedDict.keys.Add("onlyKey");
            Dictionary<string, int> resultDict = mismatchedDict.ToDictionary();
            Assert.IsNotNull(resultDict);
            Assert.AreEqual(0, resultDict.Count);
        }

        // TC-09: Structural (Error Branch) — Corrupted file payload handling
        [Test]
        public void TC09_Load_CorruptedFileData_ReturnsDefaultGracefully()
        {
            string binKey = RegisterKey("corrupt_bin");
            string jsonKey = RegisterKey("corrupt_json");

            File.WriteAllBytes(Path.Combine(Application.persistentDataPath, binKey + ".sav"), new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
            File.WriteAllText(Path.Combine(Application.persistentDataPath, jsonKey + ".json"), "{bad json");

            TestSaveDto binLoaded = null;
            TestSaveDto jsonLoaded = null;

            Assert.DoesNotThrow(() =>
            {
                binLoaded = PersistenceManager.Load<TestSaveDto>(binKey, SaveFormat.Binary);
                jsonLoaded = PersistenceManager.Load<TestSaveDto>(jsonKey, SaveFormat.JSON);
            });

            Assert.IsNull(binLoaded);
            Assert.IsNull(jsonLoaded);
        }
    }
}
