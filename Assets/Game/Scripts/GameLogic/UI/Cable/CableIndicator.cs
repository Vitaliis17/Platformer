using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CableIndicator : MonoBehaviour, ICableView
{
    [SerializeField] private Canvas _visualPrefab;
    [SerializeField] private float _verticalOffset = 0.5f;
    [SerializeField, Min(0.01f)] private float _diameter = 0.45f;
    [SerializeField, Min(0f)] private float _pulseFrequency = 2f;
    [SerializeField] private Color _high = new(0.28f, 0.93f, 0.45f);
    [SerializeField] private Color _medium = new(1f, 0.86f, 0.25f);
    [SerializeField] private Color _low = new(1f, 0.54f, 0.19f);
    [SerializeField] private Color _empty = new(1f, 0.24f, 0.26f);
    [SerializeField] private Color _trackColor = new(0.09f, 0.08f, 0.12f, 0.85f);

    private Canvas _visual;
    private Image _track;
    private Image _fill;
    private Image _reconnect;

    public void Refresh(ICable cable)
    {
        if (!isActiveAndEnabled || cable?.End == null || cable.Path == null ||
            (cable.State != CableState.Held && cable.State != CableState.Carried))
        {
            Hide();
            return;
        }

        if (_visual == null)
        {
            if (_visualPrefab == null)
                return;

            _visual = Instantiate(_visualPrefab, transform);
            _track = _visual.transform.Find("Track").GetComponent<Image>();
            _fill = _visual.transform.Find("Fill").GetComponent<Image>();
            _reconnect = _visual.transform.Find("Reconnect").GetComponent<Image>();
        }

        float fraction = cable.MaxLength > 0f
            ? Mathf.Clamp01(cable.Path.RemainingLength / cable.MaxLength)
            : 0f;

        Vector2 end = cable.End.Position;
        _visual.transform.SetPositionAndRotation(
            new Vector3(end.x, end.y + _verticalOffset, cable.PlaneZ), Quaternion.identity);
        SetDiameter(_track.rectTransform, _diameter);
        SetDiameter(_fill.rectTransform, _diameter);
        _track.color = fraction > 0f ? _trackColor : _empty;
        _fill.fillAmount = fraction;
        _fill.color = fraction > 0.5f ? _high : fraction > 0.2f ? _medium : _low;

        bool blocked = cable.Tracking == RopeTrackingState.Blocked && cable.ReconnectDistance > 0f;
        _reconnect.enabled = blocked;

        if (blocked)
        {
            Vector2 tip = cable.Path.Tip;
            _reconnect.rectTransform.position = new Vector3(tip.x, tip.y, cable.PlaneZ);
            SetDiameter(_reconnect.rectTransform, 2f * cable.ReconnectDistance);
            UpdatePulse();
        }

        _visual.gameObject.SetActive(true);
    }

    public void Hide()
    {
        if (_visual != null)
            _visual.gameObject.SetActive(false);
    }

    private void OnDisable() => Hide();

    private void Update()
    {
        if (_visual != null && _visual.gameObject.activeSelf && _reconnect.enabled)
            UpdatePulse();
    }

    private void UpdatePulse()
    {
        Color color = _medium;
        // Pulse opacity so the edge stays at the actual reconnect distance.
        color.a *= 0.65f + 0.35f * Mathf.Cos(Time.time * _pulseFrequency * (2f * Mathf.PI));
        _reconnect.color = color;
    }

    private static void SetDiameter(RectTransform rect, float diameter)
    {
        Vector3 scale = rect.lossyScale;
        rect.sizeDelta = new Vector2(diameter / Mathf.Max(Mathf.Abs(scale.x), 0.00001f),
            diameter / Mathf.Max(Mathf.Abs(scale.y), 0.00001f));
    }
}
