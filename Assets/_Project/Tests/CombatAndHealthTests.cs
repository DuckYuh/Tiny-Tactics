using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using TinyTactics.Combat;
using TinyTactics.Units;

namespace TinyTactics.Tests
{
    public class CombatAndHealthTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void TakeDamage_AppliesArmorAndMinimumOneDamage()
        {
            UnitDataSO warriorData = CreateUnitData("Warrior", maxHP: 150, damage: 15, attackRange: 1.2f, cooldown: 1.2f, armor: 5);
            HealthSystem health = CreateUnitHealthObject("TestWarrior", warriorData, Faction.Blue, out _);

            health.TakeDamage(15);
            Assert.AreEqual(140, health.CurrentHP);

            // Sát thương nhỏ hơn giáp vẫn phải trừ tối thiểu 1 HP
            health.TakeDamage(3);
            Assert.AreEqual(139, health.CurrentHP);

            // Sát thương <= 0 không gây mất máu
            health.TakeDamage(0);
            health.TakeDamage(-10);
            Assert.AreEqual(139, health.CurrentHP);
        }

        [Test]
        public void TakeDamage_FatalHit_TriggersOnDiedAndDisablesMovementAndCollider()
        {
            UnitDataSO data = CreateUnitData("Archer", maxHP: 70, damage: 20, attackRange: 6f, cooldown: 1.8f, armor: 0);
            HealthSystem health = CreateUnitHealthObject("TestArcher", data, Faction.Red, out CircleCollider2D col);
            UnitController unitController = health.GetComponent<UnitController>();

            bool diedInvoked = false;
            health.OnDied += () => diedInvoked = true;

            health.TakeDamage(100);

            Assert.AreEqual(0, health.CurrentHP);
            Assert.IsTrue(health.IsDead);
            Assert.IsTrue(diedInvoked);
            Assert.IsFalse(col.enabled);
            Assert.IsFalse(unitController.enabled);
        }

        [Test]
        public void Heal_ClampsAtMaxHPAndIgnoresDeadUnits()
        {
            UnitDataSO data = CreateUnitData("MonkTarget", maxHP: 80, damage: 0, attackRange: 0f, cooldown: 0f, armor: 0);
            HealthSystem health = CreateUnitHealthObject("TestTarget", data, Faction.Blue, out _);

            health.TakeDamage(30);
            Assert.AreEqual(50, health.CurrentHP);

            // Hồi 50 HP cho Unit còn thiếu 30 HP phải kẹp tối đa ở 80
            health.Heal(50);
            Assert.AreEqual(80, health.CurrentHP);

            // Unit đã chết không thể hồi máu
            health.TakeDamage(200);
            Assert.IsTrue(health.IsDead);
            health.Heal(50);
            Assert.AreEqual(0, health.CurrentHP);
        }

        [UnityTest]
        public IEnumerator MonkHealer_HealsMultipleWoundedAlliesInAoeRadius()
        {
            UnitDataSO monkData = CreateUnitData("Monk", maxHP: 80, damage: 50, attackRange: 5f, cooldown: 3f, armor: 0);
            UnitDataSO allyData = CreateUnitData("Warrior", maxHP: 150, damage: 15, attackRange: 1.2f, cooldown: 1.2f, armor: 0);

            HealthSystem monkHealth = CreateUnitHealthObject("Monk", monkData, Faction.Blue, out _);
            monkHealth.transform.position = Vector3.zero;
            MonkHealerController monk = monkHealth.gameObject.AddComponent<MonkHealerController>();
            monk.Initialize(monkData);
            SetPrivateField(monk, "_aoeHealRadius", 1.5f);
            SetPrivateField(monk, "_scanInterval", 0.05f);
            SetPrivateField(monk, "_playSFX", false);

            HealthSystem ally1 = CreateUnitHealthObject("Ally1", allyData, Faction.Blue, out _);
            ally1.transform.position = new Vector3(1.5f, 0f, 0f);
            ally1.TakeDamage(70); // Còn 80/150

            HealthSystem ally2 = CreateUnitHealthObject("Ally2", allyData, Faction.Blue, out _);
            ally2.transform.position = new Vector3(2.2f, 0f, 0f);
            ally2.TakeDamage(60); // Còn 90/150 (nằm trong bán kính AoE 1.5 quanh Ally1)

            Physics2D.SyncTransforms();

            yield return new WaitForSeconds(0.25f);

            Assert.AreEqual(130, ally1.CurrentHP);
            Assert.AreEqual(140, ally2.CurrentHP);
        }

        private UnitDataSO CreateUnitData(
            string unitName,
            int maxHP,
            int damage,
            float attackRange,
            float cooldown,
            int armor)
        {
            UnitDataSO data = ScriptableObject.CreateInstance<UnitDataSO>();
            SetPrivateField(data, "unitName", unitName);
            SetPrivateField(data, "_maxHP", maxHP);
            SetPrivateField(data, "_damage", damage);
            SetPrivateField(data, "_attackRange", attackRange);
            SetPrivateField(data, "_attackCooldown", cooldown);
            SetPrivateField(data, "_moveSpeed", 3.5f);
            SetPrivateField(data, "_armor", armor);
            SetPrivateField(data, "_visionRange", 7f);
            _createdObjects.Add(data);
            return data;
        }

        private HealthSystem CreateUnitHealthObject(
            string objectName,
            UnitDataSO data,
            Faction faction,
            out CircleCollider2D collider)
        {
            GameObject go = new GameObject(objectName);
            collider = go.AddComponent<CircleCollider2D>();
            go.AddComponent<UnitController>();
            HealthSystem health = go.AddComponent<HealthSystem>();
            health.Initialize(data);
            health.SetFaction(faction);
            _createdObjects.Add(go);
            return health;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            System.Type type = target.GetType();
            FieldInfo field = null;

            while (type != null && field == null)
            {
                field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                type = type.BaseType;
            }

            Assert.IsNotNull(field, $"Không tìm thấy field '{fieldName}' trên {target.GetType().Name}.");
            field.SetValue(target, value);
        }
    }
}
