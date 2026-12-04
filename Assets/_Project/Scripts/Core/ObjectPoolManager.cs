using System.Collections.Generic;
using UnityEngine;

namespace TinyTactics.Core
{
    /// <summary>
    /// Quản lý Object Pooling dùng chung cho Unit và Projectile theo Prefab InstanceID,
    /// giúp loại bỏ GC spike khi Instantiate/Destroy liên tục trong giao tranh lớn.
    /// </summary>
    public class ObjectPoolManager : MonoBehaviour
    {
        private static ObjectPoolManager _instance;
        private static bool _isQuitting;

        public static bool HasInstance => _instance != null;

        public static ObjectPoolManager Instance
        {
            get
            {
                if (_isQuitting)
                    return null;

                if (_instance == null)
                {
                    _instance = FindObjectOfType<ObjectPoolManager>();
                    if (_instance == null)
                    {
                        GameObject managerObj = new GameObject("[ObjectPoolManager]");
                        _instance = managerObj.AddComponent<ObjectPoolManager>();
                    }
                }

                return _instance;
            }
        }

        private readonly Dictionary<int, Queue<GameObject>> _pools =
            new Dictionary<int, Queue<GameObject>>();

        private readonly Dictionary<int, Transform> _poolContainers =
            new Dictionary<int, Transform>();

        private readonly Dictionary<int, int> _instanceToPrefabId =
            new Dictionary<int, int>();

        private readonly HashSet<int> _pooledInstanceIds =
            new HashSet<int>();

        private readonly List<IPoolable> _poolableBuffer =
            new List<IPoolable>(8);

        private void Awake()
        {
            _isQuitting = false;

            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Tạo trước một số lượng object trong Pool để tránh giật frame đầu trận.
        /// </summary>
        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0)
                return;

            int prefabId = prefab.GetInstanceID();
            Queue<GameObject> queue = GetOrCreateQueue(prefabId, prefab.name);
            Transform container = _poolContainers[prefabId];

            for (int i = 0; i < count; i++)
            {
                GameObject instance = Instantiate(prefab, container);
                int instanceId = instance.GetInstanceID();
                _instanceToPrefabId[instanceId] = prefabId;
                _pooledInstanceIds.Add(instanceId);
                instance.SetActive(false);
                queue.Enqueue(instance);
            }
        }

        /// <summary>
        /// Lấy một instance từ Pool (hoặc Instantiate nếu Pool trống) và gọi IPoolable.OnSpawnFromPool().
        /// </summary>
        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
                return null;

            int prefabId = prefab.GetInstanceID();
            Queue<GameObject> queue = GetOrCreateQueue(prefabId, prefab.name);

            GameObject instance = null;
            while (queue.Count > 0 && instance == null)
            {
                instance = queue.Dequeue();
            }

            if (instance == null)
            {
                instance = Instantiate(prefab, position, rotation);
                _instanceToPrefabId[instance.GetInstanceID()] = prefabId;
            }
            else
            {
                _pooledInstanceIds.Remove(instance.GetInstanceID());
                instance.transform.SetParent(null, false);
                instance.transform.SetPositionAndRotation(position, rotation);
                instance.SetActive(true);
            }

            NotifySpawned(instance);
            return instance;
        }

        /// <summary>
        /// Trả instance về Pool (nếu được tạo qua Pool) hoặc Destroy an toàn nếu là object tĩnh trong Scene.
        /// </summary>
        public void Despawn(GameObject instance)
        {
            if (instance == null)
                return;

            if (!TryDespawn(instance))
            {
                Destroy(instance);
            }
        }

        /// <summary>
        /// Chỉ trả về Pool nếu instance thuộc quản lý của ObjectPoolManager.
        /// </summary>
        public bool TryDespawn(GameObject instance)
        {
            if (instance == null)
                return false;

            int instanceId = instance.GetInstanceID();
            if (!_instanceToPrefabId.TryGetValue(instanceId, out int prefabId))
                return false;

            // Chống gọi Despawn 2 lần trên cùng một instance.
            if (!_pooledInstanceIds.Add(instanceId))
                return true;

            NotifyReturned(instance);

            if (!_pools.TryGetValue(prefabId, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>();
                _pools[prefabId] = queue;
            }

            Transform container = GetOrCreateContainer(prefabId, instance.name);
            instance.SetActive(false);
            instance.transform.SetParent(container, false);
            queue.Enqueue(instance);
            return true;
        }

        private Queue<GameObject> GetOrCreateQueue(int prefabId, string prefabName)
        {
            if (!_pools.TryGetValue(prefabId, out Queue<GameObject> queue))
            {
                queue = new Queue<GameObject>();
                _pools[prefabId] = queue;
            }

            GetOrCreateContainer(prefabId, prefabName);
            return queue;
        }

        private Transform GetOrCreateContainer(int prefabId, string label)
        {
            if (_poolContainers.TryGetValue(prefabId, out Transform container) && container != null)
                return container;

            GameObject containerObj = new GameObject($"Pool_{label}");
            containerObj.transform.SetParent(transform, false);
            container = containerObj.transform;
            _poolContainers[prefabId] = container;
            return container;
        }

        private void NotifySpawned(GameObject instance)
        {
            _poolableBuffer.Clear();
            instance.GetComponentsInChildren(true, _poolableBuffer);

            for (int i = 0; i < _poolableBuffer.Count; i++)
            {
                _poolableBuffer[i].OnSpawnFromPool();
            }

            _poolableBuffer.Clear();
        }

        private void NotifyReturned(GameObject instance)
        {
            _poolableBuffer.Clear();
            instance.GetComponentsInChildren(true, _poolableBuffer);

            for (int i = 0; i < _poolableBuffer.Count; i++)
            {
                _poolableBuffer[i].OnReturnToPool();
            }

            _poolableBuffer.Clear();
        }
    }
}
