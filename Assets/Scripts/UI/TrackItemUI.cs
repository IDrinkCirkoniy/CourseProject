using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TrackItemUI : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text metaText;
    [SerializeField] private TMP_Text durationText;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Button selectButton;
    [SerializeField] private Button playButton;
    [SerializeField] private Button deleteButton;

    public TrackDto BoundTrack { get; private set; }

    public void Bind(TrackDto track, Action<TrackDto> onPlayClicked)
    {
        Bind(track, false, null, onPlayClicked, null);
    }

    public void Bind(
        TrackDto track,
        bool canDelete,
        Action<TrackDto> onSelectClicked,
        Action<TrackDto> onPlayClicked,
        Action<TrackDto> onDeleteClicked)
    {
        BoundTrack = track;

        if (titleText != null)
        {
            titleText.text = string.IsNullOrWhiteSpace(track.title) ? "Без названия" : track.title;
        }

        if (metaText != null)
        {
            string artist = string.IsNullOrWhiteSpace(track.artist) ? "Unknown" : track.artist;
            string uploader = string.IsNullOrWhiteSpace(track.uploaderName) ? "" : $"  •  @{track.uploaderName}";
            metaText.text = $"{artist}  •  {track.bpm:0.#} BPM{uploader}";
        }

        if (durationText != null)
        {
            if (track.durationSeconds > 0f)
            {
                int totalSec = Mathf.RoundToInt(track.durationSeconds);
                durationText.text = $"{totalSec / 60:00}:{totalSec % 60:00}";
            }
            else
            {
                durationText.text = "";
            }
        }

        if (selectButton != null)
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(() => onSelectClicked?.Invoke(track));
        }

        if (playButton != null)
        {
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(() => onPlayClicked?.Invoke(track));
        }

        if (deleteButton != null)
        {
            deleteButton.gameObject.SetActive(canDelete && onDeleteClicked != null);
            deleteButton.onClick.RemoveAllListeners();
            deleteButton.onClick.AddListener(() => onDeleteClicked?.Invoke(track));
        }
    }

    public void SetSelectedVisual(bool isSelected)
    {
        if (backgroundImage != null)
        {
            backgroundImage.color = isSelected
                ? new Color(0.24f, 0.21f, 0.14f, 0.98f)
                : UIStyleHelper.CardDark;
        }
    }
}
