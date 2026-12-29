using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class CableIndicator : MonoBehaviour, ICableView
{
    [SerializeField, Min(0.01f)] private float _diameter = 0.45f;
    [SerializeField, Min(0f)] private float _pulseFrequency = 2f;

    [SerializeField] private float _verticalOffset = 0.5f;

    [SerializeField] private Color _high = new(0.28f, 0.93f, 0.45f);
    [SerializeField] private Color _medium = new(1f, 0.86f, 0.25f);
    [SerializeField] private Color _low = new(1f, 0.54f, 0.19f);
    [SerializeField] private Color _empty = new(1f, 0.24f, 0.26f);
    [SerializeField] private Color _trackColor = new(0.09f, 0.08f, 0.12f, 0.85f);

    [SerializeField] private Canvas _visual;
    [SerializeField] private Image _track;
    [SerializeField] private Image _fill;
    [SerializeField] private Image _reconnect;

    private void Awake()
    {
        Hide();

        SetDiameter(_track.rectTransform, _diameter);
        SetDiameter(_fill.rectTransform, _diameter);
    }

    private void OnDisable()
        => Hide();

    private void Update()
    {
        if (_visual.gameObject.activeSelf && _reconnect.enabled)
            UpdatePulse();
    }

    public void Hide()
        => _visual.gameObject.SetActive(false);

    public void Refresh(in CableViewData cable)
    {
        if (isActiveAndEnabled == false ||
            (cable.State != CableState.Held && cable.State != CableState.Carried))
        {
            Hide();

            return;
        }

        float fraction = cable.RemainingFraction;
        Vector2 end = cable.EndPosition;

        _visual.transform.position = new Vector3(end.x, end.y + _verticalOffset, cable.PlaneZ);

        _track.color = fraction > 0f ? _trackColor : _empty;
        _fill.fillAmount = fraction;
        _fill.color = GetFillColor(fraction);

        bool blocked = cable.ReconnectDistance > 0f;
        _reconnect.enabled = blocked;

        if (blocked)
        {
            const float RadiusToDiameter = 2f;
            Vector2 tip = cable.Tip;

            _reconnect.rectTransform.position = new Vector3(tip.x, tip.y, cable.PlaneZ);

            SetDiameter(_reconnect.rectTransform, RadiusToDiameter * cable.ReconnectDistance);
            UpdatePulse();
        }

        _visual.gameObject.SetActive(true);
    }

    private void SetDiameter(RectTransform rect, float diameter)
    {
        Vector3 scale = rect.lossyScale;

        if (scale.x == 0f || scale.y == 0f)
            return;

        rect.sizeDelta = new Vector2(diameter / Mathf.Abs(scale.x), diameter / Mathf.Abs(scale.y));
    }

    private void UpdatePulse()
    {
        const float OpacityMidpoint = 0.65f;
        const float OpacityAmplitude = 0.35f;
        const float RadiansPerCycle = 2f * Mathf.PI;

        Color color = _medium;
        float phase = Time.time * _pulseFrequency * RadiansPerCycle;

        color.a *= OpacityMidpoint + OpacityAmplitude * Mathf.Cos(phase);
        _reconnect.color = color;
    }

    private Color GetFillColor(float fraction)
    {
        const float HighLengthThreshold = 0.5f;
        const float MediumLengthThreshold = 0.2f;

        return fraction switch
        {
            > HighLengthThreshold => _high,
            > MediumLengthThreshold => _medium,
            _ => _low
        };
    }
}
