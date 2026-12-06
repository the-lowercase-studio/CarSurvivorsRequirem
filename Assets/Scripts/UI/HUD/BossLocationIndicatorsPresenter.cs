using System;
using Assets.Scripts.Enemies.Bosses;
using Assets.Scripts.Input;
using Reflex.Attributes;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.UI.HUD
{
    // The scene's CinemachineBrain applies its output in LateUpdate at order 100.
    [DefaultExecutionOrder(110)]
    public sealed class BossLocationIndicatorsPresenter : MonoBehaviour
    {
        [Inject] private readonly Camera _gameplayCamera = null;
        [Inject] private readonly IBossEncounterService _bossEncounterService = null;
        [Inject] private readonly IInputContexts _inputContexts = null;

        [SerializeField] private Slot _mortarTower = new();
        [SerializeField] private Slot _railgunTower = new();
        [SerializeField] private Slot _golemStatue = new();
        [Tooltip("Overlay RectTransform that directly contains the three marker views.")]
        [SerializeField] private RectTransform _placement;
        [Tooltip("Clearance for existing HUD, in Canvas units, ordered left, right, bottom, top.")]
        [SerializeField] private Vector4 _hudClearance;
        [Tooltip("Minimum gap between marker graphics in Canvas units.")]
        [SerializeField, Min(0f)] private float _minimumGap;

        private Slot[] _slots;
        private float _largestRadius;

        private void Awake()
        {
            if (_gameplayCamera == null || _bossEncounterService == null || _inputContexts == null || _placement == null)
            {
                throw new InvalidOperationException($"{nameof(BossLocationIndicatorsPresenter)} requires a camera, encounter service, input contexts and overlay placement.");
            }

            _mortarTower.Initialize(_placement, nameof(_mortarTower));
            _railgunTower.Initialize(_placement, nameof(_railgunTower));
            _golemStatue.Initialize(_placement, nameof(_golemStatue));
            if (_mortarTower.SharesReferences(_railgunTower) || _mortarTower.SharesReferences(_golemStatue)
                || _railgunTower.SharesReferences(_golemStatue))
            {
                throw new InvalidOperationException($"{nameof(BossLocationIndicatorsPresenter)} requires distinct anchors and views.");
            }

            _largestRadius = Mathf.Max(_mortarTower.Radius, Mathf.Max(_railgunTower.Radius, _golemStatue.Radius));
            _slots = new[] { _mortarTower, _railgunTower, _golemStatue };
        }

        private void LateUpdate()
        {
            if (_slots == null)
            {
                return;
            }

            InputContextScopeKind context = _inputContexts.EffectiveContext;
            if ((context != InputContextScopeKind.None && context != InputContextScopeKind.LiveReward)
                || !TryGetPlacement(out Rect viewport, out Rect inset))
            {
                HideAll();
                return;
            }

            Transform cameraTransform = _gameplayCamera.transform;
            Vector3 forward = cameraTransform.forward;
            Vector3 projectionOrigin = cameraTransform.position + forward * (_gameplayCamera.nearClipPlane + 1f);
            Vector3 viewportOrigin = _gameplayCamera.WorldToViewportPoint(projectionOrigin);
            bool isStatueUnlocked = _bossEncounterService.DefeatedTowersCount >= _bossEncounterService.RequiredTowersCount;

            Slot firstVisible = null;
            Slot secondVisible = null;
            foreach (Slot slot in _slots)
            {
                slot.IsVisible = (slot != _golemStatue || isStatueUnlocked) && slot.HasActiveAnchor
                    && !IsInFrame(_gameplayCamera.WorldToViewportPoint(slot.AnchorPosition));
                if (!slot.IsVisible)
                {
                    continue;
                }

                Vector3 lateral = Vector3.ProjectOnPlane(slot.AnchorPosition - cameraTransform.position, forward);
                Vector3 viewportBearing = _gameplayCamera.WorldToViewportPoint(projectionOrigin + lateral) - viewportOrigin;
                Vector2 direction = new Vector2(viewportBearing.x * viewport.width, viewportBearing.y * viewport.height).normalized;
                if (direction != Vector2.zero)
                {
                    slot.Direction = direction;
                }

                slot.Position = IntersectEdge(inset, slot.Direction);
                if (firstVisible == null)
                {
                    firstVisible = slot;
                }
                else
                {
                    // The statue unlocks after the towers retire. An altered registration can leave one tower.
                    secondVisible = slot;
                }
            }

            if (secondVisible != null)
            {
                SeparateMarkers(inset, firstVisible, secondVisible);
            }

            foreach (Slot slot in _slots)
            {
                slot.Apply();
            }
        }

        private void OnDisable()
        {
            if (_slots == null)
            {
                return;
            }

            HideAll();
            foreach (Slot slot in _slots)
            {
                slot.Direction = Vector2.down;
            }
        }

        private void HideAll()
        {
            foreach (Slot slot in _slots)
            {
                slot.IsVisible = false;
                slot.Apply();
            }
        }

        private bool TryGetPlacement(out Rect viewport, out Rect inset)
        {
            viewport = default;
            inset = default;
            if (_gameplayCamera == null || !_gameplayCamera.isActiveAndEnabled)
            {
                return false;
            }

            Rect pixels = _gameplayCamera.pixelRect;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_placement, pixels.min, null, out Vector2 minimum)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_placement, pixels.max, null, out Vector2 maximum))
            {
                return false;
            }

            viewport = Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            Rect overlay = _placement.rect;
            inset = Rect.MinMaxRect(
                Mathf.Max(viewport.xMin, overlay.xMin) + Mathf.Max(0f, _hudClearance.x) + _largestRadius,
                Mathf.Max(viewport.yMin, overlay.yMin) + Mathf.Max(0f, _hudClearance.z) + _largestRadius,
                Mathf.Min(viewport.xMax, overlay.xMax) - Mathf.Max(0f, _hudClearance.y) - _largestRadius,
                Mathf.Min(viewport.yMax, overlay.yMax) - Mathf.Max(0f, _hudClearance.w) - _largestRadius);
            return inset.width > 0f && inset.height > 0f;
        }

        private bool IsInFrame(Vector3 point)
        {
            return point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f
                && point.z >= _gameplayCamera.nearClipPlane && point.z <= _gameplayCamera.farClipPlane;
        }

        private static Vector2 IntersectEdge(Rect bounds, Vector2 direction)
        {
            float scale = 0.5f / Mathf.Max(Mathf.Abs(direction.x) / bounds.width, Mathf.Abs(direction.y) / bounds.height);
            Vector2 point = bounds.center + direction * scale;
            return new Vector2(Mathf.Clamp(point.x, bounds.xMin, bounds.xMax), Mathf.Clamp(point.y, bounds.yMin, bounds.yMax));
        }

        private void SeparateMarkers(Rect bounds, Slot first, Slot second)
        {
            float gap = first.Radius + second.Radius + Mathf.Max(0f, _minimumGap);
            if ((first.Position - second.Position).sqrMagnitude >= gap * gap)
            {
                return;
            }

            // A right-angle corner can shorten the straight-line gap by up to sqrt(2).
            float cornerGap = gap * Mathf.Sqrt(2f);
            if (Mathf.Min(bounds.width, bounds.height) < cornerGap)
            {
                first.IsVisible = false;
                second.IsVisible = false;
                return;
            }

            float perimeter = 2f * (bounds.width + bounds.height);
            float start = ToPerimeter(bounds, first.Position);
            float offset = ToPerimeter(bounds, second.Position) - start;
            if (Mathf.Abs(offset) > perimeter * 0.5f)
            {
                offset -= Mathf.Sign(offset) * perimeter;
            }

            float midpoint = start + offset * 0.5f;
            float order = Mathf.Sign(offset);
            float halfGap = gap * 0.5f;
            Vector2 firstPoint = FromPerimeter(bounds, midpoint - halfGap * order, perimeter);
            Vector2 secondPoint = FromPerimeter(bounds, midpoint + halfGap * order, perimeter);
            if (firstPoint.x != secondPoint.x && firstPoint.y != secondPoint.y)
            {
                // Across a single corner, increasing the squared half-arc adds twice that change to the squared chord.
                float shortfall = Mathf.Max(0f, gap * gap - (firstPoint - secondPoint).sqrMagnitude);
                halfGap = Mathf.Sqrt(halfGap * halfGap + shortfall * 0.5f);
                firstPoint = FromPerimeter(bounds, midpoint - halfGap * order, perimeter);
                secondPoint = FromPerimeter(bounds, midpoint + halfGap * order, perimeter);
            }

            first.Position = firstPoint;
            second.Position = secondPoint;
        }

        private static float ToPerimeter(Rect bounds, Vector2 point)
        {
            // Traverse from bottom-left along bottom, right, top, then left.
            float x = point.x - bounds.xMin;
            float y = point.y - bounds.yMin;
            float nearestHorizontal = Mathf.Min(y, bounds.height - y);
            float nearestVertical = Mathf.Min(x, bounds.width - x);
            if (nearestHorizontal <= nearestVertical)
            {
                return y <= bounds.height * 0.5f ? x : bounds.width * 2f + bounds.height - x;
            }

            return x > bounds.width * 0.5f ? bounds.width + y : bounds.width * 2f + bounds.height * 2f - y;
        }

        private static Vector2 FromPerimeter(Rect bounds, float distance, float perimeter)
        {
            float along = Mathf.Repeat(distance, perimeter);
            if (along <= bounds.width)
            {
                return new Vector2(bounds.xMin + along, bounds.yMin);
            }

            along -= bounds.width;
            if (along <= bounds.height)
            {
                return new Vector2(bounds.xMax, bounds.yMin + along);
            }

            along -= bounds.height;
            if (along <= bounds.width)
            {
                return new Vector2(bounds.xMax - along, bounds.yMax);
            }

            return new Vector2(bounds.xMin, bounds.yMax - (along - bounds.width));
        }

        [Serializable]
        private sealed class Slot
        {
            [SerializeField] private Transform _anchor;
            [SerializeField] private RectTransform _view;
            [SerializeField] private RectTransform _chevron;
            [SerializeField] private Image _pictogram;
            [SerializeField] private Image _chevronImage;

            public bool HasActiveAnchor => _anchor != null && _anchor.gameObject.activeInHierarchy;
            public Vector3 AnchorPosition => _anchor.position;
            public float Radius { get; private set; }
            public Vector2 Direction { get; set; } = Vector2.down;
            public Vector2 Position { get; set; }
            public bool IsVisible { get; set; }

            public void Initialize(RectTransform placement, string slotName)
            {
                if (_anchor == null || _view == null || _chevron == null || _pictogram == null || _chevronImage == null
                    || _view.parent != placement || _chevron.parent != _view || _pictogram.transform.parent != _view
                    || _chevronImage.transform.parent != _chevron || _pictogram.sprite == null || _chevronImage.sprite == null
                    || _pictogram.raycastTarget || _chevronImage.raycastTarget)
                {
                    throw new InvalidOperationException($"Invalid {nameof(BossLocationIndicatorsPresenter)} marker references in {slotName}.");
                }

                float iconRadius = _pictogram.rectTransform.anchoredPosition.magnitude + _pictogram.rectTransform.rect.size.magnitude * 0.5f;
                float arrowRadius = _chevron.anchoredPosition.magnitude + _chevronImage.rectTransform.anchoredPosition.magnitude
                    + _chevronImage.rectTransform.rect.size.magnitude * 0.5f;
                Radius = Mathf.Max(iconRadius, arrowRadius);
                Apply();
            }

            public bool SharesReferences(Slot other)
            {
                return _anchor == other._anchor || _view == other._view;
            }

            public void Apply()
            {
                if (IsVisible)
                {
                    if ((Vector2)_view.localPosition != Position)
                    {
                        _view.localPosition = Position;
                    }

                    float angle = Mathf.Atan2(-Direction.x, Direction.y) * Mathf.Rad2Deg;
                    Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
                    if (_chevron.localRotation != rotation)
                    {
                        _chevron.localRotation = rotation;
                    }
                }

                if (_view.gameObject.activeSelf != IsVisible)
                {
                    _view.gameObject.SetActive(IsVisible);
                }
            }
        }
    }
}
