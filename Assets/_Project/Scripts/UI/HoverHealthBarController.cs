
using System;
using System.Collections.Generic;
using TinyTactics.Combat;
using TinyTactics.Factions;
using AoEMini.Selection;
using TinyTactics.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TinyTactics.UI
{
    /// <summary>
    /// Quản lý thanh máu cho Unit và Building.
    ///
    /// Hiển thị khi:
    /// - Hover: Chuột đang trỏ vào đối tượng.
    /// - Selected: Unit đang được chọn.
    /// - Damaged: Đối tượng vừa nhận sát thương.
    ///
    /// Sử dụng Object Pooling để tái sử dụng UI.
    /// </summary>
    public sealed class HoverHealthBarController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera _mainCamera;

        [Header("Detection")]
        [SerializeField, Min(1)]
        private int _maxDetectedColliders = 16;

        [SerializeField, Min(0.1f)]
        private float _scanInterval = 1f;

        [Header("Damage Display")]
        [SerializeField, Min(0f)]
        private float _damagedDisplayDuration = 3f;

        [Header("Appearance")]
        [SerializeField]
        private Vector2 _barSize = new Vector2(90f, 9f);

        [SerializeField, Min(0f)]
        private float _verticalOffset = 0.15f;

        [SerializeField, Min(0.001f)]
        private float _worldScale = 0.01f;

        [SerializeField]
        private int _sortingOrder = 500;

        [Header("Colors")]
        [SerializeField]
        private Color _blueColor = new Color(0.2f, 0.65f, 1f);

        [SerializeField]
        private Color _redColor = new Color(1f, 0.25f, 0.2f);

        [SerializeField]
        private Color _neutralColor = new Color(0.35f, 0.9f, 0.35f);

        [SerializeField]
        private Color _backgroundColor =
            new Color(0.08f, 0.08f, 0.08f, 0.95f);

        private sealed class TargetEntry
        {
            public IDamageable Damageable;
            public Component Component;
            public Collider2D[] Colliders;
            public SelectableUnit Selectable;

            public int LastHP;
            public float DamagedUntil;

            public Action<int, int> HealthChangedHandler;

            public HealthBarView View;
        }

        private sealed class HealthBarView
        {
            public Canvas Canvas;
            public RectTransform CanvasRect;
            public Image Fill;

            public void SetActive(bool active)
            {
                if (Canvas != null &&
                    Canvas.gameObject.activeSelf != active)
                {
                    Canvas.gameObject.SetActive(active);
                }
            }

            public void UpdateBar(
                Vector3 position,
                Quaternion rotation,
                float healthRatio,
                Color factionColor)
            {
                Canvas.transform.position = position;
                Canvas.transform.rotation = rotation;

                Fill.fillAmount = healthRatio;
                Fill.color = factionColor;
            }
        }

        private readonly Dictionary<Component, TargetEntry> _targets =
            new Dictionary<Component, TargetEntry>();

        private readonly Stack<HealthBarView> _pool =
            new Stack<HealthBarView>();

        private readonly List<HealthBarView> _allViews =
            new List<HealthBarView>();

        private Collider2D[] _detectedColliders;
        private ContactFilter2D _contactFilter;

        private Component _hoveredTarget;

        private Sprite _whiteSprite;
        private float _nextScanTime;

        private void Awake()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            _detectedColliders =
                new Collider2D[Mathf.Max(1, _maxDetectedColliders)];

            _contactFilter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = false,
                useDepth = false,
                useNormalAngle = false
            };

            _whiteSprite = CreateWhiteSprite();
        }

        private void OnEnable()
        {
            _nextScanTime = 0f;
        }

        private void LateUpdate()
        {
            if (_mainCamera == null || Mouse.current == null)
            {
                _hoveredTarget = null;
                UpdateAllHealthBars();
                return;
            }

            // Đăng ký các đối tượng mới được spawn.
            ScanTargetsIfNeeded();

            // Xác định đối tượng đang được hover.
            UpdateHoveredTarget();

            // Cập nhật toàn bộ thanh máu cần hiển thị.
            UpdateAllHealthBars();
        }

        // =========================================================
        // TARGET REGISTRATION
        // =========================================================

        private void ScanTargetsIfNeeded()
        {
            if (Time.time < _nextScanTime)
                return;

            _nextScanTime = Time.time + _scanInterval;

            // Đăng ký Unit.
            HealthSystem[] units =
                FindObjectsByType<HealthSystem>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);

            for (int i = 0; i < units.Length; i++)
            {
                RegisterTarget(units[i]);
            }

            // Đăng ký Building.
            BuildingBase[] buildings =
                FindObjectsByType<BuildingBase>(
                    FindObjectsInactive.Exclude,
                    FindObjectsSortMode.None);

            for (int i = 0; i < buildings.Length; i++)
            {
                RegisterTarget(buildings[i]);
            }

            RemoveInvalidTargets();
        }

        private void RegisterTarget(Component component)
        {
            if (component == null ||
                _targets.ContainsKey(component))
            {
                return;
            }

            IDamageable damageable =
                component as IDamageable;

            if (damageable == null || damageable.IsDead)
                return;

            TargetEntry entry = new TargetEntry
            {
                Damageable = damageable,
                Component = component,
                Colliders =
                    component.GetComponentsInChildren<Collider2D>(true),
                Selectable =
                    component.GetComponentInParent<SelectableUnit>(),
                LastHP = damageable.CurrentHP,
                DamagedUntil = 0f
            };

            // Nhận sự kiện khi HP thay đổi.
            entry.HealthChangedHandler =
                (currentHP, maxHP) =>
                {
                    HandleHealthChanged(
                        entry,
                        currentHP,
                        maxHP);
                };

            if (component is HealthSystem healthSystem)
            {
                healthSystem.OnHealthChanged +=
                    entry.HealthChangedHandler;
            }
            else if (component is BuildingBase building)
            {
                building.OnHealthChanged +=
                    entry.HealthChangedHandler;
            }

            _targets.Add(component, entry);
        }

        private void HandleHealthChanged(
            TargetEntry entry,
            int currentHP,
            int maxHP)
        {
            // Chỉ kích hoạt thời gian hiển thị khi thực sự mất máu.
            if (currentHP < entry.LastHP)
            {
                entry.DamagedUntil =
                    Time.time + _damagedDisplayDuration;
            }

            entry.LastHP = currentHP;

            // Không giữ thanh máu của đối tượng đã chết.
            if (currentHP <= 0)
            {
                entry.DamagedUntil = 0f;
            }
        }

        private void RemoveInvalidTargets()
        {
            List<Component> invalidTargets = null;

            foreach (var pair in _targets)
            {
                TargetEntry entry = pair.Value;

                if (entry.Component == null ||
                    !entry.Component.gameObject.activeInHierarchy ||
                    entry.Damageable == null ||
                    entry.Damageable.IsDead)
                {
                    if (invalidTargets == null)
                        invalidTargets = new List<Component>();

                    invalidTargets.Add(pair.Key);
                }
            }

            if (invalidTargets == null)
                return;

            for (int i = 0; i < invalidTargets.Count; i++)
            {
                UnregisterTarget(invalidTargets[i]);
            }
        }

        private void UnregisterTarget(Component component)
        {
            if (!_targets.TryGetValue(component, out TargetEntry entry))
                return;

            // Hủy đăng ký sự kiện.
            if (entry.Component is HealthSystem healthSystem)
            {
                healthSystem.OnHealthChanged -=
                    entry.HealthChangedHandler;
            }
            else if (entry.Component is BuildingBase building)
            {
                building.OnHealthChanged -=
                    entry.HealthChangedHandler;
            }

            ReleaseView(entry);
            _targets.Remove(component);

            if (_hoveredTarget == component)
                _hoveredTarget = null;
        }

        // =========================================================
        // HOVER DETECTION
        // =========================================================

        private void UpdateHoveredTarget()
        {
            if (IsPointerOverUI())
            {
                _hoveredTarget = null;
                return;
            }

            Vector2 screenPosition =
                Mouse.current.position.ReadValue();

            Vector3 worldPosition =
                _mainCamera.ScreenToWorldPoint(
                    new Vector3(
                        screenPosition.x,
                        screenPosition.y,
                        Mathf.Abs(
                            _mainCamera.transform.position.z)));

            int hitCount = Physics2D.OverlapPoint(
                (Vector2)worldPosition,
                _contactFilter,
                _detectedColliders);

            Component foundTarget = null;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = _detectedColliders[i];

                if (hit == null)
                    continue;

                IDamageable damageable =
                    hit.GetComponentInParent<IDamageable>();

                if (damageable == null || damageable.IsDead)
                    continue;

                Component component = damageable as Component;

                if (component == null)
                    continue;

                RegisterTarget(component);

                if (_targets.ContainsKey(component))
                {
                    foundTarget = component;
                    break;
                }
            }

            _hoveredTarget = foundTarget;
        }

        private bool IsPointerOverUI()
        {
            EventSystem eventSystem = EventSystem.current;

            return eventSystem != null &&
                   eventSystem.IsPointerOverGameObject();
        }

        // =========================================================
        // HEALTH BAR DISPLAY
        // =========================================================

        private void UpdateAllHealthBars()
        {
            foreach (var pair in _targets)
            {
                TargetEntry entry = pair.Value;

                if (entry.Component == null ||
                    entry.Damageable == null)
                {
                    continue;
                }

                if (entry.Damageable.IsDead)
                {
                    ReleaseView(entry);
                    continue;
                }

                bool isHovered =
                    _hoveredTarget == entry.Component;

                bool isSelected =
                    entry.Selectable != null &&
                    entry.Selectable.IsSelected;

                bool isDamaged =
                    Time.time < entry.DamagedUntil;

                bool shouldShow =
                    isHovered || isSelected || isDamaged;

                if (!shouldShow)
                {
                    ReleaseView(entry);
                    continue;
                }

                UpdateTargetHealthBar(entry);
            }
        }

        private void UpdateTargetHealthBar(TargetEntry entry)
        {
            if (entry.Damageable.MaxHP <= 0)
                return;

            if (entry.View == null)
                entry.View = GetViewFromPool();

            float healthRatio = Mathf.Clamp01(
                (float)entry.Damageable.CurrentHP /
                entry.Damageable.MaxHP);

            Bounds bounds = GetTargetBounds(entry);

            Vector3 position = new Vector3(
                bounds.center.x,
                bounds.max.y + _verticalOffset,
                entry.Component.transform.position.z);

            entry.View.UpdateBar(
                position,
                _mainCamera.transform.rotation,
                healthRatio,
                GetFactionColor(entry.Damageable.TeamFaction));

            entry.View.SetActive(true);
        }

        private Bounds GetTargetBounds(TargetEntry entry)
        {
            Bounds bounds = new Bounds(
                entry.Component.transform.position,
                Vector3.zero);

            bool hasBounds = false;

            for (int i = 0; i < entry.Colliders.Length; i++)
            {
                Collider2D collider = entry.Colliders[i];

                if (collider == null ||
                    !collider.enabled ||
                    !collider.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = collider.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(collider.bounds);
                }
            }

            return bounds;
        }

        private Color GetFactionColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue:
                    return _blueColor;

                case Faction.Red:
                    return _redColor;

                default:
                    return _neutralColor;
            }
        }

        // =========================================================
        // OBJECT POOLING
        // =========================================================

        private HealthBarView GetViewFromPool()
        {
            if (_pool.Count > 0)
            {
                return _pool.Pop();
            }

            HealthBarView view = CreateHealthBarView();
            _allViews.Add(view);

            return view;
        }

        private void ReleaseView(TargetEntry entry)
        {
            if (entry.View == null)
                return;

            entry.View.SetActive(false);
            _pool.Push(entry.View);
            entry.View = null;
        }

        private HealthBarView CreateHealthBarView()
        {
            GameObject canvasObject =
                new GameObject("HealthBarCanvas");

            Canvas canvas =
                canvasObject.AddComponent<Canvas>();

            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = _sortingOrder;

            RectTransform canvasRect =
                canvasObject.GetComponent<RectTransform>();

            canvasRect.sizeDelta = _barSize;
            canvasRect.localScale =
                Vector3.one * _worldScale;

            // Background.
            GameObject backgroundObject =
                new GameObject("Background");

            backgroundObject.transform.SetParent(
                canvasObject.transform,
                false);

            Image background =
                backgroundObject.AddComponent<Image>();

            background.sprite = _whiteSprite;
            background.color = _backgroundColor;
            background.raycastTarget = false;

            RectTransform backgroundRect =
                backgroundObject.GetComponent<RectTransform>();

            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;

            // Fill.
            GameObject fillObject =
                new GameObject("Fill");

            fillObject.transform.SetParent(
                backgroundObject.transform,
                false);

            Image fill = fillObject.AddComponent<Image>();

            fill.sprite = _whiteSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;
            fill.raycastTarget = false;

            RectTransform fillRect =
                fillObject.GetComponent<RectTransform>();

            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(1f, 1f);
            fillRect.offsetMax = new Vector2(-1f, -1f);

            canvasObject.SetActive(false);

            return new HealthBarView
            {
                Canvas = canvas,
                CanvasRect = canvasRect,
                Fill = fill
            };
        }

        private Sprite CreateWhiteSprite()
        {
            Texture2D texture = new Texture2D(
                1,
                1,
                TextureFormat.RGBA32,
                false);

            texture.name = "HealthBarWhiteTexture";
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();

            return Sprite.Create(
                texture,
                new Rect(0, 0, 1, 1),
                new Vector2(0.5f, 0.5f));
        }

        // =========================================================
        // CLEANUP
        // =========================================================

        private void OnDisable()
        {
            foreach (var pair in _targets)
            {
                TargetEntry entry = pair.Value;

                if (entry.Component is HealthSystem healthSystem)
                {
                    healthSystem.OnHealthChanged -=
                        entry.HealthChangedHandler;
                }
                else if (entry.Component is BuildingBase building)
                {
                    building.OnHealthChanged -=
                        entry.HealthChangedHandler;
                }
            }

            _targets.Clear();
            _pool.Clear();
            _hoveredTarget = null;

            for (int i = 0; i < _allViews.Count; i++)
            {
                if (_allViews[i] != null &&
                    _allViews[i].Canvas != null)
                {
                    _allViews[i].Canvas.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _allViews.Count; i++)
            {
                if (_allViews[i] != null &&
                    _allViews[i].Canvas != null)
                {
                    Destroy(_allViews[i].Canvas.gameObject);
                }
            }

            _allViews.Clear();

            if (_whiteSprite != null)
            {
                Texture2D texture = _whiteSprite.texture;

                Destroy(_whiteSprite);

                if (texture != null)
                    Destroy(texture);
            }
        }
    }
}
