using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RetroCrtEffectUI : MonoBehaviour
{
    [Header("CRT-оверлей")]
    [SerializeField] private RawImage scanlineOverlay;
    [SerializeField] private float scanlineScrollSpeed = 0.012f;
    [SerializeField] private float flickerAmplitude = 0.025f;
    [SerializeField] private float baseScanlineAlpha = 0.24f;

    [Header("Терминальный статус-бар (блочный курсор █)")]
    [SerializeField] private TMP_Text blinkingStatusText;
    [SerializeField] private string baseStatusPrefix = "ACCESS LEVEL: OPERATOR // UTILCAT_OS v2.04";

    [Header("VHS OSD (дата/время в игровом режиме)")]
    [SerializeField] private TMP_Text vhsDateTimeText;

    private float timer;

    public void Bind(RawImage scanlines, TMP_Text statusLabel, TMP_Text vhsClockLabel = null)
    {
        scanlineOverlay = scanlines;
        blinkingStatusText = statusLabel;
        vhsDateTimeText = vhsClockLabel;
    }

    private void Update()
    {
        timer += Time.unscaledDeltaTime;

        if (scanlineOverlay != null)
        {
            Rect uv = scanlineOverlay.uvRect;
            uv.y = Mathf.Repeat(uv.y + Time.unscaledDeltaTime * scanlineScrollSpeed, 1f);
            scanlineOverlay.uvRect = uv;

            float flicker = Mathf.Sin(timer * 41f) * flickerAmplitude;
            Color c = scanlineOverlay.color;
            c.a = Mathf.Clamp01(baseScanlineAlpha + flicker);
            scanlineOverlay.color = c;
        }

        if (blinkingStatusText != null)
        {
            bool showCursor = Mathf.FloorToInt(timer * 2f) % 2 == 0;
            blinkingStatusText.text = showCursor ? $"{baseStatusPrefix} █" : $"{baseStatusPrefix}  ";
        }

        if (vhsDateTimeText != null && vhsDateTimeText.gameObject.activeInHierarchy)
        {
            DateTime now = DateTime.Now;
            vhsDateTimeText.text = $"{now:HH:mm}\n{now:dd.MM}.1997 SAT";
        }
    }
}
