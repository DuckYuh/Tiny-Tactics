using NUnit.Framework;
using UnityEngine;
using TinyTactics.Buildings;
using TinyTactics.Combat;
using TinyTactics.Economy;

namespace TinyTactics.Tests
{
    public class EconomyAndPopulationTests
    {
        private GameObject _managersObject;
        private ResourceManager _resourceManager;
        private PopulationManager _populationManager;

        [SetUp]
        public void SetUp()
        {
            _managersObject = new GameObject("TestEconomyManagers");
            _resourceManager = _managersObject.AddComponent<ResourceManager>();
            _populationManager = _managersObject.AddComponent<PopulationManager>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_managersObject != null)
            {
                Object.DestroyImmediate(_managersObject);
            }
        }

        [Test]
        public void ResourceManager_AddConsumeAndHasEnough_UpdatesCorrectlyAndIsolatesFactions()
        {
            // Kho khởi đầu của Blue: Meat 100, Wood 150, Gold 50
            Assert.IsTrue(_resourceManager.HasEnough(100, 150, 50));

            _resourceManager.AddResource(ResourceType.Wood, 50);
            Assert.AreEqual(200, _resourceManager.GetResourceAmount(ResourceType.Wood));

            Assert.IsTrue(_resourceManager.ConsumeResource(ResourceType.Wood, 80));
            Assert.AreEqual(120, _resourceManager.GetResourceAmount(ResourceType.Wood));

            // Không thể tiêu vượt quá số lượng hiện có
            Assert.IsFalse(_resourceManager.ConsumeResource(ResourceType.Wood, 500));
            Assert.AreEqual(120, _resourceManager.GetResourceAmount(ResourceType.Wood));

            // Kho phe Red độc lập hoàn toàn với phe Blue
            _resourceManager.AddResource(Faction.Red, ResourceType.Meat, 40);
            Assert.AreEqual(100, _resourceManager.GetResourceAmount(Faction.Blue, ResourceType.Meat));
            Assert.AreEqual(140, _resourceManager.GetResourceAmount(Faction.Red, ResourceType.Meat));
        }

        [Test]
        public void PopulationManager_CanSpawnUnit_BlocksWhenAtMaxCapacity()
        {
            _populationManager.AddMaxPopulation(5);
            Assert.AreEqual(5, _populationManager.MaxPopulation);
            Assert.IsTrue(_populationManager.CanSpawnUnit(1));

            _populationManager.RegisterUnit(5);
            Assert.AreEqual(5, _populationManager.CurrentPopulation);
            Assert.IsFalse(_populationManager.CanSpawnUnit(1));

            _populationManager.UnregisterUnit(1);
            Assert.AreEqual(4, _populationManager.CurrentPopulation);
            Assert.IsTrue(_populationManager.CanSpawnUnit(1));

            // Dân số phe Red tách biệt với phe Blue
            _populationManager.AddMaxPopulation(Faction.Red, 10);
            Assert.AreEqual(5, _populationManager.MaxPopulation);
            Assert.AreEqual(10, _populationManager.GetMaxPopulation(Faction.Red));
        }
    }
}
